using System;

namespace MoeMate
{
    [Flags]
    public enum InteractionFeature { None=0, HeadPat=1, Hands=2, Proportions=4, HeadGaze=8, EyeGaze=16, TorsoGaze=32 }

    public sealed class HoverOptions
    {
        public bool head,hands;
        public float delay=.7f,duration=4,cooldown=2;
        public void Normalize(){
            delay=float.IsFinite(delay)?Math.Clamp(delay,.3f,3):.7f;
            duration=float.IsFinite(duration)?Math.Clamp(duration,1,8):4;
            cooldown=float.IsFinite(cooldown)?Math.Clamp(cooldown,.5f,10):2;
        }
    }

    // The adapter supplies semantic regions. No mouse API, rig or rendering dependency.
    // An expired interaction must leave its region before it can start again.
    public sealed class HoverResponse
    {
        string candidate;
        float dwell,age,cooldown;
        bool spent;
        public string Active {get;private set;}
        public bool Entered {get;private set;}
        public void Reset(){candidate=Active=null;dwell=age=cooldown=0;spent=Entered=false;}
        public string Update(float delta,string region,HoverOptions options,bool allowed)
        {
            Entered=false;
            float dt=float.IsFinite(delta)?Math.Clamp(delta,0,.1f):0;
            cooldown=Math.Max(0,cooldown-dt);
            if(!allowed || options==null){
                if(Active!=null)cooldown=options?.cooldown??2;
                Active=candidate=null;dwell=age=0;spent=false;return null;
            }
            bool enabled=region=="head"?options.head:(region=="left" || region=="right") && options.hands;
            if(!enabled)region=null;
            if(region!=candidate){
                if(Active!=null)cooldown=options.cooldown;
                candidate=region;Active=null;dwell=age=0;spent=false;
            }
            if(region==null || spent)return Active;
            if(Active!=null){
                age+=dt;
                if(age>=options.duration){Active=null;spent=true;cooldown=options.cooldown;}
            }else if(cooldown<=0){
                dwell+=dt;
                if(dwell>=options.delay){Active=region;Entered=true;age=0;}
            }
            return Active;
        }
    }
}
