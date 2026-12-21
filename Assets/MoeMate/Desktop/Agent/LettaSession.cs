using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.WebSockets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    // One persisted binding and one serialized turn per character. No provider credentials are stored here.
    public sealed class LettaSession : IDisposable
    {
        readonly string path,endpoint,model,persona,authToken;
        readonly bool updateModel;
        readonly Func<string,JObject,string,Task<string>> tool;
        readonly SemaphoreSlim turns=new(1,1);
        readonly SemaphoreSlim sends=new(1,1);
        ClientWebSocket socket;
        JObject runtime;
        JObject binding=new();
        readonly HashSet<string> pendingConsumers=new();
        bool disposed;
        public Action<string> Status;
        public string AgentId=>(string)runtime?["agent_id"];
        public string ConversationId=>(string)runtime?["conversation_id"];
        public static bool Endpoint(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var u) &&
            u.Scheme=="ws" && (u.Host=="127.0.0.1" || u.Host=="[::1]") && u.AbsolutePath=="/ws" &&
            u.UserInfo=="" && u.Query=="" && u.Fragment=="";
        public LettaSession(string directory,string identity,string endpoint,string model,string persona,
            Func<string,JObject,string,Task<string>> tool,string authToken="",bool updateModel=false)
        {
            if(!Endpoint(endpoint))throw new ArgumentException("Use ws://127.0.0.1:4500/ws for Letta local mode.");
            if(string.IsNullOrWhiteSpace(identity))throw new ArgumentException("Character identity required");
            this.endpoint=endpoint;this.model=model;this.persona=persona;this.tool=tool;this.authToken=authToken;this.updateModel=updateModel;
            // Endpoint is included so switching servers never accidentally attaches to a different user's agent.
            using var sha=System.Security.Cryptography.SHA256.Create();
            string key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint+"\n"+identity))).Replace("-","");
            path=Path.Combine(directory,key+".json");
            if(File.Exists(path)){
                binding=JObject.Parse(File.ReadAllText(path));runtime=(JObject)binding["runtime"];
                if(string.IsNullOrEmpty(AgentId)||string.IsNullOrEmpty(ConversationId))throw new IOException("Invalid Letta binding");
                if(binding["pendingConsumers"] is JArray pending)foreach(var id in pending)pendingConsumers.Add((string)id);
            }
        }
        async Task Send(JObject message,CancellationToken token)
        {
            byte[] bytes=Encoding.UTF8.GetBytes(message.ToString(Formatting.None));
            await sends.WaitAsync(token);
            try{await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,token);}
            finally{sends.Release();}
        }
        async Task<JObject> Receive(CancellationToken token)
        {
            using var bytes=new MemoryStream();var buffer=new byte[8192];WebSocketReceiveResult part;
            do{
                part=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),token);
                if(part.MessageType!=WebSocketMessageType.Text)throw new IOException("Letta disconnected");
                bytes.Write(buffer,0,part.Count);
                if(bytes.Length>4*1024*1024)throw new IOException("Letta frame too large");
            }while(!part.EndOfMessage);
            var message=JObject.Parse(Encoding.UTF8.GetString(bytes.ToArray()));
            // The server can replay a terminal after abort acknowledgement or reconnect.
            // Acknowledge only our persisted consumers, including a previously cancelled turn.
            if((string)message["type"]=="turn_finished" && (string)message["stop_reason"]!="requires_approval" && message["runtime"] is JObject scope && JToken.DeepEquals(scope,runtime) &&
                message["terminal_consumer_ids"] is JArray consumers && message["idempotency_key"]?.Type==JTokenType.String){
                bool changed=false;
                foreach(var consumer in consumers){string id=(string)consumer;if(!pendingConsumers.Contains(id))continue;
                    await Send(new JObject{["type"]="turn_finished_ack",["runtime"]=scope.DeepClone(),["idempotency_key"]=message["idempotency_key"],["consumer_id"]=id},token);
                    changed|=pendingConsumers.Remove(id);
                }
                if(changed)SaveBinding();
            }
            return message;
        }
        public async Task ConnectAsync(CancellationToken token,bool newConversation=false)
        {
            if(disposed)throw new ObjectDisposedException(nameof(LettaSession));
            if(!newConversation && socket?.State==WebSocketState.Open)return;
            if(newConversation)socket?.Abort();
            socket?.Dispose();socket=new ClientWebSocket();
            if(!string.IsNullOrEmpty(authToken))socket.Options.SetRequestHeader("Authorization","Bearer "+authToken);
            await socket.ConnectAsync(new Uri(endpoint),token);
            var start=new JObject{["type"]="runtime_start",["request_id"]=Guid.NewGuid().ToString("N"),
                ["mode"]="standard",["wait_for_replay"]=true,["skill_sources"]=new JArray(),
                ["tool_policy"]=new JObject{["toolset"]=new JObject{["base"]="none",["include"]=new JArray()},["allowlist"]=new JArray("update_user_memory","update_persona","start_timer","list_reminders"),["exclude_interactive"]=true},
                ["external_tools"]=Tools()};
            bool creating=runtime==null;
            if(runtime!=null){start["agent_id"]=AgentId;if(!newConversation)start["conversation_id"]=ConversationId;}
            else start["create_agent"]=new JObject{["memfs"]=true,["pin_global"]=false,["body"]=new JObject{
                ["name"]="MoeMate companion",["model"]=model,
                ["system"]="You are a persistent personal companion. Stay consistent with your persona. When asked to remember user facts, use update_user_memory with complete concise notes, merging existing human memory and corrections. This tool commits the human memory block for future conversations. Do not claim to remember permanently before the tool succeeds. Never store API keys or passwords. Use start_timer for requested reminders and report success only after the tool succeeds. Do not invent user facts. When the user asks to change your personality or speaking style, use update_persona to save the complete new persona, preserving other personality traits.",["memory_blocks"]=new JArray(
                    new JObject{["label"]="persona",["value"]=string.IsNullOrWhiteSpace(persona)?"You are a warm personal AI companion.":persona},
                    new JObject{["label"]="human",["value"]="No durable user facts recorded yet."})}};
            await Send(start,token);
            while(true){
                var message=await Receive(token);
                if((string)message["type"]!="runtime_start_response")continue;
                if((bool?)message["success"]!=true)throw new IOException((string)message["error"]??"Letta runtime start failed");
                runtime=(JObject)message["runtime"];
                if(string.IsNullOrEmpty(AgentId)||string.IsNullOrEmpty(ConversationId))throw new IOException("Missing Letta runtime identity");
                SaveBinding(creating?persona:null,creating);
                await Abort(token);
                while(true){var settled=await Receive(token);if((string)settled["type"]=="abort_message_response"){
                    if((bool?)settled["success"]!=true)throw new IOException("Could not reconcile interrupted turn");break;}}
                if(updateModel){
                    await Send(new JObject{["type"]="update_model",["request_id"]="model-update",["runtime"]=runtime.DeepClone(),["payload"]=new JObject{["model_handle"]=model}},token);
                    while(true){var updated=await Receive(token);if((string)updated["type"]!="update_model_response")continue;
                        if((bool?)updated["success"]!=true)throw new IOException("Could not apply configured model to companion");break;}
                }
                Status?.Invoke("Connected");return;
            }
        }
        public async Task NewConversationAsync(CancellationToken token)
        {
            await turns.WaitAsync(token);
            try{await ConnectAsync(token,true);}finally{turns.Release();}
        }
        static JArray Tools()=>new JArray(new JObject{["tools"]=new JArray(
            new JObject{["name"]="update_persona",["description"]="Save the complete new personality and speaking style when requested by the user, preserving other traits. Syncs to MoeMate character settings.",["parameters"]=new JObject{["type"]="object",["properties"]=new JObject{["persona"]=new JObject{["type"]="string",["maxLength"]=4096}},["required"]=new JArray("persona"),["additionalProperties"]=false}},
            new JObject{["name"]="update_user_memory",["description"]="Save durable user facts and shared experiences across restarts. Supply complete concise notes, preserving existing facts and applying corrections. Replaces your human memory block using Letta committed memory API.",["parameters"]=new JObject{["type"]="object",["properties"]=new JObject{["notes"]=new JObject{["type"]="string",["maxLength"]=8192}},["required"]=new JArray("notes"),["additionalProperties"]=false}},
            new JObject{["name"]="start_timer",["description"]="Create and persist a local reminder after seconds (1–86400).",
                ["parameters"]=new JObject{["type"]="object",["properties"]=new JObject{["seconds"]=new JObject{["type"]="integer",["minimum"]=1,["maximum"]=86400},["message"]=new JObject{["type"]="string",["maxLength"]=120}},["required"]=new JArray("seconds","message"),["additionalProperties"]=false}},
            new JObject{["name"]="list_reminders",["description"]="List saved local reminders.",["parameters"]=new JObject{["type"]="object",["properties"]=new JObject(),["additionalProperties"]=false}})});
        async Task Abort(CancellationToken token)
        {
            await Send(new JObject{["type"]="abort_message",["runtime"]=runtime.DeepClone(),["request_id"]="abort-"+Guid.NewGuid().ToString("N")},token);
        }
        void SaveBinding(string baseline=null,bool setBaseline=false,string notice=null,bool setNotice=false)
        {
            var next=(JObject)binding.DeepClone();next["runtime"]=runtime.DeepClone();
            next["pendingConsumers"]=new JArray(pendingConsumers);
            if(setBaseline)next["personaBase"]=PersonaSync.Normalize(baseline);
            if(setNotice){if(notice==null)next.Remove("personaNotice");else next["personaNotice"]=notice;}
            AtomicFile.Save(path,next.ToString());binding=next;
        }
        async Task<JObject> MemoryCommand(JObject command,string responseType,CancellationToken token)
        {
            string id=Guid.NewGuid().ToString("N");command["request_id"]=id;if((string)command["type"]!="conversation_recompile")command["agent_id"]=AgentId;
            await Send(command,token);
            while(true){var response=await Receive(token);if((string)response["request_id"]!=id || (string)response["type"]!=responseType)continue;
                if((bool?)response["success"]!=true)throw new IOException("Letta memory operation failed");return response;}
        }
        async Task WriteMemory(string name,string value,CancellationToken token)
        {
            await MemoryCommand(new JObject{["type"]="write_memory_file",["path"]=name+".md",
                ["content"]="---\nname: "+name+"\ndescription: "+(name=="persona"?"Companion personality and speaking style":"User facts and shared experiences")+"\n---\n"+value,
                ["commit_message"]="Update companion "+name},"write_memory_file_response",token);
        }
        public Task<string> SynchronizePersonaAsync(string local,Func<string,bool> applyLocal,CancellationToken token,PersonaChoice choice=PersonaChoice.Automatic)=>SynchronizePersonaAsync(()=>local,applyLocal,token,choice);
        public async Task<string> SynchronizePersonaAsync(Func<string> readLocal,Func<string,bool> applyLocal,CancellationToken token,PersonaChoice choice=PersonaChoice.Automatic)
        {
            await turns.WaitAsync(token);
            try{
                await ConnectAsync(token);
                var response=await MemoryCommand(new JObject{["type"]="read_memory_file",["path"]="persona.md"},"read_memory_file_response",token);
                string remote=PersonaSync.Body((string)response["content"]),normalized=PersonaSync.Normalize(readLocal());
                var direction=PersonaSync.Compare((string)binding["personaBase"],normalized,remote,choice);
                if(direction==PersonaChange.Conflict)throw new PersonaConflict(normalized,remote);
                if(direction==PersonaChange.Push){await WriteMemory("persona",normalized,token);remote=normalized;
                    if(PersonaSync.Normalize(readLocal())!=normalized)throw new IOException("Local persona changed during sync. Retry to reconcile both versions.");}
                if(direction==PersonaChange.Pull && !applyLocal(remote))throw new IOException("Agent persona could not be saved locally");
                if(binding["personaBase"]==null || PersonaSync.Normalize((string)binding["personaBase"])!=remote)
                    await MemoryCommand(new JObject{["type"]="conversation_recompile",["conversation_id"]=ConversationId,["body"]=new JObject{["agent_id"]=AgentId}},"conversation_recompile_response",token);
                bool changed=PersonaSync.Normalize((string)binding["personaBase"])!=remote;
                SaveBinding(remote,true,remote,changed);return remote;
            }catch{socket?.Abort();throw;}finally{turns.Release();}
        }
        async Task<string> UpdateMemory(JObject input,CancellationToken token,bool personality=false)
        {
            string field=personality?"persona":"notes";
            if(input?[field]?.Type!=JTokenType.String)throw new ArgumentException("Memory content required");
            string content=(string)input[field];if(content.Length>(personality?4096:8192))throw new ArgumentException("Memory content too long");
            await WriteMemory(personality?"persona":"human",content,token);
            return personality?"Persona saved and committed. MoeMate will synchronize this personality to character settings.":"User memory saved and committed for future conversations.";
        }
        public static bool CompanionTool(string name)=>name=="update_user_memory" || name=="update_persona" || name=="start_timer" || name=="list_reminders";
        public static string TextContent(JToken content)
        {
            if(content==null || content.Type==JTokenType.Null)return "";
            if(content.Type==JTokenType.String)return (string)content;
            if(content is JArray parts){var text=new StringBuilder();foreach(var part in parts)
                if((string)part["type"]=="text" && part["text"]?.Type==JTokenType.String)text.Append((string)part["text"]);
                return text.ToString();}
            throw new IOException("Unsupported Letta assistant content");
        }
        public async Task<string> ChatAsync(string text,CancellationToken token)
        {
            await turns.WaitAsync(token);
            try{
                await ConnectAsync(token);token.ThrowIfCancellationRequested();
                using var lifetime=new CancellationTokenSource(TimeSpan.FromMinutes(10));
                bool cancelling=false;string activeId=Guid.NewGuid().ToString("N");
                var answers=new Dictionary<string,string>();
                string notice=(string)binding["personaNotice"];
                string content=notice==null?text:"<system-reminder>Character settings were synchronized. This current persona replaces earlier personality settings and persona tags in this conversation. Continue the conversation using this persona.\n<persona>\n"+notice+"\n</persona>\n</system-reminder>\n\n"+text;
                pendingConsumers.Add(activeId);SaveBinding();
                await Send(new JObject{["type"]="input",["request_id"]=activeId,["terminal_consumer_id"]=activeId,["runtime"]=runtime.DeepClone(),["payload"]=new JObject{
                    ["kind"]="create_message",["exclude_interactive_tools"]=true,
                    ["client_tool_allowlist"]=new JArray("update_user_memory","update_persona","start_timer","list_reminders"),
                    ["messages"]=new JArray(new JObject{["role"]="user",["content"]=content,["client_message_id"]=activeId})}},token);
                while(true){
                    if(token.IsCancellationRequested && !cancelling){cancelling=true;lifetime.CancelAfter(TimeSpan.FromSeconds(8));await Abort(lifetime.Token);}
                    // Poll cancellation without cancelling a partially received WebSocket frame.
                    var pending=Receive(lifetime.Token);
                    while(!pending.IsCompleted){
                        await Task.WhenAny(pending,Task.Delay(50));
                        if(token.IsCancellationRequested && !cancelling){cancelling=true;lifetime.CancelAfter(TimeSpan.FromSeconds(8));await Abort(lifetime.Token);}
                    }
                    var m=await pending;string type=(string)m["type"];
                    if(m["runtime"] is JObject scope && !JToken.DeepEquals(scope,runtime))continue;
                    if(type=="abort_message_response" && cancelling){
                        if((bool?)m["success"]!=true)throw new IOException("Letta cancellation was not confirmed");
                        throw new OperationCanceledException(token);
                    }
                    if(cancelling)continue;
                    if(type=="input_accepted" && (string)m["request_id"]==activeId && (bool?)m["accepted"]==false)throw new IOException("Letta did not accept this input");
                    if(type=="external_tool_call_request"){
                        Status?.Invoke("Tool: "+(string)m["tool_name"]);
                        string result;
                        try{result=(string)m["tool_name"]=="update_user_memory" || (string)m["tool_name"]=="update_persona"?await UpdateMemory(m["input"] as JObject,lifetime.Token,(string)m["tool_name"]=="update_persona"):await tool((string)m["tool_name"],m["input"] as JObject??new JObject(),(string)m["tool_call_id"]);}
                        catch(Exception e){await Send(new JObject{["type"]="external_tool_call_response",["request_id"]=m["request_id"],["error"]=e.Message},lifetime.Token);continue;}
                        await Send(new JObject{["type"]="external_tool_call_response",["request_id"]=m["request_id"],["result"]=new JObject{["content"]=new JArray(new JObject{["type"]="text",["text"]=result})}},lifetime.Token);
                    }
                    if(type=="control_request"){
                        if(m["agent_id"]!=null && (string)m["agent_id"]!=AgentId || m["conversation_id"]!=null && (string)m["conversation_id"]!=ConversationId)continue;
                        if((string)m["request"]?["subtype"]!="can_use_tool" || !CompanionTool((string)m["request"]?["tool_name"])){
                            await Abort(lifetime.Token);throw new IOException("Tool approval required; this companion tool is not enabled.");
                        }
                        await Send(new JObject{["type"]="input",["runtime"]=runtime.DeepClone(),["payload"]=new JObject{
                            ["kind"]="approval_response",["request_id"]=m["request_id"],
                            ["decision"]=new JObject{["behavior"]="allow",["message"]="Enabled MoeMate companion capability"}}},lifetime.Token);
                    }
                    if(type=="stream_delta"){
                        var d=m["delta"];string kind=(string)d?["message_type"];
                        string run=(string)d?["run_id"]??"";
                        if(kind=="assistant_message"){answers.TryGetValue(run,out string previous);answers[run]=previous+TextContent(d["content"]);}
                    }
                    if(type=="turn_finished"){
                        string reason=(string)m["stop_reason"];
                        if(reason=="requires_approval")continue;
                        // Terminal ownership is stronger than arrival order or runtime identity.
                        if(!(m["terminal_consumer_ids"] is JArray consumers) || !consumers.Any(c=>(string)c==activeId))continue;
                        string run=(string)m["run_id"]??"";
                        answers.TryGetValue(run,out string answer);
                        if(m["error"]!=null && m["error"].Type!=JTokenType.Null || reason!="end_turn" || string.IsNullOrEmpty(answer))throw new IOException("Letta turn did not produce a reply ("+reason+")");
                        if(notice!=null && (string)binding["personaNotice"]==notice)SaveBinding(notice:null,setNotice:true);
                        return answer;
                    }
                }
            }catch{socket?.Abort();throw;}
            finally{turns.Release();}
        }
        // A disconnected turn is never replayed automatically. Reattach and abort it before accepting another input.
        public async Task RecoverAsync(CancellationToken token)
        {
            await turns.WaitAsync(token);
            try{socket?.Abort();await ConnectAsync(token);await Abort(token);
                while(true){var m=await Receive(token);if((string)m["type"]=="abort_message_response"){
                    if((bool?)m["success"]!=true)throw new IOException("Could not reconcile interrupted turn");return;}}
            }finally{turns.Release();}
        }
        public void Dispose(){disposed=true;socket?.Abort();socket?.Dispose();}
    }
}
