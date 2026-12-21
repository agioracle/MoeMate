using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    public sealed partial class PackStore
    {
        static string InspectContainer(string path){
            using var file=File.OpenRead(path);
            Require(file.Length<=269484032,"container too large");
            var head=new byte[128];
            int n=file.Read(head,0,head.Length);
            string magic=Encoding.ASCII.GetString(head,0,n);
            string type="Unknown";
            int count=0;
            bool executable=false;
            if(magic.StartsWith("UnityFS\0",StringComparison.Ordinal) ||
               magic.StartsWith("UnityWeb\0",StringComparison.Ordinal) ||
               magic.StartsWith("UnityRaw\0",StringComparison.Ordinal))type="Unity AssetBundle";
            else if(magic.StartsWith("%YAML",StringComparison.Ordinal) && magic.Contains("!u!"))type="Unity YAML";
            else if(magic.StartsWith("PK\u0003\u0004",StringComparison.Ordinal)){
                file.Position=0;
                using var zip=new ZipArchive(file,ZipArchiveMode.Read,true);
                count=zip.Entries.Count;
                Require(count<=256,"too many entries");
                type="ZIP";
                string[] scripts={".cs",".dll",".dylib",".exe",".js",".prefab",".bundle",".so"};
                executable=zip.Entries.Any(e=>scripts.Contains(Path.GetExtension(e.FullName),StringComparer.OrdinalIgnoreCase));
            }
            return new JObject{["format"]=type,["name"]=Path.GetFileName(path),["count"]=count,["bytes"]=file.Length,
                ["executable"]=executable,["importable"]=false}.ToString(Formatting.None);
        }
    }
}
