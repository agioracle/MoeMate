"""Replay the macOS input handler against a dedicated AppKit support window."""
from pathlib import Path
import argparse,hashlib,os,json,re,shutil,subprocess,time,uuid
from contextlib import ExitStack
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs='+',type=Path)
parser.add_argument('--app',required=True,type=Path)
parser.add_argument('--out',required=True,type=Path)
args=parser.parse_args()
out=args.out.resolve();out.mkdir(parents=True)
for binary,source in [('peer','Native/macOS/WindowFixture.m'),('window','Tools/owned-window.m'),('alpha','Tools/bench-alpha.m')]:
    subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',source,'-o',out/binary],check=True)
def exercise(model,number):
    tag='p20_'+uuid.uuid4().hex[:12]
    folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
    d=out/str(number);d.mkdir()
    folder.mkdir(parents=True)
    ident=hashlib.sha256(model.read_bytes()).hexdigest().upper()
    clips=[(0,'Greeting'),(0,'Curious'),(1,'Curious'),(2,'Greeting'),(3,'Stroll'),(4,'Doze')]
    pool=[dict(group=k,path=str(Path('Samples/Motions',v+'.vrma').resolve()),fade=260) for k,v in clips]
    actor=dict(id=ident,name=model.stem,path=str(model.resolve()),motions=dict(items=pool))
    profile=folder/'desktop.json'
    profile.write_text(json.dumps(dict(version=2,x=530,y=138,edge=1,anchor=.4,language='zh-Hans',pinned=True,selected=ident,library=[actor],tutorialDone=True)))
    log=d/'player.log'
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log,'-instance',tag,'-desktopTrace','-motionCheck','desktop']
    control=d/'control'
    with ExitStack() as stack:
        def start(args,filename):
            stream=stack.enter_context((d/filename).open('w'))
            proc=subprocess.Popen(args,stdout=stream,stderr=subprocess.STDOUT)
            def stop():
                if proc.poll() is None:proc.terminate()
                proc.wait(timeout=12)
            stack.callback(stop)
            return proc
        stack.callback(shutil.rmtree,folder)
        peer=start([out/'peer',control,'--passive'],'peer.log')
        player=start(cmd,'native.log')
        start_time=time.monotonic()
        wid=None;seen=set()
        while player.poll() is None and time.monotonic()-start_time<38:
            time.sleep(.09)
            if not log.exists():continue
            text=log.read_text(errors='replace')
            if 'Loaded '+ident[:10] not in text:continue
            if not wid:
                wid,w,h=map(int,subprocess.check_output([out/'window',str(player.pid)],text=True).split())
                geometry=f'{530+w//2-192} {138+round(h*.4)+35} 384 155 '
            rows=re.findall(r'^Motion (\w+) pose=(\d+)',text,re.M)
            if not rows:continue
            label=rows[-1][0]
            if label=='Idle' and 'Walk' in seen:label='Returned'
            if label not in seen:
                if label=='Drag':control.write_text(geometry+'0')
                if label=='Walk':control.write_text('clear')
                time.sleep(.34)
                subprocess.run([out/'window',str(player.pid),str(wid)],check=True,stdout=subprocess.DEVNULL)
                def capture(key):
                    path=d/(key+'.png')
                    for _ in range(5):
                        subprocess.run(['screencapture','-x','-o','-l'+str(wid),path],check=True)
                        coverage=int(subprocess.check_output([out/'alpha',path],text=True).split()[-1])
                        if coverage>500:return coverage
                        time.sleep(.08)
                    raise AssertionError('Empty image '+key)
                pixels=capture(label)
                if label=='Seat':
                    control.write_text(geometry+str(w//2))
                    time.sleep(.55)
                    covered=capture('Occluded')
                    control.write_text(geometry+'0')
                    time.sleep(.50)
                    restored=capture('Uncovered')
                    print('Seat alpha',pixels,covered,restored,flush=True)
                    assert covered<.85*min(pixels,restored) and restored>.7*pixels
                seen.add(label)
            if label=='Returned' and 'Ground frames=' in text:break
        control.write_text('quit')
        peer.wait(timeout=5)
        print(model.name,sorted(seen),flush=True)
        subprocess.run(['python3','Tools/check-vrma.py',log],check=True)
        subprocess.run(['python3','Tools/check-contact.py',log],check=True)
        assert {'Idle','Sleep','Drag','Seat','Walk','Returned'}<=seen
for index,model in enumerate(args.models):exercise(model,index)
