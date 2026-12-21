"""Standalone speech lifecycle: real roles and playback, synthetic loopback responses, no model service."""
import argparse,hashlib,json,os,re,shutil,subprocess,threading,time,uuid
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs='+',type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);p.add_argument('--recorder',type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True);root=Path(__file__).resolve().parents[1]
import io,math,struct,wave
buffer=io.BytesIO()
with wave.open(buffer,'wb') as wav:
 wav.setparams((1,2,24000,0,'NONE','NONE'))
 wav.writeframes(b''.join(struct.pack('<h',int(6500*math.sin(2*math.pi*310*n/24000)*min(1,n/800,(28800-n)/800))) for n in range(28800)))
voice=buffer.getvalue()
longBuffer=io.BytesIO()
with wave.open(longBuffer,'wb') as w:
 w.setparams((1,2,24000,0,'NONE','NONE'));w.writeframes(voice[44:]*4)
longVoice=longBuffer.getvalue();counts={};checks=dict(chat=0,speech=0,denied=0);errors=[];lock=threading.Lock();timings=[];began=time.monotonic()
class Fixture(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def do_POST(self):
  arrived=time.monotonic()-began
  body=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
  speech=self.path.startswith('/tts') or self.path=='/slow-tts'
  expected='Bearer '+('QA_VOICE_SESSION_ONLY' if speech else 'QA_CHAT_SESSION_ONLY')
  authorization=self.headers.get('Authorization')
  text=body['text'] if speech else body['messages'][-1]['content']
  with lock:
   key=(self.path,text);counts[key]=counts.get(key,0)+1;attempt=counts[key]
   if authorization==expected:checks['speech' if speech else 'chat']+=1
   elif self.path=='/auth' and authorization=='Bearer WRONG':checks['denied']+=1
   else:errors.append('Credential route mismatch '+self.path)
  status=200
  if self.path=='/auth' and authorization!=expected:status=401
  if self.path=='/tts-retry' and attempt==1:status=503
  if self.path.startswith('/slow-'):time.sleep(1.8)
  if self.path=='/timeout' and attempt==1:time.sleep(.7)
  data=(longVoice if self.path=='/tts-long' else voice) if speech else json.dumps(dict(choices=[dict(message=dict(content='Thank you! I am happy to see you.'))])).encode()
  if status!=200:data=b'QA_CHAT_SESSION_ONLY QA_VOICE_SESSION_ONLY must never reach UI or logs'
  with lock:
   timings.append(dict(path=self.path,attempt=attempt,received=round(arrived,4),responseReady=round(time.monotonic()-began,4),status=status))
   (out/'requests.json').write_text(json.dumps(timings,indent=2))
  self.send_response(status);self.send_header('Content-Length',str(len(data)));self.end_headers()
  try:self.wfile.write(data)
  except OSError:pass
server=ThreadingHTTPServer(('127.0.0.1',0),Fixture);server.daemon_threads=True
threading.Thread(target=server.serve_forever,daemon=True).start()
tag='p24_'+uuid.uuid4().hex[:12];folder=Path(os.environ['TMPDIR'])/'org.moemate.desktop/MoeMateDesktopQA/Instances'/tag;folder.mkdir(parents=True)
entries=[dict(id=hashlib.sha256(m.read_bytes()).hexdigest().upper(),path=str(m.resolve()),name=m.stem) for m in a.models]
(folder/'desktop.json').write_text(json.dumps(dict(version=2,tutorialDone=True,language='zh-Hans',selected=entries[0]['id'],library=entries,x=600,y=300)))
proc=record=None
try:
 subprocess.run(['xcrun','clang','-fobjc-arc','-framework','Cocoa',root/'Tools/bench-role-window.m','-o',out/'window'],check=True)
 with (out/'native.log').open('w') as f:
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-motionCheck','dialogueLifecycle','-dialogScopeEndpoint','http://127.0.0.1:'+str(server.server_port),'-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  start=time.monotonic()
  while proc.poll() is None:
   if time.monotonic()-start>300:raise TimeoutError('dialogue scope')
   text=(out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
   if 'Exception:' in text:raise RuntimeError(text[-2200:])
   if a.recorder and record is None and re.search(r'^Loaded [A-F0-9]{10} in',text,re.M):
    window=subprocess.run([out/'window',str(proc.pid)],capture_output=True,text=True).stdout.strip()
    if window:record=subprocess.Popen([a.recorder,str(proc.pid),window,out/'dialogue.mp4'],stdout=f,stderr=subprocess.STDOUT)
   time.sleep(.1)
  if a.recorder:assert record is not None,"Role recording never started"
  if record:assert record.wait(timeout=12)==0
  text=(out/'player.log').read_text(errors='replace');assert proc.returncode==0 and not re.search('Exception:|Shader error|Import failed',text),text[-2200:]
  rows=re.findall(r'DialogueLifecycleVerified (\w+) FIFO pause resume stop retry auth clear lateChat lateTTS switch timeout privacy',text)
  assert rows==[e['id'][:10] for e in entries],rows
  assert text.count('Reminder due=')>=len(entries),'Reminder interruption path was not exercised'
  assert not errors,errors
  assert checks['speech']>=6*len(entries) and checks['denied']==len(entries),checks
  assert all(marker not in text for marker in ['QA_CHAT_SESSION_ONLY','QA_VOICE_SESSION_ONLY'])
  (out/'result.json').write_text(json.dumps(dict(passed=True,models=rows,headers=checks,fixture='local HTTP canned responses; no real model inference'),indent=2));print('PASS',len(rows),'real roles: FIFO, pause/resume, retry, separate keys, noncooperative late replies, switch and privacy')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 for png in folder.glob('*.png'):shutil.copyfile(png,out/png.name)
 if record and record.poll() is None:record.wait(timeout=15)
 shutil.rmtree(folder);server.shutdown();server.server_close()
