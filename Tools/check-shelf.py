"""Drive the native manager on a disposable three-model macOS player profile."""
from pathlib import Path
import argparse,hashlib,json,os,plistlib,shutil,subprocess,uuid
import moepack
parser=argparse.ArgumentParser()
parser.add_argument('models',nargs=3,type=Path)
parser.add_argument('--app',type=Path,required=True)
parser.add_argument('--out',type=Path,required=True)
parser.add_argument('--creator',action='store_true')
parser.add_argument('--continuity',action='store_true')
parser.add_argument('--collections',action='store_true')
parser.add_argument('--voices',action='store_true')
args=parser.parse_args()
d=args.out.resolve()
d.mkdir(parents=True)
tag=('p15_' if args.creator else 'p14_')+uuid.uuid4().hex[:12]
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag
entries=[dict(id=hashlib.sha256(p.read_bytes()).hexdigest().upper(),name=p.stem,path=str(p.resolve())) for p in args.models]
assert len(set(e['id'] for e in entries))==3
steps=[]
def go(**attrs):
    if "file" in attrs and not attrs.get("kind"):attrs["file"]+=".moepack"
    steps.append(attrs)
a,b='demo.ring','demo.cape'
def shot(key,rows=(),screen='list'):go(shot=key,rows=list(rows),screen=screen)
def press(key,**kw):go(click=key,**kw)
def manage():
    for name,kind,key,src,v,deps in [('ring','accessory',a,'Props/BerryRing.glb','1.0.0',{}),('cape','garment',b,'Clothing/Capelet.glb','1.0.0',{a:'1.0.0'}),('next','accessory',a,'Props/BerryRing.glb','2.0.0',{})]:
        moepack.write_archive(dict(id=key,kind=kind,entry='content.glb',version=v,author='MoeMate',source='Samples',license='Local test',requires=deps),(Path('Samples')/src).read_bytes(),(folder/(name+".moepack")))
    (folder/'bad.moepack').write_bytes(b'bad package')
    shot('empty');go(file='bad');shot('invalid')
    go(file='cape');press('commit',accept=True);shot('dependency',[],'review');press('cancel')
    go(file='ring');shot('review',[],'review');press('commit');shot('grant',[],'review')
    press('commit',accept=True,file='next',replace=True);shot('replaced',[],'review')
    go(file='ring');press('commit',accept=True);shot('added',[a])
    press("detail:"+a);press("apply");go();shot("applied",[a],"detail");press("back")
    go(file='cape');press('commit',accept=True);shot('both',[a,b])
    press('disable:'+a);shot('protected',[a,b]);press('disable:'+b);shot('disabled',[a,b]);press('enable:'+b)
    press('detail:'+b);press('up');shot('order',[b,a]);press('detail:'+b);press('bind');press('detail:'+b);shot('bound',[b,a],'detail')
    go(actor=2);go();shot("other",[b,a],"detail");press("back")
    go(file='next');shot('upgrade',[b,a],'review');press('commit',accept=True);shot('updated',[b,a])
    go(request=dict(op='rollback'));shot('rollback',[b,a]);go(actor=3);go()
    go(request=dict(op='remove',id=b));shot('uninstall',[a]);go(request=dict(op='remove',id=a));shot('clean')
def create():
    import wave
    with wave.open(str(folder/'hello.wav'),'wb') as w:
        w.setparams((1,2,16000,0,'NONE',''))
        w.writeframes(bytes(8000))
    rows=[]
    for i,(kind,path) in enumerate([('accessory','Samples/Props/BerryRing.glb'),('garment','Samples/Clothing/Capelet.glb'),
            ('motion','Samples/Motions/Greeting.vrma'),('voice',None),('model','Assets/StreamingAssets/Orbit.vrm')]):
        if i in (2,4):go(actor=2 if i==2 else 3);go()
        press('new')
        if not i:shot('formats',rows,'new')
        filename=Path(path).name if path else 'hello.wav'
        if path:shutil.copyfile(path,folder/filename)
        go(file=filename,kind=kind)
        key='lab.'+kind
        go(fields=dict(id=key,author='MoeMate',license='Local only',source='Sample'))
        shot(kind,rows,'create')
        if not i:press('export');shot('denied',rows,'create')
        go(accept=True,export=True,archive=kind+'.moepack')
        shot(kind+'Review',rows,'review')
        press('commit',accept=True)
        rows.append(key)
        shot(kind+'List',rows)
        if not i:press("detail:"+key);press("apply");go();shot("wear",rows,"detail");press("back")
def continuity():
    # The stored actor has changed file hash since the original binding.
    key='demo.pose'
    entries[0]['characterId']='e'*64
    for name,src,v in [('pose','Greeting','1.0.0'),('upgrade','Curious','2.0.0')]:
        moepack.write_archive(dict(id=key,kind='motion',entry=src+'.vrma',version=v,author='MoeMate',source='Samples',
            license='Local test'),(Path('Samples/Motions')/(src+'.vrma')).read_bytes(),folder/(name+'.moepack'))
    go(file='pose');press('commit',accept=True)
    press('detail:'+key);press('bind');press('detail:'+key);shot('bound',[key],'detail')
    press('apply');go();press('back');press('disable:'+key);go();shot('disabled',[key])
    go(actor=2);go();press('enable:'+key);press('detail:'+key);shot('other',[key],'detail');press('back')
    go(actor=1);go();go(file='upgrade');press('commit',accept=True);go();shot('changed',[key])
    go(request=dict(op='rollback'));go();shot('restored',[key]);go(actor=3);go();shot('third',[key])
def voices():
    import wave
    for i in range(2):
        with wave.open(str(folder/f'{i}.wav'),'wb') as w:
            w.setparams((1,2,16000,0,'NONE',''))
            w.writeframes(bytes(8000+i*100))
    rules=[dict(trigger=k,file='0.wav') for k in moepack.EVENTS]+[dict(trigger='head',file='1.wav',layer=True)]
    (folder/'voices.json').write_text(json.dumps(dict(version=1,rules=rules)))
    key='lab.events'
    press('new');go(file='voices.json',kind='voice')
    go(fields=dict(id=key,author='MoeMate',license='Local test',source='Fixture'))
    shot('multi',[],'create')
    go(accept=True,export=True);shot('review',[],'review')
    press('commit',accept=True);press('detail:'+key);press('apply');go();shot('first',[key],'detail')
    press('back');press('disable:'+key);go();shot('off',[key])
    press('enable:'+key);go();shot('on',[key])
    for actor in [2,3]:
        go(actor=actor);go();press('detail:'+key);press('apply');go()
        shot('model'+str(actor),[key],'detail');press('back')
def collections():
    import workshop,zipfile
    with zipfile.ZipFile(folder/'legacy.me','w') as legacy:legacy.writestr('scene.prefab',b'')
    go(request=dict(op='legacy',path=str(folder/'legacy.me')));shot('legacy',[],'legacy');press('cancel')
    for name in ['publisher','wrong']:
        subprocess.run(['openssl','genrsa','-out',folder/(name+'.key'),'2048'],capture_output=True,check=True)
        subprocess.run(['openssl','rsa','-in',folder/(name+'.key'),'-pubout','-out',folder/(name+'.pem')],capture_output=True,check=True)
    source=folder/'publisher'
    for name,kind,key,src,deps in [('ring','accessory',a,'Props/BerryRing.glb',{}),('cape','garment',b,'Clothing/Capelet.glb',{a:'1.0.0'})]:
        path=folder/(name+'.moepack')
        moepack.write_archive(dict(id=key,kind=kind,entry='content.glb',version='1.0.0',author='测试',source='Samples',license='Local test',requires=deps),(Path('Samples')/src).read_bytes(),path)
        workshop.publish(source,path,folder/'publisher.key',folder/'publisher.pem')
    wrong=dict(op='bundle',index=str(source/'index.json'),trust=str(folder/'wrong.pem'))
    signed=dict(wrong,trust=str(folder/'publisher.pem'))
    go(request=wrong);shot('untrusted')
    go(request=dict(op='bundle',paths=[str(folder/'cape.moepack')]));shot('incomplete')
    go(request=dict(op='bundle',paths=[str(folder/'cape.moepack'),str(folder/'ring.moepack')]))
    shot('local',[],'bundle');press('installSet');shot('consent',[],'bundle')
    press('installSet',accept=True);shot('installed',[b,a])
    go(request=dict(op='rollback'));shot('reverted')
    go(actor=2);go();go(request=signed);shot('signed',[],'bundle')
    press('installSet',accept=True);shot('verified',[b,a])
    go(actor=3);go();go(request=signed);shot('current',[b,a],'bundle')
def run():
    if args.continuity:continuity()
    profile=folder/'desktop.json'
    profile.write_text(json.dumps(dict(version=2,selected=entries[0]['id'],library=entries,tutorialDone=True,language='zh-Hans',x=900,y=350)))
    if args.collections:collections()
    elif args.voices:voices()
    elif args.creator:create()
    elif not args.continuity:manage()
    (folder/'steps.plist').write_bytes(plistlib.dumps(steps))
    cmd=[args.app.resolve()/'Contents/MacOS/MoeMate','-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',d/'player.log','-instance',tag,'-desktopTrace','-motionCheck','garden','-packCheck','-renderRole']
    with (d/'native.log').open('w') as stream:
        subprocess.run(cmd,stdout=stream,stderr=subprocess.STDOUT,timeout=165,check=True)
    log=''.join(p.read_text(errors='replace') for p in d.glob('*.log'))
    assert not any(x in log for x in ('PackFailure','Exception:')),[l for l in log.splitlines() if 'PackFailure' in l or 'Exception:' in l][:8]
    assert 'ManagedCatalog list' in log
    if args.creator or args.voices:assert log.count('ManagedCatalog export')==(5 if args.creator else 1)
    assert all('Loaded '+e['id'][:10] in log for e in entries)
    shots=[s['shot'] for s in steps if 'shot' in s]
    for key in shots:
        for suffix in ('','-pet'):assert (folder/(key+suffix+'.png')).stat().st_size>500,key
    if args.collections:
        assert log.count('PackRejected')==2 and 'untrusted signature' in log and 'missing dependency' in log
        assert log.count('ManagedCatalog bundleCommit')==2
        catalog=json.loads((folder/'Packs/catalog.json').read_bytes())
        assert set(catalog['subscriptions'])=={a,b}
        assert all(s['key']==hashlib.sha256((folder/'publisher.pem').read_bytes()).hexdigest() for s in catalog['subscriptions'].values())
    elif args.continuity:
        assert 'PackRejected' not in log
        item=json.loads((folder/'Packs/catalog.json').read_text())['packs'][0]
        assert item['scene']=='e'*64 and item['version']=='1.0.0'
        model=json.loads(profile.read_text())['library'][0]
        assert model['characterId']=='e'*64 and len(model['motions']['items'])==1
        assert 'Motion bank entries=1 missing=1' in log and log.count('Motion bank entries=1 missing=0')>=3
    elif args.voices:
        assert 'PackRejected' not in log
        assert log.count('Voices loaded=2')>=4,log.count('Voices loaded=2')
        config=json.loads(profile.read_text())
        for model in config['library']:assert 'lab.events' in model['preferences']['voicePath']
        assert moepack.checked(folder/'created.moepack')[0]['entry']=='voices.mmv'
    elif args.creator:
        assert log.count('PackOK inspect')==log.count('PackOK install')==5 and 'PackRejected' not in log
        db=json.loads((folder/'Packs/catalog.json').read_text())
        assert [m['kind'] for m in db['packs']]==['accessory','garment','motion','voice','model']
        assert 'lab.accessory' in profile.read_text()
        for m in db['packs']:assert moepack.checked(folder/(m['kind']+'.moepack'))[0]['sha256']==m['sha256']
    else:
        assert log.count('PackRejected')==4 and 'package changed' in log and 'missing dependency' in log
        assert json.loads((folder/'Packs/catalog.json').read_text())['packs']==[]
        assert 'demo.ring' in profile.read_text()
    (d/'states.json').write_text(json.dumps(shots))
    print('PASS',tag[:3],len(shots),'screens, three models')
folder.mkdir(parents=True)
try:run()
finally:
    for f in folder.glob('*.png'):shutil.copy(f,d)
    shutil.rmtree(folder)
