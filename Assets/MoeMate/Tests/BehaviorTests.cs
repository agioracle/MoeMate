using NUnit.Framework;
namespace MoeMate.Tests
{
    public class BehaviorTests
    {
        static Motion Tick(Behavior b,int frames,bool drag=false,bool sit=false)
        {
            Motion m=default;
            for(int i=0;i<frames;i++)m=b.Tick(.05f,drag,sit,drag?40:0,0,1000,1000);
            return m;
        }
        [Test] public void StrideTracksRigWithoutChangingTravel()
        {
            float Phase(float cycle){
                var b=new Behavior(new BehaviorOptions(),2);
                b.Walk(1,800,800);
                Tick(b,1);
                b.Moved(15,cycle);
                return b.Current.Stride;
            }
            Assert.AreEqual(Phase(150),Phase(300)*2,.00001);
            Assert.AreEqual(Phase(260),Phase(float.NaN));
        }
        [Test] public void IdleBlendsAndKeepsSleepClock()
        {
            var b=new Behavior(new BehaviorOptions{enableSleep=true},1);
            var m=Tick(b,203);
            Assert.AreEqual(1,m.Variant);
            Assert.That(m.Mix,Is.InRange(.05f,.3f));
            Assert.AreEqual(Activity.Sleep,Tick(b,402).State);
            Assert.AreEqual(Activity.Drag,Tick(b,4,true).State);
            Assert.AreEqual(Activity.Seat,Tick(b,1,false,true).State);
            Assert.AreEqual(Activity.Seat,Tick(b,660,false,true).State);
            Assert.AreEqual(Activity.Idle,Tick(b,1).State);
        }
        [Test] public void WalkUsesActualDistanceAndStopsAtBoundary()
        {
            var b=new Behavior(new BehaviorOptions(),2);
            b.Walk(-1,0,800);
            Tick(b,1);
            Assert.That(b.Step,Is.InRange(.1f,12.5f));
            b.Moved(8);
            Assert.Greater(b.Current.Stride,0);
            b.Moved(0);
            Assert.AreEqual(Activity.Idle,b.Current.State);
        }
        [Test] public void DragInterruptsWalkAndDecays()
        {
            var b=new Behavior(new BehaviorOptions(),3);
            b.Walk(1,600,800);
            Assert.AreEqual(Activity.Walk,Tick(b,1).State);
            var m=Tick(b,8,true);
            Assert.Less(m.Lean,-1);
            Assert.AreEqual(0,b.Step);
            Assert.Less(System.Math.Abs(Tick(b,80).Lean),.1f);
        }
        [Test] public void WanderDoesNotStarveSleep()
        {
            var b=new Behavior(new BehaviorOptions{enableLocomotion=true,enableSleep=true},7);
            for(int i=0;i<610 && b.Current.State==Activity.Idle;i++)Tick(b,1);
            Assert.AreEqual(Activity.Walk,b.Current.State);
            b.Moved(1000);
            Assert.AreEqual(Activity.Sleep,Tick(b,610).State);
            b.Smile();
            Assert.AreEqual(Activity.Idle,b.Current.State);
            Assert.Greater(Tick(b,2).Smile,0);
            Assert.AreEqual(0,Tick(b,36).Smile);
        }
        [Test] public void AutomaticDirectionUsesRoomAndToleratesRounding()
        {
            var b=new Behavior(new BehaviorOptions{windowSpeed=.1f},3);
            b.Walk(0,1200,435);
            Tick(b,1);
            b.Moved(0);
            Assert.AreEqual(Activity.Walk,b.Current.State);
            Assert.Less(b.Step,0);
            b.Moved(1);
            Assert.Greater(b.Current.Stride,0);
        }
        [Test] public void ExistingPreferencesKeepWanderAndSleepOff()
        {
            var options=Desktop.Settings.Parse(@"{""version"":2}").behavior;
            Assert.IsFalse(options.enableSleep || options.enableLocomotion);
            var b=new Behavior(options,123);
            Assert.AreEqual(Activity.Idle,Tick(b,2400).State);
        }
    }
}
