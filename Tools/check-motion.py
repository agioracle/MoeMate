"""Check the default automatic cycle in a -desktopTrace macOS Player log."""
import argparse
import pathlib
import re

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("log",type=pathlib.Path)
args=parser.parse_args()
log=args.log.read_text(errors="replace")
def require(condition,reason):
    if not condition:
        raise SystemExit(reason)
require("native=True" in log and "Loaded " in log,"No native model load")
require(not re.search(r"Exception:|Import failed:|Shader error",log),"Player reported an error")
# Isolate the first load. Manual actions invalidate the automatic-cycle test.
segment=log.split("MoeMate ready ")[1].split("Motion Sleep",1)
require(len(segment)==2,"Wait for automatic sleep")
require(not re.search(r"^Desktop (?!pos\b)",segment[0],re.M),"Input or desktop transition interrupted the automatic cycle")
pattern=r"^Motion (\w+) pose=(\d+) dir=(-?\d+) travel=([\d.]+) at=([\d.]+) left=([\d.]+)"
rows=[(name,int(pose),int(direction),float(travel),float(t),float(x))
      for name,pose,direction,travel,t,x in re.findall(pattern,"Motion Sleep".join(segment),re.M)]
require(len(rows)>4 and rows[0][:2]==("Idle",0),"Missing idle start")
walk=next((i for i,r in enumerate(rows) if r[0]=="Walk"),-1)
require(0<walk<len(rows)-1,"Missing automatic walk")
require(9.8<=rows[1][4]-rows[0][4]<=10.4 and rows[1][:2]==("Idle",1),"No idle transition after 10 seconds")
start=rows[walk]
stop=rows[walk+1]
require(14.8<=start[4]-rows[0][4]<=30.5,"Unexpected wander delay")
require(stop[0]=="Idle","No return to idle")
travel=stop[3]
delta=(stop[5]-start[5])*start[2]
require(abs(delta-travel)<3 and delta>0,"Window movement and stride distance disagree")
sleep=next((r for r in rows[walk+1:] if r[0]=="Sleep"),None)
require(sleep and 29.8<=sleep[4]-stop[4]<=30.6,"Missing 30-second sleep")
print(f"PASS idle → walk at +{start[4]-rows[0][4]:.2f}s → idle after {travel:.0f}px → sleep at +{sleep[4]-stop[4]:.2f}s")
