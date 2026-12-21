using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

namespace MoeMate.Vrm
{
    // Supplement the model's authored collisions only while lying on a ledge.
    // Keep the model data, gravity, stiffness and humanoid animation untouched.
    sealed class WindowSpringSupport
    {
        readonly Vrm10Instance instance;
        readonly List<(Vrm10InstanceSpringBone.Spring spring,VRM10SpringBoneColliderGroup group)> links=new();
        readonly List<VRM10SpringBoneColliderGroup> groups=new();
        readonly Dictionary<VRM10SpringBoneJoint,float> damping=new();
        readonly Dictionary<VRM10SpringBoneJoint,(float authored,float supported)> clothRadius=new();
        sealed class ClothEnvelope
        {
            public VRM10SpringBoneJoint joint;
            public Vector3 tail;
            public readonly List<float> widths=new();
        }
        bool active;

        public WindowSpringSupport(Vrm10Instance instance,float height)
        {
            this.instance=instance;
            if(instance.SpringBone.Springs.Count==0)return;
            Transform Bone(HumanBodyBones id)=>instance.Humanoid.GetBoneTransform(id);
            var hips=Bone(HumanBodyBones.Hips);var spine=Bone(HumanBodyBones.Spine);
            var chest=Bone(HumanBodyBones.Chest);var neck=Bone(HumanBodyBones.Neck);
            var head=Bone(HumanBodyBones.Head);
            var leftLeg=Bone(HumanBodyBones.LeftUpperLeg);var rightLeg=Bone(HumanBodyBones.RightUpperLeg);
            var leftArm=Bone(HumanBodyBones.LeftUpperArm);var rightArm=Bone(HumanBodyBones.RightUpperArm);
            var torso=Group();var lower=Group();var full=Group();
            Add(torso,hips,spine,height*.05f);
            Add(torso,spine,chest,height*.045f);
            Add(torso,chest,neck?neck:head,height*.04f);
            if(torso.Colliders.Count>0)lower.Colliders.Add(torso.Colliders[0]);
            Add(lower,leftLeg,Bone(HumanBodyBones.LeftLowerLeg),height*.04f);
            Add(lower,rightLeg,Bone(HumanBodyBones.RightLowerLeg),height*.04f);
            full.Colliders.AddRange(torso.Colliders);
            foreach(var collider in lower.Colliders)
                if(!full.Colliders.Contains(collider))full.Colliders.Add(collider);
            var cloth=new Dictionary<Transform,ClothEnvelope>();
            foreach(var spring in instance.SpringBone.Springs)
            {
                if(spring.Joints.Count<2 || !spring.Joints[0])continue;
                var root=spring.Joints[0].transform;
                bool Under(Transform parent)=>parent && root.IsChildOf(parent);
                bool skirt=Under(hips) && root!=hips && !Under(spine) && !Under(leftLeg) && !Under(rightLeg);
                // Head chains need torso/leg clearance; skirt chains need the pelvis.
                // Empty arm groups (e.g. loose sleeves) gain torso clearance, not
                // a collider on their own attachment bone that could trap the chain.
                var group=Under(head)?full:
                    skirt?lower:
                    spring.ColliderGroups.Count==0 && (Under(leftArm) || Under(rightArm))?torso:null;
                if(group && group.Colliders.Count>0)
                {
                    links.Add((spring,group));
                    if(Under(head))foreach(var joint in spring.Joints)
                        if(joint && !damping.ContainsKey(joint))damping.Add(joint,joint.m_dragForce);
                    if(skirt)for(int i=0;i<spring.Joints.Count-1;i++)
                    {
                        var joint=spring.Joints[i];var tail=spring.Joints[i+1];
                        if(!joint || !tail || cloth.ContainsKey(joint.transform))continue;
                        var axis=joint.transform.InverseTransformPoint(tail.transform.position);
                        if(axis.sqrMagnitude>.000001f)
                            cloth.Add(joint.transform,new ClothEnvelope{joint=joint,tail=axis});
                    }
                }
            }
            MeasureCloth(cloth,height);
        }

        void MeasureCloth(Dictionary<Transform,ClothEnvelope> cloth,float height)
        {
            if(cloth.Count==0)return;
            // Tail-point collisions need a cloth-width envelope as well as the
            // bone centerline. Read bind-pose geometry once, never bake per frame.
            foreach(var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh=skin.sharedMesh;
                if(!mesh || !mesh.isReadable)continue;
                var bones=skin.bones;var bind=mesh.bindposes;
                var map=new ClothEnvelope[bones.Length];bool relevant=false;
                for(int i=0;i<bones.Length;i++)
                    if(bones[i] && cloth.TryGetValue(bones[i],out var envelope)){map[i]=envelope;relevant=true;}
                if(!relevant)continue;
                var vertices=mesh.vertices;var weights=mesh.boneWeights;
                void Include(int index,float weight,Vector3 vertex)
                {
                    if(weight<.25f || index<0 || index>=map.Length || index>=bind.Length || map[index]==null)return;
                    var envelope=map[index];var local=bind[index].MultiplyPoint3x4(vertex);
                    // The solver collides the tail point, not the segment axis.
                    // Include the panel's axial reach as well as its lateral width.
                    envelope.widths.Add(Vector3.Distance(local,envelope.tail));
                }
                for(int i=0;i<vertices.Length && i<weights.Length;i++)
                {
                    var w=weights[i];var v=vertices[i];
                    Include(w.boneIndex0,w.weight0,v);Include(w.boneIndex1,w.weight1,v);
                    Include(w.boneIndex2,w.weight2,v);Include(w.boneIndex3,w.weight3,v);
                }
            }
            foreach(var envelope in cloth.Values)
            {
                if(envelope.widths.Count==0)continue;
                envelope.widths.Sort();
                float authored=envelope.joint.m_jointRadius;
                float width=envelope.widths[(envelope.widths.Count-1)*9/10];
                float supported=Mathf.Clamp(width*.85f,authored,Mathf.Max(authored,height*.065f));
                if(supported>authored+.0001f)clothRadius.Add(envelope.joint,(authored,supported));
            }
        }

        VRM10SpringBoneColliderGroup Group()
        {
            var group=instance.gameObject.AddComponent<VRM10SpringBoneColliderGroup>();
            group.Name="MoeMate window support";
            groups.Add(group);return group;
        }
        static void Add(VRM10SpringBoneColliderGroup group,Transform start,Transform end,float radius)
        {
            if(!start || !end || Vector3.Distance(start.position,end.position)<.001f)return;
            var collider=start.gameObject.AddComponent<VRM10SpringBoneCollider>();
            collider.ColliderType=VRM10SpringBoneColliderTypes.Capsule;
            collider.Offset=Vector3.zero;collider.Tail=start.InverseTransformPoint(end.position);
            collider.Radius=radius;group.Colliders.Add(collider);
        }
        public bool SetActive(bool value)
        {
            if(active==value || links.Count==0)return false;
            active=value;
            foreach(var group in groups)
                if(value)instance.SpringBone.ColliderGroups.Add(group);
                else instance.SpringBone.ColliderGroups.Remove(group);
            foreach(var link in links)
                if(value)link.spring.ColliderGroups.Add(link.group);
                else link.spring.ColliderGroups.Remove(link.group);
            // Extra contact must not turn a soft hair chain into a ringing spring.
            foreach(var pair in damping)
                pair.Key.m_dragForce=value?Mathf.Max(pair.Value,.7f):pair.Value;
            foreach(var pair in clothRadius)
                pair.Key.m_jointRadius=value?pair.Value.supported:pair.Value.authored;
            instance.Runtime.SpringBone.ReconstructSpringBone();
            return true;
        }
    }
}
