"""Write original VRMA gestures for local playback and integration tests."""
import json, math, struct
from pathlib import Path

def write(name, tracks, duration=3, times=None, path=None):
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
        # Finger channels are optional; keep the other sample skeletons unchanged.
        for finger in ['Thumb','Index','Middle','Ring','Little']:
            parts=['Metacarpal','Proximal','Distal'] if finger=='Thumb' else ['Proximal','Intermediate','Distal']
            parent=side+'Hand'
            for part in parts:
                key=side+finger+part
                if any(track[0]==key for track in tracks):
                    bone(key,parent,.03*k,0)
                    parent=key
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
        elif axis=='rotation':
            def mul(a,b):
                x,y,z,w=a; X,Y,Z,W=b
                return (w*X+x*W+y*Z-z*Y,w*Y-x*Z+y*W+z*X,w*Z+x*Y-y*X+z*W,w*W-x*X-y*Y-z*Z)
            rows=[]
            for x,y,z in values:
                def q(a,k):
                    v=[0,0,0,math.cos(math.radians(a)*.5)]
                    v[k]=math.sin(math.radians(a)*.5)
                    return v
                # Unity's Euler order is Z, X, Y. Convert the authored normalized pose to glTF.
                x,y,z,w=mul(mul(q(y,1),q(x,0)),q(z,2))
                rows.append([x,-y,-z,w])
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
        samplers.append(dict(input=accessor([[t] for t in (times if times is not None else [duration*i/(len(rows)-1) for i in range(len(rows))])]),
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
    path=Path(path) if path is not None else Path('Samples/Motions')/(name+'.vrma')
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

# Original keyframes, informed by observing the reference's supported forearms and
# five-second alternating kick. No reference animation is read by this generator.
# Sample the authored sine at 16 Hz for smooth rotation interpolation. Four kicks
# and two head-tilt cycles share a closed 20-second hold after the 1.3-second entry.
entry=[0,.24,.55,.95]
lean_times=entry+[1.3+i/16 for i in range(321)]
lean=[]
def lean_track(key,start,target):
    rows=[]
    for t in lean_times:
        pose=target(max(0,t-1.3)) if callable(target) else target
        a=min(1,t/1.3);a=a*a*(3-2*a)
        rows.append(tuple(s+(v-s)*a for s,v in zip(start,pose)))
    lean.append((key,'rotation',rows))
lean_track('hips',(0,0,0),(87,42,0))
lean_track('spine',(0,0,0),(-24,1,-1))
lean_track('chest',(0,0,0),(-26,3,-4))
lean_track('neck',(0,0,0),(-15.75,.35,.6))
def lean_head(t):
    # Ten-second supported head tilt, with a small coupled nod. The second
    # harmonic eases into the tilted hold without making the neck sway.
    phase=math.pi*t/5
    tilt=.5-.5*math.cos(phase)+.11*math.sin(phase)**2
    return (-19.8-3.4*tilt,-23.5-.4*tilt*tilt,2+9.6*tilt)
lean_track('head',(0,0,0),lean_head)
for side,k in [('left',1),('right',-1)]:
    left=k==1
    lean_track(side+'UpperArm',(0,5*k,64*k),(-19,22,70) if left else (-21,-27,-66))
    lean_track(side+'LowerArm',(0,8*k,0),(-2,107,-8) if left else (-22,-103,6))
    lean_track(side+'Hand',(0,0,0),(-5,0,3) if left else (-23,1,-3))
    lean_track(side+'UpperLeg',(-82,3*k,0),(-7,2*k,4 if left else -1))
    # Alternate at half a cycle. Keep the hips and upper legs planted while the
    # knees provide the swing; feet stay pointed rather than being pulled back.
    bend,swing=(92.75,15.25) if left else (90.5,18.5)
    lean_track(side+'LowerLeg',(78,0,0),lambda t,k=k:(bend+swing*k*math.cos(2*math.pi*t/5),-3*k,-2*k))
    lean_track(side+'Foot',(0,3*k,0),(39,9*k,10*k))
    for finger,spread in [('Index',4),('Middle',0),('Ring',-4),('Little',-8)]:
        for part,curl in [('Proximal',64),('Intermediate',88),('Distal',55)]:
            lean_track(side+finger+part,(0,0,0),(0,spread*k if part=='Proximal' else 0,curl*k))
    for part,pose in [('Metacarpal',(2,-15*k,6*k)),('Proximal',(0,-23*k,0)),('Distal',(0,-14*k,0))]:
        lean_track(side+'Thumb'+part,(0,0,0),pose)
write('WindowLean',lean,duration=21.3,times=lean_times)
resource=Path('Packages/com.moemate.vrm/Runtime/Resources/MoeMate/WindowLean.bytes')
resource.parent.mkdir(parents=True,exist_ok=True)
resource.write_bytes(Path('Samples/Motions/WindowLean.vrma').read_bytes())
