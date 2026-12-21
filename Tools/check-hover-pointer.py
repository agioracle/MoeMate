"""Check real OS pointer dwell in a disposable macOS Player; never inject host input."""
import argparse,hashlib,json,os,subprocess,time,uuid
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--app',type=Path,required=True)
p.add_argument('--out',type=Path,required=True)
p.add_argument('--model',choices=['vrm1','vrm0','flat'],default='vrm1')
p.add_argument('--interactive',action='store_true',help='Keep the isolated app open for native menu/drag checks')
a=p.parse_args();root=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True,exist_ok=False)
helper=out/'pointer'
subprocess.run(['xcrun','clang','-fobjc-arc','-framework','Cocoa',str(root/'Tools/pointer-hover-probe.m'),'-o',str(helper)],check=True)
model=root/{'vrm1':'Assets/StreamingAssets/Orbit.vrm','vrm0':'Samples/Characters/OrbitClassic.vrm','flat':'Assets/StreamingAssets/Puff.moe2d'}[a.model]
tag='pointer_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'MoeMate/MoeMate/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
fingerprint=hashlib.sha256(model.read_bytes()).hexdigest().upper()
(folder/'desktop.json').write_text(json.dumps(dict(version=2,selected=fingerprint,library=[dict(id=fingerprint,path=str(model),name=a.model,
    behavior=dict(autonomous=False,entrance=False,idleSwitchTime=120),preferences=dict(hover=dict(head=True,hands=True)))],
    language='zh-Hans',tutorialDone=True,feedback=dict(theme=1),x=800,y=350)))
with (out/'native.log').open('w') as stream:
    proc=subprocess.Popen([str(a.app.resolve()/'Contents/MacOS/MoeMate'),'-logFile',str(out/'player.log'),'-instance',tag,'-desktopTrace','-vrm',str(model)],
        stdout=stream,stderr=subprocess.STDOUT,start_new_session=True)
records=[];origin=last=None;interrupted=False

def log():return (out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
def invoke(mode,*args):
    global interrupted
    run=subprocess.run([str(helper),mode,str(proc.pid),*map(str,args)],capture_output=True,text=True)
    if run.returncode in (7,11):interrupted=True
    if run.returncode:(out/'probe-error.log').write_text(run.stdout+run.stderr)
    run.check_returncode()
    return json.loads(run.stdout) if run.stdout.strip() else None
def move(phase,x,y,duration):
    global origin,last
    before=log();start=time.monotonic();point=invoke('move',x,y,duration,*(last or ()))
    if origin is None:origin=(point['oldX'],point['oldY'])
    last=(point['x'],point['y'])
    events=log()[len(before):];records.append(dict(phase=phase,duration=time.monotonic()-start,point=point,events=events))
    (out/'phases.json').write_text(json.dumps(records,indent=2));print(phase,events.strip(),flush=True)
    return events
try:
    deadline=time.monotonic()+30
    while 'native=True' not in log():
        if proc.poll() is not None or time.monotonic()>deadline:raise RuntimeError('Player did not start')
        time.sleep(.1)
    info=invoke('status');(out/'launcher.json').write_text(json.dumps(dict(pid=proc.pid,tag=tag,folder=str(folder),**info)))
    if info['locked']:raise RuntimeError('Desktop is locked; pointer test deferred')
    deadline=time.monotonic()+30
    while info['idle']<3:
        if time.monotonic()>deadline:raise RuntimeError('User is active; pointer test deferred')
        time.sleep(.1);info=invoke('status')
        if info['locked']:raise RuntimeError('Desktop is locked; pointer test deferred')
    last=(info['x'],info['y'])
    move('leave',.95,.95,2.3)
    count=log().count('Contact head ')
    move('head-before-dwell',.5,.67,.35);assert log().count('Contact head ')==count
    move('head-after-dwell',.5,.67,.6);assert log().count('Contact head ')==count+1
    invoke('capture',out/'head-active.png')
    move('head-expiry-no-repeat',.5,.67,5.3);assert log().count('Contact head ')==count+1
    if a.model!='flat':
        events=move('hand-entry',.29,.30,2.8)
        assert 'Contact right ' in events or 'Contact left ' in events
        invoke('capture',out/'hand-active.png')
        assert 'Contact none' not in move('hand-follow',.33,.37,.45)
        invoke('capture',out/'hand-follow.png')
    assert not any(x in log() for x in ['Exception:','Shader error','Import failed'])
    print('PASS real system pointer dwell, expiry and model response',flush=True)
finally:
    if origin and last and not interrupted:
        restored=subprocess.run([str(helper),'restore',str(proc.pid),*map(str,origin),*map(str,last)],capture_output=True,text=True)
        if restored.returncode:print('Pointer changed; kept user control',flush=True)
    if a.interactive and proc.poll() is None:print('Native UI check remains open:',out/'launcher.json',flush=True)
    else:
        if proc.poll() is None:proc.terminate();proc.wait(timeout=15)
        if (folder/'desktop.json').exists():(out/'settings.json').write_bytes((folder/'desktop.json').read_bytes())
        # Keep the disposable profile as failure evidence; never touch the normal profile.
