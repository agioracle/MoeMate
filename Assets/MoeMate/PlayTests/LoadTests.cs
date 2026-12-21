using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoeMate.PlayTests
{
    public class LoadTests
    {
        [UnityTest] public IEnumerator StaticGlb()
        {
            var path=Path.Combine(Application.dataPath,"../Samples/Props/BerryRing.glb");
            var task=Vrm.StaticProp.Load(path);
            while(!task.IsCompleted)yield return null;
            var model=task.GetAwaiter().GetResult();
            try
            {
                Assert.IsFalse(model.activeSelf);
                Assert.Greater(model.GetComponentsInChildren<Renderer>(true).Length,0);
                Assert.That(model.transform.localScale.x,Is.InRange(.09f,.13f));
            }
            finally{Object.Destroy(model);}
            var rejected=Vrm.StaticProp.Load(Path.Combine(Application.streamingAssetsPath,"Orbit.vrm"));
            while(!rejected.IsCompleted)yield return null;
            Assert.IsTrue(rejected.IsFaulted);
            Assert.IsInstanceOf<InvalidDataException>(rejected.Exception.GetBaseException());
        }

        [UnityTest] public IEnumerator EnsembleSurvivesSourceRelease()
        {
            string local=Path.Combine(Application.dataPath,"../Samples/Characters/OrbitClassic.vrm");
            Assert.IsTrue(File.Exists(local),"Missing original VRM 0.x sample");
            bool textured=true;
            string path=textured?local:Path.Combine(Application.streamingAssetsPath,"Orbit.vrm");
            var go=new GameObject("Ensemble preview");
            var camera=go.AddComponent<Camera>();
            camera.orthographic=true;
            camera.orthographicSize=1;
            Texture[] Textures()=>Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                .SelectMany(r=>r.sharedMaterials).Where(m=>m && m.HasProperty("_MainTex"))
                .Select(m=>m.GetTexture("_MainTex")).Where(t=>t && t.width>=256).Distinct().ToArray();
            var before=Textures();
            using var first=new AvatarSlot(new Vrm.VrmImporter(camera));
            try{
                var primary=first.SwitchAsync(path);
                while(!primary.IsCompleted)yield return null;
                Assert.IsTrue(primary.GetAwaiter().GetResult());
                var textures=Textures().Except(before).ToArray();
                using var other=new AvatarSlot(new Vrm.VrmImporter(camera,first.Current));
                var second=other.SwitchAsync(path);
                while(!second.IsCompleted)yield return null;
                Assert.IsTrue(second.GetAwaiter().GetResult());
                if(textured){
                    Assert.IsNotEmpty(textures);
                    Assert.True(textures.OfType<Texture2D>().Any(t=>!t.isReadable));
                    Assert.IsNotEmpty(first.Current.Info.Thumbnail);
                    CollectionAssert.AreEqual(first.Current.Info.Thumbnail,other.Current.Info.Thumbnail);
                    Assert.AreEqual(0,Textures().Except(before).Except(textures).Count());
                }
                first.Clear();
                yield return null;
                other.Current.ApplyFrame(new AvatarFrame{Zoom=1,Blink=1,Delta=.02f});
                Assert.True(other.Current.TryAnchor("head",out _,out _));
                Assert.True(textures.All(t=>t));
                other.Clear();
                yield return null;yield return null;
                Assert.True(textures.All(t=>!t));
            }finally{Object.Destroy(go);}
        }

        [Test] public void AuthoredWindowLeanHasEntryAndSeamlessHold()
        {
            var asset=Resources.Load<TextAsset>("MoeMate/WindowLean");
            Assert.IsNotNull(asset,"The standalone VRM package must include its window animation");
            var clip=Vrm.VrmaClip.Read(asset.bytes);
            var sample=Vrm.VrmaClip.Read(Path.Combine(Application.dataPath,"../Samples/Motions/WindowLean.vrma"));
            Assert.AreEqual(sample.Fingerprint,clip.Fingerprint);
            Assert.AreEqual(21.3f,clip.Duration,.001f);
            Assert.IsTrue(clip.Bones.ContainsKey(HumanBodyBones.LeftIndexDistal));
            Assert.Greater(Quaternion.Angle(clip.Bones[HumanBodyBones.Hips].Sample(0),
                clip.Bones[HumanBodyBones.Hips].Sample(1.3f)),80);
            foreach(var track in clip.Bones.Values)
                Assert.Less(Quaternion.Angle(track.Sample(1.3f),track.Sample(clip.Duration)),.1f,"Hold loop must close without a pose jump");
            Assert.Greater(Quaternion.Angle(clip.Bones[HumanBodyBones.Head].Sample(2.4f),
                clip.Bones[HumanBodyBones.Head].Sample(3.5f)),.1f,"The authored hold must include motion");
            var left=clip.Bones[HumanBodyBones.LeftLowerLeg];
            var right=clip.Bones[HumanBodyBones.RightLowerLeg];
            Assert.Greater(Quaternion.Angle(left.Sample(1.3f),left.Sample(3.8f)),30,"Kicks must have a visible bend, not a small tremor");
            Assert.Less(Quaternion.Angle(left.Sample(1.3f),left.Sample(6.3f)),.1f,"One kick cycle lasts five seconds");
            Assert.Less(Quaternion.Angle(left.Sample(1.3f),right.Sample(3.8f)),10,"Legs alternate at half a cycle");
            foreach(var joint in new[]{HumanBodyBones.LeftHand,HumanBodyBones.RightHand})
                Assert.Less(Quaternion.Angle(clip.Bones[joint].Sample(1.3f),clip.Bones[joint].Sample(3.8f)),.1f,"Forearm support must not follow the kicks");
            var head=clip.Bones[HumanBodyBones.Head];
            Assert.Greater(Quaternion.Angle(head.Sample(1.3f),head.Sample(6.3f)),8,"Head tilt must remain visible across the supported hold");
            Assert.Less(Quaternion.Angle(head.Sample(1.3f),head.Sample(11.3f)),.1f,"The head returns after two alternating kick cycles");
            var neck=clip.Bones[HumanBodyBones.Neck];
            Assert.Less(Quaternion.Angle(neck.Sample(1.3f),neck.Sample(6.3f)),.1f,"The neck remains supported while the head tilts");
        }

        [UnityTest] public IEnumerator WindowLeanReusesSeatAndReleasesForDrag()
        {
            var go=new GameObject("Window pose preview");
            var camera=go.AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=1;camera.aspect=.7f;
            camera.transform.position=Vector3.forward*4;
            camera.transform.rotation=Quaternion.Euler(0,180,0);
            using var slot=new AvatarSlot(new Vrm.VrmImporter(camera));
            try
            {
                foreach(var path in new[]{Path.Combine(Application.streamingAssetsPath,"Orbit.vrm"),
                    Path.Combine(Application.dataPath,"../Samples/Characters/OrbitClassic.vrm")})
                {
                    var load=slot.SwitchAsync(path);
                    while(!load.IsCompleted)yield return null;
                    Assert.IsTrue(load.GetAwaiter().GetResult());
                    var avatar=slot.Current;
                    var frame=new AvatarFrame{Zoom=1,Delta=.02f,Sitting=true,SeatHeight=.4f,
                        Motion=new Motion{State=Activity.Seat}};
                    void Settle(){for(int i=0;i<100;i++)avatar.ApplyFrame(frame);}
                    Vector2 Head(){Assert.IsTrue(avatar.TryAnchor("head",out var x,out var y));return new Vector2(x,y);}
                    Vector2 Hand(){Assert.IsTrue(avatar.TryAnchor("leftHand",out var x,out var y));return new Vector2(x,y);}
                    Settle();yield return null;var seatedHead=Head();var seatedHand=Hand();
                    frame.WindowProne=true;Settle();yield return null;var proneHead=Head();var proneHand=Hand();
                    Assert.Greater(Vector2.Distance(seatedHead,proneHead),.03f,"Window lean must change the silhouette");
                    Assert.Greater(Vector2.Distance(proneHand,seatedHand),.02f,"Hands must move onto the window support");
                    Assert.That(proneHead.y,Is.InRange(.4f,1f));
                    Assert.IsTrue(avatar.TryAnchor("Hips",out var px,out var py));
                    Assert.Greater(Mathf.Abs(proneHead.x-px),.05f,"The prone torso must extend away from the pelvis");
                    Assert.IsTrue(avatar.TryAnchor("Neck",out _,out var ny));
                    Assert.Greater(proneHead.y-ny,.008f,"The head must remain upright rather than rolling sideways");
                    Assert.IsTrue(avatar.TryAnchor("LeftFoot",out _,out var fy));
                    Assert.Greater(fy-py,.025f,"The feet should bend up behind the prone body");
                    Assert.That(proneHand.y,Is.InRange(.2f,.7f),"Authored arms must remain visible without flattening wrist IK");
                    Assert.IsTrue(avatar.TryAnchor("origin",out var ox,out var oy));
                    var bank=(Vrm.IMotionBank)avatar;
                    bank.Bind(Activity.Seat,new(){Vrm.VrmaClip.Read(Path.Combine(Application.dataPath,"../Samples/Motions/Greeting.vrma"))});
                    Assert.AreEqual(Support.Applied,avatar.Play("Seat",0,true,0));
                    Settle();Assert.Less(Vector2.Distance(proneHand,Hand()),.015f,"Seat VRMA must preserve forearm support");
                    Assert.IsTrue(avatar.TryAnchor("origin",out var ax,out var ay));
                    Assert.Less(Vector2.Distance(new Vector2(ox,oy),new Vector2(ax,ay)),.003f,
                        "Calibrated support must stay stable through the breathing loop and other Seat clips");
                    avatar.Stop(0);
                    frame.WindowProne=false;Settle();
                    Assert.Less(Vector2.Distance(seatedHead,Head()),.025f,"Switching back restores seated framing");
                    frame.WindowProne=true;Settle();
                    frame.Sitting=false;frame.Dragging=true;frame.Motion=new Motion{State=Activity.Drag};
                    Settle();var dragHead=Head();
                    frame.WindowProne=false;Settle();
                    Assert.Less(Vector2.Distance(dragHead,Head()),.025f,"Drag must override window pose");
                    frame.Dragging=false;frame.Motion=new Motion{State=Activity.Idle};frame.WindowProne=true;
                    Settle();var idleHead=Head();frame.WindowProne=false;Settle();
                    Assert.Less(Vector2.Distance(idleHead,Head()),.025f,"Detached avatars must ignore window pose");
                    Debug.Log($"Window lean {Path.GetFileName(path)} seatHead={seatedHead} proneHead={proneHead} seatHand={seatedHand} proneHand={proneHand}");
                }
            }
            finally{Object.Destroy(go);}
        }

        // Add a small authored spring to our own VRM sample, not to a user's model.
        static string SpringSample()
        {
            var bytes=File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Orbit.vrm"));
            int size=System.BitConverter.ToInt32(bytes,12);
            var json=Newtonsoft.Json.Linq.JObject.Parse(System.Text.Encoding.UTF8.GetString(bytes,20,size));
            var nodes=(Newtonsoft.Json.Linq.JArray)json["nodes"];
            int head=(int)json["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]["head"]["node"];
            int first=nodes.Count;
            nodes.Add(Newtonsoft.Json.Linq.JObject.Parse("{\"name\":\"TestHair\",\"translation\":[0,0.08,0],\"children\":["+(first+1)+"]}"));
            nodes.Add(Newtonsoft.Json.Linq.JObject.Parse("{\"name\":\"TestHairTail\",\"translation\":[0,0.15,0]}"));
            if(nodes[head]["children"]==null)nodes[head]["children"]=new Newtonsoft.Json.Linq.JArray();
            ((Newtonsoft.Json.Linq.JArray)nodes[head]["children"]).Add(first);
            json["extensions"]["VRMC_springBone"]=Newtonsoft.Json.Linq.JObject.Parse(
                "{\"specVersion\":\"1.0\",\"springs\":[{\"name\":\"Test hair\",\"joints\":[{\"node\":"+first+
                ",\"stiffness\":0.6,\"dragForce\":0.3,\"gravityPower\":0.1,\"gravityDir\":[0,-1,0],\"hitRadius\":0.015},{\"node\":"+(first+1)+"}]}]}");
            var physics=json["extensions"]["VRMC_springBone"];
            physics["colliders"]=Newtonsoft.Json.Linq.JArray.Parse("[{\"node\":"+head+",\"shape\":{\"sphere\":{\"offset\":[0,0,0],\"radius\":0.03}}}]");
            physics["colliderGroups"]=Newtonsoft.Json.Linq.JArray.Parse("[{\"name\":\"Authored head\",\"colliders\":[0]}]");
            physics["springs"][0]["colliderGroups"]=new Newtonsoft.Json.Linq.JArray(0);
            // A real skinned skirt panel makes the contact-width path observable.
            int hips=(int)json["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]["hips"]["node"];
            float y=(float)nodes[hips]["translation"][1];int cloth=nodes.Count;
            nodes.Add(Newtonsoft.Json.Linq.JObject.Parse("{\"name\":\"TestSkirt\",\"translation\":[0.15,-0.02,0],\"children\":["+(cloth+1)+"]}"));
            nodes.Add(Newtonsoft.Json.Linq.JObject.Parse("{\"name\":\"TestSkirtTail\",\"translation\":[0,-0.12,0]}"));
            ((Newtonsoft.Json.Linq.JArray)nodes[hips]["children"]).Add(cloth);
            ((Newtonsoft.Json.Linq.JArray)physics["springs"]).Add(Newtonsoft.Json.Linq.JObject.Parse(
                "{\"name\":\"Test skirt\",\"colliderGroups\":[0],\"joints\":[{\"node\":"+cloth+",\"hitRadius\":0.02,\"stiffness\":0.7,\"dragForce\":0.4},{\"node\":"+(cloth+1)+"}]}"));
            using var binary=new MemoryStream();binary.Write(bytes,28+size,bytes.Length-28-size);
            int Accessor(byte[] data,string type,int count,int component=5126)
            {
                while(binary.Length%4!=0)binary.WriteByte(0);
                int offset=(int)binary.Length;binary.Write(data,0,data.Length);
                var views=(Newtonsoft.Json.Linq.JArray)json["bufferViews"];int view=views.Count;
                views.Add(new Newtonsoft.Json.Linq.JObject{["buffer"]=0,["byteOffset"]=offset,["byteLength"]=data.Length});
                var accessors=(Newtonsoft.Json.Linq.JArray)json["accessors"];int id=accessors.Count;
                accessors.Add(new Newtonsoft.Json.Linq.JObject{["bufferView"]=view,["componentType"]=component,["count"]=count,["type"]=type});return id;
            }
            byte[] Floats(float[] data){var result=new byte[data.Length*4];System.Buffer.BlockCopy(data,0,result,0,result.Length);return result;}
            int position=Accessor(Floats(new[]{.05f,y-.04f,.01f,.25f,y-.04f,.01f,.25f,y-.15f,.01f,.05f,y-.15f,.01f}),"VEC3",4);
            json["accessors"][position]["min"]=new Newtonsoft.Json.Linq.JArray(.05f,y-.15f,.01f);
            json["accessors"][position]["max"]=new Newtonsoft.Json.Linq.JArray(.25f,y-.04f,.01f);
            int normal=Accessor(Floats(new[]{0f,0f,1f,0f,0f,1f,0f,0f,1f,0f,0f,1f}),"VEC3",4);
            int joints=Accessor(new byte[32],"VEC4",4,5123);
            int weights=Accessor(Floats(new[]{1f,0f,0f,0f,1f,0f,0f,0f,1f,0f,0f,0f,1f,0f,0f,0f}),"VEC4",4);
            int indices=Accessor(new byte[]{0,0,2,0,1,0,0,0,3,0,2,0},"SCALAR",6,5123);
            int inverse=Accessor(Floats(new[]{1f,0f,0f,0f,0f,1f,0f,0f,0f,0f,1f,0f,-.15f,-y+.02f,0f,1f,
                1f,0f,0f,0f,0f,1f,0f,0f,0f,0f,1f,0f,-.15f,-y+.14f,0f,1f}),"MAT4",2);
            var meshes=(Newtonsoft.Json.Linq.JArray)json["meshes"];int mesh=meshes.Count;
            meshes.Add(new Newtonsoft.Json.Linq.JObject{["primitives"]=new Newtonsoft.Json.Linq.JArray(new Newtonsoft.Json.Linq.JObject{
                ["attributes"]=new Newtonsoft.Json.Linq.JObject{["POSITION"]=position,["NORMAL"]=normal,["JOINTS_0"]=joints,["WEIGHTS_0"]=weights},["indices"]=indices,["material"]=0})});
            var skins=(Newtonsoft.Json.Linq.JArray)json["skins"];int skin=skins.Count;
            skins.Add(new Newtonsoft.Json.Linq.JObject{["joints"]=new Newtonsoft.Json.Linq.JArray(cloth,cloth+1),["inverseBindMatrices"]=inverse});
            int surface=nodes.Count;nodes.Add(new Newtonsoft.Json.Linq.JObject{["name"]="Test skirt surface",["mesh"]=mesh,["skin"]=skin});
            ((Newtonsoft.Json.Linq.JArray)json["scenes"][0]["nodes"]).Add(surface);
            json["buffers"][0]["byteLength"]=(int)binary.Length;
            ((Newtonsoft.Json.Linq.JArray)json["extensionsUsed"]).Add("VRMC_springBone");
            byte[] text=System.Text.Encoding.UTF8.GetBytes(json.ToString(Newtonsoft.Json.Formatting.None));
            int padded=(text.Length+3)&~3;
            string path=Path.Combine(Application.temporaryCachePath,"moemate-spring-test.vrm");
            using var stream=File.Create(path);using var writer=new BinaryWriter(stream);
            writer.Write(0x46546c67);writer.Write(2);writer.Write(28+padded+(int)binary.Length);
            writer.Write(padded);writer.Write(0x4e4f534a);writer.Write(text);
            for(int i=text.Length;i<padded;i++)writer.Write((byte)' ');
            writer.Write((int)binary.Length);writer.Write(0x004e4942);writer.Write(binary.ToArray());
            return path;
        }

        [UnityTest] public IEnumerator WindowSpringSupportRestoresAuthoredBindings()
        {
            var go=new GameObject("Spring support preview");var camera=go.AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=1;camera.aspect=.7f;
            camera.transform.SetPositionAndRotation(Vector3.forward*4,Quaternion.Euler(0,180,0));
            string path=SpringSample();using var slot=new AvatarSlot(new Vrm.VrmImporter(camera));
            try
            {
                var load=slot.SwitchAsync(path);while(!load.IsCompleted)yield return null;
                Assert.IsTrue(load.GetAwaiter().GetResult());
                var model=Object.FindObjectsByType<UniVRM10.Vrm10Instance>(FindObjectsSortMode.None).Single(x=>x.gameObject.activeSelf);
                var spring=model.SpringBone.Springs.Single(s=>s.Name=="Test hair");var authored=spring.ColliderGroups.ToArray();
                var joint=spring.Joints[0];float drag=joint.m_dragForce,gravity=joint.m_gravityPower;
                var cloth=model.SpringBone.Springs.Single(s=>s.Name=="Test skirt").Joints[0];float radius=cloth.m_jointRadius;
                int groups=model.SpringBone.ColliderGroups.Count;
                var frame=new AvatarFrame{Zoom=1,Delta=.02f,Sitting=true,WindowProne=true,SeatHeight=.4f,Motion=new Motion{State=Activity.Seat}};
                for(int cycle=0;cycle<3;cycle++)
                {
                    for(int i=0;i<85;i++)
                    {
                        slot.Current.ApplyFrame(frame);yield return null;
                        Assert.IsFalse(float.IsNaN(spring.Joints[1].transform.position.x));
                    }
                    Assert.Greater(cloth.m_jointRadius,radius,"Skirt mesh width must expand its tail-point contact radius");
                    Assert.AreEqual(groups+3,model.SpringBone.ColliderGroups.Count);
                    Assert.AreEqual(authored.Length+1,spring.ColliderGroups.Count,"Support groups must not accumulate");
                    Assert.IsTrue(spring.ColliderGroups.All(g=>g.Colliders.Distinct().Count()==g.Colliders.Count));
                    frame.WindowProne=false;slot.Current.ApplyFrame(frame);yield return null;
                    CollectionAssert.AreEqual(authored,spring.ColliderGroups);
                    Assert.AreEqual(groups,model.SpringBone.ColliderGroups.Count);
                    Assert.AreEqual(drag,joint.m_dragForce);Assert.AreEqual(gravity,joint.m_gravityPower);
                    Assert.AreEqual(radius,cloth.m_jointRadius,"Leaving the window must restore the authored cloth radius");
                    frame.WindowProne=true;
                }
            }
            finally{Object.Destroy(go);File.Delete(path);}
        }

        [UnityTest] public IEnumerator RealVrm()
        {
            var go=new GameObject("Preview");
            var camera=go.AddComponent<Camera>();
            camera.orthographic=true;
            camera.orthographicSize=1;
            camera.transform.position=Vector3.forward*4;
            camera.transform.rotation=Quaternion.Euler(0,180,0);
            using var slot=new AvatarSlot(new Vrm.VrmImporter(camera));
            try
            {
                string sample=Path.Combine(Application.streamingAssetsPath,"Orbit.vrm");
                var local=Path.Combine(Application.dataPath,"../Samples/Characters/OrbitClassic.vrm");
                foreach(var path in new[]{sample,local,sample})
                {
                    Assert.IsTrue(File.Exists(path),"Missing original VRM sample");
                    var load=slot.SwitchAsync(path);
                    while(!load.IsCompleted) yield return null;
                    Assert.IsTrue(load.GetAwaiter().GetResult());
                    Assert.AreEqual(path==local?"VRM 0.x":"VRM 1.0",slot.Current.Info.Format);
                    slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,GazeX=.8f});
                    Assert.IsTrue(slot.Current.TryAnchor("head",out var x,out var y));
                    Assert.That(y,Is.InRange(0f,1f));
                    Debug.Log("VRM loaded "+slot.Current.Info.Format+" head "+x+","+y);
                    string fixture=Path.Combine(Application.dataPath,"../Samples/Motions/Curious.vrma");
                    Assert.IsTrue(File.Exists(fixture),"Missing sample gesture");
                    var clip=Vrm.VrmaClip.Read(fixture);
                    Assert.AreEqual(3f,clip.Duration);
                    Assert.AreEqual(2,clip.Bones.Count);
                    Assert.AreEqual(.55f,clip.Faces["relaxed"].Scalar(1.5f),.001f);
                    var bank=(Vrm.IMotionBank)slot.Current;
                    bank.Bind(Activity.Idle,new(){clip});
                    Assert.AreEqual(Support.Missing,slot.Current.Play("Idle",1,true,0));
                    Assert.AreEqual(Support.Applied,slot.Current.Play("Idle",0,true,0));
                    for(int i=0;i<10;i++)slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.1f});
                    Assert.IsTrue(slot.Current.TryAnchor("head",out var headStart,out _));
                    slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Layer=MotionLayer.Face,Delta=.05f});
                    Assert.IsTrue(slot.Current.TryAnchor("head",out var headAfter,out _));
                    Assert.IsTrue(float.IsFinite(headStart) && float.IsFinite(headAfter));
                    slot.Current.Stop(.2f);
                    for(int i=0;i<4;i++)slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.1f});
                    var gait=Vrm.VrmaClip.Read(Path.Combine(Path.GetDirectoryName(fixture),"Stroll.vrma"));
                    Assert.AreEqual(17,gait.Bones.Count);
                    Assert.NotNull(gait.Height);
                    Assert.AreEqual(.9f,gait.SourceHeight,.001f);
                    bank.Bind(Activity.Walk,new(){gait});
                    Assert.AreEqual(Support.Applied,slot.Current.Play("Walk",0,true,.15f));
                    var stats=(Vrm.IContactStats)slot.Current;
                    float before=0,after=0;
                    for(int i=0;i<90;i++)
                    {
                        slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.02f,WindowPixels=5,
                            Motion=new Motion{State=Activity.Walk,Age=i*.02f,Stride=i*5*2*Mathf.PI/260,Direction=1}});
                        before+=stats.TargetError;after+=stats.SolvedError;
                    }
                    Assert.Greater(before,0);
                    Assert.Less(after,before);
                    slot.Current.Stop(0);
                    // Finish the walk-to-idle blend before testing a precise idle hand target.
                    for(int i=0;i<20;i++)slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.025f});
                    Assert.IsTrue(slot.Current.TryAnchor("leftHand",out var hx,out var hy));
                    slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.05f,Touching=true,
                        ContactX=hx,ContactY=hy,CursorX=hx,CursorY=hy+.06f});
                    Assert.AreEqual("left",stats.Touch,Path.GetFileName(path));
                    for(int i=0;i<15;i++)slot.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.05f});
                    Assert.AreEqual("none",stats.Touch);
                    yield return null;
                }
                var last=slot.Current;
                var broken=slot.SwitchAsync(sample+".missing.vrm");
                while(!broken.IsCompleted) yield return null;
                Assert.IsTrue(broken.IsFaulted);
                Assert.IsInstanceOf<FileNotFoundException>(broken.Exception.GetBaseException());
                Assert.AreSame(last,slot.Current);
                slot.Clear();
                yield return null;
            }
            finally { Object.Destroy(go); }
        }
    }
}
