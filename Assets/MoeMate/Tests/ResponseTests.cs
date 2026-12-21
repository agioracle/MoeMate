using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class ResponseTests
    {
        [Test] public void EyesLeadHeadAndSpineFades(){
            var r=new LookResponse();
            r.Update(.05f,1,0,1,true);
            Assert.That(r.EyeX,Is.GreaterThan(r.HeadX));
            Assert.That(r.HeadX,Is.GreaterThan(r.Spine));
            for(int i=0;i<30;i++)r.Update(.05f,1,0,1,true);
            Assert.AreEqual(1,r.HeadX,.001);
            for(int i=0;i<5;i++)r.Update(.05f,1,0,1,false);
            Assert.Zero(r.Spine);
            r.Update(0,-1,0,-1,true);
            Assert.AreEqual(1,r.HeadX,.001);
        }
        [Test]public void TrackingIsStableAtDifferentRates(){
            LookResponse Sample(int hz){
                var r=new LookResponse();
                for(int i=0;i<hz/2;i++)r.Update(1f/hz,-.85f,.25f,-.85f,true);
                return r;
            }
            var idle=Sample(24);var moving=Sample(60);
            Assert.AreEqual(idle.HeadX,moving.HeadX,.002);
            Assert.AreEqual(idle.Spine,moving.Spine,.002);
        }
        [Test]public void CalibrationsStayWithTheirActor(){
            var s=Settings.Parse("{library:[{id:'aa',path:'a.vrm'},{id:'bb',path:'b.vrm'}]}");
            var a=s.library[0].preferences.rig;
            a.headYaw=330;a.hands=false;a.face["Happy"]="custom";a.face["Unknown"]="x";
            var t=Settings.Parse(s.Serialize());
            var mapped=t.library[0].preferences.rig;
            Assert.AreEqual(90,mapped.headYaw);
            Assert.False(mapped.hands);
            Assert.AreEqual("custom",mapped.face["Happy"]);
            Assert.AreEqual(1,mapped.face.Count);
            Assert.IsEmpty(t.library[1].preferences.rig.face);
            Assert.AreEqual(45,t.library[1].preferences.rig.headYaw);
        }
    }
}
