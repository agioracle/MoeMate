using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    // One writer for both the native UI and the external CLI. The window owns the root.
    public sealed partial class PackStore
    {
        readonly string root,index,backup;
        static readonly UTF8Encoding Utf8=new(false,true);
        internal static void Require(bool valid,string message){
            if(!valid)throw new InvalidDataException(message);
        }
        internal static string Digest(byte[] bytes){
            using var hash=SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }
        public PackStore(string directory){
            root=Path.GetFullPath(directory);
            index=Path.Combine(root,"catalog.json");
            backup=Path.Combine(root,"previous.json");
        }
        [DllImport("libc",SetLastError=true)] static extern int flock(int fd,int operation);
        [DllImport("libc",SetLastError=true)] static extern IntPtr fopen(string path,string mode);
        [DllImport("libc",SetLastError=true)] static extern int fileno(IntPtr stream);
        [DllImport("libc",SetLastError=true)] static extern int fclose(IntPtr stream);
        internal static JObject Parse(string text){
            using var reader=new JsonTextReader(new StringReader(text)){DateParseHandling=DateParseHandling.None,MaxDepth=64};
            var doc=JObject.Load(reader,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
            Require(!reader.Read(),"extra JSON");
            return doc;
        }
        static Version Number(string value){
            Require(Regex.IsMatch(value??"",@"\A(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}\z"),"invalid version");
            return new Version(value);
        }
        static void Id(string value)=>Require(Regex.IsMatch(value??"",@"\A[a-z][a-z0-9.-]{1,62}\z"),"bad ID");
        internal static PackEntry Validate(JObject m,bool installed){
            string[] fields={"schema","id","version","minEngine","kind","entry","sha256","author","source","license","permissions","requires","bone","scene"};
            Require(m.Count==fields.Length+(installed?1:0) && fields.All(k=>m.ContainsKey(k)) && m["schema"].Type==JTokenType.Integer && (int)m["schema"]==1,"invalid manifest");
            if(installed)Require(m["enabled"]?.Type==JTokenType.Boolean,"invalid state");
            foreach(string field in fields.Except(new[]{"schema","permissions","requires"}))
                Require(m[field].Type==JTokenType.String,"invalid metadata");
            var entry=m.ToObject<PackEntry>();
            Id(entry.id);Number(entry.version);
            var engine=Number((string)m["minEngine"]);
            Require(engine<=new Version(1,1,0),"newer pack engine required");
            Require(m["permissions"] is JArray list && list.Count==1 && (string)list[0]==entry.kind,"invalid capability");
            Require(entry.scene=="all" || entry.kind!="model" && Regex.IsMatch(entry.scene,@"\A[a-f0-9]{64}\z"),"wrong scene");
            Require(Regex.IsMatch(entry.sha256,@"\A[a-f0-9]{64}\z"),"bad digest");
            Require(entry.kind=="accessory"?Look.Anchors.Contains(entry.bone):entry.bone=="","invalid anchor");
            foreach(string text in new[]{entry.author,entry.source,entry.license})
                Require(!string.IsNullOrWhiteSpace(text) && text.Length<=200 && !text.Any(char.IsControl),"bad attribution");
            string ext=entry.kind switch{"accessory" or "garment"=>".glb","model"=>".vrm","motion"=>".vrma","voice"=>".wav",_=>null};
            if(entry.kind=="voice" && entry.entry=="voices.mmv")Require(engine>=new Version(1,1,0),"wrong container version");
            else{
                Require(ext!=null && Regex.IsMatch(entry.entry,@"\A[A-Za-z0-9_-]{1,80}\.[a-z]+\z") && Path.GetExtension(entry.entry)==ext,"bad entry");
                if(entry.kind=="voice")Require(VoiceLibrary.Keys.Contains(Path.GetFileNameWithoutExtension(entry.entry)),"unknown voice event");
            }
            Require(m["requires"] is JObject deps && deps.Count<=32,"bad dependencies");
            foreach(var dep in ((JObject)m["requires"]).Properties()){Id(dep.Name);Number((string)dep.Value);}
            return entry;
        }
        internal static void Graph(JArray rows){
            Require(rows.Count<=128,"catalog full");
            var nodes=rows.Cast<JObject>().ToDictionary(m=>(string)m["id"]);
            var done=new HashSet<string>();
            var active=new HashSet<string>();
            void Visit(string id){
                if(done.Contains(id))return;
                Require(active.Add(id),"dependency cycle");
                var node=nodes[id];
                foreach(var edge in ((JObject)node["requires"]).Properties()){
                    Require(nodes.TryGetValue(edge.Name,out var child) && Number((string)child["version"])>=Number((string)edge.Value),"missing dependency "+edge.Name);
                    Require((string)child["scene"]=="all" || (string)child["scene"]==(string)node["scene"],"wrong scene");
                    Require(!(bool)node["enabled"] || (bool)child["enabled"],"disabled dependency");
                    Visit(edge.Name);
                }
                active.Remove(id);done.Add(id);
            }
            foreach(var id in nodes.Keys)Visit(id);
        }
        static byte[] Read(string path){
            if(!File.Exists(path))return Array.Empty<byte>();
            Require(new FileInfo(path).Length<=1048576,"catalog too large");
            return File.ReadAllBytes(path);
        }
        static void Write(string file,byte[] data)=>WriteAtomic(file,s=>s.Write(data,0,data.Length));
        internal static void WriteAtomic(string file,Action<Stream> write){
            file=Path.GetFullPath(file);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    write(stream);stream.Flush(true);
                }
                if(File.Exists(file))File.Replace(tmp,file,null);
                else File.Move(tmp,file);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public string Request(string json){
            var request=Parse(json);
            string op=(string)request["op"];
            if(op=="probe")return InspectContainer((string)request["path"]);
            if(op=="inspect" || op=="export")return PackArchive.Create(request);
            PackArchive pack=null;
            if(op=="review" || op=="install" || op=="update"){
                pack=PackArchive.Read((string)request["path"]);
                if(op=="review")return new JObject{["manifest"]=pack.Manifest,["facts"]=pack.Facts}.ToString(Formatting.None);
                Require(JToken.DeepEquals(pack.Manifest,request["manifest"]),"package changed");
                Require((string)request["grant"]==pack.Entry.kind,"grant required");
            }
            Directory.CreateDirectory(root);
            string lockFile=Path.Combine(root,"lock");
            if(Path.DirectorySeparatorChar=='/'){
                // SafeFileHandle is not a POSIX fd on every runtime (notably IL2CPP).
                // Open our own descriptor so the lock interoperates with the Python CLI.
                // Fixed-arity stdio APIs avoid Darwin arm64 varargs ABI differences.
                // The e mode sets close-on-exec on Darwin and glibc.
                IntPtr stream=fopen(lockFile,"a+e");
                Require(stream!=IntPtr.Zero,"catalog unavailable");
                int fd=-1;
                try{
                    fd=fileno(stream);
                    Require(fd>=0 && flock(fd,6)==0,"catalog changed");
                    return Commit(request,op,pack);
                }finally{if(fd>=0)flock(fd,8);fclose(stream);}
            }
            using var guard=new FileStream(lockFile,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite);
            guard.Lock(0,1);
            try{return Commit(request,op,pack);}
            finally{guard.Unlock(0,1);}
        }
        string Commit(JObject request,string op,PackArchive pack){
            byte[] old=Read(index);
            if(op!="list")Require((string)request["revision"]==Digest(old),"catalog changed");
            var bytes=op=="rollback"?Read(backup):old;
            if(op=="rollback")Require(bytes.Length>0,"missing backup");
            var db=bytes.Length==0?new JObject{["schema"]=1,["packs"]=new JArray()}:Parse(Utf8.GetString(bytes));
            Require(((int)db["schema"]==1 || (int)db["schema"]==0) && db["packs"] is JArray,"unsupported catalog");
            var rows=(JArray)db["packs"];
            if((int)db["schema"]==0 && op!="list"){
                Require(op=="migrate" || op=="rollback","migration required");
                foreach(var item in rows){item["enabled"]??=false;item["scene"]??="all";}
                db["schema"]=1;
            }
            if((int)db["schema"]==1)foreach(var item in rows)Validate((JObject)item,true);
            if(op=="bundle" || op=="bundleCommit")return Bundle(request,db,old,op=="bundleCommit");
            if(op!="list"){
                string id=pack?.Entry.id??(string)request["id"];
                var current=rows.Cast<JObject>().SingleOrDefault(v=>(string)v["id"]==id);
                if(pack!=null){
                    Require(db["subscriptions"]?[id]==null,"signed source required");
                    var item=pack.Manifest;
                    if(op=="install"){
                        Require(current==null,"duplicate ID");item["enabled"]=true;rows.Add(item);
                    }else{
                        Require(current!=null && (string)current["kind"]==pack.Entry.kind &&
                            Number(pack.Entry.version)>Number((string)current["version"]),"invalid upgrade");
                        item["enabled"]=current["enabled"];item["scene"]=current["scene"];
                        if(pack.Entry.kind=="accessory")item["bone"]=current["bone"];
                        current.Replace(item);
                    }
                }else if(op!="migrate" && op!="rollback"){
                    Require(current!=null,"unknown ID");
                    switch(op){
                        case "enable":case "disable":current["enabled"]=op=="enable";break;
                        case "bind":current["scene"]=(string)request["value"];break;
                        case "remove":current.Remove();break;
                        case "move":
                            int position=(int)request["value"];
                            Require(position>=0 && position<rows.Count,"invalid position");
                            current.Remove();rows.Insert(position,current);break;
                        default:throw new InvalidDataException("unknown command");
                    }
                }
                if(pack!=null || op=="remove")(db["subscriptions"] as JObject)?.Remove(id);
                foreach(var row in rows)Validate((JObject)row,true);
                Graph(rows);
                foreach(var row in rows){
                    var entry=row.ToObject<PackEntry>();
                    if(pack==null || entry.id!=pack.Entry.id)entry.Resolve(root);
                }
                bytes=Utf8.GetBytes(db.ToString(Formatting.None));
                Require(bytes.Length<=1048576,"catalog too large");
                if(pack!=null)Write(pack.Entry.Location(root),pack.Content);
                Write(backup,old.Length==0?Utf8.GetBytes("{\"schema\":1,\"packs\":[]}"):old);
                Write(index,bytes);
            }
            return new JObject{["schema"]=db["schema"],["packs"]=(int)db["schema"]==0?new JArray():rows,
                ["revision"]=Digest(bytes),["rollback"]=File.Exists(backup)}.ToString(Formatting.None);
        }
    }
}
