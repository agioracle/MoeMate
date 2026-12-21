using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class LifeTests
    {
        static void Advance(CompanionLife life,int frames,Activity state=Activity.Idle)
        {
            for(int i=0;i<frames;i++)life.Tick(.05f,state,false,true);
        }
        [Test] public void FoodNeedsContactAndCannotDoubleConsume()
        {
            var life=new CompanionLife();
            life.Select(Prop.Cake);
            Assert.IsFalse(life.Offer(true,1));
            Advance(life,6);
            Assert.IsFalse(life.Offer(false,1));
            Assert.IsTrue(life.Offer(true,1));
            Assert.IsFalse(life.Offer(true,1));
            Assert.That(life.Fullness,Is.EqualTo(.35f).Within(.001f));
            Advance(life,40);
            Assert.IsFalse(life.Busy);
            Assert.IsFalse(life.Offer(true,1));
        }
        [Test] public void SleepOrDragReleasesItemsAndFullAvatarRejectsFood()
        {
            var life=new CompanionLife(1);
            life.Select(Prop.Smoothie);
            Advance(life,6);
            Assert.IsFalse(life.Offer(true,1));
            Advance(life,1,Activity.Drag);
            Assert.IsFalse(life.Busy);
            life.Select(Prop.Ball);
            Advance(life,6);
            Assert.IsTrue(life.Offer(true,1));
            Advance(life,40);
            Assert.IsFalse(life.Busy);
            life.Select(Prop.Ball);
            Advance(life,1,Activity.Sleep);
            Assert.IsFalse(life.Busy);
        }
        [Test] public void PositionLockAndDragInterruption()
        {
            var b=new Behavior(new BehaviorOptions{enableLocomotion=true,randomizer=1,sway=false},4);
            b.Walk(1,500,500);
            for(int i=0;i<100;i++)
                Assert.AreEqual(Activity.Idle,b.Tick(.05f,false,false,0,0,500,500,true).State);
            Assert.AreEqual(0,b.Tick(.1f,true,false,40,2,500,500).Lean);
            Assert.AreEqual(Activity.Idle,b.Tick(.1f,false,false,0,0,500,500).State);
        }
        [Test] public void SnackSettlesBeforeFade()
        {
            var life=new CompanionLife();
            life.Select(Prop.Custom);
            Advance(life,6);
            Assert.IsTrue(life.Offer(true,1));
            Assert.AreEqual(0,life.BiteProgress);
            Advance(life,2);
            Assert.That(life.Scale,Is.InRange(.72f,.99f));
            Advance(life,2);
            Assert.That(life.Scale,Is.EqualTo(.72f).Within(.001f));
            Advance(life,8);
            Assert.AreEqual(Prop.None,life.Item);
            Assert.IsTrue(life.Consumed);
        }
        [Test] public void ToyTrajectoryIndependentOfFrameLimit()
        {
            float x=0,height=0;
            foreach(int fps in new[]{24,30,60})
            {
                var life=new CompanionLife{CustomToy=true};
                life.Select(Prop.Custom);Advance(life,6);
                Assert.IsTrue(life.Offer(true,1));
                for(int i=0;i<fps;i++)life.Tick(1f/fps,Activity.Seat,false,false);
                Assert.AreEqual(2,life.Bounces);
                if(fps==24){x=life.BallX;height=life.BallHeight;}
                Assert.That(life.BallX,Is.EqualTo(x).Within(.0001f));
                Assert.That(life.BallHeight,Is.EqualTo(height).Within(.0001f));
                Advance(life,12);
                Assert.IsFalse(life.Busy);
                Assert.AreEqual(0,life.Fullness);
            }
        }
        [Test] public void AutonomousCycleYieldsToContact()
        {
            var life=new CompanionLife();
            Advance(life,105);
            Assert.AreEqual(Gesture.Observe,life.Action);
            life.Tick(.05f,Activity.Idle,true,true);
            Assert.AreEqual(Gesture.None,life.Action);
            Advance(life,105);
            Assert.AreEqual(Gesture.Stretch,life.Action);
            Advance(life,245);
            Assert.AreEqual(Gesture.Yawn,life.Action);
            life.Tick(.05f,Activity.Idle,false,false);
            Assert.AreEqual(Gesture.None,life.Action);
        }
        [Test] public void ReorderPreservesPlaybackOptions()
        {
            var pool=new MotionPools();
            pool.Add(Activity.Idle,"a.vrma");
            pool.Add(Activity.Idle,"b.vrma");
            pool.items[0].speed=999;
            pool.items[0].loop=false;
            pool.Move(0,2);
            pool.Normalize();
            Assert.AreEqual("a.vrma",pool.items[1].path);
            Assert.AreEqual(200,pool.items[1].speed);
            Assert.IsFalse(pool.items[1].loop);
            Assert.IsTrue(pool.items[0].loop);
        }
    }
}
