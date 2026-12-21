#if UNITY_EDITOR_OSX
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MoeMate.Editor
{
    public static class PreviewBuild
    {
        [Serializable] sealed class Summary {public string result,platform,unity;public int totalErrors,totalWarnings;public string[] messages;}
        public static void CleanMac()
        {
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(!scenes.SequenceEqual(new[]{"Assets/Scenes/MoeMateDesktop.unity"}))
                throw new InvalidOperationException("Unexpected build scenes");
            Directory.CreateDirectory("Builds");
            var report=BuildPipeline.BuildPlayer(scenes,"Builds/MoeMate.app",BuildTarget.StandaloneOSX,BuildOptions.None);
            File.WriteAllText("Builds/build-summary.json",JsonUtility.ToJson(new Summary {
                result=report.summary.result.ToString(),platform=report.summary.platform.ToString(),unity=Application.unityVersion,
                totalErrors=report.summary.totalErrors,totalWarnings=report.summary.totalWarnings,
                messages=report.steps.SelectMany(step=>step.messages).Where(message=>message.type==LogType.Warning || message.type==LogType.Error).Select(message=>message.content).ToArray()
            },true));
            if(report.summary.result!=BuildResult.Succeeded || report.summary.totalErrors!=0)
                throw new InvalidOperationException("Standalone preview failed");
        }
    }
}
#endif
