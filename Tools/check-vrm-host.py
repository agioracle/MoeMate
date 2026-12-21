"""Build a VRM-only host with Flat, Model3 and Desktop physically absent."""
import json,os,shutil,subprocess,tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
out=Path(tempfile.mkdtemp(prefix='vrm-host.',dir=root/'Evidence'))
print(out,flush=True)
for name in ['Assets/Editor','Assets/StreamingAssets','Packages','ProjectSettings','ThirdParty']: (out/name).mkdir(parents=True)
shutil.copy(root/'ProjectSettings/ProjectVersion.txt',out/'ProjectSettings/ProjectVersion.txt')
for name in ['core','application','storage','unityhost','motion','vrm']:shutil.copytree(root/('Packages/com.moemate.'+name),out/('Packages/com.moemate.'+name))
for name in ['com.vrmc.gltf-0.128.3.tgz','com.vrmc.vrm-0.128.3.tgz']:shutil.copy(root/'ThirdParty'/name,out/'ThirdParty'/name)
shutil.copytree(root/'Assets/MoeMate/Resources',out/'Assets/Resources')
shutil.copy(root/'Assets/StreamingAssets/Orbit.vrm',out/'Assets/StreamingAssets/Orbit.vrm')
original=json.loads((root/'Packages/manifest.json').read_text())['dependencies']
deps={k:v for k,v in original.items() if k.startswith('com.unity.modules.') or k.startswith('com.vrmc.') or k in ['com.unity.timeline','com.unity.nuget.newtonsoft-json','com.unity.test-framework']}
(out/'Packages/manifest.json').write_text(json.dumps(dict(dependencies=deps)))
(out/'Assets/Host.cs').write_text('''using System;using System.Collections;using System.IO;using UnityEngine;using MoeMate;using MoeMate.UnityHost;
public sealed class VrmOnlyHost:MonoBehaviour {
 AvatarHost host;
 [RuntimeInitializeOnLoadMethod]static void Boot()=>new GameObject("VRM host").AddComponent<VrmOnlyHost>();
 async void Start(){
  Application.runInBackground=true;
  if(string.Join(",",AvatarFactory.Available)!="vrm")throw new Exception("Unexpected adapter");
  var c=Camera.main;c.orthographic=true;c.orthographicSize=1;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.clear;
  c.transform.SetPositionAndRotation(Vector3.forward*4,Quaternion.Euler(0,180,0));
  host=AvatarFactory.Create(c);if(!await host.SwitchAsync(Path.Combine(Application.streamingAssetsPath,"Orbit.vrm")))throw new Exception("VRM load failed");
  StartCoroutine(Check());
 }
 IEnumerator Check(){
  for(int i=0;i<30;i++){host.Current.ApplyFrame(new AvatarFrame{Zoom=1,Delta=.02f});yield return null;}
  yield return new WaitForEndOfFrame();
  var c=Camera.main;var target=new RenderTexture(300,420,24);c.targetTexture=target;c.Render();RenderTexture.active=target;
  var pic=new Texture2D(300,420,TextureFormat.RGBA32,false);pic.ReadPixels(new Rect(0,0,300,420),0,0);pic.Apply();
  int n=0;foreach(var p in pic.GetPixels32())if(p.a>30)n++;if(n<500)throw new Exception("Empty model");
  File.WriteAllBytes(Path.Combine(Application.dataPath,"../../visible.png"),pic.EncodeToPNG());
  Debug.Log("VRM-only host PASS pixels="+n);Application.Quit();
 }
 void OnDestroy(){host?.Dispose();}
}''')
(out/'Assets/Editor/Build.cs').write_text('''using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
public static class HostBuild{public static void Run(){EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects),"Assets/Pet.unity");PlayerSettings.productName="VrmOnlyHost";PlayerSettings.fullScreenMode=FullScreenMode.Windowed;var b=BuildPipeline.BuildPlayer(new[]{"Assets/Pet.unity"},"Host.app",BuildTarget.StandaloneOSX,BuildOptions.None);if(b.summary.totalErrors!=0 || b.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception("Build failed");}}''')
version=(root/'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split(': ')[1]
editor=os.environ.get('UNITY_EDITOR','/Applications/Unity/Hub/Editor/'+version+'/Unity.app/Contents/MacOS/Unity')
subprocess.run([editor,'-batchmode','-quit','-projectPath',out,'-executeMethod','HostBuild.Run','-logFile',out/'editor.log'],check=True,timeout=240)
for name in ['MoeMate.Flat.dll','MoeMate.Model3.dll','MoeMate.Desktop.dll']:assert not (out/'Host.app/Contents/Resources/Data/Managed'/name).exists()
subprocess.run([out/'Host.app/Contents/MacOS/VrmOnlyHost','-screen-width','300','-screen-height','420','-screen-fullscreen','0','-logFile',out/'player.log'],timeout=45,check=True)
log=(out/'player.log').read_text();assert 'VRM-only host PASS' in log and 'Exception:' not in log
print('PASS VRM-only standalone without Flat, Model3, Desktop and native plugin',flush=True)
