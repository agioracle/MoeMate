"""Check all events and a layered, multi-file voice set with local silent fixtures."""
import json,re,tempfile,wave
from pathlib import Path
import moepack as pack

repo=Path(__file__).resolve().parents[1]
keys=re.findall('"([^"]+)"',(repo/'Assets/MoeMate/Desktop/Characters/VoiceLibrary.cs').read_text().split("Keys={")[1].split("};")[0])
assert keys==pack.EVENTS and len(keys)==32
for f in ['Native/macOS/PackShelf.h','Assets/MoeMate/Creator/Editor/PackStudio.cs']:
    assert ' '.join(keys) in (repo/f).read_text(),f
with tempfile.TemporaryDirectory() as tmp:
    root=Path(tmp)
    for i in range(2):
        with wave.open(str(root/f'{i}.wav'),'wb') as w:
            w.setparams((1,2,16000,0,'NONE',''))
            w.writeframes(bytes(8000+i*100))
    target=root/'voice.moepack'
    author=dict(id='lab.voice',kind='voice',version='1.0.0',author='Test',license='Local',source='Test')
    for name in keys:
        pack.write_archive(dict(author,entry=name+'.wav'),(root/'0.wav').read_bytes(),target)
        assert pack.checked(target)[0]['entry']==name+'.wav'
    rules=[dict(trigger=k,file='0.wav',weight=2) for k in keys]+[dict(trigger='head',file='1.wav',layer=True,volume=.3)]
    def write(rows):
        (root/'voices.json').write_text(json.dumps(dict(version=1,rules=rows)))
    write(rules)
    request=dict(author,path=str(root/'voices.json'),output=str(target))
    facts=pack.studio(dict(request,op='inspect'))
    assert (facts['rules'],facts['files'])==(33,2)
    export=dict(request,op='export',expected=facts['sha256'],rights=True)
    pack.studio(export)
    manifest,raw,_=pack.checked(target)
    assert manifest['entry']=='voices.mmv'
    assert pack.voice_set(raw[5:])[0]==rules
    def reject():
        try:pack.studio(export)
        except ValueError:return
        raise AssertionError('unexpected export')
    for bad in [dict(file='../0.wav'),dict(file='1.wav',layer='yes'),dict(file='1.wav',weight=0),dict(file='0.wav',trigger='unknown')]:
        write([dict({'trigger':'head'},**bad)]);reject()
    write(rules)
    (root/'1.wav').write_bytes((root/'0.wav').read_bytes())
    reject()
    print('PASS 32 single events, 33 layered rules, 2 samples, 5 rejected inputs')
