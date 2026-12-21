"""Check distributable files, documented links and approved resource provenance."""
from pathlib import Path
import hashlib,json,re
from urllib.parse import unquote

root=Path(__file__).resolve().parents[1]
excluded={'.git','Library','Temp','Logs','UserSettings','Builds','Evidence','__pycache__'}
personal=root/'Assets/StreamingAssets/LocalDefault'
files=[p for p in root.rglob('*') if p.is_file() and not p.is_relative_to(personal) and p!=personal.with_suffix('.meta') and not any(x in excluded for x in p.relative_to(root).parts) and p.name!='.DS_Store']
errors=[]
for p in files:
    relative=p.relative_to(root)
    if p.is_symlink():errors.append(f'Symbolic link in distribution: {relative}')
    if p.stat().st_size>50*1024*1024:errors.append(f'Unexpected large file: {relative}')
    if p.suffix in {'.key','.pem','.p12','.pfx','.log','.pyc'}:errors.append(f'Private or generated file: {relative}')
    if p.suffix in {'.cs','.py','.m','.h','.sh','.md','.json','.txt','.asset','.unity'}:
        data=p.read_bytes()
        if b'/Users'+b'/' in data:errors.append(f'Personal path: {relative}')
        if b'-----BEGIN '+b'PRIVATE KEY-----' in data:errors.append(f'Private key: {relative}')
    if p.suffix=='.md':
        for target in re.findall(r'\]\(([^)]+)\)',p.read_text()):
            target=unquote(target.strip('<>').split('#',1)[0])
            if not target or re.match(r'^[a-zA-Z]+:',target):continue
            if not (p.parent/target).exists():errors.append(f'Broken documentation link: {relative}: {target}')
inventory=json.loads((root/'Docs/ResourceInventory.json').read_text())
approved={entry['path']:entry for entry in inventory['resources']}
for p in files:
    if p.suffix.lower() not in {'.vrm','.vrma','.glb','.moe2d','.png','.tgz','.ttf','.otf','.bytes'}:continue
    relative=p.relative_to(root).as_posix();entry=approved.get(relative)
    if not entry:errors.append(f'Resource has no origin record: {relative}');continue
    if hashlib.sha256(p.read_bytes()).hexdigest()!=entry['sha256']:errors.append(f'Resource changed: {relative}')
    if entry['origin'] not in {'original','upstream-package'}:errors.append(f'Unknown origin: {relative}')
for name in approved:
    if not (root/name).is_file():errors.append(f'Obsolete origin record: {name}')
if errors:raise SystemExit('\n'.join(errors))
print(f'PASS {len(files)} distributable files, local documentation links and {len(approved)} approved resources')
