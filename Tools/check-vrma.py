"""Verify a -desktopTrace -motionCheck desktop Player run with two idles and a seat peer."""
import argparse
import pathlib
import re

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('log',type=pathlib.Path)
args=parser.parse_args()
text=args.log.read_text(errors='replace')
def require(condition,reason):
    if not condition:
        raise SystemExit(reason)
require('native=True' in text and 'Loaded ' in text,'No native avatar')
require(not re.search('Exception:|Shader error|Import failed:|Motion import failed',text),'Unexpected player error')
events=re.findall(r'^VRMA (\w+) index=(\d+).*result=Applied',text,re.M)
require({'0','1'}<={i for state,i in events if state=='Idle'},'Idle pool did not rotate')
expected=iter(state for state,i in events)
for state in ['Idle','Sleep','Drag','Seat','Walk','Idle']:
    require(state in expected,'Missing or out-of-order playback of '+state)
require('sitting=True clips=1' in text,'Unconfirmed window seat')
walk=text.split('Motion Walk ',1)[1]
start=re.search(r'left=([\d.]+)',walk)
end=re.search(r'Motion Idle .*?travel=([\d.]+).*?left=([\d.]+)',walk)
require(start and end,'Missing window positions')
travel=float(end[1])
require(travel>0 and abs(abs(float(end[2])-float(start[1]))-travel)<3,'Window travel mismatch')
print(f'PASS VRMA rotation, sleep → drag → seat → walk {travel:.0f}px → idle')
