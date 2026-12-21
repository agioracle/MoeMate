"""Produce a local source preview and resolved dependency inventory. No publisher credentials."""
import argparse,hashlib,json,os,sys,zipfile
from pathlib import Path
os.chdir(Path(__file__).resolve().parents[1])
cli=argparse.ArgumentParser(description=__doc__);cli.add_argument('--output',type=Path,default=Path('Builds/Preview'))
out=cli.parse_args().output
out.mkdir(exist_ok=True,parents=True)
archive=out/'MoeMate-source.zip'
def digest(raw):return hashlib.sha256(raw).hexdigest()
entries={}
approved_models={row['path']:row['sha256'] for row in json.loads(Path('Docs/ResourceInventory.json').read_text())['resources'] if row['origin']=='original' and row['path'].endswith('.vrm')}
for name in ('.github','Assets','Docs','Native','Packages','ProjectSettings','Samples','ThirdParty','Tools','README.md','README.zh-CN.md','CONTRIBUTING.md','SECURITY.md','LICENSE','.gitignore','.gitattributes'):
    root=Path(name)
    for file in (root.rglob('*') if root.is_dir() else [root]):
        if not file.is_file() or file.name=='.DS_Store' or '__pycache__' in file.parts:continue
        if 'MoeDesktop.bundle' in file.parts:continue
        if file.is_symlink() or file.suffix in ('.key','.pem','.p12','.log','.dylib','.exe','.pyc','.dll','.moepack'):
            raise SystemExit(f'Unexpected file: {file}')
        data=file.read_bytes()
        if file.suffix=='.vrm' and approved_models.get(file.as_posix())!=digest(data):raise SystemExit('Unapproved model: '+str(file))
        if b'/Users'+b'/' in data or b'-----BEGIN '+b'PRIVATE KEY-----' in data:raise SystemExit(f'Private data: {file}')
        entries[str(file)]=data
inventory=[]
for name,d in json.loads(entries['Packages/packages-lock.json'])['dependencies'].items():
    row={k:d[k] for k in ('source','version','dependencies')}
    row.update(name=name,notices=[])
    if row['source']=='local-tarball':
        archiveName='ThirdParty/'+Path(d['version']).name
        row['sha256']=digest(entries[archiveName])
        row['notices']=['ThirdParty/UniGLTF-LICENSE.md' if name.endswith('gltf') else 'ThirdParty/UniVRM-LICENSE.txt']
    elif row['source']=='registry':
        cache=next(p for p in Path(os.environ.get("MOEMATE_PACKAGE_CACHE","Library/PackageCache")).glob(name+'@*') if json.loads((p/'package.json').read_bytes())['version']==d['version'])
        for f in cache.iterdir():
            if f.name.lower() in ('license.md','license.txt','third party notices.md','third party notices.txt'):
                dest='Notices/'+name+'/'+f.name
                entries[dest]=f.read_bytes()
                row['notices'].append(dest)
        if not row['notices']:raise SystemExit('Missing license: '+name)
    elif row['source']=='embedded' and name.startswith('com.moemate.'):
        meta=json.loads(entries['Packages/'+name+'/package.json'])
        assert meta['name']==name
        row['version']=meta['version']
        row['sha256']=digest(b''.join(k.encode()+b'\0'+digest(v).encode() for k,v in sorted(entries.items()) if k.startswith('Packages/'+name+'/')))
    elif row['source']!='builtin' :raise SystemExit('Unknown origin: '+name)
    inventory.append(row)
entries['Notices/dependencies.json']=json.dumps(inventory,indent=2,sort_keys=True).encode()
entries['SHA256SUMS']=''.join(f'{digest(data)}  {key}\n' for key,data in sorted(entries.items())).encode()
with zipfile.ZipFile(archive,'w') as z:
    for key,data in sorted(entries.items()):
        info=zipfile.ZipInfo('MoeMate/'+key)
        info.external_attr=(0o100755 if key.endswith('.sh') else 0o100644)<<16
        z.writestr(info,data,zipfile.ZIP_DEFLATED)
(out/'dependencies.json').write_bytes(entries['Notices/dependencies.json'])
(out/'SHA256SUMS').write_text(digest(archive.read_bytes())+'  '+archive.name+'\n')
print(archive,len(entries),'files',len(inventory),'UPM dependencies')
