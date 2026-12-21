"""Check embedded package boundaries without opening a Unity project."""
from pathlib import Path
import json

root=Path(__file__).resolve().parents[1]/'Packages'
load=lambda p:json.loads(p.read_text())
packages={p.name:load(p/'package.json') for p in root.glob('com.moemate.*') if p.is_dir()}
assemblies={}
owners={}
for name,meta in packages.items():
    assert meta['name']==name
    for path in (root/name).rglob('*.asmdef'):
        assembly=load(path)
        key=assembly['name']
        assert key not in assemblies,key
        assemblies[key]=assembly
        owners[key]=name
visited=set()
def visit(name,chain):
    assert name not in chain,chain+[name]
    if name in visited:return
    for dep,version in packages[name].get('dependencies',{}).items():
        if dep.startswith('com.moemate.'):
            assert packages[dep]['version']==version,(name,dep)
            visit(dep,chain+[name])
    visited.add(name)
for name in packages:visit(name,[])
for key,asm in assemblies.items():
    name=owners[key]
    for ref in asm.get('references',[]):
        if ref.startswith('MoeMate.'):
            assert owners[ref]==name or owners[ref] in packages[name].get('dependencies',{}),(key,ref)
    if key in ('MoeMate.Core','MoeMate.Application','MoeMate.Storage','MoeMate.Flat','MoeMate.Model3'):
        assert asm.get('noEngineReferences'),key
assert {'MoeMate.Core','MoeMate.Application','MoeMate.Storage','MoeMate.Flat','MoeMate.Model3','MoeMate.Vrm','MoeMate.UnityHost'}<=assemblies.keys()
print('PASS',len(packages),'embedded packages,',len(assemblies),'runtime assemblies')
