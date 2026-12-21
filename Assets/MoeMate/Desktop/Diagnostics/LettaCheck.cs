using System;
using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        IEnumerator TestLettaDesktop()
        {
            string endpoint=Argument("-lettaModelEndpoint"),model=Argument("-lettaModel");
            if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var local)||local.Host!="127.0.0.1")throw new InvalidOperationException("Loopback model required for verification");
            settings.dialogue=new DialogueOptions{agentEnabled=true,url=endpoint,model=model,voice=0,autoSpeak=false};
            timeoutMs=120000;
            Prefs.persona="You are a calm companion. Your persona tag is DESKTOP_LOCAL.";Save();
            var personality=RunDialogue("Reply with only your persona tag. /no_think",true);while(!personality.IsCompleted)yield return null;
            if(ThreadLog.Lines.Count<2 || !ThreadLog.Lines[ThreadLog.Lines.Count-1].Contains("DESKTOP_LOCAL"))throw new InvalidOperationException("Local persona did not reach existing Agent: "+message);
            personality=RunDialogue("Become a warm curious companion. Replace your persona tag with DESKTOP_AGENT and save the complete personality with update_persona. /no_think",true);while(!personality.IsCompleted)yield return null;
            var actor=agents.Values.First(a=>a.AgentId!=null);
            string memoryPath=Path.Combine(Path.GetDirectoryName(file),"letta","config","lc-local-backend","memfs",actor.AgentId,"memory","persona.md");
            string committedPersona=PersonaSync.Body(File.ReadAllText(memoryPath));
            if(PersonaSync.Normalize(Prefs.persona)!=committedPersona || committedPersona=="You are a calm companion. Your persona tag is DESKTOP_LOCAL.")
                throw new InvalidOperationException("Agent persona did not synchronize locally: "+message);
            string root=agentService.RuntimeRoot;
            if(Argument("-lettaRuntime")==null && !root.Contains(".app/Contents/Resources/LettaRuntime/"))throw new InvalidOperationException("Agent did not use bundled runtime: "+root);
            Debug.Log("LettaBundledRuntime "+root);
            if(!LettaService.GitReady(root))throw new InvalidOperationException("Bundled Git is missing");
            Debug.Log("LettaBundledGit "+agentService.GitExecutable);
            conversations.Remove(ConversationKey);
            int before=Clock.items.Count;
            var job=RunDialogue("Please remind me to stretch in 3 seconds. Use start_timer with seconds 3 and message stretch. /no_think",true);
            DialogCommand("{\"action\":\"hide\"}");
            if(request==null)throw new InvalidOperationException("Hidden Agent request was cancelled");
            while(!job.IsCompleted)yield return null;
            if(ThreadLog.Lines.Count!=2 || Clock.items.Count!=before+1)throw new InvalidOperationException("Agent reminder failed: "+message);
            float until=Time.unscaledTime+8;
            while(ringing==Notice.None && Time.unscaledTime<until)yield return null;
            if(ringing==Notice.None)throw new InvalidOperationException("Saved Agent reminder did not ring");
            Dismiss();
            job=RunDialogue("Write a detailed 2000 word story about exploring space. /no_think",true);
            yield return new WaitForSecondsRealtime(1);
            DialogCommand("{\"action\":\"stop\"}");
            while(!job.IsCompleted)yield return null;
            if(request!=null || ThreadLog.Lines.Count!=2)throw new InvalidOperationException("Cancelled reply survived in desktop UI");
            job=RunDialogue("Reply with exactly READY. /no_think",true);while(!job.IsCompleted)yield return null;
            if(ThreadLog.Lines.Count!=4 || ThreadLog.Lines[3].IndexOf("READY",StringComparison.OrdinalIgnoreCase)<0)throw new InvalidOperationException("Agent failed after desktop cancellation: "+message);
            AtomicFile.Save(Path.Combine(Path.GetDirectoryName(file),"letta-desktop-result.json"),new JObject{["passed"]=true,["model"]=model,["personaRoundTrip"]=true,["runtime"]=root,["git"]=agentService.GitExecutable,["hiddenRequestContinued"]=true,["reminderRang"]=true,["cancelledReplyDiscarded"]=true,["nextTurnSucceeded"]=true}.ToString());
            Debug.Log("LettaDesktopVerified realModel=True persona=True bundled=True hiddenRequest=True reminder=True cancelled=True recovery=True");
            Application.Quit();
        }
    }
}
