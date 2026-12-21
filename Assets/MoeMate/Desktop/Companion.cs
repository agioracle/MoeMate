using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion : MonoBehaviour
    {
        AvatarHost slot;
        Behavior behavior;
        Temperament temperament;
        CharacterPreferences Prefs=>profile?.preferences??settings.orbitPreferences;
        BehaviorOptions Options=>profile?.behavior??settings.behavior;
        PoolPlayer pools;
        int poolTicket;
        MotionPools CurrentPools=>profile?.motions??settings.orbitMotions;
        async void LoadPools(string action="reloadMotions",string arg="")
        {
            if(slot.Current==null || busy || poolBusy){Studio(true);return;}
            var owner=slot.Current;
            int ticket=++poolTicket;
            poolBusy=true;
            try
            {
                var data=JsonConvert.DeserializeObject<MotionPools>(JsonConvert.SerializeObject(CurrentPools));
                string importing=null;
                if(action=="danceFolder")
                {
                    int added=await System.Threading.Tasks.Task.Run(()=>data.ScanDance(arg));
                    if(added==0)throw new InvalidDataException("No new VRMA files or queue full");
                }
                else if(action=="motion")
                {
                    int sep=arg.IndexOf(':');
                    importing=arg.Substring(sep+1);
                    if(!string.Equals(Path.GetExtension(importing),".vrma",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Select a .vrma file");
                    data.Add(Enum.Parse<Activity>(arg.Substring(0,sep)),importing);
                }
                else if(action=="arrange" || action=="tune")
                {
                    int[] values=Array.ConvertAll(arg.Split(':'),int.Parse);
                    if(action=="arrange")data.Move(values[0],values[1]);
                    else
                    {
                        var entry=data.items[values[0]];
                        entry.speed=values[1];entry.fade=values[2];entry.loop=values[3]!=0;
                        if(values.Length==6){entry.layer=(MotionLayer)values[4];entry.chain=values[5]!=0;}
                        data.Normalize();
                    }
                }
                else if(action=="order" || action=="weight")
                {
                    var fields=arg.Split(':');
                    if(action=="weight")data.items[int.Parse(fields[0])].weight=Math.Clamp(int.Parse(fields[1]),1,10);
                    else data.orders[Enum.Parse<Activity>(fields[0])]=Enum.Parse<PoolOrder>(fields[1]);
                }
                else if(action!="reloadMotions")
                {
                    int i=int.Parse(arg);
                    var item=data.items[i];
                    if(action=="toggleMotion")item.enabled=!item.enabled;
                    else
                    {
                        data.items.RemoveAt(i);
                        if(action=="firstMotion")data.items.Insert(0,item);
                    }
                }
                var next=new PoolPlayer();
                var scope=bindings;
                string identity=profile?.BindingKey;
                await next.ReadAsync(data,importing,path=>scope==null?path:scope.Resolve(path,"motion",identity));
                if(!this || ticket!=poolTicket || owner!=slot.Current)return;
                next.Bind(owner);
                if(partner.Current!=null)next.Bind(partner.Current);
                pools=next;
                CurrentPools.items=data.items;
                CurrentPools.orders=data.orders;
                if(action!="reloadMotions")Save();
                status=next.Missing.Count>0?$"{next.Missing.Count} unavailable motion files":"Motion pools ready";
                if(trace)Debug.Log($"Motion bank entries={data.items.Count} missing={next.Missing.Count}");
            }
            catch(Exception e)
            {
                if(!this || ticket!=poolTicket)return;
                status="Motion import failed · "+e.Message;
                Debug.LogWarning(status);
            }
            finally
            {
                if(this && ticket==poolTicket){poolBusy=false;Refresh();Studio(true);}
            }
        }
        void Studio(bool refresh=false)
        {
            if(slot.Current==null)return;
            var rows=CurrentPools.items.Select(x=>new{title=x.Title,x.author,x.media,
                group=x.group.ToString(),x.enabled,x.weight,x.speed,x.fade,x.loop,x.layer,x.chain,
                missing=pools?.Missing.Contains(x.path)==true}).ToArray();
            Panels.Studio(JsonConvert.SerializeObject(rows),refresh);
        }
        bool interacting,editing;
        void EditFace(bool refresh=false)
        {
            if(profile==null)return;
            var channels=slot.Current.Info.Channels.Where(c=>c.Kind==ChannelKind.Expression)
                .Select(c=>new{id=c.Id,value=profile.expressions.TryGetValue(c.Id,out float v)?v:0}).ToArray();
            if(channels.Length==0)return;
            editing=true;
            Panels.Expressions(JsonConvert.SerializeObject(channels),refresh);
        }
        bool poolBusy;
        bool walking;
        float targetSum,solvedSum;
        int samples;
        string touch="none";
        float dragHold,travel;
        int previousVariant=-1;
        Activity previousActivity,feedbackState;
        void ResetBehavior()
        {
            if(walking)Window.Walk(0);
            walking=false; travel=dragHold=0; previousVariant=-1;
            behavior=new Behavior(Options,Environment.TickCount);
            temperament=new Temperament(Prefs);
            sleepBias=0;host.FrameSleep=false;previewRole=-1;touch="none";logged=Gesture.None;
        }
        MacHost host;
        Settings settings;
        Profile profile;
        readonly SettingsStore storage=new();
        string file,marker,demo,status="Starting…",probe;
        string builtinName="Orbit",fallback;
        bool busy,ready;
        int revision,loadTicket;
        float last,sleepBias;
        int lastCount;
        bool wasDragging;
        bool trace;
        int benchFps;
        static string Argument(string name)
        {
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,name);
            return i>=0 && i+1<args.Length?args[i+1]:null;
        }
        IEnumerator Start()
        {
            Application.runInBackground=true;
            AudioSettings.OnAudioConfigurationChanged+=MediaDeviceChanged;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=30;
            var camera=GetComponent<Camera>();
            props=new PropView(camera);
            camera.useOcclusionCulling=false;
            camera.orthographic=true;
            camera.orthographicSize=1;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;
            camera.allowHDR=false;
            camera.allowMSAA=false;
            camera.transform.SetPositionAndRotation(Vector3.forward*4,Quaternion.Euler(0,180,0));
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.5f,.53f,.59f);
            var light=keyLight=FindFirstObjectByType<Light>();
            if(light) {light.transform.rotation=Quaternion.Euler(32,155,0); light.intensity=.78f;light.shadows=LightShadows.None;}
            partner=UnityHost.AvatarFactory.Create(camera);
            slot=UnityHost.AvatarFactory.Create(camera);
            host=gameObject.AddComponent<MacHost>();
            bool vrm=UnityHost.AvatarFactory.IsAvailable("vrm");
            fallback=demo=Path.Combine(Application.streamingAssetsPath,vrm?"Orbit.vrm":"Puff.moe2d");
            builtinName=vrm?"Orbit":"Puff";
            string local=Path.Combine(Application.streamingAssetsPath,"LocalDefault","Avatar.vrm");
            if(vrm && File.Exists(local)){
                demo=local;
                builtinName="Built in";
                string name=Path.Combine(Path.GetDirectoryName(local),"Name.txt");
                try {
                    if(File.Exists(name) && new FileInfo(name).Length<=1024){
                        string title=File.ReadAllText(name).Trim();
                        if(!string.IsNullOrWhiteSpace(title))builtinName=title;
                    }
                } catch(IOException e){Debug.LogWarning(e.Message);}
                catch(UnauthorizedAccessException e){Debug.LogWarning(e.Message);}
            }
            trace=Environment.GetCommandLineArgs().Contains("-desktopTrace");
            if(trace && int.TryParse(Argument("-benchFPS"),out int cap) && (cap==24 || cap==60))benchFps=cap;
            probe=Argument("-moeProbe");
            string dir=probe==null?ProfileRoot():Path.Combine(Application.temporaryCachePath,"MoeMateProbe",Path.GetFileName(probe));
            if(trace)dir=Path.Combine(Application.temporaryCachePath,"MoeMateDesktopQA");
            if(!ReserveInstance(ref dir)){Debug.LogError("Invalid or busy MoeMate instance");Application.Quit(3);yield break;}
            file=Path.Combine(dir,"desktop.json");
            marker=file+".loading";
            settings=storage.Load(file,out bool recovered);
            if(storage.Restored!=null)Debug.LogWarning("Recovered settings groups: "+storage.Restored);
            Application.lowMemory+=LowMemory;
            SeedWindow();
            StartDialogue();StartFeedback();host.Quality(Lighting);
            bool safe=recovered || File.Exists(marker);
            if(safe) { settings.selected=null; settings.random=false; }
            yield return null;
#if (UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN) && !UNITY_EDITOR
            for(int i=0;i<90 && !Window.StartWindow(settings.x,settings.y);i++) yield return null;
#endif
            ResetBehavior();
            ApplyStyle();ready=true;
            var selected=settings.Find(settings.selected);
            if(settings.random && settings.library.Count>0)
                selected=settings.library[UnityEngine.Random.Range(0,settings.library.Count)];
            if(!safe)ReadCatalog();
            var initial=windowSlot>0 && Argument("-windowModel") is string id
                ? settings.Find(id)?.path??demo : Argument("-vrm")??selected?.path??demo;
            var expected=windowSlot>0?Argument("-windowModel"):Argument("-vrm")==null?selected?.id:null;
            Load(safe?demo:initial,safe,initial==demo || safe?null:expected);
            if(probe!=null) StartCoroutine(Probe());
            else if(trace && Argument("-swapCheck")!=null)StartCoroutine(MeasureSwitches());
            else if(trace && Argument("-ensembleCheck")!=null)StartCoroutine(MeasureGroup());
            if(Argument("-prop")!=null || Argument("-vrma")!=null || (trace && Argument("-motionCheck")!=null))
                StartCoroutine(LaunchMotion());
        }

        Settings priorControls;
        void ResetControls(bool undo)
        {
            if(busy || (undo && priorControls==null))return;
            var before=settings;
            settings=undo?before.WithWindowControls(priorControls):before.WindowDefaults();
            if(!TrySave()){settings=before;Refresh();Window.Command(22);return;}
            priorControls=undo?null:before;
            UpdateControls();
            if(trace)Debug.Log("Window controls restored undo="+undo);
        }
        void UpdateControls()
        {
            if(stage!=0)SetStage(0);
            if(senseFlags!=0)Sense(0);
            dancePaused=danceManual=false;startAt=0;nextSend=linkPoll=0;
            host.Quality(Lighting);nextLight=0;UpdateLights();
            ApplyVolumes();if(reader)reader.volume=Chat.volume;sparks.Clear();
            ApplyStyle();Refresh();Window.Command(21);
        }
        void Save()=>TrySave();
        bool TrySave()
        {
            try {storage.Save(file,settings);return true;}
            catch(Exception e) {status="Not saved · "+e.Message;Debug.LogWarning(status);return false;}
        }
        void Character(bool refresh)
        {
            if(slot.Current==null)return;
            Panels.Character(JsonConvert.SerializeObject(new{
                name=slot.Current.Info.Name,avatarId=profile?.id,avatarFile=profile?.path,
                canResize=!busy && !wearBusy && slot.Current is IAvatarWardrobe,
                chibi=Closet.current.body==30 && Closet.current.head==270 && Closet.current.legs==60,
                summary=$"{Tr(temperament.Feeling.ToString())} · {Tr("Bond")} {Prefs.bond:P0} · {Tr("Fullness")} {life.Fullness:P0}",
                personality=Prefs.personality.ToString(),
                autonomous=Options.autonomous,autoFace=Options.autoExpressions,night=Prefs.nightRest
            }),refresh);
        }
        void Refresh()
        {
            host.AvatarFeatures=slot.Current?.Info.Features??Feature.None;
            host.Menu(MenuModel.Describe(settings,slot.Current?.Info,profile,status,busy,pools?.Missing,interacting,temperament?.Feeling??Feeling.Calm,Tr,meter,senseFlags,danceManual,dancePaused,dance.Pose.slot,host.RenderSamples,ambientReady,ClosetMenu(),groupSize,buildingGroup,pools?.DanceTitles(),PortraitFolder,following,startAt!=0,dance.Playing,WaitingApp,remoteTitle,revision,voices.Count,priorControls!=null,builtinName,demo),settings);
            Character(true);
            ShowTuning(false);
        }
        void Forget(Profile removed)
        {
            settings.library.Remove(removed);
            DeletePortrait(removed);
        }
        void DeletePortrait(Profile removed)
        {
            var cached=GalleryFile(removed.id);
            if(removed.id!=null && File.Exists(cached)){
                try { File.Delete(cached); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){Debug.LogWarning(e.Message);}
            }
        }
        async void Load(string path,bool safe=false,string expected=null,Profile forget=null,Profile replace=null)
        {
            int ticket=++loadTicket;
            slot.Cancel();
            bool committed=false;
            double started=Time.realtimeSinceStartupAsDouble;
            busy=true; status="Loading model…";Refresh();
            try
            {
                try { File.WriteAllText(marker,"loading"); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException) {Debug.LogWarning(e.Message);}
                Profile upgraded=null;
                if(Managed(path)){
                    var pack=bindings.Find(path,"model",null)??throw new InvalidDataException("Model pack unavailable");
                    var original=path;
                    var directory=PackRoot;
                    path=await System.Threading.Tasks.Task.Run(()=>pack.Resolve(directory));
                    if(!this || ticket!=loadTicket)return;
                    if(path!=original && replace==null){
                        upgraded=settings.library.FirstOrDefault(p=>p.path==original);
                        replace=upgraded;
                    }
                    expected=pack.sha256.ToUpperInvariant();
                }
                Profile prepared=null;
                bool switched=await slot.SwitchAsync(path,candidate=>{
                    var meta=candidate.Info;
                    if(expected!=null && meta.Fingerprint!=expected)
                        throw new InvalidDataException("Model fingerprint mismatch");
                    if(path==demo)return;
                    prepared=settings.Find(meta.Fingerprint);
                    if(replace!=null && (replace!=profile && replace!=upgraded || !settings.library.Contains(replace) ||
                        prepared!=null && prepared!=replace))
                        throw new InvalidDataException("Already in library");
                    prepared??=replace??settings.NewProfile(meta.Fingerprint);
                    if(prepared.behavior==null && !settings.library.Contains(prepared))
                        prepared.behavior=JsonConvert.DeserializeObject<BehaviorOptions>(JsonConvert.SerializeObject(settings.behavior));
                    foreach(var channel in meta.Channels)
                        if(prepared.expressions.TryGetValue(channel.Id,out var value))candidate.Set(channel,value);
                },candidate=>{
                    if(safe)return;
                    if(candidate is IAvatarFirstFrame frame){
                        if(trace && blankCandidate)candidate.SetVisible(false);
                        int pixels=frame.CheckPixels();
                        if(trace)Debug.Log("FirstFrame pixels="+pixels);
                    }
                    // Persist the candidate selection before releasing the old session.
                    // Detached state keeps open panels and live preferences unchanged on I/O failure.
                    var staged=JsonConvert.DeserializeObject<Settings>(settings.Serialize());
                    if(revision>0){
                        if(profile==null)staged.demoFullness=life.Fullness;
                        else staged.Find(profile.id).fullness=life.Fullness;
                    }
                    if(forget!=null)staged.library.Remove(staged.Find(forget.id));
                    staged.selected=null;
                    if(prepared!=null){
                        var row=staged.Find(prepared.id);
                        if(row==null){
                            row=JsonConvert.DeserializeObject<Profile>(JsonConvert.SerializeObject(prepared));
                            staged.library.Add(row);
                        }
                        row.id=staged.selected=candidate.Info.Fingerprint;
                        row.name=candidate.Info.Name;row.path=path;
                        row.behavior??=staged.behavior;
                    }
                    storage.Save(file,staged);
                });
                if(!this || loadTicket!=ticket || !switched)return;
                committed=true;
                revision++;
                if(revision>1)SaveFullness();
                ClearGroup();CloseDialogue();
                wearTicket++;wearBusy=false;undoLook=null;undoChibiReturn=null;
                life.Select(Prop.None);Window.Command(10);props.Draw(life,Vector2.zero,0);
                Window.Command(13);
                if(forget!=null)Forget(forget);
                if(ringing==Notice.None)Dismiss();
                props.Install(null);
                partner.Clear();ClearVoices();resumeVoice=false;sparks.Clear();
                messages=new EventPicker(Environment.TickCount);stateProp=Prop.None;feedbackState=Activity.Idle;
                hover.Reset();touch="none";
                Panels.Studio(null,false);
                if(editing)Panels.Expressions(null);
                editing=interacting=false; Window.Command(8);
                poolTicket++; poolBusy=false; pools=null;
                var info=slot.Current.Info;
                if(path==demo)builtinName=info.Name;
                profile=prepared;
                if(profile!=null){
                    if(!settings.library.Contains(profile))settings.library.Add(profile);
                    if(profile.id!=info.Fingerprint){
                        DeletePortrait(profile);
                        profile.id=info.Fingerprint;
                    }
                    profile.name=info.Name;profile.path=path;
                }
                if(profile!=null)profile.behavior??=JsonConvert.DeserializeObject<BehaviorOptions>(JsonConvert.SerializeObject(settings.behavior));
                ResetBehavior();
                life=new CompanionLife(profile?.fullness??settings.demoFullness);
                settings.selected=profile?.id;
                status=safe?"Safe mode · check your library":"Drag to move · Right-click for menu";
                Debug.Log("MoeMate ready "+info.Format+" native=" +Window.NativeWindow);
                if(trace)Debug.Log($"Loaded {info.Fingerprint.Substring(0,10)} in {Time.realtimeSinceStartupAsDouble-started:F2}s");
                busy=false;
                if(revision==1 && !safe && windowSlot==0 && probe==null && !settings.tutorialDone &&
                    (!trace || Argument("-homeTest")!=null)){Refresh();Window.Command(18);}
                var portrait=GalleryFile(profile?.id);
                if(!safe && portrait!=null && !(info.Thumbnail?.Length>0) && !File.Exists(portrait))
                    StartCoroutine(Illustrate(false,portrait));
                if(!safe)ReadCatalog();
                if(!safe && Prefs.restoreVoice && !string.IsNullOrEmpty(Prefs.voicePath))_=LoadVoices(Prefs.voicePath);
                else if(!safe)DispatchEvent("hello");
                if(!safe && slot.Current is IAvatarWardrobe)ChangeLook("restore");
                if(!safe && CurrentPools.items.Count>0)LoadPools();
            }
            catch(Exception e)
            {
                if(!this || loadTicket!=ticket)return;
                if(committed){
                    status="Model loaded · "+e.Message;
                    Debug.LogException(e);return;
                }
                Debug.LogWarning("Import failed: "+(probe==null?e.Message:e.ToString()));
                if(slot.Current==null && (!safe || demo!=fallback)){
                    if(path==demo){demo=fallback;builtinName=UnityHost.AvatarFactory.IsAvailable("vrm")?"Orbit":"Puff";}
                    Load(demo,true);return;
                }
                status="Import failed · "+Tr(e.Message);
                if(Window.Ready && ringing==Notice.None){
                    Notifications.Notice(Tr(e.Message switch{
                        "Model fingerprint mismatch"=>"Choose the original VRM",
                        "Already in library"=>"Already in library",
                        "Live2D runtime unavailable"=>"Live2D runtime unavailable",
                        _=>"Switch failed"}),false);
                    visibleFor=4;
                }
            }
            finally
            {
                if(this && loadTicket==ticket)
                {
                    busy=false;
                    try { File.Delete(marker); } catch(Exception e) when(e is IOException || e is UnauthorizedAccessException) {Debug.LogWarning(e.Message);}
                    Refresh();
                }
            }
        }
        UnityHost.IDesktopFiles fileService;
        UnityHost.IDesktopAudio audioService;
        UnityHost.IDesktopContentPanels contentService;
        public void ConfigureMedia(UnityHost.IDesktopFiles files,UnityHost.IDesktopAudio audio,UnityHost.IDesktopContentPanels content){
            if(files==null || audio==null || content==null)throw new ArgumentNullException("Platform media services");
            fileService=files;audioService=audio;contentService=content;
        }
        UnityHost.IDesktopFiles Files=>fileService??host;
        UnityHost.IDesktopAudio Capture=>audioService??host;
        UnityHost.IDesktopContentPanels Content=>contentService??host;
        UnityHost.IDesktopWindow windowService;
        UnityHost.IDesktopInput inputService;
        UnityHost.IDesktopNotifications notificationService;
        UnityHost.IDesktopPanels panelService;
        // Injected services remain owned by the embedding application.
        public void ConfigurePlatform(UnityHost.IDesktopWindow window,UnityHost.IDesktopInput input,UnityHost.IDesktopNotifications notifications,UnityHost.IDesktopPanels panels){
            windowService=window??throw new ArgumentNullException(nameof(window));
            inputService=input??throw new ArgumentNullException(nameof(input));
            notificationService=notifications??throw new ArgumentNullException(nameof(notifications));
            panelService=panels??throw new ArgumentNullException(nameof(panels));
        }
        UnityHost.IDesktopWindow Window=>windowService??host;
        UnityHost.IDesktopInput Input=>inputService??host;
        UnityHost.IDesktopNotifications Notifications=>notificationService??host;
        UnityHost.IDesktopPanels Panels=>panelService??host;
        void Handle(string command)
        {
            if(!ActionRequest.TryParse(command,out var request))return;
            var parts=new[]{request.Id,request.Argument};
            var arg=request.Argument;
            if(parts[0]=="wake" || parts[0]=="sleep" || parts[0]=="touch" || parts[0]=="smile")temperament.Attention();
            switch(parts[0])
            {
                case "windowsMenu":
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                    host.Win?.RequestMenu(arg);
#endif
                    return;
                case "parentLost":
                    remote=lastAccepted=null;following=false;windowSlot=0;
                    requestedHash=null;linkedClip=null;startAt=0;
                    danceManual=dancePaused=false;Sense(0);StopMedia();
                    if(linkedPlayback){linkedPlayback=false;boundClip=null;slot.Current?.Stop(.2f);pools?.Bind(slot.Current);}
                    behavior.Wake();Save();Refresh();return;
                case "group":if(int.TryParse(arg,out int count))SetGroup(count);return;
                case "catalog":CatalogRequest(arg);return;
                case "pack":PackCommand(arg);return;
                case "rig":EditRig(arg);return;
                case "wear":ChangeLook(arg);return;
                case "illustrate":if(!busy && Panels.Ready)StartCoroutine(Illustrate());return;
                case "chat":if(!busy){Panel(true);if(Panels.Ready)StartCoroutine(Illustrate());}return;
                case "roleCapture":
                    if(trace && Argument("-motionCheck")=="garden" && (Argument("-instance")?.StartsWith("p12_")==true || Argument("-instance")?.StartsWith("p13_")==true || Argument("-instance")?.StartsWith("p14_")==true || Argument("-instance")?.StartsWith("p15_")==true) &&
                       EnsembleBudget.ValidName(arg.ToLowerInvariant()) && Environment.GetCommandLineArgs().Contains("-renderRole"))
                        host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),arg+"-pet.png");
                    return;
                case "roleProbe":
                    if(trace && Argument("-motionCheck")=="garden" && Argument("-instance")?.StartsWith("p12_")==true){
                        if(arg=="alarm")Clock.Start(Now,1);
                        if(arg=="quiet" || arg=="override"){
                            Clock.Start(Now,1);
                            var task=Clock.items.Last();
                            task.text=arg=="quiet"?"静音提醒":"自定义提醒";
                            task.volume=10;
                            task.sound=arg=="quiet"?"":Path.Combine(Path.GetDirectoryName(file),"Voices","two.wav");
                            Debug.Log("Role alarm "+arg);
                        }
                        else if(arg=="head" || arg=="left")Trigger(arg);
                    }
                    return;
                case "gardenLines":
                    if(trace && Argument("-motionCheck")=="garden"){
                        ThreadLog.Lines.Add("今天有什么计划？");
                        ThreadLog.Lines.Add("一起去看 **樱花** 吧！我带了草莓蛋糕。");
                        ThreadLog.Lines.Add("好呀，等我一下～");
                        ThreadLog.Lines.Add("不着急，我在这里等你。\n要不要顺便拍一张合照？");
                        Panel(false,"");
                    }
                    return;
                case "chatSettings":
                    if(!busy)DialoguePreferences(tab:arg=="speech"?1:arg=="events"?2:0);
                    return;
                case "dialog":if(!busy)DialogCommand(arg);return;
                case "light":LightCommand(arg);return;
                case "fx":FeedbackCommand(arg);return;
                case "voiceFolder":_=LoadVoices(arg);return;
                case "media":ChangeMedia(arg);return;
                case "danceFolder":LoadPools(parts[0],arg);return;
                case "partner":ChoosePartner(arg);return;
                case "audioRule":
                    Dance.ToggleApp(arg);nextRule=0;matchingApp=Dance.allowedApps.Count==0;pulse=new Pulse();
                    Save();Refresh();return;
                case "dance":DanceCommand(arg);return;
                case "menu":Window.Command(1);return;
                case "wheelOrder":
                    var order=arg.Split(',');
                    if(order.Length!=8)return;
                    var commands=new int[8];
                    for(int i=0;i<commands.Length;i++)if(!int.TryParse(order[i],out commands[i]))return;
                    if(!settings.SetWheelOrder(commands))return;
                    break;
                case "wheel":Window.Command(14);return;
                case "tour":Window.Command(18);return;
                case "appearance":Window.Command(19);return;
                case "resetSettings":Window.Command(20);return;
                case "confirmReset":ResetControls(false);return;
                case "undoReset":ResetControls(true);return;
                case "tourDone":settings.tutorialDone=true;break;
                case "fold":settings.edgeHide=!settings.edgeHide;break;
                case "palette":{
                    string[] colorParts=arg.Split(',');
                    if(colorParts.Length!=3 || !int.TryParse(colorParts[0],out int preset) ||
                        !int.TryParse(colorParts[1],out int hue) || !int.TryParse(colorParts[2],out int saturation))return;
                    var old=settings;
                    settings=old.WithWindowControls(old);
                    settings.SetColors(preset,hue/360f,saturation/100f);
                    if(!TrySave()){settings=old;Refresh();Window.Command(22);return;}
                    ApplyStyle();Refresh();Window.Command(21);return;
                }
                case "guide":Window.Command(15);return;
                case "tuning":ShowTuning(true);return;
                case "adjust":
                    var edit=arg.Split(':');
                    var values=Parameters();
                    values[int.Parse(edit[0])]=int.Parse(edit[1]);
                    ApplyParameters(values);break;
                case "saveTune":Prefs.presets[int.Parse(arg)]=Parameters();break;
                case "useTune":ApplyParameters(Prefs.presets[int.Parse(arg)]);break;
                case "theme":settings.theme=int.Parse(arg);ApplyStyle();break;
                case "large":settings.large=!settings.large;ApplyStyle();break;
                case "language":settings.language=arg;ApplyStyle();break;
                case "stage":SetStage(stage==0?1:0);return;
                case "compact":SetStage(0);return;
                case "resetWindow":Window.Command(3);return;
                case "saver":settings.saver=int.Parse(arg);break;
                case "portrait":StartCoroutine(Portrait());return;
                case "captures":OpenCaptures();return;
                case "countdown":ClockPanel(countdown:true);return;
                case "reminders":ClockPanel(true);return;
                case "timer":
                    Clock.Start(Now,int.Parse(arg));ClockPanel();
                    if(trace)Debug.Log($"Countdown seconds={arg}");break;
                case "clock":ClockCommand(arg);return;
                case "alarm":
                    var schedule=arg.Split(':');
                    Clock.Schedule(Now,int.Parse(schedule[0]),int.Parse(schedule[1]));break;
                case "alarmOff":
                    foreach(var alarm in Clock.items)if(!alarm.timer)alarm.enabled=false;
                    ClockPanel(true);break;
                case "dismiss":Dismiss();return;
                case "bubbles":Clock.bubbles=!Clock.bubbles;ClockPanel();if(!Clock.bubbles && ringing==Notice.None)Dismiss();break;
                case "chinese":Clock.chinese=!Clock.chinese;ClockPanel();break;
                case "editMessage":EditMessage(arg);return;
                case "say":Say("I'm here with you.","我在这儿，陪着你。",true);return;
                case "personality":Prefs.personality=Enum.Parse<Personality>(arg);break;
                case "nearby":Prefs.nearbySeat=!Prefs.nearbySeat;temperament.Attention();break;
                case "night":Prefs.nightRest=!Prefs.nightRest;break;
                case "idleSaver":Prefs.idleSaver=!Prefs.idleSaver;break;
                case "ttsVolume":
                    Chat.volume=Mathf.Clamp(int.Parse(arg),0,100)/100f;
                    if(reader)reader.volume=Chat.volume;
                    break;
                case "fps":Prefs.frameLimit=int.Parse(arg);break;
                case "character":Character(false);return;
                case "glbPicker":Files.Choose("pickGlb");return;
                case "glb":ImportProp(arg);return;
                case "useCustom":Choose(Prop.Custom);return;
                case "propToy":
                    if(life.Item==Prop.Custom)Choose(Prop.None);
                    Prefs.propToy=!Prefs.propToy;break;
                case "forgetProp":
                    if(life.Item==Prop.Custom)Choose(Prop.None);
                    propTicket++;props.Install(null);Prefs.propPath=null;break;
                case "prop":Choose(Enum.Parse<Prop>(arg));return;
                case "autonomous":Options.autonomous=!Options.autonomous;break;
                case "studio":Studio();return;
                case "preview":
                    if(!busy && !poolBusy && pools!=null && (behavior.Current.State==Activity.Idle || Input.Sitting))
                    {
                        behavior.Attend();
                        bool applied=pools.Preview(slot.Current,int.Parse(arg),behavior.Current.State);
                        if(trace)Debug.Log($"Preview {arg} applied={applied}");
                    }
                    return;
                case "endPreview":pools?.CancelPreview();return;
                case "arrange":
                case "tune":
                case "weight":
                case "order":
                case "motion":
                case "toggleMotion":
                case "firstMotion":
                case "removeMotion":
                case "reloadMotions":LoadPools(parts[0],arg);return;
                case "touch":
                    if(behavior.Current.State==Activity.Sleep)behavior.Wake();
                    else if(Options.autoExpressions)behavior.Smile();
                    return;
                case "sleep":
                    if(Input.Sitting)Window.Command(5);
                    behavior.Sleep();return;
                case "wake":behavior.Wake();return;
                case "nextPose":pools?.CancelPreview();behavior.NextPose();return;
                case "smile":behavior.Smile();return;
                case "walkLeft":
                case "walkRight":
                    if(settings.locked || stage!=0)return;
                    if(Input.Sitting)Window.Command(5);
                    behavior.Walk(command=="walkLeft"?-1:1,Input.Left,Input.Right);
                    return;
                case "entrance":Options.entrance=!Options.entrance;break;
                case "masculine":Options.masculine=!Options.masculine;break;
                case "inertia":Options.inertia=!Options.inertia;break;
                case "sway":Options.sway=!Options.sway;break;
                case "lock":settings.locked=!settings.locked;behavior.Wake();break;
                case "wander":
                    Options.enableLocomotion=!Options.enableLocomotion;
                    behavior.Wake();break;
                case "autoFace":Options.autoExpressions=!Options.autoExpressions;break;
                case "timeout":
                    Options.enableSleep=arg!="0";
                    if(arg!="0")Options.sleepTimer=int.Parse(arg);
                    behavior.Wake();break;
                case "speed":Options.windowSpeed=int.Parse(arg)/100f;break;
                case "interval":Options.idleSwitchTime=int.Parse(arg);break;
                case "inspectModel":InspectModel(arg,null);return;
                case "inspectUpdate":
                    if(profile!=null && arg.StartsWith(profile.id+":",StringComparison.Ordinal))InspectModel(arg.Substring(profile.id.Length+1),profile);
                    return;
                case "confirmModel":ApproveModel(arg);return;
                case "open":Load(arg);return;
                case "select":
                    if(settings.Find(arg) is Profile target)Load(target.path,false,arg);
                    return;
                case "replace":
                    if(!busy && profile!=null && arg.StartsWith(profile.id+":",StringComparison.Ordinal))
                        Load(arg.Substring(profile.id.Length+1),replace:profile);
                    return;
                case "locate":
                    int split=arg.IndexOf(':');
                    if(split>0 && settings.Find(arg.Substring(0,split))!=null)
                        Load(arg.Substring(split+1),false,arg.Substring(0,split));
                    return;
                case "demo":Load(demo);return;
                case "remove":
                    if(busy)return;
                    var removed=arg.Length==0?profile:settings.Find(arg);
                    if(removed==null)return;
                    if(removed==profile)Load(demo,forget:removed);
                    else {Forget(removed);Save();Refresh();}
                    return;
                case "cancel":slot.Cancel();status="Cancelled";break;
                case "import":case "pick":Files.Choose("import");return;
                case "vrma":case "scanDance":case "pickVoice":case "wearFile":Files.Choose(command);return;
                case "quit":Application.Quit();return;
                case "rule":
                    if(arg.Length>0 && !settings.blocked.Remove(arg))settings.blocked.Add(arg);
                    break;
                case "rules-clear":settings.blocked.Clear();break;
                case "random":settings.random=!settings.random;break;
                case "pin":settings.pinned=!settings.pinned;break;
                case "track":settings.tracking=!settings.tracking;break;
                case "hover":EditHover(arg);return;
                case "pass":settings.pass=!settings.pass;break;
                case "edge":settings.edge=int.Parse(arg);break;
                case "windowPose":
                    if(arg!="sit" && arg!="prone")return;
                    settings.windowProne=arg=="prone";break;
                case "height":settings.windowSitYOffset=int.Parse(arg)/100f;break;
                case "heightStep":settings.windowSitYOffset=Mathf.Clamp(settings.windowSitYOffset+int.Parse(arg)/100f,-.1f,.1f);break;
                case "depthStep":settings.windowSitCliffOffset=Mathf.Clamp(settings.windowSitCliffOffset+int.Parse(arg)/100f,-.4f,.4f);break;
                case "depth":settings.windowSitCliffOffset=int.Parse(arg)/100f;break;
                case "anchor":settings.anchor=int.Parse(arg)/100f;break;
                case "size":
                    if(profile==null) settings.demoZoom=int.Parse(arg)/100f;
                    else profile.zoom=int.Parse(arg)/100f;
                    break;
                case "pos":
                    var xy=arg.Split(',');
                    settings.x=int.Parse(xy[0]);settings.y=int.Parse(xy[1]);break;
                case "interact":
                    interacting=!interacting;
                    Window.Command(interacting?7:8);
                    status=interacting?"Hold head or hand · I to move":"Drag to move";
                    Refresh();return;
                case "editor":EditFace();return;
                case "store":
                    if(profile==null)return;
                    profile.presets[int.Parse(arg)]=new(profile.expressions);
                    status="Saved expression preset "+arg;
                    break;
                case "recall":
                    if(profile==null || !profile.presets.TryGetValue(int.Parse(arg),out var saved) || saved==null)return;
                    profile.expressions=new(saved);
                    foreach(var c in slot.Current.Info.Channels)
                        slot.Current.Set(c,saved.TryGetValue(c.Id,out float amount)?amount:c.Default);
                    if(editing)EditFace(true);
                    break;
                case "neutral":
                    if(profile==null)return;
                    profile.expressions.Clear();
                    foreach(var c in slot.Current.Info.Channels) slot.Current.Set(c,c.Default);
                    if(editing)EditFace(true);
                    break;
                case "face":
                    if(profile==null)return;
                    var pair=arg.Split(new[]{':'},2);
                    var channel=new Channel(ChannelKind.Expression,pair[1]);
                    float value=int.Parse(pair[0])/100f;
                    if(slot.Current.Set(channel,value)==Support.Applied)profile.expressions[channel.Id]=value;
                    break;
                case "error":status=arg;break;
            }
            Save();Refresh();
        }
        void Update()
        {
            if(!ready)return;
            FlushPackChanges();
            PollDanceLink();
            bool customDance=!following && pools?.UsingDance==true;
            var command=host.Poll(slot?.Current,LinkedClip?linkedTime:customDance?pools.ClipTime:dance.Elapsed,
                following?remote.duration:customDance?pools.DanceDuration:Dance.interval,following?remote.rate:customDance?pools.Rate:1,customDance?pools.DanceIndex:-1);
            if(slot.Current!=null && !busy)EventTick(host.CueBits);
            ReadSense();UpdateLights();
            UpdateDialogue();UpdateMessages();
            UpdateStage();
            if(Time.unscaledTime>=nextStats && tuningVisible){nextStats=Time.unscaledTime+.5f;ShowTuning(false);}
            if(trace && (command!=null || wasDragging!=Input.Dragging || lastCount!=host.Intersections))
                Debug.Log($"Desktop {command?.Split(':')[0]} drag={Input.Dragging} sitting={Input.Sitting} clips={host.Intersections} {host.Diagnostics}");
            lastCount=host.Intersections;
            wasDragging=Input.Dragging;
            if(command!=null) {
                if(command!="touch" && command!="illustrate" && !command.StartsWith("roleCapture:") && !command.StartsWith("pos:"))ClickSound();
                Handle(command);
                if(command=="sleep" || command=="walkLeft" || command=="walkRight")return;
            }

            float t=Time.unscaledTime;
            if(Input.Dragging || (Input.Cursor-Vector2.one*.5f).sqrMagnitude<.5f) last=t;
            int fps=busy?60:Window.Hidden?5:behavior.Current.State==Activity.Sleep?24:
                walking || t-last<2?60:24;
            if(!busy)fps=Math.Min(fps,Prefs.frameLimit);
            if(!busy && !Window.Hidden){
                if(measuring || buildingGroup)fps=60;
                else if(groupSize>1)fps=Prefs.frameLimit;
                if(!measuring && !buildingGroup && Prefs.idleSaver && t-last>15 && stage==0 && !walking &&
                    !life.Busy && !Input.Holding && !dance.Playing && !danceManual && !reader.isPlaying &&
                    !speech.isPlaying && pools?.Previewing!=true)fps=15;
                if(benchFps!=0 && !buildingGroup)fps=benchFps;
                fps=EnsembleBudget.Limit(groupSize,fps,constrained);
            }
            if(Application.targetFrameRate!=fps)Application.targetFrameRate=fps;
            if(busy)return;
            if(Window.Hidden && life.Busy)
            {
                life.Select(Prop.None);Window.Command(10);props.Draw(life,Vector2.zero,0);
            }
            if(Window.Hidden || slot.Current==null){hover.Reset();return;}
            Trail();
            float dt=Time.unscaledDeltaTime;
            bool impulse=Mathf.Abs(Input.DragX)+Mathf.Abs(Input.DragY)>.1f;
            dragHold=impulse?.24f:Mathf.Max(0,dragHold-dt);
            bool held=Input.Dragging || (dragHold>0 && !Input.Sitting);
            bool pause=(Input.Paused && !held) || busy;
            float pixels=0;
            bool touching=Input.Holding && !life.Busy && !busy && behavior.Current.State!=Activity.Walk;
            if(touching && behavior.Current.State==Activity.Sleep)behavior.Wake();
            bool sitting=Input.Sitting;
            float dx=Input.DragX,dy=Input.DragY;
            if(act!=null){
                held=act=="drag";sitting=act=="seat";touching=actDown;
                dx=held?32*Mathf.Sin(5*actElapsed):0;dy=held?12:0;
            }
            bool interactionBlocked=Input.Paused || (Input is UnityHost.IDesktopInteractionInput uiInput && uiInput.InteractionBlocked);
            string hoverRegion=HoverTick(dt,!pause && !interactionBlocked && !held && !touching && !life.Busy &&
                !wearBusy && !poolBusy && !buildingGroup && groupSize==1 && !dance.Playing && !danceManual &&
                !(sitting && settings.windowProne) && pools?.Previewing!=true && act==null &&
                (behavior.Current.State==Activity.Idle || sitting),Input.Cursor);
            if(hoverRegion!=null)behavior.Attend();
            Motion motion=behavior.Tick(pause || touching || hoverRegion!=null || life.Busy?0:dt,held,sitting,dx,dy,Input.Left,Input.Right,settings.locked || stage!=0);
            if(motion.State==Activity.Walk && !pause)
            {
                if(!walking)travel=0;
                walking=true;
                float distance=Window.Walk(behavior.Step);
                pixels=distance;
                travel+=Mathf.Abs(distance);
                behavior.Moved(distance,slot.Current is IAvatarStepScale gait?gait.CyclePixels:260);
            }
            else if(walking && motion.State!=Activity.Walk)
            {
                Window.Walk(0);
                walking=false;
            }
            if(motion.State!=feedbackState){
                if(feedbackState==Activity.Drag)Trigger("release");
                if(motion.State==Activity.Idle && feedbackState!=Activity.Sleep && feedbackState!=Activity.Drag){DispatchEvent("idle");CharacterVoice("idle");}
                if(motion.State==Activity.Walk){DispatchEvent("walk");CharacterVoice("walk");}
                if(motion.State==Activity.Drag)Trigger("drag");
                if(motion.State==Activity.Sleep)Trigger("sleep");
                if(motion.State==Activity.Seat)Trigger("seat");
                if(feedbackState==Activity.Sleep)Trigger("wake");
                feedbackState=motion.State;
            }
            if(trace && (motion.State!=previousActivity || previousVariant!=motion.Variant))
            {
                Debug.Log($"Motion {motion.State} pose={motion.Variant} dir={motion.Direction} travel={travel:F1} at={t:F2} left={Input.Left:F0}");
                previousActivity=motion.State;
                previousVariant=motion.Variant;
            }
            float headY=.7f;
            if(slot.Current.TryAnchor("head",out _,out float y))headY=y;
            var target=settings.tracking?Vector2.ClampMagnitude((Input.Cursor-new Vector2(.5f,headY))*1.4f,1):Vector2.zero;
            if(act!=null)target=act=="gaze"?new Vector2(.92f,.24f):Vector2.zero;
            var reaction=Activities(pause?0:dt,motion,touching || hoverRegion!=null,ref target);
            bool transportBlocked=pause && (busy || !Input.BrowsingPanel);
            UpdateDance(dt,motion,touching,transportBlocked,ref reaction);
            if(dance.Playing)pause=transportBlocked;
            StateObject();
            if(touching)pools?.CancelPreview();
            var pair=partner.Current;
            bool duet=groupSize==1 && pair!=null && dance.Playing;
            bool freeze=dance.Playing && Frozen;
            BindLinkedDance(pair);
            if(!linkedPlayback)
                pools?.Update(slot.Current,motion,pause || touching || hoverRegion!=null || freeze?0:dt,trace,dance.Playing,Dance,pair);
            UpdateMedia(pause || freeze);
            PublishDance(pause || freeze);
            var frame=new AvatarFrame{Mouth=opening,MouthWide=wide,MouthRound=round,Seconds=t,Delta=pause || freeze?0:dt,
                Rig=Prefs.rig,GazeX=target.x,GazeY=target.y,HeadWeight=settings.headBlend,EyeWeight=settings.eyeBlend,SpineWeight=settings.spineBlend,Spine=target.x,Blink=motion.Blink,
                Layer=pools?.Layer??MotionLayer.Full,PlaybackSpeed=pools?.Rate??1,WindowPixels=pixels,Touching=touching,ContactX=Input.Contact.x,ContactY=Input.Contact.y,
                CursorX=Input.Cursor.x,CursorY=Input.Cursor.y,HoverRegion=hoverRegion,
                Masculine=Options.masculine,Entrance=Options.entrance,
                ForceX=Options.inertia?dx:0,ForceY=Options.inertia?dy:0,
                Reaction=reaction,Motion=motion,Dance=dance.Pose,
                DanceClip=pools?.UsingDance==true,ClipTime=pools?.ClipTime??0,AutoExpressions=Options.autoExpressions,
                Zoom=stage!=0?1:profile?.zoom??settings.demoZoom,Dragging=held,Sitting=sitting,WindowProne=settings.windowProne,SeatHeight=settings.anchor,SeatOffset=settings.windowSitYOffset};
            if(linkedPlayback){
                frame.DanceClip=LinkedClip;frame.ClipTime=linkedTime;frame.PlaybackSpeed=remote.rate;
                frame.Layer=remote.layer;
            }
            if(pair!=null && duet!=partnerVisible){pair.SetVisible(duet);partnerVisible=duet;}
            if(duet){
                frame.Zoom=Mathf.Min(frame.Zoom,GetComponent<Camera>().aspect*.72f);
                frame.OffsetX=Mathf.Min(.52f,GetComponent<Camera>().aspect*.49f);
            }
            if(!held && !touching && !freeze && !dance.Playing && !pause && !busy)
                frame.Speech=performance;
            host.FrameSleep=motion.State==Activity.Sleep && !duet && groupSize==1 && stage==0;
            sleepBias=Mathf.MoveTowards(sleepBias,host.FrameSleep?host.SleepBias:0,.22f*dt);
            if(!duet && groupSize==1)frame.OffsetX+=sleepBias;
            if(act!=null)ActingInput(ref frame);
            PreviewRig(ref frame);
            ApplyGroup(ref frame);
            TraceLink(frame);
            frame.Speech=default;frame.PreviewRole=0;
            if(duet){
                frame.Rig=settings.Find(pair.Info.Fingerprint)?.preferences.rig;
                frame.Mouth=frame.MouthRound=frame.MouthWide=0;frame.OffsetX=-frame.OffsetX;pair.ApplyFrame(frame);
                if(trace && slot.Current is IAvatarDanceTime a && pair is IAvatarDanceTime b){
                    maxDrift=Mathf.Max(maxDrift,Mathf.Abs(a.Time-b.Time));duetFrames++;
                }
            }
            string currentTouch=slot.Current is IAvatarContactStats contact?contact.Touch:hoverRegion??"none";
            if(touch!=currentTouch)
            {
                touch=currentTouch;
                if(touch!="none")
                {
                    temperament.Reward(true);Save();Refresh();
                    Trigger(touch);
                    if(touch=="head")Say("That feels nice!","好舒服呀！");
                    if(touch=="left" || touch=="right")Say("Hold my hand?","一起牵手吧。");
                }
                if(trace)Debug.Log($"Contact {touch} bond={Prefs.bond:F3}");
            }
            SustainFeedback(currentTouch);
            if(trace && slot.Current is IAvatarContactStats stats)
            {

                if(act=="hand" && stats.Touch=="left")contactFrames++;
                if(stats.SupportLeg>=0 && !pause)
                {
                    samples++;targetSum+=stats.TargetError;solvedSum+=stats.SolvedError;
                }
                else if(stats.SupportLeg<0 && samples>0)
                {
                    Debug.Log($"Ground frames={samples} target={targetSum/samples:F2} solved={solvedSum/samples:F2}");
                    samples=0;targetSum=solvedSum=0;
                }
            }
            // The desktop camera spans two world units. Applying the full
            // reference depth here cuts completely through narrow torsos.
            float supportDepth=(slot.Current as IAvatarSeatDepth)?.CameraDepth??4f;
            Window.UpdateDepth(supportDepth+settings.windowSitCliffOffset*.25f);
        }
        IEnumerator LaunchMotion()
        {
            while(busy || poolBusy)yield return null;
            if(slot.Current==null)yield break;
            if(trace && Argument("-motionCheck")=="acting" && Argument("-instance")?.StartsWith("p20_")==true){
                yield return ActingCheck();yield break;
            }
            if(trace && Argument("-motionCheck")=="dialogueLifecycle"){yield return TestDialogueLifecycle();yield break;}
            if(trace && Argument("-motionCheck")=="letta"){yield return TestLettaDesktop();yield break;}
            if(trace && Argument("-motionCheck")=="credentials"){yield return TestApiCredentialsDesktop();yield break;}
            if(trace && Argument("-motionCheck")=="dialogueScope"){yield return TestDialogueScope();yield break;}
            if(trace && Argument("-motionCheck")=="modules"){yield return TestModules();yield break;}
            if(trace && Argument("-motionCheck")=="polish" && Argument("-instance")?.StartsWith("polish_")==true){yield return PolishCheck();yield break;}
            if(trace && Argument("-motionCheck")=="adapters"){yield return TestAdapters();yield break;}
            if(trace && Argument("-motionCheck")=="media"){yield return TestMedia();yield break;}
            if(trace && Argument("-motionCheck")=="recital" && Panels.Ready){yield return TestRecital();yield break;}
            if(trace && Argument("-motionCheck")=="review" && Argument("-instance")?.StartsWith("p20_")==true){yield return TestReview();yield break;}
            if(trace && Argument("-motionCheck")=="rollback"){yield return VerifyRollback();yield break;}
            if(trace && Argument("-motionCheck")=="garden" && Panels.Ready){Window.Command(16);yield break;}
            if(trace && Argument("-instance")?.StartsWith("p20_")==true && Argument("-motionCheck")=="layers"){
                yield return TestLayers(Argument("-resume")=="yes");yield break;
            }
            if(trace && Argument("-motionCheck")=="wardrobe"){yield return TestWardrobe();yield break;}
            if(trace && Argument("-motionCheck")=="chat"){yield return TestDialogue();yield break;}
            string propPath=Argument("-prop");
            if(propPath!=null && !(trace && Argument("-motionCheck")=="custom"))ImportProp(Path.GetFullPath(propPath));
            string path=Argument("-vrma");
            if(path!=null)
            {
                Handle("motion:Idle:"+Path.GetFullPath(path));
                while(poolBusy)yield return null;
            }
            if(trace && (Argument("-motionCheck")=="dance" || Argument("-motionCheck")=="audio" || Argument("-motionCheck")=="ambient" || Argument("-motionCheck")=="tint"))
            {
                yield return TestDance(Argument("-motionCheck"));yield break;
            }
            if(trace && Argument("-motionCheck")=="lighting")
            {
                yield return TestLighting();yield break;
            }
            if(trace && Argument("-motionCheck")=="feedback")
            {
                yield return TestFeedback(Argument("-voices"));yield break;
            }
            if(trace && Argument("-motionCheck")=="duet")
            {
                yield return TestDuet();yield break;
            }
            if(trace && Argument("-motionCheck")=="interaction" && Panels.Ready)
            {
                yield return TestInteraction();
                yield break;
            }
            if(trace && Argument("-motionCheck")=="languages")
            {
                yield return TestLanguages();
                yield break;
            }
            if(trace && Argument("-motionCheck")=="stage")
            {
                yield return TestStage();
                yield break;
            }
            if(trace && Argument("-motionCheck")=="custom")
            {
                yield return VerifyCustom();
                yield break;
            }
            if(trace && Argument("-motionCheck")=="capture")
            {
                yield return new WaitForSecondsRealtime(3);
                Handle("portrait");
                yield break;
            }
            if(trace && Argument("-motionCheck")=="life" && Panels.Ready)
            {
                yield return VerifyActivities();
                yield break;
            }
            if(!trace || Argument("-motionCheck")!="desktop" || !Panels.Ready)yield break;
            // Opt-in QA uses an isolated profile. Native replay moves only our own
            // window and does not post events or read any other app's contents.
            yield return new WaitForSecondsRealtime(3);
            Handle("nextPose");
            yield return new WaitForSecondsRealtime(3);
            Handle("sleep");
            yield return new WaitForSecondsRealtime(2);
            Window.Command(6);
            yield return new WaitForSecondsRealtime(5);
            Handle("walkLeft");
            yield return new WaitForSecondsRealtime(5);
            Handle("smile");
        }
        IEnumerator Probe()
        {
            float deadline=Time.realtimeSinceStartup+60;
            while(busy && Time.realtimeSinceStartup<deadline)yield return null;
            if(busy) {Debug.LogError("Probe timed out"); Application.Quit(2);yield break;}
            yield return new WaitForSecondsRealtime(2);
            Debug.Log("MoeMate probe "+host.Diagnostics+" memory="+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
            ScreenCapture.CaptureScreenshot(Path.Combine(Application.temporaryCachePath,Path.GetFileName(probe)+".png"));
            yield return new WaitForSecondsRealtime(2);
            if(slot.Current!=null)
            {
                bool before=settings.pinned;
                Handle("pin");
                Handle("pin");
                Handle("size:75");
                var saved=Settings.Parse(File.ReadAllText(file));
                bool restored=saved!=null && saved.pinned==before && saved.selected==settings.selected &&
                    Mathf.Approximately(saved.Find(saved.selected)?.zoom??saved.demoZoom,.75f);
                Debug.Log("MoeMate settings roundtrip="+restored);
            }
            Application.Quit();
        }
        void OnDestroy(){ AudioSettings.OnAudioConfigurationChanged-=MediaDeviceChanged;StopMedia(); Application.lowMemory-=LowMemory;loadTicket++;revision++;StopBell();DisposePortrait();ClearGroup();instanceLease?.Dispose();CloseDialogue();DisposeAgents();links.Dispose();ReleaseFeedback();partner?.Dispose();props?.Dispose();slot?.Dispose(); }
    }
}
