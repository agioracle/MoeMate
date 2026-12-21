using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoeMate.PlayTests
{
    public class InteractionTests
    {
        [UnityTest]public IEnumerator PausedMenuReleasesHoveredHandWithoutAnimationTime(){
            var go=new GameObject("Paused interaction camera");var camera=go.AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=1;camera.aspect=.7f;
            camera.transform.position=Vector3.forward*4;camera.transform.rotation=Quaternion.Euler(0,180,0);
            using var slot=new AvatarSlot(new Vrm.VrmImporter(camera));
            try{
                var load=slot.SwitchAsync(Path.Combine(Application.streamingAssetsPath,"Orbit.vrm"));
                while(!load.IsCompleted)yield return null;
                Assert.IsTrue(load.GetAwaiter().GetResult());var actor=slot.Current;
                var frame=new AvatarFrame{Zoom=1,Delta=.02f,Rig=new RigResponse()};
                for(int i=0;i<30;i++)actor.ApplyFrame(frame);
                actor.TryAnchor("leftHand",out float x,out float y);
                frame.HoverRegion="left";frame.CursorX=x;frame.CursorY=y;
                for(int i=0;i<30;i++)actor.ApplyFrame(frame);
                Assert.AreEqual("left",((IAvatarContactStats)actor).Touch);
                frame.HoverRegion=null;frame.Delta=0;
                actor.ApplyFrame(frame);
                Assert.AreEqual("none",((IAvatarContactStats)actor).Touch,"Opening a paused menu must release contact even when animation time is zero");
            }finally{Object.Destroy(go);}
        }
        [UnityTest]public IEnumerator HoverUsesModelRegionsAndReleasesForPriorityActions(){
            var go=new GameObject("Interaction camera");var camera=go.AddComponent<Camera>();
            camera.orthographic=true;camera.orthographicSize=1;camera.aspect=.7f;
            camera.transform.position=Vector3.forward*4;camera.transform.rotation=Quaternion.Euler(0,180,0);
            using var slot=new AvatarSlot(new Vrm.VrmImporter(camera));
            try{
                foreach(var path in new[]{Path.Combine(Application.streamingAssetsPath,"Orbit.vrm"),
                    Path.Combine(Application.dataPath,"../Samples/Characters/OrbitClassic.vrm")}){
                    var load=slot.SwitchAsync(path);while(!load.IsCompleted)yield return null;
                    Assert.IsTrue(load.GetAwaiter().GetResult());var actor=slot.Current;
                    var frame=new AvatarFrame{Zoom=1,Delta=.02f,Rig=new RigResponse(),HeadWeight=1,EyeWeight=1,SpineWeight=1};
                    void Settle(int n=35){for(int i=0;i<n;i++){frame.Seconds+=frame.Delta;actor.ApplyFrame(frame);}}
                    Settle();
                    Assert.IsTrue((actor.Info.Interactions&InteractionFeature.HeadPat)!=0);
                    Assert.IsTrue((actor.Info.Interactions&InteractionFeature.Hands)!=0);
                    Assert.IsTrue(actor.TryAnchor("head",out float x,out float y));
                    Assert.IsTrue(actor.HitTest(x,y,out var region));Assert.AreEqual("head",region);
                    frame.HoverRegion="head";frame.CursorX=x;frame.CursorY=y;Settle();
                    Assert.AreEqual("head",((IAvatarContactStats)actor).Touch);
                    frame.HoverRegion=null;Settle();Assert.AreEqual("none",((IAvatarContactStats)actor).Touch);
                    actor.TryAnchor("leftHand",out x,out y);actor.HitTest(x,y,out region);Assert.AreEqual("left",region);
                    frame.HoverRegion="left";frame.CursorX=x;frame.CursorY=y;Settle();
                    Assert.AreEqual("left",((IAvatarContactStats)actor).Touch);
                    frame.CursorX+=.035f;frame.CursorY+=.06f;Settle();
                    actor.TryAnchor("leftHand",out x,out y);Assert.IsTrue(float.IsFinite(x+y));
                    frame.Dragging=true;frame.Motion=new Motion{State=Activity.Drag};Settle();
                    Assert.AreEqual("none",((IAvatarContactStats)actor).Touch);
                    frame.Dragging=false;frame.Sitting=true;frame.WindowProne=true;frame.Motion=new Motion{State=Activity.Seat};Settle();
                    Assert.AreEqual("none",((IAvatarContactStats)actor).Touch,"Window support overrides arm reach");
                    frame.HoverRegion=null;frame.Sitting=frame.WindowProne=false;
                    var hands=new System.Collections.Generic.List<Vector2>();
                    for(int pose=0;pose<Behavior.IdlePoseCount;pose++){
                        frame.Motion=new Motion{State=Activity.Idle,Previous=pose,Variant=pose,Mix=1};Settle();
                        actor.TryAnchor("leftHand",out x,out y);Assert.IsTrue(float.IsFinite(x+y));hands.Add(new Vector2(x,y));
                    }
                    Assert.Greater(Vector2.Distance(hands[0],hands[7]),.005f,"The new hands-behind pose must change the silhouette");
                    frame.WindowProne=true;frame.Touching=true;
                    actor.TryAnchor("head",out x,out y);frame.ContactX=x;frame.ContactY=y;Settle();
                    Assert.AreEqual("head",((IAvatarContactStats)actor).Touch,"The saved prone preference must not disable detached manual touch");
                    frame.Sitting=true;frame.Motion=new Motion{State=Activity.Seat};Settle();
                    Assert.AreEqual("head",((IAvatarContactStats)actor).Touch,"Explicit manual interaction remains available on the ledge");
                    frame.Touching=false;frame.HoverRegion="head";Settle();
                    Assert.AreEqual("none",((IAvatarContactStats)actor).Touch,"Only autonomous hover yields to window support");
                }
            }finally{Object.Destroy(go);}
        }
    }
}
