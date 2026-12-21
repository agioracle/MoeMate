using System;
using UnityEngine;
namespace MoeMate.UnityHost {
    // Scene geometry participates in the same transparent mask and GPU capture as VRM.
    public sealed class RasterSession : IAvatarSession {
        readonly IRasterAvatar actor;
        bool disposed;
        readonly Camera camera;
        readonly GameObject plane;
        readonly Texture2D image;
        readonly Material material;
        readonly Mesh geometry;
        readonly byte[] pixels;
        public AvatarInfo Info=>actor.Info;
        public RasterSession(IRasterAvatar actor,Camera camera){
            this.actor=actor;this.camera=camera;
            image=new Texture2D(actor.Width,actor.Height,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear};
            pixels=new byte[checked(actor.Width*actor.Height*4)];
            material=new Material(Resources.Load<Shader>("RasterAvatar"));material.mainTexture=image;
            plane=new GameObject("MoeMate raster character");
            geometry=new Mesh{vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(.5f,.5f,0),new Vector3(-.5f,.5f,0)},
                uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(1,1),new Vector2(0,1)},triangles=new[]{0,1,2,0,2,3}};
            geometry.RecalculateBounds();plane.AddComponent<MeshFilter>().sharedMesh=geometry;
            plane.AddComponent<MeshRenderer>();
            plane.transform.rotation=camera.transform.rotation;
            plane.GetComponent<Renderer>().sharedMaterial=material;plane.SetActive(false);
        }
        public void SetVisible(bool visible){if(disposed)return;actor.SetVisible(visible);if(plane)plane.SetActive(visible);}
        public void ApplyFrame(in AvatarFrame frame){
            actor.ApplyFrame(frame);actor.Render(pixels);image.LoadRawTextureData(pixels);image.Apply(false);
            float zoom=frame.Zoom>0?frame.Zoom:1;
            plane.transform.position=new Vector3(frame.OffsetX,frame.OffsetY,0);
            plane.transform.localScale=new Vector3(1.6f*zoom*actor.Width/actor.Height,1.6f*zoom,1);
        }
        public Support Set(in Channel channel,float value)=>actor.Set(channel,value);
        public Support Play(string group,int index,bool loop,float fade)=>actor.Play(group,index,loop,fade);
        public void Stop(float fade)=>actor.Stop(fade);
        Vector2 Local(float x,float y){
            var world=camera.ViewportToWorldPoint(new Vector3(x,y,Vector3.Dot(plane.transform.position-camera.transform.position,camera.transform.forward)));
            var p=plane.transform.InverseTransformPoint(world);return new Vector2(p.x+.5f,p.y+.5f);
        }
        public bool HitTest(float x,float y,out string region){var p=Local(x,y);return actor.HitTest(p.x,p.y,out region);}
        public bool TryAnchor(string id,out float x,out float y){
            if(!actor.TryAnchor(id,out float a,out float b)){x=y=0;return false;}
            var p=camera.WorldToViewportPoint(plane.transform.TransformPoint(new Vector3(a-.5f,b-.5f,0)));x=p.x;y=p.y;return true;
        }
        public void Dispose(){if(disposed)return;disposed=true;actor.Dispose();if(plane){plane.SetActive(false);UnityEngine.Object.Destroy(plane);}if(material)UnityEngine.Object.Destroy(material);if(image)UnityEngine.Object.Destroy(image);if(geometry)UnityEngine.Object.Destroy(geometry);}
    }
}
