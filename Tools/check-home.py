"""Run the standalone desktop settings on three local VRMs, in isolated P13 profiles."""
from pathlib import Path
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid

parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--app',type=Path,default=Path('Builds/MoeMate-Home.app'))
parser.add_argument('--render',action='store_true',help='Export AppKit views and the Unity camera from the standalone Player itself')
parser.add_argument('--legacy',action='store_true')
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
tag='p13_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
folder.mkdir(parents=True,exist_ok=True)
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(e['id'] for e in entries))==3
entries[0]['preferences']=dict(messages=[dict(text='P13 fixture')],persona='local',propPath='fixture.glb')
profile=folder/'desktop.json'
profile.write_text(json.dumps(dict(version=2,selected=entries[0]['id'],library=entries,tutorialDone=False,
    language='en',x=900,y=350,blocked=['org.moemate.fixture'],dance=dict(allowedApps=['org.moemate.audio']),
    reminders=dict(items=[dict(text='Keep reminder',enabled=False)]),feedback=dict(menu=.22),dialogue=dict(model='p13-model'))))
if args.legacy:
    (folder/'settings.json').write_text(json.dumps(dict(isTopmost=False,headBlend=.25,uiSaturation=.6,enableWindowSitting=True,windowSitEdge='down',ttsVolume=0,
        danceSwitchTime=30,menuVolume=.42,llmAuthToken='excluded-fixture',followMusic=True,
        alarms=[dict(id='a',hour=7,minute=20,enabled=True,daysMask=1,text='Old reminder')],
        timers=[dict(id='t',presetSeconds=300,targetUnix=1,running=True,text='Old timer')])))
states={}
def protected():
    cfg=json.loads(profile.read_text())
    assert cfg['tutorialDone'] and cfg['language']=='zh-Hans'
    assert [e['id'] for e in cfg['library']]==[e['id'] for e in entries]
    prefs=cfg['library'][0]['preferences']
    assert prefs['messages'][0]['text']=='P13 fixture' and prefs['propPath']=='fixture.glb' and prefs['persona']=='local'
    assert cfg['reminders']['items'][0]['text']=='Keep reminder'
    assert cfg['dance']['allowedApps']==['org.moemate.audio'] and cfg['dialogue']['model']=='p13-model'
    return cfg
def run(mode):
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',d/(mode+'.log'),'-instance',tag,'-desktopTrace','-motionCheck','garden','-homeTest',mode]
    if args.legacy:cmd.append('-legacyTest')
    if args.render:cmd.append('-renderRole')
    with (d/(mode+'-native.log')).open('w') as stream:
        player=subprocess.Popen(cmd,stdout=stream,stderr=subprocess.STDOUT)
    labels=[]
    try:
        start=time.monotonic()
        while player.poll() is None:
            assert time.monotonic()-start<150,mode
            time.sleep(.075)
            text=''.join(f.read_text(errors='replace') for f in d.glob(mode+'*.log'))
            problems=[s for s in text.splitlines() if 'Home failure' in s or 'Exception:' in s]
            assert not problems,problems
            for line in re.findall(r'HomeShot [^\n]+',text):
                _,key,wid,pet,fold,hidden,hue,sat,step,blocked=line.split()
                if key in states:continue
                print(line,flush=True)
                labels.append(key)
                states[key]=dict(enable=bool(int(fold)),hidden=bool(int(hidden)),hue=float(hue),saturation=float(sat),step=int(step),rules=int(blocked))
                if key in ('migration','imported','undone'):
                    cfg=protected()
                    assert 'excluded-fixture' not in profile.read_text()
                    assert len(cfg['reminders']['items'])==(3 if key=='imported' else 1)
                    if key=='imported':
                        assert all(not x['enabled'] and not x['deadline'] for x in cfg['reminders']['items'][1:])
                        assert cfg['edge']==2 and cfg['dialogue']['volume']==0
                        assert cfg['dance']['interval']==30 and cfg['headBlend']==.25
                        assert abs(cfg['feedback']['menu']-.42)<.001
                    else:assert abs(cfg['feedback']['menu']-.22)<.001 and cfg['dialogue']['volume']==1
                if key in ('reset','undo'):
                    cfg=protected()
                    assert cfg['edgeHide']==(key=='undo') and abs(cfg['feedback']['menu']-(.22 if key=='undo' else 1))<.001
                if args.render:continue
                for suffix,window in [('',wid),('-pet',pet)]:
                    if window=='0' or not suffix and wid==pet:continue
                    for attempt in range(6):
                        if not subprocess.run([helper,str(player.pid),window],stdout=subprocess.DEVNULL).returncode:break
                        time.sleep(.05)
                    else:raise RuntimeError('Window unavailable '+key+suffix)
                    subprocess.run(['screencapture','-x','-o','-l'+window,d/(key+suffix+'.png')],check=True)
        assert player.returncode==0 and labels,mode
        cfg=protected()
        if mode=='main':
            assert all('Loaded '+entry['id'][:10] in text for entry in entries)
            assert 'Home recovery registered=' in text
            assert states['left']['hidden'] and states['right']['hidden']
            assert not any(states[k]['hidden'] for k in ['tray','reveal','screen'])
            assert states['rules']['rules']==1 and states['confirm']['rules']==0
            assert states['reset']['saturation']==1 and states['reset']['hue']==0
            assert states['undo']['saturation']==1.48
        if mode!='first':
            assert cfg['selected']==entries[2]['id'] and cfg['edgeHide'] and cfg['theme']==1
            assert abs(cfg['uiHueShift']-47/360)<.001 and cfg['uiSaturation']==1.48
        if args.render:
            for key in labels:
                for suffix in ('','-pet'):
                    image=folder/(key+suffix+'.png')
                    if image.exists():shutil.copyfile(image,d/image.name)
        print('PASS',mode,len(labels),flush=True)
    finally:
        if player.poll() is None:player.terminate();player.wait(timeout=12)
try:
    for mode in ('first','main','restart'):run(mode)
    (d/'states.json').write_text(json.dumps(states,indent=2))
finally:shutil.rmtree(folder)
