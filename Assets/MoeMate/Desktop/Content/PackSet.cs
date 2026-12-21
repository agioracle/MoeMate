using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    public sealed partial class PackStore
    {
        // The signed folder contract matches Tools/workshop.py. Only the separately
        // selected verification key is trusted. Never execute or unpack the publisher's files.
        static JObject Publisher(string file,string key,out JObject source){
            string folder=Path.GetDirectoryName(Path.GetFullPath(file));
            Require(Path.GetFileName(file)=="index.json" && File.Exists(key) && new FileInfo(key).Length<=8192,"invalid source");
            byte[] pem=File.ReadAllBytes(key);
            string label="-----BEGIN PUBLIC KEY-----",end="-----END PUBLIC KEY-----";
            var text=Encoding.ASCII.GetString(pem).Trim();
            Require(text.StartsWith(label,StringComparison.Ordinal) && text.EndsWith(end,StringComparison.Ordinal),"expected public PEM");
            var der=Convert.FromBase64String(text.Substring(label.Length,text.Length-label.Length-end.Length));
            int i=0;
            int Field(int tag){
                Require(der[i++]==tag,"invalid public key");
                int n=der[i++];
                if(n>=128){
                    int width=n-128;
                    Require(width==1 || width==2,"bad length");
                    n=0;while(width-->0)n=n*256+der[i++];
                }
                Require(n>0 && n<=der.Length-i,"bad key length");
                return n;
            }
            byte[] Integer(){
                int length=Field(2);
                if(der[i]==0){i++;length--;}
                var bytes=der.Skip(i).Take(length).ToArray();i+=length;
                return bytes;
            }
            Require(Field(48)==der.Length-i,"invalid SPKI");
            int algorithm=Field(48);
            Require(BitConverter.ToString(der,i,algorithm)=="06-09-2A-86-48-86-F7-0D-01-01-01-05-00","expected RSA");
            i+=algorithm;
            Require(Field(3)==der.Length-i && der[i++]==0 && Field(48)==der.Length-i,"invalid public key");
            var parameters=new RSAParameters{Modulus=Integer(),Exponent=Integer()};
            Require(i==der.Length && parameters.Modulus.Length>=256 && parameters.Modulus.Length<=1024,"unsupported public key");
            var envelope=Parse(Utf8.GetString(Read(file)));
            var doc=(JObject)envelope["document"];
            var items=(JObject)doc["items"];
            Require((string)doc["domain"]=="org.moemate.content.v1" && items.Count>0 && items.Count<=128,"wrong source");
            // signed_data.canonical uses Python ensure_ascii, including surrogate pairs.
            string Quote(string textValue){
                string raw=JsonConvert.ToString(textValue);
                var b=new StringBuilder(raw.Length);
                foreach(char c in raw){
                    if(c>=127)b.Append("\\u").Append(((int)c).ToString("x4"));
                    else b.Append(c);
                }
                return b.ToString();
            }
            string Canonical(JToken token){
                if(token is JObject o)return "{"+string.Join(",",o.Properties().OrderBy(p=>p.Name,StringComparer.Ordinal)
                    .Select(p=>Quote(p.Name)+":"+Canonical(p.Value)))+"}";
                Require(token.Type==JTokenType.String,"unsupported source field");
                return Quote((string)token);
            }
            using var rsa=RSA.Create();
            rsa.ImportParameters(parameters);
            Require(rsa.VerifyData(Utf8.GetBytes(Canonical(doc)),Convert.FromBase64String((string)envelope["signature"]),
                HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1),"untrusted signature");
            source=new JObject{["path"]=folder,["key"]=Digest(pem)};
            return items;
        }

        string Bundle(JObject request,JObject db,byte[] old,bool commit){
            var rows=(JArray)db["packs"];
            var subscriptions=(JObject)db["subscriptions"]??new JObject();
            var paths=new List<string>();
            JObject source=null,items=null;
            if(request["index"]!=null){
                items=Publisher((string)request["index"],(string)request["trust"],out source);
                foreach(var item in items.Properties()){
                    Id(item.Name);
                    string hash=(string)item.Value["hash"];
                    Require((string)item.Value["id"]==item.Name && (string)item.Value["access"]=="local" &&
                        Regex.IsMatch(hash??"",@"\A[a-f0-9]{64}\z"),"unsupported source item");
                    paths.Add(Path.Combine((string)source["path"],hash+".moepack"));
                }
            }else paths.AddRange(((JArray)request["paths"]).Values<string>());
            Require(paths.Count>=1 && paths.Count<=32,"choose 1–32 packs");
            var edits=new Dictionary<string,PackArchive>();
            var summary=new JArray();
            long size=0;
            foreach(var path in paths){
                var file=new FileInfo(path);
                Require(file.Exists && (file.Attributes&FileAttributes.ReparsePoint)==0 &&
                    (size+=file.Length)<=269484032,"collection too large");
                var pack=PackArchive.Read(path,true);
                var next=pack.Manifest;
                string id=pack.Entry.id;
                if(source!=null){
                    var meta=items[id];
                    Require(meta!=null && (string)meta["hash"]==pack.ArchiveHash &&
                        new[]{"kind","version","id","author","license","source"}.All(k=>JToken.DeepEquals(meta[k],next[k])),"source mismatch");
                }
                var prior=rows.OfType<JObject>().SingleOrDefault(p=>(string)p["id"]==id);
                Require(!edits.ContainsKey(id),"duplicate ID");
                if(prior!=null){
                    Require((string)prior["kind"]==pack.Entry.kind,"wrong kind");
                    if(source!=null)Require(JToken.DeepEquals(subscriptions[id],source),"publisher changed");
                    else Require(subscriptions[id]==null,"signed source required");
                    if(pack.Entry.version==(string)prior["version"] && pack.Entry.sha256==(string)prior["sha256"])continue;
                    Require(Number(pack.Entry.version)>Number((string)prior["version"]),"invalid upgrade");
                }
                summary.Add(new JObject{["manifest"]=next.DeepClone(),["old"]=prior?["version"]?.ToString()??"",["hash"]=pack.ArchiveHash});
                edits.Add(id,pack);
                next["enabled"]=prior?["enabled"]??true;
                if(prior==null)rows.Add(next);
                else{
                    next["scene"]=prior["scene"];
                    if(pack.Entry.kind=="accessory")next["bone"]=prior["bone"];
                    prior.Replace(next);
                }
                if(source!=null)subscriptions[id]=source.DeepClone();
            }
            Graph(rows);
            var receipt=new JObject{["items"]=summary,["publisher"]=source,["bytes"]=size};
            if(!commit)return receipt.ToString(Formatting.None);
            Require(summary.Count>0 && request["allow"]?.Type==JTokenType.Boolean && (bool)request["allow"],"grant required");
            Require(JToken.DeepEquals(receipt,request["receipt"]),"package changed");
            foreach(var row in rows){
                var entry=Validate((JObject)row,true);
                if(!edits.ContainsKey(entry.id))entry.Resolve(root);
            }
            if(source!=null)db["subscriptions"]=subscriptions;
            byte[] bytes=Utf8.GetBytes(db.ToString(Formatting.None));
            Require(bytes.Length<=1048576,"catalog too large");
            foreach(var pack in edits.Values)Write(pack.Entry.Location(root),pack.Content);
            Write(backup,old.Length==0?Utf8.GetBytes("{\"schema\":1,\"packs\":[]}"):old);
            Write(index,bytes);
            return new JObject{["schema"]=1,["packs"]=rows,["revision"]=Digest(bytes),["rollback"]=true}.ToString(Formatting.None);
        }
    }
}
