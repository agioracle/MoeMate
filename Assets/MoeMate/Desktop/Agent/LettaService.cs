using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
namespace MoeMate.Desktop
{
    // Owns only the process launched for this profile. Never terminates a server found on a port.
    public sealed class LettaService : IDisposable
    {
        public const string Version="0.34.110",NodeVersion="22.23.4",GitVersion="2.56.1";
        readonly string root,runtimeRoot;
        readonly bool bundled;
        public string RuntimeRoot=>runtimeRoot;
        public string GitExecutable=>Path.Combine(runtimeRoot,"git","bin","git");
        public static string BundledPlatform=>"darwin-"+(RuntimeInformation.ProcessArchitecture==Architecture.Arm64?"arm64":"x64");
        readonly SemaphoreSlim gate=new(1,1);
        readonly CancellationTokenSource shutdown=new();
        Process process;
        FileStream lease;
        bool disposed;
        public string Endpoint {get;private set;}
        public string Token {get;private set;}
        public int ProcessId=>process!=null && !process.HasExited?process.Id:0;
        public Action<string> Status;
        // Runtime root can be shared between isolated profiles. Profile state and ownership are always separate.
        public LettaService(string root,string runtimeRoot=null,bool bundled=false){this.root=Path.GetFullPath(root);this.runtimeRoot=runtimeRoot??Path.Combine(this.root,"runtime");this.bundled=bundled;}
        static string Quote(string value)=>"\""+value.Replace("\"","\\\"")+"\"";
        bool RuntimeReady(string node,string cli)
        {
            try{return File.Exists(node) && File.Exists(cli) &&
                JObject.Parse(File.ReadAllText(Path.Combine(runtimeRoot,"node_modules","node","package.json"))).Value<string>("version")==NodeVersion &&
                JObject.Parse(File.ReadAllText(Path.Combine(runtimeRoot,"node_modules","@letta-ai","letta-code","package.json"))).Value<string>("version")==Version;}
            catch(IOException){return false;}catch(Newtonsoft.Json.JsonException){return false;}
        }
        static string FindNpm()
        {
            string[] directories=(Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)
                .Concat(new[]{"/opt/homebrew/bin","/usr/local/bin","/usr/bin"}).ToArray();
            string name=RuntimeInformation.IsOSPlatform(OSPlatform.Windows)?"npm.cmd":"npm";
            return directories.Select(d=>Path.Combine(d,name)).FirstOrDefault(File.Exists)??throw new IOException("Install Node.js/npm to provision the local Agent runtime.");
        }
        public async Task EnsureAsync(CancellationToken token)
        {
            using var linked=CancellationTokenSource.CreateLinkedTokenSource(token,shutdown.Token);
            await gate.WaitAsync(linked.Token);
            try{
                if(disposed)throw new ObjectDisposedException(nameof(LettaService));
                if(ProcessId!=0){await WaitReady(linked.Token);return;}
                StopProcess();
                Directory.CreateDirectory(root);
                lease??=new FileStream(Path.Combine(root,"service.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                string node=Path.Combine(runtimeRoot,"node_modules","node",RuntimeInformation.IsOSPlatform(OSPlatform.Windows)?"bin/node.exe":"bin/node");
                string cli=Path.Combine(runtimeRoot,"node_modules","@letta-ai","letta-code","letta.js");
                if(!RuntimeReady(node,cli)){
                    if(bundled)throw new IOException("Bundled Agent runtime is missing or incompatible. Reinstall MoeMate.");
                    Status?.Invoke("Installing local Agent runtime…");
                    Directory.CreateDirectory(runtimeRoot);
                    using var installer=Start(FindNpm(),"install --no-audit --no-fund --prefix "+Quote(runtimeRoot)+" node@"+NodeVersion+" @letta-ai/letta-code@"+Version,false);
                    try{while(!installer.HasExited)await Task.Delay(100,linked.Token);}
                    finally{if(!installer.HasExited){installer.Kill();installer.WaitForExit();}}
                    if(installer.ExitCode!=0)throw new IOException("Agent runtime installation failed. Check network access and npm.");
                }
                if(bundled && !GitReady(runtimeRoot))throw new IOException("Bundled Git runtime is missing or incompatible. Reinstall MoeMate.");
                string state=Path.Combine(root,"service.json");
                int port;
                if(File.Exists(state))port=JObject.Parse(File.ReadAllText(state)).Value<int>("port");
                else{var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();AtomicFile.Save(state,new JObject{["port"]=port}.ToString());}
                if(port<1024||port>65535)throw new IOException("Invalid local service port");
                Endpoint="ws://127.0.0.1:"+port+"/ws";
                // Refuse occupied ports rather than attaching to or killing an unrelated server.
                using(var probe=new Socket(AddressFamily.InterNetwork,SocketType.Stream,ProtocolType.Tcp)){
                    try{probe.Bind(new IPEndPoint(IPAddress.Loopback,port));}catch(SocketException){throw new IOException("Agent service port is in use. Close the other profile instance.");}
                }
                Token=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
                string tokenPath=Path.Combine(root,"service.token");
                AtomicFile.Save(tokenPath,Token);
                if(!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))chmod(tokenPath,384);
                Status?.Invoke("Starting local Agent…");
                process=Start(node,Quote(cli)+" --backend local server --listen ws://127.0.0.1:"+port+" --ws-auth capability-token --ws-token-file "+Quote(tokenPath),true);
                await WaitReady(linked.Token);
                Status?.Invoke("Connected");
            }catch{StopProcess();throw;}
            finally{gate.Release();}
        }
        public static bool GitReady(string runtime)
        {
            try{return File.Exists(Path.Combine(runtime,"git","bin","git")) &&
                Directory.Exists(Path.Combine(runtime,"git","libexec","git-core")) &&
                JObject.Parse(File.ReadAllText(Path.Combine(runtime,"git","runtime.json"))).Value<string>("version")==GitVersion;}
            catch(IOException){return false;}catch(Newtonsoft.Json.JsonException){return false;}
        }
        public static System.Collections.Generic.Dictionary<string,string> ServerEnvironment(string runtime,string inheritedPath)
        {
            var result=new System.Collections.Generic.Dictionary<string,string>();
            string node=Path.Combine(runtime,"node_modules","node","bin");
            result["PATH"]=node+Path.PathSeparator+(inheritedPath??"/usr/bin:/bin:/usr/sbin:/sbin");
            if(GitReady(runtime)){
                string git=Path.Combine(runtime,"git");
                result["PATH"]=Path.Combine(git,"bin")+Path.PathSeparator+result["PATH"];
                result["GIT_EXEC_PATH"]=Path.Combine(git,"libexec","git-core");
                result["GIT_TEMPLATE_DIR"]=Path.Combine(git,"share","git-core","templates");
                result["GIT_CONFIG_SYSTEM"]=Path.Combine(git,"etc","gitconfig");
            }
            return result;
        }
        Process Start(string executable,string arguments,bool server)
        {
            var info=new ProcessStartInfo(executable,arguments){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root,RedirectStandardOutput=true,RedirectStandardError=true};
            if(server){
                foreach(var variable in ServerEnvironment(runtimeRoot,Environment.GetEnvironmentVariable("PATH")))info.EnvironmentVariables[variable.Key]=variable.Value;
                info.EnvironmentVariables["LETTA_CONFIG_DIR"]=Path.Combine(root,"config");
                info.EnvironmentVariables["LETTA_DISABLE_MODS"]="1";info.EnvironmentVariables["LETTA_DISABLE_CRON_SCHEDULER"]="1";
            }
            if(executable.EndsWith(".cmd",StringComparison.OrdinalIgnoreCase)){
                info.FileName=Environment.GetEnvironmentVariable("ComSpec")??"cmd.exe";
                info.Arguments="/d /s /c \""+Quote(executable)+" "+arguments+"\"";
            }
            var child=new Process{StartInfo=info};
            child.Start();
            // Drain output without persisting provider credentials or request content.
            child.OutputDataReceived+=(s,e)=>{};child.ErrorDataReceived+=(s,e)=>{};
            child.BeginOutputReadLine();child.BeginErrorReadLine();return child;
        }
        async Task WaitReady(CancellationToken token)
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromSeconds(45));
            while(true){
                timeout.Token.ThrowIfCancellationRequested();
                if(ProcessId==0)throw new IOException("Local Agent service exited during startup.");
                try{using var socket=new ClientWebSocket();socket.Options.SetRequestHeader("Authorization","Bearer "+Token);await socket.ConnectAsync(new Uri(Endpoint),timeout.Token);return;}
                catch(WebSocketException){await Task.Delay(150,timeout.Token);}
            }
        }
        public void Stop(){StopProcess();}
        void StopProcess()
        {
            if(process==null)return;
            try{if(!process.HasExited){if(RuntimeInformation.IsOSPlatform(OSPlatform.Windows))process.Kill();else kill(process.Id,15);if(!process.WaitForExit(3000))process.Kill();}}
            catch(InvalidOperationException){}finally{process.Dispose();process=null;}
        }
        public void Dispose(){disposed=true;shutdown.Cancel();StopProcess();lease?.Dispose();lease=null;}
        [DllImport("libc")]static extern int kill(int pid,int signal);
        [DllImport("libc")]static extern int chmod(string path,int mode);
    }
}
