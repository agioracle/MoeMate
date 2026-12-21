"""Build the actual source ZIP in a clean project using Unity CLI and report the local app."""
import argparse,json,shlex,shutil,subprocess,tempfile,zipfile
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('archive',type=Path);p.add_argument('--out',type=Path,required=True);p.add_argument('--backend',choices=['Mono','IL2CPP']);p.add_argument('--stripping',choices=['Minimal','Low','Medium','High'],default='Low');a=p.parse_args()
root=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True,exist_ok=False)
folder=Path(tempfile.mkdtemp(prefix='source-build.',dir=root/'Evidence'));project=folder/'MoeMate';(out/'project.txt').write_text(str(project))
with zipfile.ZipFile(a.archive) as archive:
 assert not archive.testzip()
 for item in archive.infolist():
  assert item.filename.startswith('MoeMate/') and '..' not in Path(item.filename).parts
  assert not (item.external_attr>>16)&0o170000==0o120000
 archive.extractall(folder)
assert not any((project/name).exists() for name in ['Library','Temp','UserSettings'])
assert not list(project.rglob('*.bundle')) and not list(project.rglob('*.dylib'))
with (out/'native.log').open('w') as log:subprocess.run(['bash','Tools/native.sh'],cwd=project,stdout=log,stderr=subprocess.STDOUT,check=True,timeout=120)
args=['-nographics','-quit','-executeMethod','MoeMate.Editor.PreviewBuild.CleanMac','-logFile',str(out/'editor.log')]
if a.backend:
 editor=project/'Assets/Editor';editor.mkdir(exist_ok=True)
 (editor/'IsolatedBackend.cs').write_text('''using System.IO;using UnityEditor;using UnityEditor.Build;using UnityEngine;
public static class IsolatedBackend {public static void Run(){
 var target=NamedBuildTarget.Standalone;
 PlayerSettings.SetScriptingBackend(target,ScriptingImplementation.BACKEND);
 PlayerSettings.SetManagedStrippingLevel(target,ManagedStrippingLevel.STRIPPING);
 MoeMate.Editor.PreviewBuild.CleanMac();
 File.WriteAllText("Builds/backend.json",JsonUtility.ToJson(new Configuration{backend=PlayerSettings.GetScriptingBackend(target).ToString(),stripping=PlayerSettings.GetManagedStrippingLevel(target).ToString(),architecture=PlayerSettings.GetArchitecture(target)}));
 }[System.Serializable]class Configuration{public string backend,stripping;public int architecture;}}
'''.replace('BACKEND','IL2CPP' if a.backend=='IL2CPP' else 'Mono2x').replace('STRIPPING',a.stripping))
 args[args.index('MoeMate.Editor.PreviewBuild.CleanMac')]='IsolatedBackend.Run'
with (out/'driver.log').open('w') as log:subprocess.run(['unity','projects','open',str(project),'--batchmode','--wait','--build-target','StandaloneOSX','--args',shlex.join(args)],stdout=log,stderr=subprocess.STDOUT,check=True,timeout=1200)
summary=json.loads((project/'Builds/build-summary.json').read_text());assert summary['result']=='Succeeded' and summary['totalErrors']==0
shutil.copyfile(project/'Builds/build-summary.json',out/'build.json')
if a.backend:
 shutil.copyfile(project/'Builds/backend.json',out/'backend.json')
 config=json.loads((out/'backend.json').read_text());assert config['backend']==('IL2CPP' if a.backend=='IL2CPP' else 'Mono2x') and config['stripping']==a.stripping
app=project/'Builds/MoeMate.app';subprocess.run(['codesign','--force','--sign','-',app],check=True,capture_output=True);subprocess.run(['codesign','--verify','--deep','--strict',app],check=True,capture_output=True)
(out/'app.txt').write_text(str(app));print('PASS clean source ZIP, regenerated native plugin, Unity CLI build, ad hoc verification',summary)
