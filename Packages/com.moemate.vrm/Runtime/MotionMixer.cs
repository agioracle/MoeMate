using System;
using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

namespace MoeMate.Vrm
{
    public interface IMotionBank : IAvatarMotionBank {}

    // Retain the last displayed pose across interruptions, including a mid-fade switch.
    sealed class MotionMixer : IMotionBank
    {
        readonly Dictionary<Activity,List<VrmaClip>> bank=new();
        readonly Transform[] bones=new Transform[(int)HumanBodyBones.LastBone];
        readonly Quaternion[] rest,from;
        readonly float[] faceStart,face;
        readonly ExpressionKey[] keys;
        readonly Transform hips;
        readonly Vector3 origin;
        readonly float rigHeight;
        float height,heightStart,elapsed,fade,age;
        Vector2 eyes,eyesStart;
        float eyesWeight,eyesWeightStart;
        VrmaClip current;
        bool loop;
        public MotionMixer(Vrm10RuntimeControlRig rig,ExpressionKey[] keys)
        {
            this.keys=keys;
            faceStart=new float[keys.Length];
            face=new float[keys.Length];
            rest=new Quaternion[bones.Length];
            from=new Quaternion[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                var b=bones[i]=rig.GetBoneTransform((HumanBodyBones)i);
                if(b)rest[i]=b.localRotation;
            }
            hips=bones[(int)HumanBodyBones.Hips];
            origin=hips.localPosition;
            rigHeight=hips.position.y;
        }
        public void Bind(Activity group,List<VrmaClip> clips)=>bank[group]=clips;
        public Support Play(string group,int index,bool repeat,float seconds)
        {
            if(!Enum.TryParse(group,true,out Activity state) || !bank.TryGetValue(state,out var list) ||
                index<0 || index>=list.Count)return Support.Missing;
            Switch(list[index],repeat,seconds);
            return Support.Applied;
        }
        public void Stop(float seconds)
        {
            if(current!=null)Switch(null,false,seconds);
        }
        void Switch(VrmaClip clip,bool repeat,float seconds)
        {
            for(int i=0;i<bones.Length;i++)if(bones[i])from[i]=bones[i].localRotation;
            Array.Copy(face,faceStart,face.Length);
            heightStart=height;
            eyesStart=eyes;
            eyesWeightStart=eyesWeight;
            current=clip;
            loop=repeat;
            fade=Mathf.Clamp(seconds,0,5);
            elapsed=age=0;
        }
        public float SampleTime {get;private set;}
        public bool HasBodyTrack=>current!=null && current.Bones.Count!=0;
        bool active;
        public void ResetPose()
        {
            if(!active)return;
            for(int i=0;i<bones.Length;i++)if(bones[i])bones[i].localRotation=rest[i];
            hips.localPosition=origin;
        }
        // Fold a missing intermediate joint into the next available bone.
        Quaternion ParentDelta(VrmaClip clip,HumanBodyBones joint,float t)
        {
            if(bones[(int)joint] || !clip.Bones.TryGetValue(joint,out var track))return Quaternion.identity;
            return track.Sample(t);
        }
        // The dedicated window animation owns body rotations only; retain facial/mouth playback.
        public void SampleWindowPose(VrmaClip clip,float seconds,float blend)
        {
            if(blend<=0)return;
            // Reset all authored joints (including fingers) before the next frame,
            // so leaving the window cannot retain this animation's curled hands.
            active=true;
            const float holdStart=1.3f;
            float t=seconds<holdStart?seconds:holdStart+Mathf.Repeat(seconds-holdStart,clip.Duration-holdStart);
            for(int i=0;i<bones.Length;i++)
            {
                var bone=bones[i];
                if(!bone)continue;
                bool keyed=clip.Bones.TryGetValue((HumanBodyBones)i,out var track);
                bool supportJoint=(HumanBodyBones)i==HumanBodyBones.LeftShoulder ||
                    (HumanBodyBones)i==HumanBodyBones.RightShoulder || (HumanBodyBones)i==HumanBodyBones.UpperChest;
                if(!keyed && !supportJoint)continue;
                var target=keyed?track.Sample(t):rest[i];
                // Match the regular mixer's folding for models without optional torso joints.
                if((HumanBodyBones)i==HumanBodyBones.Head)
                    target=ParentDelta(clip,HumanBodyBones.Neck,t)*target;
                if((HumanBodyBones)i==HumanBodyBones.Spine && !bones[(int)HumanBodyBones.Chest])
                    target*=ParentDelta(clip,HumanBodyBones.Chest,t)*ParentDelta(clip,HumanBodyBones.UpperChest,t);
                if((HumanBodyBones)i==HumanBodyBones.Chest)
                    target*=ParentDelta(clip,HumanBodyBones.UpperChest,t);
                bone.localRotation=Quaternion.Slerp(bone.localRotation,target,blend);
            }
        }
        static bool Lower(HumanBodyBones id)=>id==HumanBodyBones.Hips ||
            id==HumanBodyBones.LeftUpperLeg || id==HumanBodyBones.RightUpperLeg ||
            id==HumanBodyBones.LeftLowerLeg || id==HumanBodyBones.RightLowerLeg ||
            id==HumanBodyBones.LeftFoot || id==HumanBodyBones.RightFoot ||
            id==HumanBodyBones.LeftToes || id==HumanBodyBones.RightToes;
        public void Sample(in AvatarFrame frame)
        {
            if(!active && current==null)return;
            float dt=Mathf.Clamp(frame.Delta,0,.1f);
            elapsed+=dt;
            float speed=frame.PlaybackSpeed>0?frame.PlaybackSpeed:1;
            if(frame.DanceClip)age=frame.ClipTime;
            else if(!frame.Touching)age+=dt*speed;
            float k=fade>0?Mathf.SmoothStep(0,1,elapsed/fade):1;
            var clip=current;
            bool lower=frame.Layer==MotionLayer.Full || frame.Layer==MotionLayer.Lower;
            bool upper=frame.Layer==MotionLayer.Full || frame.Layer==MotionLayer.Upper;
            float t=age;
            if(clip!=null && loop && clip.Duration>0)
                t=frame.Motion.State==Activity.Walk?Mathf.Repeat(frame.Motion.Stride*speed/(2*Mathf.PI),1)*clip.Duration:
                    Mathf.Repeat(age,clip.Duration);
            SampleTime=t;
            for(int i=0;i<bones.Length;i++)
            {
                var bone=bones[i];
                if(!bone)continue;
                var target=bone.localRotation;
                bool allowed=Lower((HumanBodyBones)i)?lower:upper;
                if(allowed && clip!=null && clip.Bones.TryGetValue((HumanBodyBones)i,out var track))
                {
                    var q=track.Sample(t);
                    // Retain desktop heading and the drag spring on top of hip keys.
                    target=bone==hips && (frame.Dragging || frame.Motion.State==Activity.Walk)?target*q:q;
                }
                if(allowed && clip!=null)
                {
                    switch((HumanBodyBones)i)
                    {
                        case HumanBodyBones.Head: target=ParentDelta(clip,HumanBodyBones.Neck,t)*target;break;
                        case HumanBodyBones.LeftUpperArm: target=ParentDelta(clip,HumanBodyBones.LeftShoulder,t)*target;break;
                        case HumanBodyBones.RightUpperArm: target=ParentDelta(clip,HumanBodyBones.RightShoulder,t)*target;break;
                        case HumanBodyBones.Spine:
                            if(!bones[(int)HumanBodyBones.Chest])
                                target=target*ParentDelta(clip,HumanBodyBones.Chest,t)*ParentDelta(clip,HumanBodyBones.UpperChest,t);
                            break;
                        case HumanBodyBones.Chest: target*=ParentDelta(clip,HumanBodyBones.UpperChest,t);break;
                    }
                }
                bone.localRotation=k<1?Quaternion.Slerp(from[i],target,k):target;
            }
            float ratio=clip!=null && clip.SourceHeight>0 && rigHeight>0?Mathf.Clamp(rigHeight/clip.SourceHeight,.25f,4):1;
            height=Mathf.Lerp(heightStart,frame.Sitting || !lower?0:(clip?.Height?.Scalar(t)??0)*ratio,k);
            hips.localPosition=origin+Vector3.up*height;
            var facial=frame.Layer==MotionLayer.Lower?null:clip;
            for(int i=0;i<face.Length;i++)
                face[i]=Mathf.Lerp(faceStart[i],facial!=null && facial.Faces.TryGetValue(keys[i].Name,out var f)?f.Scalar(t):0,k);
            var angles=facial?.Eyes?.Sample(t).eulerAngles??Vector3.zero;
            eyes=Vector2.Lerp(eyesStart,new Vector2(Mathf.DeltaAngle(0,angles.y),-Mathf.DeltaAngle(0,angles.x)),k);
            eyesWeight=Mathf.Lerp(eyesWeightStart,facial?.Eyes==null?0:1,k);
            active=clip!=null || k<1;
            if(clip!=null && !loop && age>=clip.Duration)Stop(.2f);
        }
        public float Face(int i)=>face[i];
        public Vector2 Gaze(Vector2 fallback)=>fallback*(1-eyesWeight)+eyes;
    }
}
