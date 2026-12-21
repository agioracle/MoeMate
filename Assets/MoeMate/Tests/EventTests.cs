using NUnit.Framework;
using MoeMate.Desktop;
using System.Collections.Generic;
using System.IO;
namespace MoeMate.Tests
{
    public class EventTests
    {
        EventContext head=new("head",Activity.Idle,Personality.Playful,false);
        [Test] public void PassiveSmileDoesNotWakeSleepingCharacter()
        {
            var behavior=new Behavior(new BehaviorOptions(),77);
            behavior.Sleep();behavior.EventSmile();
            Assert.AreEqual(Activity.Sleep,behavior.Current.State);
            behavior.Smile();Assert.AreEqual(Activity.Idle,behavior.Current.State);
        }
        [Test] public void FiltersAndIndependentCooldown()
        {
            var a=new MessageRule{trigger="head",state="Idle",style="standard",personality="Playful",cooldown=10};
            var b=new MessageRule{trigger="head",chance=0};
            var pool=new List<MessageRule>{a,b};
            var pick=new EventPicker(50);
            Assert.IsNull(pick.Pick(pool,new EventContext("head",Activity.Walk,Personality.Playful,false),1));
            Assert.IsNull(pick.Pick(pool,new EventContext("head",Activity.Idle,Personality.Playful,true),1));
            Assert.IsNull(pick.Pick(pool,new EventContext("head",Activity.Idle,Personality.Quiet,false),1));
            Assert.AreSame(a,pick.Pick(pool,head,1));Assert.IsNull(pick.Pick(pool,head,10));
            b.chance=100;Assert.AreSame(b,pick.Pick(pool,head,10));
            b.enabled=false;Assert.AreSame(a,pick.Pick(pool,head,11));
        }
        [Test] public void WeightsAndLayers()
        {
            var pool=new List<VoiceRule>{new(){trigger="head"},new(){trigger="head",weight=9},new(){trigger="head",layer=true}};
            var picker=new EventPicker(37);int heavy=0;
            for(int i=0;i<1000;i++)if(picker.Pick(pool,head,i,r=>!r.layer)==pool[1])heavy++;
            Assert.That(heavy,Is.InRange(850,950));Assert.AreSame(pool[2],picker.Pick(pool,head,0,r=>r.layer));
        }
        [Test] public void InvalidMessagesRemovedWithoutDroppingProfile()
        {
            var s=Settings.Parse(@"{""version"":2,""orbitPreferences"":{""messages"":[null,{""text"":""test""},{""text"":""x"",""weight"":0}]}}");
            Assert.AreEqual(1,s.orbitPreferences.messages.Count);
            Assert.AreEqual("test",s.orbitPreferences.messages[0].text);
        }
        [Test] public void LocalFieldsNeverInjectMarkupOrPaths()
        {
            var n=SocialLinks.ParseGame(@"{""type"":""mob_proximity"",""name"":""Zombie"",""distance"":3.25,""player"":""<script>"",""biome"":""Plains""}");
            Assert.AreEqual("Zombie Plains —",n.Expand("<Entity> {biome} {player}"));
            Assert.That(n.Default("!"),Does.Contain("Zombie"));
            Assert.IsNull(SocialLinks.ParseGame(@"{""type"":""chat"",""text"":""untrusted""}"));
            Assert.IsNull(SocialLinks.ParseGame(@"{""type"":""death"",""type"":""rain""}"));
        }
        [Test] public void PackRejectsTraversalAndBadCooldown()
        {
            string dir=Path.Combine(Path.GetTempPath(),System.Guid.NewGuid().ToString());
            Directory.CreateDirectory(dir);
            try{
                foreach(string file in new[]{"../head.wav","/a.wav","x.mp3"}){
                    File.WriteAllText(Path.Combine(dir,"voices.json"),"{\"version\":1,\"rules\":[{\"trigger\":\"head\",\"file\":\""+file+"\"}]}");
                    Assert.Throws<InvalidDataException>(()=>VoiceLibrary.Read(dir));
                }
                Assert.IsFalse(new VoiceRule{cooldown=float.NaN}.Valid());
            }finally{Directory.Delete(dir,true);}
        }
    }
}
