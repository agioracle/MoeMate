"""Assert real standalone P5 traces. A denied capture never passes as a beat test."""
from pathlib import Path
import argparse,re
p=argparse.ArgumentParser()
for flag in ['dance','duet','feedback','lighting','audio','ambient']:
    p.add_argument('--'+flag,type=Path)
args=p.parse_args()
def check(expected,message):
    if not expected:raise SystemExit(message)
if not any(vars(args).values()):p.error('select at least one check')
for name,path in vars(args).items():
    if not path:continue
    log=path.read_text(errors='replace')
    check('native=True' in log and re.search(r'^Loaded [0-9A-F]+ in ',log,re.M),'Not a native VRM player')
    check(not re.search('Exception:|Shader error|NaN|DllNotFound|Failed to create',log),'Player errors: '+name)
    if name=='dance':
        slots=re.findall(r'^Slot (\d+) blend=1.00 coverage=(\d+)',log,re.M)
        check([int(slot) for slot,n in slots if int(n)>50]==list(range(24)),'Missing dance poses')
        check('Dance paused=True' in log and re.search('Motion Sleep .*?Dance active=False.*?Motion Idle .*?Dance active=True.*?Dance active=False',log,re.S),'Dance interruption failed')
    elif name=='duet':
        m=re.search(r'Duet frames=(\d+) maxDrift=([\d.]+)',log)
        check(m and int(m[1])>=60 and float(m[2])<.01,'Missing or drifting duet')
        check('Queue paused=True' in log and len(set(re.findall('Queue index=(\\d+)',log)))>=2,'Queue did not advance or pause')
    elif name=='feedback':
        check(re.search(r'Voice count=1 playing=True samples=[1-9]\d* particles=[1-9]',log),'Speech or particles failed')
        check('Voice count=2 playing=True volumes=0.5,0.25,0.75' in log and 'Voice unloaded=True' in log,'Voice controls failed')
    elif name=='lighting':
        rows=re.findall(r'Lighting requested=(\d+) supported=(\d+) active=(\d+) coverage=(\d+) alpha=(\d+) changed=(\d+)',log)
        check([int(x[0]) for x in rows]==[1,2,4,8],'Missing quality steps')
        for req,sup,actual,mask,error,changed in rows:
            check(0<int(actual)<=int(sup)<=int(req) and int(mask)>0 and int(error)==0 and int(changed)>0,str((req,sup,actual,mask,error,changed)))
    elif name=='audio':
        check(re.search(r'packets=[1-9]\d* hits=[1-9]\d* bpm=(?:11[5-9]|12[0-5])\.\d active=True',log),'Need a 120 BPM diagnostic signal from actual system capture')
        check(re.search(r'Dance active=True .*?manual=False.*?Dance active=False .*?manual=False',log,re.S),'Auto start/stop missing')
    elif name=='ambient':
        check('ambient=True' in log,'No live desktop color sample')
    print('PASS',name,path)
