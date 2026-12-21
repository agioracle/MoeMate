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
        IEnumerator TestApiCredentialsDesktop()
        {
            const string first="MOEMATE_TEST_API_FIRST",second="MOEMATE_TEST_API_SECOND";
            string endpoint=Argument("-lettaModelEndpoint"),phase=Argument("-credentialPhase");
            if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var url) || url.Host!="127.0.0.1")throw new InvalidOperationException("Loopback credential fixture required");
            void Configure(bool agent,string key=""){
                var options=new DialogueOptions{agentEnabled=agent,url=endpoint,model="credential-test",voice=0,autoSpeak=false};
                DialogCommand(new JObject{["action"]="save",["options"]=JObject.FromObject(options),["persona"]=Prefs.persona,["key"]=key}.ToString());
                if(Chat.agentEnabled!=agent || Chat.url!=endpoint)throw new InvalidOperationException("Credential settings were not applied");
            }
            IEnumerator Probe(string marker,bool expected=true){
                int before=ThreadLog.Lines.Count;var turn=RunDialogue(marker,true);
                while(!turn.IsCompleted)yield return null;
                bool replied=ThreadLog.Lines.Count>before && ThreadLog.Lines.Last().Contains("READY");
                if(replied!=expected)throw new InvalidOperationException("Credential request failed in "+phase+": "+message);
            }
            if(phase=="first"){
                Configure(false,first);yield return Probe("VERIFY_FIRST");
                Configure(true);yield return Probe("VERIFY_FIRST");
                Configure(false);
            }else if(phase=="restart"){
                if(credential!=first)throw new InvalidOperationException("Saved API key did not survive app restart");
                yield return Probe("VERIFY_FIRST");Configure(true);yield return Probe("VERIFY_FIRST");
                Configure(true,second);yield return Probe("VERIFY_SECOND");
                Configure(false);yield return Probe("VERIFY_SECOND");
                DialogCommand("{\"action\":\"forgetKeys\"}");
                while(!agentProviderChange.IsCompleted)yield return null;
                if(credential!="")throw new InvalidOperationException("API key was not forgotten");
                yield return Probe("VERIFY_FORGOTTEN",false);
                Configure(true);yield return Probe("VERIFY_FORGOTTEN",false);Configure(false);
            }else if(phase=="forgotten"){
                if(credential!="")throw new InvalidOperationException("Forgotten API key returned after restart");
                yield return Probe("VERIFY_FORGOTTEN",false);
                Configure(false,second);yield return Probe("VERIFY_SECOND");
                Configure(true);yield return Probe("VERIFY_SECOND");Configure(false);
            }else throw new InvalidOperationException("Unknown credential verification phase");
            string root=Path.GetDirectoryName(file);
            if(File.ReadAllText(file).Contains(first) || File.ReadAllText(file).Contains(second))throw new InvalidOperationException("API key leaked into desktop settings");
            if(File.Exists(Path.Combine(root,"api-credentials.json.bak")))throw new InvalidOperationException("Historical API key retained in backup");
            AtomicFile.Save(Path.Combine(root,"credential-"+phase+"-result.json"),new JObject{["passed"]=true,["phase"]=phase,["ordinaryAndAgent"]=true,["secretInSettings"]=false}.ToString());
            Debug.Log("ApiCredentialsProfile "+root);
            Debug.Log("ApiCredentialsVerified phase="+phase+" persisted=True ordinary=True agent=True");Application.Quit();
        }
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
