using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using System.Collections;
using UnityEngine.TestTools;
using MoeMate.Model3;

namespace MoeMate.Tests
{
    public class ResourceTests
    {
        static ModelResources Archive(params (string path,string data)[] rows){
            using var stream=new MemoryStream();
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
                foreach(var row in rows){
                    using var input=zip.CreateEntry(row.path).Open();
                    var bytes=Encoding.UTF8.GetBytes(row.data);
                    input.Write(bytes,0,bytes.Length);
                }
            }
            stream.Position=0;
            return ModelResources.OpenArchive(stream,default);
        }
        [Test]
        public void RejectDuplicateOrEscapingFiles(){
            Assert.Throws<InvalidDataException>(()=>Archive(("a","1"),("A","2")));
            Assert.Throws<InvalidDataException>(()=>Archive(("../outside","1")));
            Assert.Throws<InvalidDataException>(()=>Archive(("https://invalid","1")));
        }
        static IEnumerator Rejected<T>(Task operation) where T:Exception {
            var until=DateTime.UtcNow.AddSeconds(5);
            while(!operation.IsCompleted && DateTime.UtcNow<until)yield return null;
            Assert.IsInstanceOf<T>(operation.Exception?.GetBaseException());
        }
        [UnityTest]
        public IEnumerator Model3RejectsMissingFileAndMissingRuntime(){
            const string entry="data/pet.model3.json";
            const string manifest="{\"Version\":3,\"FileReferences\":{\"Moc\":\"pet.moc3\",\"Textures\":[\"tex.png\"]}}";
            var source=Archive((entry,manifest),("data/pet.moc3","MOC3"));
            var loader=new Model3Importer(source,null);
            yield return Rejected<FileNotFoundException>(loader.LoadAsync(entry,default));
            source=Archive((entry,manifest),("data/pet.moc3","MOC3"),("data/tex.png","fixture"));
            yield return Rejected<NotSupportedException>(loader.LoadModelAsync(source,entry,default));
        }
        [UnityTest]
        public IEnumerator RejectOverBudget(){
            var data=Archive(("a","1"));
            yield return Rejected<InvalidDataException>(data.ReadRelativeAsync("a/../b",default));
            yield return Rejected<InvalidDataException>(new ModelResources("Assets",10).ReadRelativeAsync("StreamingAssets/Orbit.vrm",default));
        }
    }
}
