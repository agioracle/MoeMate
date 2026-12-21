using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        FileStream instanceLease;
        readonly List<AvatarHost> guests=new();
        AvatarHost loadingGuest;
        Vrm.VrmaClip ensembleClip;
        float ensembleError;
        int ensembleSamples;
        int groupTicket,groupSize=1,overruns;
        bool buildingGroup,constrained,measuring;
        double groupDelay;
        // Unity can change persistentDataPath after another build creates a company/product folder.
        public static string MacProfileRoot(string support)
        {
            var stable=Path.Combine(support,"org.moemate.desktop");
            var legacy=Path.Combine(support,"MoeMate","MoeMate");
            bool HasSettings(string path)=>File.Exists(Path.Combine(path,"desktop.json")) || File.Exists(Path.Combine(path,"desktop.json.bak"));
            return !HasSettings(stable) && HasSettings(legacy)?legacy:stable;
        }
        static string ProfileRoot()
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            string home=Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            if(!string.IsNullOrEmpty(home))return MacProfileRoot(Path.Combine(home,"Library","Application Support"));
#endif
            return Application.persistentDataPath;
        }
        string parentDirectory;
        int windowSlot;
        bool ReserveInstance(ref string dir)
        {
            string name=Argument("-instance");
            if(name!=null){
                if(!EnsembleBudget.ValidName(name))return false;
                dir=Path.Combine(dir,"Instances",name);
            }else if(Environment.GetCommandLineArgs().Contains("-instance"))return false;
            if(Environment.GetCommandLineArgs().Contains("-petWindow")){
                if(!int.TryParse(Argument("-petWindow"),out windowSlot) || windowSlot<1 || windowSlot>8)return false;
                parentDirectory=dir;
                dir=Path.Combine(dir,"Windows",windowSlot.ToString());
            }
            try{
                Directory.CreateDirectory(dir);
                instanceLease=new FileStream(Path.Combine(dir,"player.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite);
                instanceLease.Lock(0,1);
                return true;
            }catch(IOException){instanceLease?.Dispose();return false;}
        }
        // A window gets model references only. Never inherit chat credentials, listeners or capture settings.
        void SeedWindow()
        {
            if(parentDirectory==null)return;
            var main=AtomicFile.Read(Path.Combine(parentDirectory,"desktop.json"),Settings.Parse,out _);
            if(!File.Exists(file)){
                settings.language=main.language;settings.SetColors(main.theme,main.uiHueShift,main.uiSaturation);settings.large=main.large;
            }
            foreach(var item in main.library){
                var local=settings.Find(item.id);
                if(local==null){
                    local=settings.library.Find(p=>p.BindingKey==item.BindingKey);
                    if(local==null){
                        local=settings.NewProfile(item.id,item.BindingKey);
                        settings.library.Add(local);
                    }
                    if(settings.selected==local.id)settings.selected=item.id;
                    local.id=item.id;local.name=item.name;local.path=item.path;
                }else if(!File.Exists(local.path))local.path=item.path;
            }
        }
        void ClearGroup()
        {
            groupTicket++;recovery=0;ensembleClip=null;ensembleError=0;ensembleSamples=0;
            loadingGuest?.Dispose();loadingGuest=null;
            foreach(var g in guests)g.Dispose();
            guests.Clear();groupSize=1;overruns=0;buildingGroup=constrained=false;
        }
        async void SetGroup(int count)
        {
            if(busy || slot.Current==null || count!=1 && count!=3 && count!=9)return;
            ClearGroup();
            if(count==1){status="Solo";Refresh();return;}
            int ticket=groupTicket;
            buildingGroup=true;status="Loading ensemble";Refresh();
            try{
                var paths=settings.library.Where(p=>p!=profile && Available(p.path,"model") && File.Exists(p.path) && UnityHost.AvatarFactory.CanLoad(p.path,GetComponent<Camera>())).Select(p=>p.path)
                    .Append(slot.Current.Info.Source).ToArray();
                var camera=GetComponent<Camera>();
                for(int i=0;i<count-1;i++){
                    var guest=loadingGuest=UnityHost.AvatarFactory.Create(camera,slot.Current);
                    var model=await CurrentModel(paths[i%paths.Length]);
                    if(!this || ticket!=groupTicket || !await guest.SwitchAsync(model) || !this || ticket!=groupTicket)return;
                    guest.Current.SetVisible(false);
                    guests.Add(guest);loadingGuest=null;
                    var prefs=settings.Find(guest.Current.Info.Fingerprint);
                    if(prefs!=null){
                        foreach(var channel in guest.Current.Info.Channels)
                            if(prefs.expressions.TryGetValue(channel.Id,out var value))guest.Current.Set(channel,value);
                        if(guest.Current is IAvatarWardrobe wardrobe){
                            var look=CopyLook(prefs.preferences.wardrobe.current);
                            var scope=bindings;
                            string identity=prefs.BindingKey;
                            if(scope!=null)await System.Threading.Tasks.Task.Run(()=>scope.ResolveOutfit(look,identity));
                            if(!this || ticket!=groupTicket)return;
                            await wardrobe.Wear(look);
                            if(!this || ticket!=groupTicket)return;
                        }
                    }
                }
                foreach(var g in guests)g.Current.SetVisible(true);
                groupSize=count;buildingGroup=false;status="Ensemble · "+count;Refresh();
            }catch(Exception e){
                if(!this || ticket!=groupTicket)return;
                ClearGroup();status="Ensemble failed · "+e.GetType().Name;Refresh();
            }
        }
        void ApplyGroup(ref AvatarFrame frame)
        {
            if(groupSize==1){groupDelay=0;slot.Current.ApplyFrame(frame);return;}
            double start=Time.realtimeSinceStartupAsDouble;
            float aspect=GetComponent<Camera>().aspect;
            EnsembleBudget.Place(ref frame,0,groupSize,aspect);
            slot.Current.ApplyFrame(frame);
            var next=frame.DanceClip?(linkedPlayback?boundClip:pools?.ActiveClip):null;
            if(next!=ensembleClip){
                ensembleClip=next;
                var list=new List<Vrm.VrmaClip>();
                if(next!=null)list.Add(next);
                foreach(var actor in guests){
                    if(actor.Current is not IAvatarMotionBank bank)continue;
                    bank.Bind(Activity.Dance,list);
                    if(next==null)actor.Current.Stop(.2f);
                    else actor.Current.Play("Dance",0,true,linkedPlayback ? .12f : pools.DanceFade);
                }
            }
            var shared=frame;
            shared.Mouth=shared.MouthWide=shared.MouthRound=0;
            shared.PreviewRole=0;shared.Speech=default;shared.Touching=false;shared.HoverRegion=null;shared.DanceClip=ensembleClip!=null;
            for(int i=0;i<guests.Count;i++){
                EnsembleBudget.Place(ref shared,i+1,groupSize,aspect);
                if(i==guests.Count-1)groupDelay=(Time.realtimeSinceStartupAsDouble-start)*1000;
                var guest=guests[i].Current;
                shared.Rig=settings.Find(guest.Info.Fingerprint)?.preferences.rig;
                guest.ApplyFrame(shared);
                if(measuring && shared.DanceClip && guest is IAvatarDanceTime other && slot.Current is IAvatarDanceTime lead){
                    ensembleSamples++;
                    ensembleError=Mathf.Max(ensembleError,1000*Mathf.Abs(other.Time-lead.Time));
                }
            }
            double cost=(Time.realtimeSinceStartupAsDouble-start)*1000;
            double budget=1000d/EnsembleBudget.Limit(groupSize,60,false);
            overruns=Math.Clamp(overruns+(cost>budget*.75 || Time.unscaledDeltaTime*1000>budget*1.45?2:-1),0,20);
            if(!constrained && overruns>=12){constrained=true;recovery=0;}
            if(constrained && cost<budget*.4 && Time.unscaledDeltaTime*1000<75 && ++recovery>=150){
                constrained=false;overruns=0;recovery=0;
            }else if(cost>=budget*.4 || Time.unscaledDeltaTime*1000>=75)recovery=0;
        }
        int recovery;
        IEnumerator MeasureSwitches()
        {
            if(!int.TryParse(Argument("-swapCheck"),out int count) || count<2 || count>100 || settings.library.Count<2){
                Application.Quit(7);yield break;
            }
            while(busy || poolBusy || wearBusy)yield return null;
            if(profile!=settings.library[0]){Application.Quit(8);yield break;}
            for(int i=-4;i<count;i++){
                var next=settings.library[(i&1)==0?1:0];
                var started=Time.realtimeSinceStartupAsDouble;
                Load(next.path);
                while(busy || poolBusy || wearBusy)yield return null;
                if(profile!=next){Debug.LogError("Unexpected model");Application.Quit(9);yield break;}
                yield return new WaitForEndOfFrame();
                double ms=(Time.realtimeSinceStartupAsDouble-started)*1000;
                if(i==-1 || i==count-1 || (i+1)%10==0){
                    yield return Resources.UnloadUnusedAssets();
                    GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
                    yield return new WaitForSecondsRealtime(1);
                }
                Debug.Log($"Swap result {i+1} model={profile.id.Substring(0,10)} ms={ms:F2} bytes={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()}");
                if(i==-1 || i==count-1 || (i+1)%10==0)yield return new WaitForSecondsRealtime(2);
            }
            Application.Quit();
        }
        IEnumerator MeasureGroup()
        {
            if(!int.TryParse(Argument("-ensembleCheck"),out int count) || count!=1 && count!=3 && count!=9){Application.Quit(4);yield break;}
            while(busy || poolBusy || wearBusy)yield return null;
            if(profile==null){Debug.LogError("Expected imported VRM");Application.Quit(5);yield break;}
            SetGroup(count);
            while(buildingGroup)yield return null;
            if(groupSize!=count){Debug.LogError(status);Application.Quit(6);yield break;}
            measuring=true;
            danceManual=true;
            yield return new WaitForSecondsRealtime(2);
            Debug.Log($"Ensemble ready count={count} {host.Diagnostics}");
            var dt=new List<double>(2048);
            var skew=new List<double>(2048);
            int slow=0;
            double start=Time.realtimeSinceStartupAsDouble,prev=start;
            int duration=int.TryParse(Argument("-ensembleSeconds"),out int seconds)?Math.Clamp(seconds,5,28800):12;
            double report=start+60;
            while(prev-start<duration){
                if(prev>=report){
                    Debug.Log($"Ensemble heartbeat frames={dt.Count} elapsed={prev-start:F1} coverage={host.Coverage}");
                    report+=60;
                }
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                dt.Add((now-prev)*1000);skew.Add(groupDelay);
                if(constrained)slow++;
                prev=now;
            }
            dt.Sort();skew.Sort();
            double P(List<double> list,double p)=>list[(int)Math.Ceiling(list.Count*p)-1];
            var result=new {count,frames=dt.Count,fps=dt.Count/(prev-start),p95=P(dt,.95),p99=P(dt,.99),
                applySkew95=P(skew,.95),ensembleError,ensembleSamples,slow,cap=Application.targetFrameRate,coverage=host.Coverage,
                memory=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),
                models=new[]{slot.Current.Info.Fingerprint}.Concat(guests.Select(g=>g.Current.Info.Fingerprint)).Select(id=>id.Substring(0,10)).ToArray()};
            Debug.Log("Ensemble result "+JsonConvert.SerializeObject(result));
            measuring=false;ClearGroup();Application.Quit();
        }
    }
}
