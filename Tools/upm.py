"""Build local UPM tarballs, verify internal references, origins and acyclic package dependencies."""
from pathlib import Path
import argparse,gzip,hashlib,io,json,os,tarfile
os.chdir(Path(__file__).resolve().parents[1])
cli=argparse.ArgumentParser(description=__doc__);cli.add_argument('--output',type=Path,default=Path('Builds/UPM'));out=cli.parse_args().output
out.mkdir(exist_ok=True,parents=True)
approved={r["path"]:r["sha256"] for r in json.loads(Path("Docs/ResourceInventory.json").read_text())["resources"]}
packages={}
assembly={}
for path in sorted(Path('Packages').glob('com.moemate.*')):
    info=json.loads((path/'package.json').read_bytes())
    assert info['name']==path.name
    definitions=[json.loads(f.read_bytes()) for f in path.rglob('*.asmdef')]
    assert definitions,path
    for asm in definitions:
        assert asm['name'] not in assembly
        assembly[asm['name']]=path.name
    packages[path.name]=info,definitions
def visit(name,stack):
    assert name not in stack,stack
    info,definitions=packages[name]
    for asm in definitions:
        for ref in asm.get('references',[]):
            if ref.startswith('MoeMate.'):assert assembly[ref]==name or assembly[ref] in info['dependencies'],ref
    for key,ver in info['dependencies'].items():
        if key.startswith('com.moemate.'):
            assert packages[key][0]['version']==ver
            visit(key,stack+[name])
checks=[]
for name,(info,asm) in packages.items():
    visit(name,[])
    root=Path('Packages')/name
    assert (root/'LICENSE.md').read_bytes()==Path('LICENSE').read_bytes(),'Missing or inconsistent code license: '+name
    assert (root/'LICENSE.md.meta').is_file(),name
    files=[f for f in sorted(root.rglob('*')) if f.is_file() and f.name!='.DS_Store']
    target=out/(name+'-'+info['version']+'.tgz')
    with target.open('wb') as rawFile,gzip.GzipFile(filename='',mode='wb',fileobj=rawFile,mtime=0) as compressed,tarfile.open(fileobj=compressed,mode='w') as z:
        for f in files:
            assert not f.is_symlink() and f.suffix in ('.json','.cs','.asmdef','.meta','.md','.shader','.bytes'),f
            if f.suffix in ('.cs','.asmdef','.shader','.bytes'):assert Path(str(f)+'.meta').exists(),f
            raw=f.read_bytes()
            if f.suffix==".bytes":assert approved.get(f.as_posix())==hashlib.sha256(raw).hexdigest(),f
            member=tarfile.TarInfo('package/'+f.relative_to(root).as_posix())
            member.size=len(raw)
            z.addfile(member,io.BytesIO(raw))
    with tarfile.open(target) as z:
        for f in files:assert z.extractfile('package/'+f.relative_to(root).as_posix()).read()==f.read_bytes()
    checks.append(hashlib.sha256(target.read_bytes()).hexdigest()+'  '+target.name)
(out/'SHA256SUMS').write_text('\n'.join(checks)+'\n')
print('PASS',len(checks),'UPM packages, graph and round trip')
