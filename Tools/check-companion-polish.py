"""Exercise real disposable Players, with owned models and renderer captures only."""
import argparse,hashlib,json,os,re,shutil,subprocess,uuid
from pathlib import Path

p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--app',type=Path,default=Path('Builds/MoeMate.app'))
p.add_argument('--out',required=True,type=Path)
a=p.parse_args();root=Path(__file__).resolve().parents[1];out=a.out.resolve()
out.mkdir(parents=True,exist_ok=False)
models=[('vrm1',root/'Assets/StreamingAssets/Orbit.vrm'),
        ('vrm0',root/'Samples/Characters/OrbitClassic.vrm'),('flat',root/'Assets/StreamingAssets/Puff.moe2d')]
for label,model in models:
    dest=out/label;dest.mkdir()
    tag='polish_'+uuid.uuid4().hex[:12]
    folder=Path(os.environ['TMPDIR'])/'MoeMate/MoeMate/MoeMateDesktopQA/Instances'/tag
    folder.mkdir(parents=True)
    digest=hashlib.sha256(model.read_bytes()).hexdigest().upper()
    (folder/'desktop.json').write_text(json.dumps(dict(version=2,selected=digest,library=[dict(id=digest,path=str(model),name=label)],
        language='zh-Hans',tutorialDone=True,x=800,y=360)))
    try:
        cmd=[a.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0',
            '-logFile',dest/'player.log','-instance',tag,'-desktopTrace','-motionCheck','polish']
        with (dest/'native.log').open('w') as stream:
            subprocess.run(cmd,stdout=stream,stderr=subprocess.STDOUT,check=True,timeout=100)
        log=(dest/'player.log').read_text(errors='replace')
        assert not any(x in log for x in ['Exception:','Shader error','Import failed','MissingReference','NaN']),label
        assert re.search(r'PolishPassed .* native=True coverage=[1-9]\d*',log),label
        expected=['idle-'+str(i) for i in range(10)]+['head','notes','stars']
        if label!='flat':expected+=['hand','drag','chibi']
        for key in expected:
            assert 'PolishShot '+key+' ' in log,key
            assert (folder/('polish-'+key+'.png')).stat().st_size>500,key
        assert 'PolishShot head hover=head contact=head' in log,label
        saved=json.loads((folder/'desktop.json').read_text())
        prefs=next(row for row in saved['library'] if row['id']==saved['selected'])['preferences']
        assert prefs['hover']['head'] and (label=='flat' or prefs['hover']['hands'])
        if label!='flat':assert prefs['wardrobe']['current']['body']==85 and prefs['wardrobe']['current']['head']==115
        shutil.copy2(folder/'desktop.json',dest/'settings.json')
        print('PASS',label,len(expected),'renderer checkpoints, hover, interruption, feedback and settings',flush=True)
    finally:
        for image in folder.glob('polish-*.png'):shutil.copy2(image,dest/image.name)
        shutil.rmtree(folder)
