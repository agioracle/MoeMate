using System;
using System.Linq;
using UniVRM10;
using UnityEngine;

namespace MoeMate.Vrm
{
    public interface IStepScale : IAvatarStepScale {}
    public interface IDanceTime : IAvatarDanceTime {}
    public interface IContactStats : IAvatarContactStats {}
    public interface ISeatDepth : IAvatarSeatDepth {}
    public interface IMouthProbe : IAvatarMouthProbe {}
    sealed partial class VrmSession : IWearable, IMouthProbe, IAvatarSession, ISeatDepth, IMotionBank, IContactStats, IDanceTime, IStepScale
    {
        readonly Vrm10Instance instance;
        readonly Camera camera;
        readonly Transform root,head,hips,leftHand,rightHand;
        float framing,restWidth;
        bool windowCalibrated;
        Vector3 windowSupport;
        float windowMid,windowSpan;
        Vector3 lastForce;
        readonly BodyMotion body;
        readonly DanceRig dancer;
        readonly MotionMixer mixer;
        readonly VrmaClip windowLean;
        readonly RigContact contact;
        float IAvatarDanceTime.Time=>mixer.SampleTime;
        public float CyclePixels=>contact.CyclePixels(look.legs*.01f);
        public int SupportLeg=>contact.Support;
        public string Touch=>contact.Touch;
        public float TargetError=>contact.Before;
        public float SolvedError=>contact.After;
        readonly float[] manual,lastWeight;
        readonly LookResponse tracking=new();
        readonly int[] automatic=new int[4];
        readonly int[] defaults=new int[4];
        RigResponse activeRig;
        float joy,relaxed,surprise,open,dragReaction;
        readonly bool splitBlink;
        public float CameraDepth=>camera.WorldToViewportPoint(windowCalibrated?root.TransformPoint(windowSupport):body.WindowAnchor).z;
        readonly ExpressionKey[] keys;
        readonly Renderer[] renderers;
        readonly Vector3 center;
        readonly float fit, modelHeight, crownHeight;
        readonly WindowSpringSupport windowSprings;
        float previousScale;
        bool seated;
        readonly bool blink,mouth,wideVowel,roundVowel;
        public AvatarInfo Info {get;}

        public VrmSession(Vrm10Instance instance,AvatarInfo info,Camera camera)
        {
            this.instance=instance;
            this.camera=camera;
            Info=info;
            root=instance.transform;
            instance.UpdateType=Vrm10Instance.UpdateTypes.None;
            var runtime=instance.Runtime;
            var rig=runtime.ControlRig;
            head=rig.GetBoneTransform(HumanBodyBones.Head);
            hips=rig.GetBoneTransform(HumanBodyBones.Hips);
            if(!head || !hips || !rig.GetBoneTransform(HumanBodyBones.LeftUpperArm) ||
                !rig.GetBoneTransform(HumanBodyBones.RightUpperArm)) throw new InvalidOperationException("Missing humanoid controls.");
            leftHand=rig.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand=rig.GetBoneTransform(HumanBodyBones.RightHand);
            body=new BodyMotion(rig);dancer=new DanceRig(rig);
            contact=new RigContact(rig,camera);
            keys=runtime.Expression.ExpressionKeys.ToArray();
            defaults[0]=Array.IndexOf(keys,ExpressionKey.Happy);
            defaults[1]=Array.IndexOf(keys,ExpressionKey.Sad);
            defaults[2]=Array.IndexOf(keys,ExpressionKey.Surprised);
            defaults[3]=Array.IndexOf(keys,ExpressionKey.Relaxed);
            defaults.CopyTo(automatic,0);
            manual=new float[keys.Length];
            lastWeight=Enumerable.Repeat(float.NaN,keys.Length).ToArray();
            mixer=new MotionMixer(rig,keys);
            var windowAsset=Resources.Load<TextAsset>("MoeMate/WindowLean");
            if(!windowAsset)throw new InvalidOperationException("Missing built-in WindowLean animation");
            windowLean=VrmaClip.Read(windowAsset.bytes);
            splitBlink=keys.Contains(ExpressionKey.BlinkLeft) && keys.Contains(ExpressionKey.BlinkRight);
            blink=instance.Vrm.Expression.Blink?.MorphTargetBindings?.Length>0 || (!splitBlink && keys.Contains(ExpressionKey.Blink));
            wideVowel=instance.Vrm.Expression.Ih?.MorphTargetBindings?.Length>0;
            roundVowel=instance.Vrm.Expression.Ou?.MorphTargetBindings?.Length>0;
            mouth=keys.Contains(ExpressionKey.Aa) || wideVowel || roundVowel;
            info.Channels=keys.Where(k=>!k.IsProcedual).Select(k=>new Channel(ChannelKind.Expression,k.Name)).ToArray();
            info.Features=Feature.Humanoid|Feature.Gaze|Feature.HitAreas|
                Feature.Parts|Feature.Motion|Feature.Pose|(blink || splitBlink?Feature.Blink:0)|(mouth?Feature.Mouth:0)|(info.Channels.Count>0?Feature.Expression:0);
            info.Interactions=InteractionFeature.HeadPat|InteractionFeature.HeadGaze|InteractionFeature.Proportions;
            if(contact.HasHands)info.Interactions|=InteractionFeature.Hands;
            if(rig.GetBoneTransform(HumanBodyBones.Spine))info.Interactions|=InteractionFeature.TorsoGaze;
            bool eyeBones=rig.GetBoneTransform(HumanBodyBones.LeftEye) && rig.GetBoneTransform(HumanBodyBones.RightEye);
            bool Bound(VRM10Expression expression)=>expression &&
                (expression.MorphTargetBindings?.Length>0 || expression.MaterialColorBindings?.Length>0 || expression.MaterialUVBindings?.Length>0);
            bool eyeExpressions=Bound(instance.Vrm.Expression.LookLeft) && Bound(instance.Vrm.Expression.LookRight) && Bound(instance.Vrm.Expression.LookUp) && Bound(instance.Vrm.Expression.LookDown);
            bool eyeLook=instance.Vrm.LookAt!=null && (instance.Vrm.LookAt.LookAtType.ToString()=="bone"?eyeBones:eyeExpressions);
            if(eyeLook)info.Interactions|=InteractionFeature.EyeGaze;
            var warnings=new System.Collections.Generic.List<string>();
            if(!eyeLook)warnings.Add("Eye tracking unavailable; head tracking remains active");
            if(!contact.HasHands)warnings.Add("Hand interaction needs complete arm and hand bones");
            if(!Bound(instance.Vrm.Expression.Happy))warnings.Add("Map a happy expression in Rig response");
            if(!blink && !splitBlink)warnings.Add("This model has no blink expression");
            warnings.Add("Preview chibi proportions with this model's clothing");
            info.Warnings=warnings;
            var thumbnail=instance.Vrm.Meta.Thumbnail;
            if(thumbnail && thumbnail.isReadable) info.Thumbnail=thumbnail.EncodeToPNG();
            renderers=root.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0) throw new InvalidOperationException("No avatar meshes.");
            CaptureWardrobe();
            FindSharedMouth();
            body.Apply(default);
            runtime.Process();
            var bounds=new Bounds();
            var scratch=new Mesh();
            try
            {
                foreach(var renderer in renderers)
                {
                    if(renderer.sharedMaterials.Any(m=>!m || !m.shader.isSupported || m.shader.name.Contains("InternalError")))
                        throw new InvalidOperationException("Unsupported material.");
                    Mesh mesh=renderer is SkinnedMeshRenderer skinned?skinned.sharedMesh:renderer.GetComponent<MeshFilter>()?.sharedMesh;
                    if(mesh)
                        for(int sub=0;sub<mesh.subMeshCount;sub++)
                            if(mesh.GetTopology(sub)==MeshTopology.Triangles)info.Triangles+=mesh.GetIndexCount(sub)/3;
                    Bounds part=renderer.bounds;
                    if(renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        skin.updateWhenOffscreen=true;
                        skin.BakeMesh(scratch);
                        scratch.RecalculateBounds();
                        var b=scratch.bounds;
                        part=new Bounds(skin.transform.TransformPoint(b.center),Vector3.zero);
                        for(int i=0;i<8;i++) part.Encapsulate(skin.transform.TransformPoint(new Vector3(
                            (i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z)));
                    }
                    if(bounds.size==Vector3.zero) bounds=part; else bounds.Encapsulate(part);
                }
            }
            finally { UnityEngine.Object.Destroy(scratch); }
            if(!(bounds.size.y>.01f && bounds.size.y<100)) throw new InvalidOperationException("Invalid model bounds.");
            center=bounds.center;
            modelHeight=bounds.size.y;restWidth=bounds.size.x;
            // Rest-pose geometry keeps the gallery crop stable while sitting or leaning.
            crownHeight=Mathf.Clamp(bounds.max.y-head.position.y,.12f*modelHeight,.42f*modelHeight);
            fit=1.69f/Mathf.Max(bounds.size.y,bounds.size.x/camera.aspect);
            windowSprings=new WindowSpringSupport(instance,modelHeight);
            ApplyFrame(new AvatarFrame{Zoom=1});
        }

        public float ShapeWeight()
        {
            var clip=instance.Vrm.Expression.Aa;
            if(!clip)return -1;
            float peak=-1;
            foreach(var binding in clip.MorphTargetBindings){
                var target=root.Find(binding.RelativePath);
                if(target && target.TryGetComponent<SkinnedMeshRenderer>(out var mesh))
                    peak=Mathf.Max(peak,mesh.GetBlendShapeWeight(binding.Index));
            }
            return peak;
        }

        void ApplyFace(in AvatarFrame f,Vrm10Runtime runtime)
        {
            if(activeRig!=f.Rig){
                activeRig=f.Rig;
                defaults.CopyTo(automatic,0);
                for(int role=0;role<automatic.Length;role++){
                    if(activeRig==null || !activeRig.face.TryGetValue(RigResponse.Roles[role],out string id))continue;
                    int mapped=Array.FindIndex(keys,k=>!k.IsProcedual && k.Name==id);
                    if(mapped>=0)automatic[role]=mapped;
                }
            }
            float awake=1-body.Sleep;
            float weight=f.AutoExpressions?awake:0;
            float fade=5*Mathf.Min(.1f,f.Delta);
            joy=Mathf.MoveTowards(joy,Mathf.Max(f.Motion.Smile,Mathf.Max(f.Reaction.Delight,Mathf.Max(body.Cheer,contact.Comfort*.8f))*weight),fade);
            relaxed=Mathf.MoveTowards(relaxed,weight*(f.Sitting?.18f:.08f),fade);
            dragReaction=f.Dragging?Mathf.Min(1,dragReaction+f.Delta*1.6f):0;
            float reaction=weight*body.Drag*Mathf.Lerp(1,.36f,dragReaction);
            surprise=Mathf.MoveTowards(surprise,reaction*.75f,fade);
            open=Mathf.MoveTowards(open,automatic[2]>=0?0:reaction*.35f,fade);
            float lid=Mathf.Max(Mathf.Max(f.Blink,f.Reaction.Yawn*weight),Mathf.Max(contact.Comfort*weight*.82f,Mathf.SmoothStep(0,1,body.Sleep*1.5f)));
            var face=runtime.Expression;
            void Write(int index,float weightValue)
            {
                if(lastWeight[index]==weightValue)return;
                face.SetWeight(keys[index],weightValue);
                lastWeight[index]=weightValue;
            }
            for(int i=0;i<keys.Length;i++)
            {
                var key=keys[i];
                if(key.IsProcedual)
                {
                    if(key.IsBlink){
                        // Drive either the combined blink or both individual lids, never all three.
                        bool automaticBlink=blink?key.Equals(ExpressionKey.Blink):splitBlink;
                        Write(i,Mathf.Max(automaticBlink?lid:0,mixer.Face(i)));
                    }
                    if(key.IsMouth){
                        float wide=wideVowel?f.MouthWide:0,round=roundVowel?f.MouthRound:0;
                        float valueMouth=key.Equals(ExpressionKey.Aa)?
                            Mathf.Max(Mathf.Max(f.Mouth-wide-round,open),weight*Mathf.Max(.65f*f.Reaction.Yawn,.8f*f.Reaction.Chew)):
                            key.Equals(ExpressionKey.Ih)?wide:key.Equals(ExpressionKey.Ou)?round:0;
                        Write(i,Mathf.Max(valueMouth,mixer.Face(i))*awake);
                    }
                    continue;
                }
                float value=Mathf.Max(manual[i],mixer.Face(i));
                if(i==automatic[0])value=Mathf.Max(value,Mathf.Max(joy,f.Speech.Smile*weight));
                if(i==automatic[1])value=Mathf.Max(value,f.Speech.Concern*weight);
                if(i==automatic[2])value=Mathf.Max(value,f.Speech.Wonder*weight);
                if(automatic[2]<0 && i==automatic[3])value=Mathf.Max(value,f.Speech.Wonder*.45f*weight);
                if(i==automatic[3])value=Mathf.Max(value,relaxed);
                if(i==automatic[2])value=Mathf.Max(value,surprise);
                if(f.PreviewRole>0 && f.PreviewRole<=automatic.Length && i==automatic[f.PreviewRole-1])
                    value=Mathf.Max(value,Mathf.Clamp01(f.PreviewWeight));
                Write(i,value*awake);
            }
            var eyes=f.Rig==null?new Vector2(-f.GazeX,f.GazeY):new Vector2(-tracking.EyeX,tracking.EyeY);
            var look=mixer.Gaze(eyes*((f.Rig?.eyes??12)*f.EyeWeight));
            runtime.LookAt.SetYawPitchManually(look.x*awake,look.y*awake);
        }
        public void SetVisible(bool visible)
        {
            foreach(var mesh in renderers) mesh.enabled=visible;
        }
        public void ApplyFrame(in AvatarFrame f)
        {
            bool wasWindowCalibrated=windowCalibrated;
            float scale=fit*f.Zoom*look.body*.01f;
            root.localScale=Vector3.one*scale;
            mixer.ResetPose();
            var baseline=f;
            if(f.Rig!=null){
                tracking.Update(f.Delta,f.GazeX,f.GazeY,f.Spine,!f.Sitting && !f.Dragging && f.Motion.State!=Activity.Sleep);
                baseline.GazeX=tracking.HeadX;baseline.GazeY=tracking.HeadY;baseline.Spine=tracking.Spine;
            }
            if(mixer.HasBodyTrack && (f.Layer==MotionLayer.Full || f.Layer==MotionLayer.Upper) && f.Motion.State==Activity.Idle)
                baseline.Motion.Previous=baseline.Motion.Variant=0;
            float rise=body.Apply(baseline);
            mixer.Sample(f);
            if(!f.DanceClip)rise+=dancer.Apply(f.Dance);
            mixer.SampleWindowPose(windowLean,body.WindowTime,body.WindowLean);
            float windowShift=0;
            bool windowAttached=f.Sitting && f.WindowProne && !f.Dragging;
            if(!windowAttached)windowCalibrated=false;
            if(body.WindowLean>0 && scale>.0001f)
            {
                // Calibrate after the authored entry settles; hold a root-local support point.
                // Neither arm IK nor a per-frame moving contact point should reshape the animation.
                float localMid,span;
                if(windowCalibrated){localMid=windowMid;span=windowSpan*scale;}
                else
                {
                    body.WindowSpan(crownHeight*scale,out float low,out float high);
                    localMid=((low+high)*.5f-root.position.x)/scale;span=high-low;
                    if(windowAttached && body.WindowTime>=1.3f)
                    {
                        windowMid=localMid;windowSpan=span/scale;
                        windowSupport=root.InverseTransformPoint(body.WindowAnchor);
                        windowCalibrated=true;
                    }
                }
                float proneFit=Mathf.Min(1,2*camera.orthographicSize*camera.aspect*.86f/Mathf.Max(.001f,span));
                scale*=Mathf.Lerp(1,proneFit,body.WindowLean);
                windowShift=(center.x-localMid)*scale*body.WindowLean;
                root.localScale=Vector3.one*scale;
            }
            root.position=-center*scale+new Vector3(body.HorizontalOffset+windowShift,rise,0);
            // Leave room for fingertips and sleeves without resizing the avatar
            // or moving the native hit region when a single arm reaches out.
            float shift=0;
            if(body.WindowLean<=0 && mixer.HasBodyTrack && (f.Layer==MotionLayer.Full || f.Layer==MotionLayer.Upper) && leftHand && rightHand)
            {
                float limit=camera.aspect*camera.orthographicSize-.38f;
                float a=leftHand.position.x,b=rightHand.position.x;
                shift=Mathf.Clamp(Mathf.Max(0,-limit-Mathf.Min(a,b))-Mathf.Max(0,Mathf.Max(a,b)-limit),-.24f,.24f);
            }
            // Procedural waves can bring wide cuffs past the edge before the
            // wrist exits. Reserve space in proportion to the resting silhouette.
            else if(!mixer.HasBodyTrack && f.Motion.State==Activity.Idle && !f.Touching &&
                    !f.Dragging && !f.Sitting && leftHand && rightHand && f.Dance.blend<=0){
                float edge=camera.aspect*camera.orthographicSize;
                float margin=Mathf.Min(edge*.43f,restWidth*scale*.30f);
                float low=Mathf.Min(leftHand.position.x,rightHand.position.x);
                float high=Mathf.Max(leftHand.position.x,rightHand.position.x);
                float room=Mathf.Max(0,edge-margin);
                shift=Mathf.Clamp(Mathf.Max(0,-room-low)-Mathf.Max(0,high-room),-.16f,.16f);
            }
            if(f.Dance.blend>0 && leftHand && rightHand){
                float unit=2f/Mathf.Max(1,camera.pixelHeight);
                float buffer=Mathf.Min(220,camera.pixelWidth*.15f);
                float limit=Mathf.Max(.1f,camera.aspect-(24+buffer)*unit);
                float l=Mathf.Min(leftHand.position.x,rightHand.position.x),h=Mathf.Max(leftHand.position.x,rightHand.position.x);
                float goal=Mathf.Clamp(Mathf.Max(0,-limit-l)-Mathf.Max(0,h-limit),-.18f,.18f);
                shift=Mathf.MoveTowards(framing,goal,1800*unit*f.Delta);
            }
            shift*=1-f.Reaction.Stretch;
            framing=Mathf.Lerp(framing,shift,1-Mathf.Exp(-20*Mathf.Clamp(f.Delta,0,.1f)));
            root.position+=new Vector3(framing+f.OffsetX,f.OffsetY,0);
            if(f.Sitting && hips)
            {
                float seatY=(2*f.SeatHeight-1)-f.SeatOffset*modelHeight*scale;
                var support=windowCalibrated?root.TransformPoint(windowSupport):body.WindowAnchor;
                root.position+=Vector3.up*(seatY-support.y);
            }
            var runtime=instance.Runtime;
            bool springBindingsChanged=windowSprings?.SetActive(windowAttached)==true;
            var force=Vector3.ClampMagnitude(new Vector3(f.ForceX,-f.ForceY,0),1)*.05f;
            if(force!=lastForce || springBindingsChanged)
            {
                runtime.SpringBone?.SetModelLevel(root,new UniGLTF.SpringBoneJobs.Blittables.BlittableModelLevel{ExternalForce=force});
                lastForce=force;
            }
            contact.Ground(f,root);
            contact.Interact(f);
            ApplyFace(f,runtime);
            runtime.Process();
            MixSharedMouth(f);
            Follow(f.Delta);
            // A seat change or resize moves the rig discontinuously. Reset the
            // spring history instead of converting that displacement to velocity.
            if(seated!=f.Sitting || !Mathf.Approximately(previousScale,scale) ||
                (windowCalibrated && !wasWindowCalibrated))
            {
                runtime.SpringBone?.RestoreInitialTransform();
                previousScale=scale;
                seated=f.Sitting;
            }
        }
        public Support Set(in Channel c,float value)
        {
            for(int i=0;i<keys.Length;i++)
                if(c.Kind==ChannelKind.Expression && keys[i].Name==c.Id && !keys[i].IsProcedual)
                {
                    manual[i]=Mathf.Clamp01(value);
                    return Support.Applied;
                }
            return Support.Missing;
        }
        public Support Play(string group,int index,bool loop,float fadeSeconds)=>mixer.Play(group,index,loop,fadeSeconds);
        public void Bind(Activity group,System.Collections.Generic.List<VrmaClip> clips)=>mixer.Bind(group,clips);
        public void Stop(float fadeSeconds)=>mixer.Stop(fadeSeconds);
        public bool HitTest(float x,float y,out string region)
        {
            region=contact.Probe(x,y)??"body";
            return x>.08f && x<.92f && y>.03f && y<.97f;
        }
        public bool TryAnchor(string id,out float x,out float y)
        {
            if(id=="crown"){
                var top=camera.WorldToViewportPoint(head.position+camera.transform.up*(crownHeight*root.localScale.y));
                x=top.x;y=top.y;return true;
            }
            var bone=id=="head" || id=="feed"?head:id=="leftHand"?leftHand:id=="rightHand"?rightHand:id=="origin"?root:null;
            if(!bone && id!=null)skeleton.TryGetValue(id,out bone);
            var v=camera.WorldToViewportPoint(id=="feed"?head.TransformPoint(Vector3.up*.1f):bone?bone.position:root.position);
            x=v.x;y=v.y;
            return bone!=null;
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;wearVersion++;
            if(instance){
                instance.gameObject.SetActive(false);
                if(loans==0)UnityEngine.Object.Destroy(instance.gameObject);
            }
            lender?.ReturnLoan();lender=null;
        }
    }
}
