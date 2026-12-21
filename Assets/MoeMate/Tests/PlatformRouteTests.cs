using NUnit.Framework;
namespace MoeMate.Tests {
    public class PlatformRouteTests {
        [Test]public void HotkeysUseTheSameStableCommands(){
            Assert.True(DesktopHotkeys.TryResolve('C',out var cake));Assert.AreEqual("prop:Cake",cake);
            Assert.True(DesktopHotkeys.TryResolve('a',out var walk));Assert.AreEqual("walkLeft",walk);
            Assert.False(DesktopHotkeys.TryResolve('界',out _));
            foreach(var command in DesktopHotkeys.Bindings.Values)Assert.True(ActionRequest.TryParse(command,out _));
        }
        [Test]public void SharedLabelsKeepKeyboardHintsInAllLocales(){
            foreach(var code in Desktop.Words.Codes){
                var words=Desktop.Words.Read(code);
                Assert.AreEqual(words["Walk left"]+"    A",Desktop.Words.Translate(words,"Walk left    A"));
                Assert.AreEqual("User model",Desktop.Words.Translate(words,"User model"));
            }
        }
        [Test]public void SharedRoutePreservesPlatformPathsAndPayload(){
            foreach(var pair in new[]{new[]{"open:C:\\Models\\Character.vrm","open","C:\\Models\\Character.vrm"},new[]{"media:2:/avatars/test/角色:一.m4a","media","2:/avatars/test/角色:一.m4a"},new[]{"pack:{\"revision\":2}","pack","{\"revision\":2}"},new[]{"wake","wake",""}}){
                Assert.True(ActionRequest.TryParse(pair[0],out var route));Assert.AreEqual(pair[1],route.Id);Assert.AreEqual(pair[2],route.Argument);
            }
            foreach(var invalid in new[]{"",":file","bad key:1","open:\0"})Assert.False(ActionRequest.TryParse(invalid,out _));
        }
    }
}
