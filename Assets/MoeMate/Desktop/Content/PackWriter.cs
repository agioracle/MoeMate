using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static MoeMate.Desktop.PackStore;

namespace MoeMate.Desktop
{
    internal sealed partial class PackArchive
    {
        static byte[] Source(string path,int max)
        {
            Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"linked source");
            using var stream=File.OpenRead(path);
            Require(stream.Length>0 && stream.Length<=max,"bad source size");
            using var reader=new BinaryReader(stream);
            return reader.ReadBytes((int)stream.Length);
        }
        static byte[] VoiceSet(string path)
        {
            var doc=Parse(Utf8.GetString(Source(path,131072)));
            Require(doc.Count==2 && doc["version"]?.Type==JTokenType.Integer && (int)doc["version"]==1 &&
                doc["rules"] is JArray rows && rows.Count>0 && rows.Count<=128,"bad voice manifest");
            var files=new JObject();
            long total=0;
            foreach(var row in doc["rules"]){
                string name=(string)row["file"];
                Require(VoiceLibrary.ValidName(name),"invalid voice name");
                if(files.ContainsKey(name))continue;
                var bytes=Source(Path.Combine(Path.GetDirectoryName(path),name),2097152);
                Require((total+=bytes.Length)<=16777216,"voice budget exceeded");
                files[name]=Convert.ToBase64String(bytes);
            }
            doc["files"]=files;
            return Utf8.GetBytes("MMV1\n"+doc.ToString(Formatting.None));
        }
        public static string Create(JObject request)
        {
            bool export=(string)request["op"]=="export";
            string path=(string)request["path"],kind=(string)request["kind"];
            bool multi=kind=="voice" && Path.GetFileName(path)=="voices.json";
            string ext=kind switch{"accessory" or "garment"=>".glb","motion"=>".vrma","model"=>".vrm","voice"=>".wav",_=>null};
            Require(ext!=null && (multi || Path.GetExtension(path).ToLowerInvariant()==ext),"invalid type");
            byte[] bytes=multi?VoiceSet(path):Source(path,kind=="voice"?2097152:ext==".glb"?16777216:Limit);
            string hash=Digest(bytes);
            var m=new JObject{
                ["schema"]=1,["minEngine"]=multi?"1.1.0":"1.0.0",["kind"]=kind,["scene"]="all",
                ["entry"]=multi?"voices.mmv":(kind=="voice"?(string)request["event"]??"hello":"content")+ext,
                ["sha256"]=hash,["permissions"]=new JArray(kind),["requires"]=request["requires"]??new JObject(),
                ["bone"]=kind=="accessory"?((string)request["bone"]??"Head"):""
            };
            foreach(string field in new[]{"id","author","license","source","version"})
                m[field]=export?((string)request[field])?.Trim():field=="version"?"1.0.0":kind;
            var pack=new PackArchive{Manifest=m,Entry=Validate(m,false),Content=bytes};
            pack.Describe();
            byte[] svg=pack.Thumbnail();
            if(!export){
                pack.Facts["preview"]=Convert.ToBase64String(svg);
                return pack.Facts.ToString(Formatting.None);
            }
            Require(request["rights"]?.Type==JTokenType.Boolean && (bool)request["rights"],"rights confirmation required");
            Require((string)request["expected"]==hash,"source changed");
            string output=(string)request["output"];
            Require(Path.GetExtension(output)==".moepack","bad output");
            byte[] manifest=Utf8.GetBytes(m.ToString(Formatting.None));
            Require(manifest.Length<=16384 && svg.Length<=512000,"metadata too large");
            WriteAtomic(output,s=>StoredZip(s,("manifest.json",manifest),(pack.Entry.entry,bytes),("preview.svg",svg)));
            return new JObject{["id"]=pack.Entry.id,["version"]=pack.Entry.version}.ToString(Formatting.None);
        }

        // Mono can emit DEFLATE even at NoCompression. v1 readers require method 0.
        static void StoredZip(Stream output,params (string name,byte[] data)[] parts)
        {
            uint[] table=new uint[256];
            for(uint i=0;i<table.Length;i++){
                uint n=i;
                for(int j=0;j<8;j++)n=(n>>1)^((n&1)==0?0:0xedb88320u);
                table[i]=n;
            }
            using var writer=new BinaryWriter(output,Encoding.ASCII,true);
            using var directory=new MemoryStream();
            using var central=new BinaryWriter(directory,Encoding.ASCII,true);
            foreach(var (name,data) in parts){
                int offset=checked((int)output.Position);
                uint crc=uint.MaxValue;
                foreach(byte b in data)crc=table[(crc^b)&255]^(crc>>8);
                byte[] filename=Encoding.ASCII.GetBytes(name);
                void Header(BinaryWriter w){
                    w.Write((ushort)20);w.Write(0);w.Write(0x00210000);
                    w.Write(~crc);w.Write(data.Length);w.Write(data.Length);
                    w.Write((ushort)filename.Length);w.Write((ushort)0);
                }
                writer.Write(0x04034b50);Header(writer);writer.Write(filename);writer.Write(data);
                central.Write(0x02014b50);central.Write((ushort)20);Header(central);
                central.Write((ushort)0);central.Write(0);central.Write(0);central.Write(offset);central.Write(filename);
            }
            int start=checked((int)output.Position);
            writer.Write(directory.ToArray());
            writer.Write(0x06054b50);writer.Write(0);
            writer.Write((ushort)parts.Length);writer.Write((ushort)parts.Length);
            writer.Write((int)directory.Length);writer.Write(start);writer.Write((ushort)0);
        }
    }
}
