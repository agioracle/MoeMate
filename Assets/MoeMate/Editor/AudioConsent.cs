#if UNITY_EDITOR_OSX
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Callbacks;

namespace MoeMate.Editor
{
    public static class AudioConsent
    {
        [PostProcessBuild(10)]
        public static void Configure(BuildTarget target,string path)
        {
            if(target!=BuildTarget.StandaloneOSX || !path.EndsWith(".app"))return;
            string file=Path.Combine(path,"Contents","Info.plist");
            var doc=XDocument.Load(file);
            var dict=doc.Root.Element("dict");
            if(dict.Elements("key").Any(k=>k.Value=="NSAudioCaptureUsageDescription"))return;
            dict.Add(new XElement("key","NSAudioCaptureUsageDescription"),
                     new XElement("string","MoeMate analyzes playback level and beats for automatic dancing. No audio is saved or sent."));
            // Mono serializes the empty DTD subset as [] which Apple property list readers reject.
            doc.DocumentType?.Remove();
            File.WriteAllText(file,doc.ToString(),new System.Text.UTF8Encoding(false));
        }
    }
}
#endif
