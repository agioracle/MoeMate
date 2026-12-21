"""Drive isolated P11 players. Only capture window IDs owned by the test processes."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--app',type=Path,default=Path('Builds/MoeMate-Dance.app'))
parser.add_argument('--audio',action='store_true')
parser.add_argument('--crash',action='store_true')
parser.add_argument('--media',action='store_true')
parser.add_argument('--recorder',type=Path)
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
tag='p11_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(x['id'] for x in entries))==3
profile=folder/'desktop.json'
clips=[Path('Samples/Motions/'+name+'.vrma').resolve() for name in ('Greeting','Curious')]
fixture=folder/'Curious.vrma'
shutil.copyfile(clips[1],fixture)
clips[1]=fixture
entries[0]['motions']=dict(items=[dict(path=str(p),group=5,speed=35,fade=100) for p in clips])
if args.media:
    import wave
    media=folder/'silence.wav'
    with wave.open(str(media),'wb') as w:
        w.setparams((1,2,16000,0,'NONE','NONE'));w.writeframes(bytes(16000*2*3))
    for row in entries[0]['motions']['items']:row['media']=str(media)
profile.write_text(json.dumps(dict(version=2,library=entries,selected=entries[0]['id'],language='zh-Hans',x=950,y=360,dance=dict(queue=True,cycle=False))))
log=d/'player.log'
cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log,'-instance',tag,'-desktopTrace','-motionCheck','garden','-danceTest']
if args.audio:cmd.append('-audioRulesTest')
with (d/'native.log').open('w') as stream:
    proc=subprocess.Popen(cmd,stdout=stream,stderr=subprocess.STDOUT)
def grab(name,pid,wid):
    subprocess.run([helper,str(pid),str(wid)],stdout=subprocess.DEVNULL,check=True)
    subprocess.run(['screencapture','-x','-o','-l'+str(wid),d/(name+'.png')],check=True)
def alive(pid):
    try:os.kill(pid,0);return True
    except ProcessLookupError:return False
def noise():
    import random,wave,array
    path=folder/'diagnostic.wav'
    rng=random.Random(987)
    with wave.open(str(path),'wb') as out:
        out.setparams((1,2,16000,0,'NONE','NONE'))
        out.writeframes(array.array('h',(rng.randrange(-1000,1001) for _ in range(16000*19))).tobytes())
    return subprocess.Popen(['/usr/bin/afplay',path])
seen={}
children=set()
sound=None
try:
    start=time.monotonic()
    while proc.poll() is None:
        assert time.monotonic()-start<120,'timeout'
        time.sleep(.1)
        text=''.join(p.read_text(errors='replace') for p in d.glob('*.log'))
        if 'LinkChangeFixture' in text and fixture.exists():
            fixture.rename(folder/'moved.vrma')
        if 'LinkNoise' in text and args.audio and not sound:sound=noise()
        for line in re.findall(r'LinkShot [^\n]+',text):
            kind,name,*values=line.split()
            if name in seen:continue
            print(line,flush=True)
            stamp,panel,main,a,aw,b,bw=map(int,values)
            seen[name]=[stamp,a,b];children.update([a,b])
            assert a>0 and b>0 and a!=b
            grab(name,proc.pid,panel)
            grab(name+'-main',proc.pid,main)
            grab(name+'-1',a,aw)
            grab(name+'-2',b,bw)
            if args.recorder and name=='playing':
                subprocess.run([args.recorder,d/'recording',str(proc.pid),str(main),str(a),str(aw),str(b),str(bw)],check=True,timeout=20)
            if args.crash and name=='playing':
                proc.kill();proc.wait(timeout=10)
                time.sleep(3)
                for pid,wid in [(a,aw),(b,bw)]:
                    assert alive(pid),'child exited with parent'
                    grab('orphan-'+str(pid),pid,wid)
                logs=''.join(p.read_text(errors='replace') for p in d.glob('player*.log'))
                assert logs.count('ParentLost recovered local window')==2
                assert logs.count('Sense flags=0')>=2
                print('PASS abnormal parent exit, two live recovered windows, capture off',flush=True)
                break
    if args.crash:
        for pid in children:
            os.kill(pid,15)
        raise SystemExit(0)
    assert proc.returncode==0 and 'Link failure' not in text and 'Exception:' not in text
    for i in range(60):
        if not any(map(alive,children)):break
        time.sleep(.2)
    assert not any(map(alive,children)),children
    assert all('Loaded '+row['id'][:10] in text for row in entries)
    assert seen['ready'][1]!=seen['rejoined'][1] and seen['ready'][2]==seen['rejoined'][2]
    for i in (1,2):
        child=json.loads((folder/'Windows'/str(i)/'desktop.json').read_text())
        assert child['selected']==entries[i]['id']
        assert all(not row['motions']['items'] for row in child['library'])
    if args.media:assert 'DanceMedia ready samples=' in log.read_text()
    assert not json.loads(profile.read_text())['dance']['allowedApps']
    print('PASS process lifecycle, model isolation, temporary motions and clean shutdown')
finally:
    if sound and sound.poll() is None:sound.terminate();sound.wait()
    if proc.poll() is None:proc.terminate();proc.wait(timeout=15)
    for pid in children:
        command=subprocess.run(['ps','-p',str(pid),'-o','command='],capture_output=True,text=True).stdout
        if str(args.app.resolve()/'Contents/MacOS/MoeMate') in command and '-instance '+tag in command:
            try:os.kill(pid,15)
            except ProcessLookupError:pass
    for _ in range(50):
        if not any(map(alive,children)):break
        time.sleep(.1)
    if not any(map(alive,children)):shutil.rmtree(folder)
