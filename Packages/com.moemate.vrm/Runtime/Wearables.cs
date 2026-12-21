using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace MoeMate.Vrm
{
    public interface IWearable : IAvatarWardrobe {}
    sealed partial class VrmSession
    {
        sealed class Attachment
        {
            public GameObject group;
            public Mount item;
            public Vector3 scale;
            public Transform bone;
        }
        readonly List<Attachment> attachments=new();
        readonly Dictionary<string,Transform> skeleton=new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<Transform,Vector3> original=new();
        readonly List<(Renderer renderer,int slot,Material mat)> surfaces=new();
        static readonly Color[] colors={Color.white,new(1,.52f,.67f),new(.42f,.92f,1),new(.72f,.55f,1),new(1,.82f,.43f),new(.48f,1,.69f)};
        readonly MaterialPropertyBlock overrides=new();
        readonly Dictionary<int,MaterialPropertyBlock> savedBlocks=new();
        static void Tint(Material mat,MaterialPropertyBlock block,int color)
        {
            foreach(var name in new[]{"_Color","_BaseColor","_ShadeColor"}){
                if(mat.HasProperty(name))block.SetColor(name,mat.GetColor(name)*colors[color]);
            }
        }
        readonly Dictionary<string,GameObject> clothing=new();
        // StaticProp creates a private runtime import per garment. Always offset
        // from its unmodified vertices, including on reorder and undo.
        sealed class Shell
        {
            readonly Mesh mesh;
            readonly Vector3[] original,normals,adjusted;
            float previous=-1;
            public Shell(Mesh mesh){
                this.mesh=mesh;
                original=mesh.vertices;
                normals=mesh.normals;
                adjusted=new Vector3[original.Length];
            }
            public void Fit(float clearance){
                if(previous==clearance || normals.Length!=original.Length)return;
                for(int i=0;i<original.Length;i++)
                    adjusted[i]=original[i]+normals[i].normalized*clearance;
                mesh.vertices=adjusted;
                mesh.RecalculateBounds();
                previous=clearance;
            }
        }
        readonly Dictionary<Mesh,Shell> shells=new();
        float shoulders;
        int wearVersion;
        Look look=new();
        public string[] Parts {get;private set;}
        public string[] Materials {get;private set;}
        public string[] Bones {get;private set;}
        void CaptureWardrobe()
        {
            foreach(HumanBodyBones id in Enum.GetValues(typeof(HumanBodyBones))){
                if(id==HumanBodyBones.LastBone)continue;
                var t=instance.Humanoid.GetBoneTransform(id);
                if(t){skeleton[id.ToString()]=t;original[t]=t.localScale;}
            }
            if(skeleton.TryGetValue("LeftUpperArm",out var l) && skeleton.TryGetValue("RightUpperArm",out var rightArm))
                shoulders=Vector3.Distance(l.position,rightArm.position);
            Bones=Look.Anchors.Where(skeleton.ContainsKey).ToArray();
            Parts=renderers.Select(r=>r.name).ToArray();
            foreach(var r in renderers){
                var mats=r.sharedMaterials;
                for(int i=0;i<mats.Length;i++)surfaces.Add((r,i,mats[i]));
            }
            Materials=surfaces.Select(s=>s.mat?s.mat.name:"?").ToArray();
        }

        // The garment keeps its own mesh and inverse bind matrices. Only joint references change.
        void BindGarment(GameObject group)
        {
            var skins=group.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if(skins.Length==0 || skins.Length!=group.GetComponentsInChildren<Renderer>(true).Length)
                throw new InvalidDataException("Expected only skinned garment meshes");
            foreach(var skin in skins){
                var mapped=new List<Transform>();
                foreach(var bone in skin.bones){
                    if(!bone || !skeleton.TryGetValue(bone.name,out var target) || mapped.Contains(target))
                        throw new InvalidDataException("Unmapped or duplicate garment joint: "+(bone?bone.name:"?"));
                    mapped.Add(target);
                }
                if(mapped.Count==0 || mapped.Count!=skin.sharedMesh.bindposes.Length)
                    throw new InvalidDataException("Invalid garment bind poses");
                skin.bones=mapped.ToArray();
                skin.rootBone=skeleton["Hips"];
                skin.updateWhenOffscreen=true;
            }
        }
        void FitLayers(IEnumerable<GameObject> layers)
        {
            var live=new HashSet<Mesh>();
            int depth=0;
            foreach(var group in layers){
                bool torso=false;
                foreach(var skin in group.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    var mesh=skin.sharedMesh;
                    if(!mesh.isReadable || !skin.bones.Any(t=>t==skeleton["Hips"] ||
                        (skeleton.TryGetValue("Spine",out var spineBone) && t==spineBone) ||
                        (skeleton.TryGetValue("Chest",out var chestBone) && t==chestBone)))continue;
                    torso=true;
                    if(!live.Add(mesh))continue;
                    if(!shells.TryGetValue(mesh,out var shell))shells[mesh]=shell=new Shell(mesh);
                    float unit=Mathf.Clamp(shoulders,.2f,.45f);
                    shell.Fit(unit*(.012f+.014f*Mathf.Min(7,depth)));
                }
                if(torso)depth++;
            }
            foreach(var key in shells.Keys.Where(m=>!live.Contains(m)).ToArray())shells.Remove(key);
        }
        static void Drop(GameObject obj)
        {
            if(obj){obj.SetActive(false);UnityEngine.Object.Destroy(obj);}
        }
        public async Task Wear(Look next)
        {
            next.Validate();
            var hidden=next.HiddenParts(Parts);
            if(hidden.Any(i=>i>=renderers.Length) || hidden.Count>=renderers.Length ||
                next.tint.Keys.Any(i=>i>=surfaces.Count))throw new InvalidDataException("Check mesh and material selection");
            if(next.mounts.Any(m=>m.enabled && !skeleton.ContainsKey(m.bone)))throw new InvalidDataException("Missing anchor");
            int version=++wearVersion;
            var staged=new List<GameObject>();
            var active=new List<Attachment>();
            var garments=new Dictionary<string,GameObject>();
            void Check(){if(!instance || wearVersion!=version)throw new OperationCanceledException();}
            try{
                foreach(var item in next.mounts.Where(m=>m.enabled)){
                    var previous=attachments.FirstOrDefault(a=>a.item.path==item.path && !active.Any(b=>b.group==a.group));
                    var obj=previous?.group;
                    if(!obj){
                        obj=await StaticProp.Load(item.path);
                        staged.Add(obj);Check();
                    }
                    active.Add(new Attachment{item=item,group=obj,bone=skeleton[item.bone],scale=previous?.scale??obj.transform.localScale});
                }
                foreach(string path in next.Clothing().Distinct()){
                    if(!clothing.TryGetValue(path,out var garment)){
                        garment=await StaticProp.Load(path,true);
                        staged.Add(garment);Check();BindGarment(garment);
                    }
                    garments.Add(path,garment);
                }
                Check();
                foreach(var old in attachments)if(!active.Any(a=>a.group==old.group))Drop(old.group);
                foreach(var pair in clothing)if(!garments.ContainsKey(pair.Key))Drop(pair.Value);
                clothing.Clear();
                foreach(var pair in garments){
                    clothing.Add(pair.Key,pair.Value);
                    pair.Value.transform.SetParent(root,false);pair.Value.SetActive(true);
                }
                FitLayers(next.Clothing().Distinct().Select(path=>garments[path]));
                attachments.Clear();attachments.AddRange(active);
                foreach(var a in active){
                    a.group.transform.SetParent(root,false);
                    a.group.SetActive(true);
                }
                void Resize(string key,int percent){
                    if(skeleton.TryGetValue(key,out var t))t.localScale=original[t]*(percent*.01f);
                }
                Resize("Head",next.head);Resize("LeftUpperLeg",next.legs);Resize("RightUpperLeg",next.legs);
                for(int i=0;i<renderers.Length;i++)renderers[i].forceRenderingOff=hidden.Contains(i);
                foreach(int i in look.tint.Keys.Union(next.tint.Keys)){
                    var s=surfaces[i];
                    if(!savedBlocks.TryGetValue(i,out var saved)){
                        saved=new MaterialPropertyBlock();
                        s.renderer.GetPropertyBlock(saved,s.slot);savedBlocks.Add(i,saved);
                    }
                    s.renderer.SetPropertyBlock(saved.isEmpty?null:saved,s.slot);
                    if(next.tint.TryGetValue(i,out int color)){
                        s.renderer.GetPropertyBlock(overrides,s.slot);
                        Tint(s.mat,overrides,color);
                        s.renderer.SetPropertyBlock(overrides,s.slot);
                    }else savedBlocks.Remove(i);
                }
                foreach(var garment in clothing.Values){
                    foreach(var r in garment.GetComponentsInChildren<Renderer>()){
                        var materials=r.sharedMaterials;
                        for(int i=0;i<materials.Length;i++){
                            overrides.Clear();
                            if(next.fabric!=0)Tint(materials[i],overrides,next.fabric);
                            r.SetPropertyBlock(overrides.isEmpty?null:overrides,i);
                        }
                    }
                }
                look=next;Follow(-1);
                staged.Clear();
            }finally{foreach(var obj in staged)Drop(obj);}
        }
        void Follow(float dt)
        {
            foreach(var a in attachments){
                var m=a.item;
                float blend=dt<0 || m.smooth==0?1:1-Mathf.Pow(Mathf.Min(.995f,m.smooth*.01f),dt*60);
                var t=a.group.transform;
                var size=modelHeight*.01f;
                var point=a.bone.TransformPoint(new Vector3(m.x,m.y,m.z)*size);
                t.position=Vector3.Lerp(t.position,point,blend);
                t.rotation=Quaternion.Slerp(t.rotation,a.bone.rotation*Quaternion.Euler(m.pitch,m.yaw,m.roll),blend);
                t.localScale=a.scale*(size*m.size/1.6f)*(m.bone=="Head"?look.head*.01f:1);
            }
        }
        public string Inspection()
        {
            var skins=clothing.Values.SelectMany(g=>g.GetComponentsInChildren<SkinnedMeshRenderer>()).ToArray();
            var joints=skins.SelectMany(s=>s.bones).Distinct().ToArray();
            float error=0;
            foreach(var a in attachments){
                var m=a.item;
                error=Mathf.Max(error,Vector3.Distance(a.group.transform.position,a.bone.TransformPoint(new Vector3(m.x,m.y,m.z)*(modelHeight*.01f))));
            }
            // Diagnostic only. QA stacks two instances of the same mesh.
            float separation=-1;
            if(skins.Length==2 && skins[0].sharedMesh.vertexCount==skins[1].sharedMesh.vertexCount){
                var scratch=new Mesh();
                try{
                    Vector3[] Bake(SkinnedMeshRenderer skin){
                        skin.BakeMesh(scratch);
                        var v=scratch.vertices;
                        for(int i=0;i<v.Length;i++)v[i]=root.InverseTransformPoint(skin.transform.TransformPoint(v[i]));
                        return v;
                    }
                    var a=Bake(skins[0]);var b=Bake(skins[1]);
                    if(a.Length>0)separation=a.Zip(b,Vector3.Distance).Average()*1000;
                }finally{UnityEngine.Object.Destroy(scratch);}
            }
            int blocks=0,fabric=0;
            foreach(var skin in skins){
                skin.GetPropertyBlock(overrides,0);
                if(!overrides.isEmpty)fabric++;
            }
            foreach(var s in surfaces){s.renderer.GetPropertyBlock(overrides,s.slot);if(!overrides.isEmpty)blocks++;}
            float Ratio(string name)=>skeleton[name].localScale.x/original[skeleton[name]].x;
            return $"mounts={attachments.Count} error={error:F5} joints={joints.Count(skeleton.ContainsValue)} head={Ratio("Head"):F2} leg={Ratio("LeftUpperLeg"):F2} body={root.localScale.x/fit:F2} blocks={blocks} hidden={renderers.Count(r=>r.forceRenderingOff)} fabric={fabric} layers={clothing.Count} gapMm={separation:F3}";
        }
    }
}
