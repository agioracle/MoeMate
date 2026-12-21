using UnityEngine;
using UniVRM10;

namespace MoeMate.Vrm
{
    // Normalized humanoid bones. Six arm patterns, four sets of steps.
    sealed class DanceRig
    {
        readonly Transform[] joints;
        readonly Quaternion[] a,b;
        public DanceRig(Vrm10RuntimeControlRig rig)
        {
            var ids=new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,
                HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot};
            joints=System.Array.ConvertAll(ids,rig.GetBoneTransform);
            a=new Quaternion[ids.Length];b=new Quaternion[ids.Length];
        }
        static void Sample(Quaternion[] q,int slot,float beat)
        {
            int step=slot/6,pattern=slot%6;
            float p=Mathf.PI*beat,swing=Mathf.Sin(p),shift=Mathf.Sin(p*.5f);
            float dip=.5f-.5f*Mathf.Cos(p*2),cross=Mathf.Cos(p);
            float roll=(step==1?shift:swing)*(step==2?9:5);
            q[0]=Quaternion.Euler(2+dip*3,(step==3?25:10)*shift,roll);
            q[1]=Quaternion.Euler(-3+dip*5,-12*shift,-roll*.7f);
            q[2]=Quaternion.Euler(4*dip,-7*shift,4*cross);
            for(int i=0;i<2;i++)
            {
                int j=3+5*i;
                float side=i==0?1:-1;
                float up=(1+side*swing)*.5f;
                float raise=0,curl=0,front=0;
                switch(pattern){
                    case 0:raise=up*70;curl=50;front=-12;break;
                    case 1:raise=36+22*cross;curl=100;front=-23;break;
                    case 2:raise=15+45*dip;curl=32+50*up;front=-35*up;break;
                    case 3:raise=side>0?88+15*cross:16;curl=side>0?48:90;front=12*shift;break;
                    case 4:raise=50+30*side*shift;curl=70-40*cross;front=-25;break;
                    case 5:raise=22+62*up;curl=95-60*up;front=-18*side*cross;break;
                }
                q[j]=Quaternion.Euler(front,side*10,side*(73-raise));
                q[j+1]=Quaternion.Euler(-6,side*curl,-side*raise*.46f);
                float lift=Mathf.Max(0,side*(step==1?shift:cross));
                float knee=(step==2?26:12)*dip+(step==0?22:step==3?32:9)*lift;
                q[j+2]=Quaternion.Euler(-knee*.6f,side*6,-roll-side*(step==1?12*lift:2));
                q[j+3]=Quaternion.Euler(knee,0,0);
                q[j+4]=Quaternion.Euler(-knee*.4f,side*4,0);
            }
        }
        public float Apply(in DancePose pose)
        {
            if(pose.blend<=0)return 0;
            Sample(a,pose.previous,pose.phase);Sample(b,pose.slot,pose.phase);
            float mix=Mathf.SmoothStep(0,1,pose.mix),weight=Mathf.SmoothStep(0,1,pose.blend);
            for(int i=0;i<joints.Length;i++)
                if(joints[i])joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,Quaternion.Slerp(a[i],b[i],mix),weight);
            return -.018f*weight*Mathf.Pow(Mathf.Sin(Mathf.PI*pose.phase),2);
        }
    }
}
