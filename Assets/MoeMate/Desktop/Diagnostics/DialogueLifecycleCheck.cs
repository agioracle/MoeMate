using System;using System.Collections;using System.IO;using System.Linq;using System.Threading;using System.Threading.Tasks;using UnityEngine;using Newtonsoft.Json;
namespace MoeMate.Desktop {public sealed partial class Companion {
    // Fault injection: a provider that deliberately ignores cancellation, over real loopback HTTP.
    sealed class LateTransport:IDialogueTransport,IAuthenticatedSpeechTransport {
        readonly DefaultDialogueTransport inner=new();
        public Task<string> Chat(DialogueOptions o,string body,string key,CancellationToken token)=>inner.Chat(o,body,key,CancellationToken.None);
        public Task<VoiceSample> Speak(DialogueOptions o,string text,string cache,CancellationToken token)=>inner.Speak(o,text,cache,CancellationToken.None);
        public Task<VoiceSample> Speak(DialogueOptions o,string text,string cache,string key,CancellationToken token)=>inner.Speak(o,text,cache,key,CancellationToken.None);
    }
    void RequireDialogue(bool valid,string stage){if(!valid)throw new InvalidOperationException("Dialogue lifecycle "+stage+" · "+message);}
    IEnumerator TestDialogueLifecycle(){
        string endpoint=Argument("-dialogScopeEndpoint");
        if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var local) || local.Host!="127.0.0.1")throw new InvalidOperationException("Loopback fixture required");
        var entries=settings.library.ToArray();
        const string chatKey="QA_CHAT_SESSION_ONLY",voiceKey="QA_VOICE_SESSION_ONLY";
        foreach(var entry in entries){
            if(profile!=entry)Load(entry.path);while(busy || poolBusy || wearBusy)yield return null;
            string id=entry.id.Substring(0,10);
            ConfigureDialogue(new DefaultDialogueTransport(),5000);
            settings.dialogue=new DialogueOptions{url=endpoint+"/chat",voiceUrl=endpoint+"/tts",model="fixture",voice=2,authorized=true,reference="QA_ONLY",autoSpeak=true,volume=0};
            credential=chatKey;speechSecret.Update(Chat.voiceUrl,0,voiceKey);conversations.Remove(ConversationKey);Panel(true);
            var task=RunDialogue("hello-"+id,true);while(!task.IsCompleted)yield return null;
            RequireDialogue(sample!=null && reader.isPlaying && ThreadLog.Lines.Count==2,"first speech");
            var first=reader.clip;
            yield return new WaitForSecondsRealtime(.2f);
            DialogCommand("{\"action\":\"speak\",\"input\":\"second\"}");
            RequireDialogue(speechQueue.Count==1,"FIFO queued");
            DialogCommand("{\"action\":\"pause\"}");int at=reader.timeSamples;
            yield return new WaitForSecondsRealtime(.3f);
            RequireDialogue(speechPaused && sample!=null && reader.timeSamples==at && opening==0 && performance.Smile==0,"paused position and mouth");
            host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),id+"-paused.png");yield return new WaitForEndOfFrame();
            DialogCommand("{\"action\":\"resume\"}");
            float until=Time.unscaledTime+6;
            while((!reader.isPlaying || reader.clip==first) && Time.unscaledTime<until)yield return null;
            RequireDialogue(reader.isPlaying && reader.clip!=first && speechQueue.Count==0,"resumed FIFO");
            yield return new WaitForSecondsRealtime(.25f);
            host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),id+"-playing.png");yield return new WaitForEndOfFrame();
            RequireDialogue(opening>0,"actual mouth channel");
            DialogCommand("{\"action\":\"speak\",\"input\":\"cancel pending\"}");DialogCommand("{\"action\":\"stop\"}");
            RequireDialogue(sample==null && !reader.isPlaying && speechQueue.Count==0 && opening==0 && delivery==null,"stop flushes");
            Chat.voiceUrl=endpoint+"/tts-long";speechSecret.Update(Chat.voiceUrl,0,voiceKey);
            task=RunDialogue("reminder interruption",false);while(!task.IsCompleted)yield return null;
            Clock.Start(Now,1);Clock.items.Last().volume=0;Clock.items.Last().sound="";
            until=Time.unscaledTime+3;while(ringing==Notice.None && Time.unscaledTime<until)yield return null;
            yield return null;at=reader.timeSamples;yield return new WaitForSecondsRealtime(.25f);
            RequireDialogue(ringing!=Notice.None && reader.timeSamples==at && opening==0,"reminder pauses speech");
            Dismiss();yield return new WaitForSecondsRealtime(.2f);
            RequireDialogue(reader.isPlaying && reader.timeSamples>at,"reminder resumes speech");StopDialogue();
            Chat.voiceUrl=endpoint+"/tts-retry";speechSecret.Update(Chat.voiceUrl,0,voiceKey);
            DialogCommand(JsonConvert.SerializeObject(new{action="speak",input="recover-"+id}));while(request!=null)yield return null;
            RequireDialogue(failedSpeech!=null && message.Contains("503"),"TTS error");
            DialogCommand("{\"action\":\"speak\",\"input\":\"after retry\"}");DialogCommand("{\"action\":\"retry\"}");while(request!=null)yield return null;
            RequireDialogue(reader.isPlaying && failedSpeech==null && speechQueue.Count==1,"TTS retry retains tail");StopDialogue();
            Chat.url=endpoint+"/auth";credential="WRONG";Chat.voice=0;
            task=RunDialogue("auth-"+id,true);while(!task.IsCompleted)yield return null;
            RequireDialogue(failedQuestion!=null && message.Contains("401"),"key error feedback");
            DialogCommand(JsonConvert.SerializeObject(new{action="save",options=Chat,persona=Prefs.persona,key=chatKey}));
            RequireDialogue(failedQuestion!=null,"key save keeps retry");
            DialogCommand("{\"action\":\"retry\"}");while(request!=null)yield return null;
            RequireDialogue(failedQuestion==null && ThreadLog.Lines.Count==4,"authenticated retry");
            RequireDialogue(!settings.Serialize().Contains(chatKey) && !File.ReadAllText(file).Contains(voiceKey),"keys not persisted");
            ConfigureDialogue(new LateTransport(),5000);Chat.url=endpoint+"/slow-chat";credential=chatKey;
            task=RunDialogue("late clear-"+id,true);yield return new WaitForSecondsRealtime(.1f);
            DialogCommand("{\"action\":\"clear\"}");while(!task.IsCompleted)yield return null;
            RequireDialogue(ThreadLog.Lines.Count==0 && request==null && delivery==null,"late chat after clear");
            yield return new WaitForSecondsRealtime(2);
            RequireDialogue(ThreadLog.Lines.Count==0,"detached late chat discarded");
            Chat.voice=2;Chat.voiceUrl=endpoint+"/slow-tts";speechSecret.Update(Chat.voiceUrl,0,voiceKey);
            task=RunDialogue("late speech",false);yield return new WaitForSecondsRealtime(.1f);CloseDialogue();
            while(!task.IsCompleted)yield return null;
            RequireDialogue(sample==null && !reader.isPlaying && speechQueue.Count==0,"late TTS after close");
            yield return new WaitForSecondsRealtime(2);
            RequireDialogue(sample==null && !reader.isPlaying,"detached late speech discarded");
            Chat.voice=0;
            task=RunDialogue("late switch-"+id,true);yield return new WaitForSecondsRealtime(.1f);
            var other=entries.First(e=>e!=entry);Load(other.path);while(busy || poolBusy || wearBusy)yield return null;
            while(!task.IsCompleted)yield return null;
            RequireDialogue(request==null && !reader.isPlaying && speechQueue.Count==0,"late switch");
            yield return new WaitForSecondsRealtime(2);
            ConfigureDialogue(new LateTransport(),200);Chat.url=endpoint+"/slow-chat";credential=chatKey;Chat.voice=0;
            int turns=ThreadLog.Lines.Count;float began=Time.unscaledTime;task=RunDialogue("uncooperative timeout",true);while(!task.IsCompleted)yield return null;
            RequireDialogue(Time.unscaledTime-began<.8f && message=="Timeout","uncooperative deadline");
            yield return new WaitForSecondsRealtime(2);RequireDialogue(ThreadLog.Lines.Count==turns,"late after deadline");
            ConfigureDialogue(new DefaultDialogueTransport(),200);Chat.url=endpoint+"/timeout";credential=chatKey;Chat.voice=0;
            task=RunDialogue("timeout-"+id,true);while(!task.IsCompleted)yield return null;
            RequireDialogue(failedQuestion!=null && message=="Timeout","timeout feedback");
            int beforeRetry=ThreadLog.Lines.Count;
            DialogCommand("{\"action\":\"retry\"}");while(request!=null)yield return null;
            if(failedQuestion!=null){
                // A second 200ms expiry is valid; it must retain the exact retry and history.
                RequireDialogue(failedQuestion=="timeout-"+id && message=="Timeout" && ThreadLog.Lines.Count==beforeRetry,"retry timeout preserves request");
                Debug.Log("DialogueShortRetryExpired "+id+" retained=True");
                timeoutMs=5000; // Separate recovery from the strict short-deadline check above.
                DialogCommand("{\"action\":\"retry\"}");while(request!=null)yield return null;
            }
            RequireDialogue(failedQuestion==null && ThreadLog.Lines.Count==beforeRetry+2,"timeout retry");
            DialogCommand("{\"action\":\"forgetKeys\"}");
            RequireDialogue(credential=="" && speechSecret.Get(Chat.voiceUrl,0)=="","forget credentials");
            Debug.Log("DialogueLifecycleVerified "+id+" FIFO pause resume stop retry auth clear lateChat lateTTS switch timeout privacy");
        }
        Application.Quit();
    }
}}
