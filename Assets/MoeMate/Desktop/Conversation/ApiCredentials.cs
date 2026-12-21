using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    // One profile-owned store shared by direct chat and managed Letta. Never part of settings/role JSON.
    public sealed class ApiCredentials
    {
        readonly string path,legacyPath;
        JObject keys=new();
        public string Error {get;private set;}
        public ApiCredentials(string path,string legacyPath=null)
        {
            this.path=Path.GetFullPath(path);this.legacyPath=legacyPath;
            try{
                if(!File.Exists(this.path))return;
                if(new FileInfo(this.path).Length>1024*1024)throw new IOException();
                var document=JObject.Parse(File.ReadAllText(this.path));
                if((int?)document["version"]!=1 || !(document["keys"] is JObject saved))throw new IOException();
                foreach(var entry in saved.Properties()){
                    if(entry.Value.Type!=JTokenType.String)throw new IOException();
                    ServiceCredential.Validate((string)entry.Value);
                }
                keys=saved;
            }catch(Exception error) when(error is IOException || error is UnauthorizedAccessException || error is JsonException || error is FormatException || error is ArgumentException || error is InvalidOperationException || error is InvalidCastException || error is OverflowException){
                Error="Saved API credentials could not be read. Restore the credentials file before saving changes.";
            }
        }
        static string Id(string address,int protocol)=>protocol+"\n"+address;
        public string Get(string address,int protocol)
        {
            if(Error!=null)return "";
            if(keys.TryGetValue(Id(address,protocol),out var saved))return (string)saved;
            // Migrate the pinned Letta auth format only for the exact configured provider address.
            string key=Legacy(address,protocol);
            if(key.Length>0){try{Update(address,protocol,key);}catch(IOException){}catch(UnauthorizedAccessException){}}
            return key;
        }
        string Legacy(string address,int protocol)
        {
            if(protocol<0 || protocol>1 || legacyPath==null || !File.Exists(legacyPath))return "";
            try{
                if(new FileInfo(legacyPath).Length>1024*1024)return "";
                var provider=JObject.Parse(File.ReadAllText(legacyPath))["providers"]?[protocol==1?"anthropic":"openai-compatible"];
                if(((string)provider?["base_url"]??"").TrimEnd('/')!=LettaProvider.BaseUrl(address,protocol))return "";
                string key=(string)provider?["auth"]?["key"]??"";ServiceCredential.Validate(key);return key;
            }catch(Exception error) when(error is IOException || error is UnauthorizedAccessException || error is JsonException || error is ArgumentException || error is FormatException || error is InvalidOperationException || error is InvalidCastException || error is OverflowException){return "";}
        }
        // Empty input preserves the saved key. An explicit empty record prevents legacy reimport after Forget.
        public void Update(string address,int protocol,string key,bool forget=false)
        {
            ServiceCredential.Validate(key);
            if(Error!=null)throw new IOException(Error);
            if(!forget && string.IsNullOrEmpty(key))return;
            if(protocol<0 || protocol>2 || !(protocol==2?LettaSession.Endpoint(address):DialogueOptions.Endpoint(address)))throw new ArgumentException("Invalid API credential address");
            var next=(JObject)keys.DeepClone();next[Id(address,protocol)]=forget?"":key;
            Save(new JObject{["version"]=1,["keys"]=next}.ToString(Formatting.None));keys=next;
        }
        void Save(string content)
        {
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    if(!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && chmod(temporary,384)!=0)throw new IOException("Could not protect saved API credentials");
                    byte[] bytes=Encoding.UTF8.GetBytes(content);output.Write(bytes,0,bytes.Length);output.Flush(true);
                }
                // Do not retain old API keys in a .bak file.
                if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);
            }catch(IOException){throw new IOException("API credentials could not be saved. Check profile storage and retry.");}
            catch(UnauthorizedAccessException){throw new IOException("API credentials could not be saved. Check profile storage and retry.");}
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        [DllImport("libc")]static extern int chmod(string path,int mode);
    }
}
