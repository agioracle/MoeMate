#!/usr/bin/env python3
"""MoeMate data packs. Python 3.10+, standard library, no Unity project required."""
import base64, argparse, copy, hashlib, html, io, json, math, os, re, struct, sys, tempfile, wave, zipfile
from pathlib import Path

SUPPORT=Path.home()/'Library/Application Support'
def profile_root():
    stable=SUPPORT/'org.moemate.desktop'
    legacy=SUPPORT/'MoeMate/MoeMate'
    def saved(folder):return any((folder/n).is_file() for n in ('desktop.json','desktop.json.bak'))
    return legacy if not saved(stable) and saved(legacy) else stable

ROOT=profile_root()/'Packs'
EXT={'model':'.vrm','motion':'.vrma','voice':'.wav','accessory':'.glb','garment':'.glb'}
BONES='Head Neck Chest Spine Hips LeftHand RightHand LeftFoot RightFoot LeftShoulder RightShoulder'.split()
EVENTS='hello head hand left right shoulder drag release food toy sleep wake dance seat walk idle bubbleOpen bubbleClose randomStream alarm alarmStream chat chatStream minecraft minecraftStream menuStartup menuOpen menuClose menuButton menuToggle menuSlider menuDropdown'.split()
LIMIT=256*1024*1024

def require(condition,message):
    if not condition: raise ValueError(message)

def digest(data):return hashlib.sha256(data).hexdigest()

def unique(pairs):
    result=dict(pairs)
    require(len(pairs)==len(result),'duplicate field')
    return result

def parse(raw):
    return json.loads(raw,object_pairs_hook=unique,parse_constant=lambda x:require(False,'invalid number'))

def version(value):
    require(re.fullmatch(r'(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}',value),'expected x.y.z')
    return tuple(map(int,value.split('.')))

def identifier(key):
    require(re.fullmatch(r'[a-z][a-z0-9.-]{1,62}',key),'bad ID')

def manifest(m):
    fields={'schema','id','version','minEngine','kind','entry','sha256','author','source','license','permissions','requires','bone','scene'}
    require(set(m)==fields and m['schema']==1,'invalid manifest')
    identifier(m['id'])
    version(m['version'])
    require(version(m['minEngine'])<=(1,1,0),'newer pack engine required')
    kind=m['kind']
    require(kind in EXT and m['permissions']==[kind],'invalid capability')
    path=m['entry']
    if kind=='voice' and path=='voices.mmv':
        require(version(m['minEngine'])>=(1,1,0),'voice set needs 1.1.0')
    else:
        require(re.fullmatch(r'[A-Za-z0-9_-]{1,80}'+re.escape(EXT[kind]),path),'bad entry')
        if kind=='voice':require(path[:-4] in EVENTS,'unknown voice event')
    require(m['bone'] in (BONES if kind=='accessory' else ['']),'unknown anchor')
    require(m['scene']=='all' or kind!='model' and re.fullmatch('[a-f0-9]{64}',m['scene']),'bad scene')
    require(re.fullmatch('[a-f0-9]{64}',m['sha256']),'bad hash')
    for key in ['author','source','license']:
        require(m[key].strip() and len(m[key])<=200 and m[key].isprintable(),'invalid '+key)
    require(isinstance(m['requires'],dict) and len(m['requires'])<=32,'bad dependencies')
    for key,v in m['requires'].items():identifier(key);version(v)

def voice_set(blob,folder=None):
    """A self-contained voice set. Read only manifest-declared files, never extract paths."""
    require(len(blob)<=(131072 if folder else 24*1024*1024),'voice manifest too large')
    doc=parse(blob)
    require(set(doc)==({'version','rules'} if folder else {'version','rules','files'}) and doc['version']==1,'bad voices.json')
    require(type(doc['rules']) is list and 0<len(doc['rules'])<=128,'voice rule count')
    files={};total=0
    for row in doc['rules']:
        require(set(row)<=set('trigger file weight chance enabled state style personality volume cooldown layer'.split()),'unknown rule field')
        require(row['trigger'] in EVENTS,'unknown voice event')
        for key,lo,hi in [('chance',0,100),('weight',1,100),('volume',0,1),('cooldown',0,86400)]:
            if key in row:require(type(row[key]) in ((int,) if key in ('weight','chance') else (int,float)) and lo<=row[key]<=hi,'invalid '+key)
        for key in ('layer','enabled'):
            if key in row:require(type(row[key]) is bool,'invalid '+key)
        for key,allowed in [('state','Idle Drag Seat Walk Sleep Dance'),('personality','Balanced Playful Quiet Shy'),('style','standard masculine')]:
            require(row.get(key,'') in ['']+allowed.split(),'invalid '+key)
        name=row['file']
        require(type(name) is str and name.lower().endswith('.wav') and len(name)<=150 and name.isprintable() and not any(c in name for c in '/\\:'),'invalid voice name')
        if name in files:continue
        if folder:
            p=folder/name
            require(p.is_file() and not p.is_symlink() and p.stat().st_size<=2097152,'invalid voice source')
            raw=p.read_bytes()
        else:raw=base64.b64decode(doc['files'][name],validate=True)
        total+=len(raw)
        require(total<=16777216 and raw.startswith(b'RIFF'),'invalid voice data')
        validate('voice',raw)
        files[name]=raw
    if folder is None:require(set(doc['files'])==set(files),'unexpected voice asset')
    return doc['rules'],files

def source_data(kind,path):
    if kind=='voice' and path.name=='voices.json':
        require(path.stat().st_size<=131072,'manifest too large')
        rules,files=voice_set(path.read_bytes(),path.parent)
        return b'MMV1\n'+json.dumps(dict(version=1,rules=rules,files={k:base64.b64encode(v).decode() for k,v in files.items()}),
                                     ensure_ascii=False,sort_keys=True,separators=(',',':')).encode()
    require(path.suffix.lower()==EXT[kind],'invalid type')
    return path.read_bytes()

def validate(kind,data):
    if kind=='voice':
        if data.startswith(b'MMV1\n'):return voice_set(data[5:])
        require(len(data)<=2097152,'voice over 2 MiB')
        with wave.open(io.BytesIO(data),'rb') as w:
            require(w.getsampwidth()==2 and w.getnchannels() in (1,2) and 8000<=w.getframerate()<=48000 and
                    0<w.getnframes()<=10*w.getframerate(),'expected PCM16 voice <=10 s')
            require(len(w.readframes(w.getnframes()))==w.getnframes()*w.getnchannels()*2,'truncated PCM')
        return
    magic,v,total,n,tag=struct.unpack_from('<4sIII4s',data)
    require((magic,v,total,tag)==(b'glTF',2,len(data),b'JSON') and n<=16*1024*1024,'invalid GLB')
    doc=parse(data[20:20+n])
    count,tag=struct.unpack_from('<I4s',data,20+n)
    require(tag==b'BIN\0' and count+28+n==len(data) and doc['asset']['version']=='2.0','invalid binary')
    require(len(doc['buffers'])==1 and doc['buffers'][0]['byteLength']<=count,'bad buffer')
    require(not any('uri' in x for x in doc['buffers']+doc.get('images',[])),'external resource')
    for view in doc['bufferViews']:
        off=view.get('byteOffset',0)
        require(0<=off<=off+view['byteLength']<=count,'invalid buffer view')
    ext=doc.get('extensions',{})
    parents={}
    for i,node in enumerate(doc['nodes']):
        for j in node.get('children',[]):
            require(type(j) is int and 0<=j<len(doc['nodes']) and j not in parents,'invalid hierarchy')
            parents[j]=i
    for i in parents:
        for depth in range(128 if kind in ('model','motion') else 64):
            if i not in parents:break
            i=parents[i]
        else:raise ValueError('hierarchy cycle or excessive depth')
    nodes=doc['nodes']
    require(nodes and len(nodes)<=65536,'bad node count')
    if kind=='model':
        require('VRM' in ext or 'VRMC_vrm' in ext,'not VRM')
        require(doc.get('meshes') and (ext.get('VRM') or ext.get('VRMC_vrm'))['humanoid']['humanBones'],'missing humanoid')
    elif kind=='motion':
        require('VRMC_vrm_animation' in ext and doc.get('animations'),'not VRMA')
    else:
        require(len(data)<=16777216 and n<=2097152 and len(nodes)<=256 and 0<len(doc['meshes'])<=64 and
                not doc.get('animations') and 'VRM' not in ext and 'VRMC_vrm' not in ext and
                bool(doc.get('skins'))==(kind=='garment'),'incorrect GLB kind')
        require(len(doc.get('images',[]))<=16 and sum(a['count'] for a in doc['accessors'])<=2000000 and
                all(a['count']>=0 and 'sparse' not in a for a in doc['accessors']),'unsupported geometry')
        for skin in doc.get('skins',[]):
            require(all(type(i) is int and 0<=i<len(nodes) for i in skin['joints']),'bad joint index')
            names=[nodes[i]['name'].lower() for i in skin['joints']]
            valid={name.lower() for name in BONES}|{'upperchest','jaw','lefteye','righteye'}
            for side in ('left','right'):
                valid.update(side+x for x in ('upperleg','lowerleg','upperarm','lowerarm','toes'))
                valid.update(side+finger+joint for finger in ('thumb','index','middle','ring','little') for joint in ('proximal','intermediate','distal'))
            require(set(names)<=valid,'unrecognized humanoid joint')
            require(names and len(set(names))==len(names),'duplicate garment bones')
    return doc,28+n

def thumbnail(m,data,parsed):
    if m['kind']=='voice' and parsed:
        data=next(iter(parsed[1].values()))
        parsed=None
    points=[]
    if parsed:
        doc,start=parsed
        for mesh in doc.get('meshes',[]):
            for part in mesh['primitives']:
                a=doc['accessors'][part['attributes']['POSITION']]
                require(a['type']=='VEC3' and a['componentType']==5126,'unsupported POSITION')
                if 'bufferView' not in a:continue
                view=doc['bufferViews'][a['bufferView']]
                offset=start+view.get('byteOffset',0)+a.get('byteOffset',0)
                for j in range(0,a['count'],max(1,a['count']//1000)):
                    x,y,z=struct.unpack_from('<fff',data,offset+j*view.get('byteStride',12))
                    if all(map(math.isfinite,(x,y,z))):points.append((x+.25*z,-y+.25*z))
                    if len(points)>=5000:break
                if len(points)>=5000:break
            if len(points)>=5000:break
        if not points:
            points=[(i,node.get('translation',[0,0,0])[1]) for i,node in enumerate(doc['nodes'][:128])]
    else:
        with wave.open(io.BytesIO(data),'rb') as w:
            samples=struct.unpack('<'+'h'*w.getnframes()*w.getnchannels(),w.readframes(w.getnframes()))
            points=[(i,y) for i,y in enumerate(samples[::max(1,len(samples)//600)])]
    require(points,'empty geometry')
    xs,ys=zip(*points)
    def axis(vals):return (min(vals)+max(vals))/2,max(vals)-min(vals)
    x,w=axis(xs);y,h=axis(ys)
    sx=200/max(w,.0001);sy=154/max(h,.0001)
    if m['kind']!='voice':sx=sy=min(sx,sy)
    dots=''.join(f'<circle cx="{128+(a-x)*sx:.1f}" cy="{92+(b-y)*sy:.1f}" r="1.5"/>' for a,b in points)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="220"><rect width="256" height="220" fill="#172139"/><g fill="#7de3d5">{dots}</g><text x="10" y="201" fill="white">{html.escape(m["id"][:25])}</text></svg>').encode()

def checked(path):
    require(path.suffix=='.moepack' and path.stat().st_size<=LIMIT+1048576,'expected .moepack')
    with zipfile.ZipFile(path) as z:
        require(all(item.compress_type==zipfile.ZIP_STORED and not item.flag_bits&1 and
                    item.compress_size==item.file_size and item.external_attr>>28!=10 for item in z.infolist()),'not a plain data pack')
        require(len(z.infolist())==3 and z.getinfo('manifest.json').file_size<=16384,'bad manifest size')
        m=parse(z.read('manifest.json'))
        manifest(m)
        require(set(z.namelist())=={'manifest.json','preview.svg',m['entry']},'unexpected entry')
        require(z.getinfo(m['entry']).file_size<=LIMIT and z.getinfo('preview.svg').file_size<=512000,'oversized')
        data=z.read(m['entry'])
        require(digest(data)==m['sha256'],'hash mismatch')
        require((m['entry']=='voices.mmv')==data.startswith(b'MMV1\n'),'voice container mismatch')
        preview=thumbnail(m,data,validate(m['kind'],data))
        require(z.read('preview.svg')==preview,'modified thumbnail')
        return m,data,preview

def graph(items):
    require(len(items)<=128,'catalog full')
    by_id={m['id']:m for m in items}
    require(len(by_id)==len(items),'duplicate ID')
    seen=set()
    def visit(key,path):
        require(key not in path,'dependency cycle')
        if key in seen:return
        m=by_id[key]
        for child,v in m['requires'].items():
            require(child in by_id and version(by_id[child]['version'])>=version(v),'missing dependency '+child)
            dep=by_id[child]
            require(dep['scene'] in ('all',m['scene']),'wrong scene')
            require(not m['enabled'] or dep['enabled'],'disabled dependency')
            visit(child,path|{key})
        seen.add(key)
    for k in by_id:visit(k,set())

def atomic(path,data):
    with tempfile.NamedTemporaryFile(dir=path.parent,delete=False) as out:
        out.write(data);out.flush();os.fsync(out.fileno())
    try:os.replace(out.name,path)
    finally:Path(out.name).unlink(missing_ok=True)

def catalog(root,args):
    path=root/'catalog.json'
    backup=root/'previous.json'
    old=path.read_bytes() if path.exists() else b'{"schema":1,"packs":[]}'
    db=parse(backup.read_bytes() if args.action=='rollback' else old)
    require(db['schema'] in (0,1),'unsupported catalog')
    items=db['packs']
    if db['schema']==0:
        for m in items:
            m.setdefault('scene','all');m.setdefault('enabled',False)
        db['schema']=1
    staged=None
    cmd=args.action
    if cmd in ('install','update'):
        m,data,_=checked(Path(args.target))
        if getattr(args,'approved',None) is not None:require(m==args.approved,'package changed')
        require(args.grant==m['kind'],'grant required: '+m['kind'])
        prior=next((x for x in items if x['id']==m['id']),None)
        if cmd=='install':
            require(not prior,'duplicate ID')
            m['enabled']=True;items.append(m)
        else:
            require(prior and version(m['version'])>version(prior['version']) and prior['kind']==m['kind'],'invalid upgrade')
            m.update(enabled=prior['enabled'],scene=prior['scene'])
            if m['kind']=='accessory':m['bone']=prior['bone']
            items[items.index(prior)]=m
        if getattr(args,'subscription',None):
            db.setdefault('subscriptions',{})[m['id']]=args.subscription
        else:db.get('subscriptions',{}).pop(m['id'],None)
        staged=m,data
    elif cmd in ('enable','disable','remove','move','bind'):
        match=next((x for x in items if x['id']==args.target),None)
        require(match,'unknown ID')
        if cmd in ('enable','disable'):match['enabled']=cmd=='enable'
        elif cmd=='bind':match['scene']=args.value.lower()
        else:
            if cmd=='remove':db.get('subscriptions',{}).pop(args.target,None)
            items.remove(match)
            if cmd=='move':
                require(0<=int(args.value)<=len(items),'index out of range')
                items.insert(int(args.value),match)
    elif cmd=='list':
        print(json.dumps(db,indent=2));return
    graph(items)
    for m in items:
        require(type(m['enabled']) is bool,'bad state')
        manifest({k:v for k,v in m.items() if k!='enabled'})
        if staged and m is staged[0]:continue
        obj=root/'objects'/m['sha256']/m['id']/m['entry']
        require(obj.stat().st_size<=LIMIT and digest(obj.read_bytes())==m['sha256'],'damaged object')
    if staged:
        m,data=staged
        dest=root/'objects'/m['sha256']/m['id']/m['entry']
        dest.parent.mkdir(parents=True,exist_ok=True)
        atomic(dest,data)
    blob=json.dumps(db,ensure_ascii=False).encode()
    require(len(blob)<=1048576,'catalog too large')
    atomic(backup,old);atomic(path,blob)
    print(cmd,'OK',len(items))

def probe(path):
    with path.open('rb') as f:head=f.read(128)
    result=dict(container='unknown',importable=False,reason='unsupported or restricted data')
    if head.startswith(b'PK\x03\x04'):
        result['container']='archive'
        require(path.stat().st_size<=LIMIT+1048576,'archive too large')
        with zipfile.ZipFile(path) as z:
            entries=z.infolist()
            require(len(entries)<=256,'too many entries')
            result['encrypted']=any(x.flag_bits&1 for x in entries)
            result['executable']=any(Path(x.filename).suffix.lower() in ('.cs','.dll','.dylib','.js','.exe','.prefab') for x in entries)
            for x in entries:
                if x.filename.lower() == 'manifest.json' and not result['encrypted'] and x.file_size<=16384:
                    meta=parse(z.read(x))
                    result['manifest']={k:meta[k] for k in ('id','version','buildTarget','minEngine','kind') if k in meta and isinstance(meta[k],str)}
    elif head.startswith((b'UnityFS\0',b'UnityRaw\0',b'UnityWeb\0')):result['container']='bundle'
    elif head.startswith(b'%YAML') and b'!u!' in head:result['container']='project'
    print(json.dumps(result))

def write_archive(m,data,output):
    if m['kind']=='voice' and data.startswith(b'MMV1\n'):
        m.update(entry='voices.mmv',minEngine='1.1.0')
    m.update(schema=1,sha256=digest(data))
    m.setdefault('minEngine','1.0.0');m.setdefault('scene','all');m.setdefault('requires',{})
    m.setdefault('permissions',[m['kind']]);m.setdefault('bone','Head' if m['kind']=='accessory' else '')
    manifest(m)
    thumb=thumbnail(m,data,validate(m['kind'],data))
    buf=io.BytesIO()
    with zipfile.ZipFile(buf,'w') as z:
        z.writestr('manifest.json',json.dumps(m));z.writestr(m['entry'],data);z.writestr('preview.svg',thumb)
    require(len(json.dumps(m).encode())<=16384 and len(thumb)<=512000,'metadata too large')
    atomic(output,buf.getvalue())

def inspect_asset(kind,data):
    parsed=validate(kind,data)
    facts={'bytes':len(data),'sha256':digest(data),'kind':kind}
    if kind=='voice':
        if parsed:
            facts.update(format='Voice set',rules=len(parsed[0]),files=len(parsed[1]))
            data=next(iter(parsed[1].values()))
        with wave.open(io.BytesIO(data),'rb') as w:
            facts.update(rate=w.getframerate(),channels=w.getnchannels(),duration=round(w.getnframes()/w.getframerate(),2))
    else:
        doc,_=parsed
        ext=doc.get('extensions',{})
        meshes=doc.get('meshes',[])
        triangles=0
        for mesh in meshes:
            for part in mesh['primitives']:
                if part.get('mode',4)!=4:continue
                a=part['indices'] if 'indices' in part else part['attributes']['POSITION']
                triangles+=doc['accessors'][a]['count']//3
        facts.update(meshes=len(meshes),materials=len(doc.get('materials',[])),triangles=triangles,
                     complexity='low' if triangles<=80000 else 'medium' if triangles<=120000 else 'high')
        if kind=='model':
            vrm=ext.get('VRMC_vrm') or ext['VRM']
            bones=vrm['humanoid']['humanBones']
            if isinstance(bones,list):bones={b['bone']:b for b in bones}
            require('hips' in bones and 'head' in bones,'missing hips or head')
            require(all(type(b.get('node')) is int and 0<=b['node']<len(doc['nodes']) for b in bones.values()),'invalid humanoid joint')
            facts.update(bones=len(bones),format='VRM 1.0' if 'VRMC_vrm' in ext else 'VRM 0.x',
                         springs=len(ext.get('VRMC_springBone',{}).get('springs',vrm.get('secondaryAnimation',{}).get('boneGroups',[]))))
        if kind=='motion':facts['animations']=len(doc['animations'])
    return facts,parsed

def describe(kind,raw,key):
    facts,parsed=inspect_asset(kind,raw)
    import base64
    facts['preview']=base64.b64encode(thumbnail({'id':key,'kind':kind},raw,parsed)).decode()
    return facts

def studio(request):
    """Local JSON entrypoint for the signed bridge and the editor. Never execute pack contents."""
    import contextlib
    op=request['op']
    path=Path(request.get('path',''))
    if op in ('inspect','export'):
        require(path.is_file() and not path.is_symlink() and path.stat().st_size<=LIMIT,'bad source')
        kind=request['kind']
        data=source_data(kind,path)
        facts=describe(kind,data,kind)
        if op=='inspect':return facts
        require(request.get('rights') is True,'rights confirmation required')
        require(facts['sha256']==request['expected'],'source changed')
        out=Path(request['output'])
        require(out.suffix=='.moepack' and out.resolve()!=path.resolve(),'bad output')
        m={key:request[key].strip() for key in ('id','author','license','source','version')}
        m.update(kind=kind,entry=(request.get('event','hello') if kind=='voice' else 'content')+EXT[kind],
                 bone=request.get('bone','Head') if kind=='accessory' else '',
                 requires=request.get('requires',{}))
        write_archive(m,data,out)
        return {'id':m['id'],'version':m['version']}
    if op=='review':
        m,data,_=checked(path)
        return dict(manifest=m,facts=describe(m['kind'],data,m['id']))
    root=Path(request['root'])
    root.mkdir(parents=True,exist_ok=True)
    import fcntl
    with (root/'lock').open('a') as lock:
        fcntl.flock(lock,fcntl.LOCK_EX)
        if op not in ('list','install','update','enable','disable','move','bind','remove','rollback','migrate'):
            raise ValueError('invalid operation')
        index=root/'catalog.json'
        if index.exists():require(index.stat().st_size<=1048576,'catalog too large')
        if op!='list':
            require(request.get('revision')==digest(index.read_bytes() if index.exists() else b''),'catalog changed')
            args=argparse.Namespace(action=op,target=str(path) if op in ('install','update') else request.get('id'),
                                    value=request.get('value'),grant=request.get('grant'),approved=request.get('manifest'))
            if op in ('install','update'):require(args.approved,'review required')
            with contextlib.redirect_stdout(io.StringIO()):catalog(root,args)
        raw=index.read_bytes() if index.exists() else b''
        db=parse(raw) if raw else dict(schema=1,packs=[])
        require(db['schema'] in (0,1) and len(db['packs'])<=128,'unsupported catalog')
        if db['schema']==1:
            for m in db['packs']:
                require(type(m['enabled']) is bool,'bad state')
                manifest({k:v for k,v in m.items() if k!='enabled'})
        return dict(schema=db['schema'],packs=db['packs'] if db['schema']==1 else [],
                    rollback=(root/'previous.json').exists(),revision=digest(raw))


def main():
    if sys.argv[1:]==["studio"]:
        print(json.dumps(studio(parse(sys.stdin.buffer.read(1048577))),ensure_ascii=False));return
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--root',type=Path,default=ROOT)
    sub=cli.add_subparsers(dest='action',required=True)
    make=sub.add_parser('build')
    make.add_argument('source_json',type=Path);make.add_argument('output',type=Path)
    make.add_argument('--rights-confirmed',action='store_true',required=True)
    for name in ('check','preview','probe','install','update','enable','disable','remove','move','bind','rollback','list','migrate'):
        p=sub.add_parser(name)
        if name not in ('rollback','list','migrate'):p.add_argument('target')
        if name in ('move','bind','preview'):p.add_argument('value')
        if name in ('install','update'):p.add_argument('--grant',choices=EXT)
    args=cli.parse_args()
    if args.action=='probe':return probe(Path(args.target))
    if args.action=='build':
        m=parse(args.source_json.read_bytes())
        entry=m['entry']
        require(Path(entry).name==entry and args.output.suffix=='.moepack' and
                (Path(entry).suffix==EXT[m['kind']] or m['kind']=='voice' and entry=='voices.json'),'bad path')
        source=args.source_json.parent/entry
        require(not source.is_symlink() and source.stat().st_size<=LIMIT,'bad source')
        data=source_data(m['kind'],source)
        write_archive(m,data,args.output)
        print('built',m['id'],m['sha256'])
    elif args.action in ('check','preview'):
        m,_,thumb=checked(Path(args.target))
        if args.action=='preview':
            require(Path(args.value).suffix=='.svg','expected .svg')
            atomic(Path(args.value),thumb)
        print(json.dumps(m,indent=2))
    else:
        import fcntl
        args.root.mkdir(parents=True,exist_ok=True)
        with (args.root/'lock').open('a') as lock:
            fcntl.flock(lock,fcntl.LOCK_EX)
            catalog(args.root,args)

if __name__=='__main__':
    try:main()
    except Exception as e:sys.exit('Rejected: '+str(e))
