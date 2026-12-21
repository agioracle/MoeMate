using System;
using System.IO;
using System.Text.RegularExpressions;
using MoeMate.Desktop;
using NUnit.Framework;

namespace MoeMate.Tests
{
    public sealed class PackStoreTests
    {
        string root,source,target;
        PackStore store;
        [SetUp] public void Setup(){
            root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            target=Path.Combine(root,"test.moepack").Replace('\\','/');
            source=Path.GetFullPath("Samples/Props/BerryRing.glb").Replace('\\','/');
            store=new PackStore(root);
        }
        [TearDown] public void Cleanup()=>Directory.Delete(root,true);
        static string Digest(string json)=>Regex.Match(json,"[a-f0-9]{64}").Value;
        string List()=>store.Request("{'op':'list'}");
        [Test] public void ExternalPosixWriterIsRespectedAndReleaseRecovers(){
            if(Path.DirectorySeparatorChar!='/')Assert.Ignore("POSIX interoperability check");
            string ready=Path.Combine(root,"ready");
            string Q(string value)=>"\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
            string script="import fcntl,sys,pathlib; f=open(sys.argv[1],'a+'); fcntl.flock(f,fcntl.LOCK_EX); pathlib.Path(sys.argv[2]).write_text('locked'); sys.stdin.readline()";
            using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/python3","-c "+Q(script)+" "+Q(Path.Combine(root,"lock"))+" "+Q(ready)){UseShellExecute=false,RedirectStandardInput=true});
            try{
                for(int i=0;i<300 && !File.Exists(ready) && !process.HasExited;i++)System.Threading.Thread.Sleep(20);
                Assert.True(File.Exists(ready),"External writer did not acquire the lock");
                StringAssert.Contains("catalog changed",Assert.Throws<InvalidDataException>(()=>List()).Message);
            }finally{
                if(!process.HasExited)process.StandardInput.WriteLine();
                if(!process.WaitForExit(5000)){process.Kill();process.WaitForExit();}
            }
            StringAssert.Contains("revision",List());
        }
        string Export(bool rights=true,string hash=null){
            hash??=Digest(store.Request($"{{'op':'inspect','path':'{source}','kind':'accessory'}}"));
            return store.Request($"{{'op':'export','path':'{source}','kind':'accessory','id':'lab.ring','version':'1.0.0','license':'local','author':'QA','source':'QA','expected':'{hash}','output':'{target}','rights':{(rights?"true":"false")}}}");
        }
        [Test] public void MissingConsentAndSourceChangesNeverWrite(){
            Assert.Throws<InvalidDataException>(()=>Export(false));
            Assert.Throws<InvalidDataException>(()=>Export(true,"stale"));
            Assert.False(File.Exists(target));
        }
        [Test] public void CatalogProtectsConsentAndRevision(){
            Export();
            string initial=Digest(List());
            var review=store.Request($"{{'op':'review','path':'{target}'}}");
            var manifest=review.Substring(12,review.IndexOf(",\"facts\"",StringComparison.Ordinal)-12);
            string Install(string grant)=>store.Request($"{{'op':'install','revision':'{initial}','grant':'{grant}','path':'{target}','manifest':{manifest}}}");
            Assert.Throws<InvalidDataException>(()=>Install("motion"));
            Assert.AreEqual(initial,Digest(List()));
            StringAssert.Contains("lab.ring",Install("accessory"));
            var prior=List();
            StringAssert.Contains("catalog changed",Assert.Throws<InvalidDataException>(()=>Install("accessory")).Message);
            Assert.AreEqual(prior,List());
        }
        [Test] public void ModifiedPreviewIsRejected(){
            Export();
            var bytes=File.ReadAllBytes(target);
            int index=bytes.Length;
            for(int i=0;i<bytes.Length-4;i++)if(bytes[i]=='<' && bytes[i+1]=='s' && bytes[i+2]=='v' && bytes[i+3]=='g'){index=i;break;}
            Assert.Less(index,bytes.Length);
            bytes[index]=0;
            File.WriteAllBytes(target,bytes);
            Assert.Throws<InvalidDataException>(()=>store.Request($"{{'op':'review','path':'{target}'}}"));
        }
    }
}
