using NUnit.Framework;

namespace MoeMate.Tests
{
    public class TemperamentTests
    {
        [Test] public void NightRestDoesNotWakeManualSleep()
        {
            var t=new Temperament(new CharacterPreferences{nightRest=true});
            Reaction r=default;
            t.Tick(.1f,Activity.Sleep,false,7,ref r);
            Assert.IsFalse(t.Rise);
            for(int i=0;i<310 && !t.Rest;i++) t.Tick(.1f,Activity.Idle,false,23,ref r);
            Assert.IsTrue(t.Rest);
            t.Tick(.1f,Activity.Sleep,false,6,ref r);
            Assert.IsFalse(t.Rise);
            t.Tick(.1f,Activity.Sleep,false,7,ref r);
            Assert.IsTrue(t.Rise);
        }
        [Test] public void ContactInterruptsSeekingAndRespectsCooldown()
        {
            var p=new CharacterPreferences{nearbySeat=true,personality=Personality.Shy};
            var t=new Temperament(p);
            Reaction r=default;
            for(int i=0;i<110;i++)t.Tick(.1f,Activity.Idle,false,10,ref r);
            t.Reward(true);t.Reward(true);
            Assert.AreEqual(.01f,p.bond);
            t.Tick(.1f,Activity.Idle,false,10,ref r);
            Assert.AreEqual(Feeling.Bashful,t.Feeling);
            for(int i=0;i<100;i++){t.Tick(.1f,Activity.Idle,false,10,ref r);Assert.IsFalse(t.SeekSeat);}
            for(int i=0;i<30 && !t.SeekSeat;i++)t.Tick(.1f,Activity.Idle,false,10,ref r);
            Assert.IsTrue(t.SeekSeat);
        }
    }
}
