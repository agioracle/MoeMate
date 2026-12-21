using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace MoeMate.Desktop
{
    // Draw depth before opaque geometry. A ledge slices the model at its pose support depth,
    // while nearer desktop windows obscure every surface in their intersection.
    sealed class WindowDepth : IDisposable
    {
        readonly Camera camera;
        readonly Mesh quad;
        readonly Material material;
        readonly CommandBuffer buffer=new CommandBuffer{name="MoeMate window depth"};
        public WindowDepth(Camera camera)
        {
            this.camera=camera;
            material=new Material(Resources.Load<Shader>("WindowDepth"));
            quad=new Mesh{name="Desktop intersection"};
            quad.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,Vector3.one-Vector3.forward};
            quad.triangles=new[]{0,1,2,2,1,3};
            camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque,buffer);
        }

        bool hasDraws;
        public void Set(float[] state,float depth)
        {
            if(state[7]==0 && !hasDraws)return;
            hasDraws=state[7]>0;
            buffer.Clear();
            for(int i=0;i<(int)state[7];i++)
            {
                int j=8+4*i;
                float z=i==0?depth:camera.nearClipPlane+.01f;
                Vector3 a=camera.ViewportToWorldPoint(new Vector3(state[j],state[j+1],z));
                Vector3 b=camera.ViewportToWorldPoint(new Vector3(state[j+2],state[j+3],z));
                var size=b-a;
                size.z=1;
                buffer.DrawMesh(quad,Matrix4x4.TRS(a,Quaternion.identity,size),material);
            }
        }
        public void Dispose()
        {
            if(camera)camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque,buffer);
            buffer.Release();
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(quad);
        }
    }
}
