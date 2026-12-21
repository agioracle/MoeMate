"""Validate local studio request boundaries with independent clients."""
from pathlib import Path
import json,tempfile,shutil
from moepack import studio
with tempfile.TemporaryDirectory() as temp:
    root=Path(temp)
    src=root/'试用.glb'
    shutil.copy(Path(__file__).resolve().parents[1]/'Samples/Props/BerryRing.glb',src)
    def run(op,**kwargs):return studio(dict(root=temp,op=op,**kwargs))
    def reject(op,**kwargs):
        try:run(op,**kwargs)
        except ValueError:return
        raise AssertionError(op)
    target=root/'ring.moepack'
    config=dict(path=str(src),kind='accessory')
    facts=run('inspect',**config)
    out=dict(config,output=str(target),id='lab.ring',source='Samples',author='Lab',license='Local',version='1.0.0',expected=facts['sha256'])
    reject('export',**out)
    reject('export',**dict(out,expected='0'*64,rights=True))
    assert not target.exists()
    run('export',rights=True,**out)
    client=run('list')
    manifest=run('review',path=str(target))['manifest']
    approval=dict(path=str(target),manifest=manifest,revision=client['revision'],grant='accessory')
    reject('install',**dict(approval,grant='voice'))
    reject('install',**dict(approval,manifest=dict(manifest,version='2.0.0')))
    db=run('install',**approval)
    reject('remove',id='lab.ring',revision=client['revision'])
    assert run('list')==db
    index=root/'catalog.json'
    row=db['packs'][0]
    for k in ('scene','enabled'):del row[k]
    index.write_text(json.dumps(dict(schema=0,packs=[row])))
    old=run('list')
    assert not old['schema'] and not old['packs']
    row=run('migrate',revision=old['revision'])['packs'][0]
    assert not row['enabled'] and row['scene']=='all'
    print('PASS rights, hash, grant, manifest, concurrent revision, schema migration')
