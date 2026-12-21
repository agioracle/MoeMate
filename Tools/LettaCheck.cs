using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using MoeMate;
using MoeMate.Desktop;
class LettaCheck
{
    static void Check(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("PASS "+label);}
    static async Task Main(string[] args){
        string root=args[0],endpoint=args.Length>1?args[1]:"ws://127.0.0.1:14502/ws";
        if(endpoint=="--managed" || endpoint=="--real" || endpoint=="--provider-config" || endpoint=="--persona-real"){
            string runtime=args.Length>2?args[2]:null;
            using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(20));var managedToken=timeout.Token;
            string incomplete=Path.Combine(root,"incomplete bundle");
            Directory.CreateDirectory(Path.Combine(incomplete,"node_modules","node","bin"));
            Directory.CreateDirectory(Path.Combine(incomplete,"node_modules","@letta-ai","letta-code"));
            File.WriteAllText(Path.Combine(incomplete,"node_modules","node","bin","node"),"");
            File.WriteAllText(Path.Combine(incomplete,"node_modules","node","package.json"),new JObject{["version"]=LettaService.NodeVersion}.ToString());
            File.WriteAllText(Path.Combine(incomplete,"node_modules","@letta-ai","letta-code","letta.js"),"");
            File.WriteAllText(Path.Combine(incomplete,"node_modules","@letta-ai","letta-code","package.json"),new JObject{["version"]=LettaService.Version}.ToString());
            using(var noGit=new LettaService(Path.Combine(root,"missing git profile"),incomplete,true)){
                try{await noGit.EnsureAsync(managedToken);throw new Exception("Missing bundled Git accepted");}
                catch(IOException error){Check(error.Message.Contains("Bundled Git runtime") && noGit.ProcessId==0,"missing bundled Git fails without system Git or download fallback");}
            }
            string missingRuntime=Path.Combine(root,"missing runtime");
            using(var missing=new LettaService(Path.Combine(root,"missing profile"),missingRuntime,true)){
                try{await missing.EnsureAsync(managedToken);throw new Exception("Missing bundled runtime accepted");}
                catch(IOException error){Check(error.Message.Contains("Bundled Agent runtime") && !Directory.Exists(missingRuntime),"missing bundle never falls back to npm installation");}
            }
            string managedRoot=Path.Combine(root,"managed profile");
            using var service=new LettaService(managedRoot,runtime,LettaService.GitReady(runtime));
            if(LettaService.GitReady(runtime)){
                var environment=LettaService.ServerEnvironment(runtime,"/blocked");
                Check(environment["PATH"].StartsWith(Path.Combine(runtime,"git","bin")+Path.PathSeparator+Path.Combine(runtime,"node_modules","node","bin")) && environment["GIT_EXEC_PATH"]==Path.Combine(runtime,"git","libexec","git-core"),"bundled Git and Node precede system tools with bundled helpers");
                Console.WriteLine("Bundled Git "+service.GitExecutable);
            }
            await service.EnsureAsync(managedToken);int firstPid=service.ProcessId;string stableEndpoint=service.Endpoint;
            Check(firstPid>0,"managed service auto start and authenticated readiness");
            using(var competing=new LettaService(managedRoot,runtime)){
                try{await competing.EnsureAsync(managedToken);throw new Exception("Duplicate service owner accepted");}catch(IOException){}
                Check(service.ProcessId==firstPid,"competing manager does not terminate owned service");
            }
            await service.EnsureAsync(managedToken);Check(firstPid==service.ProcessId,"service reuse");
            service.Stop();await service.EnsureAsync(managedToken);
            Check(service.ProcessId!=firstPid && service.Endpoint==stableEndpoint,"managed restart preserves endpoint");
            if(endpoint=="--managed"){
                int stopped=service.ProcessId;service.Dispose();
                Check(service.ProcessId==0,"service shutdown disposes owned process");
                return;
            }
            string url=args[3],modelName=args[4];
            if(endpoint=="--provider-config"){
                string authPath=Path.Combine(managedRoot,"config","lc-local-backend","providers","auth.json");
                const string fixtureKey="MOEMATE_TEST_ONLY_NOT_A_REAL_KEY";
                await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,fixtureKey,managedToken);
                Check((string)JObject.Parse(File.ReadAllText(authPath))["providers"]?["openai-compatible"]?["auth"]?["key"]==fixtureKey,"official provider API saves supplied key");
                await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,"",managedToken);
                Check((string)JObject.Parse(File.ReadAllText(authPath))["providers"]?["openai-compatible"]?["auth"]?["key"]==fixtureKey,"existing provider key is reused without reentry");
                await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,"",managedToken,reuseSavedKey:false);
                Check((string)JObject.Parse(File.ReadAllText(authPath))["providers"]?["openai-compatible"]?["auth"]?["key"]!=fixtureKey,"explicitly forgotten key is not reused from Letta provider storage");
                await LettaProvider.ForgetAsync(service.Endpoint,service.Token,0,managedToken);
                Check(JObject.Parse(File.ReadAllText(authPath))["providers"]?["openai-compatible"]==null,"forget removes saved provider credentials");
                File.WriteAllText(Path.Combine(root,"provider-result.json"),new JObject{["passed"]=true,["keyWasSynthetic"]=true}.ToString());return;
            }
            string model=await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,"",managedToken);
            Console.WriteLine("Real model "+model);
            if(endpoint=="--persona-real"){
                string local="You are a calm companion. Your persona tag is LOCAL_ORBIT.";
                bool Apply(string next){local=next;AtomicFile.Save(Path.Combine(root,"persona.json"),new JObject{["persona"]=local}.ToString());return true;}
                LettaSession PersonaSession(string owner,string initial)=>new LettaSession(Path.Combine(root,"persona-bindings"),owner,service.Endpoint,model,initial,(name,input,id)=>Task.FromResult("unused"),service.Token,true);
                string agentId;
                using(var actor=PersonaSession("actor-A",local)){
                    await actor.SynchronizePersonaAsync(()=>local,Apply,managedToken);agentId=actor.AgentId;
                    local="You are a precise companion. Your persona tag is LOCAL_PRECISE.";
                    await actor.SynchronizePersonaAsync(()=>local,Apply,managedToken);
                    string answer=await actor.ChatAsync("Reply with only your persona tag. /no_think",managedToken);Console.WriteLine(answer);
                    Check(answer.Contains("LOCAL_PRECISE"),"real model uses updated local persona on existing Agent");
                    Console.WriteLine(await actor.ChatAsync("Change your personality to warm and curious. Set your persona tag to AGENT_CURIOUS, replacing any previous tag. Save the complete persona with update_persona. /no_think",managedToken));
                    await actor.SynchronizePersonaAsync(()=>local,Apply,managedToken);
                    Check(local.Contains("AGENT_CURIOUS") && File.ReadAllText(Path.Combine(root,"persona.json")).Contains("AGENT_CURIOUS"),"real Agent persona pulled and saved locally");
                }
                service.Stop();await service.EnsureAsync(managedToken);
                using var restoredActor=PersonaSession("actor-A",local);
                await restoredActor.SynchronizePersonaAsync(()=>local,Apply,managedToken);
                Check(restoredActor.AgentId==agentId,"persona sync preserves Agent identity across restart");
                string restoredReply=await restoredActor.ChatAsync("Reply with only your persona tag. /no_think",managedToken);
                Check(restoredReply.Contains("AGENT_CURIOUS"),"real model persona survives runtime restart");
                using var otherActor=PersonaSession("actor-B","You are an independent companion. Your tag is OTHER_PUFF.");
                string otherReply=await otherActor.ChatAsync("Reply with only your persona tag. /no_think",managedToken);
                Check(otherReply.Contains("OTHER_PUFF") && !otherReply.Contains("AGENT_CURIOUS"),"real model persona isolation");
                Console.WriteLine(await restoredActor.ChatAsync("Change your personality to playful, set your persona tag to AGENT_PLAYFUL, replacing the previous tag, and save with update_persona. /no_think",managedToken));
                local="You are a thoughtful companion. Your persona tag is LOCAL_THOUGHTFUL.";
                try{await restoredActor.SynchronizePersonaAsync(()=>local,Apply,managedToken);throw new Exception("Concurrent edits overwritten");}catch(PersonaConflict conflict){Check(conflict.Local==local && conflict.Agent.Contains("AGENT_PLAYFUL"),"real persona concurrent edits preserved");}
                await restoredActor.SynchronizePersonaAsync(()=>local,Apply,managedToken,PersonaChoice.Local);
                string resolved=await restoredActor.ChatAsync("Reply with only your persona tag. /no_think",managedToken);
                Check(resolved.Contains("LOCAL_THOUGHTFUL"),"real model explicit local conflict resolution");
                File.WriteAllText(Path.Combine(root,"persona-result.json"),new JObject{["passed"]=true,["agentId"]=agentId,["model"]=model}.ToString());return;
            }
            var realClock=new Reminders();string reminderPath=Path.Combine(root,"real-reminders.json");
            Task<string> RealTool(string name,JObject input,string id)=>AgentReminders.Execute(realClock,()=>{AtomicFile.Save(reminderPath,Newtonsoft.Json.JsonConvert.SerializeObject(realClock));return true;},DateTimeOffset.UtcNow.ToUnixTimeSeconds(),"A",name,input,id);
            LettaSession Session(string owner)=>new LettaSession(Path.Combine(root,"bindings"),owner,service.Endpoint,model,
                "You are a helpful personal companion. Save important user facts using update_user_memory. Use start_timer for reminders. Never invent saved results. Be concise. /no_think",RealTool,service.Token,true){Status=message=>Console.WriteLine(owner+" "+message)};
            string fact="MOE"+Guid.NewGuid().ToString("N").Substring(0,8);
            using(var first=Session("A")){
                Console.WriteLine(await first.ChatAsync("My private project codename is "+fact+". Please remember it across restarts. /no_think",managedToken));
                Check(Directory.GetFiles(Path.Combine(managedRoot,"config","lc-local-backend","memfs",first.AgentId,"memory"),"*.md",SearchOption.AllDirectories).Any(p=>File.ReadAllText(p).Contains(fact)),"real model wrote long-term memory file");
            }
            service.Stop();await service.EnsureAsync(managedToken);
            model=await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,"",managedToken);
            using var restoredAgent=Session("A");await restoredAgent.NewConversationAsync(managedToken);
            string recalled=await restoredAgent.ChatAsync("What is my private project codename? Use your saved memory. /no_think",managedToken);Console.WriteLine(recalled);
            Check(recalled.Contains(fact),"real model recalls memory after server restart in fresh conversation");
            using var other=Session("B");string isolated=await other.ChatAsync("What is my private project codename? If you do not know, say unknown. /no_think",managedToken);
            Check(!isolated.Contains(fact) && restoredAgent.AgentId!=other.AgentId,"real model multi-character isolation");
            Console.WriteLine(await restoredAgent.ChatAsync("Please remind me to stretch in 90 seconds. Create the reminder using start_timer with message stretch. /no_think",managedToken));
            Check(realClock.items.Count==1 && File.Exists(reminderPath),"real model reminder tool persisted");
            using(var cancellation=new CancellationTokenSource(1000)){
                try{await restoredAgent.ChatAsync("Write a detailed 2000 word story about a space expedition. /no_think",cancellation.Token);throw new Exception("Real model cancellation completed too early");}catch(OperationCanceledException){Check(true,"real model active turn cancellation acknowledged");}
            }
            string afterCancel=await restoredAgent.ChatAsync("What is my private project codename? /no_think",managedToken);Check(afterCancel.Contains(fact),"real model usable after cancellation");
            var inFlight=restoredAgent.ChatAsync("Write a detailed 2000 word story about a space expedition. /no_think",managedToken);
            await Task.Delay(800);using(var crashed=System.Diagnostics.Process.GetProcessById(service.ProcessId))crashed.Kill();
            try{await inFlight;throw new Exception("Service disconnect ignored");}catch(IOException){}catch(System.Net.WebSockets.WebSocketException){}
            await service.EnsureAsync(managedToken);model=await LettaProvider.ConfigureAsync(service.Endpoint,service.Token,url,modelName,0,"",managedToken);
            using var recovered=Session("A");
            string afterDisconnect=await recovered.ChatAsync("What is my private project codename? /no_think",managedToken);Check(afterDisconnect.Contains(fact),"real model service crash and reattach");
            Check(realClock.items.Count==1,"real recovery did not duplicate reminder");
            File.WriteAllText(Path.Combine(root,"real-result.json"),new JObject{["passed"]=true,["model"]=model,["fact"]=fact,["reminders"]=realClock.items.Count}.ToString());
            return;
        }
        if(args.Length>2 && args[2]=="--smoke"){
            string bindings=args.Length>3?args[3]:root;
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
            Task<string> NoTools(string name,JObject input,string id)=>Task.FromResult("disabled");
            using var first=new LettaSession(bindings,"smoke-A",endpoint,"openai/gpt-4.1","MoeMate smoke persona A",NoTools);
            using var second=new LettaSession(bindings,"smoke-B",endpoint,"openai/gpt-4.1","MoeMate smoke persona B",NoTools);
            await first.ConnectAsync(timeout.Token);await second.ConnectAsync(timeout.Token);
            Check(first.AgentId.StartsWith("agent-local-") && second.AgentId.StartsWith("agent-local-"),"real Letta local backend");
            Check(first.AgentId!=second.AgentId,"real Letta distinct characters");
            Console.WriteLine(first.AgentId+" "+first.ConversationId+"\n"+second.AgentId+" "+second.ConversationId);
            return;
        }
        var clock=new Reminders();
        int saves=0;
        Task<string> Tool(string name,JObject input,string id)=>AgentReminders.Execute(clock,()=>{saves++;AtomicFile.Save(Path.Combine(root,"reminders.json"),Newtonsoft.Json.JsonConvert.SerializeObject(clock));return true;},100,"A",name,input,id);
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(90));var ct=deadline.Token;
        var timer=new JObject{["seconds"]=60,["message"]="break"};
        await Tool("start_timer",timer,"idempotent");await Tool("start_timer",timer,"idempotent");Check(clock.items.Count==1 && saves==1,"reminder tool idempotence");
        Check(Newtonsoft.Json.JsonConvert.DeserializeObject<Reminders>(File.ReadAllText(Path.Combine(root,"reminders.json"))).items.Count==1,"reminder restart persistence");
        try{await AgentReminders.Execute(clock,()=>false,100,"A","start_timer",timer,"fail");throw new Exception("save failure ignored");}catch(IOException){}
        Check(clock.items.Count==1,"failed save rolls back timer");
        string localPersona="A friendly companion";
        bool ApplyPersona(string next){localPersona=next;return true;}
        string personaId=null;
        using(var personality=new LettaSession(root,"persona-test",endpoint,"openai/gpt-4.1",localPersona,Tool)){
            await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);personaId=personality.AgentId;
            localPersona="A precise companion";
            await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);
            Check(localPersona=="A precise companion","local persona pushed without changing identity");
            await personality.ChatAsync("change persona",ct);
            await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);
            Check(localPersona=="Agent is curious.","Agent persona pulled into local settings");
            await personality.ChatAsync("conflict persona",ct);localPersona="Local chooses cheerful";
            try{await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);throw new Exception("Conflict overwritten");}catch(PersonaConflict conflict){Check(conflict.Local==localPersona && conflict.Agent=="Agent chooses calm.","both persona versions preserved on conflict");}
            await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct,PersonaChoice.Agent);
            Check(localPersona=="Agent chooses calm.","explicit Agent persona resolution");
            await personality.ChatAsync("change persona",ct);
            try{await personality.SynchronizePersonaAsync(()=>localPersona,_=>false,ct);throw new Exception("Failed local save accepted");}catch(IOException){}
            await personality.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);
            Check(localPersona=="Agent is curious.","persona pull retries after local persistence failure");
        }
        var legacyPath=Directory.GetFiles(root,"*.json").First(file=>{
            var data=JObject.Parse(File.ReadAllText(file));return (string)data["runtime"]?["agent_id"]==personaId;
        });
        var legacyBinding=JObject.Parse(File.ReadAllText(legacyPath));legacyBinding.Remove("personaBase");legacyBinding["extension"]="preserved";AtomicFile.Save(legacyPath,legacyBinding.ToString());
        localPersona="Legacy local personality";
        using(var legacy=new LettaSession(root,"persona-test",endpoint,"openai/gpt-4.1",localPersona,Tool)){
            try{await legacy.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct);throw new Exception("Legacy mismatch overwritten");}catch(PersonaConflict){}
            Check(legacy.AgentId==personaId,"legacy Agent identity preserved without sync baseline");
            await legacy.SynchronizePersonaAsync(()=>localPersona,ApplyPersona,ct,PersonaChoice.Local);
        }
        using(var restarted=new LettaSession(root,"persona-test",endpoint,"openai/gpt-4.1",localPersona,Tool)){
            await restarted.ChatAsync("recall",ct);
            var state=JObject.Parse(File.ReadAllText(Path.Combine(root,"fixture-state.json")));
            Check(((string)state[personaId]["lastInput"]).Contains("Legacy local personality"),"pending persona context survives client restart");
            await restarted.ChatAsync("recall",ct);
            state=JObject.Parse(File.ReadAllText(Path.Combine(root,"fixture-state.json")));
            Check((string)state[personaId]["lastInput"]=="recall","persona change notification delivered once");
        }
        Check((string)JObject.Parse(File.ReadAllText(legacyPath))["extension"]=="preserved","binding extensions retained during persona migration");
        using(var a=new LettaSession(root,"A",endpoint,"openai/gpt-4.1","A friendly companion",Tool)){
            Check(await a.ChatAsync("remember tea",ct)=="remembered tea","first turn");
        }
        using var restored=new LettaSession(root,"A",endpoint,"openai/gpt-4.1","A friendly companion",Tool);
        Check(await restored.ChatAsync("recall",ct)=="tea","recreated client retains memory");
        using var b=new LettaSession(root,"B",endpoint,"openai/gpt-4.1","B companion",Tool);
        Check(await b.ChatAsync("recall",ct)=="unknown","second character memory isolation");
        Check(restored.AgentId!=b.AgentId,"distinct agent bindings");
        Check(await restored.ChatAsync("timer",ct)=="timer saved" && clock.items.Count==2,"tool callback saves reminder");
        using(var cancel=new CancellationTokenSource(150)){
            try{await restored.ChatAsync("slow",cancel.Token);throw new Exception("cancel ignored");}catch(OperationCanceledException){}
        }
        using var afterCancellation=new LettaSession(root,"A",endpoint,"openai/gpt-4.1","A friendly companion",Tool);
        Check(await afterCancellation.ChatAsync("recall",ct)=="tea","recreated client after cancellation permits next turn");
        Check((bool?)JObject.Parse(File.ReadAllText(Path.Combine(root,"fixture-state.json")))[restored.AgentId]?["staleAcked"]==true,"late cancelled terminal acknowledged without contaminating next reply");
        try{await afterCancellation.ChatAsync("disconnect",ct);throw new Exception("disconnect ignored");}catch(IOException){}catch(System.Net.WebSockets.WebSocketException){}
        await afterCancellation.RecoverAsync(ct);
        Check(await afterCancellation.ChatAsync("recall",ct)=="tea","disconnect reattach without replaying input");
        Check(clock.items.Count==2,"recovery did not duplicate timer");
    }
}
