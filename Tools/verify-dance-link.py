"""Validate standalone dance-link samples, independent of screenshots or Editor mocks."""
from pathlib import Path
import json,re,sys,math
d=Path(sys.argv[1])
logs=[p.read_text(errors='replace') for p in d.glob('*.log')]
text='\n'.join(logs)
assert 'Link failure' not in text and 'Exception:' not in text
samples=[[],[],[]]
for line in re.findall(r'LinkSample [^\n]+',text):
    _,stamp,slot,follow,active,pause,index,clip,pos,capture,key=line.split()
    record=dict(ms=int(stamp),following=follow=='True',playing=active=='True',paused=pause=='True',index=int(index),clip=clip=='True',position=float(pos),capture=int(capture),key=key)
    samples[int(slot)].append(record)
    if int(slot):assert not record['capture']
result={}
for name,t in re.findall(r'LinkShot (\w+) (\d+)',text):
    rows=[min(items,key=lambda x:abs(x['ms']-int(t))) for items in samples]
    assert all(abs(x['ms']-int(t))<300 for x in rows),name
    result[name]=rows
    print(name,*(f"{r['key'][:5]} {r['position']} {'play' if r['playing'] else 'idle'}" for r in rows))
    assert all(x['following']==(name!='detached') for x in rows[1:]),name
    for i,r in enumerate(rows):
        expected=name not in ('ready','stopped','settings','blocked','gated','off') and not (i and name=='detached')
        assert r['playing']==expected,(name,r)
        assert r['paused']==(name in ('paused','seek')),name
        if name=='detached' and i:continue
        if name=='fallback' and i:
            assert not r['clip'] and r['playing']
            continue
        assert r['key']==rows[0]['key'] and r['index']==rows[0]['index'],name
        if r['clip']:
            assert r['key']!='-'
            # Project both samples to the screenshot timestamp using fixture rate.
            delta=r['position']-rows[0]['position']
            if not r['paused']:delta-=(r['ms']-rows[0]['ms'])*.00035
            r['errorMs']=round(abs((delta+1.5)%3-1.5)*1000,2)
            assert r['errorMs']<60,(name,r)
        if name=='seek':assert abs(r['position']-2.1)<.001
        if name=='procedural':assert not r['clip'] and r['index']==3
for name in ['ready','playing','paused','seek','resumed','next','previous','rejoined','detached','attached','stopped','procedural','settings']:assert name in result
assert result['playing'][0]['key']==result['previous'][0]['key']!=result['next'][0]['key']
assert result['fallback'][0]['clip'] and all(r['clip'] for r in result['recovered'])
assert text.count('Linked clip unavailable')>=2
assert sum(0<int(at)<int(planned) for at,planned in re.findall(r'Linked clip ready (\d+) planned=(\d+)',text) if int(planned)>0)>=2
if 'LinkNoise' in text:
    for name in ['blocked','automatic','gated','any']:assert result[name][0]['capture']==1
    assert not result['off'][0]['capture']
    peaks=re.findall(r'Sense state=2 packets=\d+ hits=\d+ bpm=[\d.]+ active=(True|False) peak=([\d.]+)',text)
    assert all(any(flag==expected and float(peak)>.01 for flag,peak in peaks) for expected in ('True','False'))
    assert 'manual=False' in text and 'Audio rule allowed=True' in text
(d/'samples.json').write_text(json.dumps(result,indent=2))
print('PASS',len(result),'states, max clip position error (ms)',max(r.get('errorMs',0) for rows in result.values() for r in rows))

# All matching clip samples, including seeks and transitions between matching
# states. This is the mixer clock, not a physical display timestamp.
errors=[]
outliers=[]
excluded=0
leaders=sorted(samples[0],key=lambda r:r['ms'])
for channel in samples[1:]:
    for child in channel:
        if not child['following'] or not child['playing'] or not child['clip']:continue
        parent=min(leaders,key=lambda r:abs(r['ms']-child['ms']))
        delta=child['ms']-parent['ms']
        if abs(delta)>150 or not parent['clip'] or parent['key']!=child['key'] or parent['paused']!=child['paused']:
            excluded+=1
            continue
        age=0 if child['paused'] else delta*.00035
        errors.append(abs((child['position']-parent['position']-age+1.5)%3-1.5)*1000)
        if errors[-1]>50:
            outliers.append(dict(errorMs=round(errors[-1],3),lead=parent,peer=child))
(d/'outliers.json').write_text(json.dumps(outliers,indent=2))
assert len(errors)>20
errors.sort()
metrics=dict(n=len(errors),excluded=excluded,p95=round(errors[math.ceil(.95*len(errors))-1],3),worst=round(max(errors),3))
(d/'sync.json').write_text(json.dumps(metrics,indent=2))
print('Mixer time errors (ms)',metrics)
assert metrics['p95']<=50
# Observe the first sampled pose after the test scrub instead of inferring
# transition latency from periodic samples on opposite sides of a discontinuity.
if 'LinkPausedFrame ' in text:
    jumps={}
    for at,slot,position in re.findall(r'LinkPausedFrame (\d+) (\d+) ([0-9.]+)',text):
        if abs(float(position)-2.1)<.001:
            jumps[int(slot)]=min(jumps.get(int(slot),int(at)),int(at))
    assert set(jumps)=={0,1,2},jumps
    lag=[jumps[i]-jumps[0] for i in (1,2)]
    print('First pose after seek (child - parent, ms)',lag)
    metrics['seekDelayMs']=lag
    (d/'sync.json').write_text(json.dumps(metrics,indent=2))
