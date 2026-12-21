using NUnit.Framework;
namespace MoeMate.Tests {
    public class PlatformMediaTests {
        [Test]public void FileRoutesPreservePurposeAndDoNotParsePathsAsCommands(){
            string id=new string('A',64);
            foreach(var pair in new[]{new[]{"import","inspectModel:"},new[]{"vrma:5","motion:5:"},new[]{"vrma:Dance","motion:Dance:"},new[]{"media:7","media:7:"},new[]{"replace:"+id,"inspectUpdate:"+id+":"},new[]{"pickGlb","glb:"},new[]{"pickVoice","voiceFolder:"}}){
                Assert.True(DesktopFileRequest.TryCreate(pair[0],out var file));Assert.AreEqual(pair[1],file.Prefix);
                Assert.True(ActionRequest.TryParse(file.Prefix+"C:\\Models\\角色:一.vrm",out var route));Assert.That(route.Argument,Does.EndWith("C:\\Models\\角色:一.vrm"));
            }
            foreach(var invalid in new[]{"", "media:-1","vrma:6","replace:bad","import:unexpected","open:C:\\Model.vrm","pickGlb:\0"})Assert.False(DesktopFileRequest.TryCreate(invalid,out _),invalid);
        }
        [Test]public void AudioCapabilitiesDoNotAdvertiseMissingSystemDecoder(){
            foreach(var ext in new[]{"wav","mp3","ogg","aif","aiff"})Assert.True(Desktop.MediaFiles.CanDecode("test."+ext,false));
            foreach(var ext in new[]{"m4a","aac","flac"}){Assert.False(Desktop.MediaFiles.CanDecode("test."+ext,false));Assert.True(Desktop.MediaFiles.CanDecode("test."+ext,true));}
            Assert.False(Desktop.MediaFiles.CanDecode("test.txt",true));
        }
        [Test]public void WindowsUnsupportedPanelsAreExplicit(){
            foreach(var command in new[]{"studio","reminders","fold","light:ambient","edge:1"})Assert.False(Desktop.WindowsEntryPoints.Supported(command));
            foreach(var command in new[]{"chat","chatSettings","character","dance:manual","media:0","group:3","prop:Cake","smile"})Assert.True(Desktop.WindowsEntryPoints.Supported(command));
        }
    }
}
