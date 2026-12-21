using UnityEngine;
namespace MoeMate.Desktop
{
    public sealed partial class MacHost
    {
        Material finish;
        Camera lens;
        bool useFilter;
        internal int SupportedSamples {get;private set;}
        internal int RenderSamples {get;private set;}
        internal int AlphaError {get;private set;}=-1;
        internal int Changed {get;private set;}
        internal bool CheckAlpha;
        internal void Quality(LightOptions options)
        {
            if(!lens)lens=GetComponent<Camera>();
            var desc=new RenderTextureDescriptor(Mathf.Max(1,Screen.width),Mathf.Max(1,Screen.height),RenderTextureFormat.ARGB32,24){msaaSamples=options.samples};
            SupportedSamples=Mathf.Max(1,SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc));
            int aa=SupportedSamples==1?0:SupportedSamples;
            if(QualitySettings.antiAliasing!=aa)QualitySettings.antiAliasing=aa;
            lens.allowMSAA=aa>0;
            lens.depthTextureMode=options.ao?DepthTextureMode.Depth:DepthTextureMode.None;
            useFilter=options.bloom || options.ao;
            if(!useFilter)return;
            if(!finish)finish=new Material(Resources.Load<Shader>("Finish"));
            finish.SetFloat("_Glow",options.bloom?.55f:0);
            finish.SetFloat("_Occlusion",options.ao?.42f:0);
        }
        void OnRenderObject()
        {
            if(Camera.current!=lens || !lens)return;
            var target=lens.activeTexture?lens.activeTexture:RenderTexture.active;
            if(target)RenderSamples=target.antiAliasing;
        }
        void OnPreRender()
        {
            if(lens && lens.activeTexture)RenderSamples=lens.activeTexture.antiAliasing;
        }
        void Present(RenderTexture src,RenderTexture dst)
        {
            if(CheckAlpha)Debug.Log($"Render source={src.antiAliasing} setting={QualitySettings.antiAliasing} observed={RenderSamples}");
            if(!useFilter){Graphics.Blit(src,dst);return;}
            if(!CheckAlpha){Graphics.Blit(src,dst,finish);return;}
            // Opt-in QA reads only the two renders of the same player frame.
            CheckAlpha=false;
            var old=RenderTexture.active;
            var output=RenderTexture.GetTemporary(src.width,src.height,0,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(src.width,src.height,TextureFormat.RGBA32,false);
            Color32[] Read(RenderTexture rt){
                RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                return pixels.GetPixels32();
            }
            try{
                Graphics.Blit(src,output,finish);
                var a=Read(src);var b=Read(output);
                AlphaError=Changed=0;
                for(int i=0;i<a.Length;i++){
                    if(a[i].a!=b[i].a)AlphaError++;
                    if(a[i].r!=b[i].r || a[i].g!=b[i].g || a[i].b!=b[i].b)Changed++;
                }
                Graphics.Blit(output,dst);
            }finally{RenderTexture.active=old;Destroy(pixels);RenderTexture.ReleaseTemporary(output);}
        }
    }
}
