using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    // Keep the v2 layout readable by existing clients. The manifest is additive.
    public sealed class SettingsStore
    {
        static readonly string[] scopes={"global","display","characters","session","extensions"};
        static string Scope(string key)=>key switch{
            "x" or "y" or "edge" or "pinned" or "locked" or "large" or "pass" or "edgeHide" or "anchor" or
                "windowSitYOffset" or "windowSitCliffOffset" or "windowProne" or "blocked" or "saver"=>"display",
            "library" or "behavior" or "demoZoom" or "demoFullness"=>"characters",
            "selected" or "random" or "reminders"=>"session",
            "orbitMotions" or "orbitPreferences" or "dance"=>"extensions",
            _=>"global"
        };
        static string[] Keys(JObject data,string scope)=>data.Properties().Select(p=>p.Name)
            .Where(k=>k!="layers" && Scope(k)==scope).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
        static string Hash(JObject data,string scope){
            var slice=new JObject();
            foreach(string k in Keys(data,scope))slice.Add(k,data[k]);
            return PackStore.Digest(Encoding.UTF8.GetBytes(slice.ToString(Formatting.None)));
        }
        public bool ReadOnly {get;private set;}
        public string Restored {get;private set;}
        public void Save(string path,Settings value){
            if(ReadOnly)throw new IOException("Newer settings version");
            var doc=PackStore.Parse(value.Serialize());
            var layers=new JObject();
            foreach(var key in scopes)layers[key]=new JObject{["version"]=1,["hash"]=Hash(doc,key)};
            doc["layers"]=layers;
            AtomicFile.Save(path,doc.ToString(Formatting.None));
        }
        static bool Valid(JObject doc,string key)=>doc["layers"]==null ||
            doc["layers"]?[key]?["hash"]?.Value<string>()==Hash(doc,key);
        static bool Future(JObject doc)=>(int?)doc["version"]>2 || doc["layers"] is JObject layers &&
            layers.Properties().Any(p=>!scopes.Contains(p.Name) || (int?)p.Value["version"]>1);
        static JObject Read(string file){
            try{return File.Exists(file)?PackStore.Parse(File.ReadAllText(file)):null;}
            catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is JsonException || e is InvalidDataException){return null;}
        }
        public Settings Load(string path,out bool recovered){
            recovered=false;Restored=null;ReadOnly=false;
            var doc=Read(path);
            try{
                if(doc!=null){
                    if(Future(doc)){ReadOnly=recovered=true;return new Settings();}
                    var broken=scopes.Where(key=>!Valid(doc,key)).ToArray();
                    if(broken.Length>0){
                        var backup=Read(path+".bak");
                        if(backup==null || Future(backup) || Settings.Parse(backup.ToString())==null ||
                           broken.Any(key=>!Valid(backup,key)))throw new InvalidDataException("Missing layer backup");
                        foreach(string key in broken){
                            foreach(string k in Keys(doc,key))doc.Remove(k);
                            foreach(string k in Keys(backup,key))doc.Add(k,backup[k]);
                        }
                        Restored=string.Join(", ",broken);
                        recovered=true;
                    }
                    var state=Settings.Parse(doc.ToString(Formatting.None));
                    if(state!=null)return state;
                }
            }catch(Exception e) when(e is InvalidDataException || e is JsonException || e is InvalidOperationException ||
                e is ArgumentException || e is FormatException || e is OverflowException){}
            recovered=File.Exists(path) || File.Exists(path+".bak");
            if(!recovered)return new Settings();
            var old=Read(path+".bak");
            try{
                if(old!=null && !Future(old) && scopes.All(k=>Valid(old,k))){
                    var state=Settings.Parse(old.ToString(Formatting.None));
                    if(state!=null)return state;
                }
            }catch(Exception e) when(e is JsonException || e is InvalidOperationException || e is ArgumentException ||
                e is FormatException || e is OverflowException){}
            ReadOnly=true;
            return new Settings();
        }
    }
}
