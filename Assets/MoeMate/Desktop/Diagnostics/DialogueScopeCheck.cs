using System;using System.Collections;using System.IO;using System.Linq;using UnityEngine;using Newtonsoft.Json;
namespace MoeMate.Desktop {public sealed partial class Companion {
    IEnumerator TestDialogueScope(){
        string endpoint=Argument("-dialogScopeEndpoint");
        if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var local) || local.Host!="127.0.0.1")throw new InvalidOperationException("Loopback fixture required");
        var entries=settings.library.ToArray();
        foreach(var entry in entries){
            if(profile!=entry)Load(entry.path);while(busy || poolBusy || wearBusy)yield return null;
            ConfigureDialogue(new DefaultDialogueTransport(),3000);
            settings.dialogue=new DialogueOptions{url=endpoint+"/chat",model="local-fixture",autoSpeak=false,voice=0};
            conversations.Remove(ConversationKey);Panel(true);
            var task=RunDialogue("hello",true);while(!task.IsCompleted)yield return null;
            if(ThreadLog.Lines.Count!=2 || request!=null)throw new InvalidOperationException("Chat failed "+message);
            var next=JsonConvert.DeserializeObject<DialogueOptions>(JsonConvert.SerializeObject(Chat));next.url=endpoint+"/other";
            DialogCommand(JsonConvert.SerializeObject(new{action="save",options=next,persona=Prefs.persona}));
            if(ThreadLog.Lines.Count!=2)throw new InvalidOperationException("Service change erased character history");
            Chat.url=endpoint+"/slow";task=RunDialogue("late",true);yield return new WaitForSecondsRealtime(.1f);
            DialogCommand("{\"action\":\"clear\"}");while(!task.IsCompleted)yield return null;
            yield return new WaitForSecondsRealtime(1);
            if(ThreadLog.Lines.Count!=0 || request!=null || reader.isPlaying || delivery!=null)throw new InvalidOperationException("Late response survived clear");
            Chat.url=endpoint+"/chat";task=RunDialogue("thank you!",true);while(!task.IsCompleted)yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            if(ThreadLog.Lines.Count!=2 || performance.Smile<=0)throw new InvalidOperationException("Reply delivery failed");
            host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),entry.id.Substring(0,10)+".png");yield return new WaitForEndOfFrame();
            Debug.Log("DialogueScopeVerified "+entry.id.Substring(0,10)+" history=2 cancelled=True servicePreserved=True");
            Chat.url=endpoint+"/slow";task=RunDialogue("late switch",true);yield return new WaitForSecondsRealtime(.1f);
            var other=entries.First(e=>e!=entry);Load(other.path);while(busy || poolBusy || wearBusy)yield return null;
            while(!task.IsCompleted)yield return null;
            yield return new WaitForSecondsRealtime(1);
            if(request!=null || reader.isPlaying)throw new InvalidOperationException("Late response survived switch");
        }
        Application.Quit();
    }
}}
