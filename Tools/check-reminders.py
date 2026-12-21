"""Run the standalone clock UI on three local VRMs, in isolated P10 profiles."""
from pathlib import Path
from datetime import datetime
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid

parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--app',type=Path,default=Path('Builds/MoeMate-Reminders.app'))
parser.add_argument('--picker',action='store_true',help='Select Break.wav in the system Open dialog during the edit test')
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
tag='p10_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
folder.mkdir(parents=True)
wave=folder/'Break.wav'
subprocess.run(['/usr/bin/say','-o',wave,'--data-format=LEI16@22050','Time for a break.'],check=True)
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(e['id'] for e in entries))==3
profile=folder/'desktop.json'
def seed(i,clock):
    profile.write_text(json.dumps(dict(version=2,selected=entries[i]['id'],library=entries,language='zh-Hans',x=930,y=340,reminders=clock)))
def run(mode,index,shots):
    log=d/(mode+'.log')
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log,'-instance',tag,'-desktopTrace','-motionCheck','garden','-clockTest',mode,'-clockWav',wave]
    if args.picker and mode=='edit':cmd.append('-clockPicker')
    captured=False
    seen=[]
    with (d/(mode+'-native.log')).open('w') as stream:
        p=subprocess.Popen(cmd,stdout=stream,stderr=subprocess.STDOUT)
    try:
        start=time.monotonic()
        while p.poll() is None:
            if time.monotonic()-start>105:raise TimeoutError(mode)
            time.sleep(.08)
            text=log.read_text(errors='replace') if log.exists() else ''
            text+=(d/(mode+'-native.log')).read_text(errors='replace')
            assert 'Clock failure' not in text and 'Exception:' not in text,[line for line in text.splitlines() if 'Clock failure' in line or 'Exception:' in line]
            picker=re.search(r'ClockPicker (\d+)',text)
            if picker and not captured:
                print('Choose Break.wav',flush=True)
                time.sleep(.65)
                subprocess.run(['screencapture','-x','-o','-l'+picker[1],d/'picker.png'],check=True)
                captured=True
            for label,wid,pet in re.findall(r'ClockShot (\w+) (\d+) (\d+)',text):
                if label in seen:continue
                time.sleep(.28)
                for name,window in [(label,wid),(label+'-pet',pet)]:
                    subprocess.run([helper,str(p.pid),window],stdout=subprocess.DEVNULL,check=True)
                    subprocess.run(['screencapture','-x','-o','-l'+window,d/(name+'.png')],check=True)
                seen.append(label)
                print(mode,label,flush=True)
        assert p.returncode==0 and seen==shots,(seen,p.returncode)
        assert 'Loaded '+entries[index]['id'][:10] in text
        if mode=='edit':
            if args.picker:assert captured and 'ClockPicked Break.wav' in text
            assert 'Bell start custom=True fallback=False repeat=False' in text
        if mode=='due':
            assert text.count('Reminder due=')==4
            arrived=int(re.search(r'Reminder due=Alarm unix=(\d+) queued=3',text)[1])
            assert end<=arrived<=end+3,(end,arrived)
            assert text.count('ClockShot due')==4
            assert 'custom=True fallback=True repeat=True' in text and 'custom=True fallback=False repeat=True' in text
            assert text.count('Bell start')==3
        if mode in ('edit','due'):
            assert len(re.findall(r'Bell playback playing=True position=[1-9]',text))>=(1 if mode=='edit' else 3)
        if mode=='restore':assert 'Reminder due=' not in text
        return json.loads(profile.read_text())['reminders']
    finally:
        if p.poll() is None:p.terminate();p.wait(timeout=10)
try:
    seed(0,{})
    clock=run('edit',0,['empty','editor','alarms','timerEdit','paused','running','stopped','removed','returned'])
    alarm,disabled,timer=clock['items']
    assert alarm['days']==31 and alarm['minute']==455 and alarm['text']=='早安，记得喝水'
    assert not disabled['enabled'] and timer['timer'] and timer['deadline']>time.time()
    print('WAV path matches literally',timer['sound']==str(wave),flush=True)
    assert wave.samefile(timer['sound'])
    assert timer['volume']==15
    print('PASS editing, saved text, weekdays, pause, resume, stop, deletion, WAV preview',flush=True)
    now=int(time.time())
    # Use a real future minute boundary; do not alter the system clock.
    end=((now+12)//60+1)*60
    fire=datetime.fromtimestamp(end)
    print("Waiting for",fire,flush=True)
    stamp=fire.hour*60+fire.minute
    tasks=[dict(minute=stamp,enabledAt=now,text='喝水时间',volume=12),dict(minute=stamp,enabledAt=now,text='看看远处，放松一下眼睛。',sound=''),
           dict(timer=True,deadline=end,seconds=end-now,text='起来走一走',sound=str(wave),volume=15),
           dict(timer=True,deadline=end,seconds=end-now,text='该休息了',sound=str(folder/'missing.wav'),volume=10)]
    seed(1,dict(items=tasks))
    clock=run('due',1,['due1','due2','due3','due4'])
    assert not clock['pending'] and all(t['lastDate']>0 or (t['timer'] and not t['deadline']) for t in clock['items'])
    print('PASS simultaneous alerts, one-by-one dismissal, silent, WAV, missing sound fallback',flush=True)
    state=json.loads(profile.read_text());state['selected']=entries[2]['id'];profile.write_text(json.dumps(state))
    recovered=run('restore',2,['restored','restoredTimers'])
    assert recovered==clock
    print('PASS restart without duplicate delivery')
finally:
    shutil.rmtree(folder)
