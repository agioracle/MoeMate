"""Validate three isolated macOS standalone runs. See Docs/UserGuide.md for arguments."""
import argparse
from pathlib import Path
import re

def read(path):
    log = path.read_text(errors='replace')
    if not re.search(r'^MoeMate ready VRM .*native=True', log, re.M):
        raise SystemExit(f'{path}: expected native VRM player')
    if re.search('Exception:|Shader error|Import failed|NaN|Failed to create',log):
        raise SystemExit(f'{path}: player error')
    return log

def expect(ok, message):
    if not ok:
        raise SystemExit(message)

parser=argparse.ArgumentParser(description=__doc__)
for arg in ('stage','languages','interaction'):
    parser.add_argument(arg,type=Path)
args=parser.parse_args()
samples = re.findall(r'Stage sample=(\d) size=(\d+)x(\d+) alpha=([\d.]+)', read(args.stage))
expect([s[0] for s in samples]==list('1020'),f'Unexpected mode order {samples}')
expect(samples[0][1:]==samples[2][1:] and samples[1]==samples[3],'Frame restoration failed')
expect(all(int(samples[0][i])>int(samples[1][i]) for i in (1,2)),'Expected enlarged frame')
expect([float(s[3]) for s in samples]==[0,0,0,0],'Stage background must stay transparent')
print('PASS large view and saver return to compact size')
locales=re.findall(r'^Locale (\S+) name=(.+?) count=(\d+) channels=(\d+)',read(args.languages),re.M)
expect([s[0] for s in locales]=='en zh-Hans zh-Hant ja ko de es fr pl ru tr uk kk'.split(),'Incomplete locale sequence')
expect(all(int(s[2])>180 and int(s[3])>0 for s in locales),'Incomplete dictionary or no expression channels')
expect(len({s[1] for s in locales})>=10,'Unexpected translation fallback')
print('PASS 13 locale changes')
run=read(args.interaction)
offset=0
for key in ['Stage mode=1','Contact head','Tap released=True flags=0','Before dismiss=Countdown',
            'After dismiss=None','Stage mode=0','Locked=True state=Idle','Before switch flags=12 item=Cake',
            'After switch changed=True flags=0 busy=False']:
    pos=run.find(key,offset)
    expect(pos>=0,'Missing or out of sequence: '+key)
    offset=pos+len(key)
print('PASS head contact, alert tap, position lock, switch and release')
