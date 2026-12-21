using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed class Profile
    {
        // id stays the file SHA-256 used by the existing picker, portraits and IPC.
        public string path,name,id,characterId;
        [JsonIgnore] public string ContentHash=>id;
        [JsonIgnore] public string BindingKey=>characterId??id?.ToLowerInvariant();
        public MotionPools motions=new();
        public CharacterPreferences preferences=new();
        public BehaviorOptions behavior;
        public float zoom=1,fullness;
        public Dictionary<int,Dictionary<string,float>> presets=new();
        public Dictionary<string,float> expressions=new Dictionary<string,float>();
    }
    public sealed class Settings
    {
        public DialogueOptions dialogue=new();
        public bool locked,large;
        public int theme;
        public bool edgeHide,tutorialDone;
        public float uiHueShift,uiSaturation=1;
        public void SetColors(int preset,float hue,float saturation)
        {
            theme=Math.Clamp(preset,0,2);
            uiHueShift=float.IsFinite(hue)?hue-MathF.Floor(hue):0;
            uiSaturation=float.IsFinite(saturation)?Math.Clamp(saturation,0,2):1;
        }
        // Reset window controls only. Preserve the live library and user-authored records by identity.
        public Settings WindowDefaults()
        {
            var fresh=new Settings();
            fresh.dance.allowedApps=new List<string>(dance.allowedApps);
            return WithWindowControls(fresh);
        }
        public Settings WithWindowControls(Settings source)
        {
            var copy=(Settings)MemberwiseClone();
            copy.locked=source.locked;copy.pinned=source.pinned;copy.pass=source.pass;
            copy.tracking=source.tracking;copy.random=source.random;
            copy.edge=source.edge;copy.edgeHide=source.edgeHide;copy.anchor=source.anchor;
            copy.windowSitYOffset=source.windowSitYOffset;copy.windowSitCliffOffset=source.windowSitCliffOffset;
            copy.windowProne=source.windowProne;
            copy.headBlend=source.headBlend;copy.eyeBlend=source.eyeBlend;copy.spineBlend=source.spineBlend;
            copy.saver=source.saver;copy.large=source.large;
            copy.SetColors(source.theme,source.uiHueShift,source.uiSaturation);
            copy.wheelOrder=source.wheelOrder.ToArray();copy.blocked=new List<string>(source.blocked);
            copy.light=source.light;copy.feedback=source.feedback;copy.dance=source.dance;
            return copy;
        }
        // Stable command tags only. Contextual wardrobe and detach slots are inserted by the host.
        public static int[] DefaultWheel()=>new[]{7,8,5,1,9,2,10,11};
        public int[] wheelOrder=DefaultWheel();
        public bool SetWheelOrder(int[] order)
        {
            var standard=DefaultWheel();
            if(order==null || order.Length!=standard.Length || standard.Except(order).Any())return false;
            wheelOrder=order.ToArray();
            return true;
        }
        public string language="en";
        public static readonly int[] Timeouts={0,30,60,300,900,1800,2700,3600,5400,7200,9000,10800};
        public int saver;
        public LightOptions light=new();
        public FeedbackOptions feedback=new();
        public DanceSettings dance=new();
        public Reminders reminders=new();
        public MotionPools orbitMotions=new();
        public CharacterPreferences orbitPreferences=new();
        public BehaviorOptions behavior=new BehaviorOptions();
        public int version=2,x=int.MinValue,y,edge=3;
        public float demoZoom=1,anchor=.4f,demoFullness;
        public float headBlend=.7f,eyeBlend=1f,spineBlend=.5f;
        public float windowSitYOffset=-.02f,windowSitCliffOffset=-.12f;
        public bool windowProne;
        public bool pinned=true,pass=true,random,tracking=true;
        public string selected;
        public List<string> blocked=new List<string>();
        public List<Profile> library=new List<Profile>();
        public Profile Find(string id){
            foreach(var entry in library)if(entry.id==id)return entry;
            return null;
        }
        public Profile NewProfile(string hash,string preferredKey=null)
        {
            string key=(preferredKey??hash).ToLowerInvariant();
            // A new import of a previous version must not acquire another character's extensions.
            while(library.Any(p=>p.BindingKey==key))key=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
            return new Profile{id=hash,characterId=key};
        }
        public string Serialize()=>JsonConvert.SerializeObject(this);
        public static Settings Parse(string text)
        {
            try
            {
                var s=JsonConvert.DeserializeObject<Settings>(text);
                if(s==null || (s.version!=1 && s.version!=2) || s.blocked==null || s.library==null ||
                    s.library.Any(p=>p?.id==null || p.path==null || p.expressions==null)) return null;
                // v1 anchored near the feet, leaving no room for the lower legs.
                if(s.version==1) { s.anchor=.4f; s.version=2; }
                try{s.dialogue.Validate();}catch{s.dialogue=new();}
                s.behavior??=new BehaviorOptions();
                s.behavior.Normalize();
                if(!Words.Codes.Contains(s.language))s.language="en";
                if(!s.SetWheelOrder(s.wheelOrder))s.wheelOrder=DefaultWheel();
                s.SetColors(s.theme,s.uiHueShift,s.uiSaturation);
                // Profiles created before P13 already passed initial setup.
                if(!Newtonsoft.Json.Linq.JObject.Parse(text).ContainsKey("tutorialDone"))s.tutorialDone=true;
                s.blocked=s.blocked.Where(id=>!string.IsNullOrWhiteSpace(id) && id.Length<=255).Distinct().ToList();
                if(!Timeouts.Contains(s.saver))s.saver=0;
                (s.reminders??=new()).Normalize();
                (s.dance??=new()).Normalize();
                (s.feedback??=new()).Normalize();
                (s.light??=new()).Normalize();
                (s.orbitPreferences??=new()).Normalize();
                (s.orbitMotions??=new()).Normalize();
                var identities=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var hashes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var entry in s.library)
                {
                    entry.characterId=entry.BindingKey.ToLowerInvariant();
                    if(!hashes.Add(entry.id) || !identities.Add(entry.characterId) ||
                       (entry.characterId!=entry.id.ToLowerInvariant() &&
                        (entry.characterId.Length!=64 || !entry.characterId.All(Uri.IsHexDigit))))return null;
                    (entry.motions??=new()).Normalize();
                    entry.presets??=new();
                    (entry.preferences??=new()).Normalize();
                    entry.behavior?.Normalize();
                }
                s.anchor=Mathf.Clamp(s.anchor,.28f,.48f);
                s.demoZoom=Mathf.Clamp(s.demoZoom,.4f,1.15f);
                s.headBlend=Mathf.Clamp01(s.headBlend);
                s.eyeBlend=Mathf.Clamp01(s.eyeBlend);
                s.spineBlend=Mathf.Clamp01(s.spineBlend);
                s.windowSitYOffset=Mathf.Clamp(s.windowSitYOffset,-.1f,.1f);
                s.windowSitCliffOffset=Mathf.Clamp(s.windowSitCliffOffset,-.4f,.4f);
                s.edge=Mathf.Clamp(s.edge,0,3);
                foreach(var p in s.library) p.zoom=Mathf.Clamp(p.zoom,.4f,1.15f);
                return s;
            }
            catch(JsonException){return null;}
        }
    }

    static partial class MenuModel
    {
        static object Item(string title,string action=null,bool check=false,object children=null,bool literal=false)
            =>new {title,action,@checked=check,children,literal};
        public static string Describe(Settings s,AvatarInfo info,Profile current,string status,bool busy,HashSet<string> missing=null,bool interacting=false,Feeling feeling=Feeling.Calm,Func<string,string> localize=null,string meter="Off",int flags=0,bool manual=false,bool paused=false,int slot=0,int samples=0,bool ambient=false,object closet=null,int ensemble=1,bool building=false,string[] danceClips=null,string portraitFolder=null,bool following=false,bool scheduled=false,bool performing=false,bool waitingApp=false,string remoteTitle=null,int eventRevision=0,int voiceCount=0,bool canUndoSettings=false,string builtinName="Orbit",string builtinPath=null)
        {
            string L(string key)=>localize?.Invoke(key)??key;
            // Routing is independent of language, keyboard hints and user-provided names.
            var rows=new List<object>();
            void Add(string section,object node)=>rows.Add(new {section,node});
            void Expand(string section,object node)=>rows.Add(new {section,node,expand=true});
            Add("character",Item("Import VRM…","import"));
            var dance=s.dance;
            Add("character",Item("Character settings…    K","character"));
            var ensembleOptions=Item("Ensemble",children:new[]{
                Item("1 · Solo","group:1",ensemble==1 && !building),Item("3 · Trio","group:3",ensemble==3),
                Item("9 · Grid","group:9",ensemble==9)});
            Expand("dance",Item("Dance",children:new[]{
                Item((flags&1)==0?"System audio off":meter),
                Item("Manual dance","dance:manual",manual),
                Item("Pause","dance:pause",paused),Item("Stop","dance:stop"),
                Item("Next dance","dance:next"),Item("Cycle","dance:cycle",dance.cycle),
                Item("Dance partner",children:new[]{Item("Solo","partner:")}.Concat(s.library.Where(x=>x!=current).Select(x=>Item(x.name,"partner:"+x.id,literal:true))).ToArray()),
                Item("Automatic selection","dance:pin:-1",dance.pin<0),
                Item("Pin dance",children:Enumerable.Range(0,dance.count).Select(i=>Item($"#{i+1:00}","dance:pin:"+i,dance.pin==i)).ToArray()),
                Item($"#{slot+1:00}")
            }));
            Add("settings",Item("Chat settings","chatSettings"));
            Add("settings",Item("Dance settings",children:new[]{
                Item("Sync window dances","dance:sync",dance.sync),
                Item("Follow system audio","dance:listen",(flags&1)!=0),
                Item("When these apps run",children:Array.Empty<object>()),
                Item("Use VRMA queue","dance:queue",dance.queue),
                Item("Import dance…","vrma:Dance"),
                Item("Scan VRMA folder…","scanDance"),
                Item("Advanced",children:new[]{
                    Item("Retry capture","dance:retry"),
                    Item("Slots",children:new[]{4,8,12,16,20,24}.Select(i=>Item(i.ToString(),"dance:count:"+i,dance.count==i)).ToArray()),
                    Item("Threshold",children:new[]{5,10,20,50,100}.Select(i=>Item((i/1000f).ToString("F3"),"dance:threshold:"+i,Mathf.Approximately(dance.threshold,i/1000f))).ToArray()),
                    Item("Interval",children:new[]{5,10,15,30,60}.Select(i=>Item(i+" s","dance:interval:"+i,dance.interval==i)).ToArray()),
                    Item("Transition",children:new[]{3,5,10,20,30}.Select(i=>Item((i/10f)+" s","dance:transition:"+i,dance.transition==i/10f)).ToArray())})
            }));
            if(closet!=null)Expand("wardrobe",closet);
            Add("chat",Item("Chat    L","chat"));


            Add("settings",Item("Language",children:Words.Codes.Select((code,i)=>Item(Words.Names[i],"language:"+code,s.language==code)).ToArray()));
            Add("settings",Item("Theme","appearance"));
            Add("settings",Item("Quick start","tour"));
            Add("settings",Item("Reset settings","resetSettings"));
            Add("settings",Item("Large text","large",s.large));
            if(busy) Add("character",Item("Cancel import","cancel"));
            var portraits=new Dictionary<string,object>();
            var library=new List<object>();
            foreach(var entry in s.library){
                string action="select:"+entry.id;
                portraits[action]=new {binding=entry.BindingKey,file=entry.path,missing=!File.Exists(entry.path)};
                library.Add(Item(entry.name??Path.GetFileNameWithoutExtension(entry.path)??"VRM",action,entry==current,literal:true));
            }
            if(builtinPath!=null)portraits["demo"]=new {file=builtinPath,missing=!File.Exists(builtinPath)};
            library.Insert(0,Item(builtinName+"   ·   "+L("Built in"),"demo",current==null,literal:true));
            Add("character",Item("Characters",children:library));

            if(building)Add("character",Item("Loading…"));
            var libraryOptions=new List<object>{Item("Random on launch","random",s.random)};
            if(info!=null && current!=null && info.Channels.Count>0)
            {
                var channels=info.Channels.Where(c=>c.Kind==ChannelKind.Expression).Select(c=>
                    Item(c.Id,literal:true,children:new[]{0,25,50,75,100}.Select(v=>Item(v+"%","face:"+v+":"+c.Id,
                        (current.expressions.TryGetValue(c.Id,out var val)?val:0)==v/100f)).ToArray())).ToList();
                channels.Insert(0,Item("Edit sliders…    E","editor"));
                for(int i=1;i<=3;i++)
                {
                    var actions=new List<object>{Item("Save current mix","store:"+i)};
                    if(current.presets.ContainsKey(i))actions.Add(Item("Apply","recall:"+i));
                    channels.Insert(i,Item("Preset "+i,children:actions));
                }
                channels.Add(Item("Reset expressions","neutral"));
                Add("wardrobe",Item("Expressions",children:channels));
            }
            if(info!=null)libraryOptions.Add(Item("Model details",children:new[]{
                Item(info.Name,literal:true),Item(info.Format+"  ·  "+info.Author,literal:true),
                Item(info.Triangles.ToString("N0")+" "+L("tris")+"  ·  "+info.Channels.Count+" "+L("channels"),literal:true),
                Item(info.License,literal:true),Item(info.Source,literal:true)}));
            if(current!=null && !busy)libraryOptions.Add(Item("Update current VRM…","replace:"+current.id));
            libraryOptions.Add(ensembleOptions);
            libraryOptions.Add(Item("Save transparent PNG    J","portrait"));
            libraryOptions.Add(Item("Open captures folder","captures"));
            if(s.library.Count>0)libraryOptions.Add(Item("Remove from library",children:s.library.Select(entry=>
                Item((entry.name??"VRM")+" · "+Path.GetFileName(entry.path),"profile:"+entry.id,literal:true,children:new[]{
                    Item("Cancel","keepProfile"),Item("Remove from library","remove:"+entry.id)
                })).ToArray()));
            var b=current?.behavior??s.behavior;
            var prefs=current?.preferences??s.orbitPreferences;
            if(info!=null)libraryOptions.Add(AdaptationMenu(info));
            Add("character",Item("Manage library",children:libraryOptions));
            if(info!=null){
                Add("settings",HoverMenu(prefs,info));
            }
            Add("settings",Item("Performance",children:new[]{
                Item("Active frame limit"),
                Item("24 fps","fps:24",prefs.frameLimit==24),
                Item("30 fps","fps:30",prefs.frameLimit==30),
                Item("60 fps","fps:60",prefs.frameLimit==60),
                Item("Idle power saving · 15 FPS","idleSaver",prefs.idleSaver)
            }));
            Add("desktop",Item("Large view    V","stage"));
            Add("desktop",Item("Screen saver",children:Settings.Timeouts.Select(x=>Item(x==0?"Off":TimeSpan.FromSeconds(x).ToString(), "saver:"+x,s.saver==x)).ToArray()));
            Add("settings",Item("Reminders & messages…    R","reminders"));
            Add("chat",Item("Countdown","countdown"));
            Add("chat",Item("Show message","say"));
            Add("chat",Item("Dismiss reminder","dismiss"));
            var light=s.light;
            object Levels(string title,string key,int[] steps,int current,string suffix)=>Item(title,children:steps.Select(i=>Item(i+suffix,"light:"+key+":"+i,i==current)).ToArray());
            Add("wardrobe",Item("Lighting & quality",children:new[]{
                Item("Match desktop color","light:ambient",(flags&2)!=0),
                Item(ambient?"Sampling desktop":(flags&2)!=0?"Manual fallback":"Manual lighting"),
                Item("Day and night","light:day",light.daylight),
                Item("Advanced",children:new[]{
                    Levels("Intensity","intensity",new[]{0,35,50,78,100,125,150,200},Mathf.RoundToInt(light.intensity*100),"%"),
                    Levels("Hue","hue",Enumerable.Range(0,12).Select(x=>x*30).ToArray(),Mathf.RoundToInt(light.hue*360),"°"),
                    Levels("Saturation","saturation",new[]{0,10,25,50,75,100},Mathf.RoundToInt(light.saturation*100),"%"),
                    Item("Quality",children:new[]{"Low","Balanced","High"}.Select((x,i)=>Item(x,"light:preset:"+i,i==(light.samples==8?2:light.samples>=4?1:0))).ToArray()),
                    Item("Bloom","light:bloom",light.bloom),Item("Ambient occlusion","light:ao",light.ao),
                    Levels("MSAA","msaa",new[]{1,2,4,8},light.samples,"×"),
                    Item(samples>0?$"GPU · {samples}× MSAA":"GPU · —")}),Item("Reset lighting","light:reset")
            }));
            var fx=s.feedback;
            Add("settings",Item("Character messages","messages"));
            Add("settings",Item("Voice & effects",children:new[]{
                Item("Choose voice folder…","pickVoice"),Item("Reload voices",prefs.voicePath==null?null:"fx:reload"),
                Item("Restore voice pack","fx:restore",prefs.restoreVoice),Item("Test voice","fx:test"),Item("Unload voices","fx:unload")
            }));
            Add("settings",Item("Sound effects","fx:sound",fx.effects));
            Add("settings",Item("Sparkles",children:new[]{"Off","Rose","Ice","Gold"}.Select((x,i)=>Item(x,"fx:theme:"+i,i==fx.theme)).ToArray()));
            Add("settings",Item("Pointer trail","fx:trail",fx.trail));
            Expand("actions",Item("Food & toys",children:new[]{
                Item("Berry smoothie    F","prop:Smoothie"),Item("Strawberry cake    C","prop:Cake"),
                Item("Bouncy ball    B","prop:Ball"),Item("Put away    Esc","prop:None"),
                Item((prefs.propPath==null?"Custom prop":Path.GetFileName(prefs.propPath))+"    T",string.IsNullOrEmpty(prefs.propPath)?null:"useCustom",literal:prefs.propPath!=null)
            }));
            var propOptions=new List<object>{Item("Import prop (GLB)…    G","pickGlb"),Item("Custom prop is a toy","propToy",prefs.propToy)};
            if(!string.IsNullOrEmpty(prefs.propPath)){
                propOptions.Add(Item(Path.GetFileName(prefs.propPath),"useCustom",literal:true));
                propOptions.Add(Item("Forget custom prop","forgetProp"));
            }
            Add("settings",Item("Prop settings",children:propOptions));
            Expand("actions",Item("Actions",children:new[]{
                Item("Pet / hold hands    I","interact",interacting),Item("Next pose    N","nextPose"), Item("Smile    H","smile"),
                Item("Walk",children:new[]{Item("Walk left    A","walkLeft"),Item("Walk right    D","walkRight")}),
                Item("Sleep    S","sleep"),Item("Wake / Stop    W","wake")
            }));
            var bank=current?.motions??s.orbitMotions;
            var entries=bank.items;
            Add("motions",Item("Manage motions…    P","studio"));
            var pools=new List<object>();
            foreach(var group in PoolPlayer.Groups)
            {
                var actions=new List<object>{Item("Import VRMA…","vrma:"+group)};
                actions.Add(Item("Playback order",children:Enum.GetValues(typeof(PoolOrder)).Cast<PoolOrder>().Select(order=>
                    Item(order.ToString(),"order:"+group+":"+order,bank.Order(group)==order)).ToArray()));
                for(int i=0;i<entries.Count;i++)
                {
                    var entry=entries[i];
                    if(entry.group!=group)continue;
                    string label=(entry.alias??Path.GetFileName(entry.path))+(missing?.Contains(entry.path)==true?" ("+L("Missing")+")":"");
                    int index=i;
                    actions.Add(Item(label,literal:true,children:new[]{
                        Item(entry.path),Item("Enabled","toggleMotion:"+i,entry.enabled),
                        Item("Weight",children:Enumerable.Range(1,10).Select(w=>Item(w.ToString(),"weight:"+index+":"+w,entry.weight==w)).ToArray()),
                        Item("Move to first","firstMotion:"+i),Item("Remove","removeMotion:"+i)
                    }));
                    if(group==Activity.Dance){
                        actions.Add(Item("Choose audio…","media:"+index));
                        if(!string.IsNullOrEmpty(entry.media))actions.Add(Item("Clear","media:"+index+":"));
                    }
                }
                pools.Add(Item(group.ToString(),children:actions));
            }
            pools.Add(Item("Reload files","reloadMotions"));
            Add("motions",Item("Motion pools",children:pools));
            Expand("motions",Item("Behavior",children:new[]{
                Item("Entrance bow","entrance",b.entrance),
                Item("Drag sway","sway",b.sway),
                Item("Hair inertia","inertia",b.inertia),
                Item("Walk speed",children:new[]{1,1.5f,2.5f,3.5f}.Select(v=>Item((v*100)+" px/s","speed:"+(int)(v*100),Mathf.Approximately(b.windowSpeed,v))).ToArray()),
                Item("Idle pose interval",children:new[]{5,10,20,30}.Select(v=>Item(v+" s","interval:"+v,b.idleSwitchTime==v)).ToArray()),
                Item("Auto sleep",children:new[]{0,30,60,120,300}.Select(v=>Item(v==0?"Off":v+" s","timeout:"+v,v==0?!b.enableSleep:b.sleepTimer==v && b.enableSleep)).ToArray()),
                Item("Masculine stance","masculine",b.masculine)
            }));
            Add("motions",Item("Parameters    U","tuning"));
            if(info!=null && (info.Features&Feature.Humanoid)!=0)Add("motions",RigMenu(prefs.rig,info));
            Add("settings",Item("Track pointer","track",s.tracking));
            Add("settings",Item("Always on top","pin",s.pinned));
            Add("settings",Item("Wander","wander",b.enableLocomotion));
            Add("desktop",Item("Lock position","lock",s.locked));
            Add("desktop",Item("Click through clear areas","pass",s.pass));
            if(info!=null && (info.Features&Feature.Humanoid)!=0)Add("desktop",Item("Snap to window",children:new[]{"Off","Top","Bottom","Nearest"}.Select((v,i)=>Item(v,"edge:"+i,s.edge==i)).ToArray()));
            if(info!=null && (info.Features&Feature.Humanoid)!=0)Add("desktop",Item("Find nearby window","nearby",prefs.nearbySeat));
            if(info!=null && (info.Features&Feature.Humanoid)!=0)Add("desktop",Item("Window pose",children:new[]{
                Item("Sit on window","windowPose:sit",!s.windowProne),
                Item("Lie prone on window","windowPose:prone",s.windowProne)
            }));
            if(info!=null && (info.Features&Feature.Humanoid)!=0)Add("desktop",Item("Seat position",children:new[]{
                Item("Snap anchor",children:new[]{28,32,35,40,45,48}.Select(v=>Item(v+"%","anchor:"+v,Mathf.Approximately(s.anchor,v/100f))).ToArray()),
                Item("Seat height",children:new[]{-8,-6,-4,-2,0,2,4,6,8}.Select(v=>Item((-v).ToString("+0;-0;0")+"%","height:"+v,Mathf.Approximately(s.windowSitYOffset,v/100f))).ToArray()),
                Item("Seat depth",children:new[]{-24,-18,-12,-6,0,6,12}.Select(v=>Item((v/100f).ToString("0.00"),"depth:"+v,Mathf.Approximately(s.windowSitCliffOffset,v/100f))).ToArray())
            }));
            Add("desktop",Item("Hide at screen edge","fold"));
            Add("desktop",Item("Hide for apps",children:Array.Empty<object>()));
            Add("desktop",Item("Hide / Show","hide"));
            Add("desktop",Item("Return to main screen","reset"));
            // A transient gesture hint should not turn into a disabled settings row.
            if(!string.IsNullOrEmpty(status) && status!="Drag to move · Right-click for menu" &&
               status!="Put away" && status!="Drag to move" && status!="Touch the ball to bounce" &&
               status!="Bring food to the face" && status!="Motion pools ready")
                Add("settings",Item(L(status),literal:true));
            return JsonConvert.SerializeObject(new {rows,portraits,shortcuts=DesktopHotkeys.Bindings,portraitFolder,s.edgeHide,s.uiHueShift,s.uiSaturation,s.theme,s.language,s.large,canUndoSettings,eventRevision,prefs.messages,voiceCount,s.reminders.bubbles,following,scheduled,performing,waitingApp,remoteTitle,dance.allowedApps,currentKey=current==null?"demo":"select:"+current.id,builtinName,currentName=current?.name??info?.Name??builtinName,s.wheelOrder,personality=L(prefs.personality.ToString()),motionCount=entries.Count,
                fullness=Mathf.RoundToInt((current?.fullness??s.demoFullness)*100),
                propName=string.IsNullOrEmpty(prefs.propPath)?null:Path.GetFileNameWithoutExtension(prefs.propPath),
                chatModel=s.dialogue?.model,
                speechMode=s.dialogue?.voice??0,linked=s.dialogue?.minecraft==true || s.dialogue?.discord==true,
                zoom=Mathf.RoundToInt((current?.zoom??s.demoZoom)*100),s.blocked,s.locked,busy,danceClips,slot,triangles=info?.Triangles,format=info?.Format,fps=prefs.frameLimit,voice=Mathf.RoundToInt(fx.voice*100),effect=Mathf.RoundToInt(fx.effect*100),
                menu=Mathf.RoundToInt(fx.menu*100),ttsVolume=Mathf.RoundToInt((s.dialogue?.volume??1)*100)},new JsonSerializerSettings{NullValueHandling=NullValueHandling.Ignore});
        }
    }
}
