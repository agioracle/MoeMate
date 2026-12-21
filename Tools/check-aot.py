"""Exercise the complete isolated IL2CPP desktop against real models. No backend changes."""
import argparse,hashlib,json,re,subprocess,sys,time
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('--app',type=Path,required=True);p.add_argument('--mono-app',type=Path);p.add_argument('--out',type=Path,required=True);p.add_argument('--vrms',type=Path,nargs=3,required=True);p.add_argument('--puff',type=Path,required=True);p.add_argument('--orbit',type=Path,required=True);p.add_argument('--recorder',type=Path,required=True);p.add_argument('--formats',type=Path,required=True);p.add_argument('--only',nargs='+',choices=['lifecycle','adapters','library','ui','recital','motion','layers','windows','rollback','media','ensemble']);a=p.parse_args()
root=Path(__file__).resolve().parents[1];out=a.out.resolve();out.mkdir(parents=True,exist_ok=False);app=a.app.resolve()
assert not list(app.rglob('libmonobdwgc*')) and list(app.rglob('global-metadata.dat')),'Not an IL2CPP player'
rows=[]
def run(name,args,timeout=300):
 if a.only and name not in a.only:return True
 t=time.monotonic()
 with (out/(name+'-driver.log')).open('w') as log:
  try:
   proc=subprocess.run([sys.executable,root/'Tools'/args[0],*map(str,args[1:])],cwd=root,stdout=log,stderr=subprocess.STDOUT,timeout=timeout)
   code=proc.returncode
  except subprocess.TimeoutExpired:code='timeout'
 row=dict(test=name,exit=code,passed=code==0,seconds=round(time.monotonic()-t,2));rows.append(row);(out/'result.json').write_text(json.dumps(rows,indent=2));print(row,flush=True)
 return row['passed']
probes=[]
for backend,bundle in [('IL2CPP',app)]+([('Mono',a.mono_app.resolve())] if a.mono_app else []):
 for n in range(3):
  log=out/(backend+'-probe-'+str(n)+'.log')
  with log.with_suffix('.native.log').open('w') as stream:
   process=subprocess.run([bundle/'Contents/MacOS/MoeMate','-moeProbe','aot-'+backend+'-'+str(n)+'-'+str(time.time_ns()),'-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log],stdout=stream,stderr=subprocess.STDOUT,timeout=70)
  text=log.read_text(errors='replace');valid=process.returncode==0 and 'settings roundtrip=True' in text and 'native=True' in text and 'opaque=0' in text and not re.search('Exception:|Shader error|Import failed',text)
  probes.append(dict(backend=backend,run=n,exit=process.returncode,passed=valid,threadWarnings=text.count('may have been prematurely finalized')))
  (out/'probes.json').write_text(json.dumps(probes,indent=2));assert valid,probes[-1]
log=out/'IL2CPP-x64-probe.log'
with log.with_suffix('.native.log').open('w') as stream:
 process=subprocess.run(['/usr/bin/arch','-x86_64',app/'Contents/MacOS/MoeMate','-moeProbe','aot-x64-'+str(time.time_ns()),'-screen-width','420','-screen-height','600','-screen-fullscreen','0','-logFile',log],stdout=stream,stderr=subprocess.STDOUT,timeout=80)
text=log.read_text(errors='replace');valid=process.returncode==0 and 'settings roundtrip=True' in text and 'native=True' in text and 'opaque=0' in text and 'Exception:' not in text
probes.append(dict(backend='IL2CPP-x64-Rosetta',run=0,exit=process.returncode,passed=valid,threadWarnings=text.count('may have been prematurely finalized')));(out/'probes.json').write_text(json.dumps(probes,indent=2));assert valid,probes[-1]
models=[*a.vrms,a.puff,a.orbit]
# Canned loopback text/PCM exercises actual HTTP, audio playback and cancellation, not inference.
run('lifecycle',['check-dialogue-lifecycle.py',*models,'--app',app,'--out',out/'lifecycle','--recorder',a.recorder],340)
run('adapters',['check-adapters.py',a.vrms[0],a.puff,a.orbit,'--app',app,'--out',out/'adapters'],130)
run('library',['check-library.py',*a.vrms,'--app',app,'--out',out/'library'],180)
run('ui',['check-garden.py',a.vrms[1],'--app',app,'--out',out/'ui','--star'],200)
run('recital',['check-garden.py',a.vrms[1],'--app',app,'--out',out/'recital','--recital'],160)
run('motion',['check-stage-motion.py',*a.vrms,'--app',app,'--out',out/'motion'],200)
run('layers',['check-layers.py',*a.vrms,'--app',app,'--out',out/'layers'],420)
run('windows',['check-windows.py',*a.vrms,'--app',app,'--out',out/'windows'],160)
run('rollback',['check-windows.py',*a.vrms,'--app',app,'--out',out/'rollback','--rollback'],160)
run('media',['check-media.py',*a.vrms,'--app',app,'--formats',a.formats,'--out',out/'media','--recorder',a.recorder],260)
lib=out/'library.json';lib.write_text(json.dumps(dict(library=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=m.stem) for m in a.vrms])))
run('ensemble',['check-ensemble.py',lib,'--app',app,'--out',out/'ensemble','--counts','3','--seconds','5','--vrma',root/'Samples/Motions/Greeting.vrma','--window',root/'Evidence/runtime-tools/window'],260)
assert all(row['passed'] for row in rows),rows
print('PASS '+('selected '+','.join(a.only) if a.only else 'full desktop')+' AOT acceptance; external services and hardware remain separate')
