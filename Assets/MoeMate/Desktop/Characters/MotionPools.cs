using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using MoeMate.Vrm;

namespace MoeMate.Desktop
{
    public sealed class MotionEntry
    {
        public string path,alias,author,media;
        [Newtonsoft.Json.JsonIgnore]
        public string Title=>string.IsNullOrWhiteSpace(alias)?Path.GetFileNameWithoutExtension(path):alias;
        internal static string Label(string value)
        {
            if(string.IsNullOrWhiteSpace(value) || value.Length>80 || value.Any(char.IsControl))return null;
            return value.Trim();
        }
        internal MotionEntry WithPath(string value)
        {
            var copy=(MotionEntry)MemberwiseClone();copy.path=value;return copy;
        }
        public Activity group;
        public bool enabled=true;
        public int weight=1;
        public bool loop=true,chain;
        public MotionLayer layer;
        public int speed=100,fade=1000;
    }

    public sealed class MotionPools
    {
        public const int Limit=32;
        public List<MotionEntry> items=new();
        public Dictionary<Activity,PoolOrder> orders=new();
        public PoolOrder Order(Activity group)=>orders.TryGetValue(group,out var value)?value:PoolOrder.Sequential;
        public void Normalize()
        {
            items??=new();
            orders??=new();
            var seen=new HashSet<(Activity,string)>();
            items.RemoveAll(x=>x==null || !Enum.IsDefined(typeof(Activity),x.group) ||
                string.IsNullOrWhiteSpace(x.path) || !x.path.EndsWith(".vrma",StringComparison.OrdinalIgnoreCase) ||
                !seen.Add((x.group,x.path)));
            foreach(var x in items)
            {
                if(!Enum.IsDefined(typeof(MotionLayer),x.layer))x.layer=MotionLayer.Full;
                x.alias=MotionEntry.Label(x.alias);x.author=MotionEntry.Label(x.author);
                x.weight=Math.Clamp(x.weight,1,10);
                x.speed=Math.Clamp(x.speed,25,200);
                x.fade=Math.Clamp(x.fade,0,3000);
            }
            if(items.Count>Limit)items.RemoveRange(Limit,items.Count-Limit);
        }
        public void Move(int source,int insertion)
        {
            if(source<0 || source>=items.Count || insertion<0 || insertion>items.Count)return;
            var entry=items[source];
            items.RemoveAt(source);
            items.Insert(source<insertion?insertion-1:insertion,entry);
        }
        public const int MaxDepth=4,MaxEntries=4096,ScanMs=1200;
        // Scan a detached copy on the worker thread. The bound includes
        // directories and irrelevant files, even in trees without a single VRMA.
        public int ScanDance(string directory)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var todo=new Queue<(string path,int depth)>();
            string root=Path.GetFullPath(directory);
            if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return 0;
            todo.Enqueue((root,0));
            int visited=0,before=items.Count;
            while(todo.Count>0 && visited<MaxEntries && items.Count<Limit && clock.ElapsedMilliseconds<ScanMs){
                var current=todo.Dequeue();
                try{
                    if((File.GetAttributes(current.path)&FileAttributes.ReparsePoint)!=0)continue;
                    var entries=new List<string>();
                    foreach(var path in Directory.EnumerateFileSystemEntries(current.path)){
                        entries.Add(path);
                        if(++visited>=MaxEntries || clock.ElapsedMilliseconds>=ScanMs)break;
                    }
                    entries.Sort(StringComparer.Ordinal);
                    foreach(var path in entries){
                        if(clock.ElapsedMilliseconds>=ScanMs || items.Count>=Limit)break;
                        if(Path.GetFileName(path).StartsWith(".",StringComparison.Ordinal))continue;
                        try{
                            var attr=File.GetAttributes(path);
                            if((attr&FileAttributes.ReparsePoint)!=0)continue;
                            if((attr&FileAttributes.Directory)!=0){
                                if(current.depth<MaxDepth)todo.Enqueue((path,current.depth+1));
                            }else if(path.EndsWith(".vrma",StringComparison.OrdinalIgnoreCase) &&
                                !items.Any(x=>x.group==Activity.Dance && x.path==path)){
                                Add(Activity.Dance,path);
                                Metadata(items[items.Count-1]);
                            }
                        }catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){}
                    }
                }catch(Exception e) when(current.depth>0 && (e is IOException || e is UnauthorizedAccessException)){}
            }
            return items.Count-before;
        }
        static void Metadata(MotionEntry row)
        {
            // Only the adjacent small JSON is consulted. Ignore resource paths,
            // type tags and unrelated fields. A broken label cannot break playback.
            try{
                var meta=new FileInfo(Path.ChangeExtension(row.path,".json"));
                if(!meta.Exists || (meta.Attributes&FileAttributes.ReparsePoint)!=0 || meta.Length<2 || meta.Length>16384)return;
                using var stream=meta.OpenRead();
                using var reader=new StreamReader(stream);
                using var json=new Newtonsoft.Json.JsonTextReader(reader){MaxDepth=4};
                var fields=Newtonsoft.Json.Linq.JObject.Load(json);
                string Text(string key)=>fields[key]?.Type==Newtonsoft.Json.Linq.JTokenType.String?
                    MotionEntry.Label((string)fields[key]):null;
                row.alias=Text("alias")??Text("songName");
                row.author=Text("mmdAuthor")??Text("songAuthor");
                var audio=Text("media");
                if(audio!=null && Path.GetFileName(audio)==audio && MediaFiles.Supported(audio))
                    row.media=Path.Combine(Path.GetDirectoryName(row.path),audio);
            }catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException){}
        }
        public void Add(Activity group,string path)
        {
            var found=items.Find(e=>e!=null && e.group==group && e.path==path);
            if(found!=null){found.enabled=true;return;}
            if(items.Count>=Limit)throw new InvalidDataException("Motion list full");
            items.Add(new MotionEntry{group=group,path=path});
        }
    }

    // Build a replacement off-thread. Commit only if the same avatar is still active.
    sealed class PoolPlayer
    {
        internal static readonly Activity[] Groups=(Activity[])Enum.GetValues(typeof(Activity));
        readonly Dictionary<Activity,List<VrmaClip>> clips=new();
        readonly Dictionary<Activity,Playlist> cursors=new();
        public readonly HashSet<string> Missing=new();
        readonly Dictionary<Activity,List<MotionEntry>> records=new();
        readonly Dictionary<int,(Activity group,int position)> lookup=new();
        public MotionLayer Layer {get;private set;}
        float chainTime;
        int nextIndex=-1;
        public bool Previewing {get;private set;}
        Activity previewState;
        float previewTime;
        public float Rate {get;private set;}=1;
        public bool Preview(IAvatarSession session,int index,Activity state)
        {
            if(!lookup.TryGetValue(index,out var refId))return false;
            var clip=clips[refId.group][refId.position];
            var row=records[refId.group][refId.position];
            Layer=row.layer;
            Rate=row.speed/100f;
            if(session.Play(refId.group.ToString(),refId.position,false,Math.Min(.25f,row.fade/1000f))!=Support.Applied)return false;
            Previewing=true;
            previewTime=Math.Max(.3f,clip.Duration/Rate);
            previewState=state;
            return true;
        }
        public void CancelPreview(){if(Previewing){Previewing=false;previous=null;}}
        Activity? previous;
        int pose;
        public async Task ReadAsync(MotionPools data,string importing,Func<string,string> resolve=null)
        {
            int keys=0;
            var cache=new Dictionary<string,VrmaClip>();
            var rng=new Random();
            foreach(var state in Groups){clips[state]=new();records[state]=new();cursors[state]=new Playlist(data.Order(state),rng);}
            for(int i=0;i<data.items.Count;i++)
            {
                var item=data.items[i];
                if(!item.enabled || Missing.Contains(item.path))continue;
                if(resolve!=null){
                    string original=item.path;
                    string active;
                    try{active=await Task.Run(()=>resolve(original));}
                    catch(Exception e) when(original!=importing && (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)){
                        active=null;
                    }
                    if(active==null){Missing.Add(original);continue;}
                    if(active!=original)item=item.WithPath(active);
                }
                if(!cache.TryGetValue(item.path,out var clip))
                {
                    try
                    {
                        var read=Task.Run(()=>VrmaClip.Read(item.path));
                        if(await Task.WhenAny(read,Task.Delay(5000))!=read)
                        {
                            _=read.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                            throw new TimeoutException("Motion file read timed out");
                        }
                        clip=await read;
                        if(keys+clip.KeyCount>VrmaClip.Budget)throw new InvalidDataException("Motion pool exceeds key budget");
                        keys+=clip.KeyCount;
                        cache.Add(item.path,clip);
                    }
                    catch(Exception e) when(item.path!=importing && !(e is OutOfMemoryException))
                    {
                        Missing.Add(item.path);
                        continue;
                    }
                }
                lookup[i]=(item.group,clips[item.group].Count);
                records[item.group].Add(item);
                clips[item.group].Add(clip);
                cursors[item.group].Add(item.weight);
            }
        }
        public void Bind(IAvatarSession session)
        {
            if(session is IAvatarMotionBank bank)
                foreach(var pair in clips)bank.Bind(pair.Key,pair.Value);
            session.Stop(.18f);
        }
        int danceIndex=-1;
        bool dancing,skip;
        public bool UsingDance {get;private set;}
        public float ClipTime {get;private set;}
        int requestedDance=-1;
        public int DanceIndex=>UsingDance?danceIndex:-1;
        public float DanceDuration=>DanceIndex>=0 && DanceIndex<clips[Activity.Dance].Count?clips[Activity.Dance][DanceIndex].Duration:0;
        public void PrepareDance(DanceSnapshot sample)
        {
            var group=Activity.Dance;
            if(clips[group].Count==0)return;
            if(requestedDance<0)requestedDance=cursors[group].Next();
            var entry=records[group][requestedDance];
            var clip=clips[group][requestedDance];
            sample.path=entry.path;sample.hash=clip.Fingerprint;sample.duration=clip.Duration;
            sample.rate=entry.speed/100f;sample.layer=entry.layer;
        }
        public string DancePath=>DanceIndex<0?null:records[Activity.Dance][DanceIndex].path;
        public string DanceMedia=>DanceIndex<0?null:records[Activity.Dance][DanceIndex].media;
        public VrmaClip ActiveClip=>DanceIndex<0?null:clips[Activity.Dance][DanceIndex];
        public float DanceFade {get;private set;}
        public string DanceHash=>DanceIndex<0?null:clips[Activity.Dance][DanceIndex].Fingerprint;
        public void Seek(float fraction)
        {
            if(DanceDuration>0)ClipTime=DanceDuration*Math.Clamp(fraction,0,.99999f);
        }
        public string[] DanceTitles()=>records.TryGetValue(Activity.Dance,out var entries)
            ?entries.Select(row=>row.Title).ToArray():Array.Empty<string>();
        public bool ChooseDance(int index)
        {
            if(!records.TryGetValue(Activity.Dance,out var entries) || index<0 || index>=entries.Count)return false;
            requestedDance=index;skip=true;return true;
        }
        public bool PreviousDance()
        {
            if(!records.TryGetValue(Activity.Dance,out var entries) || entries.Count==0)return false;
            return ChooseDance((Math.Max(0,danceIndex)+entries.Count-1)%entries.Count);
        }
        public void SkipDance(){requestedDance=-1;skip=true;}
        public void RestartDance(){danceIndex=-1;dancing=false;}
        public void Update(IAvatarSession session,in Motion m,float dt,bool trace,bool active,DanceSettings settings,IAvatarSession partner)
        {
            var group=Activity.Dance;
            bool custom=active && settings.queue && clips[group].Count>0;
            if(active!=dancing || custom!=UsingDance){
                dancing=active;UsingDance=custom;previous=null;nextIndex=-1;danceIndex=-1;ClipTime=0;
                if(!custom && !Previewing){session.Stop(.2f);partner?.Stop(.2f);}
                if(active && !custom){Rate=1;Layer=MotionLayer.Full;}
            }
            if(active){
                if(!custom)return;
                ClipTime+=Math.Min(.1f,dt)*Rate;
                if(danceIndex<0 || skip || ClipTime>=clips[group][danceIndex].Duration){
                    bool repeat=danceIndex>=0 && !skip && !settings.cycle;
                    if(requestedDance>=0 && requestedDance<clips[group].Count)danceIndex=requestedDance;
                    else if(!repeat)danceIndex=cursors[group].Next();
                    requestedDance=-1;
                    skip=false;
                    var row=records[group][danceIndex];
                    var danceClip=clips[group][danceIndex];
                    Rate=row.speed/100f;Layer=row.layer;
                    float blend=Math.Min(row.fade/1000f,Math.Min(settings.transition,danceClip.Duration*.5f/Rate));
                    DanceFade=blend;
                    session.Play("Dance",danceIndex,true,blend);
                    partner?.Play("Dance",danceIndex,true,blend);
                    ClipTime=0;
                    if(trace)UnityEngine.Debug.Log($"Queue index={danceIndex} duration={danceClip.Duration:F2} faces={danceClip.Faces.Count} duet={partner!=null}");
                }
                return;
            }
            if(Previewing)
            {
                previewTime-=dt;
                if(m.State==previewState && previewTime>0)return;
                CancelPreview();
            }
            int forced=-1;
            if(previous==m.State && pose==m.Variant)
            {
                if(nextIndex<0 || (chainTime-=Math.Min(.1f,dt))>0)return;
                forced=nextIndex;
            }
            nextIndex=-1;
            bool same=previous==m.State;
            previous=m.State;
            pose=m.Variant;
            var list=clips[m.State];
            if(list.Count==0){Layer=MotionLayer.Full;Rate=1;session.Stop(m.State==Activity.Drag?.1f:.25f);return;}
            if(same && list.Count==1 && records[m.State][0].loop)return;
            int index=forced>=0?forced:cursors[m.State].Next();
            var clip=list[index];
            var entry=records[m.State][index];
            Layer=entry.layer;
            Rate=entry.speed/100f;
            if(entry.chain && list.Count>1 && clip.Duration>0 && (m.State==Activity.Idle || m.State==Activity.Seat))
            {
                nextIndex=(index+1)%list.Count;
                chainTime=Math.Max(.15f,clip.Duration/Rate);
            }
            float fade=Math.Min(entry.fade/1000f,clip.Duration>0?clip.Duration*.5f/Rate:3);
            if(!same)fade=Math.Min(fade,m.State==Activity.Drag?.1f:.26f);
            var result=session.Play(m.State.ToString(),index,entry.loop && nextIndex<0,fade);
            if(trace)UnityEngine.Debug.Log($"VRMA {m.State} index={index} duration={clip.Duration:F2} bones={clip.Bones.Count} faces={clip.Faces.Count} layer={Layer} chained={forced>=0} eyes={clip.Eyes!=null} speed={entry.speed} loop={entry.loop} fade={fade:F2} result={result}");
        }
    }
}
