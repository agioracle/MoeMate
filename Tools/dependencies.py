"""Reproduce the local UPM archives from pinned OpenUPM distributions."""
import gzip, hashlib, io, pathlib, subprocess, tarfile
root = pathlib.Path(__file__).resolve().parents[1]
for name,digest in [('gltf','0f59d56efebddae2c7c8498e80805a4e4b3974847986fbb70f6a7c272e5e85ce'),('vrm','15343a2eac9ae31da7aa5c5e2254d47f25ddedbcb2e4a5723d3ad92c5730506e')]:
    pkg = 'com.vrmc.'+name
    filename = pkg+'-0.128.3.tgz'
    data = subprocess.check_output(['curl','-fsSL','--retry','3',f'https://package.openupm.com/{pkg}/-/{filename}'])
    if hashlib.sha256(data).hexdigest()!=digest: raise ValueError(filename)
    with tarfile.open(fileobj=io.BytesIO(data)) as src, gzip.GzipFile(str(root/'ThirdParty'/filename),'wb',mtime=0) as gz, tarfile.open(fileobj=gz,mode='w') as dst:
        for member in src:
            if member.name.startswith('package/Runtime/Scenes/LookDev'): continue
            if member.name.split('/')[1:2] in (['Samples~'],['Tests'],['Tests.meta'],['doc'],['doc.meta']): continue
            if member.isfile(): dst.addfile(member,src.extractfile(member))
