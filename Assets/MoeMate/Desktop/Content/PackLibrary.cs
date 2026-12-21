using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed class PackEntry
    {
        public string id,version,kind,entry,sha256,bone,scene,author,license,source;
        public bool enabled;
        public string Location(string root)=>Path.Combine(root,"objects",sha256,id,entry);
        public string Resolve(string root)
        {
            string ext=kind switch{"model"=>".vrm","motion"=>".vrma","voice"=>entry=="voices.mmv"?".mmv":".wav","garment" or "accessory"=>".glb",_=>null};
            if(!System.Text.RegularExpressions.Regex.IsMatch(id??"","^[a-z][a-z0-9.-]{1,62}$") || ext==null || sha256==null || sha256.Length!=64 || !sha256.All(Uri.IsHexDigit) ||
                !System.Text.RegularExpressions.Regex.IsMatch(entry??"","^[A-Za-z0-9_-]{1,80}\\.[a-z]+$") || Path.GetFileName(entry)!=entry || Path.GetExtension(entry)!=ext ||
                (kind=="accessory" && !Look.Anchors.Contains(bone)))throw new InvalidDataException("Invalid pack");
            var path=Location(root);
            using var hash=SHA256.Create();
            using var stream=File.OpenRead(path);
            if(stream.Length>268435456 || BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=sha256)
                throw new InvalidDataException("Content changed");
            return path;
        }
    }
    public sealed class Catalog
    {
        public int schema;
        public List<PackEntry> packs=new();
    }
    static partial class MenuModel
    {
        public static object[] Packs(List<PackEntry> packs)
        {
            var rows=new List<object>{Item("Reload packs","pack:reload")};
            foreach(var p in packs)rows.Add(Item(p.id+" · "+p.version,literal:true,children:new[]{
                Item(p.author+" · "+p.license,literal:true),Item(p.source,literal:true),Item(p.kind,"pack:"+p.id)}));
            return rows.ToArray();
        }
    }
    public sealed partial class Companion
    {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
#endif
        async void CatalogRequest(string json)
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            string token=(string)PackStore.Parse(json)["nonce"];
            var store=new PackStore(PackRoot);
            string result=null,error=null;
            try{result=await System.Threading.Tasks.Task.Run(()=>store.Request(json));}
            catch(Exception e){error=e.Message;}
            if(this && Panels.Ready)Content.Catalog(token,result,error);
#else
            await System.Threading.Tasks.Task.CompletedTask;
#endif
        }
        readonly List<PackEntry> catalog=new();
        string PackRoot=>Path.Combine(Path.GetDirectoryName(file),"Packs");
        object[] PackMenu()=>MenuModel.Packs(catalog);
        PackBindings bindings;
        bool packRefreshPending,resumeVoice;
        int catalogEpoch;
        bool Managed(string path)=>bindings!=null && bindings.Managed(path);
        bool Available(string path,string kind)=>!Managed(path) || bindings.Find(path,kind,profile?.BindingKey)!=null;
        async System.Threading.Tasks.Task<string> CurrentModel(string path)
        {
            var scope=bindings;
            if(scope==null || !scope.Managed(path))return path;
            return await System.Threading.Tasks.Task.Run(()=>scope.Resolve(path,"model",null))
                ??throw new InvalidDataException("Model pack unavailable");
        }
        bool ReadCatalog()
        {
            try{
                string path=Path.Combine(PackRoot,"catalog.json");
                var data=new Catalog{schema=1};
                if(File.Exists(path)){
                    if(new FileInfo(path).Length>1048576)throw new InvalidDataException();
                    var doc=PackStore.Parse(File.ReadAllText(path));
                    var rows=(Newtonsoft.Json.Linq.JArray)doc["packs"];
                    foreach(var row in rows)PackStore.Validate((Newtonsoft.Json.Linq.JObject)row,true);
                    PackStore.Graph(rows);
                    data=doc.ToObject<Catalog>();
                }
                if(data==null || data.schema!=1 || data.packs==null || data.packs.Count>128 ||
                   data.packs.Any(p=>p==null || string.IsNullOrEmpty(p.id)))throw new InvalidDataException();
                var next=new PackBindings(PackRoot,data.packs);
                bindings=next;
                catalog.Clear();
                catalog.AddRange(data.packs.Where(p=>PackBindings.Allows(p,profile?.BindingKey)));
                return true;
            }catch(Exception){
                bindings??=new PackBindings(PackRoot,Array.Empty<PackEntry>());
                status="Invalid pack catalog";return false;
            }
        }
        void FlushPackChanges()
        {
            if(!packRefreshPending || busy || wearBusy || poolBusy || buildingGroup || joining)return;
            packRefreshPending=false;
            if(!ReadCatalog()){Refresh();return;}
            if(profile!=null && Managed(profile.path)){
                var model=bindings.Find(profile.path,"model",profile.BindingKey);
                if(model==null){Load(demo);return;}
                if(model.Location(PackRoot)!=profile.path){
                    Load(model.Location(PackRoot),expected:model.sha256.ToUpperInvariant(),replace:profile);
                    return;
                }
            }
            if(Managed(Prefs.voicePath)){
                resumeVoice|=voices.Count>0 || Prefs.restoreVoice;
                if(!Available(Prefs.voicePath,"voice"))ClearVoices();
                else if(resumeVoice)_=LoadVoices(Prefs.voicePath);
            }
            if(CurrentPools.items.Any(item=>Managed(item.path)))LoadPools();
            ChangeLook("restore");
            if(groupSize>1)SetGroup(groupSize);
            Refresh();
        }
        async void PackCommand(string id)
        {
            if(id=="reload"){catalogEpoch++;packRefreshPending=true;return;}
            if(busy || wearBusy || !ReadCatalog())return;
            int epoch=catalogEpoch;
            int ticket=revision;
            try{
                var pack=catalog.Single(p=>p.id==id);
                string dir=PackRoot;
                string path=await System.Threading.Tasks.Task.Run(()=>pack.Resolve(dir));
                if(!this || ticket!=revision || epoch!=catalogEpoch || busy)return;
                switch(pack.kind){
                    case "accessory":ChangeLook("add:"+pack.bone+":"+path);break;
                    case "garment":ChangeLook("garment:"+path);break;
                    case "model":Load(path);break;
                    case "motion":LoadPools("motion","Idle:"+path);break;
                    case "voice":_=LoadVoices(Path.GetDirectoryName(path));break;
                }
            }catch(Exception){if(this && ticket==revision){status="Pack unavailable or changed";Refresh();}}
        }
    }
}
