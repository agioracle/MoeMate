"""Switch actual VRM0, Puff and VRM1 in the native desktop host."""
import argparse,hashlib,json,os,re,shutil,subprocess,uuid
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs=3,type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True)
tag='p22_'+uuid.uuid4().hex[:12];folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=n) for m,n in zip(a.models,['vrm0','puff','vrm1'])]
(folder/'desktop.json').write_text(json.dumps(dict(version=2,selected=entries[0]['id'],library=entries,tutorialDone=True,language='zh-Hans',x=600,y=300)))
try:
 with (out/'native.log').open('w') as f:
  subprocess.run([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-motionCheck','adapters','-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT,timeout=100,check=True)
 log=(out/'player.log').read_text(errors='replace')
 assert 'Exception:' not in log and 'Shader error' not in log,log[-2000:]
 assert len(re.findall('AdapterVerified ',log))==3 and 'AdapterRollback True' in log and 'CubismFallback True' in log and 'AdapterMixed True' in log
 for actual,name in zip(re.findall(r'AdapterVerified (.*?) format=',log)+['mixed'],['vrm0','puff','vrm1','mixed']):
  assert (folder/(actual+'.png')).stat().st_size>500,actual
  shutil.copyfile(folder/(actual+'.png'),out/(name+'.png'))
 print('PASS VRM0 -> Puff -> VRM1, failed switch rollback, mixed three-character host')
finally:
 for f in folder.glob('*.png'):shutil.copyfile(f,out/f.name)
 shutil.rmtree(folder)
