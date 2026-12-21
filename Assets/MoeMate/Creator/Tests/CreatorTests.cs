using System;
using System.IO;
using System.Linq;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MoeMate.Creator.Tests
{
    public class CreatorTests
    {
        [UnityTest]
        public IEnumerator InspectAndExport(){
            var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
            try{
                foreach(var record in new[]{
                    ("accessory","Samples/Props/BerryRing.glb"),("garment","Samples/Clothing/Capelet.glb"),
                    ("model","Assets/StreamingAssets/Orbit.vrm"),("motion","Samples/Motions/Greeting.vrma")
                }){
                    var form=new Submission{op="inspect",kind=record.Item1,path=Path.GetFullPath(record.Item2)};
                    var scan=PackTool.Run(form);
                    while(!scan.IsCompleted)yield return null;
                    var info=scan.GetAwaiter().GetResult();
                    var thumbnail=info.Thumbnail();
                    try{Assert.IsTrue(thumbnail.GetPixels32().Any(c=>c.g>200));}
                    finally{UnityEngine.Object.DestroyImmediate(thumbnail);}
                    form.op="export";form.expected=info.sha256;form.author="Test";form.source=record.Item2;
                    form.license="Local only";form.output=Path.Combine(dir.FullName,form.kind+".moepack");
                    var denied=PackTool.Run(form);
                    while(!denied.IsCompleted)yield return null;
                    Assert.IsInstanceOf<InvalidDataException>(denied.Exception?.GetBaseException());
                    Assert.IsFalse(File.Exists(form.output));
                    form.rights=true;
                    var save=PackTool.Run(form);
                    while(!save.IsCompleted)yield return null;
                    Assert.AreEqual(form.id,save.GetAwaiter().GetResult().id);
                    Assert.IsTrue(File.Exists(form.output));
                }
            }finally{dir.Delete(true);}
        }
    }
}
