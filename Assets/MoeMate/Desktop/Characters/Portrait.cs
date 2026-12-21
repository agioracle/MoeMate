using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {

        Camera portraitLens;
        Texture2D livePixels;
        void DisposePortrait()
        {
            if(portraitLens)Destroy(portraitLens.gameObject);
            if(livePixels)Destroy(livePixels);
        }

        string PortraitFolder=>Path.Combine(Path.GetDirectoryName(file),"Avatars");
        string GalleryFile(string id)
        {
            if(id==null)return Path.Combine(PortraitFolder,"demo.png");
            if(id.Length!=64 || !Array.TrueForAll(id.ToCharArray(),Uri.IsHexDigit))return null;
            return Path.Combine(PortraitFolder,id+".png");
        }

        // A head-centred offscreen render, independent of desktop pixels.
        IEnumerator Illustrate(bool live=false,string galleryPath=null)
        {
            int ticket=revision;
            yield return new WaitForEndOfFrame();
            if(!Content.Ready || ticket!=revision || busy || slot.Current==null ||
                !slot.Current.TryAnchor("head",out var x,out var y))yield break;
            var source=GetComponent<Camera>();
            var previous=RenderTexture.active;
            Camera lens=null;
            RenderTexture target=null;
            Texture2D pixels=null;
            try
            {
                bool gallery=galleryPath!=null;
                int size=gallery?384:live?288:448;
                if(!portraitLens)portraitLens=new GameObject("MoeMate illustration").AddComponent<Camera>();
                lens=portraitLens;
                lens.CopyFrom(source);
                lens.enabled=false;
                lens.clearFlags=CameraClearFlags.SolidColor;
                lens.backgroundColor=Color.clear;
                var center=source.ViewportToWorldPoint(new Vector3(x,y,0));
                float radius=.36f;
                if(slot.Current.TryAnchor("origin",out _,out var foot))
                    radius=Mathf.Clamp(Mathf.Abs(y-foot)*.52f,.11f,.48f);
                float lift=-radius*.14f;
                if(gallery && slot.Current.TryAnchor("crown",out _,out var top)){
                    float crown=Mathf.Max(.01f,(top-y)*2*source.orthographicSize);
                    // Allow more space for hair and large heads on stylized rigs.
                    radius=Mathf.Max(radius*.68f,crown*.84f);
                    lift=crown*.26f;
                }
                lens.transform.SetPositionAndRotation(center+source.transform.up*lift,source.transform.rotation);
                var desc=new RenderTextureDescriptor(size,size,RenderTextureFormat.ARGB32,24){msaaSamples=gallery?4:1};
                if(gallery)desc.msaaSamples=Math.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
                lens.allowMSAA=desc.msaaSamples>1;
                target=RenderTexture.GetTemporary(desc);
                lens.targetTexture=target;
                lens.aspect=1;
                lens.orthographicSize=radius;
                lens.ResetProjectionMatrix();
                lens.Render();
                RenderTexture.active=target;
                if(live && !livePixels)livePixels=new Texture2D(size,size,TextureFormat.RGBA32,false);
                pixels=live?livePixels:new Texture2D(size,size,TextureFormat.RGBA32,false);
                pixels.ReadPixels(new Rect(0,0,size,size),0,0,false);
                if(live){
                    var rgba=pixels.GetRawTextureData();
                    Content.LivePortrait(rgba,size);
                    yield break;
                }
                var png=pixels.EncodeToPNG();
                if(gallery){
                    Directory.CreateDirectory(PortraitFolder);
                    var temp=galleryPath+".tmp";
                    File.WriteAllBytes(temp,png);
                    if(File.Exists(galleryPath))File.Delete(temp);
                    else File.Move(temp,galleryPath);
                    if(trace)Debug.Log("Gallery portrait ready "+Path.GetFileName(galleryPath));
                    Refresh();
                    yield break;
                }
                Content.Illustration(png,png.Length);
                if(trace)Debug.Log("Garden portrait ready "+png.Length);
            }
            catch(Exception e){Debug.LogWarning("Illustration unavailable: "+e.Message);}
            finally
            {
                RenderTexture.active=previous;
                if(lens)lens.targetTexture=null;
                if(target)RenderTexture.ReleaseTemporary(target);
                if(!live && pixels)Destroy(pixels);
            }
        }

        bool capturing;
        string CaptureFolder=>Path.Combine(Path.GetDirectoryName(file),"Captures");

        void OpenCaptures()
        {
            try
            {
                Directory.CreateDirectory(CaptureFolder);
                Application.OpenURL(new Uri(CaptureFolder).AbsoluteUri);
            }
            catch(Exception e){status="Cannot open captures · "+e.Message;Refresh();}
        }

        IEnumerator Portrait()
        {
            if(capturing || busy || slot.Current==null)yield break;
            capturing=true;
            yield return new WaitForEndOfFrame();
            var previous=RenderTexture.active;
            Camera camera=null;
            RenderTexture target=null;
            Texture2D pixels=null;
            try
            {
                // Render the scene alone. Do not capture other apps or disturb the hit-test mask.
                var source=GetComponent<Camera>();
                camera=new GameObject("Portrait camera").AddComponent<Camera>();
                camera.CopyFrom(source);
                camera.enabled=false;
                camera.backgroundColor=Color.clear;
                camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                int w=Math.Clamp(source.pixelWidth*2,1,4096),h=Math.Clamp(source.pixelHeight*2,1,4096);
                var desc=new RenderTextureDescriptor(w,h,RenderTextureFormat.ARGB32,24){msaaSamples=4};
                desc.msaaSamples=Math.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
                camera.allowMSAA=desc.msaaSamples>1;
                target=RenderTexture.GetTemporary(desc);
                camera.targetTexture=target;
                camera.Render();
                RenderTexture.active=target;
                pixels=new Texture2D(w,h,TextureFormat.RGBA32,false);
                pixels.ReadPixels(new Rect(0,0,w,h),0,0,false);
                byte[] png=pixels.EncodeToPNG();
                Directory.CreateDirectory(CaptureFolder);
                string name=$"MoeMate-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png";
                using(var output=new FileStream(Path.Combine(CaptureFolder,name),FileMode.CreateNew))
                    output.Write(png,0,png.Length);
                status="Saved · "+name;
                Say("Portrait saved","截图已保存",true);
                if(trace)Debug.Log($"Portrait {name} {w}x{h} samples={desc.msaaSamples} {ModelStats}");
            }
            catch(Exception e){status="Capture failed · "+e.Message;Debug.LogWarning(status);}
            finally
            {
                RenderTexture.active=previous;
                if(camera){camera.targetTexture=null;Destroy(camera.gameObject);}
                if(target)RenderTexture.ReleaseTemporary(target);
                if(pixels)Destroy(pixels);
                capturing=false;
            }
            Refresh();
        }

        string ModelStats=>$"{slot.Current.Info.Format}   ·   {slot.Current.Info.Triangles:N0} {Tr("tris")}   ·   {slot.Current.Info.Channels.Count} {Tr("channels")}";
    }
}
