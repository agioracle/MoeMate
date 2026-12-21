"""Exercise the public CLI using a disposable author folder and library."""
import hashlib,json,os,shutil,subprocess,sys,tempfile,wave,zipfile
from pathlib import Path
repo=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory() as tmp:
    os.chdir(tmp)
    shutil.copy(repo/'Tools/moepack.py','moepack.py')
    index=Path('library/catalog.json')
    def run(*args,fail=False):
        before=index.read_bytes() if index.exists() else None
        result=subprocess.run([sys.executable,'moepack.py','--root','library',*args],capture_output=True,text=True)
        assert bool(result.returncode)==fail,(args,result.stderr)
        if fail:assert before==(index.read_bytes() if index.exists() else None)
        return result.stdout
    def db():return json.loads(index.read_bytes())['packs']
    def build(kind,path,key,v='1.0.0',deps=None,bone=None):
        p=Path(path)
        if not Path(p.name).exists():shutil.copy(p,p.name)
        m=dict(id=key,version=v,kind=kind,entry=p.name,author='sample',license='Local only',source='MoeMate sample',requires=deps or {})
        if bone:m['bone']=bone
        Path('pack.json').write_text(json.dumps(m))
        target=key+'.moepack'
        run('build','pack.json',target,'--rights-confirmed')
        run('check',target);run('preview',target,key+'.svg')
        assert Path(key+'.svg').stat().st_size>200
        return target
    ring=repo/'Samples/Props/BerryRing.glb'
    cape=repo/'Samples/Clothing/Capelet.glb'
    a=build('accessory',ring,'demo.ring')
    b=build('garment',cape,'demo.cape',deps={'demo.ring':'1.0.0'})
    run('install',a,fail=True)
    run('install',b,'--grant','garment',fail=True)
    run('install',a,'--grant','accessory')
    run('install',a,'--grant','accessory',fail=True)
    run('install',b,'--grant','garment')
    run('disable','demo.ring',fail=True)
    run('remove','demo.ring',fail=True)
    run('bind','demo.ring','a'*64,fail=True)
    run('bind','demo.cape','a'*64)
    run('move','demo.cape','0')
    assert db()[0]['id']=='demo.cape'
    run('disable','demo.cape');run('enable','demo.cape')
    build('accessory',ring,'demo.ring','2.0.0',{'demo.cape':'1.0.0'})
    run('bind','demo.cape','all')
    run('update',a,'--grant','accessory',fail=True)
    build('accessory',ring,'demo.ring','2.0.0',bone='LeftHand')
    with zipfile.ZipFile(a) as src,zipfile.ZipFile('bad.moepack','w') as dst:
        for key in src.namelist():dst.writestr(key,b'bad' if key.endswith('glb') else src.read(key))
    run('update','bad.moepack','--grant','accessory',fail=True)
    run('update',a,'--grant','accessory')
    assert db()[1]['version']=='2.0.0' and db()[1]['bone']=='Head'
    run('rollback')
    assert db()[1]['version']=='1.0.0'
    run('remove','demo.cape');run('remove','demo.ring')
    assert db()==[]
    print('PASS transactions, capability, dependency, cycle, scene, ordering, upgrade and rollback')
    model=build('model',repo/'Assets/StreamingAssets/Orbit.vrm','demo.model')
    action=build('motion',repo/'Samples/Motions/Greeting.vrma','demo.motion')
    with wave.open('hello.wav','wb') as w:
        w.setparams((1,2,16000,0,'NONE','NONE'));w.writeframes(bytes(16000))
    voice=build('voice','hello.wav','demo.voice')
    for name,kind in [(model,'model'),(action,'motion'),(voice,'voice')]:run('install',name,'--grant',kind)
    old=db()
    for m in old:del m['enabled'],m['scene']
    index.write_text(json.dumps(dict(schema=0,packs=old)))
    run('migrate')
    assert len(db())==3 and not any(x['enabled'] for x in db())
    print('PASS empty folder build and install for five data types, thumbnails, migration')
    with zipfile.ZipFile('unsupported.zip','w') as z:
        z.writestr('manifest.json','{"buildTarget":"StandaloneOSX"}');z.writestr('example.cs','')
    info=json.loads(run('probe','unsupported.zip'))
    assert info['container']=='archive' and info['executable'] and not info['importable']
    for path,data,kind in [('demo.unity3d',b'UnityFS\0','bundle'),('demo.prefab',b'%YAML 1.1\n%TAG !u!','project'),('demo.dlc',b'other','unknown')]:
        Path(path).write_bytes(data)
        info=json.loads(run('probe',path))
        assert info['container']==kind and not info['importable'] and Path(path).read_bytes()==data
        run('install',path,'--grant','model',fail=True)
    print('PASS four read-only classifications and unsupported archive rejection')
