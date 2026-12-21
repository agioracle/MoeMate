using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace MoeMate.Desktop
{
    public static class LettaProvider
    {
        public static string BaseUrl(string endpoint,int protocol)
        {
            if(!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri) || uri.UserInfo!="" || uri.Query!="" || uri.Fragment!="" || !(uri.Scheme=="https" || uri.Scheme=="http" && (uri.Host=="127.0.0.1" || uri.Host=="[::1]")))throw new ArgumentException("Invalid model service address");
            string suffix=protocol==1?"/v1/messages":"/chat/completions";
            if(!endpoint.EndsWith(suffix,StringComparison.Ordinal))throw new ArgumentException("Use the complete model API endpoint in Connection");
            return endpoint.Substring(0,endpoint.Length-suffix.Length).TrimEnd('/');
        }
        public static async Task ForgetAsync(string endpoint,string token,int protocol,CancellationToken ct)
        {
            using var ws=new ClientWebSocket();ws.Options.SetRequestHeader("Authorization","Bearer "+token);await ws.ConnectAsync(new Uri(endpoint),ct);
            string id=Guid.NewGuid().ToString("N");
            var bytes=Encoding.UTF8.GetBytes(new JObject{["type"]="disconnect_provider",["target"]="local",["provider_id"]=protocol==1?"anthropic":"openai-compatible",["request_id"]=id}.ToString(Formatting.None));
            await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
            while(true){using var buffer=new MemoryStream();var chunk=new byte[8192];WebSocketReceiveResult part;
                do{part=await ws.ReceiveAsync(new ArraySegment<byte>(chunk),ct);if(part.MessageType!=WebSocketMessageType.Text)throw new IOException("Provider connection closed");buffer.Write(chunk,0,part.Count);if(buffer.Length>4*1024*1024)throw new IOException("Provider response too large");}while(!part.EndOfMessage);
                var m=JObject.Parse(Encoding.UTF8.GetString(buffer.ToArray()));if((string)m["request_id"]!=id)continue;
                if((bool?)m["success"]!=true)throw new IOException("Could not remove saved Agent provider credentials");return;
            }
        }
        public static async Task<string> ConfigureAsync(string endpoint,string token,string url,string model,int protocol,string key,CancellationToken ct,bool reuseSavedKey=true)
        {
            using var ws=new ClientWebSocket();ws.Options.SetRequestHeader("Authorization","Bearer "+token);
            await ws.ConnectAsync(new Uri(endpoint),ct);
            async Task<JObject> Command(JObject request,string responseType){
                string id=Guid.NewGuid().ToString("N");request["request_id"]=id;
                var bytes=Encoding.UTF8.GetBytes(request.ToString(Formatting.None));
                await ws.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,ct);
                while(true){using var buffer=new MemoryStream();var chunk=new byte[8192];WebSocketReceiveResult part;
                    do{part=await ws.ReceiveAsync(new ArraySegment<byte>(chunk),ct);if(part.MessageType!=WebSocketMessageType.Text)throw new IOException("Provider connection closed");buffer.Write(chunk,0,part.Count);if(buffer.Length>4*1024*1024)throw new IOException("Provider response too large");}while(!part.EndOfMessage);
                    var m=JObject.Parse(Encoding.UTF8.GetString(buffer.ToArray()));if((string)m["type"]!=responseType || (string)m["request_id"]!=id)continue;
                    if((bool?)m["success"]!=true)throw new IOException("Model provider setup failed. Check the existing endpoint, API key and model.");return m;}
            }
            string provider=protocol==1?"anthropic":"openai-compatible";
            string baseUrl=BaseUrl(url,protocol);
            bool reuse=false;
            if(reuseSavedKey && string.IsNullOrEmpty(key)){
                var providers=await Command(new JObject{["type"]="list_connect_providers",["target"]="local"},"list_connect_providers_response");
                foreach(var candidate in providers["providers"]??new JArray()){
                    if((string)candidate["id"]!=provider)continue;
                    foreach(var saved in candidate["connected_providers"]??new JArray())
                        if((bool?)saved["is_connected"]==true && ((string)saved["base_url"]??"").TrimEnd('/')==baseUrl)reuse=true;
                }
            }
            if(!reuse)await Command(new JObject{["type"]="connect_provider",["target"]="local",["provider_id"]=provider,
                ["fields"]=new JObject{["baseUrl"]=baseUrl,["apiKey"]=key??""}},"connect_provider_response");
            var models=await Command(new JObject{["type"]="list_models",["force"]=true},"list_models_response");
            foreach(var entry in models["entries"]??new JArray()){
                string handle=(string)entry["handle"];
                if(handle==provider+"/"+model || handle==model && handle.StartsWith(provider+"/",StringComparison.Ordinal))return handle;
            }
            throw new IOException("The configured model was not returned by the provider. Model handles: "+string.Join(", ",System.Linq.Enumerable.Take(System.Linq.Enumerable.Select(models["entries"]??new JArray(),entry=>(string)entry["handle"]??(string)entry["id"]??"unknown"),8)));
        }
    }
}
