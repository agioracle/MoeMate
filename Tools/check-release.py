"""Local only: test with disposable signing keys and a private installation prefix."""
import argparse,json,os,shutil,subprocess,tempfile,uuid
from pathlib import Path
import release
from signed_data import sign

def refused(label,operation):
    try:operation()
    except (ValueError,RuntimeError):print('PASS rejection:',label,flush=True)
    else:raise AssertionError(label)

def main():
    cli=argparse.ArgumentParser()
    cli.add_argument('previous',type=Path)
    cli.add_argument('current',type=Path)
    cli.add_argument('--out',required=True,type=Path)
    a=cli.parse_args()
    a.out.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        folder=Path(tmp)
        key=folder/'private.pem'
        trust=a.out/'preview-public.pem'
        release.run('openssl','genrsa','-out',key,'3072')
        release.run('openssl','rsa','-in',key,'-pubout','-out',trust)
        old=folder/'old';new=a.out/'candidate'
        first=release.pack(a.previous,old,1,key)
        last=release.pack(a.current,new,2,key)
        assert first['digest']!=last['digest']
        print('PASS universal audit',last,flush=True)
        root=folder/'offline'
        active=root/'current'
        release.install(old,root,trust)
        assert release.validate(active,trust)==first
        print('PASS fresh local install and standalone health probe',flush=True)
        signed=(new/'update.json').read_bytes()
        (new/'update.json').write_bytes(signed.replace(b'"revision":2',b'"revision":3'))
        refused('modified manifest',lambda:release.install(new,root,trust))
        sign(new/'update.json',dict(last,channel='store'),key)
        refused('store channel',lambda:release.install(new,root,trust))
        (new/'update.json').write_bytes(signed)
        marker=new/release.APP/'tamper'
        marker.write_bytes(b'changed')
        refused('modified payload',lambda:release.install(new,root,trust))
        marker.unlink()
        def fail_health(app):
            assert release.tree(app)==last['digest']
            raise RuntimeError('injected post-activation failure')
        refused('injected unhealthy launch',lambda:release.install(new,root,trust,health=fail_health))
        assert release.validate(active,trust)==first
        print('PASS automatic rollback to previous digest',flush=True)
        # Use one QA profile throughout install, upgrade, rollback, uninstall and reinstall.
        name='upgrade_'+uuid.uuid4().hex[:10]
        data=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/name
        def launch(tag):
            log=a.out/(tag+'.log')
            release.run(active/release.APP/'Contents/MacOS/MoeMate','-desktopTrace','-instance',name,
                        '-moeProbe',tag,'-logFile',log.resolve(),timeout=90)
            assert 'settings roundtrip=True' in log.read_text()
            state=json.loads((data/'desktop.json').read_bytes())
            assert state['orbitPreferences']['persona']=='Local upgrade sentinel'
            return state
        data.mkdir(parents=True)
        try:
            (data/'desktop.json').write_text(json.dumps(dict(version=2,orbitPreferences=dict(persona='Local upgrade sentinel'))))
            launch('old')
            release.install(new,root,trust)
            assert release.validate(active,trust)==last
            launch('new')
            assert first['metadata']['audio']==last['metadata']['audio']
            print('PASS upgrade, settings and audio purpose string retained',flush=True)
            refused('downgrade',lambda:release.install(old,root,trust))
            release.install(None,root,trust,rollback=True)
            assert release.validate(active,trust)==first
            launch('reverted')
            before=(data/'desktop.json').read_bytes()
            release.uninstall(root,trust)
            assert not active.exists() and (data/'desktop.json').read_bytes()==before
            release.install(new,root,trust)
            launch('reinstalled')
            print('PASS manual rollback, uninstall preserves library, offline reinstall',flush=True)
        finally:shutil.rmtree(data)
if __name__=='__main__':main()
