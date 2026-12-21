using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        readonly ConversationSessions conversations=new();
        IDialogueTransport transport=new DefaultDialogueTransport();
        string ConversationKey=>profile?.BindingKey??"demo";
        public void ConfigureDialogue(IDialogueTransport value,int timeout=120000){
            if(value==null)throw new ArgumentNullException(nameof(value));
            if(timeout<100 || timeout>600000)throw new ArgumentOutOfRangeException(nameof(timeout));
            StopDialogue();speechSecret.Clear();transport=value;timeoutMs=timeout;
        }
        readonly SocialLinks links=new();
        DialogueOptions Chat=>settings.dialogue;
        AudioSource reader;
        VoiceSample sample;
        CancellationTokenSource request;
        readonly ServiceCredential speechSecret=new();
        ApiCredentials chatKeys;
        string credential {get=>chatKeys?.Get(Chat.url,Chat.protocol)??"";set=>chatKeys.Update(Chat.url,Chat.protocol,value,string.IsNullOrEmpty(value));}
        readonly SpeechQueue speechQueue=new();
        bool speechPaused,speechPreparing,speechAlertPaused;
        bool SpeechSuspended=>speechPaused || ringing!=Notice.None;
        string failedSpeech,failedQuestion;
        bool Speaking=>sample!=null || speechQueue.Count>0 || failedSpeech!=null || speechPaused || speechPreparing;
        string message="",draft="",lastSpeech="",linkState="";
        float opening,wide,round;
        int timeoutMs=120000;
        Conversation ThreadLog=>conversations.For(ConversationKey);
        void StartDialogue()
        {
            string directory=System.IO.Path.GetDirectoryName(file);
            chatKeys=new ApiCredentials(System.IO.Path.Combine(directory,"api-credentials.json"),System.IO.Path.Combine(directory,"letta","config","lc-local-backend","providers","auth.json"));
            reader=gameObject.AddComponent<AudioSource>();
            reader.playOnAwake=false;
            links.Configure(Chat,trace);
            if(Chat.agentEnabled)_=WarmAgentService();
        }
        void Panel(bool open=false,string state=null)
        {
            if(state!=null)message=state;
            if(Content.Ready)Content.Chat(JsonConvert.SerializeObject(new {
                title=profile?.name??slot.Current?.Info.Name??builtinName,lines=ThreadLog.Lines,draft,message,queued=speechQueue.Count,paused=SpeechSuspended,canPause=(Speaking || request!=null || speechPaused) && ringing==Notice.None,retryable=failedSpeech!=null || failedQuestion!=null}),open?1:0);
        }
        void DialoguePreferences(int mode=2,string error=null,int tab=0)
        {
            if(mode==2 && request==null)_=RefreshAgentPersona();
            if(Content.Ready)Content.Chat(JsonConvert.SerializeObject(new {
                tab,title=profile?.name??slot.Current?.Info.Name??builtinName,options=Chat,persona=Prefs.persona,
                personaConflict=personaConflicts.TryGetValue(ConversationKey,out var conflict)?new {local=conflict.Local,agent=conflict.Agent}:null,
                connected=credential.Length>0,speechConnected=speechSecret.Get(Chat.voiceUrl,0).Length>0,message=error??chatKeys?.Error}),mode);
        }
        void EndSpeech(){
            if(reader && reader.clip){reader.Stop();Destroy(reader.clip);reader.clip=null;}
            sample=null;opening=wide=round=0;delivery=null;performance=default;
        }
        void PauseSpeech(bool paused){
            speechPaused=paused;
            if(sample!=null){if(SpeechSuspended)reader.Pause();else reader.UnPause();}
            opening=wide=round=0;performance=default;
            Panel(false,ringing!=Notice.None?"Reminder":paused?"Paused":sample!=null?"Speaking…":"");
        }
        void ContinueSpeech(){
            if(failedSpeech!=null){string line=failedSpeech;failedSpeech=null;_ = RunDialogue(line,false,true);}
            else if(failedQuestion!=null){string question=failedQuestion;failedQuestion=null;_ = RunDialogue(question,true);}
            else PauseSpeech(false);
        }
        void StopDialogue(bool keepQueue=false)
        {
            if(!keepQueue)speechQueue.Clear();speechPaused=speechPreparing=false;failedSpeech=failedQuestion=null;
            request?.Cancel();request=null;
            if(reader && reader.clip){reader.Stop();Destroy(reader.clip);reader.clip=null;}
            if(delivery!=null && isActiveAndEnabled && host && Content.Ready)StartCoroutine(Illustrate());
            sample=null;opening=wide=round=0;draft="";delivery=null;performance=default;
        }
        void CloseDialogue()
        {
            StopDialogue();lastSpeech=message="";
            if(!this || !isActiveAndEnabled)speechSecret.Clear();
            if(host && Content.Ready){Content.Chat(null,-1);Content.Illustration(null,0);}
        }
        void DialogCommand(string json)
        {
            bool saving=false;
            try{
                var data=JObject.Parse(json);
                string action=(string)data["action"];
                string input=((string)data["input"]??"").Trim();
                saving=action=="save";
                if(saving){
                    var next=data["options"].ToObject<DialogueOptions>();
                    next.Validate();
                    string persona=(string)data["persona"]??"";
                    if(persona.Length>4096)throw new FormatException("Persona too long.");
                    string key=(string)data["key"],speechKey=(string)data["speechKey"];
                    ServiceCredential.Validate(key);ServiceCredential.Validate(speechKey);
                    chatKeys.Update(next.url,next.protocol,key,(bool?)data["forget"]==true);
                    bool changed=next.agentEnabled!=Chat.agentEnabled || persona!=(Prefs.persona??"") || next.url!=Chat.url || next.model!=Chat.model ||
                        next.protocol!=Chat.protocol || next.voiceUrl!=Chat.voiceUrl || next.voice!=Chat.voice || next.authorized!=Chat.authorized || next.reference!=Chat.reference ||
                        (bool?)data["forget"]==true || (bool?)data["forgetSpeech"]==true || !string.IsNullOrEmpty(key) || !string.IsNullOrEmpty(speechKey);
                    if(changed){
                        bool retrySame=persona==(Prefs.persona??"") && next.url==Chat.url && next.model==Chat.model && next.protocol==Chat.protocol && next.voiceUrl==Chat.voiceUrl && next.voice==Chat.voice && (bool?)data["forget"]!=true && (bool?)data["forgetSpeech"]!=true;
                        string oldQuestion=failedQuestion,oldSpeech=failedSpeech;
                        StopDialogue(retrySame && (oldQuestion!=null || oldSpeech!=null));
                        if(retrySame){failedQuestion=oldQuestion;failedSpeech=oldSpeech;}
                    }
                    if((bool?)data["forget"]==true)QueueAgentForget(Chat.protocol);
                    speechSecret.Update(next.voiceUrl,0,speechKey,(bool?)data["forgetSpeech"]==true);
                    if(next.url!=Chat.url || next.model!=Chat.model || next.protocol!=Chat.protocol || next.voiceUrl!=Chat.voiceUrl){
                        lastSpeech="";
                    }
                    if(persona!=(Prefs.persona??"")){conversations.Remove(ConversationKey);lastSpeech="";}
                    if(Chat.agentEnabled && !next.agentEnabled && (bool?)data["forget"]!=true)DisposeAgents();
                    settings.dialogue=next;Prefs.persona=persona;
                    if(next.agentEnabled || next.protocol==2)_=RefreshAgentPersona();
                    if(reader)reader.volume=next.volume;
                    ThreadLog.Trim(Math.Max(2,Chat.history));
                    links.Configure(Chat,trace);
                    linkState=links.Status;
                    if(TrySave())DialoguePreferences(4);else DialoguePreferences(3,status);
                    if(changed || (sample==null && request==null))Panel(false,"");
                    return;
                }
                if(action=="personaLocal" || action=="personaAgent"){
                    StopDialogue();
                    if(action=="personaLocal" && data["persona"]!=null){
                        string selected=(string)data["persona"];if(selected.Length>4096)throw new FormatException("Persona too long.");
                        string previous=Prefs.persona;Prefs.persona=selected;
                        if(!TrySave()){Prefs.persona=previous;throw new System.IO.IOException("Persona could not be saved.");}
                    }
                    _=RefreshAgentPersona(action=="personaLocal"?PersonaChoice.Local:PersonaChoice.Agent);return;
                }
                if(action=="forgetKeys"){StopDialogue();chatKeys.Update(Chat.url,Chat.protocol,null,true);QueueAgentForget(Chat.protocol);speechSecret.Clear();DialoguePreferences(4);Panel(false,"");return;}
                if(action=="hide"){if(Chat.protocol!=2 && !Chat.agentEnabled)StopDialogue();return;}
                if(action=="pause"){PauseSpeech(true);return;}
                if(action=="resume" || action=="retry"){ContinueSpeech();return;}
                if(action=="speak" && input.Length>0){
                    if(Chat.voice==0){Panel(false,Tr("Settings")+" → "+Tr("Speech"));return;}
                    if(!speechQueue.Append(ConversationKey,input)){Panel(false,"Speech queue full");return;}
                    lastSpeech=input;
                    if(request==null && sample==null && !speechPaused && failedSpeech==null && speechQueue.Take(ConversationKey,out var line))_ = RunDialogue(line,false,true);
                    else Panel();
                    return;
                }
                StopDialogue();
                if(action=="clear"){conversations.Remove(ConversationKey);lastSpeech="";}
                if(action=="replay")input=lastSpeech.Length>0?lastSpeech:ThreadLog.Lines.Count>0?ThreadLog.Lines[ThreadLog.Lines.Count-1]:"";
                if((action=="send" || action=="speak" || action=="replay") && input.Length>0){
                    _=RunDialogue(input,action=="send");return;
                }
                Panel(false,"");
            }catch(Exception e){
                string error=e is DialogueError || e is System.IO.IOException || e is FormatException && e.Message=="Invalid key."?e.Message:"Check settings and service address.";
                if(saving)DialoguePreferences(3,error);else Panel(false,error);
            }
        }

        async Task RunDialogue(string input,bool ask,bool queued=false)
        {
            if(!queued)StopDialogue();
            using var job=new CancellationTokenSource(timeoutMs);
            request=job;
            var o=JsonConvert.DeserializeObject<DialogueOptions>(JsonConvert.SerializeObject(Chat));
            var channel=transport;
            string owner=ConversationKey;
            int generation=revision;
            bool Current()=>this && job==request && owner==ConversationKey && generation==revision;
            var token=job.Token;
            string question=ask?input:null;
            bool synthesizing=false;
            try{
                if(ask){
                    if(!o.agentEnabled && o.protocol==1 && o.url.StartsWith("https://api.anthropic.com/") && credential.Length==0)
                        throw new DialogueError("Enter an API key in Connection.");
                    var log=ThreadLog;
                    var body=o.agentEnabled || o.protocol==2?null:log.Request(o,Prefs.persona??"",input);
                    draft=input;Panel(false,"Waiting…");
                    string key=credential;
                    var answer=o.protocol==2 || o.agentEnabled?await AgentReply(o,owner,input,key,token):
                        await DialogueDeadline.Await(Task.Run(()=>channel.Chat(o,body,key,token),token),token);
                    if(!Current())return;
                    token.ThrowIfCancellationRequested();
                    log.Lines.Add(input);log.Lines.Add(answer);log.Trim(Math.Max(2,o.history));
                    lastSpeech=input=answer;draft="";
                    DispatchEvent("chat");
                    if(!o.autoSpeak || o.voice==0)CharacterVoice("chat");
                    Panel(false,"");
                    if(!o.autoSpeak || o.voice==0){BeginDelivery(answer,null);return;}
                    job.CancelAfter(timeoutMs);
                }
                if(o.voice==0){Panel(false,Tr("Settings")+" → "+Tr("Chat settings")+" → "+Tr("Speech"));return;}
                if(!queued){
                    lastSpeech=input;
                    if(!speechQueue.Append(owner,input) || !speechQueue.Take(owner,out input))throw new DialogueError("Speech queue full");
                }
                synthesizing=speechPreparing=true;
                Panel(false,"Synthesizing…");
                string cache=Application.temporaryCachePath;
                string voiceKey=speechSecret.Get(o.voiceUrl,0);
                if(voiceKey.Length>0 && !(channel is IAuthenticatedSpeechTransport))throw new DialogueError("Speech transport does not support service keys");
                var audio=await DialogueDeadline.Await(Task.Run(()=>channel is IAuthenticatedSpeechTransport secured?secured.Speak(o,input,cache,voiceKey,token):channel.Speak(o,input,cache,token),token),token);
                if(!Current())return;
                token.ThrowIfCancellationRequested();
                if(trace)Debug.Log($"Dialog PCM rate={audio.Rate} frames={audio.Samples.Length/audio.Channels}");
                if(audio.Samples.Length<audio.Rate*audio.Channels/20)throw new DialogueError("No speech generated.");
                sample=audio;BeginDelivery(input,audio);
                speech.Stop();layer.Stop();typing.Stop();bubble.Stop();behavior.Wake();
                reader.clip=MakeClip("Dialogue",audio);reader.volume=o.volume;reader.Play();
                if(SpeechSuspended)reader.Pause();
                Panel(false,ringing!=Notice.None?"Reminder":speechPaused?"Paused":"Speaking…");
            }catch(Exception e){
                if(!Current())return;
                string error=token.IsCancellationRequested?"Timeout":e is DialogueError || e is PersonaConflict || (o.protocol==2 || o.agentEnabled) && e is System.IO.IOException?
                    e.Message:"Service unavailable or invalid response";
                if(e is DialogueError && e.Message=="Speech queue full"){failedSpeech=failedQuestion=null;}
                else if(synthesizing)failedSpeech=input;else if(question!=null)failedQuestion=question;
                draft="";Panel(false,error);
            }finally{if(job==request){request=null;speechPreparing=false;}}
        }
        Delivery delivery;
        SpeechPose performance;
        float deliveryStart,nextPortrait;
        bool trackReply;
        void BeginDelivery(string line,VoiceSample audio)
        {
            trackReply=audio!=null && ThreadLog.Lines.Count>0 && ThreadLog.Lines[ThreadLog.Lines.Count-1]==line;
            delivery=new Delivery(line,audio);
            deliveryStart=Time.unscaledTime;nextPortrait=0;
            behavior.Wake();behavior.Attend();
        }
        void Direct(float elapsed,float energy)
        {
            if(delivery==null)return;
            performance=delivery.At(elapsed,energy);
            if(Content.Ready && Time.unscaledTime>=nextPortrait){
                nextPortrait=Time.unscaledTime+1f/15;
                var span=delivery.Span(elapsed);
                if(Content.Speech(elapsed/delivery.Duration,energy,span.start,trackReply?span.count:0)!=0)
                    StartCoroutine(Illustrate(true));
            }
        }
        void UpdateDialogue()
        {
            if(Chat.discord && linkState!=links.Status){
                linkState=links.Status;
                if(request==null && sample==null && !busy)Panel(false,linkState);
            }
            var notice=links.TickGame(feedbackState,Time.unscaledTime);
            if(notice!=null && !busy && ringing==Notice.None){
                CharacterVoice("minecraft");
                if(!DispatchEvent("minecraft",notice))ShowMessage(notice.Default(Clock.chinese?SocialLinks.Chinese(notice.Label):Tr(notice.Label)),"minecraftStream");
            }
            bool alertActive=ringing!=Notice.None;
            if(speechAlertPaused!=alertActive){
                speechAlertPaused=alertActive;
                if(sample!=null){if(SpeechSuspended)reader.Pause();else reader.UnPause();}
                if(Speaking)Panel(false,alertActive?"Reminder":speechPaused?"Paused":sample!=null?"Speaking…":"");
            }
            if(SpeechSuspended){opening=wide=round=0;performance=default;return;}
            if(sample==null){
                if(request==null && failedSpeech==null && failedQuestion==null && speechQueue.Take(ConversationKey,out var pending)){_ = RunDialogue(pending,false,true);return;}
                if(delivery!=null){
                    float elapsed=Time.unscaledTime-deliveryStart;
                    if(elapsed>=delivery.Duration){delivery=null;performance=default;StartCoroutine(Illustrate());}
                    else Direct(elapsed,0);
                }
                return;
            }
            if(!reader.isPlaying){EndSpeech();Panel(false,"");return;}
            int from=reader.timeSamples*sample.Channels;
            int end=Math.Min(sample.Samples.Length,from+sample.Rate*sample.Channels/30);
            // Approximate vowel shape from first-difference energy, normalized for sample rate.
            float power=0,change=0;
            for(int i=from;i<end;i++){
                float value=sample.Samples[i];
                power+=value*value;
                if(i>=from+sample.Channels){
                    float step=value-sample.Samples[i-sample.Channels];
                    change+=step*step;
                }
            }
            float rms=Mathf.Sqrt(power/Math.Max(1,end-from));
            float target=Mathf.Clamp01((rms-.007f)*8);
            opening=Mathf.MoveTowards(opening,target,Time.unscaledDeltaTime*(target>opening?19:10));
            float brightness=Mathf.Sqrt(change/Mathf.Max(.00001f,power))*sample.Rate/(2*Mathf.PI);
            float mix=1-Mathf.Exp(-Time.unscaledDeltaTime*17);
            wide=Mathf.Lerp(wide,opening*.5f*Mathf.InverseLerp(1100,2600,brightness),mix);
            round=Mathf.Lerp(round,opening*.55f*Mathf.InverseLerp(950,380,brightness),mix);
            float total=wide+round;
            if(total>opening*.8f){float normalize=opening*.8f/total;wide*=normalize;round*=normalize;}
            Direct((float)reader.timeSamples/sample.Rate,opening);
        }
    }
}
