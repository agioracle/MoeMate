"""Type-check Windows Desktop sources using a completed local Unity player compile.

This does not build or execute a Windows player. Run verify.sh first.
"""
import argparse, subprocess
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--editor',type=Path,default=Path('/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app'))
p.add_argument('--out',type=Path,required=True)
a=p.parse_args()
root=Path(__file__).resolve().parents[1]
responses=[]
for candidate in (root/'Library/Bee/artifacts').glob('*/MoeMate.Desktop.rsp'):
    source=candidate.read_text()
    if '-define:UNITY_EDITOR\n' not in source and '-define:UNITY_STANDALONE_OSX\n' in source:
        responses.append(candidate)
if not responses:raise SystemExit('Run a macOS Unity player build first')
response=max(responses,key=lambda x:x.stat().st_mtime)
out=a.out.resolve();out.mkdir(parents=True,exist_ok=True)
lines=[]
for line in response.read_text().splitlines():
    if line.startswith(('-out:','-refout:')):continue
    if line in ('-define:UNITY_STANDALONE_OSX','-define:PLATFORM_STANDALONE_OSX'):continue
    lines.append(line)
lines+=['-define:UNITY_STANDALONE_WIN','-define:UNITY_STANDALONE_WIN64','-define:PLATFORM_STANDALONE_WIN',f'-out:"{out / "MoeMate.Desktop.WindowsCheck.dll"}"']
target=out/'windows.rsp';target.write_text('\n'.join(lines)+'\n')
scripting=a.editor/'Contents/Resources/Scripting'
result=subprocess.run([scripting/'NetCoreRuntime/dotnet',scripting/'DotNetSdkRoslyn/csc.dll','@'+str(target)],cwd=root,capture_output=True,text=True)
(out/'compile.log').write_text(result.stdout+result.stderr)
print(result.stdout+result.stderr,end='')
if result.returncode:raise SystemExit(result.returncode)
print('PASS Windows conditional C# branch; not a Windows player build or runtime test')
