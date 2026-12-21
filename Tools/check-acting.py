"""Capture the desktop player's own model review and motion checkpoints, using a disposable instance."""
import argparse,hashlib,os,json,re,subprocess,shutil,uuid
from pathlib import Path
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--app',required=True,type=Path)
parser.add_argument('--out',required=True,type=Path)
parser.add_argument('--motion',action='store_true')
parser.add_argument('--menu',action='store_true')
parser.add_argument('--proportions',action='store_true',help='Exercise short, long and compact rigs')
args=parser.parse_args()
if args.proportions and not args.motion:parser.error('--proportions requires --motion')
d=args.out.resolve()
d.mkdir(parents=True)
tag='p20_'+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
if args.proportions:
    for entry,(body,head,legs) in zip(entries,[(83,152,72),(85,90,123),(74,135,90)]):
        entry['preferences']=dict(wardrobe=dict(current=dict(body=body,head=head,legs=legs)))
ids=[p['id'][:10] for p in entries]
assert len(set(ids))==3
folder.mkdir(parents=True)
try:
    profile=folder/'desktop.json'
    profile.write_text(json.dumps(dict(version=2,selected=entries[0]['id'],library=entries,tutorialDone=True,language='zh-Hans',x=900,y=350)))
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',d/'player.log','-instance',tag,'-desktopTrace','-motionCheck','acting' if args.motion else 'review']
    if args.menu:cmd[-1:]=['garden','-rigTest']
    with (d/'native.log').open('w') as f:subprocess.run(cmd,stdout=f,stderr=subprocess.STDOUT,timeout=175,check=True)
    log=(d/'player.log').read_text(errors='replace')
    assert not any(e in log for e in ['Exception:','Shader error','Import failed','NaN','MissingReference'])
    if args.menu:
        assert 'RigFailure' not in log and log.count('RigShot')==4
        assert json.loads(profile.read_text())['library'][0]['preferences']['rig']['headYaw']==30
        print('PASS rig response, yaw, mapping, clothing')
    else:assert all('Loaded '+i in log for i in ids)
    if args.motion:
        if args.proportions:
            saved=json.loads(profile.read_bytes())['library']
            for source in entries:
                actual=next(row for row in saved if row['id']==source['id'])['preferences']['wardrobe']['current']
                for key,value in source['preferences']['wardrobe']['current'].items():assert actual[key]==value
            (d/'proportions.json').write_text(json.dumps([e['preferences']['wardrobe']['current'] for e in entries]))
        outcomes=[]
        for i in ids:
            for action in ['gaze','drag','seat','walk','sleep','hand','food','speech','mapping']:
                for phase in ['before','active','interrupt','ready']:
                    key=f'{i}-{action}-{phase}'
                    match=re.search('Act '+key+r' state=(\w+).*',log)
                    assert match and (folder/(key+'.png')).stat().st_size>500,key
                    if phase=='ready':assert match[1]=='Idle' and 'prop=None' in match[0],match[0]
                    if phase=='active' and action in ('drag','seat','walk','sleep'):assert match[1].lower()==action,match[0]
                    outcomes.append(key)
            errors=[float(e) for e in re.findall('Grip '+i+r' seconds=[0-9.]+ pixels=([0-9.]+)',log)]
            assert len(errors)>=2 and errors[-1]<2,(i,errors)
            edge=[float(e) for e in re.findall('Extension '+i+r' seconds=[0-9.]+ pixels=([0-9.]+)',log)]
            assert len(edge)>=2 and edge[-1]<6,(i,edge)
            stats=re.search('Acted '+i+r' handFrames=(\d+) food=([\d.]+)',log)
            assert stats and int(stats[1])>0 and float(stats[2])>.1,(i,stats)
        metrics=re.findall(r'Ground frames=(\d+) target=([\d.]+) solved=([\d.]+)',log)
        assert len(metrics)>=3 and all(float(after)<float(before) for n,before,after in metrics if int(n)>8),metrics
        assert log.count('Offer Cake')==3
        spans=re.findall(r'MouthRange (\w+) low=([\d.]+) peak=([\d.]+)',log)
        assert len(spans)==3 and all(0<=float(lo)<float(hi)-8 and float(hi)<=100.01 for name,lo,hi in spans),spans
        (d/'states.json').write_text(json.dumps(dict(frames=outcomes,ground=metrics,mouth=spans)))
        print('PASS acting',len(outcomes),'frames',metrics)
    if not args.motion and not args.menu:
        shots=re.findall(r'ModelReview (\w+) (\w+)',log)
        assert [i for _,i in shots]==ids
        for token,i in shots:
            assert 'Approved '+i in log
            (folder/(token+'.png')).rename(folder/(i+'-review.png'))
            assert (folder/(i+'.png')).stat().st_size>500
        assert 'MemoryRecovery True' in log and json.loads(profile.read_bytes())['selected']==entries[-1]['id']
        print('PASS 3 import reviews, 3 GPU checks, 1 injected low memory warning')
finally:
    for p in folder.glob('*.png'):shutil.copy(p,d)
    shutil.rmtree(folder)
