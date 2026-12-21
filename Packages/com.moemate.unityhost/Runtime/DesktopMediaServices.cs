namespace MoeMate.UnityHost {
    // Flags: bit 0 system audio, bit 1 screen colour. Read returns 0/off,
    // 1/starting, 2/ready, negative/unavailable. Caller owns the metrics buffer.
    public interface IDesktopAudio {
        int SupportedFlags{get;}
        bool AudioAllowed{get;}
        void Start(int flags,bool restart=false);
        int Read(float[] metrics,bool checkDevice,float threshold);
    }
    public interface IDesktopFiles { bool Choose(string action); }
    public interface IDesktopContentPanels {
        bool Ready{get;}
        void Chat(string json,int mode);
        void Review(string json);
        void Illustration(byte[] png,int length);
        void LivePortrait(byte[] pixels,int side);
        int Speech(float progress,float energy,int start,int length);
        void Catalog(string token,string reply,string error);
    }
}
