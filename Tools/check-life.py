"""Verify -desktopTrace -motionCheck life with an empty stomach and real player."""
import re,sys,pathlib
def require(ok,reason):
    if not ok: raise SystemExit(reason)
for path in sys.argv[1:]:
    log=pathlib.Path(path).read_text(errors='replace')
    require('native=True' in log and 'Loaded ' in log,'Expected a standalone native VRM player')
    require(not re.search('Exception:|Shader error|Import failed|NaN|Failed to create',log),'Player errors')
    offers=re.findall(r'^Offer (\w+) fullness=([\d.]+)',log,re.M)
    done=re.findall(r'^Finished (\w+) busy=False fullness=([\d.]+)',log,re.M)
    for sequence in offers,done:
        require([s[0] for s in sequence]==['Smoothie','Cake','Ball'],str(sequence))
    a,b,c=(float(x[1]) for x in offers)
    require(.22<a<.25 and .32<b-a<.36 and 0<=b-c<.025,'Food and toy state mismatch')
    print(f'PASS {path} · 3 contacts, final fullness {done[-1][1]}')
    require('Preview 0 applied=True' in log,'Preview command failed')
    require('Library speed=150 fade=250 loop=False preview=False' in log,'Missing library round trip')
    require(re.search(r'VRMA Idle index=1 .*speed=150 loop=False fade=0.25 result=Applied', log),
            'The edited motion did not play at its new position')
    print('PASS preview, reorder, speed, fade, loop')
