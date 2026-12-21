using System;
using NUnit.Framework;
using MoeMate.Desktop;

namespace MoeMate.Tests
{
    public class DialogueTests
    {
        [Test] public void NoBackgroundServicesByDefault()
        {
            var o=new Settings().dialogue;
            o.Validate();
            Assert.False(o.discord || o.minecraft || o.autoSpeak || o.authorized);
            Assert.AreEqual(0,o.voice);
            Assert.AreEqual(20,o.history);Assert.AreEqual(1024,o.output);
        }
        [Test] public void CredentialsStayOnApprovedTransports()
        {
            Assert.True(DialogueOptions.Endpoint("http://127.0.0.1:1234/v1/chat/completions"));
            Assert.True(DialogueOptions.Endpoint("https://example.org/v1/messages"));
            foreach(var url in new[]{"http://127.0.0.1.example.org","http://example.org","https://user:pass@example.org","file:///tmp/x","https://example.org/?key=x"})
                Assert.False(DialogueOptions.Endpoint(url));
        }
        [Test] public void TrimByPairsAndBudgetUtf8()
        {
            var o=new DialogueOptions{context=256,output=128};
            var c=new Conversation();
            c.Lines.AddRange(new[]{"old",new string('语',50),"latest","reply"});
            var json=c.Request(o,"role","query");
            StringAssert.DoesNotContain("old",json);
            StringAssert.Contains("latest",json);
            StringAssert.Contains("reply",json);
            Assert.Catch<FormatException>(()=>c.Request(o,"role",new string('语',50)));
            o.history=0;
            StringAssert.DoesNotContain("latest",c.Request(o,"role","query"));
            c.Trim(1);Assert.AreEqual(0,c.Lines.Count);
        }
        [Test] public void EventsNeverEchoPlayerData()
        {
            Assert.AreEqual("Time to heal!",SocialLinks.Notice("{\"type\":\"low_health\",\"player\":\"hidden\"}"));
            foreach(var bad in new[]{"[]","null","{}","{\"type\":\"unknown\"}","{\"type\":\"low_air\",\"type\":\"rain\"}",new string(' ',1024)+"{\"type\":\"rain\"}"})
                Assert.IsNull(SocialLinks.Notice(bad));
        }
    }
}
