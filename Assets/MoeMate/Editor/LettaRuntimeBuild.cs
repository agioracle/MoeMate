#if UNITY_EDITOR_OSX
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace MoeMate.Editor
{
    // All macOS build entry points share the same runtime packaging path.
    public sealed class LettaRuntimeBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder=>1000;
        static string Quote(string value)=>"\""+value.Replace("\"","\\\"")+"\"";
        static void Run(string args)
        {
            var root=Path.GetDirectoryName(Application.dataPath);
            var info=new ProcessStartInfo("python3",Quote(Path.Combine(root,"Tools","bundle-letta-runtime.py"))+" "+args){WorkingDirectory=root,UseShellExecute=false};
            using var process=Process.Start(info);process.WaitForExit();
            if(process.ExitCode!=0)throw new BuildFailedException("Letta runtime packaging failed. See the build log.");
        }
        public void OnPreprocessBuild(BuildReport report){if(report.summary.platform==BuildTarget.StandaloneOSX)Run("prepare");}
        public void OnPostprocessBuild(BuildReport report){if(report.summary.platform==BuildTarget.StandaloneOSX)Run("embed --app "+Quote(report.summary.outputPath));}
    }
}
#endif
