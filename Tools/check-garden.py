"""Render isolated local UI fixtures. Capture only windows owned by the test player."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
p=argparse.ArgumentParser()
p.add_argument("model",type=Path)
p.add_argument("--app",type=Path,default=Path("Builds/MoeMate.app"))
p.add_argument("--out",type=Path,required=True)
p.add_argument("--language",default="zh-Hans")
p.add_argument("--large",action="store_true")
p.add_argument("--hover",action="store_true",help="Move the system cursor inside the disposable test player, then restore it")
p.add_argument("--recital",action="store_true",help="Exercise muted system speech and capture the player’s dialogue window")
p.add_argument("--clips",nargs=2,type=Path,help="Two local VRMAs for search, play, pause and previous")
p.add_argument("--star",action="store_true",help="Also capture Starbell preferences and expanded conversation history")
p.add_argument("--sequence",action="store_true",help="Record additional window-only samples of animated panels")
p.add_argument("--theme",type=int,choices=range(3),default=0)
args=p.parse_args()
d=args.out.resolve()
d.mkdir(exist_ok=False,parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-fobjc-arc','-framework','Cocoa',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
def owned_window(pid,wid):
    # AppKit can temporarily shrink a menu while switching sections.
    # Require the same owned window to become visible; never skip a capture.
    for attempt in range(8):
        result=subprocess.run([helper,str(pid),wid],stdout=subprocess.DEVNULL)
        if result.returncode==0:return
        time.sleep(.04)
    raise RuntimeError('Owned UI window unavailable: '+wid)
tag='garden_'+uuid.uuid4().hex[:8]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
m=dict(id=hashlib.sha256(args.model.read_bytes()).hexdigest().upper(),path=str(args.model.resolve()),name=args.model.stem)
if args.clips:
    if args.recital or args.hover or args.clips[0].stem==args.clips[1].stem:p.error("use two distinct clips in a regular run")
    m["motions"]=dict(items=[dict(group=5,path=str(clip.resolve()),enabled=True) for clip in args.clips])
folder.mkdir(parents=True)
(folder/'desktop.json').write_text(json.dumps(dict(version=2,selected=m['id'],library=[m],x=180 if args.hover else 540,y=300,theme=args.theme,large=args.large,language=args.language,behavior=dict(enableSleep=False,enableLocomotion=False))))
cmd=[args.app/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-desktopTrace','-motionCheck','garden','-instance',tag,'-logFile',d/'player.log']
if args.star:cmd.append("-starCheck")
if args.clips:cmd.append("-verifyDanceMenu")
if args.recital:
    if args.hover:p.error("choose one test mode")
    cmd[cmd.index("garden")]="recital"
if args.hover:
    cmd.remove('-motionCheck')
    cmd.remove('garden')
    subprocess.run(['xcrun','clang','-fobjc-arc','-framework','Cocoa',Path(__file__).with_name('hover-probe.m'),'-o',d/'hover'],check=True)
with (d/'native.log').open('w') as output:
    proc=subprocess.Popen(cmd,stdout=output,stderr=subprocess.STDOUT)
try:
    start=time.monotonic()
    if args.hover:
        while time.monotonic()-start<45 and proc.poll() is None:
            log=d/'player.log'
            if log.exists() and 'Loaded '+m['id'][:10] in log.read_text(errors='replace'):break
            time.sleep(.2)
        else:raise TimeoutError('VRM load')
        time.sleep(2)
        subprocess.run([d/'hover',str(proc.pid),d/'hover.png'],timeout=135,check=True)
        raise SystemExit(0)
    # Sample settled frames on both sides of the More → performance → More path.
    sequence_labels={"wheel","group7","group5","expressions","reminders"}
    if args.star:sequence_labels.update({"moreTab","performance","moreUpdated"})
    sampled=False
    captured=set()
    while proc.poll() is None:
        if time.monotonic()-start>190:raise TimeoutError('garden startup and interaction')
        log=''.join(f.read_text(errors="replace") for f in d.glob('*.log'))
        if args.sequence and not sampled and 'RadialOpened ' in log:
            sampled=True
            wid=re.search(r'RadialOpened (\d+)',log)[1]
            tick=time.monotonic()
            for i in range(3):
                if time.monotonic()-tick>.65:break
                owned_window(proc.pid,wid)
                ms=round((time.monotonic()-tick)*1000)
                subprocess.run(['screencapture','-x','-o','-l'+wid,d/f'open-{ms:03d}.png'],check=True)
        if args.recital:
            matches=re.findall(r'Delivery t=[^ ]+ mesh=[^ ]+ smile=([.0-9]+) wonder=([.0-9]+) concern=([.0-9]+)',log)
            if matches:
                for label,value in zip(('smile','wonder','concern'),matches[-1]):
                    if float(value)<.22 or label in captured:continue
                    wid,width,height=subprocess.check_output([helper,str(proc.pid)],text=True).split()
                    if int(width)<400:continue
                    subprocess.run(['screencapture','-x','-o','-l'+wid,d/(label+'.png')],check=True)
                    captured.add(label)
        for label,wid in re.findall(r'GardenCheck (\w+) (\d+)',log):
            if label in captured:continue
            if wid=="0":raise RuntimeError("Missing window "+label)
            time.sleep(.11 if args.recital else .9 if label=='chat' else .32)
            owned_window(proc.pid,wid)
            subprocess.run(['screencapture','-x','-o','-l'+wid,d/(label+'.png')],check=True)
            if args.sequence and label in sequence_labels:
                time.sleep(.38)
                owned_window(proc.pid,wid)
                subprocess.run(['screencapture','-x','-o','-l'+wid,d/(label+'-later.png')],check=True)
            captured.add(label)
            print(label,wid,flush=True)
        time.sleep(.08)
    if args.recital:
        assert proc.returncode==0 and 'Recital ok=True' in log and 'Exception:' not in log
        assert "Recital preferencesPlaying=True" in log
        assert "Recital silent=True released=True interrupted=True" in log
        assert captured=={'smile' ,'wonder','concern'},captured
        raise SystemExit(0)
    if args.sequence:
        assert 'Panel type LiberationSans' in log
        for item in sequence_labels:
            assert (d/(item+"-later.png")).stat().st_size>0
    if args.clips:
        assert 'Queue index=1' in log and 'Queue index=0' in log
    assert "Ring 300.0px anchor" in log
    expected={'wheel','character','empty','chat','connection','studio','tuning','expressions','reminders','guide'}
    expected.update('group'+str(i) for i in (0,2,3,4,5,6,7))
    if args.clips:expected.update(["studioNext","danceSelection"])
    if args.star:
        expected.update(["audioTab","chatTab","wheelTab","alarmEdit","quality","connectionAdvanced","speechMac","speechAdvanced","moreTab","performance","allExpressions","windows","motionOptions","outfits","danceOptions","props","moreUpdated","timerChild","alarmBack","nestedStudio","characterBack","moreBack","listBack","guideBack"])
        saved=json.loads((folder/'desktop.json').read_text())
        assert saved.get("wheelOrder")==[1,8,5,7,9,2,10,11],saved.get("wheelOrder")

    expected.update(['chatLeft','chatRight','speech','events','restored','countdown'])
    assert 'Garden failure' not in log and log.count('Garden dock ')==len(expected)
    assert 'Garden dock chatLeft left' in log and 'Garden dock chatRight right' in log
    assert 'Garden portrait ready' in log and 'Garden action chat' in log
    assert 'Selected Cake' in log and 'Selected Ball' in log and 'Dance active=True' in log
    assert log.count('Garden action dance:manual')==2 and 'Garden action countdown' in log
    assert proc.returncode==0 and captured==expected and 'Exception:' not in log,(proc.returncode,captured)
finally:
    if proc.poll() is None:proc.terminate();proc.wait(timeout=10)
    shutil.rmtree(folder)
