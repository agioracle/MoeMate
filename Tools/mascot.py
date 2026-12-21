"""Generate the original Orbit robot as a self-contained skinned VRM 1.0."""
from math import pi,sin,cos
from pathlib import Path
import json,struct
data=bytearray()
nodes=[]
bones={}
positions=[]
views=[]
access=[]
def bone(name,parent,x,y,z=0):
    if parent:
        i=bones[parent]['node']
        nodes[i].setdefault('children',[]).append(len(nodes))
        x0,y0,z0=positions[i]
    else: x0=y0=z0=0
    bones[name]={'node':len(nodes)}
    nodes.append(dict(name=name,translation=[x-x0,y-y0,z-z0]))
    positions.append((x,y,z))
bone('hips',None,0,.56)
bone('spine','hips',0,.68)
bone('chest','spine',0,.86)
bone('neck','chest',0,1)
bone('head','neck',0,1.12)
for side,k in [('left',1),('right',-1)]:
    bone(side+'UpperLeg','hips',k*.13,.5)
    bone(side+'LowerLeg',side+'UpperLeg',k*.13,.29)
    bone(side+'Foot',side+'LowerLeg',k*.13,.09)
    bone(side+'UpperArm','chest',k*.21,.88)
    bone(side+'LowerArm',side+'UpperArm',k*.415,.88)
    bone(side+'Hand',side+'LowerArm',k*.595,.88)
def array(items,fmt='f',bounds=False):
    while len(data)%4:data.append(0)
    start=len(data)
    n=len(items[0])
    for row in items:data.extend(struct.pack('<'+str(n)+fmt,*row))
    views.append(dict(buffer=0,byteOffset=start,byteLength=len(data)-start))
    a=dict(bufferView=len(views)-1,count=len(items),componentType=5126 if fmt=='f' else 5123,type={1:'SCALAR',3:'VEC3',4:'VEC4',16:'MAT4'}[n])
    if bounds:a.update(min=list(map(min,zip(*items))),max=list(map(max,zip(*items))))
    access.append(a)
    return len(access)-1
bind=array([[1,0,0,0,0,1,0,0,0,0,1,0,-x,-y,-z,1] for x,y,z in positions])
palette=['E1EAF6','1C2443','29D5BD','FF835C','FFFFFF']
groups=[([],[],[],[]) for _ in palette]
def orb(b,c,x,y,z,w,h,d):
    p,n,j,t=groups[c]
    base=len(p)
    for r in range(13):
        a=pi*r/12
        for i in range(24):
            u=i*pi/12
            X,Y,Z=sin(a)*cos(u),cos(a),sin(a)*sin(u)
            p.append((x+w*X,y+h*Y,-z+d*Z))
            l=((X/w)**2+(Y/h)**2+(Z/d)**2)**.5
            n.append((X/w/l,Y/h/l,Z/d/l))
            j.append((bones[b]['node'],0,0,0))
            if r:
                b0=base+r*24+i
                b1=base+r*24+(i+1)%24
                t.extend((v,) for v in (b0-24,b1-24,b0,b1-24,b1,b0))
orb('hips',1,0,.57,0,.2,.14,.15)
orb('chest',0,0,.794,0,.247,.23,.19)
orb('chest',2,0,.79,-.185,.082,.082,.025)
orb('head',0,0,1.31,0,.405,.337,.33)
orb('head',1,0,1.298,-.17,.37,.251,.212)
orb('head',3,0,1.248,-.38,.035,.019,.012)
orb('head',1,0,1.68,0,.018,.11,.018)
orb('head',3,0,1.795,0,.063,.063,.063)
for s,k in [('left',1),('right',-1)]:
    orb('head',2,k*.39,1.31,0,.074,.135,.119)
    orb('head',2,k*.135,1.33,-.368,.037,.069,.017)
    orb('head',4,k*.135,1.36,-.38,.018,.02,.008)
    orb(s+'UpperArm',1,k*.315,.88,0,.155,.075,.075)
    orb(s+'LowerArm',0,k*.49,.88,0,.12,.099,.1)
    orb(s+'Hand',3,k*.625,.88,0,.09,.086,.091)
    orb(s+'UpperLeg',1,k*.13,.409,0,.081,.153,.084)
    orb(s+'LowerLeg',0,k*.13,.21,0,.099,.149,.096)
    orb(s+'Foot',2,k*.13,.094,-.043,.114,.092,.14)
primitives=[]
for m,(p,n,j,t) in enumerate(groups):
    attributes=dict(POSITION=array(p,bounds=True),NORMAL=array(n),JOINTS_0=array(j,'H'),WEIGHTS_0=array([(1,0,0,0)]*len(p)))
    primitives.append(dict(attributes=attributes,indices=array(t,'H'),material=m))
materials=[dict(name=c,pbrMetallicRoughness=dict(baseColorFactor=[(v/255)**2.2 for v in bytes.fromhex(c)]+[1],metallicFactor=0,roughnessFactor=.76)) for c in palette]
meta=dict(name='Orbit',version='1',authors=['MoeMate'],licenseUrl='https://vrm.dev/licenses/1.0/',avatarPermission='everyone',commercialUsage='corporation',allowRedistribution=True,modification='allowModificationRedistribution')
vrm=dict(specVersion='1.0',meta=meta,humanoid=dict(humanBones=bones))
doc=dict(asset=dict(version='2.0'),extensionsUsed=['VRMC_vrm'],extensions={'VRMC_vrm':vrm},scene=0,scenes=[dict(nodes=[0,len(nodes)])],nodes=nodes+[dict(mesh=0,skin=0,name='Shell')],skins=[dict(joints=list(range(len(nodes))),inverseBindMatrices=bind)],meshes=[dict(primitives=primitives)],materials=materials,accessors=access,bufferViews=views,buffers=[dict(byteLength=len(data))])
raw=json.dumps(doc).encode()
raw+=b' '*(-len(raw)%4)
blob=struct.pack('<4sIII4s',b'glTF',2,28+len(raw)+len(data),len(raw),b'JSON')+raw+struct.pack('<I4s',len(data),b'BIN\0')+data
dest=Path(__file__).resolve().parents[1]/'Assets/StreamingAssets/Orbit.vrm'
dest.parent.mkdir(exist_ok=True)
dest.write_bytes(blob)
