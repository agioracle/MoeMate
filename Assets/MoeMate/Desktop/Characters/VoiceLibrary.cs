using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    public sealed class VoiceRule:EventRule
    {
        public string file;
        public bool layer;
        public float volume=1;
    }
    public sealed class VoiceLibrary
    {
        public static readonly string[] Keys={"hello","head","hand","left","right","shoulder","drag","release","food","toy","sleep","wake","dance","seat","walk","idle",
            "bubbleOpen","bubbleClose","randomStream","alarm","alarmStream","chat","chatStream","minecraft","minecraftStream",
            "menuStartup","menuOpen","menuClose","menuButton","menuToggle","menuSlider","menuDropdown"};
        public readonly List<VoiceRule> Rules=new();
        public readonly Dictionary<string,VoiceSample> Samples=new();
        internal static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name) && name.Length<=150 &&
            !name.Any(char.IsControl) && name.IndexOfAny(new[]{'/',(char)92,':'})<0 &&
            name.EndsWith(".wav",StringComparison.OrdinalIgnoreCase);
        public static VoiceLibrary Read(string directory,byte[] embedded=null)
        {
            var result=new VoiceLibrary();
            var manifest=Path.Combine(directory,"voices.json");
            string bundled=Path.Combine(directory,"voices.mmv");
            JObject files=null;
            if(embedded!=null || File.Exists(manifest) || File.Exists(bundled)){
                bool multi=embedded!=null || File.Exists(bundled);
                string selected=multi?bundled:manifest;
                if(embedded==null && (new FileInfo(selected).Length>(multi?25165824:131072) || (File.GetAttributes(selected)&FileAttributes.ReparsePoint)!=0))
                    throw new InvalidDataException("Invalid voice manifest");
                var json=embedded==null?File.ReadAllText(selected):new System.Text.UTF8Encoding(false,true).GetString(embedded);
                if(multi && !json.StartsWith("MMV1\n",StringComparison.Ordinal))throw new InvalidDataException("Invalid voice container");
                var doc=JObject.Parse(multi?json.Substring(5):json,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                if(multi && (doc.Count!=3 || doc["version"]?.Type!=JTokenType.Integer))throw new InvalidDataException("Invalid voice set");
                if(multi)files=doc["files"] as JObject??throw new InvalidDataException("No embedded voice data");
                if((int?)doc["version"]!=1 || doc["rules"] is not JArray rules || rules.Count>128)
                    throw new InvalidDataException("Expected voices.json version 1");
                foreach(JObject node in rules){
                    if(multi)foreach(var prop in node.Properties()){
                        bool ok=prop.Name switch{
                            "weight" or "chance"=>prop.Value.Type==JTokenType.Integer,
                            "volume" or "cooldown"=>prop.Value.Type==JTokenType.Integer || prop.Value.Type==JTokenType.Float,
                            "layer" or "enabled"=>prop.Value.Type==JTokenType.Boolean,
                            "trigger" or "state" or "style" or "personality" or "file"=>prop.Value.Type==JTokenType.String,
                            _=>false
                        };
                        if(!ok)throw new InvalidDataException("Invalid voice field");
                    }
                    result.Rules.Add(node.ToObject<VoiceRule>(JsonSerializer.Create(new JsonSerializerSettings{MissingMemberHandling=MissingMemberHandling.Error})));
                }
            }else{
                foreach(var key in Keys)if(File.Exists(Path.Combine(directory,key+".wav")))
                    result.Rules.Add(new VoiceRule{trigger=key,file=key+".wav"});
            }
            long total=0;
            foreach(var rule in result.Rules){
                if(rule==null || !rule.Valid() || !Keys.Contains(rule.trigger) || !float.IsFinite(rule.volume) || rule.volume<0 || rule.volume>1 ||
                    !ValidName(rule.file))throw new InvalidDataException("Invalid voice rule");
                if(result.Samples.ContainsKey(rule.file))continue;
                if(files!=null){
                    if(files[rule.file]?.Type!=JTokenType.String)throw new InvalidDataException("Voice file missing");
                    byte[] bytes=Convert.FromBase64String((string)files[rule.file]);
                    if((total+=bytes.Length)>16777216)throw new InvalidDataException("Voice budget exceeded");
                    using var stream=new MemoryStream(bytes,false);
                    result.Samples.Add(rule.file,VoiceSample.Read(stream));
                    continue;
                }
                string path=Path.Combine(directory,rule.file);
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || (total+=new FileInfo(path).Length)>16777216)
                    throw new InvalidDataException("Unsafe voice path or over 16 MiB");
                using var file=File.OpenRead(path);
                result.Samples.Add(rule.file,VoiceSample.Read(file));
            }
            if(files!=null && files.Count!=result.Samples.Count)throw new InvalidDataException("Unreferenced voice file");
            if(result.Samples.Count==0)throw new InvalidDataException("No known voice events");
            return result;
        }
    }
}
