#!/usr/bin/env python3
"""Offline macOS preview updates. Only activate bundles verified using an independently pinned key."""
import argparse,ctypes,fcntl,hashlib,json,os,plistlib,shutil,stat,subprocess,sys,tempfile,uuid
from pathlib import Path
from moepack import require,atomic,parse
from signed_data import sign,verify,fingerprint

DOMAIN='org.moemate.update.v1'
APP='MoeMate.app'
ID='org.moemate.desktop'
def run(*args,**kwargs):
    return subprocess.run(args,check=True,text=True,capture_output=True,**kwargs).stdout

def internal_git_link(app,path):
    if not path.is_symlink() or Path(os.readlink(path)).is_absolute():return False
    relative=path.relative_to(app)
    prefix=('Contents','Resources','LettaRuntime')
    if relative.parts[:3]!=prefix or len(relative.parts)<6 or relative.parts[3] not in {'darwin-arm64','darwin-x64'} or relative.parts[4]!='git':return False
    git=app.joinpath(*relative.parts[:5])
    return not git.is_symlink() and path.resolve(strict=True).is_relative_to(git.resolve(strict=True))

def tree(path):
    require(path.is_dir() and not path.is_symlink(),'invalid app root')
    h=hashlib.sha256()
    for p in sorted(path.rglob('*')):
        if p.is_symlink():
            require(internal_git_link(path,p),'external or unsupported link')
            h.update(json.dumps([str(p.relative_to(path)),'link',os.readlink(p)]).encode());continue
        if p.is_dir():continue
        require(p.is_file(),'non-file in app')
        h.update(json.dumps([str(p.relative_to(path)),p.stat().st_mode&0o111,fingerprint(p)]).encode())
    return h.hexdigest()

def audit(app):
    info=plistlib.loads((app/'Contents/Info.plist').read_bytes())
    require(info['CFBundleIdentifier']==ID and info['CFBundleExecutable']=='MoeMate','unexpected product')
    require(not (app/'Contents/_MASReceipt').exists(),'install store updates from the store')
    run('codesign','--verify','--strict','--deep',app)
    arches={}
    runtime=app/'Contents/Resources/LettaRuntime'
    if runtime.exists():
        manifest=json.loads((runtime/'manifest.json').read_text())
        require(manifest.get('format') in {1,2} and set(manifest.get('platforms',[]))=={'darwin-arm64','darwin-x64'},'incomplete bundled Agent runtime')
        for platform in manifest['platforms']:
            node=runtime/platform/'node_modules/node/bin/node'
            cli=runtime/platform/'node_modules/@letta-ai/letta-code'
            if manifest.get('format')==2:
                git=runtime/platform/'git/bin/git'
                require(git.is_file(),'missing bundled Git')
                require(json.loads((git.parent.parent/'runtime.json').read_text())['version']==manifest['git'],'wrong bundled Git version')
            require(node.is_file() and (cli/'letta.js').is_file(),'missing bundled Agent executable')
            require(json.loads((cli/'package.json').read_text())['version']==manifest['letta'],'wrong bundled Letta version')
            require(json.loads((node.parent.parent/'package.json').read_text())['version']==manifest['node'],'wrong bundled Node version')
    for binary in sorted((app/'Contents').rglob('*')):
        if binary.is_symlink():
            require(internal_git_link(app,binary),'external or unsupported link');continue
        if binary.is_file() and (binary.stat().st_mode&0o111 or binary.suffix=='.dylib'):
            with binary.open('rb') as source:magic=source.read(4)
            native=magic in {b'\xcf\xfa\xed\xfe',b'\xce\xfa\xed\xfe',b'\xfe\xed\xfa\xcf',b'\xfe\xed\xfa\xce',b'\xca\xfe\xba\xbe',b'\xbe\xba\xfe\xca'}
            if runtime.exists() and binary.is_relative_to(runtime):
                if not native:continue
                values=run('lipo','-archs',binary).split()
                # Npm packages include per-architecture optional helpers and prebuilds.
                # Each runtime's Node executable must match its declared architecture.
                relative=binary.relative_to(runtime)
                if relative.as_posix().endswith(('/node_modules/node/bin/node','/git/bin/git')):
                    expected='arm64' if relative.parts[0]=='darwin-arm64' else 'x86_64'
                    require(expected in values,'wrong bundled runtime architecture')
                run('codesign','--verify','--strict',binary)
                continue
            values=run('lipo','-archs',binary).split()
            require({'arm64','x86_64'}<=set(values),'missing architecture: '+binary.name)
            arches[binary.name]=values
    require({'MoeMate','MoeDesktop','UnityPlayer.dylib'}<=arches.keys(),'missing native component')
    return dict(version=info['CFBundleShortVersionString'],minimum=info['LSMinimumSystemVersion'],
                audio=info['NSAudioCaptureUsageDescription'],architectures=arches)

def pack(app,output,revision,key):
    require(revision>0 and not output.exists(),'new folder and positive revision required')
    output.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        staging=Path(tmp)/'candidate'
        bundle=staging/APP
        tree(app)
        shutil.copytree(app,bundle,symlinks=True)
        document=dict(domain=DOMAIN,channel='direct-preview',product=ID,revision=revision,
                      digest=tree(bundle),metadata=audit(bundle))
        sign(staging/'update.json',document,key)
        os.rename(staging,output)
        return document

def validate(candidate,trust):
    require(not candidate.is_symlink() and {x.name for x in candidate.iterdir()}=={APP,'update.json'}
            and not (candidate/'update.json').is_symlink(),'unexpected content in release directory')
    doc=verify(candidate/'update.json',trust,DOMAIN)
    require(doc['product']==ID and doc['channel']=='direct-preview','store or foreign channel')
    require(type(doc['revision']) is int and doc['revision']>0,'invalid revision')
    require(tree(candidate/APP)==doc['digest'],'wrong application digest')
    require(audit(candidate/APP)==doc['metadata'],'metadata changed')
    return doc

def check_player(app):
    with tempfile.TemporaryDirectory() as tmp:
        log=Path(tmp)/'player.log'
        run(app/'Contents/MacOS/MoeMate','-logFile',log,'-moeProbe','update-'+uuid.uuid4().hex,timeout=95)
        text=log.read_text(errors='replace')
        require(all(k in text for k in ('VRM 1.0 native=True','settings roundtrip=True','opaque=0'))
            and 'Exception:' not in text and 'Import failed' not in text,'player health check failed')

def exchange(a,b):
    # Darwin renamex_np(RENAME_SWAP), both directories on the same filesystem.
    libc=ctypes.CDLL(None,use_errno=True)
    if libc.renamex_np(os.fsencode(a),os.fsencode(b),2):
        err=ctypes.get_errno()
        raise OSError(err,os.strerror(err))

def install(candidate,root,trust,health=check_player,rollback=False):
    root.mkdir(exist_ok=True,parents=True)
    current=root/'current'
    backup=root/'previous'
    with (root/'install.lock').open('a') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX)
        old=validate(current,trust) if current.exists() else None
        if rollback:
            require(old and backup.is_dir(),'no rollback available')
            candidate=backup
        doc=validate(candidate,trust)
        require(not old or rollback or doc['revision']>old['revision'],'old or repeated revision')
        require(not current.is_symlink() and not backup.is_symlink(),'invalid installation')
        if backup.exists():validate(backup,trust)
        with tempfile.TemporaryDirectory(dir=root) as tmp:
            stage=Path(tmp)/'stage'
            shutil.copytree(candidate/APP,stage/APP,symlinks=True)
            shutil.copyfile(candidate/'update.json',stage/'update.json')
            require(validate(stage,trust)==doc,'candidate changed')
            if old:exchange(current,stage)
            else:os.rename(stage,current)
            try:
                health(current/APP)
                if old:
                    if backup.exists():exchange(stage,backup)
                    else:os.rename(stage,backup)
            except BaseException:
                if old:exchange(current,stage)
                else:os.rename(current,stage)
                raise
        return doc

def uninstall(root,trust):
    with (root/'install.lock').open('a') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX)
        paths=[p for p in (root/'current',root/'previous') if p.exists()]
        for path in paths:
            require(not path.is_symlink() and {x.name for x in path.iterdir()}=={APP,'update.json'},'unexpected content')
            validate(path,trust)
        for path in paths:shutil.rmtree(path)

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    commands=cli.add_subparsers(dest='action',required=True)
    p=commands.add_parser('audit');p.add_argument('app',type=Path)
    p=commands.add_parser('pack')
    p.add_argument('app',type=Path);p.add_argument('output',type=Path)
    p.add_argument('--revision',type=int,required=True);p.add_argument('--sign',type=Path,required=True)
    for cmd in ('verify','install','rollback','uninstall'):
        p=commands.add_parser(cmd)
        if cmd in ('verify','install'):p.add_argument('candidate',type=Path)
        if cmd!='verify':p.add_argument('--root',type=Path,required=True)
        p.add_argument('--trust',type=Path,required=True)
    a=cli.parse_args()
    if a.action=='audit':result=audit(a.app)
    elif a.action=='pack':result=pack(a.app,a.output,a.revision,a.sign)
    elif a.action=='verify':result=validate(a.candidate,a.trust)
    elif a.action=='uninstall':result=uninstall(a.root,a.trust)
    else:result=install(getattr(a,'candidate',None),a.root,a.trust,rollback=a.action=='rollback')
    print(json.dumps(result,indent=2,ensure_ascii=False))

if __name__=='__main__':
    try:main()
    except Exception as e:sys.exit('Rejected: '+str(e))
