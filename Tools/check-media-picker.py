"""Wait for a real system file-picker selection in an isolated player."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('model',type=Path);p.add_argument('media',type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True)
tag='p21_ui_'+uuid.uuid4().hex[:8];folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
ident=hashlib.sha256(a.model.read_bytes()).hexdigest().upper()
profile=folder/'desktop.json';profile.write_text(json.dumps(dict(version=2,selected=ident,tutorialDone=True,language='zh-Hans',x=700,y=350,library=[dict(id=ident,path=str(a.model.resolve()),name='QA',motions=dict(items=[dict(path=str(Path('Samples/Motions/Greeting.vrma').resolve()),group=5)]))])))
proc=None
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-mediaFolder',a.media.resolve().parent],stdout=f,stderr=subprocess.STDOUT)
  start=time.monotonic()
  print('Picker test PID',proc.pid,'choose',a.media.resolve(),flush=True)
  while proc.poll() is None and time.monotonic()-start<180:
   text=(out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
   if 'DanceMedia assigned=' in text:
    data=json.loads(profile.read_text());actual=data['library'][0]['motions']['items'][0]['media'];assert actual==str(a.media.resolve()),actual
    windows=re.findall('MediaPanel (\\d+)',text)
    if windows:subprocess.run(['screencapture','-x','-o','-l'+windows[-1],out/'selected.png'],check=True)
    (out/'result.json').write_text(json.dumps(dict(passed=True,extension=a.media.suffix)))
    print('PASS system file picker association persisted',flush=True);break
   time.sleep(.1)
  else:raise TimeoutError('waiting for actual file selection')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 shutil.rmtree(folder)
