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

def tree(path):
    require(path.is_dir() and not path.is_symlink(),'invalid app root')
    h=hashlib.sha256()
    for p in sorted(path.rglob('*')):
        require(not p.is_symlink(),'links are not supported')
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
    for binary in sorted((app/'Contents').rglob('*')):
        if binary.is_file() and (binary.stat().st_mode&0o111 or binary.suffix=='.dylib'):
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
        shutil.copytree(app,bundle)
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
