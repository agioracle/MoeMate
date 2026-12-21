using System;
namespace MoeMate
{
    public sealed class LightOptions
    {
        public bool bloom,ao,daylight;
        public int samples=1;
        public float hue,saturation,intensity=.78f;
        public void Normalize()
        {
            if(samples!=2 && samples!=4 && samples!=8)samples=1;
            hue=float.IsFinite(hue)?Math.Clamp(hue,0,1):0;
            saturation=float.IsFinite(saturation)?Math.Clamp(saturation,0,1):0;
            intensity=float.IsFinite(intensity)?Math.Clamp(intensity,0,2):.78f;
        }
        public void Preset(int n)
        {
            samples=n==2?8:n==1?4:1;
            ao=n==2;bloom=n>0;
        }
        public static float Sun(double hour)=>(float)(.5+.5*Math.Cos((hour-13)*Math.PI/12));
    }
}
