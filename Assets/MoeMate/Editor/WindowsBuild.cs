using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace MoeMate.Editor
{
    public static class WindowsBuild
    {
        public static void Run(){
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(!scenes.SequenceEqual(new[]{"Assets/Scenes/MoeMateDesktop.unity"}))
                throw new InvalidOperationException("Unexpected scenes");
            Directory.CreateDirectory("Builds/Windows");
            var report=BuildPipeline.BuildPlayer(scenes,"Builds/Windows/MoeMate.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
            if(report.summary.result!=BuildResult.Succeeded || report.summary.totalErrors!=0)
                throw new InvalidOperationException("Windows preview failed");
        }
    }
}
