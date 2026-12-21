using NUnit.Framework;
namespace MoeMate.Tests
{
    public class DanceTests
    {
        [Test] public void AudioRulesRequireSignalAndAnyListedRunningApp()
        {
            var d=Desktop.Settings.Parse(@"{}").dance;
            Assert.IsTrue(d.sync);
            Assert.IsTrue(d.CanAutoDance(true,true,false));
            d.ToggleApp("org.example.a");d.ToggleApp("org.example.b");
            Assert.IsFalse(d.CanAutoDance(true,true,false));
            Assert.IsFalse(d.CanAutoDance(false,true,true));
            Assert.IsFalse(d.CanAutoDance(true,false,true));
            Assert.IsTrue(d.CanAutoDance(true,true,true));
            d.ToggleApp("org.example.a");Assert.AreEqual(1,d.allowedApps.Count);
            d.ToggleApp("");Assert.IsEmpty(d.allowedApps);
        }
        [Test] public void SnapshotStopsExtrapolatingWhenPausedAndExpires()
        {
            var s=new DanceSnapshot{playing=true,stamp=1000,position=1.9f,duration=2,rate=2};
            Assert.AreEqual(.1f,s.ClipAt(s.Age(1100)),.001f);
            Assert.AreEqual(.25f,s.Age(1500));
            s.paused=true;Assert.AreEqual(1.9f,s.ClipAt(s.Age(1500)));
            Assert.IsFalse(s.Fresh(2600));Assert.IsFalse(s.Fresh(700));
        }
        [Test] public void PreloadedClipWaitsForSharedStart()
        {
            var s=new DanceSnapshot{stamp=200,startAt=1700,rate=.5f,duration=2};
            Assert.IsFalse(s.Started(1699));
            Assert.IsTrue(s.Started(1700));
            Assert.AreEqual(.05f,s.ClipAt(s.Age(1800)),.001f);
        }
        [Test] public void FollowerRecoversAfterInterruptionAndSeek()
        {
            var clock=new DanceClock();clock.Seek(.5f,new DanceSettings());
            Assert.AreEqual(7.5f,clock.Elapsed);
            var s=new DanceSnapshot{playing=true,elapsed=6,beats=2,pose=new DancePose{slot=8,phase=7.9f,blend=1}};
            clock.Follow(s,100,true);Assert.IsFalse(clock.Playing);
            clock.Follow(s,100,false);Assert.IsTrue(clock.Playing);
            Assert.AreEqual(.1f,clock.Pose.phase,.001f);Assert.AreEqual(8,clock.Pose.slot);
        }
        [Test] public void MediaFormatsAndEnhancedFoundation(){
            foreach(var ext in new[]{"wav","mp3","m4a","aac","ogg","aiff","flac"})Assert.True(Desktop.MediaFiles.Supported("local."+ext));
            Assert.False(Desktop.MediaFiles.Supported("local.mp4"));
            var manager=new UnityEditor.SerializedObject(UnityEditor.AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            var property=manager.FindProperty("m_AudioFoundation");
            Assert.AreEqual("Enhanced",property.enumNames[property.enumValueIndex]);
        }
        [Test] public void LinkRejectsReorderedAndNonFiniteSamples()
        {
            var first=new DanceSnapshot{stamp=900,sequence=15,rate=1};
            var second=new DanceSnapshot{stamp=900,sequence=16,rate=1};
            Assert.True(second.AcceptAfter(first,1000));
            Assert.False(first.AcceptAfter(second,1000));
            Assert.False(first.AcceptAfter(first,1000));
            second.position=float.NaN;
            Assert.False(second.AcceptAfter(first,1000));
            second.position=0;second.stamp=5000;second.sequence=1;
            Assert.True(second.AcceptAfter(first,5000));
            Assert.False(second.AcceptAfter(null,7000));
        }
#if UNITY_EDITOR_OSX
        [System.Runtime.InteropServices.DllImport("libc")]
        static extern int symlink(string source,string destination);
        [Test] public void DanceScanSkipsLinksAndLoops()
        {
            var dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(),System.Guid.NewGuid().ToString()));
            string self=System.IO.Path.Combine(dir.FullName,"self");
            string track=System.IO.Path.Combine(dir.FullName,"ignored.vrma");
            try{
                string path=System.IO.Path.Combine(dir.FullName,"a.vrma");
                System.IO.File.WriteAllText(path,"");
                Assert.AreEqual(0,symlink(dir.FullName,self));
                Assert.AreEqual(0,symlink(path,track));
                Assert.AreEqual(1,new Desktop.MotionPools().ScanDance(dir.FullName));
            }finally{
                System.IO.File.Delete(track);
                if(System.IO.Directory.Exists(self))System.IO.Directory.Delete(self);
                dir.Delete(true);
            }
        }
#endif
        [Test] public void NestedDanceMetadataAndDepthBudget()
        {
            var dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(),System.Guid.NewGuid().ToString()));
            try{
                var inner=dir.CreateSubdirectory("folder");
                string path=System.IO.Path.Combine(inner.FullName,"test.vrma");
                System.IO.File.WriteAllText(path,"");
                System.IO.File.WriteAllText(System.IO.Path.ChangeExtension(path,".json"),
                    @"{""songName"":""Star"",""mmdAuthor"":""QA"",""media"":""local.wav""}");
                for(int i=0;i<Desktop.MotionPools.MaxDepth;i++)inner=inner.CreateSubdirectory("child");
                System.IO.File.WriteAllText(System.IO.Path.Combine(inner.FullName,"hidden.vrma"),"");
                var list=new Desktop.MotionPools();
                Assert.AreEqual(1,list.ScanDance(dir.FullName));
                var saved=new Desktop.Settings{orbitMotions=list}.Serialize();
                var restored=Desktop.Settings.Parse(saved).orbitMotions;
                Assert.AreEqual("Star",restored.items[0].Title);
                Assert.AreEqual("QA",restored.items[0].author);
                Assert.AreEqual(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),"local.wav"),restored.items[0].media);
                Assert.AreEqual(0,restored.ScanDance(dir.FullName));
            }finally{dir.Delete(true);}
        }
        [Test] public void ScanOnlyLocalVrmaAndPreserveDisabledRows()
        {
            string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),System.Guid.NewGuid().ToString());
            System.IO.Directory.CreateDirectory(dir);
            try{
                foreach(string name in new[]{"b.VRMA","a.vrma","c.vmd","d.me"})System.IO.File.WriteAllText(System.IO.Path.Combine(dir,name),"");
                var library=new Desktop.MotionPools();
                Assert.AreEqual(2,library.ScanDance(dir));
                Assert.AreEqual("a.vrma",System.IO.Path.GetFileName(library.items[0].path));
                library.items[0].enabled=false;
                Assert.AreEqual(0,library.ScanDance(dir));
                Assert.IsFalse(library.items[0].enabled);
            }finally{System.IO.Directory.Delete(dir,true);}
        }
        [Test] public void RejectMalformedSpeechAndClampVolumes()
        {
            var options=new FeedbackOptions{voice=float.NaN,effect=2,menu=-3,theme=9};options.Normalize();
            Assert.AreEqual(0,options.voice);Assert.AreEqual(1,options.effect);Assert.AreEqual(0,options.menu);Assert.AreEqual(3,options.theme);
            Assert.Throws<System.IO.InvalidDataException>(()=>VoiceSample.Read(new System.IO.MemoryStream(new byte[44])));
        }
        [Test] public void NightAndQualityFallback()
        {
            Assert.AreEqual(1,LightOptions.Sun(13),.001);
            Assert.AreEqual(0,LightOptions.Sun(1),.001);
            var light=new LightOptions{samples=16,intensity=3,saturation=-1};
            light.Normalize();Assert.AreEqual(1,light.samples);Assert.AreEqual(2,light.intensity);Assert.AreEqual(0,light.saturation);
            light.Preset(2);Assert.AreEqual(8,light.samples);Assert.IsTrue(light.ao && light.bloom);
            light.Preset(0);Assert.IsFalse(light.ao || light.bloom);
        }
        [Test] public void OneClickDoesNotStartDancing()
        {
            var p=new Pulse();
            p.Update(.04f,.4f,.01f,0,0);
            for(int i=1;i<=50;i++){
                p.Update(.04f,0,.01f,i*.04);
                Assert.IsFalse(p.Active);
            }
        }
        [Test] public void PulseEstimatesTempoAndReleasesOnSilence()
        {
            var p=new Pulse();
            for(int i=0;i<250;i++)p.Update(.01f,i%50<4?.2f:0,.01f,i*.01,i%50==0?i*.01:-1);
            Assert.IsTrue(p.Active);Assert.AreEqual(120,p.Bpm,.1);
            for(int i=250;i<500;i++)p.Update(.01f,0,.01f,i*.01);
            Assert.IsFalse(p.Active);Assert.AreEqual(0,p.Bpm);
        }
        [Test] public void AllSlotsPausePinAndInterrupt()
        {
            var s=new DanceSettings{count=24,interval=3};
            var d=new DanceClock();
            for(int i=0;i<24;i++){
                d.Select(i);d.Tick(s,.05f,true,false,false,120,0);
                Assert.AreEqual(i,d.Pose.slot);
            }
            var previous=d.Pose.phase;
            d.Tick(s,.05f,true,false,true,120,0);
            Assert.AreEqual(previous,d.Pose.phase);
            s.pin=9;d.Tick(s,.05f,true,false,false,120,0);Assert.AreEqual(9,d.Pose.slot);
            d.Tick(s,.1f,true,true,false,120,0);Assert.AreEqual(0,d.Pose.blend);
        }
    }
}
