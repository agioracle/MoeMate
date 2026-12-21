"""Real standalone roles, local HTTP fault fixture; no actual language model inference."""
import argparse,hashlib,json,os,re,shutil,subprocess,threading,time,uuid
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
p=argparse.ArgumentParser();p.add_argument('models',nargs='+',type=Path);p.add_argument('--app',required=True,type=Path);p.add_argument('--out',required=True,type=Path);p.add_argument('--recorder',type=Path);a=p.parse_args()
out=a.out.resolve();out.mkdir(parents=True);root=Path(__file__).resolve().parents[1]
class Fixture(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def do_POST(self):
  body=json.loads(self.rfile.read(int(self.headers['Content-Length'])));assert body['messages'][-1]['role']=='user'
  if self.path=='/slow':time.sleep(.9)
  data=json.dumps(dict(choices=[dict(message=dict(content='Thank you! I am happy to see you.'))])).encode()
  self.send_response(200);self.send_header('Content-Length',str(len(data)));self.end_headers()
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
  proc=subprocess.Popen([a.app.resolve()/'Contents/MacOS/MoeMate','-desktopTrace','-instance',tag,'-motionCheck','dialogueScope','-dialogScopeEndpoint','http://127.0.0.1:'+str(server.server_port),'-logFile',out/'player.log','-screen-width','420','-screen-height','600','-screen-fullscreen','0'],stdout=f,stderr=subprocess.STDOUT)
  start=time.monotonic()
  while proc.poll() is None:
   if time.monotonic()-start>160:raise TimeoutError('dialogue scope')
   text=(out/'player.log').read_text(errors='replace') if (out/'player.log').exists() else ''
   if a.recorder and record is None and re.search(r'^Loaded [A-F0-9]{10} in',text,re.M):
    window=subprocess.run([out/'window',str(proc.pid)],capture_output=True,text=True).stdout.strip()
    if window:record=subprocess.Popen([a.recorder,str(proc.pid),window,out/'dialogue.mp4'],stdout=f,stderr=subprocess.STDOUT)
   time.sleep(.1)
  if a.recorder:assert record is not None,"Role recording never started"
  if record:assert record.wait(timeout=12)==0
  text=(out/'player.log').read_text(errors='replace');assert proc.returncode==0 and not re.search('Exception:|Shader error|Import failed',text),text[-2200:]
  rows=re.findall(r'DialogueScopeVerified (\w+) history=2 cancelled=True servicePreserved=True',text)
  assert rows==[e['id'][:10] for e in entries],rows
  (out/'result.json').write_text(json.dumps(dict(passed=True,models=rows,fixture='local HTTP canned responses; no real model inference'),indent=2));print('PASS',len(rows),'real roles: history, service change, clear, late replies, switch and delivery')
finally:
 if proc and proc.poll() is None:proc.terminate();proc.wait(timeout=10)
 for png in folder.glob('*.png'):shutil.copyfile(png,out/png.name)
 shutil.rmtree(folder);server.shutdown();server.server_close()
