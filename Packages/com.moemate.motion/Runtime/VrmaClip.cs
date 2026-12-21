using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MoeMate.Vrm
{
    // Decode only animation data, off the main thread. No scene objects or URIs.
    public sealed class VrmaClip
    {
        public sealed class Track
        {
            internal float[] Times;
            internal Quaternion[] Values;
            internal bool Step;
            public Quaternion Sample(float t)
            {
                int i=Array.BinarySearch(Times,t);
                if(i>=0)return Values[i];
                i=~i;
                if(i==0)return Values[0];
                if(i==Times.Length || Step)return Values[i-1];
                float k=(t-Times[i-1])/(Times[i]-Times[i-1]);
                return Quaternion.SlerpUnclamped(Values[i-1],Values[i],k);
            }
            public float Scalar(float t)
            {
                int i=Array.BinarySearch(Times,t);
                if(i>=0)return Values[i].x;
                i=~i;
                if(i==0)return Values[0].x;
                if(i==Times.Length || Step)return Values[i-1].x;
                return Mathf.Lerp(Values[i-1].x,Values[i].x,(t-Times[i-1])/(Times[i]-Times[i-1]));
            }
        }
        public readonly Dictionary<HumanBodyBones,Track> Bones=new();
        public readonly Dictionary<string,Track> Faces=new(StringComparer.OrdinalIgnoreCase);
        public Track Eyes,Height;
        public string Fingerprint {get;private set;}
        public float Duration,SourceHeight;
        public int KeyCount;
        public const int Budget=1500000;
        static void Require(bool ok,string message="Malformed VRMA")
        {
            if(!ok)throw new InvalidDataException(message);
        }
        static Quaternion Rotation(float x,float y,float z,float w)
        {
            // glTF to the X-reflected VRM 1.0 control rig.
            float length=MathF.Sqrt(x*x+y*y+z*z+w*w);
            Require(length>.5f && length<1.5f,"Invalid rotation");
            return new Quaternion(x/length,-y/length,-z/length,w/length);
        }
        public static VrmaClip Read(string path)
        {
            using var stream=File.OpenRead(path);
            return Read(stream);
        }
        public static VrmaClip Read(byte[] bytes)
        {
            if(bytes==null)throw new ArgumentNullException(nameof(bytes));
            using var stream=new MemoryStream(bytes,false);
            return Read(stream);
        }
        static VrmaClip Read(Stream stream)
        {
            Require(stream.Length>=28,"Incomplete VRMA header");
            Require(stream.Length<=32*1024*1024,"VRMA exceeds 32 MiB");
            using var sha=System.Security.Cryptography.SHA256.Create();
            string fingerprint=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            stream.Position=0;
            using var reader=new BinaryReader(stream);
            Require(reader.ReadUInt32()==0x46546c67 && reader.ReadInt32()==2 && reader.ReadInt32()==stream.Length);
            int size=reader.ReadInt32();
            Require(size>0 && size<=4194304 && reader.ReadUInt32()==0x4e4f534a);
            var json=JObject.Parse(Encoding.UTF8.GetString(reader.ReadBytes(size)));
            int length=reader.ReadInt32();
            Require(length>0 && length+28L+size==stream.Length && reader.ReadUInt32()==0x004e4942);
            Require(json["buffers"] is JArray buffers && buffers.Count==1 && buffers[0]["uri"]==null &&
                (int)buffers[0]["byteLength"]<=length,"Embedded VRMA buffer required");
            var bytes=reader.ReadBytes(length);
            var ext=json["extensions"]?["VRMC_vrm_animation"];
            Require((string)ext?["specVersion"]=="1.0","Expected VRMC_vrm_animation 1.0");
            var nodes=(JArray)json["nodes"];
            Require(nodes!=null && nodes.Count<=512);
            var parents=new int[nodes.Count];
            Array.Fill(parents,-1);
            var rest=new Quaternion[nodes.Count];
            for(int i=0;i<nodes.Count;i++)
            {
                var r=nodes[i]["rotation"];
                Require(nodes[i]["matrix"]==null,"Matrix nodes unsupported");
                rest[i]=r==null?Quaternion.identity:Rotation((float)r[0],(float)r[1],(float)r[2],(float)r[3]);
                if(nodes[i]["children"] is JArray children)
                    foreach(int child in children){Require(parents[child]==-1);parents[child]=i;}
            }
            var bones=new Dictionary<int,HumanBodyBones>();
            foreach(var p in ((JObject)ext["humanoid"]["humanBones"]).Properties())
            {
                string name=p.Name.Replace("ThumbProximal","ThumbIntermediate").Replace("ThumbMetacarpal","ThumbProximal");
                if(Enum.TryParse(name,true,out HumanBodyBones id) && id>=0 && id<HumanBodyBones.LastBone)
                    bones.Add((int)p.Value["node"],id);
            }
            var faces=new Dictionary<int,string>();
            foreach(string group in new[]{"preset","custom"})
                if(ext["expressions"]?[group] is JObject map)
                    foreach(var p in map.Properties())faces.Add((int)p.Value["node"],p.Name);
            int eyes=(int?)ext["lookAt"]?["node"]??-1;
            var clip=new VrmaClip{Fingerprint=fingerprint};
            float[] ReadValues(int index,int width,int expected)
            {
                var a=json["accessors"][index];
                int count=(int)a["count"];
                Require(count>0 && count<=300000 && (expected==0 || count==expected) &&
                    a["sparse"]==null && (int)a["componentType"]==5126 &&
                    (string)a["type"]==(width==1?"SCALAR":width==3?"VEC3":"VEC4"),"Unsupported VRMA accessor");
                var view=json["bufferViews"][(int)a["bufferView"]];
                int stride=(int?)view["byteStride"]??width*4;
                int offset=(int?)view["byteOffset"]??0,local=(int?)a["byteOffset"]??0;
                int extent=(int)view["byteLength"];
                Require((int)view["buffer"]==0 && stride>=width*4 && stride<=252 && offset>=0 && local>=0 &&
                    offset+(long)extent<=length && local+(count-1L)*stride+width*4<=extent);
                var data=new float[count*width];
                for(int k=0;k<data.Length;k++)
                {
                    float v=BitConverter.ToSingle(bytes,offset+local+k/width*stride+k%width*4);
                    Require(float.IsFinite(v));
                    data[k]=v;
                }
                return data;
            }
            Require(json["animations"] is JArray animations && animations.Count==1,"Expected one animation");
            var animation=json["animations"][0];
            var channels=(JArray)animation["channels"];
            Require(channels.Count<=256);
            foreach(var channel in channels)
            {
                var target=channel["target"];
                int node=(int)target["node"];
                Require(node>=0 && node<nodes.Count);
                bool bone=bones.TryGetValue(node,out var id);
                bool face=faces.TryGetValue(node,out var key);
                if(!bone && !face && node!=eyes)continue;
                bool height=bone && id==HumanBodyBones.Hips && (string)target["path"]=="translation";
                bool scalar=face || height;
                Require((string)target["path"]==(scalar?"translation":"rotation"),"Unsupported animation path");
                var s=animation["samplers"][(int)channel["sampler"]];
                string mode=(string)s["interpolation"]??"LINEAR";
                Require(mode=="LINEAR" || mode=="STEP","Only LINEAR and STEP are supported");
                var times=ReadValues((int)s["input"],1,0);
                clip.KeyCount+=times.Length;
                Require(clip.KeyCount<=Budget,"Too many animation keys");
                var data=ReadValues((int)s["output"],scalar?3:4,times.Length);
                var values=new Quaternion[times.Length];
                var parent=Quaternion.identity;
                int depth=0;
                for(int p=parents[node];p>=0;p=parents[p])
                {
                    Require(++depth<nodes.Count,"Cyclic hierarchy");
                    parent=rest[p]*parent;
                }
                if(height)
                {
                    Vector3 origin=Vector3.zero;
                    for(int p=node;p>=0;p=parents[p])
                    {
                        var pos=nodes[p]["translation"];
                        origin=rest[p]*origin;
                        if(pos!=null)origin+=new Vector3(-(float)pos[0],(float)pos[1],(float)pos[2]);
                    }
                    if(origin.y>.05f && origin.y<10)clip.SourceHeight=origin.y;
                }
                var inv=Quaternion.Inverse(parent*rest[node]);
                for(int i=0;i<times.Length;i++)
                {
                    Require(times[i]>=0 && times[i]<=3600 && (i==0 || times[i]>times[i-1]),"Invalid key time");
                    if(scalar)values[i].x=face?Mathf.Clamp01(data[i*3]):Mathf.Clamp((parent*new Vector3(data[0]-data[i*3],data[i*3+1]-data[1],data[i*3+2]-data[2])).y,-.18f,.18f);
                    else values[i]=parent*Rotation(data[i*4],data[i*4+1],data[i*4+2],data[i*4+3])*inv;
                }
                var track=new Track{Times=times,Values=values,Step=mode=="STEP"};
                clip.Duration=Math.Max(clip.Duration,times[times.Length-1]);
                if(face){
                    clip.Faces[key]=track;
                    string alias=key.ToLowerInvariant() switch{
                        "joy" or "smile" or "笑い" or "笑顔"=>"happy",
                        "sorrow" or "悲しい"=>"sad","fun"=>"relaxed","びっくり"=>"surprised",
                        "まばたき"=>"blink","あ"=>"aa","い"=>"ih","う"=>"ou","え"=>"ee","お"=>"oh",_=>null};
                    if(alias!=null && !clip.Faces.ContainsKey(alias))clip.Faces[alias]=track;
                }
                else if(height)clip.Height=track;
                else if(bone)clip.Bones.Add(id,track);
                else clip.Eyes=track;
            }
            Require(clip.KeyCount>0,"No supported VRMA tracks");
            return clip;
        }
    }
}
