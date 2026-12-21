"""Detached signatures for local distribution. The verification key is always supplied out of band."""
import base64, hashlib, json, subprocess, tempfile
from pathlib import Path
from moepack import atomic, require, parse

def canonical(obj):
    return json.dumps(obj,sort_keys=True,separators=(',',':'),allow_nan=False).encode()

def sign(path,document,key):
    raw=canonical(document)
    sig=subprocess.check_output(['openssl','dgst','-sha256','-sign',str(key)],input=raw)
    atomic(path,canonical(dict(document=document,signature=base64.b64encode(sig).decode())))

def verify(path,trust,domain):
    require(path.stat().st_size<=1048576,'oversized manifest')
    obj=parse(path.read_bytes())
    with tempfile.TemporaryDirectory() as tmp:
        sig=Path(tmp)/'signature.bin'
        sig.write_bytes(base64.b64decode(obj['signature'],validate=True))
        check=subprocess.run(['openssl','dgst','-sha256','-verify',str(trust),'-signature',str(sig)],
                             input=canonical(obj['document']),capture_output=True)
        require(check.returncode==0,'untrusted signature')
    require(obj['document']['domain']==domain,'wrong manifest domain')
    return obj['document']

def fingerprint(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()
