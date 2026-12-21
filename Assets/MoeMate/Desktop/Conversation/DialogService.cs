using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    sealed class DialogueError : FormatException
    {
        public DialogueError(string message):base(message){}
    }
    public sealed class DialogueOptions
    {
        public string url="http://127.0.0.1:11434/v1/chat/completions",model="qwen2.5",
            voiceUrl="http://127.0.0.1:9880/tts",language="ja",reference="",prompt="",promptLanguage="ja",client="";
        public int protocol,history=20,context=8192,output=1024,voice,topK=15;
        public float topP=1,temperature=1,volume=1;
        public bool autoSpeak,authorized,minecraft,discord,agentEnabled;
        public static bool Endpoint(string url)
        {
            return Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.UserInfo=="" && uri.Query=="" && uri.Fragment=="" &&
                (uri.Scheme=="https" || (uri.Scheme=="http" && (uri.Host=="127.0.0.1" || uri.Host=="[::1]")));
        }
        public void Validate()
        {
            if(agentEnabled && protocol==2)throw new DialogueError("Choose OpenAI compatible or Anthropic for automatic Agent mode.");
            if(!(protocol==2?LettaSession.Endpoint(url):Endpoint(url))||!Endpoint(voiceUrl))throw new DialogueError("Use HTTPS or HTTP on 127.0.0.1 without query or credentials.");
            if(string.IsNullOrWhiteSpace(model)||model.Length>200 || protocol<0 || protocol>2 || voice<0 || voice>2 ||
                history<0 || history>100 || context<256 || context>131072 || output<1 || output>=context ||
                topK<1 || topK>100 || !(topP>0 && topP<=1 && temperature>0 && temperature<=2 && volume>=0 && volume<=1))
                throw new DialogueError("Check model, token limits and sampling values.");
            if(discord && (client==null || client.Length<15 || client.Length>20 || !ulong.TryParse(client,out _)))
                throw new DialogueError("Discord needs your application ID.");
        }
    }

    public sealed class Conversation
    {
        public readonly List<string> Lines=new();
        public void Trim(int limit)
        {
            while(Lines.Count>limit && Lines.Count>=2)Lines.RemoveRange(0,2);
        }
        public string Request(DialogueOptions o,string persona,string question)
        {
            int Cost(string text)=>Encoding.UTF8.GetByteCount(text)+12;
            int left=o.context-o.output-Cost(persona)-Cost(question);
            if(left<0)throw new DialogueError("Input exceeds context budget.");
            int start=Lines.Count;
            while(start>=2 && Lines.Count-start+2<=o.history){
                left-=Cost(Lines[start-2])+Cost(Lines[start-1]);
                if(left<0)break;
                start-=2;
            }
            var turns=new JArray();
            var body=new JObject{["model"]=o.model,["max_tokens"]=o.output,["messages"]=turns};
            void Add(string role,string content)=>turns.Add(new JObject{["role"]=role,["content"]=content});
            if(persona.Length>0){
                if(o.protocol==1)body["system"]=persona;
                else Add("system",persona);
            }
            for(int i=start;i<Lines.Count;i++)Add(i%2==0?"user":"assistant",Lines[i]);
            Add("user",question);
            return body.ToString(Formatting.None);
        }
    }

    static class DialogService
    {
        static async Task<byte[]> Post(string url,string json,string key,bool claude,int limit,CancellationToken token)
        {
            if(!DialogueOptions.Endpoint(url))throw new DialogueError("Invalid service address.");
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false,UseCookies=false})
                {MaxResponseContentBufferSize=limit,Timeout=Timeout.InfiniteTimeSpan};
            if(claude)http.DefaultRequestHeaders.Add("anthropic-version","2023-06-01");
            if(!string.IsNullOrEmpty(key)){
                if(key.Any(c=>c<33 || c>126))throw new DialogueError("Invalid key.");
                http.DefaultRequestHeaders.Add(claude?"x-api-key":"Authorization",claude?key:"Bearer "+key);
            }
            using var body=new StringContent(json,Encoding.UTF8,"application/json");
            using var response=await http.PostAsync(url,body,token).ConfigureAwait(false);
            if(!response.IsSuccessStatusCode)throw new DialogueError(DialogueFeedback.Http((int)response.StatusCode));
            return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }
        public static async Task<string> Chat(DialogueOptions o,string body,string key,CancellationToken token)
        {
            var data=await Post(o.url,body,key,o.protocol==1,524288,token).ConfigureAwait(false);
            var reply=JObject.Parse(Encoding.UTF8.GetString(data));
            var text=o.protocol==1?string.Join("\n",reply["content"]?.Where(x=>(string)x["type"]=="text").Select(x=>(string)x["text"])??Array.Empty<string>()):
                (string)reply["choices"]?[0]?["message"]?["content"];
            if(string.IsNullOrWhiteSpace(text)||text.Length>32768)throw new InvalidDataException();
            return text.Trim();
        }

        public static async Task<VoiceSample> Speak(DialogueOptions o,string text,string cache,CancellationToken token,string key=null)
        {
            text=text.Replace("[","").Replace("*","").Replace("\u0060","").Replace("#","");
            if(text.Length>1500)throw new DialogueError("Speech limit is 1500 characters.");
            if(o.voice==2){
                if(!o.authorized || string.IsNullOrWhiteSpace(o.reference))throw new DialogueError("Confirm authorized reference audio first.");
                string body=JsonConvert.SerializeObject(new {text,text_lang=o.language,ref_audio_path=o.reference,
                    prompt_text=o.prompt,prompt_lang=o.promptLanguage,top_k=o.topK,top_p=o.topP,temperature=o.temperature,
                    text_split_method="cut0",media_type="wav",streaming_mode=false});
                var wav=await Post(o.voiceUrl,body,key,false,18874368,token).ConfigureAwait(false);
                return VoiceSample.Read(new MemoryStream(wav),true);
            }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            throw new DialogueError("System speech is unavailable on this platform. Choose a local or cloud speech service.");
#else
            string name=o.language switch {"ja"=>"Kyoko","zh"=>"Tingting","ko"=>"Yuna","fr"=>"Thomas","de"=>"Anna",_=>"Samantha"};
            string file=Guid.NewGuid().ToString("N")+".wav";
            string path=Path.Combine(cache,file);
            try{
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                string textFile=path+".txt";
                try{
                    File.WriteAllText(textFile,text+"\n",new UTF8Encoding(false));
                    MacSystemJob.Run(0,textFile,path,name,120000,64L*1024*1024,token);
                }finally{File.Delete(textFile);}
#else
                using var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/say",
                    "-v "+name+" -o "+file+" --data-format=LEI16@22050"){
                    WorkingDirectory=cache,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardError=true});
                using var stop=token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}});
                // Unity Mono can use an ASCII StreamWriter for redirected stdin.
                byte[] utf8=Encoding.UTF8.GetBytes(text+"\n");
                var pipe=p.StandardInput.BaseStream;
                pipe.Write(utf8,0,utf8.Length);
                pipe.Close();
                p.WaitForExit();token.ThrowIfCancellationRequested();
                if(p.ExitCode!=0)throw new InvalidDataException();
#endif
                using var input=File.OpenRead(path);
                return VoiceSample.Read(input,true);
            }finally{File.Delete(path);}
#endif
        }
    }
}
