"""Run against three local VRMs using the disposable Unity QA profile."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument('models',type=Path,nargs=3)
p.add_argument('--out',type=Path,required=True)
p.add_argument('--app',type=Path,default=Path("Builds/MoeMate-Library.app"))
p.add_argument('--picker',action='store_true',help='Wait for two actual macOS file selections, in argument order')
args=p.parse_args()
d=args.out.resolve()
d.mkdir(exist_ok=False,parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-fobjc-arc','-framework','Cocoa',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
models=[m.resolve(strict=True) for m in args.models]
def digest(m):
    return hashlib.sha256(m.read_bytes()).hexdigest().upper()
ids=list(map(digest,models))
assert len(set(ids))==3
tag='library_'+uuid.uuid4().hex[:8]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
profile=folder/'desktop.json'
folder.mkdir(parents=True)
profile.write_text(json.dumps(dict(version=2,selected=ids[0],language="zh-Hans",x=32,y=155,library=[dict(id=ids[0],name=models[0].stem,path=str(models[0]))])))
cmd=[args.app/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-desktopTrace','-motionCheck','garden','-instance',tag,'-logFile',d/'player.log','-libraryTest',*models[1:]]
if args.picker:cmd.append('-libraryPicker')
with (d/'native.log').open('w') as output:
    proc=subprocess.Popen(cmd,stdout=output,stderr=subprocess.STDOUT)
seen=set()
panels=0
try:
    t=time.monotonic()
    while proc.poll() is None:
        if time.monotonic()-t>(405 if args.picker else 105):raise TimeoutError('library')
        log=''.join(f.read_text(errors='replace') for f in d.glob('*.log'))
        if args.picker:
            windows=re.findall(r'LibraryPanel (\d+)',log)
            if len(windows)>panels:
                panels+=1
                print("Select",models[panels].name,flush=True)
                time.sleep(1)
                target=windows[-1]
                if int(target)>0:
                    subprocess.run(['screencapture','-x','-o','-l'+target,d/f'picker{panels}.png'])
        for label,wid,actor in re.findall(r'LibraryShot (\w+) (\d+) (\d+)',log):
            if label in seen:continue
            time.sleep(.48)
            for name,target in [(label,wid),(label+'-pet',actor)]:
                subprocess.run([helper,str(proc.pid),target],stdout=subprocess.DEVNULL,check=True)
                subprocess.run(['screencapture','-x','-o','-l'+target,d/(name+'.png')],check=True)
            if label in ('start','importA','library','selected','final'):
                dimensions=subprocess.check_output(['sips','-g','pixelWidth','-g','pixelHeight',d/(label+'.png')],text=True)
                width,height=map(int,re.findall(r'pixel(?:Width|Height): (\d+)',dimensions))
                assert height!=width and width>300,(label,width,height)
            print(label,flush=True)
            seen.add(label)
        time.sleep(.06)
    log=''.join(f.read_text(errors='replace') for f in d.glob('*.log'))
    assert not any(e in log for e in ['Garden failure','Library failure','Exception:','Import failed']),[l for l in log.splitlines() if 'failure' in l or 'Exception:' in l]
    assert proc.returncode==0 and len(seen)==(13 if args.picker else 12),seen
    if args.picker:
        assert re.findall(r'LibraryPicked (.*)',log)==[m.name for m in models[1:]]
        assert panels==2
    for png in (folder/'Avatars').glob('*.png'):
        shutil.copyfile(png,d/png.name)
    if args.picker:
        assert all((d/f'picker{i}.png').is_file() for i in (1,2))
    for m,key in zip(models,ids):
        with m.open('rb') as stream:
            n=int.from_bytes(stream.read(20)[12:16],"little")
            ext=json.loads(stream.read(n))["extensions"]
        if ext.get("VRM",{}).get("meta",{}).get("texture",-1)>=0 or "thumbnailImage" in ext.get("VRMC_vrm",{}).get("meta",{}):
            continue
        assert log.count("Gallery portrait ready "+key+".png")==1
        assert (d/(key+".png")).exists()==(key!=ids[1])
    saved=json.loads(profile.read_text())
    assert saved['selected']==ids[2] and {m['id'] for m in saved['library']}=={ids[0],ids[2]}
    assert ids==list(map(digest,models))
    print('PASS import, portraits, switch, chibi, removal, Orbit, saved selection and original files')
finally:
    if proc.poll() is None:proc.terminate();proc.wait(timeout=10)
    shutil.rmtree(folder)
