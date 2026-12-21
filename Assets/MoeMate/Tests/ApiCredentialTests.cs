using System;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class ApiCredentialTests
    {
        string directory,path,legacy;
        const string Address="https://example.com/v1/chat/completions";
        [SetUp]public void Prepare(){directory=Path.Combine(Path.GetTempPath(),"moemate-credentials-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);path=Path.Combine(directory,"api-credentials.json");legacy=Path.Combine(directory,"auth.json");}
        [TearDown]public void Cleanup(){Directory.Delete(directory,true);}
        void Legacy(string url,string key){File.WriteAllText(legacy,new JObject{["providers"]=new JObject{["openai-compatible"]=new JObject{["base_url"]=url,["auth"]=new JObject{["key"]=key}}}}.ToString());}
        [Test]public void SavedKeySurvivesRestartAndCanBeChanged(){
            var first=new ApiCredentials(path);first.Update(Address,0,"TEST_FIRST");
            var restarted=new ApiCredentials(path);Assert.AreEqual("TEST_FIRST",restarted.Get(Address,0));
            restarted.Update(Address,0,"");Assert.AreEqual("TEST_FIRST",new ApiCredentials(path).Get(Address,0));
            restarted.Update(Address,0,"TEST_REPLACED");Assert.AreEqual("TEST_REPLACED",new ApiCredentials(path).Get(Address,0));
            Assert.AreEqual(1,Directory.GetFiles(directory).Length,"Old secrets must not remain in backup or temporary files");
        }
        [Test]public void AddressProtocolAndProfileAreIsolated(){
            var store=new ApiCredentials(path);store.Update(Address,0,"TEST_BOUND");
            Assert.AreEqual("",store.Get("https://other.example/v1/chat/completions",0));Assert.AreEqual("",store.Get(Address,1));
            Assert.AreEqual("TEST_BOUND",store.Get(Address,0));Assert.AreEqual("",new ApiCredentials(Path.Combine(directory,"other.json")).Get(Address,0));
            store.Update("https://other.example/v1/chat/completions",0,"TEST_OTHER");
            Assert.AreEqual("TEST_BOUND",new ApiCredentials(path).Get(Address,0));
        }
        [Test]public void ExistingLettaKeyMigratesOnlyForMatchingAddress(){
            Legacy("https://example.com/v1","TEST_LEGACY");var store=new ApiCredentials(path,legacy);
            Assert.AreEqual("",store.Get("https://other.example/v1/chat/completions",0));
            Assert.AreEqual("TEST_LEGACY",store.Get(Address,0));File.Delete(legacy);
            Assert.AreEqual("TEST_LEGACY",new ApiCredentials(path).Get(Address,0));
        }
        [Test]public void ForgetSurvivesRestartAndDoesNotReimportLegacyKey(){
            Legacy("https://example.com/v1","TEST_LEGACY");var store=new ApiCredentials(path,legacy);Assert.AreEqual("TEST_LEGACY",store.Get(Address,0));
            store.Update(Address,0,null,true);Assert.AreEqual("",new ApiCredentials(path,legacy).Get(Address,0));
            Assert.IsFalse(File.ReadAllText(path).Contains("TEST_LEGACY"));Assert.IsFalse(File.Exists(path+".bak"));
            store.Update(Address,0,"TEST_NEW");Assert.AreEqual("TEST_NEW",new ApiCredentials(path,legacy).Get(Address,0));
        }
        [Test]public void InvalidKeyAndFailedSaveDoNotChangeStoredKey(){
            var store=new ApiCredentials(path);store.Update(Address,0,"TEST_VALID");
            Assert.Throws<FormatException>(()=>store.Update(Address,0,"invalid\nkey"));Assert.AreEqual("TEST_VALID",new ApiCredentials(path).Get(Address,0));
            string blocked=Path.Combine(directory,"blocked");Directory.CreateDirectory(blocked);var failed=new ApiCredentials(blocked);
            Assert.Throws<IOException>(()=>failed.Update(Address,0,"TEST_UNSAVED"));Assert.AreEqual("",failed.Get(Address,0));
            Assert.IsEmpty(Directory.GetFiles(directory,"*.tmp"));
        }
        [Test]public void CorruptStoreFailsClosedWithoutExposingOrOverwritingContent(){
            File.WriteAllText(path,"not-json-TEST_SECRET");var store=new ApiCredentials(path);
            Assert.IsNotNull(store.Error);Assert.IsFalse(store.Error.Contains("TEST_SECRET"));Assert.AreEqual("",store.Get(Address,0));
            Assert.Throws<IOException>(()=>store.Update(Address,0,"TEST_REPLACEMENT"));Assert.AreEqual("not-json-TEST_SECRET",File.ReadAllText(path));
        }
        [Test]public void UnrepresentableStoreVersionFailsClosed(){
            File.WriteAllText(path,"{\"version\":1e100,\"keys\":{}}");
            var store=new ApiCredentials(path);Assert.IsNotNull(store.Error);Assert.AreEqual("",store.Get(Address,0));
        }
        [Test]public void MalformedLegacyStructureAllowsEnteringNewCredentials(){
            File.WriteAllText(legacy,"{\"providers\":\"unexpected\"}");
            var store=new ApiCredentials(path,legacy);Assert.AreEqual("",store.Get(Address,0));
            store.Update(Address,0,"TEST_RECOVERED");Assert.AreEqual("TEST_RECOVERED",new ApiCredentials(path,legacy).Get(Address,0));
        }
    }
}
