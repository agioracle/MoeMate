"""Exercise local codecs and transport in three real standalone VRM sessions."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs=3,type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--formats',required=True,type=Path);p.add_argument('--out',required=True,type=Path);p.add_argument('--recorder',type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True)
tag='p21_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=m.stem,motions=dict(items=[dict(path=str(Path('Samples/Motions/Greeting.vrma').resolve()),group=5)])) for m in a.models]
profile=folder/'desktop.json';profile.write_text(json.dumps(dict(version=2,library=entries,selected=entries[0]['id'],tutorialDone=True,language='zh-Hans',x=650,y=300,dance=dict(queue=True))))
log=out/'player.log'
cmd=[a.app.resolve()/'Contents/MacOS/MoeMate','-logFile',log,'-desktopTrace','-instance',tag,'-screen-width','420','-screen-height','600','-screen-fullscreen','0','-motionCheck','media','-mediaFolder',a.formats.resolve()]
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen(cmd,stdout=f,stderr=subprocess.STDOUT)
  record=None
  start=time.monotonic();seen=set()
  while proc.poll() is None:
   if time.monotonic()-start>210:raise TimeoutError('media')
   text=log.read_text(errors='replace') if log.exists() else ''
   if re.search('Exception:|Shader error|Import failed',text):raise RuntimeError(text[-2200:])
   if a.recorder and record is None and 'Loaded '+entries[0]['id'][:10] in text:
    window=subprocess.check_output(['Evidence/runtime-tools/window',str(proc.pid)],text=True).split()[0]
    record=subprocess.Popen([a.recorder,str(proc.pid),window,out/'codecs.mp4'],stdout=f,stderr=subprocess.STDOUT)
   panels=re.findall('MediaPanel (\\d+)',text)
   if panels and 'panel' not in seen:
    time.sleep(.25);subprocess.run(['screencapture','-x','-o','-l'+panels[-1],out/'panel.png'],check=True);seen.add('panel')
   time.sleep(.1)
  text=log.read_text(errors='replace')
  if record:assert record.wait(timeout=12)==0,'Recording failed'
  assert proc.returncode==0 and not re.search('Exception:|Shader error|Import failed',text),text[-1800:]
  verified=re.findall('MediaVerified (\\S+)',text)
  expected={e['id'][:10]+'-'+f.suffix[1:] for e in entries for f in a.formats.iterdir() if f.suffix in ['.wav','.mp3','.ogg','.aiff','.m4a','.aac','.flac']}
  assert set(verified)==expected,(verified,expected)
  assert all(e['motions']['items'][0]['media'] is None for e in json.loads(profile.read_text())['library'])
  (out/'result.json').write_text(json.dumps(dict(verified=verified,panel='panel' in seen),indent=2));print('PASS',len(verified),'real model/codec playback, pause, seek, resume, clear')
finally:
 if 'proc' in locals() and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 for f in folder.glob('*.png'):shutil.copyfile(f,out/f.name)
 shutil.rmtree(folder)
