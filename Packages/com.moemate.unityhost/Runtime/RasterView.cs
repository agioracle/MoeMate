using UnityEngine;
namespace MoeMate.UnityHost
{
    public sealed class RasterView : MonoBehaviour
    {
        public AvatarHost Host {get;private set;}
        Texture2D surface;
        byte[] pixels;
        public void Attach(AvatarHost host)=>Host=host;
        public Texture2D Draw(){
            if(!(Host?.Current is IRasterAvatar actor))return null;
            if(!surface || surface.width!=actor.Width || surface.height!=actor.Height){
                if(surface)Destroy(surface);
                surface=new Texture2D(actor.Width,actor.Height,TextureFormat.RGBA32,false);
                pixels=new byte[checked(actor.Width*actor.Height*4)];
            }
            actor.Render(pixels);
            surface.LoadRawTextureData(pixels);
            surface.Apply(false);
            return surface;
        }
        void OnGUI(){
            if(Event.current.type!=EventType.Repaint)return;
            var image=Draw();
            if(image)GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),image,ScaleMode.ScaleToFit);
        }
        void OnDestroy(){if(surface)Destroy(surface);}
    }
}
