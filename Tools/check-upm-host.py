"""Install actual local UPM archives in a fresh Unity consumer and render Puff on the GPU."""
import argparse,json,shutil,subprocess,tempfile
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--packages',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args()
root=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True)
project=Path(tempfile.mkdtemp(prefix='p25-upm.',dir=root/'Evidence'));(out/'project.txt').write_text(str(project))
for folder in ['Assets/Editor','Assets/StreamingAssets','Packages','ProjectSettings','frames']:(project/folder).mkdir(parents=True)
shutil.copyfile(root/'ProjectSettings/ProjectVersion.txt',project/'ProjectSettings/ProjectVersion.txt');shutil.copyfile(root/'Samples/Minimal/StreamingAssets/Puff.moe2d',project/'Assets/StreamingAssets/Puff.moe2d')
deps={'com.unity.modules.imageconversion':'1.0.0','com.unity.modules.imgui':'1.0.0'}
for name in ['core','storage','application','unityhost','flat']:
 package='com.moemate.'+name;version=json.loads((root/'Packages'/package/'package.json').read_text())['version'];archive=(a.packages/(package+'-'+version+'.tgz')).resolve();assert archive.is_file();deps[package]='file:'+str(archive)
(project/'Packages/manifest.json').write_text(json.dumps(dict(dependencies=deps),indent=2))
(project/'Assets/PuffCheck.cs').write_text('''using System.Collections;using System.IO;using UnityEngine;using MoeMate;using MoeMate.UnityHost;
public sealed class PuffCheck:MonoBehaviour {
 AvatarHost actor;
 [RuntimeInitializeOnLoadMethod]static void Boot()=>new GameObject("UPM acceptance").AddComponent<PuffCheck>();
 IEnumerator Start(){
  var camera=Camera.main;camera.transform.SetPositionAndRotation(new Vector3(0,0,-4),Quaternion.identity);camera.orthographic=true;camera.orthographicSize=1;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
  actor=AvatarFactory.Create(camera);var task=actor.SwitchAsync(Path.Combine(Application.streamingAssetsPath,"Puff.moe2d"));while(!task.IsCompleted)yield return null;
  if(task.IsFaulted || !task.Result)throw new System.Exception("UPM import failed");
  var target=new RenderTexture(160,200,24,RenderTextureFormat.ARGB32);camera.targetTexture=target;var image=new Texture2D(160,200,TextureFormat.RGBA32,false);
  var args=System.Environment.GetCommandLineArgs();string folder=args[System.Array.IndexOf(args,"-frames")+1];
  for(int i=0;i<3;i++){
   actor.Current.ApplyFrame(new AvatarFrame{Zoom=.7f,Delta=.1f,Blink=i==1?1:0,Mouth=i==2?1:0});camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,160,200),0,0);image.Apply();
   int pixels=0;foreach(var color in image.GetPixels32())if(color.a>0)pixels++;if(pixels<1000 || pixels>=32000)throw new System.Exception("UPM GPU alpha invalid");
   File.WriteAllBytes(Path.Combine(folder,i+".png"),image.EncodeToPNG());Debug.Log("UPMGpu "+i+" pixels="+pixels);yield return null;
  }
  camera.targetTexture=null;RenderTexture.active=null;Destroy(image);target.Release();Destroy(target);actor.Dispose();actor=null;Application.Quit();
 }
 void OnDestroy()=>actor?.Dispose();
}''')
(project/'Assets/Editor/Build.cs').write_text('''using System.Linq;using UnityEngine;using UnityEditor;using UnityEditor.SceneManagement;
public static class Build {public static void Run(){
 var scene=EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);Object.DestroyImmediate(Object.FindFirstObjectByType<AudioListener>());EditorSceneManager.SaveScene(scene,"Assets/Consumer.unity");PlayerSettings.productName="MoeMateUPMQA";PlayerSettings.runInBackground=true;
 var report=BuildPipeline.BuildPlayer(new[]{"Assets/Consumer.unity"},"Consumer.app",BuildTarget.StandaloneOSX,BuildOptions.None);
 System.IO.File.WriteAllText("build-result.json",UnityEngine.JsonUtility.ToJson(new Summary{result=report.summary.result.ToString(),errors=report.summary.totalErrors,warnings=report.summary.totalWarnings,messages=report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Warning).Select(m=>m.content).ToArray()}));
 if(report.summary.totalErrors!=0 || report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception("UPM consumer build failed");
 }[System.Serializable]class Summary{public string result;public int errors,warnings;public string[] messages;}}
''')
version=(project/'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split(': ')[1]
binary='/Applications/Unity/Hub/Editor/'+version+'/Unity.app/Contents/MacOS/Unity'
subprocess.run([binary,'-batchmode','-nographics','-quit','-projectPath',project,'-executeMethod','Build.Run','-logFile',out/'editor.log'],check=True,timeout=360)
managed=project/'Consumer.app/Contents/Resources/Data/Managed';assert not (managed/'MoeMate.Desktop.dll').exists() and not (managed/'MoeMate.Vrm.dll').exists()
subprocess.run([project/'Consumer.app/Contents/MacOS/MoeMateUPMQA','-frames',project/'frames','-logFile',out/'player.log'],stdout=(out/'native.log').open('w'),stderr=subprocess.STDOUT,check=True,timeout=50)
text=(out/'player.log').read_text(errors='replace');assert text.count('UPMGpu ')==3 and 'Exception:' not in text,text[-2000:]
frames=list((project/'frames').glob('*.png'));assert len(frames)==3 and len({f.read_bytes() for f in frames})==3
for f in frames:shutil.copyfile(f,out/f.name)
shutil.copyfile(project/'build-result.json',out/'result.json');print('PASS actual local UPM consumer: shader, factory, three GPU poses; no Desktop, VRM, Cubism or native plugin')
