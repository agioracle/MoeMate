"""Generate redistributable textured VRM fixtures from the original Orbit geometry."""
import binascii,json,struct,zlib
from pathlib import Path

root=Path(__file__).resolve().parents[1]
raw=(root/'Assets/StreamingAssets/Orbit.vrm').read_bytes()
length=struct.unpack_from('<I',raw,12)[0]
doc=json.loads(raw[20:20+length]);binary=bytearray(raw[28+length:])
# VRM 0.x uses the opposite horizontal basis from this VRM 1.0 source.
# Convert geometry, local transforms and inverse binds together.
converted=set()
for mesh in doc['meshes']:
    for primitive in mesh['primitives']:
        for semantic in ['POSITION','NORMAL']:
            index=primitive['attributes'].get(semantic)
            if index is None or index in converted:continue
            converted.add(index);accessor=doc['accessors'][index];view=doc['bufferViews'][accessor['bufferView']]
            offset=view.get('byteOffset',0)+accessor.get('byteOffset',0);stride=view.get('byteStride',12)
            for i in range(accessor['count']):
                at=offset+i*stride;x,y,z=struct.unpack_from('<3f',binary,at);struct.pack_into('<3f',binary,at,-x,y,-z)
            for axis in (0,2):
                if 'min' in accessor and 'max' in accessor:accessor['min'][axis],accessor['max'][axis]=-accessor['max'][axis],-accessor['min'][axis]
for node in doc['nodes']:
    if 'translation' in node:node['translation']=[-node['translation'][0],node['translation'][1],-node['translation'][2]]
    if 'rotation' in node:node['rotation']=[-node['rotation'][0],node['rotation'][1],-node['rotation'][2],node['rotation'][3]]
for skin in doc['skins']:
    accessor=doc['accessors'][skin['inverseBindMatrices']];view=doc['bufferViews'][accessor['bufferView']]
    offset=view.get('byteOffset',0)+accessor.get('byteOffset',0);sign=(-1,1,-1,1)
    for i in range(accessor['count']):
        at=offset+i*64;matrix=struct.unpack_from('<16f',binary,at)
        struct.pack_into('<16f',binary,at,*[matrix[col*4+row]*sign[row]*sign[col] for col in range(4) for row in range(4)])
def png(side,color):
    def chunk(kind,data):
        return struct.pack('>I',len(data))+kind+data+struct.pack('>I',binascii.crc32(kind+data)&0xffffffff)
    pixels=b''.join(b'\0'+b''.join(bytes(tuple(max(0,c-(4 if (x//16+y//16)%2 else 0)) for c in color)+(255,)) for x in range(side)) for y in range(side))
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',side,side,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(pixels))+chunk(b'IEND',b'')
def embed(data):
    binary.extend(b'\0'*(-len(binary)%4));offset=len(binary);binary.extend(data)
    doc['bufferViews'].append(dict(buffer=0,byteOffset=offset,byteLength=len(data)))
    return len(doc['bufferViews'])-1
colors=[tuple(round(max(0,min(1,c))**(1/2.2)*255) for c in m['pbrMetallicRoughness']['baseColorFactor'][:3]) for m in doc['materials']]
images=[png(256,color) for color in colors]+[(root/'Native/macOS/Orbit.png').read_bytes()]
doc['images']=[dict(bufferView=embed(image),mimeType='image/png') for image in images]
doc['samplers']=[dict(magFilter=9729,minFilter=9729,wrapS=10497,wrapT=10497)]
doc['textures']=[dict(source=n,sampler=0) for n in range(len(images))]
for index,material in enumerate(doc['materials']):
    material['pbrMetallicRoughness']['baseColorTexture']=dict(index=index)
    material['pbrMetallicRoughness']['baseColorFactor']=[1,1,1,1]
vrm=doc['extensions'].pop('VRMC_vrm')
doc['extensions']['VRM']=dict(exporterVersion='MoeMate sample generator',specVersion='0.0',
    meta=dict(title='Orbit Classic',version='1',author='MoeMate contributors',texture=len(colors),
        allowedUserName='Everyone',violentUssageName='Allow',sexualUssageName='Disallow',
        commercialUssageName='Allow',licenseName='Other',otherLicenseUrl='https://opensource.org/license/mit'),
    humanoid=dict(humanBones=[dict(bone=name,node=value['node'],useDefaultValues=True) for name,value in vrm['humanoid']['humanBones'].items()]),
    firstPerson=dict(firstPersonBone=vrm['humanoid']['humanBones']['head']['node'],lookAtTypeName='Bone'),
    blendShapeMaster=dict(blendShapeGroups=[]),secondaryAnimation=dict(boneGroups=[],colliderGroups=[]),
    materialProperties=[dict(name=m['name'],shader='VRM/UnlitTexture',renderQueue=2000,
        floatProperties={},vectorProperties={'_Color':m['pbrMetallicRoughness']['baseColorFactor'],'_MainTex':[0,0,1,1]},
        textureProperties={'_MainTex':index},keywordMap={},tagMap={}) for index,m in enumerate(doc['materials'])])
doc['extensionsUsed']=['VRM'];doc['asset']['generator']='MoeMate original sample generator'
binary.extend(b'\0'*(-len(binary)%4));doc['buffers'][0]['byteLength']=len(binary)
encoded=json.dumps(doc,separators=(',',':')).encode();encoded+=b' '*(-len(encoded)%4)
result=struct.pack('<4sIII4s',b'glTF',2,28+len(encoded)+len(binary),len(encoded),b'JSON')+encoded+struct.pack('<I4s',len(binary),b'BIN\0')+binary
target=root/'Samples/Characters/OrbitClassic.vrm';target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(result)
print(target.relative_to(root))
