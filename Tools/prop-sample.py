"""Generate a self-contained static GLB with two materials, no third-party assets."""
import math,struct,json,pathlib
from math import pi,sin,cos
binary=bytearray()
views=[]
access=[]
def store(rows,fmt='f'):
    start=len(binary)
    for row in rows: binary.extend(struct.pack('<'+fmt*len(row),*row))
    views.append(dict(buffer=0,byteOffset=start,byteLength=len(binary)-start))
    while len(binary)%4:binary.append(0)
    access.append(dict(bufferView=len(views)-1,componentType=5126 if fmt=='f' else 5123,
        count=len(rows),type='SCALAR' if fmt=='H' else 'VEC3',
        min=list(map(min,zip(*rows))),max=list(map(max,zip(*rows)))))
    return len(access)-1
primitives=[]
for glaze in (0,1):
    positions=[];normals=[];indices=[]
    for i in range(49):
        u=i*2*pi/48
        for j in range(17):
            v=j*2*pi/16 if not glaze else -.25+.11*sin(9*u)+j*3.55/16
            r=.34+.016*glaze
            x=(.66+r*cos(v))*cos(u); z=(.66+r*cos(v))*sin(u); y=r*sin(v)
            def tilt(x,y,z):return [x,.8*y+.6*z,-.6*y+.8*z]
            positions.append(tilt(x,y,z))
            normals.append(tilt(cos(v)*cos(u),sin(v),cos(v)*sin(u)))
            if i and j:
                p=i*17+j
                indices.extend((k,) for k in [p-18,p-17,p,p-18,p,p-1])
    primitives.append(dict(attributes=dict(POSITION=store(positions),NORMAL=store(normals)),indices=store(indices,'H'),material=glaze))
doc=dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=[0])],nodes=[dict(name='Berry ring',mesh=0)],
    meshes=[dict(primitives=primitives)],buffers=[dict(byteLength=len(binary))],bufferViews=views,accessors=access,
    materials=[dict(pbrMetallicRoughness=dict(baseColorFactor=c,metallicFactor=0,roughnessFactor=.5)) for c in ([.91,.44,.12,1],[.96,.14,.38,1])])
buf=json.dumps(doc,separators=(',',':')).encode()
buf+=b' '*(-len(buf)%4)
path=pathlib.Path('Samples/Props/BerryRing.glb')
path.parent.mkdir(parents=True,exist_ok=True)
path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(buf)+len(binary),len(buf),b'JSON')+buf+struct.pack('<I4s',len(binary),b'BIN\0')+binary)
