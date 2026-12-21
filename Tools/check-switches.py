"""Warm real standalone VRM switches. Samples RSS and open descriptors during settled intervals."""
import argparse,hashlib,json,os,re,shutil,subprocess,time,uuid
from pathlib import Path
cli=argparse.ArgumentParser()
cli.add_argument('library',type=Path)
cli.add_argument('--app',type=Path,default=Path('Builds/MoeMate.app'));cli.add_argument('--count',type=int,default=100)
cli.add_argument('--out',type=Path,default=Path('Evidence/switches'))
args=cli.parse_args()
out=args.out.resolve()
out.mkdir(exist_ok=True,parents=True)
log=out/'player.log'
name='swap_'+uuid.uuid4().hex[:10]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/name
folder.mkdir(parents=True)
entries=[{k:m[k] for k in ('id','name','path')} for m in json.loads(args.library.read_bytes())['library'][:2]]
for entry in entries:assert hashlib.sha256(Path(entry['path']).read_bytes()).hexdigest()==entry['id'].lower()
(folder/'desktop.json').write_text(json.dumps(dict(version=2,library=entries,selected=entries[0]['id'],x=620,y=300)))
app=(args.app/'Contents/MacOS/MoeMate').resolve()
cmd=[str(app),'-screen-fullscreen','0','-screen-width','420','-screen-height','600','-logFile',str(log),'-desktopTrace','-instance',name,'-swapCheck',str(args.count)]
proc=subprocess.Popen(cmd,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
samples=[]
start=time.monotonic()
try:
    last=-1
    while proc.poll() is None:
        time.sleep(.4)
        if time.monotonic()-start>max(180,15*args.count):raise TimeoutError()
        if not log.exists():continue
        rows=re.findall(r'Swap result (\d+) model=(\w+) ms=([\d.]+) bytes=(\d+)',log.read_text(errors='replace'))
        if not rows:continue
        n,model,ms,memory=rows[-1];n=int(n)
        if n<=last or n%10 and n!=args.count:continue
        last=n
        rss=int(subprocess.check_output(['ps','-o','rss=','-p',str(proc.pid)]))
        fds=subprocess.check_output(['lsof','-nP','-a','-p',str(proc.pid),'-Ff'],text=True)
        samples.append(dict(n=n,rssKiB=rss,bytes=int(memory),fds=len(re.findall(r'^f\d+',fds,re.M))))
        print(samples[-1],flush=True)
        (out/'samples.json').write_text(json.dumps(samples,indent=2))
    assert proc.returncode==0 and last==args.count and len(rows)==args.count+1
    assert all(x[1]==entries[int(x[0])%2]['id'][:10] for x in rows)
    print('RSS growth',round((samples[-1]['rssKiB']/samples[0]['rssKiB']-1)*100,2),'%')
finally:
    if proc.poll() is None:proc.terminate();proc.wait(timeout=15)
    shutil.rmtree(folder)
