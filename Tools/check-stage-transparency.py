"""Check renderer and owned macOS window alpha across stage/compact transitions."""
import argparse,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--app',type=Path,default=Path('Builds/MoeMate.app'))
p.add_argument('--out',type=Path,required=True)
a=p.parse_args()
root=Path(__file__).resolve().parents[1]
out=a.out.resolve();out.mkdir(parents=True,exist_ok=False)
for name,source in [('window','owned-window.m'),('alpha','bench-alpha.m')]:
    subprocess.run(['xcrun','clang','-framework','Cocoa','-fobjc-arc',root/'Tools'/source,'-o',out/name],check=True)
tag='stage_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'MoeMate/MoeMate/MoeMateDesktopQA/Instances'/tag
log=out/'player.log'
samples=[]
def alpha(path):
    w,h,x,y,bw,bh,covered=map(int,subprocess.check_output([out/'alpha',path],text=True).split())
    assert 50<covered<w*h*.9, f'{path}: empty or opaque background ({covered}/{w*h})'
    return dict(width=w,height=h,coverage=covered)
try:
    with (out/'native.log').open('w') as stream:
        proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600',
            '-screen-fullscreen','0','-desktopTrace','-instance',tag,'-motionCheck','stage','-logFile',log],stdout=stream,stderr=subprocess.STDOUT)
        try:
            start=time.monotonic()
            while proc.poll() is None:
                if time.monotonic()-start>75:raise TimeoutError('Stage player timed out')
                text=log.read_text(errors='replace') if log.exists() else ''
                rows=re.findall(r'Stage capture=(stage-\d+) mode=(\d) .*opaque=0',text)
                for key,mode in rows[len(samples):]:
                    wid,*_=subprocess.check_output([out/'window',str(proc.pid)],text=True).split()
                    shot=out/(key+'-window.png')
                    subprocess.run(['screencapture','-x','-o','-l'+wid,shot],check=True)
                    render=out/(key+'-render.png');shutil.copy2(folder/(key+'.png'),render)
                    sample=dict(key=key,mode=int(mode),renderer=alpha(render),window=alpha(shot))
                    samples.append(sample);print('PASS',key,'mode='+mode,sample,flush=True)
                time.sleep(.05)
            assert proc.returncode==0,proc.returncode
        finally:
            if proc.poll() is None:proc.terminate();proc.wait(timeout=15)
    text=log.read_text(errors='replace')
    assert 'Stage transparency passed' in text
    assert not re.search(r'Exception:|Shader error|Import failed|MissingReference',text)
    assert [s['mode'] for s in samples]==[0,1,0,2,0,0],samples
    compact=samples[0]['window']
    for s in samples:
        shape=s['window']
        if s['mode']==0:assert (shape['width'],shape['height'])==(compact['width'],compact['height'])
        else:assert shape['width']>compact['width'] and shape['height']>compact['height']
    (out/'results.json').write_text(json.dumps(samples,indent=2))
    print('PASS transparent large view, saver, compact restoration and rapid repeated switches')
finally:
    if folder.exists():shutil.rmtree(folder)
