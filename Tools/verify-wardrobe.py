"""Validate -motionCheck wardrobe player traces. Pass one or more log paths."""
import re,sys
from pathlib import Path
def verify(filename):
    text=Path(filename).read_text()
    assert not re.search(r'Exception:|NullReference|MissingReference|Shader error',text),filename
    rows={}
    for line in text.splitlines():
        if line.startswith('P7 '):
            values=dict(re.findall(r'(\w+)=([\d.]+)',line))
            rows[line.split()[1]]={k:float(v) for k,v in values.items()}
    def check(label,**expected):
        assert label in rows,(filename,label)
        for k,v in expected.items():
            assert rows[label][k]==v,(filename,label,k,rows[label],v)
    assert rows['start']['anchors']>=3
    check('reset',mounts=0,joints=0,head=1,body=1,leg=1,blocks=0)
    check('head',mounts=1,error=0)
    for label in ('hand','offset','angle','on'):check(label,mounts=2,error=0)
    check('off',mounts=1)
    check('cloth',joints=2)
    assert rows['fabric']['fabric']>=1
    check('rose',blocks=1);check('untint',blocks=0)
    if rows['start']['parts']>1:check('hidden',hidden=1);check('visible',hidden=0)
    check('conflict',mounts=1);check('undo',mounts=2)
    check('invalid',joints=2,mounts=2)
    assert re.search('P7 invalid .*status=Wardrobe',text)
    if 'badJoint' in rows:
        check('badJoint',joints=2,mounts=2)
        assert 'Unmapped or duplicate garment joint' in text
    check('chibi',head=2.7,body=.3,leg=.6)
    check('restore',head=1,body=1,leg=1,joints=2,mounts=2)
    check('clean',mounts=0,joints=0,blocks=0,hidden=0)
    check('finish',mounts=2,joints=2)
    if rows['start']['packs']>0:
        assert rows['pack']['mounts']+rows['pack']['joints']>0
    if 'switched' in rows:
        check('switched',mounts=0,joints=0)
        check('returned',mounts=2,joints=2)
    print('PASS',filename,len(rows),'observations',rows['start'])
if __name__=='__main__':
    if len(sys.argv)==1:raise SystemExit('usage: verify-wardrobe.py PLAYER_LOG ...')
    for path in sys.argv[1:]:verify(path)
