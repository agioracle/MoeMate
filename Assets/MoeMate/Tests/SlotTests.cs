using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
namespace MoeMate.Tests
{
    public class SlotTests
    {
        class Shape : IAvatarSession
        {
            public bool released,visible;
            public AvatarInfo Info {get;}=new AvatarInfo();
            public void SetVisible(bool show)=>visible=show;
            public void Dispose()=>released=true;
            public Support Set(in Channel c,float v)=>Support.Missing;
            public void ApplyFrame(in AvatarFrame frame){}
            public Support Play(string g,int i,bool loop,float fade)=>Support.Missing;
            public void Stop(float fade){}
            public bool HitTest(float x,float y,out string region){region="body";return true;}
            public bool TryAnchor(string id,out float x,out float y){x=y=.5f;return true;}
        }
        class Shapes : IAvatarImporter
        {
            public TaskCompletionSource<IAvatarSession> delayed=new TaskCompletionSource<IAvatarSession>();
            public bool Probe(string path)=>path!="unknown";
            public Task<IAvatarSession> LoadAsync(string path,CancellationToken token)
            {
                if (path=="slow") return delayed.Task;
                if (path=="bad") throw new InvalidDataException();
                return Task.FromResult<IAvatarSession>(new Shape());
            }
        }
        [Test] public async Task FailedCommitKeepsVisibleSession(){
            using var slot=new AvatarSlot(new Shapes());
            await slot.SwitchAsync("old");
            var old=(Shape)slot.Current;
            Shape candidate=null;
            string blocked=Path.GetTempFileName();
            try{
                await slot.SwitchAsync("replacement",item=>candidate=(Shape)item,
                    item=>AtomicFile.Save(Path.Combine(blocked,"desktop.json"),"{}"));
                Assert.Fail("Expected blocked storage");
            }catch(IOException){}
            finally{File.Delete(blocked);}
            Assert.AreSame(old,slot.Current);
            Assert.IsTrue(old.visible && !old.released && candidate.released);
        }
        [Test] public async Task FailedImportKeepsOld()
        {
            using var slot=new AvatarSlot(new Shapes());
            await slot.SwitchAsync("good");
            var old=(Shape)slot.Current;
            try {await slot.SwitchAsync("bad"); Assert.Fail();} catch(InvalidDataException){}
            Assert.That(slot.Current,Is.SameAs(old));
            Assert.IsTrue(old.visible && !old.released);
            slot.Clear(); Assert.IsTrue(old.released);
        }
        [Test] public async Task LateCompletionCannotReplaceNewer()
        {
            var shapes=new Shapes();
            using var slot=new AvatarSlot(shapes);
            var task=slot.SwitchAsync("slow");
            await slot.SwitchAsync("new");
            var late=new Shape();
            shapes.delayed.SetResult(late);
            Assert.IsFalse(await task);
            Assert.IsTrue(late.released && !late.visible);
        }
        [Test] public async Task RejectedCandidateNeverBecomesVisible()
        {
            using var slot=new AvatarSlot(new Shapes());
            await slot.SwitchAsync("good");
            var old=(Shape)slot.Current;
            Shape rejected=null;
            try {
                await slot.SwitchAsync("wrong",next=>{
                    rejected=(Shape)next;
                    throw new InvalidDataException();
                });
                Assert.Fail();
            }catch(InvalidDataException){}
            Assert.IsTrue(rejected.released && !rejected.visible);
            Assert.IsTrue(old.visible && !old.released && slot.Current==old);
            Assert.IsFalse(await slot.SwitchAsync("cancel",_=>slot.Cancel()));
            Assert.AreSame(old,slot.Current);
        }
        [Test] public void BackupSurvivesCorruptWrite()
        {
            string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"state");
            AtomicFile.Save(path,"ok");
            AtomicFile.Save(path,"bad");
            var result=AtomicFile.Read(path,s=>s=="ok"?new AvatarInfo{Name=s}:null,out bool recovered);
            Assert.IsTrue(recovered);
            Assert.AreEqual("ok",result.Name);
            File.Delete(path); File.Delete(path+".bak"); Directory.Delete(Path.GetDirectoryName(path));
        }
    }
}
