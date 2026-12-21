using System;
using System.Runtime.InteropServices;
namespace MoeMate.Desktop {
    public sealed partial class MacHost:UnityHost.IDesktopFiles,UnityHost.IDesktopAudio,UnityHost.IDesktopContentPanels {
        [DllImport("MoeDesktop")] static extern void MMPick(string action);
        [DllImport("MoeDesktop")] static extern int MMAudioAllowed();
        [DllImport("MoeDesktop")] static extern void MMSenseStart(int flags);
        [DllImport("MoeDesktop")] static extern int MMSenseRead([Out]float[] metrics,int check);
        [DllImport("MoeDesktop")] static extern void MMChat(string json,int mode);
        [DllImport("MoeDesktop")] static extern void MMModelReview(string json);
        [DllImport("MoeDesktop")] static extern void MMIllustration(byte[] png,int length);
        [DllImport("MoeDesktop")] static extern void MMLivePortrait(byte[] pixels,int side);
        [DllImport("MoeDesktop")] static extern int MMStageSpeech(float progress,float energy,int start,int length);
        [DllImport("MoeDesktop")] static extern void MMCatalogReply(string token,string reply,string error);
        public bool Choose(string action){
            if(!DesktopFileRequest.TryCreate(action,out _))return false;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return Win?.Choose(action)??false;
#else
            if(!Ready)return false;MMPick(action);return true;
#endif
        }
        public bool AudioAllowed {
            get {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                return Win?.AudioAllowed??false;
#else
                return Ready && MMAudioAllowed()!=0;
#endif
            }
        }
        public int SupportedFlags {
            get {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                return Win!=null?1:0;
#else
                return Ready?3:0;
#endif
            }
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        int captureFlags;
#endif
        void UnityHost.IDesktopAudio.Start(int flags,bool restart){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            captureFlags=flags;Win?.Audio.Start((flags&1)!=0 && Win.AudioAllowed);
#else
            if(Ready)MMSenseStart((flags&(SupportedFlags|4))|(restart?8:0));
#endif
        }
        int UnityHost.IDesktopAudio.Read(float[] metrics,bool checkDevice,float threshold){
            if(metrics==null || metrics.Length<10)throw new ArgumentException("Ten metrics required");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if(Win==null)return 0;
            if(checkDevice && (captureFlags&1)!=0 && Win.Audio.Enabled!=Win.AudioAllowed)Win.Audio.Start(Win.AudioAllowed);
            return Win.Audio.Read(metrics,threshold,checkDevice);
#else
            return Ready?MMSenseRead(metrics,checkDevice?1:0):0;
#endif
        }
        bool UnityHost.IDesktopContentPanels.Ready=>NativeWindow;
        public void Chat(string json,int mode){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Content("chat",json,mode);
#else
            if(Ready)MMChat(json,mode);
#endif
        }
        public void Review(string json){
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Win?.Content("review",json,1);
#else
            if(Ready)MMModelReview(json);
#endif
        }
        public void Illustration(byte[] png,int length){if(Ready)MMIllustration(png,length);}
        public void LivePortrait(byte[] pixels,int side){if(Ready)MMLivePortrait(pixels,side);}
        public int Speech(float progress,float energy,int start,int length)=>Ready?MMStageSpeech(progress,energy,start,length):0;
        public void Catalog(string token,string reply,string error){if(Ready)MMCatalogReply(token,reply,error);}
    }
}
