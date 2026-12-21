"""Exercise real direct/Letta authentication across three macOS app launches using synthetic keys."""
import argparse,json,os,platform,signal,subprocess,time,urllib.request,uuid
from pathlib import Path

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--app',type=Path,required=True);parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args();root=Path(__file__).resolve().parents[1];app=args.app.resolve();out=args.out.resolve()
    out.mkdir(parents=True,exist_ok=True)
    runtime=app/'Contents/Resources/LettaRuntime'/('darwin-arm64' if platform.machine()=='arm64' else 'darwin-x64')
    node=runtime/'node_modules/node/bin/node';endpoint='http://127.0.0.1:14503/v1/chat/completions'
    instance='credential_'+uuid.uuid4().hex[:12];requests=out/'requests.json'
    fixture_log=(out/'fixture.log').open('w')
    server=subprocess.Popen([node,root/'Tools/credential-fixture.cjs',requests],stdout=fixture_log,stderr=subprocess.STDOUT)
    try:
        for _ in range(100):
            if server.poll() is not None:raise RuntimeError('Authentication fixture exited; see fixture.log')
            try:
                with urllib.request.urlopen('http://127.0.0.1:14503/v1/models',timeout=.5):break
            except OSError:time.sleep(.1)
        else:raise RuntimeError('Authentication fixture did not start')
        results=[];profile=None
        for phase in ['first','restart','forgotten']:
            log=out/(phase+'.log');env=dict(os.environ,MOEMATE_NETWORK_SANDBOX='1')
            command=['bash',str(root/'Tools/without-developer-tools.sh'),str(out/phase),str(app/'Contents/MacOS/MoeMate'),'-desktopTrace','-instance',instance,'-motionCheck','credentials','-credentialPhase',phase,'-lettaModelEndpoint',endpoint,'-logFile',str(log)]
            with (out/(phase+'-launch.log')).open('w') as launch:
                process=subprocess.Popen(command,cwd=root,env=env,stdout=launch,stderr=subprocess.STDOUT,start_new_session=True)
                try:code=process.wait(timeout=120)
                except subprocess.TimeoutExpired:
                    os.killpg(process.pid,signal.SIGTERM);process.wait(timeout=10);raise RuntimeError('Credential app phase timed out: '+phase)
            text=log.read_text(errors='replace')
            if code or 'ApiCredentialsVerified phase='+phase not in text or 'Exception:' in text:raise RuntimeError('Credential app phase failed: '+phase)
            if any(key in text for key in ['MOEMATE_TEST_API_FIRST','MOEMATE_TEST_API_SECOND']):raise RuntimeError('Synthetic key leaked into app log')
            current=Path(next(line.split('ApiCredentialsProfile ',1)[1] for line in text.splitlines() if 'ApiCredentialsProfile ' in line))
            if profile is not None and profile!=current:raise RuntimeError('App profile changed between launches')
            profile=current
            result=json.loads((profile/('credential-'+phase+'-result.json')).read_text());assert result['passed']
            assert (profile/'api-credentials.json').stat().st_mode&0o777==0o600
            assert not (profile/'api-credentials.json.bak').exists()
            (out/(phase+'-result.json')).write_text(json.dumps(result,indent=2));results.append(result)
            print('PASS app '+phase+': ordinary and Letta authentication',flush=True)
        observed=json.loads(requests.read_text())
        assert observed and all(request['correct'] for request in observed)
        for mode in ['ordinary','agent']:
            for marker in ['first','second','forgotten']:assert any(r['mode']==mode and r['marker']==marker for r in observed),(mode,marker)
        assert not any(p.stat().st_size for p in out.rglob('blocked-tools.log'))
        (out/'result.json').write_text(json.dumps({'passed':True,'phases':results,'requests':len(observed),'syntheticKeysOnly':True,'fileMode':'0600','scope':'Actual macOS app and Letta; local HTTP authentication fixture, not real AI inference'},indent=2))
    finally:
        if server.poll() is None:server.terminate()
        try:server.wait(timeout=5)
        except subprocess.TimeoutExpired:server.kill();server.wait()
        fixture_log.close()

if __name__=='__main__':main()
