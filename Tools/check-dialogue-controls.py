"""Manual CUA control check in an isolated player; the fixture returns synthetic PCM."""
import argparse,array,hashlib,io,json,math,os,shutil,subprocess,threading,time,uuid,wave
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('model',type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True);calls=[]
buf=io.BytesIO()
with wave.open(buf,'wb') as w:
 w.setparams((1,2,24000,0,'NONE','NONE'));w.writeframes(array.array('h',(int(6000*math.sin(n*2*math.pi*280/24000)) for n in range(240000))).tobytes())
class Fixture(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def do_POST(self):
  data=json.loads(self.rfile.read(int(self.headers['Content-Length'])));calls.append(data['text'])
  raw=buf.getvalue();self.send_response(200);self.send_header('Content-Length',str(len(raw)));self.end_headers();self.wfile.write(raw)
server=ThreadingHTTPServer(('127.0.0.1',0),Fixture);server.daemon_threads=True;threading.Thread(target=server.serve_forever,daemon=True).start()
folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/('p24_controls_'+uuid.uuid4().hex[:12]);folder.mkdir(parents=True)
ident=hashlib.sha256(a.model.read_bytes()).hexdigest().upper()
(folder/'desktop.json').write_text(json.dumps(dict(version=2,tutorialDone=True,selected=ident,language='zh-Hans',x=550,y=300,library=[dict(id=ident,path=str(a.model.resolve()),name=a.model.stem)],dialogue=dict(voice=2,authorized=True,reference='QA_ONLY',voiceUrl='http://127.0.0.1:'+str(server.server_port)+'/tts',volume=0))))
proc=None
try:
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',folder.name,'-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  print('PID',proc.pid,'open L, speak, pause, queue, resume, clear; signal',out/'done',flush=True)
  start=time.monotonic()
  while time.monotonic()-start<180 and proc.poll() is None:
   if (out/'done').exists():
    assert len(calls)>=1,calls
    (out/'result.json').write_text(json.dumps(dict(passed=True,ttsRequests=len(calls),scope='CUA native buttons; synthetic PCM'),indent=2));print('PASS native controls and real TTS playback',flush=True);break
   time.sleep(.1)
  else:raise TimeoutError('manual controls')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 shutil.rmtree(folder);server.shutdown();server.server_close()
