"""Loopback fixtures for -desktopTrace -motionCheck chat -checks all. No cloud or Discord account."""
import json, os, pathlib, socket, struct, subprocess, tempfile, threading, time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

class Fixture(BaseHTTPRequestHandler):
    def log_message(self,*args): pass
    def do_POST(self):
        body=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
        status=200
        data=b'bad'
        if self.path=='/tts':
            assert body['ref_audio_path']=='QA_ONLY' and body['top_k']==15 and body['text_lang']=='en'
            assert not self.headers.get('x-api-key') and not self.headers.get('Authorization')
            assert body['media_type']=='wav' and body['streaming_mode'] is False
            data=wav
        if self.path=='/slow':time.sleep(1.8)
        if self.path in ('/v1/messages','/slow'):
            if self.path=='/v1/messages':
                assert self.headers['x-api-key']=='QA_PRIVATE_KEY' and self.headers['anthropic-version']=='2023-06-01'
                assert body['system'] and body['max_tokens']==60 and body['messages'][-1]['content']=='QA_PRIVATE_INPUT'
            data=json.dumps(dict(content=[dict(type='text',text='**Hello** from fixture.')],
                                 choices=[dict(message=dict(content='Old reply'))])).encode()
        if self.path=='/limit':status=429
        if self.path=='/redirect':status=302
        self.send_response(status)
        if status==302:self.send_header('Location','http://127.0.0.1:18765/unexpected')
        self.send_header('Content-Length',str(len(data)))
        self.end_headers()
        try:self.wfile.write(data)
        except OSError:pass
        print(self.path,status,flush=True)

def ipc(listener):
    with listener.accept()[0] as conn,conn.makefile('rb') as f:
        def read():
            op,n=struct.unpack('<II',f.read(8))
            return op,json.loads(f.read(n))
        def send(obj):
            data=json.dumps(obj).encode()
            conn.sendall(struct.pack('<II',1,len(data))+data)
        op,hello=read()
        assert op==0 and hello==dict(v=1,client_id='999999999999999999')
        send(dict(evt='READY'))
        op,payload=read()
        assert op==1 and payload['cmd']=='SET_ACTIVITY'
        activity=payload['args']['activity']
        assert set(activity)=={'details','state'} and activity['details']=='MoeMate'
        print('presence',activity,flush=True)
        send(dict(cmd='SET_ACTIVITY'))
        with socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as client:
            for data in [b'bad',b'x'*1100,b'{"type":"low_health"}',b'{"type":"low_air"}']:
                client.sendto(data,('127.0.0.1',32145))
        assert read()[1]['args']['activity'] is None
        time.sleep(.5)
        with socket.socket(socket.AF_INET,socket.SOCK_DGRAM) as probe:probe.bind(('127.0.0.1',32145))
        print('cleared and UDP released',flush=True)

with tempfile.TemporaryDirectory() as tmp:
    path=pathlib.Path(tmp)/'example.wav'
    subprocess.run(['say','-v','Samantha','-o',str(path),'--data-format=LEI16@22050','Hello from the test service.'],check=True)
    wav=path.read_bytes()
    assert len(wav)>1000
    folder=pathlib.Path(os.environ['TMPDIR'])/'MoeMateDesktopQA'
    folder.mkdir(exist_ok=True)
    with socket.socket(socket.AF_UNIX,socket.SOCK_STREAM) as listener:
        endpoint=folder/'discord-ipc-0'
        listener.bind(str(endpoint))
        listener.listen()
        try:
            def repeat():
                while True:ipc(listener)
            threading.Thread(target=repeat,daemon=True).start()
            print('ready',flush=True)
            ThreadingHTTPServer(('127.0.0.1',18765),Fixture).serve_forever()
        except KeyboardInterrupt:pass
        finally:endpoint.unlink(missing_ok=True)
