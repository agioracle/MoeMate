"""Verify player logs from the isolated chat check, not ordinary user logs."""
import pathlib, re, sys

def check(path):
    log=pathlib.Path(path).read_text()
    assert not any(s in log for s in ('QA_PRIVATE_KEY','QA_PRIVATE_INPUT','Exception:','NullReferenceException')),path
    match=re.search(r'P6 turns=2 speechFrames=(\d+) position=(\d+) mouth=([\d.]+) wide=([\d.]+) round=([\d.]+) mesh=([\d.]+)->([\d.]+)->([\d.]+)',log)
    assert match,path
    frames,position,opening,wide,rounded,start,peak,end=map(float,match.groups())
    assert min(frames,position,opening,wide,rounded)>0 and peak>start and end<peak,match.groups()
    assert 'P6 replay=True' in log
    if 'P6 replay=True interrupted=True' in log:
        for s in ['mock turns=4 tts=True','ttsFailure retained=6','slow retained=6 state=Timeout',
                  'limit retained=6 state=HTTP 429','malformed retained=6 state=Service unavailable',
                  'redirect retained=6 state=HTTP 302','offline retained=6 state=Service unavailable',
                  'cleared=0 stale=True','links UDP 32145 Discord connected','switch isolated=True']:
            assert 'P6 ' in log and s in log,(path,s)
        assert log.count('Time to heal!')==1 and 'Swim up!' not in log
    else:assert 'stopped=True' in log
    print('PASS',path,match.group())

if __name__=='__main__':
    assert len(sys.argv)>1
    for path in sys.argv[1:]:check(path)
