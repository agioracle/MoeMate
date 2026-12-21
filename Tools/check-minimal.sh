#!/bin/bash
# A new project with only the reference adapter. No Desktop, UniVRM, Cubism or native plugin.
set -euo pipefail
cd "$(dirname "$0")/.."
version=$(awk '/^m_EditorVersion:/ {print $2}' ProjectSettings/ProjectVersion.txt)
editor=${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}
out=$(mktemp -d "$PWD/Evidence/minimal.XXXXXXXX")
echo "$out"
mkdir -p "$out"/{Assets/Editor,Packages,ProjectSettings,frames}
cp ProjectSettings/ProjectVersion.txt "$out/ProjectSettings/"
cp -R Samples/Minimal/. "$out/Assets/"
for part in core storage application flat unityhost; do cp -R "Packages/com.moemate.$part" "$out/Packages/"; done
echo '{"dependencies":{"com.unity.modules.imgui":"1.0.0","com.unity.modules.imageconversion":"1.0.0"}}' >"$out/Packages/manifest.json"
cat >"$out/Assets/Editor/Build.cs" <<'CS'
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class EmbedBuild {
    public static void Run(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);
        EditorSceneManager.SaveScene(scene,"Assets/Pet.unity");
        PlayerSettings.productName="MinimalPet";
        PlayerSettings.companyName="MoeMateQA";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        var report=BuildPipeline.BuildPlayer(new[]{"Assets/Pet.unity"},"Minimal.app",BuildTarget.StandaloneOSX,BuildOptions.None);
        if(report.summary.totalErrors!=0 || report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)
            throw new System.Exception("Build failed");
    }
}
CS
"$editor" -batchmode -quit -projectPath "$out" -executeMethod EmbedBuild.Run -logFile "$out/editor.log"
cd "$out"
test ! -e Minimal.app/Contents/Resources/Data/Managed/MoeMate.Vrm.dll
test ! -e Minimal.app/Contents/Resources/Data/Managed/MoeMate.Desktop.dll
python3 - <<'PY'
from pathlib import Path
import subprocess
subprocess.run(['Minimal.app/Contents/MacOS/MinimalPet','-screen-width','360','-screen-height','360','-screen-fullscreen','0','-logFile',Path.cwd()/'player.log','-checkFlat',Path.cwd()/'frames'],timeout=40,check=True)
assert len(set(p.read_bytes() for p in Path('frames').glob('*.png')))==5
assert 'MoeMate raster frames ready' in Path('player.log').read_text()
print('PASS standalone without VRM, Desktop, Cubism, Creator and native plugin')
PY
