using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class DesktopTests
    {
        [Test] public void WheelOrderSurvivesReloadAndRejectsMissingOrContextOnlyCommands()
        {
            var settings=Settings.Parse("{}");
            var order=new[]{1,8,5,7,9,2,10,11};
            Assert.IsTrue(settings.SetWheelOrder(order));
            Assert.IsFalse(settings.SetWheelOrder(new[]{1,8,5,7,9,2,10,12}));
            Assert.IsFalse(settings.SetWheelOrder(new[]{1,8,5,7,9,2,10,10}));
            Assert.IsFalse(settings.SetWheelOrder(null));
            CollectionAssert.AreEqual(order,settings.wheelOrder);
            CollectionAssert.AreEqual(order,Settings.Parse(@"{""wheelOrder"":[1,8,5,7,9,2,10,11]}").wheelOrder);
            CollectionAssert.AreEqual(Settings.DefaultWheel(),Settings.Parse(@"{""wheelOrder"":[7,1]}").wheelOrder);
        }
        [Test] public void DeliverySeparatesClausesAndReleasesPose()
        {
            var plan=new Delivery("好开心！要走吗？对不起。",null);
            Assert.Greater(plan.At(.23f,0).Smile,.2f);
            Assert.Greater(plan.At(plan.Duration*.5f,0).Tilt,1);
            Assert.Greater(plan.At(plan.Duration*.83f,0).Concern,.2f);
            Assert.AreEqual(0,plan.At(plan.Duration,1).Nod);
            Assert.AreEqual(0,new Delivery("不开心。",null).At(.4f,0).Smile);
        }
        [Test] public void ShuffleVisitsEveryItemBeforeRepeating()
        {
            var list=new Playlist(PoolOrder.Shuffle,new System.Random(45));
            Assert.AreEqual(-1,list.Next());
            for(int i=0;i<5;i++)list.Add(1);
            int last=-1;
            for(int cycle=0;cycle<20;cycle++)
            {
                var set=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<5;i++)
                {
                    int next=list.Next();
                    Assert.AreNotEqual(last,next);
                    Assert.IsTrue(set.Add(next));
                    last=next;
                }
            }
        }
        [Test] public void WeightedDrawAndSequentialFallback()
        {
            var weighted=new Playlist(PoolOrder.Weighted,new System.Random(5));
            weighted.Add(1);weighted.Add(9);
            int count=0;
            for(int i=0;i<10000;i++)count+=weighted.Next();
            Assert.That(count,Is.InRange(8800,9200));
            var legacy=Settings.Parse("{}").orbitMotions;
            Assert.AreEqual(PoolOrder.Sequential,legacy.Order(Activity.Idle));
        }
        [Test] public void PoolsSeparateProfilesAndStates()
        {
            var data=Settings.Parse(@"{""library"":[{""id"":""a"",""path"":""a.vrm""}]}");
            var pool=data.library[0].motions;
            pool.Add(Activity.Idle,"a.vrma");
            pool.Add(Activity.Idle,"a.vrma");
            pool.Add(Activity.Seat,"a.vrma");
            Assert.AreEqual(2,pool.items.Count);
            Assert.IsEmpty(data.orbitMotions.items);
            pool.items.Add(null);
            pool.Add(Activity.Drag,"broken.vrm");
            pool.Normalize();
            Assert.AreEqual(2,pool.items.Count);
        }
        [Test] public void FootAnchorMigratesWithoutChangingWindowOrLibrary()
        {
            var data=Settings.Parse(@"{""version"":1,""x"":-380,""anchor"":0.08,""edge"":1,""selected"":""model"",""library"":[{""id"":""model"",""path"":""a.vrm""}]}");
            Assert.AreEqual(2,data.version);
            Assert.AreEqual(-380,data.x);
            Assert.AreEqual(1,data.edge);
            Assert.AreEqual(.4f,data.anchor);
            Assert.AreEqual("a.vrm",data.Find(data.selected).path);
            Assert.AreEqual(.7f,data.headBlend);
        }
        [Test] public void LocalesAreCompleteAndUnknownLanguagesUseEnglish()
        {
            Assert.AreEqual(13,Words.Codes.Length);
            foreach(var line in UnityEngine.Resources.Load<UnityEngine.TextAsset>("Interface").text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var cells=line.Split('|');
                Assert.AreEqual(Words.Codes.Length,cells.Length,line);
                foreach(var cell in cells)Assert.IsFalse(string.IsNullOrWhiteSpace(cell),line);
            }
            foreach(var lang in Words.Codes)
            {
                var dictionary=Words.Read(lang);
                Assert.That(dictionary.Count,Is.GreaterThan(180));
                Assert.IsTrue(dictionary["Import VRM…"].Contains("VRM"));
            }
            Assert.AreEqual("Character",Words.Read("invalid")["Character"]);
            Assert.AreEqual("en",Settings.Parse(@"{""language"":""xx""}").language);
        }
        [Test] public void WelcomeRunsForNewUsersOnly()
        {
            Assert.IsFalse(new Settings().tutorialDone);
            Assert.IsTrue(Settings.Parse("{}").tutorialDone);
            Assert.IsFalse(Settings.Parse(@"{""tutorialDone"":false}").tutorialDone);
            foreach(var code in Words.Codes){
                var labels=Words.Read(code);
                foreach(var key in new[]{"Tour time","Tour edge","Tour actions","Tour library","Tour language","Reset scope"})
                    Assert.AreNotEqual(key,labels[key]);
            }
        }
        [Test] public void PaletteNormalizesAndRoundTrips()
        {
            var s=new Settings();s.SetColors(4,-.25f,4);
            Assert.AreEqual(.75f,s.uiHueShift);Assert.AreEqual(2,s.theme);Assert.AreEqual(2,s.uiSaturation);
            s.SetColors(0,float.NaN,float.PositiveInfinity);
            Assert.AreEqual(0,s.uiHueShift);Assert.AreEqual(1,s.uiSaturation);
            var saved=Settings.Parse(@"{""theme"":1,""uiHueShift"":0.36,""uiSaturation"":0,""edgeHide"":true}");
            Assert.AreEqual(.36f,saved.uiHueShift);Assert.IsTrue(saved.edgeHide);
            Assert.AreEqual(0,saved.uiSaturation);
        }
        [Test] public void ResetAndUndoKeepLiveRecords()
        {
            var s=new Settings{edgeHide=true,language="ja",tutorialDone=true,large=true,selected="a"};
            s.blocked.Add("com.example.app");s.dance.allowedApps.Add("music");
            s.library.Add(new Profile{id="a"});s.reminders.Start(100,20);
            var reset=s.WindowDefaults();
            Assert.IsFalse(reset.edgeHide || reset.large);Assert.AreEqual(0,reset.blocked.Count);
            Assert.AreSame(s.library,reset.library);Assert.AreSame(s.dialogue,reset.dialogue);
            Assert.IsTrue(reset.tutorialDone);Assert.AreEqual("ja",reset.language);
            Assert.AreEqual("music",reset.dance.allowedApps[0]);
            reset.reminders.Start(200,30);reset.selected="b";
            var undo=reset.WithWindowControls(s);
            Assert.IsTrue(undo.large && undo.edgeHide);Assert.AreEqual(1,undo.blocked.Count);
            Assert.AreEqual(2,undo.reminders.items.Count);Assert.AreEqual("b",undo.selected);
        }
        [Test] public void WindowPosePersistsAndResetsWithWindowControls()
        {
            Assert.IsFalse(Settings.Parse("{}").windowProne);
            var s=Settings.Parse(new Settings{windowProne=true}.Serialize());
            Assert.IsTrue(s.windowProne);
            var reset=s.WindowDefaults();
            Assert.IsFalse(reset.windowProne);
            Assert.IsTrue(reset.WithWindowControls(s).windowProne);
            foreach(var code in Words.Codes)
                foreach(var key in new[]{"Window pose","Sit on window","Lie prone on window"})
                    if(code!="en")Assert.AreNotEqual(key,Words.Read(code)[key]);
        }
        [Test] public void SaverPresetsAndDefaults()
        {
            foreach(int timeout in Settings.Timeouts)
                Assert.AreEqual(timeout,Settings.Parse("{\"saver\":"+timeout+"}").saver);
            Assert.AreEqual(0,Settings.Parse(@"{""saver"":1}").saver);
        }
        [Test] public void NewSeatSettingsAndGazeWeightsAreBounded()
        {
            var data=Settings.Parse(@"{""version"":2,""anchor"":0.45,""headBlend"":7,""eyeBlend"":-1,""windowSitYOffset"":-40,""windowSitCliffOffset"":2}");
            Assert.AreEqual(.45f,data.anchor);
            Assert.AreEqual(1f,data.headBlend);
            Assert.AreEqual(0f,data.eyeBlend);
            Assert.AreEqual(-.1f,data.windowSitYOffset);
            Assert.AreEqual(.4f,data.windowSitCliffOffset);
        }
    }
}
