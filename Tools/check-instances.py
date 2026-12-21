"""Launch concurrent isolated players. Never use a regular user's profile."""
import hashlib,json,os,shutil,subprocess,sys,time,uuid
from pathlib import Path

root=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'
app=Path('Builds/MoeMate.app/Contents/MacOS/MoeMate').resolve()
out=Path('Evidence/instances').resolve()
out.mkdir(exist_ok=True,parents=True)
library=json.loads(Path(sys.argv[1]).read_bytes())['library'][:2]
names=['p8_'+uuid.uuid4().hex[:12] for _ in range(2)]
all_players=[]
def launch(index,tag):
    log=out/(tag+'.log')
    log.write_text('')
    cmd=[str(app),'-logFile',str(log),'-desktopTrace','-instance',names[index]]
    p=subprocess.Popen(cmd,stdout=subprocess.DEVNULL,stderr=subprocess.STDOUT)
    all_players.append(p)
    return p,log
def wait_ready(p,log):
    for i in range(120):
        if p.poll()!=None:break
        if 'native=True' in log.read_text(errors='replace'):return
        time.sleep(.5)
    raise AssertionError(log.read_text(errors='replace')[-400:])
def stop(p):
    if p.poll()==None:p.terminate();p.wait(timeout=15)
try:
    for i,name in enumerate(names):
        folder=root/name
        folder.mkdir(parents=True)
        entry={k:library[i][k] for k in ('name','path','id')}
        settings=dict(version=2,selected=entry['id'],library=[entry],x=220+750*i,y=380)
        (folder/'desktop.json').write_text(json.dumps(settings))
    players=[launch(i,str(i)) for i in range(2)]
    for p,log in players:wait_ready(p,log)
    print('READY',*[p.pid for p,log in players],flush=True)
    duplicate,log=launch(0,'duplicate')
    code=duplicate.wait(timeout=25)
    assert code!=0 and 'Invalid or busy MoeMate instance' in log.read_text(),(code,log.read_text()[-300:])
    for i,name in enumerate(names):
        saved=json.loads((root/name/'desktop.json').read_bytes())
        assert saved['selected']==library[i]['id'] and len(saved['library'])==1
        assert players[i][0].poll()==None
    stop(players[0][0])
    wait_ready(*launch(0,'reopen'))
    print('PASS independent libraries, duplicate rejected, lock released on exit')
finally:
    for p in all_players:stop(p)
    for name in names:
        if (root/name).exists():shutil.rmtree(root/name)
