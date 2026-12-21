using System;
using System.Linq;
using System.Collections.Generic;

namespace MoeMate
{
    public sealed class RigResponse
    {
        public static readonly string[] Roles={"Happy","Sad","Surprised","Relaxed"};
        public int headYaw=45,headPitch=30,eyes=12,spine=15;
        public bool ground=true,hands=true;
        public Dictionary<string,string> face=new();
        public void Normalize(){
            headYaw=Math.Clamp(headYaw,0,90);
            headPitch=Math.Clamp(headPitch,0,90);
            eyes=Math.Clamp(eyes,0,45);
            spine=Math.Clamp(spine,0,45);
            face??=new();
            foreach(string k in face.Keys.ToArray())
                if(!Roles.Contains(k) || string.IsNullOrWhiteSpace(face[k]) || face[k].Length>256)face.Remove(k);
        }
    }

    // Three successive responses. Integrate the same continuous filters at low and high frame rates.
    public sealed class LookResponse
    {
        public float EyeX {get;private set;}
        public float EyeY {get;private set;}
        public float HeadX {get;private set;}
        public float HeadY {get;private set;}
        public float Spine {get;private set;}
        float torso,weight=1;
        public void Update(float delta,float x,float y,float spine,bool follow){
            float left=Math.Clamp(delta,0,.1f);
            x=Math.Clamp(x,-1,1);y=Math.Clamp(y,-1,1);
            while(left>0){
                float dt=Math.Min(left,1f/120);
                float k=1-MathF.Exp(-10*dt);
                EyeX+=(x-EyeX)*k;EyeY+=(y-EyeY)*k;
                HeadX+=(EyeX-HeadX)*k;HeadY+=(EyeY-HeadY)*k;
                float target=Math.Clamp(spine+HeadX-x,-1,1);
                torso+=(target-torso)*(1-MathF.Exp(-25*dt));
                weight=Math.Clamp(weight+(follow?5:-5)*dt,0,1);
                left-=dt;
            }
            Spine=torso*weight;
        }
    }
}
