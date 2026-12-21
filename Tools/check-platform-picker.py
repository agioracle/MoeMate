"""Wait for a real import through the keyboard -> file service -> system picker path."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('initial',type=Path);p.add_argument('imported',type=Path);p.add_argument('--app',type=Path,required=True);p.add_argument('--out',type=Path,required=True);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True);tag='p23_picker_'+uuid.uuid4().hex[:10]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
def entry(path):return dict(id=hashlib.sha256(path.read_bytes()).hexdigest().upper(),path=str(path.resolve()),name=path.stem)
first=entry(a.initial);target=entry(a.imported);profile=folder/'desktop.json'
profile.write_text(json.dumps(dict(version=2,tutorialDone=True,language='zh-Hans',selected=first['id'],library=[first],x=550,y=300)))
proc=None
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  print('PID',proc.pid,'press Cmd+O in the companion, choose',a.imported.resolve(),flush=True)
  start=time.monotonic()
  while time.monotonic()-start<180 and proc.poll() is None:
   text=(out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
   if 'Loaded '+target['id'][:10] in text:
    data=json.loads(profile.read_text());assert data['selected']==target['id'] and len(data['library'])==2
    assert not re.search("Exception:|Shader error|Import failed",text),text[-1500:]
    time.sleep(.4);window=subprocess.check_output(['Evidence/runtime-tools/window',str(proc.pid)],text=True).split()[0]
    subprocess.run(['screencapture','-x','-o','-l'+window,out/'imported.png'],check=True)
    (out/'result.json').write_text(json.dumps(dict(passed=True,extension=a.imported.suffix,route='keyboard -> file service -> NSOpenPanel -> import')))
    print('PASS real system picker import via shared file service',flush=True);break
   time.sleep(.1)
  else:raise TimeoutError('Waiting for system picker selection')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 shutil.rmtree(folder)
