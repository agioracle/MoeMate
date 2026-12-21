#!/usr/bin/env python3
"""Prepare pinned macOS Letta dependencies and embed signed architecture-specific runtimes."""
import argparse,hashlib,json,os,platform,shutil,stat,subprocess,tarfile,tempfile
from pathlib import Path

LETTA='0.34.110'
NODE='22.23.4'
GIT='2.56.1'
DUGITE='v2.56.1-1'
GIT_COMMIT='03b41523c576f26ad34085378717a0c1b287470f'
GIT_ASSETS={
    'arm64':('dugite-native-v2.56.1-43cd244-macOS-arm64.tar.gz','50d3cc0c2370304a137f52083912607b458fd05b2e1fed323379a8d264b5582a'),
    'x64':('dugite-native-v2.56.1-43cd244-macOS-x64.tar.gz','4522e2bdcc52c8f205f5fe561d337a24fa0a16d190ac47eb85fcc09a5fdb9da4')}
SOURCES={
    'git-'+GIT_COMMIT+'.tar.gz':('https://codeload.github.com/git/git/tar.gz/'+GIT_COMMIT,'234c011d07f7a7c8420ad3a1b692e71ec5b5a62a4626b07bc8d20a332eb3b1a8'),
    'dugite-native-'+DUGITE+'.tar.gz':('https://codeload.github.com/desktop/dugite-native/tar.gz/refs/tags/'+DUGITE,'79f832c65ea2ff147789aa76eaba1093862b2f340879a417e3222b36e771e6ab')}
def digest(path):
    h=hashlib.sha256()
    with path.open('rb') as source:
        for block in iter(lambda:source.read(1024*1024),b''):h.update(block)
    return h.hexdigest()
def download(url,path,checksum):
    if path.exists() and digest(path)==checksum:return
    path.parent.mkdir(parents=True,exist_ok=True);part=path.with_suffix(path.suffix+'.part')
    subprocess.run(['curl','--fail','--location','--silent','--show-error','--retry','2',url,'--output',str(part)],check=True)
    if digest(part)!=checksum:raise ValueError('Download checksum mismatch: '+path.name)
    os.replace(part,path)
def prepare_git(cache,destination,arch):
    root=destination/'git';marker=root/'runtime.json'
    metadata=dict(version=GIT,release=DUGITE,arch=arch,components=['git-core','scalar'])
    complete=marker.exists() and json.loads(marker.read_text())==metadata and (root/'COPYING').is_file() and (root/'DUGITE-LICENSE.md').is_file()
    if complete and all((cache/'Sources'/name).is_file() and digest(cache/'Sources'/name)==sha for name,(_,sha) in SOURCES.items()):return
    filename,checksum=GIT_ASSETS[arch];archive=cache/'.downloads'/filename
    download('https://github.com/desktop/dugite-native/releases/download/'+DUGITE+'/'+filename,archive,checksum)
    with tempfile.TemporaryDirectory(dir=cache) as folder:
        stage=Path(folder)
        with tarfile.open(archive) as source:
            for member in source.getmembers():
                target=(stage/member.name).resolve()
                if not target.is_relative_to(stage) or not (member.isfile() or member.isdir() or member.issym() or member.islnk()):raise ValueError('Unsafe Git archive member')
                if member.issym() or member.islnk():
                    linked=((target.parent if member.issym() else stage)/member.linkname).resolve()
                    if Path(member.linkname).is_absolute() or not linked.is_relative_to(stage):raise ValueError('Unsafe Git archive link')
            source.extractall(stage)
        # Only the Git core distribution is needed. Optional LFS and GCM are separate products.
        helpers=stage/'libexec/git-core'
        for entry in helpers.iterdir():
            keep=(entry.name=='git' or entry.name.startswith('git-') or entry.name=='mergetools') and entry.name!='git-lfs' and not entry.name.startswith('git-credential-manager')
            if not keep:
                if entry.is_dir() and not entry.is_symlink():shutil.rmtree(entry)
                else:entry.unlink()
        run('lipo','-verify_arch','arm64' if arch=='arm64' else 'x86_64',stage/'bin/git')
        for link in stage.rglob('*'):
            if link.is_symlink() and (Path(os.readlink(link)).is_absolute() or not link.resolve().is_relative_to(stage)):raise ValueError('Nonportable Git link')
        if root.exists():shutil.rmtree(root)
        shutil.copytree(stage,root,symlinks=True)
    source_dir=cache/'Sources';source_dir.mkdir(exist_ok=True)
    for name,(url,sha) in SOURCES.items():download(url,source_dir/name,sha)
    with tarfile.open(source_dir/('git-'+GIT_COMMIT+'.tar.gz')) as source:
        (root/'COPYING').write_bytes(source.extractfile('git-'+GIT_COMMIT+'/COPYING').read())
    with tarfile.open(source_dir/('dugite-native-'+DUGITE+'.tar.gz')) as source:
        license_file=next(m for m in source.getmembers() if m.name.endswith('/LICENSE.md'))
        (root/'DUGITE-LICENSE.md').write_bytes(source.extractfile(license_file).read())
    (source_dir/'README.txt').write_text('Git '+GIT+' and Dugite '+DUGITE+' corresponding source and build scripts are provided in these archives. Extract the Git archive into the git submodule directory of the Dugite source tree to reproduce the core build. Sources and license remain GPL-2.0. MoeMate uses the binaries as separate child processes. Optional Git LFS and Git Credential Manager are outside this core distribution.\n')
    marker.write_text(json.dumps(metadata,indent=2))
MACHO={b'\xcf\xfa\xed\xfe',b'\xce\xfa\xed\xfe',b'\xfe\xed\xfa\xcf',b'\xfe\xed\xfa\xce',b'\xca\xfe\xba\xbe',b'\xbe\xba\xfe\xca'}
def native(path):
    with path.open('rb') as f:return f.read(4) in MACHO

def run(*args,**kwargs):
    subprocess.run([str(a) for a in args],check=True,**kwargs)

def prepare(cache):
    cache.mkdir(parents=True,exist_ok=True)
    for arch,package in [('arm64','node-bin-darwin-arm64'),('x64','node-darwin-x64')]:
        destination=cache/('darwin-'+arch)
        marker=destination/'runtime.json'
        if marker.exists() and all(json.loads(marker.read_text()).get(k)==v for k,v in dict(letta=LETTA,node=NODE,arch=arch).items()):
            prepare_git(cache,destination,arch);continue
        with tempfile.TemporaryDirectory(dir=cache) as temp:
            stage=Path(temp)
            run('npm','install',*(['--force'] if arch!=('arm64' if platform.machine()=='arm64' else 'x64') else []),'--no-audit','--no-fund','--ignore-scripts','--os=darwin','--cpu='+arch,'--prefix',stage,
                '@letta-ai/letta-code@'+LETTA,package+'@'+NODE)
            modules=stage/'node_modules';wrapper=modules/'node';(wrapper/'bin').mkdir(parents=True)
            node_package=modules/package
            shutil.copy2(node_package/'bin/node',wrapper/'bin/node')
            run('lipo','-verify_arch','arm64' if arch=='arm64' else 'x86_64',wrapper/'bin/node')
            for p in node_package.iterdir():
                if p.is_file() and ('LICENSE' in p.name.upper() or 'NOTICE' in p.name.upper()):shutil.copy2(p,wrapper/p.name)
            (wrapper/'package.json').write_text(json.dumps(dict(name='node',version=NODE,license='MIT')))
            cli=modules/'@letta-ai/letta-code'
            # Apply the upstream pure-JavaScript vendor patches without executing foreign binaries.
            run('node',cli/'scripts/postinstall-patches.js',cwd=cli)
            for helper in cli.glob('node_modules/node-pty/prebuilds/darwin-*/spawn-helper'):helper.chmod(helper.stat().st_mode|0o111)
            for p in [node_package,modules/'.bin']:
                if p.exists():shutil.rmtree(p)
            if destination.exists():shutil.rmtree(destination)
            # Dereference npm links so the app is self-contained and compatible with release tree auditing.
            shutil.copytree(stage,destination,symlinks=False,ignore=shutil.ignore_patterns('.package-lock.json'))
            marker.write_text(json.dumps(dict(letta=LETTA,node=NODE,arch=arch),indent=2))
            prepare_git(cache,destination,arch)
    (cache/'manifest.json').write_text(json.dumps(dict(format=2,letta=LETTA,node=NODE,git=GIT,platforms=['darwin-arm64','darwin-x64']),indent=2))

def embed(cache,app):
    metadata=json.loads((cache/'manifest.json').read_text())
    if metadata!=dict(format=2,letta=LETTA,node=NODE,git=GIT,platforms=['darwin-arm64','darwin-x64']):raise ValueError('Unexpected runtime cache')
    output=app/'Contents/Resources/LettaRuntime'
    if output.exists():shutil.rmtree(output)
    shutil.copytree(cache,output,symlinks=True,ignore=shutil.ignore_patterns('.downloads'))
    packages=[]
    for p in output.rglob('package.json'):
        try:
            value=json.loads(p.read_text())
            if value.get('name') and value.get('version'):packages.append(dict(name=value['name'],version=value['version'],license=value.get('license','See package license'),path=str(p.parent.relative_to(output))))
        except (ValueError,UnicodeDecodeError):continue
    (output/'THIRD-PARTY-PACKAGES.json').write_text(json.dumps(packages,indent=2))
    (output/'NOTICE.txt').write_text('MoeMate bundles Letta Code '+LETTA+' (Apache-2.0), Node.js '+NODE+' (MIT), Git '+GIT+' (GPL-2.0), and their dependencies. Original licenses and notices are preserved beside each package. See THIRD-PARTY-PACKAGES.json.\n')
    for p in sorted(output.rglob('*')):
        if p.is_symlink() or not p.is_file():continue
        if native(p):
            p.chmod(p.stat().st_mode|stat.S_IXUSR)
            run('codesign','--force','--sign','-',p,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
        elif 'git' not in p.relative_to(output).parts:
            p.chmod(p.stat().st_mode&~0o111)
    run('codesign','--force','--sign','-',app)
    print('Embedded Letta '+LETTA+' with Node '+NODE+' and Git '+GIT+' for arm64 and x64')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('action',choices=['prepare','embed']);parser.add_argument('--cache',type=Path,default=Path('Builds/LettaRuntime'));parser.add_argument('--app',type=Path)
    args=parser.parse_args();cache=args.cache.resolve()
    if args.action=='prepare':prepare(cache)
    else:
        if not args.app:parser.error('--app is required')
        embed(cache,args.app.resolve())
