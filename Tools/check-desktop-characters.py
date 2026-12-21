"""Record multiple real characters through the native platform interfaces."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs='+',type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);p.add_argument('--recorder',type=Path);a=p.parse_args()
r=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True)
tag='p22_'+uuid.uuid4().hex[:12];folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=m.stem) for m in a.models]
(folder/'desktop.json').write_text(json.dumps(dict(version=2,library=entries,selected=entries[0]['id'],tutorialDone=True,language='zh-Hans',x=600,y=300)))
proc=record=None
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-motionCheck','modules','-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  start=time.monotonic()
  while proc.poll() is None:
   if time.monotonic()-start>150:raise TimeoutError('characters')
   log=(out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
   if a.recorder and record is None and re.search(r'^Loaded [A-F0-9]{10} in',log,re.M):
    listing=subprocess.run([r/'Evidence/runtime-tools/window',str(proc.pid)],capture_output=True,text=True).stdout.split()
    if not listing:continue
    wid=listing[0]
    record=subprocess.Popen([a.recorder,str(proc.pid),wid,out/'characters.mp4'],stdout=f,stderr=subprocess.STDOUT)
   time.sleep(.1)
  if record:assert record.wait(timeout=12)==0
  log=(out/'player.log').read_text(errors='replace');assert proc.returncode==0 and not re.search('Exception:|Shader error',log),log[-2500:]
  rows=re.findall(r'ModuleVerified (\w+) supported=(True|False) visible=(\d+)',log)
  assert len(rows)==len(entries) and all(ok=='True' and int(n)>400 for _,ok,n in rows) and 'ModuleGroup True' in log,rows
  (out/'result.json').write_text(json.dumps(dict(models=rows),indent=2));print('PASS',len(rows),'characters, native mask, platform services and mixed group')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 for f in folder.glob('*.png'):shutil.copyfile(f,out/f.name)
 shutil.rmtree(folder)
