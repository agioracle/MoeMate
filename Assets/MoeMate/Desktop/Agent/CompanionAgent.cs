using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        Task agentProviderChange=Task.CompletedTask;
        LettaService agentService;
        string providerSignature,providerModel;
        int providerProcess;
        readonly Dictionary<string,LettaSession> agents=new();
        readonly Dictionary<string,PersonaConflict> personaConflicts=new();
        readonly HashSet<LettaSession> interruptedAgents=new();
        LettaService LocalAgentService()
        {
            string runtime=trace?Argument("-lettaRuntime"):null;
            bool bundled=false;
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            if(runtime==null){
                string executable=System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                runtime=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(executable),"..","Resources","LettaRuntime",LettaService.BundledPlatform));
                bundled=true;
            }
#else
            string staged=Path.Combine(Application.streamingAssetsPath,"LettaRuntime",LettaService.BundledPlatform);
            if(runtime==null && Directory.Exists(staged)){runtime=staged;bundled=true;}
#endif
            return agentService??=new LettaService(Path.Combine(Path.GetDirectoryName(file),"letta"),runtime,bundled);
        }
        void QueueAgentForget(int protocol)=>agentProviderChange=ForgetAgentProvider(protocol);
        async Task ForgetAgentProvider(int protocol)
        {
            if(!Directory.Exists(Path.Combine(Path.GetDirectoryName(file),"letta","config")))return;
            try{using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));var service=LocalAgentService();await service.EnsureAsync(timeout.Token);
                await LettaProvider.ForgetAsync(service.Endpoint,service.Token,protocol,timeout.Token);providerSignature=null;
                if(!Chat.agentEnabled)DisposeAgents();}
            catch(Exception){if(this)Panel(false,"Could not remove saved Agent credentials. Retry Forget key.");}
        }
        async Task WarmAgentService()
        {
            try{var service=LocalAgentService();service.Status=state=>{if(this && Chat.agentEnabled && request==null)Panel(false,state);};await service.EnsureAsync(CancellationToken.None);}
            catch(OperationCanceledException){}
            catch(Exception error){if(this && Chat.agentEnabled)Panel(false,error is IOException?error.Message:"Could not start local Agent service.");}
        }
        async Task<LettaSession> AgentSession(DialogueOptions options,string owner,string key,CancellationToken token)
        {
            var target=PersonaPreferences(owner)??throw new IOException("Character no longer exists");
            string initialPersona=target.persona;
            await agentProviderChange;
            string endpoint=options.url,model=options.model,auth="";
            if(options.agentEnabled){
                LocalAgentService();
                agentService.Status=state=>{if(this && owner==ConversationKey && request!=null)Panel(false,state);};
                await agentService.EnsureAsync(token);
                endpoint=agentService.Endpoint;auth=agentService.Token;
                string signature=options.url+"\n"+options.model+"\n"+options.protocol+"\n"+key;
                if(signature!=providerSignature || providerProcess!=agentService.ProcessId){
                    providerModel=await LettaProvider.ConfigureAsync(endpoint,auth,options.url,options.model,options.protocol,key,token,reuseSavedKey:false);
                    providerSignature=signature;providerProcess=agentService.ProcessId;
                }
                model=providerModel;
            }
            string identity=auth+"\n"+owner+"\n"+options.url+"\n"+options.model;
            if(!agents.TryGetValue(identity,out var session)){
                session=new LettaSession(Path.Combine(Path.GetDirectoryName(file),"agents"),owner,endpoint,model,initialPersona,
                    (name,args,id)=>RunAgentTool(owner,name,args,id),auth,options.agentEnabled);
                agents.Add(identity,session);
            }
            if(interruptedAgents.Contains(session)){
                await session.RecoverAsync(token);interruptedAgents.Remove(session);
            }
            return session;
        }
        CharacterPreferences PersonaPreferences(string owner)=>owner=="demo"?settings.orbitPreferences:settings.library.Find(p=>p.BindingKey==owner)?.preferences;
        async Task SyncPersona(LettaSession session,string owner,CancellationToken token,PersonaChoice choice=PersonaChoice.Automatic)
        {
            var prefs=PersonaPreferences(owner);if(prefs==null)throw new IOException("Character no longer exists");
            try{
                await session.SynchronizePersonaAsync(()=>prefs.persona,value=>{
                    if(value.Length>4096 || !this || PersonaPreferences(owner)!=prefs)return false;
                    string previous=prefs.persona;prefs.persona=value;
                    if(TrySave())return true;prefs.persona=previous;return false;
                },token,choice);
                personaConflicts.Remove(owner);
            }catch(PersonaConflict conflict){personaConflicts[owner]=conflict;throw;}
        }
        async Task RefreshAgentPersona(PersonaChoice choice=PersonaChoice.Automatic)
        {
            string owner=ConversationKey;
            if(!Chat.agentEnabled && Chat.protocol!=2)return;
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(2));
            try{
                var options=JsonConvert.DeserializeObject<DialogueOptions>(JsonConvert.SerializeObject(Chat));
                var session=await AgentSession(options,owner,credential,timeout.Token);
                await SyncPersona(session,owner,timeout.Token,choice);
                if(this && owner==ConversationKey)DialoguePreferences(6);
            }catch(Exception error){if(this && owner==ConversationKey){if(error is PersonaConflict)DialoguePreferences(6);Panel(false,error is PersonaConflict?error.Message:"Persona sync pending. Your local changes are saved.");}}
        }
        async Task<string> AgentReply(DialogueOptions options,string owner,string input,string key,CancellationToken token)
        {
            var session=await AgentSession(options,owner,key,token);
            try{
                await SyncPersona(session,owner,token);
                if(this && owner==ConversationKey)DialoguePreferences(6);
                string reply=await session.ChatAsync(input,token);
                await SyncPersona(session,owner,token);
                if(this && owner==ConversationKey)DialoguePreferences(6);
                return reply;
            }catch(Exception error){if(error is PersonaConflict && this && owner==ConversationKey)DialoguePreferences(6,error.Message);interruptedAgents.Add(session);throw;}
        }
        Task<string> RunAgentTool(string owner,string name,JObject input,string callId)
        {
            // Called on Unity's synchronization context, never from Task.Run.
            if(!this || owner!=ConversationKey || request==null || request.IsCancellationRequested)
                throw new OperationCanceledException("Character request is no longer active");
            var result=AgentReminders.Execute(Clock,TrySave,Now,owner,name,input,callId);
            ClockPanel();return result;
        }
        void DisposeAgents(){foreach(var agent in agents.Values)agent.Dispose();agents.Clear();interruptedAgents.Clear();personaConflicts.Clear();agentService?.Dispose();agentService=null;providerSignature=providerModel=null;providerProcess=0;}
    }
}
