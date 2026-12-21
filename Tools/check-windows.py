"""Drive isolated P9 players. Only capture window IDs owned by the test processes."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--app',type=Path,default=Path('Builds/MoeMate-Windows.app'))
parser.add_argument('--rollback',action='store_true')
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
helper=d/'window'
subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',Path(__file__).with_name('owned-window.m'),'-o',helper],check=True)
tag='p9_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(x['id'] for x in entries))==3
profile=folder/'desktop.json'
profile.write_text(json.dumps(dict(version=2,library=entries,selected=entries[0]['id'],language='zh-Hans',x=950,y=360)))
log=d/'player.log'
cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log,'-instance',tag,'-desktopTrace','-motionCheck']
if args.rollback:
    # Only change the version in an isolated VRM 0.x fixture. Keep the original binary chunk.
    import struct
    data=args.models[1].read_bytes()
    size=struct.unpack_from('<I',data,12)[0]
    doc=json.loads(data[20:20+size])
    doc['extensions']['VRM']['meta']['version']='P9'
    meta=json.dumps(doc,ensure_ascii=False,separators=(',',':')).encode()
    meta+=b' '*(-len(meta)%4)
    update=folder/'update.vrm'
    update.write_bytes(data[:8]+struct.pack('<II',len(data)-size+len(meta),len(meta))+data[16:20]+meta+data[20+size:])
    cmd+=['rollback','-updateModel',update]
else:cmd+=['garden','-windowTest']
with (d/'native.log').open('w') as stream:
    proc=subprocess.Popen(cmd,stdout=stream,stderr=subprocess.STDOUT)
def grab(name,pid,wid=None):
    # Resolve only this player's exact window. A child may temporarily steal focus.
    assert wid and int(wid)>0
    for attempt in range(10):
        probe=subprocess.run([helper,str(pid),str(wid)],capture_output=True,text=True)
        if not probe.returncode:
            found=probe.stdout.split()[0]
            assert int(found)==int(wid)
            break
        time.sleep(.04)
    else:raise RuntimeError('Window unavailable: '+name)
    subprocess.run(['screencapture','-x','-o','-l'+found,d/(name+'.png')],check=True)
def alive(pid):
    try:os.kill(pid,0);return True
    except ProcessLookupError:return False
seen={}
children=set()
try:
    start=time.monotonic()
    while proc.poll() is None:
        assert time.monotonic()-start<115,'timeout'
        time.sleep(.08)
        text=''.join(p.read_text(errors='replace') for p in d.glob('*.log'))
        for line in re.findall(r'(?:WindowShot|RollbackShot) [^\n]+',text):
            kind,name,*values=line.split()
            if name in seen:continue
            print(line,flush=True)
            seen[name]=values
            if kind=='RollbackShot':
                time.sleep(.32)
                ids=re.findall(r'SessionWindows (\d+) (\d+)',text)
                main,chat=map(int,ids[len(seen)-1])
                grab(name,proc.pid,main)
                if name in ('before','invalid','mismatch','cancel','duplicate','blank','storage'):
                    assert chat!=0
                    grab(name+'-chat',proc.pid,chat)
                continue
            panel,main,a,aw,b,bw=map(int,values)
            grab(name,proc.pid,panel)
            grab(name+'-main',proc.pid,main)
            for slot,pid,wid in [(1,a,aw),(2,b,bw)]:
                if not pid:continue
                children.add(pid)
                grab(name+'-'+str(slot),pid,wid)
                state=json.loads((folder/'Windows'/str(slot)/'desktop.json').read_text())
                expected=None if name in ('switched','back') and slot==1 else entries[slot]['id']
                assert state['selected']==expected,state['selected']
                print('window',slot,state['x'],state['y'],(state['selected'] or 'Orbit')[:10],flush=True)
    assert proc.returncode==0 and 'WindowCheck ' not in text and 'Exception:' not in text
    saved=json.loads(profile.read_text())
    if args.rollback:
        assert list(seen)==['before','invalid','mismatch','cancel','duplicate','blank','storage','success','updated'] and all(v==['True'] for v in seen.values()),seen
        assert saved['selected']==hashlib.sha256(update.read_bytes()).hexdigest().upper()
    else:
        assert list(seen)==['library','manager','second','three','reset','closed','reopened','switched','back'],seen
        assert 'PetRevealed 1' in text
        assert seen['three'][2]!=seen['reopened'][2] and seen['three'][4]==seen['reopened'][4]
        assert saved['selected']==entries[0]['id']
        for i in range(60):
            if not any(map(alive,children)):break
            time.sleep(.2)
        assert not any(map(alive,children)),children
    print('PASS',list(seen))
finally:
    if proc.poll() is None:proc.terminate();proc.wait(timeout=15)
    if not any(map(alive,children)):shutil.rmtree(folder)
