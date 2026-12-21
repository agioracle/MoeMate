"""Physically remove an optional package, build the complete desktop, then run real models."""
import argparse,hashlib,json,os,re,shutil,subprocess,tempfile,time,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs='+',type=Path);p.add_argument('--without',required=True,choices=['vrm','flat','model3']);p.add_argument('--out',required=True,type=Path);p.add_argument('--recorder',type=Path);p.add_argument('--reuse-project',type=Path);a=p.parse_args()
root=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True)
if a.reuse_project:
 project=a.reuse_project.resolve()
 assert project.parent==root/'Evidence' and project.name.startswith('desktop-'+a.without+'.')
 (out/'project.txt').write_text(str(project))
else:
 project=Path(tempfile.mkdtemp(prefix='desktop-'+a.without+'.',dir=root/'Evidence'));(out/'project.txt').write_text(str(project))
 print(project,flush=True)
 shutil.copytree(root/'Assets',project/'Assets',ignore=shutil.ignore_patterns('Tests','PlayTests','Creator'))
 shutil.copytree(root/'ProjectSettings',project/'ProjectSettings')
 (project/'Packages').mkdir();(project/'ThirdParty').mkdir()
 for part in (root/'Packages').glob('com.moemate.*'):
  if part.name!='com.moemate.'+a.without:shutil.copytree(part,project/'Packages'/part.name)
 deps=json.loads((root/'Packages/manifest.json').read_text())['dependencies']
 deps={k:v for k,v in deps.items() if k.startswith('com.moemate.') or k.startswith('com.unity.modules.') or k.startswith('com.vrmc.') or k in ['com.unity.timeline','com.unity.nuget.newtonsoft-json','com.unity.inputsystem','com.unity.test-framework']}
 deps.pop('com.moemate.'+a.without,None)
 if a.without=='vrm':
  for key in list(deps):
   if key.startswith('com.vrmc.'):deps.pop(key)
 else:
  for f in (root/'ThirdParty').glob('com.vrmc.*.tgz'):shutil.copyfile(f,project/'ThirdParty'/f.name)
 (project/'Packages/manifest.json').write_text(json.dumps(dict(dependencies=deps),indent=2))
 editor=project/'Assets/Editor';editor.mkdir(exist_ok=True)
 (editor/'ModuleBuild.cs').write_text('''using System;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
 public static class ModuleBuild {public static void Run(){
  EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects),"Assets/Scenes/MoeMateDesktop.unity");
  PlayerSettings.companyName="MoeMate";PlayerSettings.productName="MoeMate";PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
  var report=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/MoeMateDesktop.unity"},"MoeMate.app",BuildTarget.StandaloneOSX,BuildOptions.None);
  System.IO.File.WriteAllText("build-result.txt",report.summary.result+" errors="+report.summary.totalErrors+" warnings="+report.summary.totalWarnings);
  if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new Exception("Module build failed");
 }}''')
 version=(root/'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split(': ')[1]
 binary=os.environ.get('UNITY_EDITOR','/Applications/Unity/Hub/Editor/'+version+'/Unity.app/Contents/MacOS/Unity')
 subprocess.run([binary,'-batchmode','-quit','-projectPath',project,'-executeMethod','ModuleBuild.Run','-logFile',project/'editor.log'],check=True,timeout=360)
app=project/'MoeMate.app';managed=app/'Contents/Resources/Data/Managed'
assert not (managed/('MoeMate.'+{'vrm':'Vrm','flat':'Flat','model3':'Model3'}[a.without]+'.dll')).exists()
assert (managed/'MoeMate.Desktop.dll').exists() and (managed/'MoeMate.Motion.dll').exists()
sign=subprocess.run(['codesign','-dv',app],capture_output=True,text=True).stderr
if 'Signature=adhoc' in sign:subprocess.run(['codesign','--force','--sign','-',app],check=True)
entries=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=m.stem) for m in a.models]
def supported(e):return (e['path'].endswith('.moe2d') and a.without!='flat') or (e['path'].endswith('.vrm') and a.without!='vrm')
selected=next(e for e in entries if supported(e));tag='modules_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
(folder/'desktop.json').write_text(json.dumps(dict(version=2,library=entries,selected=selected['id'],tutorialDone=True,language='zh-Hans',x=550,y=250)))
log=out/'player.log';record=None;proc=None
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([app/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-motionCheck','modules','-logFile',log,'-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  start=time.monotonic()
  while proc.poll() is None:
   if time.monotonic()-start>120:raise TimeoutError('module player')
   text=log.read_text(errors='replace') if log.exists() else ''
   if a.recorder and record is None and re.search(r'^Loaded [A-F0-9]{10} in',text,re.M):
    listing=subprocess.run([root/'Evidence/runtime-tools/window',str(proc.pid)],capture_output=True,text=True).stdout.split()
    if not listing:continue
    wid=listing[0]
    record=subprocess.Popen([a.recorder,str(proc.pid),wid,out/'modules.mp4'],stdout=f,stderr=subprocess.STDOUT)
   time.sleep(.1)
  if record:assert record.wait(timeout=12)==0
  text=log.read_text(errors='replace');assert proc.returncode==0 and not re.search('Exception:|Shader error',text),text[-2500:]
  rows=re.findall(r'ModuleVerified (\w+) supported=(True|False) visible=(\d+)',text)
  assert len(rows)==len(entries) and 'ModuleGroup True' in text,rows
  for entry,(key,ok,pixels) in zip(entries,rows):assert key==entry['id'][:10] and (ok=='True')==supported(entry) and int(pixels)>400
  (out/'result.json').write_text(json.dumps(dict(without=a.without,models=rows,build=(project/'build-result.txt').read_text()),indent=2))
  print('PASS complete desktop without',a.without,'models',len(rows),flush=True)
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 for png in folder.glob('*.png'):shutil.copyfile(png,out/png.name)
 shutil.rmtree(folder)
