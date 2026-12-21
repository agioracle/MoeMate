"""Exercise real garment skinning, conflict groups, race recovery and a cold restart."""
from pathlib import Path
import argparse,hashlib,json,os,re,shutil,subprocess,uuid
import moepack
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--app',type=Path,required=True)
parser.add_argument('--out',type=Path,required=True)
args=parser.parse_args()
out=args.out.resolve()
out.mkdir(parents=True)
assert len({hashlib.sha256(p.read_bytes()).digest() for p in args.models})==3
for index,model in enumerate(args.models):
    tag='p20_'+uuid.uuid4().hex[:12]
    folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
    folder.mkdir(parents=True)
    d=out/str(index)
    d.mkdir()
    try:
        ident=hashlib.sha256(model.read_bytes()).hexdigest().upper()
        entry=dict(id=ident,path=str(model.resolve()),name=model.stem)
        profile=folder/'desktop.json'
        profile.write_text(json.dumps(dict(version=2,selected=ident,library=[entry]+([dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),path=str(p.resolve()),name=p.stem) for p in args.models[1:]] if index==0 else []),tutorialDone=True,language='zh-Hans')))
        cape=Path('Samples/Clothing/Capelet.glb')
        pack=folder/'qa.moepack'
        moepack.write_archive(dict(id='qa.cape',kind='garment',entry='coat.glb',version='1.0.0',author='QA',license='Local',source='Sample'),cape.read_bytes(),pack)
        root=folder/'Packs'
        review=moepack.studio(dict(op='review',path=str(pack)))
        moepack.studio(dict(op='install',path=str(pack),root=str(root),manifest=review['manifest'],grant='garment',revision=moepack.studio(dict(op='list',root=str(root)))['revision']))
        shutil.copyfile(cape,folder/'second.glb')
        shutil.copyfile('Samples/Props/BerryRing.glb',folder/'broken.glb')
        for stage,expected in [('main','initial worn covered stack exclusive combine disabled enabled rejected'),('restart','restored removed undo')]:
            log=d/(stage+'.log')
            cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log,'-instance',tag,'-desktopTrace','-motionCheck','layers','-resume','yes' if stage=='restart' else 'no']
            with (d/(stage+'-native.log')).open('w') as f:subprocess.run(cmd,stdout=f,stderr=subprocess.STDOUT,timeout=95,check=True)
            text=log.read_text(errors='replace')
            assert not any(m in text for m in ['Exception:','Layer failure','Import failed','Shader error','Recovered settings']),log
            assert 'native=True' in text and 'Loaded '+ident[:10] in text and 'FirstFrame pixels=' in text
            labels=re.findall(r'^Layers (\w+) True ',text,re.M)
            gaps=[float(n) for n in re.findall(r"layers=2 gapMm=([0-9.]+)",text)]
            assert len(gaps)>=2 and min(gaps)>1 and max(gaps)-min(gaps)<.6,gaps
            assert labels==expected.split(),(log,labels)
            for name in labels:assert (folder/(name+'.png')).stat().st_size>500,name
            if index==0 and stage=="restart":
                for key in ['primary','guest']:
                    assert 'Party '+key+' True' in text and (folder/(key+'.png')).stat().st_size>500
            data=json.loads(profile.read_bytes())
            assert len(data['layers'])==5 and len(data['library'][0]['preferences']['wardrobe']['current']['pieces'])==2
            print('PASS',model.name,stage,labels,flush=True)
    finally:
        for path in folder.glob('*.png'):shutil.copy(path,d)
        shutil.rmtree(folder)
