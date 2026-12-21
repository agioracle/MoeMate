using System;
using System.IO;
using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class RecoveryTests
    {
        string dir,path;
        [SetUp]public void Setup(){
            dir=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);path=Path.Combine(dir,"desktop.json");
        }
        [TearDown]public void Clean()=>Directory.Delete(dir,true);

        [Test] public void RecoverOnlyDamagedScope(){
            var store=new SettingsStore();
            var settings=new Settings{x=17,language="en"};
            store.Save(path,settings);
            settings.x=25;settings.language="zh-Hans";
            store.Save(path,settings);
            Assert.AreEqual(25,store.Load(path,out var recovered).x);
            Assert.IsFalse(recovered);
            File.WriteAllText(path,File.ReadAllText(path).Replace("\"x\":25","\"x\":32"));
            var restored=store.Load(path,out recovered);
            Assert.True(recovered);
            Assert.AreEqual("display",store.Restored);
            Assert.AreEqual(17,restored.x);
            Assert.AreEqual("zh-Hans",restored.language);
        }
        [Test] public void WindowPoseRecoversWithDisplayScope()
        {
            var store=new SettingsStore();
            var settings=new Settings{windowProne=true,language="en"};
            store.Save(path,settings);
            settings.windowProne=false;settings.language="zh-Hans";
            store.Save(path,settings);
            File.WriteAllText(path,File.ReadAllText(path).Replace("\"windowProne\":false","\"windowProne\":true"));
            var restored=store.Load(path,out bool recovered);
            Assert.IsTrue(recovered);Assert.AreEqual("display",store.Restored);
            Assert.IsTrue(restored.windowProne);Assert.AreEqual("zh-Hans",restored.language);
        }
        [Test]public void FutureScopeNeverOverwritesData(){
            var store=new SettingsStore();
            store.Save(path,new Settings());
            var newer=File.ReadAllText(path).Replace("\"version\":1,","\"version\":3,");
            File.WriteAllText(path,newer);
            var state=store.Load(path,out bool safe);
            Assert.True(safe && store.ReadOnly);
            Assert.Throws<IOException>(()=>store.Save(path,state));
            Assert.AreEqual(newer,File.ReadAllText(path));
        }
        [Test]public void BrokenPrimaryAndBackupStayRecoverable(){
            var store=new SettingsStore();
            File.WriteAllText(path,"{");
            File.WriteAllText(path+".bak","{\"x\":14,\"version\":2}");
            Assert.AreEqual(14,store.Load(path,out var safe).x);
            Assert.True(safe);
            File.WriteAllText(path+".bak","{");
            store.Load(path,out safe);
            Assert.True(store.ReadOnly && safe);
        }
    }
}
