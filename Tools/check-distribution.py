"""Portable release preparation: package round trips and reproducible author SDK exports."""
import hashlib,json,subprocess,sys,tarfile,tempfile,zipfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory(prefix='moemate-distribution-') as tmp:
 out=Path(tmp)
 def call(tool,*args):subprocess.run([sys.executable,root/'Tools'/tool,*map(str,args)],check=True,cwd=root)
 call('check-modules.py')
 for n in range(2):
  call('upm.py','--output',out/str(n))
  call('creator-sdk.py','--output',out/('creator-'+str(n)+'.zip'))
 packages=sorted((out/'0').glob('*.tgz'));assert len(packages)==8
 for package in packages:
  assert package.read_bytes()==(out/'1'/package.name).read_bytes(),package.name
  with tarfile.open(package) as archive:
   names=archive.getnames();assert len(names)==len(set(names)) and 'package/LICENSE.md' in names
   assert all(name.startswith('package/') and '..' not in Path(name).parts for name in names)
   assert all(member.isfile() for member in archive.getmembers())
   info=json.load(archive.extractfile('package/package.json'));assert info['license']=='MIT'
   if info['name']=='com.moemate.vrm':
    motion='package/Runtime/Resources/MoeMate/WindowLean.bytes'
    assert motion in names and motion+'.meta' in names
    assert archive.extractfile(motion).read()==(root/'Samples/Motions/WindowLean.vrma').read_bytes()
 for name in ['creator-0.zip','creator-1.zip']:
  with zipfile.ZipFile(out/name) as z:
   assert not z.testzip() and 'LICENSE' in z.namelist() and 'README.md' in z.namelist()
 assert (out/'creator-0.zip').read_bytes()==(out/'creator-1.zip').read_bytes()
 print('PASS 8 reproducible licensed UPM archives and deterministic Creator SDK; extracted quick start twice')
