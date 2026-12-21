using UnityEngine;
using UniVRM10;

namespace MoeMate.Vrm
{
    // Absolute targets on UniVRM's normalized rig. Never accumulate offsets on
    // last frame's rotations or write to the spring solver's individual joints.
    sealed class BodyMotion
    {
        readonly Transform hips,spine,chest,head;
        readonly LimbSolver[] restingArms;
        readonly Transform[] arm=new Transform[2],elbow=new Transform[2],hand=new Transform[2],
            thigh=new Transform[2],knee=new Transform[2],foot=new Transform[2];
        float stride,walk,turn,sleep,drag,lag,age,turnRate;
        float wave,fold,glance,stretch,hip,kick,breathPhase,seatBlend,proneBlend,windowTime;
        float curious,behind,shoulderRoll,nodPose;
        bool leaning;
        public float WindowTime=>windowTime;
        public float WindowLean=>Mathf.SmoothStep(0,1,proneBlend);
        // Keep the authored abdomen above the ledge; the native snap/follow contract stays unchanged.
        public Vector3 WindowAnchor=>Vector3.Lerp(hips.position,
            (chest?Vector3.Lerp(hips.position,chest.position,.45f):hips.position)-
                Vector3.up*(Vector3.Distance(hips.position,head.position)*.12f),WindowLean);
        public void WindowSpan(float headRadius,out float low,out float high)
        {
            float min=head.position.x-headRadius,max=head.position.x+headRadius;
            void Include(Transform bone,float margin=0)
            {
                if(!bone)return;
                min=Mathf.Min(min,bone.position.x-margin);max=Mathf.Max(max,bone.position.x+margin);
            }
            Include(hips);
            for(int i=0;i<2;i++)
            {
                Include(thigh[i]);Include(knee[i]);Include(foot[i],Mathf.Max(headRadius*.5f,Vector3.Distance(hips.position,head.position)*.18f));
                Include(arm[i]);Include(elbow[i]);Include(hand[i],headRadius*.15f);
            }
            low=min;high=max;
        }
        public float Sleep=>sleep;
        public float Drag=>drag;
        // Leave more transparent space for hair and cloth trailing a turn.
        public float HorizontalOffset=>-.105f*turn;
        public float Cheer { get;private set; }
        public BodyMotion(Vrm10RuntimeControlRig rig)
        {
            Transform Bone(HumanBodyBones id)=>rig.GetBoneTransform(id);
            hips=Bone(HumanBodyBones.Hips);
            head=Bone(HumanBodyBones.Head);
            spine=Bone(HumanBodyBones.Spine);
            chest=Bone(HumanBodyBones.Chest);
            restingArms=new[]{
                new LimbSolver(rig,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand),
                new LimbSolver(rig,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand)};
            for(int i=0;i<2;i++)
            {
                arm[i]=Bone(i==0?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm);
                elbow[i]=Bone(i==0?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm);
                hand[i]=Bone(i==0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
                thigh[i]=Bone(i==0?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                knee[i]=Bone(i==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
                foot[i]=Bone(i==0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
            }
        }
        static float Weight(in Motion m,int index)
        {
            float k=Mathf.SmoothStep(0,1,m.Mix);
            return (m.Previous==index?1-k:0)+(m.Variant==index?k:0);
        }
        static void Rotate(Transform bone,float x,float y,float z)
        {
            if(bone)bone.localRotation=Quaternion.Euler(x,y,z);
        }
        public float Apply(in AvatarFrame f)
        {
            var m=f.Motion;
            float dt=Mathf.Clamp(f.Delta,0,.1f);
            age+=dt;
            float targetWalk=m.State==Activity.Walk?1:0;
            walk=Mathf.MoveTowards(walk,targetWalk,dt*5);
            if(dt>0)turn=Mathf.SmoothDamp(turn,targetWalk*m.Direction,ref turnRate,.17f,5,dt);
            sleep=Mathf.MoveTowards(sleep,m.State==Activity.Sleep?1:0,dt*1.5f);
            drag=Mathf.MoveTowards(drag,f.Dragging?1:0,dt*8);
            lag=Mathf.Lerp(lag,-m.Lean,1-Mathf.Exp(-6*dt));
            float d=Mathf.SmoothStep(0,1,drag),s=Mathf.SmoothStep(0,1,sleep);
            float rest=Mathf.Max(0,1-d-s-walk);
            breathPhase+=dt*Mathf.Lerp(2.1f+.12f*Mathf.Sin(age*.61f),1.08f,s);
            float breath=Mathf.Sin(breathPhase), slow=Mathf.Sin(age*1.13f);
            // Behavior resets its clock when a walk ends. Keep the last foot phase during release.
            if(m.State==Activity.Walk)stride=m.Stride;
            float beat=Mathf.Sin(stride),lift=Mathf.Cos(stride);
            seatBlend=Mathf.MoveTowards(seatBlend,f.Sitting?1:0,dt*6);
            bool windowTarget=f.Sitting && f.WindowProne && !f.Dragging;
            if(windowTarget && !leaning)windowTime=0;
            if(windowTarget)windowTime+=dt;
            leaning=windowTarget;
            proneBlend=f.Dragging?0:Mathf.MoveTowards(proneBlend,windowTarget?1:0,dt*3);
            float seat=Mathf.SmoothStep(0,1,seatBlend)*(1-d);
            float stroll=beat*walk*(1-seat);
            float idle=rest*(1-seat);
            // Release a gesture over several frames even if input interrupts
            // the idle loop halfway through its crossfade.
            float release=1-Mathf.Exp(-14*dt);
            wave=Mathf.Lerp(wave,Weight(m,1)*idle,release);
            fold=Mathf.Lerp(fold,Weight(m,2)*rest,release);
            glance=Mathf.Lerp(glance,Weight(m,3)*idle,release);
            stretch=Mathf.Lerp(stretch,Weight(m,4)*idle,release);
            hip=Mathf.Lerp(hip,Weight(m,5)*idle,release);
            curious=Mathf.Lerp(curious,Weight(m,6)*idle,release);
            behind=Mathf.Lerp(behind,Weight(m,7)*idle,release);
            shoulderRoll=Mathf.Lerp(shoulderRoll,Weight(m,8)*idle,release);
            nodPose=Mathf.Lerp(nodPose,Weight(m,9)*idle,release);
            kick=Mathf.Lerp(kick,Weight(m,1)*seat,release);
            float style=f.Masculine?1:0;
            float greeting=f.Entrance && age<1.2f?Mathf.Pow(Mathf.Sin(age*Mathf.PI/1.2f),2)*idle:0;
            float tilt=(glance*9-hip*6+wave*4+curious*9)*(1-style*.5f);
            float settle=Mathf.Sin(age*1.6f)*shoulderRoll;
            float agree=(1+Mathf.Sin(age*2.4f))*.5f*nodPose;
            float hanging=Mathf.Clamp(m.Lean,-45,45);
            float attention=(1-.6f*f.Reaction.Yawn)*(1-s)*(1-.7f*walk)*(1-.6f*d);
            float nod=(.65f*breath+.35f*Mathf.Sin(age*.53f))*s;
            float shift=idle*Mathf.Sin(age*.87f)*1.8f+walk*lift*2.5f;
            Cheer=Mathf.Max(wave*.58f,fold*.32f);
            float roll=idle*slow*2+tilt*.45f+s*4;
            Rotate(hips, d*(m.Pitch*.5f-5),-turn*66+stroll*5,
                roll+hanging*.48f+shift);
            Rotate(spine, f.Speech.Nod*.24f+8*greeting+2*breath+walk*6+s*14+fold*4+curious*4-behind*3,
                -f.Spine*(f.Rig?.spine??15)*f.SpineWeight*attention+tilt*.65f-stroll*9,
                tilt*.45f+seat*slow*2+s*6-shift*.7f);
            float torsoFollow=f.SpineWeight*attention*(1-seat);
            Rotate(chest,-breath*1.4f-stretch*7+s*6+settle*2-f.GazeY*3*torsoFollow,
                glance*9-f.Spine*(f.Rig?.spine??15)*.22f*torsoFollow,slow*rest+settle*3);
            Rotate(head, f.Speech.Nod+12*greeting-f.GazeY*(f.Rig?.headPitch??30)*f.HeadWeight*attention+breath*1.7f+s*20+nod*3-d*9+agree*7-curious*4,
                -f.GazeX*(f.Rig?.headYaw??45)*f.HeadWeight*attention+glance*16+turn*13+s*9,
                f.Speech.Tilt+tilt+slow*3+seat*3+s*15+d*7-hanging*.16f);
            for(int i=0;i<2;i++)
            {
                float side=i==0?1:-1;
                float waving=i==0?wave:0;
                float akimbo=i==1?hip:0;
                float armDown=72-7*style*idle+breath*2-38*d-49*waving-21*fold-39*stretch-19*akimbo-11*s-8*seat;
                float curl=10+fold*101+s*104+akimbo*106+stretch*120;
                float fore=side*stroll;
                float pendulum=Mathf.Sin(stride-.24f)*side*walk;
                float loose=d*Mathf.Sin(age*3.2f+i)*4;
                Rotate(arm[i], -pendulum*24+loose-18*seat-21*s-8*fold+lag*.22f-behind*20+settle*4,
                    side*(5+fold*19+s*15+stretch*7+behind*12),
                    side*(armDown-behind*8+settle*3)+lag*.36f);
                Rotate(elbow[i],-walk*11-14*seat,
                    side*(curl-8*seat+behind*22),side*(-waving*(118+14*Mathf.Sin(5*age))+8*fold+16*s+22*akimbo));
                Rotate(hand[i],loose+pendulum*6,side*6,side*(waving*19*Mathf.Sin(6*age)-stretch*13));
                float raised=Mathf.Max(0,side*lift)*walk;
                float swing=seat*(.8f+.2f*slow)*Mathf.Sin(age*2.7f+i*1.8f+.22f*slow)*(4+kick*(11+3*breath));
                float trailing=Mathf.Clamp(lag,-35,35)*d;
                Rotate(thigh[i],-82*seat+fore*25-12*raised-7*d+side*d*6+hip*(i==0?-9:0),
                    side*(seat*3+idle*(2+style*5)),side*(-4*idle*style+2*d+walk*2)+trailing*.65f-roll-shift);
                Rotate(knee[i],78*seat+swing+36*raised+d*(16+side*7)+hip*(i==0?13:0),
                    0,trailing*.2f);
                Rotate(foot[i],-swing*.45f+d*16-fore*14-14*raised,side*3,0);
                if(behind>.001f){
                    float torso=Vector3.Distance(hips.position,head.position);
                    var resting=hips.position+hips.up*(torso*.12f)-hips.forward*(torso*.28f)+hips.right*(side*torso*.16f);
                    restingArms[i].Reach(resting,hips.right*(side*.25f)-hips.forward*.1f,behind);
                }
            }
            return idle*.006f*breath+walk*(.015f*lift*lift-.0075f)+s*.006f*nod;
        }
    }
}
