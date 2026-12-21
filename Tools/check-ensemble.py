"""macOS standalone acceptance; pass a library JSON with three locally authorized VRMs."""
from pathlib import Path
import argparse,json,os,re,subprocess,time,uuid,shutil,hashlib
cli=argparse.ArgumentParser()
cli.add_argument('library',type=Path)
cli.add_argument('--app',type=Path,default=Path('Builds/MoeMate.app'))
cli.add_argument('--window',type=Path,help='window helper built by perf-tools.sh')
cli.add_argument('--metal',type=Path,help='optional path to the AGX sampler')
cli.add_argument('--seconds',type=int,default=12)
cli.add_argument('--counts',nargs='+',type=int,default=[1,3,9])
cli.add_argument('--out',type=Path,default=Path('Evidence/ensemble'))
cli.add_argument('--arch',default='arm64',choices=['arm64','x86_64'])
cli.add_argument('--vrma',type=Path)
args=cli.parse_args()
if not 5<=args.seconds<=28800:cli.error('seconds must be in 5..28800')
app=(args.app/'Contents/MacOS/MoeMate').resolve()
qa=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'
models=json.loads(args.library.read_bytes())['library'][:3]
assert len(models)==3
entries=[]
for m in models:
    assert hashlib.sha256(Path(m['path']).read_bytes()).hexdigest()==m['id'].lower()
    entries.append({k:m[k] for k in ('id','name','path')})
if args.vrma:
    entries[0]['motions']=dict(items=[dict(path=str(args.vrma.resolve(strict=True)),group=5,fade=120)])
out=args.out.resolve()
out.mkdir(exist_ok=True,parents=True)
for n in args.counts:
    assert n in (1,3,9)
    name='p8_'+uuid.uuid4().hex[:10]
    folder=qa/name
    folder.mkdir(parents=True)
    (folder/'desktop.json').write_text(json.dumps(dict(version=2,library=entries,dance=dict(queue=bool(args.vrma)),selected=entries[0]['id'],x=620,y=300,
        behavior={'enableSleep':False,'enableLocomotion':False})))
    log=out/f'{n}.log'
    cmd=['arch','-'+args.arch,str(app),'-screen-fullscreen','0','-screen-width','420','-screen-height','600','-logFile',str(log),'-desktopTrace','-instance',name,'-ensembleCheck',str(n),'-ensembleSeconds',str(args.seconds)]
    start=time.monotonic()
    wall=time.time()
    process=subprocess.Popen(cmd,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
    peak=0
    samples=[]
    ready=None
    monitor=None
    try:
        while process.poll() is None:
            if time.monotonic()-start>220+args.seconds:raise TimeoutError('player')
            stats=subprocess.run(['ps','-o','rss=,%cpu=','-p',str(process.pid)],text=True,capture_output=True).stdout.split()
            if len(stats)==2:
                peak=max(peak,int(stats[0]))
                if ready:samples.append(float(stats[1]))
            if log.exists() and not ready and 'Ensemble ready' in log.read_text(errors='replace'):
                ready=time.monotonic()-start
                print(n,'ready after',round(ready,2),'s',flush=True)
                if args.metal:
                    with (out/f'{n}-metal.csv').open('w') as stream:
                        monitor=subprocess.Popen([str(args.metal),str(process.pid),'200',str(max(1,args.seconds-2))],stdout=stream)
                helper=args.window or (args.metal.with_name('window') if args.metal else None)
                if helper and helper.exists():
                    wid,width,height=subprocess.check_output([helper,str(process.pid)],text=True).split()
                    if (width,height)!=('210','300'):raise RuntimeError('Expected a compact player on a 2x screen')
                    subprocess.run(['screencapture','-o','-x','-l'+wid,str(out/f'{n}.png')],check=True)
                elif Path('Evidence/live/info').exists():
                    listing=subprocess.check_output(['Evidence/live/info'],text=True)
                    window=re.search(rf'MoeMate {process.pid} id=(\d+) .*w=210',listing)
                    if not window:raise RuntimeError('Expected a 210pt test window on a 2x screen')
                    subprocess.run(['screencapture','-o','-x','-l'+window[1],str(out/f'{n}.png')],check=True)
            time.sleep(.5)
        text=log.read_text(errors='replace')
        assert process.returncode==0 and 'native=True' in text and 'Exception:' not in text,text[-650:]
        if args.metal:assert monitor and monitor.wait(timeout=6)==0,'Metal sampler unavailable'
        result=json.loads(re.search(r'Ensemble result (.*)',text)[1])
        assert result['count']==len(result['models'])==n and result['coverage']>0 and result['frames']>20
        assert result['models']==[entries[i%3]['id'][:10] for i in range(n)]
        if args.vrma and n>1:
            assert result['ensembleSamples']>=(n-1)*result['frames'] and result['ensembleError']<1,result
            assert result['applySkew95']<=50,result
        elapsed=result['frames']/result['fps']
        if abs((time.time()-wall)-(time.monotonic()-start))>2 or elapsed>args.seconds+1:
            raise RuntimeError('Sleep or long frame interrupted the sample. Inspect the log before rerunning.')
        result.update(arch=args.arch,readySeconds=ready,peakRSSKiB=peak,cpuPercent=sum(samples)/max(1,len(samples)))
        (out/f'{n}.json').write_text(json.dumps(result,indent=2))
        print(json.dumps(result),flush=True)
    finally:
        if process.poll() is None:process.terminate();process.wait(timeout=15)
        if monitor and monitor.poll() is None:monitor.terminate();monitor.wait(timeout=5)
        shutil.rmtree(folder)
