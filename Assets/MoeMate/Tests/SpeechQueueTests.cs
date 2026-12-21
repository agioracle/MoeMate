using NUnit.Framework;
namespace MoeMate.Tests {
    public class SpeechQueueTests {
        [Test]public void LongSpeechSplitsInOrderAndPreservesUnicode(){
            var queue=new Desktop.SpeechQueue();string input=new string('a',1399)+"🎵"+new string('语',1800);
            Assert.True(queue.Append("one",input));string joined="";
            while(queue.Take("one",out var chunk)){Assert.LessOrEqual(chunk.Length,1400);Assert.False(char.IsHighSurrogate(chunk[chunk.Length-1]));joined+=chunk;}
            Assert.AreEqual(input,joined);
        }
        [Test]public void QueueIsBoundedAtomicAndNeverCrossesCharacters(){
            var q=new Desktop.SpeechQueue();for(int i=0;i<16;i++)Assert.True(q.Append("A",i.ToString()));
            Assert.False(q.Append("A","overflow"));Assert.AreEqual(16,q.Count);
            Assert.True(q.Take("A",out var text));Assert.AreEqual("0",text);
            Assert.False(q.Take("B",out _));Assert.AreEqual(0,q.Count);
            Assert.False(q.Append("A",new string('a',12001)));Assert.AreEqual(0,q.Count);
        }
        [Test]public void CredentialsAreSeparateBoundAndValidatedBeforeMutation(){
            var chat=new Desktop.ServiceCredential();var speech=new Desktop.ServiceCredential();
            chat.Update("https://one/chat",0,"CHAT");speech.Update("https://one/speech",0,"SPEECH");
            Assert.AreEqual("SPEECH",speech.Get("https://one/speech",0));
            Assert.Catch<System.FormatException>(()=>chat.Update("https://other",0,"bad\r\nkey"));
            Assert.AreEqual("CHAT",chat.Get("https://one/chat",0));
            chat.Update("https://one/chat",1,null);Assert.AreEqual("",chat.Get("https://one/chat",1));
            speech.Update("https://one/speech",0,null,true);Assert.AreEqual("",speech.Get("https://one/speech",0));
        }
        [Test]public void ServiceErrorsGiveSafeActionableStatus(){
            StringAssert.Contains("key",Desktop.DialogueFeedback.Http(401));StringAssert.Contains("Retry",Desktop.DialogueFeedback.Http(429));
            StringAssert.Contains("model",Desktop.DialogueFeedback.Http(404));StringAssert.Contains("HTTP 503",Desktop.DialogueFeedback.Http(503));
        }
    }
}
