"""Original two-joint scalloped capelet, Y up, one scene, no external files."""
from math import sin,cos,pi
from pathlib import Path
import struct,json
binary=bytearray()
views=[]
access=[]
def array(values,kind,fmt='f'):
    start=len(binary)
    for row in values: binary.extend(struct.pack('<'+fmt*len(row),*row))
    views.append(dict(buffer=0,byteOffset=start,byteLength=len(binary)-start))
    while len(binary)%4:binary.append(0)
    access.append(dict(bufferView=len(views)-1,componentType=5126 if fmt=='f' else 5123,
        type=kind,count=len(values),min=list(map(min,zip(*values))),max=list(map(max,zip(*values)))))
    return len(access)-1
primitives=[]
for layer in range(2):
    positions=[];normals=[];weights=[];indices=[]
    for i in range(65):
        u=i*pi/32
        for j in range(10):
            v=(j/9)*.91 if not layer else .91+.09*j/9
            r=.101+.158*v+.045*sin(pi*v)+.009*sin(10*u)*v
            positions.append((cos(u)*r,1.29-.25*v+.018*v*sin(10*u),(.84+.22*sin(pi*v))*sin(u)*r))
            normals.append((cos(u)*.8,.6,sin(u)*.8))
            weights.append((v,1-v,0,0))
            if i and j:
                k=i*10+j
                indices.extend((n,) for n in (k-11,k-1,k,k-11,k,k-10))
    fields=dict(POSITION=array(positions,'VEC3'),NORMAL=array(normals,'VEC3'),
        JOINTS_0=array([(0,1,0,0)]*len(weights),'VEC4','H'),WEIGHTS_0=array(weights,'VEC4'))
    primitives.append(dict(attributes=fields,indices=array(indices,'SCALAR','H'),material=layer))
bind=array([(1,0,0,0,0,1,0,0,0,0,1,0,0,-h,0,1) for h in (1.1,1.29)],'MAT4')
doc=dict(asset=dict(version='2.0'),scene=0,scenes=[dict(nodes=[0,2])],
    nodes=[dict(name='Spine',translation=[0,1.1,0],children=[1]),dict(name='Neck',translation=[0,.19,0]),dict(mesh=0,skin=0,name='Capelet')],
    skins=[dict(joints=[0,1],inverseBindMatrices=bind)],meshes=[dict(primitives=primitives)],
    buffers=[dict(byteLength=len(binary))],bufferViews=views,accessors=access,
    materials=[dict(doubleSided=True,pbrMetallicRoughness=dict(baseColorFactor=c,metallicFactor=0,roughnessFactor=.7)) for c in ([.05,.33,.58,1],[1,.65,.2,1])])
buf=json.dumps(doc,separators=(',',':')).encode()
buf+=b' '*(-len(buf)%4)
path=Path('Samples/Clothing/Capelet.glb')
path.parent.mkdir(parents=True,exist_ok=True)
path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,28+len(buf)+len(binary),len(buf),b'JSON')+buf+struct.pack('<I4s',len(binary),b'BIN\0')+binary)
