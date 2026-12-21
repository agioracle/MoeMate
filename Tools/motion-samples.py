"""Write original VRMA gestures for local playback and integration tests."""
import json, math, struct
from pathlib import Path

def write(name, tracks):
    nodes, bones, views, accessors, channels, samplers = [], {}, [], [], [], []
    data = bytearray()
    def bone(key, parent, x, y):
        if parent:
            nodes[bones[parent]['node']].setdefault('children', []).append(len(nodes))
        bones[key] = dict(node=len(nodes))
        nodes.append(dict(name=key, translation=[x,y,0]))
    bone('hips',None,0,.9)
    bone('spine','hips',0,.15)
    bone('chest','spine',0,.2)
    bone('neck','chest',0,.18)
    bone('head','neck',0,.13)
    for side,k in [('left',1),('right',-1)]:
        bone(side+'UpperLeg','hips',.09*k,-.04)
        bone(side+'LowerLeg',side+'UpperLeg',0,-.42)
        bone(side+'Foot',side+'LowerLeg',0,-.4)
        bone(side+'UpperArm','chest',.15*k,.12)
        bone(side+'LowerArm',side+'UpperArm',.26*k,0)
        bone(side+'Hand',side+'LowerArm',.24*k,0)
    def accessor(rows):
        start=len(data)
        for row in rows:
            data.extend(struct.pack('<'+'f'*len(row),*row))
        views.append(dict(buffer=0,byteOffset=start,byteLength=len(data)-start))
        accessors.append(dict(bufferView=len(views)-1,componentType=5126,count=len(rows),
                              type={1:'SCALAR',3:'VEC3',4:'VEC4'}[len(rows[0])],
                              min=list(map(min,zip(*rows))),max=list(map(max,zip(*rows)))))
        return len(views)-1
    expressions={}
    for key,axis,values in tracks:
        if axis=='height':
            rows=[[0,.9+v,0] for v in values]
        elif axis=='face':
            expressions[key]=dict(node=len(nodes))
            nodes.append(dict(name=key))
            rows=[[v,0,0] for v in values]
        else:
            rows=[]
            for angle in values:
                a=math.radians(angle)*.5
                row=[0,0,0,math.cos(a)]
                row['xyz'.index(axis)]=math.sin(a)*(1 if axis=='x' else -1)
                rows.append(row)
        target=dict(node=(expressions if axis=='face' else bones)[key]['node'],
                    path='translation' if axis in ('face','height') else 'rotation')
        channels.append(dict(sampler=len(samplers),target=target))
        samplers.append(dict(input=accessor([[3*i/(len(rows)-1)] for i in range(len(rows))]),
                             output=accessor(rows),interpolation='LINEAR'))
    ext=dict(specVersion='1.0',humanoid=dict(humanBones=bones))
    if expressions: ext['expressions']=dict(preset=expressions)
    doc=dict(asset=dict(version='2.0'),nodes=nodes,scene=0,
             scenes=[dict(nodes=[0]+[v['node'] for v in expressions.values()])],
             extensionsUsed=['VRMC_vrm_animation'],extensions=dict(VRMC_vrm_animation=ext),
             animations=[dict(channels=channels,samplers=samplers)],buffers=[dict(byteLength=len(data))],
             bufferViews=views,accessors=accessors)
    raw=json.dumps(doc,separators=(',',':')).encode()
    raw+=b' '*(-len(raw)%4)
    path=Path('Samples/Motions')/(name+'.vrma')
    path.parent.mkdir(parents=True,exist_ok=True)
    path.write_bytes(struct.pack('<4sIII4s',b'glTF',2,len(raw)+28+len(data),len(raw),b'JSON')+
                     raw+struct.pack('<I4s',len(data),b'BIN\0')+data)

write('Greeting',[('leftUpperArm','z',[65,8,-15,-10,0,12,65]),
                  ('leftLowerArm','z',[0,-57,-63,-86,-60,-47,0]),
                  ('happy','face',[0,.45,.85,.7,.85,.55,0])])
write('Curious',[('head','z',[0,9,15,6,0,-5,0]),('neck','y',[0,-10,0]),
                 ('relaxed','face',[.1,.55,.1])])
write('Doze',[('head','x',[15,18,23,25,22,17,15]),('neck','z',[6,10,6])])

# One in-place gait cycle. Each swing knee bends before heel strike.
cycle=[math.pi*i/12 for i in range(25)]
walk=[('hips','height',[.018*math.sin(t)**2 for t in cycle]),
      ('hips','z',[2*math.sin(t) for t in cycle]),
      ('spine','y',[-6*math.sin(t) for t in cycle]),
      ('chest','x',[3,4,3]),('neck','x',[-2,-3,-2]),('head','z',[0,-2,0,2,0])]
for side,k in [('left',1),('right',-1)]:
    swing=[max(0,k*math.cos(t)) for t in cycle]
    walk += [(side+'UpperLeg','x',[-k*17*math.sin(t)-21*s for t,s in zip(cycle,swing)]),
             (side+'LowerLeg','x',[4+39*s for s in swing]),
             (side+'Foot','x',[k*13*math.sin(t)-13*s for t,s in zip(cycle,swing)]),
             (side+'UpperArm','z',[k*72,k*72]),
             (side+'LowerArm','y',[k*(15+9*math.sin(t)) for t in cycle]),
             (side+'Hand','x',[k*5*math.cos(t) for t in cycle])]
write('Stroll',walk)
