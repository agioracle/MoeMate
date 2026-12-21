using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using MoeMate.Desktop;
namespace MoeMate.Tests
{
    public class LettaTests
    {
        [TestCase("ws://127.0.0.1:4500/ws",true)]
        [TestCase("ws://[::1]:4500/ws",true)]
        [TestCase("ws://example.com/ws",false)]
        [TestCase("ws://127.0.0.1:4500/ws?token=secret",false)]
        [TestCase("http://127.0.0.1:4500/ws",false)]
        public void LocalEndpoint(string url,bool valid)=>Assert.AreEqual(valid,LettaSession.Endpoint(url));
        [TestCase("base","base","agent",PersonaChange.Pull)]
        [TestCase("base","local","base",PersonaChange.Push)]
        [TestCase("base","local","agent",PersonaChange.Conflict)]
        [TestCase(null,"","agent",PersonaChange.Pull)]
        [TestCase(null,"local","agent",PersonaChange.Conflict)]
        [TestCase("same","same","same",PersonaChange.None)]
        public void PersonaThreeWaySync(string baseline,string local,string agent,PersonaChange expected)=>Assert.AreEqual(expected,PersonaSync.Compare(baseline,local,agent));
        [Test]public void PersonaExplicitConflictResolution(){
            Assert.AreEqual(PersonaChange.Push,PersonaSync.Compare("base","local","agent",PersonaChoice.Local));
            Assert.AreEqual(PersonaChange.Pull,PersonaSync.Compare("base","local","agent",PersonaChoice.Agent));
            Assert.AreEqual("I am calm.",PersonaSync.Body("---\r\nname: Persona\r\n---\r\nI am calm.\r\n"));
        }
        [TestCase("update_persona",true)]
        [TestCase("update_user_memory",true)]
        [TestCase("start_timer",true)]
        [TestCase("Bash",false)]
        [TestCase("other_start_timer",false)]
        public void OnlyExplicitCompanionCapabilitiesAreApproved(string name,bool allowed)=>Assert.AreEqual(allowed,LettaSession.CompanionTool(name));
        [Test]public void TextAndContentBlocksAreSupported(){
            Assert.AreEqual("hello",LettaSession.TextContent(new JValue("hello")));
            Assert.AreEqual("hello world",LettaSession.TextContent(JArray.Parse("[{\"type\":\"text\",\"text\":\"hello \"},{\"type\":\"image\"},{\"type\":\"text\",\"text\":\"world\"}]")));
        }
        [Test] public void SettingsRoundTrip(){
            var options=new DialogueOptions{protocol=2,url="ws://127.0.0.1:4500/ws",model="openai/gpt-4.1"};
            JsonConvert.DeserializeObject<DialogueOptions>(JsonConvert.SerializeObject(options)).Validate();
        }
        [TestCase("http://127.0.0.1:11434/v1/chat/completions",0,"http://127.0.0.1:11434/v1")]
        [TestCase("https://api.anthropic.com/v1/messages",1,"https://api.anthropic.com")]
        [TestCase("https://example.com/proxy/v1/messages",1,"https://example.com/proxy")]
        [TestCase("https://example.com/nested/v1/chat/completions",0,"https://example.com/nested/v1")]
        public void ReuseProviderEndpoint(string endpoint,int protocol,string expected)=>Assert.AreEqual(expected,LettaProvider.BaseUrl(endpoint,protocol));
        [Test]public void ManagedAgentPreservesExistingModelConfiguration(){
            var original=new DialogueOptions{agentEnabled=true,model="existing-model",url="https://example.com/v1/chat/completions"};
            var restored=JsonConvert.DeserializeObject<DialogueOptions>(JsonConvert.SerializeObject(original));restored.Validate();
            Assert.IsTrue(restored.agentEnabled);Assert.AreEqual(original.url,restored.url);Assert.AreEqual(original.model,restored.model);Assert.AreEqual(0,restored.protocol);
        }
        [Test]public void RejectProviderQueryCredentials()=>Assert.Throws<ArgumentException>(()=>LettaProvider.BaseUrl("https://example.com/v1/chat/completions?key=secret",0));
        [Test] public async Task TimerPersistsAndDeduplicatesAfterReload(){
            var clock=new Reminders();string saved=null;
            var args=new JObject{["seconds"]=40,["message"]="rest"};
            await AgentReminders.Execute(clock,()=>{saved=JsonConvert.SerializeObject(clock);return true;},100,"A","start_timer",args,"call");
            var reload=JsonConvert.DeserializeObject<Reminders>(saved);reload.Normalize();
            await AgentReminders.Execute(reload,()=>{Assert.Fail("Duplicate write");return true;},110,"A","start_timer",args,"call");
            Assert.AreEqual(1,reload.items.Count);Assert.AreEqual(140,reload.items[0].deadline);
        }
        [Test]public void FailedSaveRollsBack(){
            var clock=new Reminders();
            Assert.ThrowsAsync<IOException>(async()=>await AgentReminders.Execute(clock,()=>false,100,"A","start_timer",new JObject{["seconds"]=30,["message"]="rest"},"call"));
            Assert.IsEmpty(clock.items);
        }
        [Test]public void InvalidTimerHasNoSideEffects(){
            var clock=new Reminders();
            Assert.ThrowsAsync<ArgumentException>(async()=>await AgentReminders.Execute(clock,()=>{Assert.Fail("Unexpected save");return true;},100,"A","start_timer",new JObject{["seconds"]=0,["message"]="rest"},"call"));
            Assert.IsEmpty(clock.items);
        }
    }
}
