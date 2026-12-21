using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;

namespace MoeMate.Desktop
{
    public sealed partial class MacHost : MonoBehaviour, UnityHost.IDesktopWindow, UnityHost.IDesktopInput, UnityHost.IDesktopInteractionInput, UnityHost.IDesktopNotifications, UnityHost.IDesktopPanels
    {
        [DllImport("MoeDesktop")] static extern int MMStart(int x,int y);
        [DllImport("MoeDesktop")] static extern void MMMenu(string json,int pinned,int pass,int edge,float anchor);
        [DllImport("MoeDesktop")] static extern IntPtr MMPollHead([Out] float[] state,float headX,float headY,float elapsed,float duration,float speed,int index);
        [DllImport("MoeDesktop")] static extern void MMSetMask([In] byte[] alpha,int count);
        WindowDepth depth;
        public void UpdateDepth(float seatDepth) => depth?.Set(state,seatDepth);
        public int Intersections=>(int)state[7];
        [DllImport("MoeDesktop")] static extern void MMCommand(int command);
        [DllImport("MoeDesktop")] static extern float MMWalk(float pixels);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        internal WindowsPet Win {get;private set;}
        public bool NativeWindow=>Win!=null;
        public float Walk(float pixels)=>Win?.Walk(pixels)??0;
#else
        public bool NativeWindow=>Ready;
        public float Walk(float pixels)=>Ready?MMWalk(pixels):0;
#endif
        public float Left=>state[60];
        public float Right=>state[61];
        public float DragX=>state[62];
        public float DragY=>state[63];
        bool UnityHost.IDesktopWindow.Ready=>NativeWindow;
        public Feature AvatarFeatures=Feature.Humanoid;
        public bool Paused=>state[64]!=0;
        public bool BrowsingPanel=>state[64]==2;
        public bool InteractionBlocked=>Paused || ((int)state[69]&16)!=0;
        [DllImport("MoeDesktop")] static extern void MMExpressions(string json,int refresh);
        public void Expressions(string json,bool refresh=false){if(Ready)MMExpressions(json,refresh?1:0);}
        [DllImport("MoeDesktop")] static extern void MMStudio(string json,int refresh);
        public void Studio(string json,bool refresh){if(Ready)MMStudio(json,refresh?1:0);}
        [DllImport("MoeDesktop")] static extern void MMCharacter(string json,int refresh);
        public void Character(string json,bool refresh){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Content("character",json,refresh?0:1);
#else
            if(Ready)MMCharacter(json,refresh?1:0);
#endif
        }
        [DllImport("MoeDesktop")] static extern void MMReminders(string json,int open);
        [DllImport("MoeDesktop")] static extern void MMNotice(string text,int alert);
        public void Reminders(string json,int open)
        { if(Ready)MMReminders(json,open); }
        public void Notice(string text,bool alert){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Notice(text,alert);
#else
            if(Ready)MMNotice(text,alert?1:0);
#endif
        }
        public bool Holding=>state[65]!=0;
        public Vector2 Contact=>new Vector2(state[66],state[67]);
        [DllImport("MoeDesktop")] static extern void MMStage(int mode);
        [DllImport("MoeDesktop")] static extern void MMStyle(string json,int theme,int large);
        [DllImport("MoeDesktop")] static extern int MMTuning(string json,int open);
        public void Style(string json,int theme,bool large){if(Ready)MMStyle(json,theme,large?1:0);}
        public bool Tuning(string json,bool open)=>Ready && MMTuning(json,open?1:0)!=0;
        public void Stage(int mode){if(Ready)MMStage(mode);}
        public float IdleSeconds=>state[68];
        [DllImport("MoeDesktop")] static extern void MMCheckTap(float x,float y);
        internal void CheckTap(float x,float y){if(Ready)MMCheckTap(x,y);}
        internal int InputFlags=>(int)state[69]&15;
        readonly float[] state=new float[71];
        public int CueBits=>(int)state[70];
        [DllImport("MoeDesktop")] static extern void MMMessage(string text,int speed);
        public void Message(string text,int speed){if(Ready)MMMessage(text,speed);}
        const int W=192,H=288;
        readonly byte[] alpha=new byte[W*H];
        RenderTexture mask;
        Material maskMaterial;
        bool fallbackMask;
        Action<AsyncGPUReadbackRequest> maskReady;
        bool pending;
        float nextRead,lastRead=-1;
        public bool Ready {get;private set;}
        public bool Hidden=>state[4]!=0;
        public bool Sitting=>state[3]!=0;
        public bool Dragging=>state[2]!=0;
        public Vector2 Cursor=>new Vector2(state[0],state[1]);
        public int Coverage {get;private set;}
        internal float SleepBias {get;private set;}
        internal bool FrameSleep;
        public string Diagnostics=>$"coverage={Coverage} pass={state[5]} opaque={state[6]} cursor={Cursor}";

        public bool StartWindow(int x,int y)
        {
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
            Ready=MMStart(x,y)==1;
            if(Ready)depth=new WindowDepth(GetComponent<Camera>());
#elif UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(!SystemInfo.supportsAsyncGPUReadback)return false;
            var window=new WindowsPet();
            if(window.Attach(x,y)){Win=window;return true;}
            window.Dispose();
#endif
            return Ready;
        }
        public void Menu(string json,Settings settings)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Configure(settings);Win?.MenuData(json);
#endif
            if(Ready) MMMenu(json,settings.pinned?1:0,settings.pass?1:0,(AvatarFeatures&Feature.Humanoid)!=0?settings.edge:0,settings.anchor);
        }
        public void Command(int id) {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(Win!=null && !Win.Command(id))Notice(Words.Translate(Words.Read("en"),"Unavailable"),false);
#else
            if(Ready)MMCommand(id);
#endif
        }
        public string Poll(IAvatarSession avatar,float elapsed,float duration,float speed,int index)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(Win!=null)return Win.Poll(state);
#endif
            if(!Ready)
            {
                if(Mouse.current!=null)
                {
                    var point=Mouse.current.position.ReadValue();
                    state[0]=point.x/Screen.width;state[1]=point.y/Screen.height;
                }
                return null;
            }
            // Anchor native interactions to the current avatar's head.
            float x=.5f,y=.5f;
            if(avatar!=null && avatar.TryAnchor("head",out var hx,out var hy) && float.IsFinite(hx) && float.IsFinite(hy)){
                x=hx;y=hy;
            }
            var message=MMPollHead(state,x,y,elapsed,duration,speed,index);
            if(lens && lens.enabled==Hidden)lens.enabled=!Hidden;
            return message==IntPtr.Zero?null:Marshal.PtrToStringUTF8(message);
        }
        // Disposable Player probes can export their own rendered pixels without sampling the desktop.
        internal string RoleCapture;
        void OnRenderImage(RenderTexture source,RenderTexture destination)
        {
            if(RoleCapture!=null){
                string path=RoleCapture;RoleCapture=null;
                var old=RenderTexture.active;
                var pixels=new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
                try{
                    RenderTexture.active=source;
                    pixels.ReadPixels(new Rect(0,0,source.width,source.height),0,0);
                    pixels.Apply();
                    System.IO.File.WriteAllBytes(path,pixels.EncodeToPNG());
                }finally{RenderTexture.active=old;Destroy(pixels);}
            }
            Present(source,destination);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Present(source);
#endif
            if(!Ready || Hidden || pending || Time.unscaledTime<lastRead+1f/30-.001f || !SystemInfo.supportsAsyncGPUReadback) return;
            bool near=Dragging || Holding || (Cursor.x>=-.12f && Cursor.x<=1.12f && Cursor.y>=-.12f && Cursor.y<=1.12f);
            if(!near && Time.unscaledTime<nextRead)return;
            lastRead=Time.unscaledTime;nextRead=lastRead+(near?1f/30:1f/6);
            if(!mask){
                maskReady??=OnMask;
                if(!fallbackMask && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)){
                    var shader=Resources.Load<Shader>("HitAlpha");
                    if(shader && shader.isSupported)maskMaterial=new Material(shader);
                }
                mask=new RenderTexture(W,H,0,maskMaterial?RenderTextureFormat.R8:RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                mask.Create();
            }
            if(maskMaterial)Graphics.Blit(source,mask,maskMaterial);
            else Graphics.Blit(source,mask);
            pending=true;
            AsyncGPUReadback.Request(mask,0,maskMaterial?TextureFormat.R8:TextureFormat.RGBA32,maskReady);
        }
        void OnMask(AsyncGPUReadbackRequest request)
        {
            pending=false;
            if(!this)return;
            if(request.hasError){
                if(maskMaterial){
                    fallbackMask=true;Destroy(maskMaterial);maskMaterial=null;
                    mask.Release();Destroy(mask);mask=null;
                }
                return;
            }
            if(maskMaterial)request.GetData<byte>().CopyTo(alpha);
            else{
                var pixels=request.GetData<Color32>();
                for(int i=0;i<alpha.Length;i++)alpha[i]=pixels[i].a;
            }
            int n=0;
            int left=W,right=-1;
            for(int i=0;i<alpha.Length;i++)if(alpha[i]>=26){
                n++;
                if(FrameSleep){int x=i%W;left=Math.Min(left,x);right=Math.Max(right,x);}
            }
            if(FrameSleep && right>left){
                // Reuse the existing silhouette. A little hysteresis avoids chasing individual hair tips.
                if(left<10 && right<W-14)SleepBias=Mathf.Max(-.075f,SleepBias-.02f);
                if(right>W-11 && left>13)SleepBias=Mathf.Min(.075f,SleepBias+.02f);
            }else SleepBias=0;
            Coverage=n;
            MMSetMask(alpha,alpha.Length);
        }
        void OnDestroy()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Dispose();Win=null;
#endif
            if(maskMaterial)Destroy(maskMaterial);
            if(finish)Destroy(finish);
            depth?.Dispose();
            Command(4);
            if(mask) {mask.Release();Destroy(mask);}
        }
    }
}
