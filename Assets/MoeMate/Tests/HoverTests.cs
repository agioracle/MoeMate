using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class HoverTests
    {
        static void Step(HoverResponse h,HoverOptions o,int frames,string region="head",bool allowed=true){
            for(int i=0;i<frames;i++)h.Update(.05f,region,o,allowed);
        }
        [Test]public void OptInDwellAndInterruption(){
            var h=new HoverResponse();var o=new HoverOptions();
            Step(h,o,40);Assert.IsNull(h.Active);
            o.head=true;Step(h,o,10);Assert.IsNull(h.Active);
            Step(h,o,6);Assert.AreEqual("head",h.Active);
            h.Update(.05f,"head",o,false);Assert.IsNull(h.Active);
            Step(h,o,10);Assert.IsNull(h.Active,"Menus interrupt and apply cooldown");
            h.Reset();Step(h,o,10);Step(h,o,1,"left");Step(h,o,10);
            Assert.IsNull(h.Active,"A pass across another region resets dwell");
        }
        [Test]public void MustLeaveAfterDurationAndCanEnableHandsSeparately(){
            var h=new HoverResponse();var o=new HoverOptions{hands=true,duration=1,delay=.3f,cooldown=.5f};
            Step(h,o,30);Assert.IsNull(h.Active);
            Step(h,o,8,"left");Assert.AreEqual("left",h.Active);
            Step(h,o,100,"left");Assert.IsNull(h.Active);
            Step(h,o,20,"left");Assert.IsNull(h.Active,"No repeated event while parked");
            Step(h,o,12,null);Step(h,o,8,"right");Assert.AreEqual("right",h.Active);
            h.Update(.05f,"right",o,false);Assert.IsNull(h.Active);
        }
        [Test]public void OldAndMalformedSettingsRemainSafeAndActorScoped(){
            var s=Settings.Parse("{version:2,library:[{id:'aa',path:'a.vrm'},{id:'bb',path:'b.vrm'}]}");
            Assert.IsFalse(s.library[0].preferences.hover.head);
            var a=s.library[0].preferences.hover;
            a.head=true;a.delay=float.NaN;a.duration=100;a.cooldown=-2;
            var t=Settings.Parse(s.Serialize());
            Assert.IsTrue(t.library[0].preferences.hover.head);
            Assert.IsFalse(t.library[1].preferences.hover.head);
            Assert.AreEqual(.7f,t.library[0].preferences.hover.delay);
            Assert.AreEqual(8,t.library[0].preferences.hover.duration);
            Assert.AreEqual(.5f,t.library[0].preferences.hover.cooldown);
        }
        [Test]public void DefaultCycleIncludesTenPosesAndRetainsSeatCycle(){
            var b=new Behavior(new BehaviorOptions(),1);
            var seen=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<Behavior.IdlePoseCount;i++){seen.Add(b.Current.Variant);b.NextPose();}
            Assert.AreEqual(10,seen.Count);Assert.AreEqual(0,b.Current.Variant);
            b.Tick(.05f,false,true,0,0,500,500);
            for(int i=0;i<3;i++)b.NextPose();
            Assert.AreEqual(0,b.Current.Variant);
        }
    }
}
