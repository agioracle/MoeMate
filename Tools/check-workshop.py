"""Exercise signed folder source operations with disposable keys and self-made GLB content."""
import copy,json,shutil,subprocess,sys,tempfile
from pathlib import Path
import moepack
from signed_data import sign,verify
from workshop import DOMAIN

repo=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory() as td:
    tmp=Path(td)
    source=tmp/'source'
    root=tmp/'client'
    def run(*cmd,fail=False):
        result=subprocess.run(cmd,cwd=tmp,capture_output=True,text=True)
        assert (result.returncode!=0)==fail,(cmd,result.stderr)
        return result.stdout
    for name in ('creator','foreign'):
        run('openssl','genrsa','-out',name+'.key','2048')
        run('openssl','rsa','-in',name+'.key','-pubout','-out',name+'.pem')
    def client(*args,fail=False,key='creator.pem'):
        return run(sys.executable,repo/'Tools/workshop.py','--root',root,'--source',source,'--trust',key,*args,fail=fail)
    def pack(*args):
        return run(sys.executable,repo/'Tools/moepack.py','--root',root,*args)
    def state():return json.loads((root/'catalog.json').read_bytes())
    def publish(v):
        m=json.loads((repo/'Samples/Props/pack.json').read_bytes())
        shutil.copy(repo/'Samples/Props/BerryRing.glb',tmp/m['entry'])
        m['version']=v
        (tmp/'pack.json').write_text(json.dumps(m))
        pack('build','pack.json','demo.moepack','--rights-confirmed')
        client('upload','demo.moepack','--sign','creator.key','--rights-confirmed')
    publish('1.0.0')
    assert 'demo.ring' in client('search','RING') and not client('search','missing')
    client('search',key='foreign.pem',fail=True)
    client('upload','demo.moepack','--sign','foreign.key','--rights-confirmed',fail=True)
    client('subscribe','demo.ring','--grant','model',fail=True)
    client('subscribe','demo.ring','--grant','accessory')
    first=state()
    client('subscribe','demo.ring','--grant','accessory',fail=True)
    publish('1.1.0')
    index=source/'index.json'
    saved=index.read_bytes()
    doc=verify(index,tmp/'creator.pem',DOMAIN)
    entry=doc['items']['demo.ring']
    blob=source/(entry['hash']+'.moepack')
    raw=blob.read_bytes()
    blob.write_bytes(raw[:-1])
    client('update','demo.ring','--grant','accessory',fail=True)
    blob.write_bytes(raw)
    entry['access']='store'
    sign(index,doc,tmp/'creator.key')
    client('update','demo.ring','--grant','accessory',fail=True)
    assert not client('search') and first==state()
    index.write_bytes(saved)
    client('update','demo.ring','--grant','accessory')
    assert state()['packs'][0]['version']=='1.1.0'
    pack('rollback')
    assert state()==first
    pack('remove','demo.ring')
    assert not state()['subscriptions'] and not state()['packs']
    print('PASS signed local upload, search, subscription, upgrade, rollback and unsubscribe')
    print('PASS wrong key, wrong grant, duplicate, corrupt payload and denied store entitlement')
