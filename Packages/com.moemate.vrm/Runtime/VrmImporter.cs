using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UniVRM10;
using UnityEngine;

namespace MoeMate.Vrm
{
    public sealed partial class VrmImporter : IAvatarImporter
    {
        readonly Camera camera;
        public VrmImporter(Camera camera) => this.camera=camera;
        public bool Probe(string path)=>string.Equals(Path.GetExtension(path),".vrm",StringComparison.OrdinalIgnoreCase);

        static string ContentHash(byte[] data)
        {
            using var hash=SHA256.Create();
            byte[] bytes=hash.ComputeHash(data);
            return BitConverter.ToString(bytes).Replace("-","");
        }

        public static (AvatarInfo info,int bytes,int meshes,int bones,int expressions) Inspect(string path){
            var (data,info,_)=Read(path,CancellationToken.None);
            var doc=JObject.Parse(Encoding.UTF8.GetString(data,20,BitConverter.ToInt32(data,12)));
            var legacy=doc["extensions"]["VRM"];
            var current=doc["extensions"]["VRMC_vrm"];
            var face=current?["expressions"];
            int expressions=face==null?legacy?["blendShapeMaster"]?["blendShapeGroups"]?.Count()??0:
                (face["preset"]?.Count()??0)+(face["custom"]?.Count()??0);
            return (info,data.Length,doc["meshes"]?.Count()??0,(current??legacy)?["humanoid"]?["humanBones"]?.Count()??0,expressions);
        }

        // Bound allocations before passing a self-contained binary to UniVRM.
        static (byte[],AvatarInfo,int) Read(string path,CancellationToken token)
        {
            using var stream=File.OpenRead(path);
            if(stream.Length<28) throw new InvalidDataException("Incomplete VRM header.");
            if(stream.Length>256*1024*1024) throw new InvalidDataException("VRM exceeds the 256 MiB limit.");
            var bytes=new BinaryReader(stream).ReadBytes((int)stream.Length);
            token.ThrowIfCancellationRequested();
            uint Word(int i)=>BitConverter.ToUInt32(bytes,i);
            uint length=Word(12);
            if(Word(0)!=0x46546c67 || Word(4)!=2 || Word(8)!=bytes.Length || Word(16)!=0x4e4f534a ||
                length>16*1024*1024 || length+28>bytes.Length || Word(24+(int)length)!=0x004e4942 ||
                (long)Word(20+(int)length)+28+length!=bytes.Length)
                throw new InvalidDataException("Invalid binary glTF container.");
            var doc=JObject.Parse(Encoding.UTF8.GetString(bytes,20,(int)length));
            bool legacy=doc["extensions"]?["VRMC_vrm"]==null;
            var meta=doc["extensions"]?[legacy?"VRM":"VRMC_vrm"]?["meta"];
            if(meta==null) throw new InvalidDataException("Missing VRM metadata.");
            foreach(string list in new[]{"buffers","images"})
                if(doc[list]?.Any(item=>item["uri"]!=null)==true)
                    throw new InvalidDataException("Only embedded binary resources are supported.");
            if(doc["nodes"]?.Count()>8192 || doc["images"]?.Count()>256 ||
                doc["accessors"]?.Sum(x=>(long)x["count"])>60000000)
                throw new InvalidDataException("Model exceeds import budget.");
            var fingerprint=ContentHash(bytes);
            return (bytes,new AvatarInfo{
                Format=legacy?"VRM 0.x":"VRM 1.0", Source=path,
                Fingerprint=fingerprint,
                Name=(string)meta[legacy?"title":"name"]??Path.GetFileNameWithoutExtension(path),
                Author=legacy?(string)meta["author"]:string.Join(", ",meta["authors"]?.Values<string>()??Array.Empty<string>()),
                License=(string)meta[legacy?"licenseName":"licenseUrl"]??"Unspecified"
            },ThumbnailSize(doc,meta,legacy));
        }

        public async Task<IAvatarSession> LoadAsync(string path,CancellationToken token)
        {
            var (data,info,thumbnailSize)=await Task.Run(()=>Read(path,token),token);
            token.ThrowIfCancellationRequested();
            var frames=new ImportBudget();
            var decoder=new SurfaceDecoder(thumbnailSize);
            VrmSession source=null;
            sources?.TryGetValue(info.Fingerprint,out source);
            var textures=source?.Borrow();
            Vrm10Instance model=null;
            try
            {
                model=textures==null?
                    await Vrm10.LoadBytesAsync(data,canLoadVrm0X:true,showMeshes:false,awaitCaller:frames,textureDeserializer:decoder,ct:token):
                    await LoadWithTextures(data,frames,textures,decoder,token);
                if(!model)throw new InvalidDataException("Could not load this VRM.");
                token.ThrowIfCancellationRequested();
                var session=new VrmSession(model,info,camera);
                session.ReleaseTextureCopies();
                if(textures!=null)session.lender=source;
                else if(sources!=null)sources[info.Fingerprint]=session;
                return session;
            }
            catch
            {
                if(textures!=null)source.ReturnLoan();
                if(model)UnityEngine.Object.Destroy(model.gameObject);
                throw;
            }
        }
    }
}
