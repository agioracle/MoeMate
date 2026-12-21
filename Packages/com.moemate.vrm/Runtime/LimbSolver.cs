using UnityEngine;
using UniVRM10;

namespace MoeMate.Vrm
{
    // Analytic two-link solve on the normalized rig. Never stretch the bones.
    sealed class LimbSolver
    {
        readonly Transform upper,lower;
        public readonly Transform End;
        public float Length=>Ready?Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,End.position):0;
        // Spend depth only from the reach remaining after projecting onto the camera plane.
        public Vector3 WristGoal(Camera view,Vector3 pointer)
        {
            var start=upper.position;
            var plane=Vector3.ProjectOnPlane(pointer-start,view.transform.forward);
            float length=Length;
            float radius=length*.995f;
            float depth=Mathf.Sqrt(Mathf.Max(0,radius*radius-plane.sqrMagnitude));
            return start+Vector3.ClampMagnitude(plane,radius)-view.transform.forward*Mathf.Min(length*.42f,depth);
        }
        public bool Ready=>upper && lower && End;
        public LimbSolver(Vrm10RuntimeControlRig rig,HumanBodyBones a,HumanBodyBones b,HumanBodyBones c)
        {
            upper=rig.GetBoneTransform(a);
            lower=rig.GetBoneTransform(b);
            End=rig.GetBoneTransform(c);
        }
        public void Reach(Vector3 goal,Vector3 pole,float blend)
        {
            if(!Ready || blend<=0)return;
            var start=upper.position;
            float a=Vector3.Distance(start,lower.position),b=Vector3.Distance(lower.position,End.position);
            var axis=goal-start;
            if(a<.001f || b<.001f || axis.sqrMagnitude<1e-8f)return;
            float distance=Mathf.Clamp(axis.magnitude,Mathf.Abs(a-b)+.0001f,a+b-.0001f);
            axis.Normalize();
            var perpendicular=Vector3.ProjectOnPlane(pole,axis);
            if(perpendicular.sqrMagnitude<1e-6f)return;
            float along=(a*a+distance*distance-b*b)/(2*distance);
            var joint=start+along*axis+perpendicular.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var rotation=End.rotation;
            var oldUpper=upper.rotation;
            var oldLower=lower.localRotation;
            upper.rotation=Quaternion.FromToRotation(lower.position-start,joint-start)*oldUpper;
            lower.rotation=Quaternion.FromToRotation(End.position-lower.position,start+axis*distance-joint)*lower.rotation;
            upper.rotation=Quaternion.Slerp(oldUpper,upper.rotation,blend);
            lower.localRotation=Quaternion.Slerp(oldLower,lower.localRotation,blend);
            End.rotation=rotation;
        }
    }

    sealed class RigContact
    {
        readonly LimbSolver[] legs,arms;
        readonly Transform head,hips,spine,armL,armR,foreL,foreR;
        readonly Camera camera;
        readonly float floor;
        float handMix,plantAge,reach;
        int toyArm=-1;
        Vector3 toyTarget;
        Vector3 target,anchor;
        int support=-1,hand=-1;
        bool pressed,pat,shoulder;
        string hoverRegion;
        float stroke,tilt;
        public float Comfort {get;private set;}
        public int Support=>support;
        public float Before {get;private set;}
        public float After {get;private set;}
        public string Touch=>pat?"head":shoulder?"shoulder":hand==0?"left":hand==1?"right":"none";
        public bool HasHands=>arms[0].Ready && arms[1].Ready;
        // Screen-space radii follow the imported model's current scale, including chibi.
        public string Probe(float x,float y)
        {
            if(!float.IsFinite(x+y) || x<0 || x>1 || y<0 || y>1)return null;
            float unit=2*camera.orthographicSize/Mathf.Max(1,camera.pixelHeight);
            float scale=Mathf.Abs(head.lossyScale.x);
            float Distance(Transform bone,Vector3 offset){
                var p=camera.WorldToViewportPoint(bone.position+offset);
                return Vector2.Distance(new Vector2((p.x-x)*camera.aspect,p.y-y),Vector2.zero)*2*camera.orthographicSize;
            }
            float best=float.PositiveInfinity;string region=null;
            for(int i=0;i<2;i++){
                if(!arms[i].Ready)continue;
                float gap=Distance(arms[i].End,Vector3.zero);
                float radius=hand==i?Mathf.Clamp(arms[i].Length*.35f,50*unit,85*unit):Mathf.Clamp(arms[i].Length*.21f,25*unit,50*unit);
                if(gap<radius && gap<best){best=gap;region=i==0?"left":"right";}
            }
            if(region!=null)return region;
            return Distance(head,Vector3.up*(.08f*scale))<Mathf.Clamp(.19f*scale,22*unit,90*unit)?"head":null;
        }
        public RigContact(Vrm10RuntimeControlRig rig,Camera camera)
        {
            this.camera=camera;
            spine=rig.GetBoneTransform(HumanBodyBones.Spine);
            foreL=rig.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            foreR=rig.GetBoneTransform(HumanBodyBones.RightLowerArm);
            armL=rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armR=rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            head=rig.GetBoneTransform(HumanBodyBones.Head);
            hips=rig.GetBoneTransform(HumanBodyBones.Hips);
            arms=new[]{
                new LimbSolver(rig,HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand),
                new LimbSolver(rig,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand)};
            legs=new[]{
                new LimbSolver(rig,HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot),
                new LimbSolver(rig,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot)};
            if(legs[0].Ready && legs[1].Ready)
                floor=Mathf.Min(legs[0].End.position.y,legs[1].End.position.y);
        }

        public float CyclePixels(float ratio)
        {
            if(!legs[0].Ready || !legs[1].Ready || camera.pixelHeight<=0)return 260;
            float leg=(legs[0].Length+legs[1].Length)*.5f*ratio;
            // Two arcs of +/-25 degrees, projected through the 66 degree walk turn.
            return Mathf.Clamp(leg*1.545f*camera.pixelHeight/(2*camera.orthographicSize),110,520);
        }
        public void Ground(in AvatarFrame f,Transform root)
        {
            Before=After=0;
            if(f.Rig?.ground==false || f.Motion.State!=Activity.Walk || !legs[0].Ready || !legs[1].Ready)
            {
                support=-1;return;
            }
            float unit=2*camera.orthographicSize/Mathf.Max(1,camera.pixelHeight);
            float level=root.TransformPoint(Vector3.up*floor).y;
            float span=Mathf.Clamp((legs[0].Length+legs[1].Length)/1.3f,.45f,1.6f);
            float diff=legs[0].End.position.y-legs[1].End.position.y;
            int next=support<0?(diff>0?1:0):diff>.018f*span?1:diff<-.018f*span?0:support;
            var foot=legs[next].End;
            if(next!=support)
            {
                support=next;plantAge=0;
                anchor=foot.position;
                anchor.y=level;
            }
            else anchor-=camera.transform.right*(f.WindowPixels*unit);
            // Limit corrections on non-cyclic clips and on a dynamic turn.
            anchor.x=foot.position.x+Mathf.Clamp(anchor.x-foot.position.x,-.16f*span,.16f*span);
            anchor.z=foot.position.z;
            float mix=Mathf.SmoothStep(0,1,f.Motion.Age/.25f);
            Before=Vector3.Distance(foot.position,anchor)/unit;
            root.position+=Vector3.up*(Mathf.Clamp(anchor.y-foot.position.y,-.075f*span,.075f*span)*mix);
            legs[next].Reach(anchor,hips.forward,mix);
            // Level the supporting ankle after heel strike, preserve heading and toe-off.
            plantAge+=Mathf.Clamp(f.Delta,0,.1f);
            float levelWeight=mix*Mathf.SmoothStep(0,1,plantAge/.095f)*
                Mathf.SmoothStep(0,1,(legs[1-next].End.position.y-foot.position.y+.02f)/.06f);
            var flat=Quaternion.FromToRotation(foot.up,Vector3.up)*foot.rotation;
            foot.rotation=Quaternion.Slerp(foot.rotation,flat,levelWeight*.88f);
            After=Vector3.Distance(foot.position,anchor)/unit;
        }
        public void Interact(in AvatarFrame f)
        {
            float dt=Mathf.Clamp(f.Delta,0,.1f);
            bool hover=!f.Touching && f.HoverRegion!=null;
            // Menus can freeze animation time. Releasing input must not wait for
            // the animation clock, or a hovered wrist remains latched indefinitely.
            if(dt<=0 && hoverRegion!=null && !hover && !f.Touching){
                hand=-1;handMix=Comfort=stroke=tilt=0;pat=shoulder=false;
            }
            bool supporting=f.Sitting && f.WindowProne;
            bool down=(f.Touching || hover) && !f.Dragging && !(hover && supporting) && (f.Motion.State==Activity.Idle || f.Sitting);
            Vector3 Pointer(float x,float y,float z)=>camera.ViewportToWorldPoint(new Vector3(x,y,camera.WorldToViewportPoint(new Vector3(0,0,z)).z));
            if(down && (!pressed || hoverRegion!=(hover?f.HoverRegion:null)))
            {
                hand=-1;pat=shoulder=false;
                handMix=0;
                float gap=float.PositiveInfinity;
                float unit=2*camera.orthographicSize/Mathf.Max(1,camera.pixelHeight);
                for(int i=0;i<2;i++)
                {
                    if(f.Rig?.hands==false || !arms[i].Ready)continue;
                    if(hover && f.HoverRegion!=(i==0?"left":"right"))continue;
                    var pos=arms[i].End.position;
                    float d=Vector3.Distance(pos,Pointer(hover?f.CursorX:f.ContactX,hover?f.CursorY:f.ContactY,pos.z));
                    float radius=Mathf.Clamp(arms[i].Length*.21f,25*unit,50*unit);
                    if(d<radius && d<gap){hand=i;gap=d;target=pos;}
                }
                pat=hand<0 && (hover?f.HoverRegion=="head":Probe(f.ContactX,f.ContactY)=="head");
                if(hand<0 && !pat && !hover)
                {
                    var chest=Vector3.Lerp(hips.position,head.position,.76f);
                    shoulder=Vector3.Distance(Pointer(f.ContactX,f.ContactY,chest.z),chest)<.19f;
                }
            }
            pressed=down;
            hoverRegion=hover?f.HoverRegion:null;
            if(!down)pat=shoulder=false;
            float side=Mathf.Clamp((f.CursorX-f.ContactX)*5,-1,1);
            stroke=Mathf.Lerp(stroke,pat?side:0,1-Mathf.Exp(-10*dt));
            tilt=Mathf.MoveTowards(tilt,shoulder?(f.ContactX>.5f?1:-1):0,dt*4);
            if(f.Dragging || (supporting && !f.Touching) || f.Motion.State==Activity.Sleep || f.Motion.State==Activity.Walk || f.Motion.State==Activity.Dance)
            {
                hand=-1;handMix=Comfort=0;
            }
            Comfort=Mathf.MoveTowards(Comfort,pat?1:0,dt*(pat?4:2));
            var r=f.Reaction;
            head.localRotation*=Quaternion.Euler(12*r.Bashful-10*r.Yawn+5*r.Chew-6*r.Stretch+4*tilt,12*r.Scan+6*tilt+13*r.Bashful,9*stroke+7*tilt);
            if(spine)spine.localRotation*=Quaternion.Euler(-7*r.Stretch+r.Fatigue*2+3*r.Yawn,0,3*tilt);
            if(r.Stretch>0)
            {
                armL.localRotation=Quaternion.Slerp(armL.localRotation,Quaternion.Euler(-25,5,44),r.Stretch);
                armR.localRotation=Quaternion.Slerp(armR.localRotation,Quaternion.Euler(-25,-5,-44),r.Stretch);
                if(foreL)foreL.localRotation=Quaternion.Slerp(foreL.localRotation,Quaternion.Euler(-14,96,0),r.Stretch);
                if(foreR)foreR.localRotation=Quaternion.Slerp(foreR.localRotation,Quaternion.Euler(-14,-96,0),r.Stretch);
            }
            if(Comfort>0)
                head.localRotation*=Quaternion.Euler(Comfort*(9+3*Mathf.Sin(5*f.Seconds)),0,Comfort*6);
            // Keep the same arm through the flight, even when the toy crosses the midline.
            bool play=r.Reaching && !down && hand<0 && (f.Motion.State==Activity.Idle || f.Sitting);
            if(play)
            {
                var point=Pointer(r.ToyX,r.ToyY,hips.position.z+.23f);
                if(toyArm<0)
                {
                    toyArm=Vector3.SqrMagnitude(armL.position-point)<Vector3.SqrMagnitude(armR.position-point)?0:1;
                    toyTarget=point;
                }
                toyTarget=Vector3.Lerp(toyTarget,point,1-Mathf.Exp(-18*dt));
            }
            reach=Mathf.MoveTowards(reach,play?.88f:0,dt*(play?4:3));
            if(reach<=0 || down || f.Dragging || !(f.Motion.State==Activity.Idle || f.Sitting))
            {
                toyArm=-1;reach=0;
            }
            if(toyArm>=0)
                arms[toyArm].Reach(toyTarget,new Vector3(toyArm==0?-.25f:.25f,-.4f,-.1f),reach);
            if(hand<0)return;
            handMix=Mathf.MoveTowards(handMix,down?1:0,dt/(down?.2f:.4f));
            if(handMix<=0 && !down){hand=-1;return;}
            if(down)
            {
                var desired=arms[hand].WristGoal(camera,Pointer(f.CursorX,f.CursorY,hips.position.z));
                target=Vector3.Lerp(target,hips.position+Vector3.ClampMagnitude(desired-hips.position,1.75f),1-Mathf.Exp(-10*dt));
            }
            arms[hand].Reach(target,new Vector3(hand==0?-.25f:.25f,-.05f,-.1f),Mathf.SmoothStep(0,1,handMix));
        }
    }
}
