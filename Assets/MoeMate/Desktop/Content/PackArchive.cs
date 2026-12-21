using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using static MoeMate.Desktop.PackStore;

namespace MoeMate.Desktop
{
    // Data-only reader. Never give an archive-provided SVG or file path to the UI.
    internal sealed partial class PackArchive
    {
        const int Limit=268435456;
        static readonly UTF8Encoding Utf8=new(false,true);
        public JObject Manifest,Facts;
        public byte[] Content;
        public PackEntry Entry;
        public string ArchiveHash;
        readonly List<(double x,double y)> points=new();
        public static PackArchive Read(string path,bool fingerprint=false)
        {
            using var stream=File.OpenRead(path);
            Require(Path.GetExtension(path)==".moepack" && stream.Length<=Limit+1048576,"invalid archive");
            string hash=null;
            if(fingerprint){
                using var algorithm=System.Security.Cryptography.SHA256.Create();
                hash=BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
                stream.Position=0;
            }
            using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
            Require(zip.Entries.Count==3,"unexpected entries");
            byte[] ReadPart(string key,int max){
                var part=zip.GetEntry(key);
                Require(part!=null && part.Length>0 && part.Length<=max && part.Length==part.CompressedLength &&
                    (part.ExternalAttributes&0xf0000000)!=0xa0000000,"invalid entry");
                using var src=part.Open();
                using var reader=new BinaryReader(src);
                var data=reader.ReadBytes((int)part.Length);
                Require(data.Length==part.Length && src.ReadByte()==-1,"truncated entry");
                return data;
            }
            var pack=new PackArchive{ArchiveHash=hash,Manifest=Parse(Utf8.GetString(ReadPart("manifest.json",16384)))};
            var e=pack.Entry=Validate(pack.Manifest,false);
            pack.Content=ReadPart(e.entry,e.kind=="voice"?25165824:e.kind=="model" || e.kind=="motion"?Limit:16777216);
            Require(Digest(pack.Content)==e.sha256,"hash mismatch");
            pack.Describe();
            byte[] preview=pack.Thumbnail();
            Require(ReadPart("preview.svg",512000).SequenceEqual(preview),"modified thumbnail");
            pack.Facts["preview"]=Convert.ToBase64String(preview);
            return pack;
        }
        void Describe()
        {
            var e=Entry;
            Facts=new JObject{["bytes"]=Content.Length,["kind"]=e.kind,["sha256"]=e.sha256};
            if(e.kind!="voice"){Geometry();return;}
            VoiceSample sample;
            if(e.entry=="voices.mmv"){
                var library=VoiceLibrary.Read("",Content);
                Facts["rules"]=library.Rules.Count;Facts["files"]=library.Samples.Count;Facts["format"]="Voice set";
                sample=library.Samples[library.Rules.First().file];
            }else sample=VoiceSample.Read(new MemoryStream(Content,false));
            Facts["rate"]=sample.Rate;Facts["channels"]=sample.Channels;
            Facts["duration"]=Math.Round((double)sample.Samples.Length/sample.Channels/sample.Rate,2);
            for(int i=0;i<sample.Samples.Length;i+=Math.Max(1,sample.Samples.Length/600))
                points.Add((points.Count,sample.Samples[i]*32768));
        }
        void Geometry()
        {
            string kind=Entry.kind;
            bool clothing=kind=="garment" || kind=="accessory";
            int Word(int at)=>BitConverter.ToInt32(Content,at);
            int n=Word(12);
            Require(Word(0)==0x46546c67 && Word(4)==2 && Word(8)==Content.Length && Word(16)==0x4e4f534a &&
                n>0 && n<=(clothing?2097152:16777216) && n+28<=Content.Length &&
                Word(n+20)==Content.Length-n-28 && Word(n+24)==0x004e4942,"invalid GLB");
            var doc=Parse(Utf8.GetString(Content,20,n));
            JArray Rows(string key)=>(JArray)doc[key]??new JArray();
            var nodes=Rows("nodes");var meshes=Rows("meshes");var images=Rows("images");
            var buffers=Rows("buffers");var views=Rows("bufferViews");var accessors=Rows("accessors");
            var ext=doc["extensions"]??new JObject();
            Require((string)doc["asset"]["version"]=="2.0" && buffers.Count==1 &&
                !buffers.Concat(images).Any(x=>x["uri"]!=null),"external resource");
            int size=(int)buffers[0]["byteLength"];
            Require(size>=0 && size<=Word(n+20) && nodes.Count>0 && nodes.Count<=(clothing?256:65536),"bad GLB structure");
            foreach(var v in views){
                int off=(int?)v["byteOffset"]??0,length=(int)v["byteLength"];
                Require(((int?)v["buffer"]??0)==0 && off>=0 && length>=0 && off<=size-length,"bad buffer view");
            }
            var parents=Enumerable.Repeat(-1,nodes.Count).ToArray();
            for(int i=0;i<nodes.Count;i++)foreach(var child in nodes[i]["children"]??new JArray()){
                int j=(int)child;
                Require(child.Type==JTokenType.Integer && j>=0 && j<nodes.Count && parents[j]<0,"invalid hierarchy");
                parents[j]=i;
            }
            for(int i=0;i<nodes.Count;i++){
                int depth=0;
                for(int j=i;j>=0;j=parents[j])Require(++depth<=(clothing?64:128),"hierarchy cycle or excessive depth");
            }
            var vrm=ext["VRMC_vrm"]??ext["VRM"];
            int animations=Rows("animations").Count;
            if(kind=="model"){
                Require(meshes.Count>0 && vrm?["humanoid"]?["humanBones"]?.HasValues==true,"missing humanoid");
                Facts["bones"]=vrm["humanoid"]["humanBones"].Count();
                Facts["springs"]=(ext["VRMC_springBone"]?["springs"]??vrm["secondaryAnimation"]?["boneGroups"])?.Count()??0;
                Facts["format"]=ext["VRM"]!=null?"VRM 0":"VRM 1";
            }else if(kind=="motion"){
                Require(ext["VRMC_vrm_animation"]!=null && animations>0,"not VRMA");
                Facts["animations"]=animations;
            }else{
                var skins=Rows("skins");
                Require(images.Count<=16 && meshes.Count>0 && meshes.Count<=64 && animations==0 && vrm==null &&
                    (skins.Count>0)==(kind=="garment") && accessors.All(a=>a["sparse"]==null && (int)a["count"]>=0)
                    && accessors.Sum(a=>(long)a["count"])<=2000000,"unsupported geometry");
                foreach(var skin in skins){
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach(var j in skin["joints"]){
                        string name=(string)nodes[(int)j]["name"];
                        Require(j.Type==JTokenType.Integer && names.Add(name) && (Look.Anchors.Contains(name,StringComparer.OrdinalIgnoreCase) ||
                            Regex.IsMatch(name,@"\A(UpperChest|Jaw|(Left|Right)(Eye|UpperLeg|LowerLeg|UpperArm|LowerArm|Toes|(Thumb|Index|Middle|Ring|Little)(Proximal|Intermediate|Distal)))\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)),"bad joint");
                    }
                    Require(names.Count>0,"missing joints");
                }
            }
            long triangles=0;
            foreach(var mesh in meshes)foreach(var part in mesh["primitives"]){
                var a=accessors[(int)part["attributes"]["POSITION"]];
                if(((int?)part["mode"]??4)==4)triangles+=(int)(part["indices"]==null?a:accessors[(int)part["indices"]])["count"]/3;
                Require((string)a["type"]=="VEC3" && (int)a["componentType"]==5126,"unsupported POSITION");
                if(a["bufferView"]==null)continue;
                var view=views[(int)a["bufferView"]];
                int stride=(int?)view["byteStride"]??12,off=(int?)a["byteOffset"]??0,count=(int)a["count"];
                Require(off>=0 && count>0 && stride>=12 && off+(long)(count-1)*stride+12<=(int)view["byteLength"],"invalid POSITION");
                int start=n+28+((int?)view["byteOffset"]??0)+off;
                for(int i=0;i<count && points.Count<5000;i+=Math.Max(1,count/1000)){
                    int at=start+i*stride;
                    double x=BitConverter.ToSingle(Content,at),y=BitConverter.ToSingle(Content,at+4),z=BitConverter.ToSingle(Content,at+8);
                    if(double.IsFinite(x+y+z))points.Add((x+.25*z,-y+.25*z));
                }
            }
            if(points.Count==0)foreach(var node in nodes.Take(128))points.Add((points.Count,(double?)node["translation"]?[1]??0));
            Facts["meshes"]=meshes.Count;Facts["materials"]=Rows("materials").Count;Facts["triangles"]=triangles;
        }
        byte[] Thumbnail()
        {
            double x=points.Min(p=>p.x),y=points.Min(p=>p.y),w=points.Max(p=>p.x)-x,h=points.Max(p=>p.y)-y;
            double sx=200/Math.Max(.0001,w),sy=154/Math.Max(.0001,h);
            x=(x+points.Max(p=>p.x))/2;y=(y+points.Max(p=>p.y))/2;
            if(Entry.kind!="voice")sx=sy=Math.Min(sx,sy);
            var svg=new StringBuilder(@"<svg xmlns=""http://www.w3.org/2000/svg"" width=""256"" height=""220""><rect width=""256"" height=""220"" fill=""#172139""/><g fill=""#7de3d5"">");
            string F(double v)=>Math.Round(v,1,MidpointRounding.ToEven).ToString("F1",CultureInfo.InvariantCulture);
            foreach(var p in points)svg.Append($@"<circle cx=""{F(128+(p.x-x)*sx)}"" cy=""{F(92+(p.y-y)*sy)}"" r=""1.5""/>");
            return Utf8.GetBytes(svg.Append(@"</g><text x=""10"" y=""201"" fill=""white"">").Append(Entry.id,0,Math.Min(Entry.id.Length,25)).Append("</text></svg>").ToString());
        }
    }
}
