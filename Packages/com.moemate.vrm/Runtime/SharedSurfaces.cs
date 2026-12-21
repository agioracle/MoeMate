using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UniGLTF;
using UniVRM10;
using UnityEngine;
using Object=UnityEngine.Object;

namespace MoeMate.Vrm
{
    // Only a single ensemble can borrow resources. No global or on-disk cache.
    // The source stays alive until pending loads and every borrower have released it.
    sealed partial class VrmSession
    {
        int loans;
        bool disposed;
        internal VrmSession lender;
        internal Dictionary<SubAssetKey,Object> Borrow()
        {
            if(disposed || !instance)return null;
            var map=new Dictionary<SubAssetKey,Object>();
            var gltf=instance.GetComponent<RuntimeGltfInstance>();
            if(!gltf)return null;
            foreach(var (key,obj) in gltf.RuntimeResources){
                if(obj is Texture2D tex && tex && !map.TryAdd(key,tex))return null;
            }
            if(map.Count==0)return null;
            loans++;
            return map;
        }
        internal void ReturnLoan()
        {
            loans--;
            if(disposed && loans==0 && instance)Object.Destroy(instance.gameObject);
        }
        internal void ReleaseTextureCopies()
        {
            var gltf=instance.GetComponent<RuntimeGltfInstance>();
            if(!gltf)return;
            foreach(var texture in gltf.Textures)
                if(texture is Texture2D image && image && image.isReadable && image!=instance.Vrm.Meta.Thumbnail)
                    image.Apply(false,true);
        }
    }

    public sealed partial class VrmImporter
    {
        // Keep all images matching the encoded thumbnail length readable until the
        // session has exported its PNG. A collision only costs an extra CPU copy.
        static int ThumbnailSize(JObject doc,JToken meta,bool legacy)
        {
            static JToken At(JToken items,int index)=>items is JArray a && index>=0 && index<a.Count?a[index]:null;
            int image=legacy?(int?)At(doc["textures"],(int?)meta["texture"]??-1)?["source"]??-1:
                (int?)meta["thumbnailImage"]??-1;
            int view=(int?)At(doc["images"],image)?["bufferView"]??-1;
            return (int?)At(doc["bufferViews"],view)?["byteLength"]??-1;
        }

        sealed class SurfaceDecoder : ITextureDeserializer
        {
            readonly UnityTextureDeserializer standard=new UnityTextureDeserializer();
            readonly int thumbnailSize;
            public SurfaceDecoder(int size){thumbnailSize=size;}
            public async Task<Texture2D> LoadTextureAsync(DeserializingTextureInfo info,IAwaitCaller caller)
            {
                if(info.ImageData==null || info.ImageData.Length==thumbnailSize ||
                    info.ImportTypes==TextureImportTypes.StandardMap ||
                    (info.DataMimeType!="image/png" && info.DataMimeType!="image/jpeg"))
                    return await standard.LoadTextureAsync(info,caller);

                var image=new Texture2D(2,2,TextureFormat.RGBA32,info.UseMipmap,info.ColorSpace==UniGLTF.ColorSpace.Linear);
                try{
                    if(!image.LoadImage(info.ImageData,true))throw new InvalidDataException("Invalid embedded texture");
                    image.wrapModeU=info.WrapModeU;
                    image.wrapModeV=info.WrapModeV;
                    image.filterMode=info.FilterMode;
                    await caller.NextFrame();
                    return image;
                }catch{Object.Destroy(image);throw;}
            }
        }

        readonly Dictionary<string,VrmSession> sources;
        public VrmImporter(Camera camera,IAvatarSession leader):this(camera)
        {
            sources=new Dictionary<string,VrmSession>();
            if(leader is VrmSession vrm)sources[leader.Info.Fingerprint]=vrm;
        }
        static async Task<Vrm10Instance> LoadWithTextures(byte[] bytes,ImportBudget budget,
            Dictionary<SubAssetKey,Object> textures,ITextureDeserializer decoder,CancellationToken token)
        {
            using var gltf=await budget.Run(()=>new GlbLowLevelParser("",bytes).Parse());
            token.ThrowIfCancellationRequested();
            var data=Vrm10Data.Parse(gltf);
            using var migrated=data==null?await budget.Run(()=>Vrm10Data.Migrate(gltf,out data,out _)):null;
            if(data==null)throw new InvalidDataException("Cannot migrate shared model");
            token.ThrowIfCancellationRequested();
            using var importer=new Vrm10Importer(data,externalObjectMap:textures,useControlRig:true,textureDeserializer:decoder);
            var loaded=await importer.LoadAsync(budget);
            try{
                token.ThrowIfCancellationRequested();
                if(!loaded || !loaded.TryGetComponent<Vrm10Instance>(out var model))
                    throw new InvalidDataException("Missing shared model");
                return model;
            }catch{if(loaded)loaded.Dispose();throw;}
        }
    }
}
