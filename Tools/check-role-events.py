"""Run the standalone role events on three local VRMs, in isolated P12 profiles."""
from pathlib import Path
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid

parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--app',type=Path,default=Path('Builds/MoeMate-Events.app'))
parser.add_argument('--log-only',action='store_true',help='Run Player checks without capturing any windows')
parser.add_argument('--render',action='store_true',help='Export AppKit views and the Unity camera from the standalone Player itself')
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
tag='p12_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
folder.mkdir(parents=True)
import socket
voices=folder/'Voices'
bad=folder/'Invalid'
voices.mkdir();bad.mkdir()
for name,line in [('one','Hi.'),('two','Hey.'),('three','Rest.')]:
    subprocess.run(['/usr/bin/say','-o',voices/(name+'.wav'),'--data-format=LEI16@22050',line],check=True)
legacy=folder/'Legacy'
legacy.mkdir()
shutil.copyfile(voices/'one.wav',legacy/'hello.wav')
rules=[dict(trigger=key,file='one.wav',volume=.4) for key in 'hello head left sleep wake menuStartup menuOpen menuClose menuToggle menuSlider menuDropdown menuButton bubbleOpen bubbleClose randomStream chatStream alarmStream minecraftStream minecraft'.split()]
rules.extend([dict(trigger='alarm',file='three.wav',volume=.15),dict(trigger='head',file='three.wav',weight=3,volume=.4)])
for k in ['head','left']:rules.append(dict(trigger=k,file='two.wav',layer=True,volume=.3))
(voices/'voices.json').write_text(json.dumps(dict(version=1,rules=rules)))
(bad/'voices.json').write_text(json.dumps(dict(version=1,rules=[dict(file='../invalid.wav',trigger='head')])))
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(e['id'] for e in entries))==3
entries[0]['preferences']=dict(voicePath=str(voices),restoreVoice=True)
profile=folder/'desktop.json'
profile.write_text(json.dumps(dict(version=2,selected=entries[0]['id'],library=entries,language='zh-Hans',x=930,y=340,feedback=dict(effects=True,voice=.18,effect=.08,menu=.08),dialogue=dict(minecraft=True))))
def run(mode):
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',d/(mode+'.log'),'-instance',tag,'-desktopTrace','-motionCheck','garden','-roleTest','-badVoice',bad,'-goodVoice',voices,'-legacyVoice',legacy]
    if args.render:cmd.append('-renderRole')
    if mode=='restart':cmd.append('-restoreRole')
    with (d/(mode+'-native.log')).open('w') as stream:p=subprocess.Popen(cmd,stdout=stream,stderr=subprocess.STDOUT)
    seen={};sent=False
    try:
        start=time.monotonic()
        while p.poll() is None:
            assert time.monotonic()-start<200,mode
            time.sleep(.1)
            text=''.join(f.read_text(errors='replace') for f in d.glob(mode+'*.log'))
            if 'RoleUDP' in text and not sent:
                with socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as sock:
                    for payload in (dict(type='invalid'),dict(type='mob_proximity',name='Zombie',distance=4.5,player='Alex',biome='Plains'),dict(type='death')):
                        sock.sendto(json.dumps(payload).encode(),('127.0.0.1',32145))
                sent=True
            for name,wid,pet,count,clips,label in re.findall(r'RoleShot (\w+) (\d+) (\d+) (\d+) (\d+) ([^\n]*)',text):
                if name in seen:continue
                print(mode,name,count,clips,label[:65],flush=True)
                seen[name]=(int(count),int(clips),label)
                if args.log_only or args.render:continue
                time.sleep(.08)
                for suffix,window in [('',wid),('-pet',pet)]:
                    if int(window)<=0:continue
                    for attempt in range(6):
                        if not subprocess.run([helper,str(p.pid),window],stdout=subprocess.DEVNULL).returncode:break
                        time.sleep(.075)
                    else:raise RuntimeError(f"Not visible {name}{suffix} pid={p.pid} window={window}")
                    subprocess.run(['screencapture','-x','-o','-l'+window,d/(name+suffix+'.png')],check=True)
        if args.render:
            for key in seen:
                for suffix in ('','-pet'):
                    if not suffix and key in ('head','left'):continue
                    image=folder/(key+suffix+'.png')
                    assert image.stat().st_size>500,image.name
                    shutil.copyfile(image,d/image.name)
        assert p.returncode==0 and 'Exception:' not in text and 'Role failure' not in text
        if mode=='restart':
            assert seen['restart'][:2]==(2,3) and seen['restartUnload'][:2]==(2,0)
            return
        assert all('Loaded '+e['id'][:10] in text for e in entries)
        assert seen['saved'][0]==1 and seen['both'][0]==2 and seen['restored'][:2]==(2,3)
        assert all(seen[k][:2]==(0,0) for k in ('variant_a','removed','variant_b'))
        assert '晚安' in seen['sleep'][2]
        assert all(key in seen['minecraft'][2] for key in ['Alex','Zombie','4.5','Plains'])
        assert 'Cue alarm from pack' in text and 'Bell playback playing=True' in text
        quiet=text.split('Role alarm quiet')[1].split('RoleShot quiet')[0]
        custom=text.split('Role alarm override')[1].split('RoleShot override')[0]
        assert 'Reminder due=' in quiet and 'Bell start' not in quiet and 'Cue alarm' not in quiet
        assert 'Bell start custom=True fallback=False' in custom and 'Cue alarm' not in custom
        assert 'Bell playback playing=True' in custom
        assert 'Role object hidden Ball' in text.split('RoleShot sleep')[1] and 'Voice pack ·' in text
        assert 'Motion Idle' not in text.split('Role event sleep')[1].split('RoleShot sleep')[0]
        assert seen['legacy'][1]==1 and seen['pack'][1]==3
        for cue in ('menuSlider','menuButton','menuStartup','menuClose','randomStream','minecraftStream','chatStream','alarmStream'):
            assert 'Cue '+cue+' layer=False playing=True' in text,cue
        for key in ('head','left'):
            for layer in ('True','False'):assert f'Cue {key} layer={layer} playing=True' in text
        assert 'Cue head' in text.split('Voice pack ·')[-1]
        assert 'Cue bubbleOpen' in text and 'Cue bubbleClose' in text
        assert 'Cue menuOpen' in text and 'Cue menuDropdown' in text and 'Cue menuToggle' in text
        state=json.loads(profile.read_text())
        assert state['selected']==entries[0]['id'] and len(state['library'][0]['preferences']['messages'])==2
    finally:
        if p.poll() is None:p.terminate();p.wait(timeout=10)
try:
    run('events');print('PASS messages, state objects, layered voices, malformed pack, UDP, reminders, switching',flush=True)
    run('restart');print('PASS restart and unload',flush=True)
finally:shutil.rmtree(folder)
