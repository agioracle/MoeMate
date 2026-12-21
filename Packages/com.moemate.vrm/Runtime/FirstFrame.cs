using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MoeMate.Vrm
{
    public interface IFirstFrame : IAvatarFirstFrame {}

    sealed partial class VrmSession : IFirstFrame
    {
        // Called synchronously after pose initialization, before transferring ownership.
        // A different layer keeps the old character, props and guests out of the readback.
        public int CheckPixels()
        {
            const int side=96;
            var objects=renderers.Select(r=>r.gameObject).Distinct().ToArray();
            var layers=objects.Select(o=>o.layer).ToArray();
            var previous=RenderTexture.active;
            var lens=new GameObject("Import check").AddComponent<Camera>();
            lens.enabled=false;
            RenderTexture target=null;
            Texture2D image=null;
            try{
                foreach(var obj in objects)obj.layer=31;
                lens.CopyFrom(camera);
                lens.enabled=false;
                lens.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
                lens.cullingMask=1<<31;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=Color.clear;
                lens.allowMSAA=false;
                lens.allowHDR=false;
                target=RenderTexture.GetTemporary(side,side,24,RenderTextureFormat.ARGB32);
                lens.targetTexture=target;
                lens.aspect=camera.aspect;
                lens.ResetProjectionMatrix();
                lens.Render();
                RenderTexture.active=target;
                image=new Texture2D(side,side,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,side,side),0,0,false);
                int count=0,error=0;
                foreach(var c in image.GetPixels32()){
                    if(c.a<16)continue;
                    count++;
                    if(c.r>247 && c.b>247 && c.g<8)error++;
                }
                if(count<8)throw new InvalidDataException("Empty first frame");
                if(error*10>count*9 && renderers.Any(r=>r.sharedMaterials.Any(m=>!m || !m.shader || !m.shader.isSupported ||
                        m.shader.name=="Hidden/InternalErrorShader")))throw new InvalidDataException("Unsupported material");
                return count;
            }finally{
                for(int i=0;i<objects.Length;i++)if(objects[i])objects[i].layer=layers[i];
                RenderTexture.active=previous;
                lens.targetTexture=null;
                UnityEngine.Object.Destroy(lens.gameObject);
                if(target)RenderTexture.ReleaseTemporary(target);
                if(image)UnityEngine.Object.Destroy(image);
            }
        }
    }
}
