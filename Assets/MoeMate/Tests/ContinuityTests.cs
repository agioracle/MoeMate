using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class ContinuityTests
    {
        readonly string a=new string('A',64),b=new string('B',64);

        [TestCase(1)]
        [TestCase(2)]
        public void OldFilesRetainBindingAfterUpdateAndReimport(int version)
        {
            string json="{version:"+version+",library:[{id:'"+a+"',path:'a.vrm'}]}";
            var data=Settings.Parse(json);
            var actor=data.library.Single();
            Assert.AreEqual(a.ToLowerInvariant(),actor.BindingKey);
            actor.id=b;
            actor.path="b.vrm";
            var other=data.NewProfile(a);
            other.path="a.vrm";
            data.library.Add(other);
            var loaded=Settings.Parse(data.Serialize());
            Assert.AreEqual(a.ToLowerInvariant(),loaded.Find(b).BindingKey);
            Assert.AreNotEqual(loaded.Find(b).BindingKey,loaded.Find(a).BindingKey);
            Assert.AreEqual(other.BindingKey,loaded.Find(a).BindingKey);
        }
        [Test]
        public void ConflictingIdentityDoesNotSilentlyMerge(){
            var data=new Settings();
            data.library.Add(new Profile{id=a,path="a",characterId=a});
            data.library.Add(new Profile{id=b,path="b",characterId=a});
            Assert.IsNull(Settings.Parse(data.Serialize()));
        }
        [Test]
        public void OutfitUsesGuestIdentityAndSurvivesRollback(){
            string root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            try{
                PackEntry Make(string file,int value){
                    byte[] content={(byte)value};
                    using var sha=SHA256.Create();
                    string hash=BitConverter.ToString(sha.ComputeHash(content)).Replace("-","").ToLowerInvariant();
                    var pack=new PackEntry{id="lab.hat",entry=file,sha256=hash,kind="accessory",scene=b.ToLowerInvariant(),enabled=true,bone="Head"};
                    Directory.CreateDirectory(Path.GetDirectoryName(pack.Location(root)));
                    File.WriteAllBytes(pack.Location(root),content);
                    return pack;
                }
                var v1=Make("a.glb",1);
                var v2=Make("b.glb",2);
                string old=v1.Location(root);
                Look Apply(PackEntry pack,string actor){
                    var copy=new Look();
                    copy.Place(new Mount{path=old,y=20});
                    return new PackBindings(root,new[]{pack}).ResolveOutfit(copy,actor);
                }
                Assert.IsEmpty(Apply(v2,a).mounts);
                Assert.AreEqual(v2.Location(root),Apply(v2,b).mounts.Single().path);
                Assert.AreEqual(20,Apply(v2,b).mounts.Single().y);
                v2.enabled=false;
                Assert.IsEmpty(Apply(v2,b).mounts);
                Assert.AreEqual(old,Apply(v1,b).mounts.Single().path);
                File.WriteAllBytes(old,new byte[]{9});
                Assert.Throws<InvalidDataException>(()=>Apply(v1,b));
            }finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        }
    }
}
