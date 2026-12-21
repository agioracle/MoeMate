using NUnit.Framework;
namespace MoeMate.Tests {
    public class DialogueScopeTests {
        [Test]public void UpdatedModelRetainsHistoryByStableCharacterIdentity(){
            var first=new Desktop.Profile{id=new string('A',64),characterId="same-character"};
            var update=new Desktop.Profile{id=new string('B',64),characterId="same-character"};
            var sessions=new Desktop.ConversationSessions();var history=sessions.For(first.BindingKey);
            history.Lines.AddRange(new[]{"hello","reply"});
            Assert.AreSame(history,sessions.For(update.BindingKey));
            var request=sessions.For(update.BindingKey).Request(new Desktop.DialogueOptions(),"","next");
            StringAssert.Contains("reply",request);
        }
        [Test]public void ClearAffectsOnlyTheSelectedCharacterAndWindow(){
            var one=new Desktop.ConversationSessions();var two=new Desktop.ConversationSessions();
            one.For("A").Lines.Add("private A");one.For("B").Lines.Add("private B");
            Assert.AreEqual(0,two.For("A").Lines.Count);
            one.Remove("A");Assert.AreEqual(0,one.For("A").Lines.Count);Assert.AreEqual("private B",one.For("B").Lines[0]);
        }
    }
}
