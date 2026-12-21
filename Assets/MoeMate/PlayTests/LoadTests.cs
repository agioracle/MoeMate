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
