using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MoeMate.Vrm
{
    // Props use geometry and embedded materials only. Never load referenced files.
    public static class StaticProp
    {
        static byte[] Read(string path,bool garment)
        {
            using var file=File.OpenRead(path);
            if(!string.Equals(Path.GetExtension(path),".glb",StringComparison.OrdinalIgnoreCase) ||
                file.Length<28 || file.Length>16*1024*1024)throw new InvalidDataException("Select a GLB up to 16 MiB");
            var data=new BinaryReader(file).ReadBytes((int)file.Length);
            uint U(int at)=>BitConverter.ToUInt32(data,at);
            uint size=U(12);
            if(U(0)!=0x46546c67 || U(4)!=2 || U(8)!=data.Length || U(16)!=0x4e4f534a ||
                size>2097152 || 28+size>data.Length || U(24+(int)size)!=0x004e4942 ||
                U(20+(int)size)+28L+size!=data.Length)throw new InvalidDataException("Invalid GLB container");
            var doc=JObject.Parse(Encoding.UTF8.GetString(data,20,(int)size));
            if(doc["buffers"] is not JArray buffers || buffers.Count!=1 || buffers[0]["uri"]!=null ||
                doc["images"]?.Any(x=>x["uri"]!=null)==true || doc["images"]?.Count()>16 ||
                doc["nodes"] is not JArray nodes || nodes.Count>256 || doc["meshes"] is not JArray meshes ||
                meshes.Count>64 || doc["animations"]?.Any()==true || (doc["skins"]?.Any()==true)!=garment ||
                doc["accessors"] is not JArray access || access.Sum(x=>(long)x["count"])>2000000 ||
                access.Any(x=>(long)x["count"]<0 || x["sparse"]!=null) ||
                doc["extensions"]?["VRM"]!=null || doc["extensions"]?["VRMC_vrm"]!=null)
                throw new InvalidDataException("Check GLB type, size and embedded resources");
            var parent=Enumerable.Repeat(-1,nodes.Count).ToArray();
            for(int i=0;i<nodes.Count;i++)
                if(nodes[i]["children"] is JArray children)
                    foreach(int child in children)
                    {
                        if(child<0 || child>=nodes.Count || parent[child]>=0)throw new InvalidDataException("Invalid node tree");
                        parent[child]=i;
                    }
            for(int i=0;i<nodes.Count;i++)
            {
                int depth=0;
                for(int j=i;j>=0;j=parent[j])if(++depth>64)throw new InvalidDataException("Invalid node depth");
            }
            return data;
        }

        public static async Task<GameObject> Load(string path,bool garment=false)
        {
            var read=Task.Run(()=>Read(path,garment));
            if(await Task.WhenAny(read,Task.Delay(5000))!=read)
            {
                _=read.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                throw new TimeoutException("Prop file timed out");
            }
            var loaded=await UniGLTF.GltfUtility.LoadBytesAsync(path,await read,new UniGLTF.RuntimeOnlyAwaitCaller(1f/240));
            var group=new GameObject("Custom prop");
            group.SetActive(false);
            try
            {
                loaded.Root.transform.SetParent(group.transform,false);
                var parts=loaded.Renderers;
                if(parts.Count==0)throw new InvalidDataException("Empty prop");
                var bounds=parts[0].bounds;
                foreach(var part in parts)
                {
                    bounds.Encapsulate(part.bounds);
                    if(part.sharedMaterials.Any(m=>!m || !m.shader.isSupported || m.shader.name.Contains("InternalError")))
                        throw new InvalidDataException("Unsupported prop material");
                }
                float extent=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
                if(!(extent>.0001f && extent<10000))throw new InvalidDataException("Invalid prop size");
                if(garment){loaded.ShowMeshes();return group;}
                loaded.Root.transform.localPosition-=bounds.center;
                group.transform.localScale=Vector3.one*(.225f/extent);
                loaded.ShowMeshes();
                return group;
            }
            catch{UnityEngine.Object.Destroy(group);throw;}
        }
    }
}
