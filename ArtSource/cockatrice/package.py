"""Package the sculpt and sampled joint motion as a textured glTF 2.0 skin."""
import json,struct
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[2];src=root/'.utmp/CockatriceSculpt'
out=root/'Builds/NamedMonsters/Cockatrice';out.mkdir(parents=True,exist_ok=True)
data=json.loads((src/'geometry.json').read_text());bones=data['bones'];parts=data['parts'];clips=data['clips']
g=dict(asset={'version':'2.0'},scene=0,scenes=[{'nodes':[0,len(bones)]}],nodes=[],meshes=[],materials=[],skins=[],animations=[],buffers=[],bufferViews=[],accessors=[])
buf=bytearray()
def view(b):
 while len(buf)%4:buf.append(0)
 i=len(g['bufferViews']);g['bufferViews'].append(dict(buffer=0,byteOffset=len(buf),byteLength=len(b)));buf.extend(b);return i
def arr(a,typ,dtype='<f4'):
 a=np.ascontiguousarray(a,dtype=dtype)
 v=dict(bufferView=view(a.tobytes()),count=len(a),componentType={'<f4':5126,'<u2':5123,'<u4':5125}[dtype],type=typ)
 if typ in ['VEC3','SCALAR']:v.update(min=a.reshape(len(a),-1).min(0).tolist(),max=a.reshape(len(a),-1).max(0).tolist())
 g['accessors'].append(v);return len(g['accessors'])-1
cs=np.array([b['center'] for b in bones]);sign=[1,1,-1];bind=[]
for i,b in enumerate(bones):
 p=b['parent'];t=cs[i]-(cs[p] if p>=0 else 0);g['nodes'].append(dict(name=b['name'],translation=(t*sign).tolist()))
 if p>=0:g['nodes'][p].setdefault('children',[]).append(i)
 m=np.eye(4);m[:3,3]=-cs[i]*sign;bind.append(m.T.flatten())
g['nodes'].append(dict(name='Stonefeather Cockatrice',mesh=0,skin=0))
g['skins'].append(dict(joints=list(range(len(bones))),skeleton=0,inverseBindMatrices=arr(bind,'MAT4')))
vert=[];norm=[];uv=[];jn=[];wt=[];idx=[]
for p in parts:
 idx.extend(np.array(p['idx']).reshape(-1,3)[:,::-1].flatten()+len(vert));vert+=p['v'];norm+=p['n'];uv+=p['uv'];jn+=p['j'];wt+=p['w']
g['meshes']=[dict(primitives=[dict(attributes=dict(POSITION=arr(np.array(vert)*sign,'VEC3'),NORMAL=arr(np.array(norm)*sign,'VEC3'),TEXCOORD_0=arr(uv,'VEC2'),JOINTS_0=arr(jn,'VEC4','<u2'),WEIGHTS_0=arr(wt,'VEC4')),indices=arr(idx,'SCALAR','<u4'),material=0)])]
g['images']=[dict(mimeType='image/png',bufferView=view((src/'Stonefeather.png').read_bytes()))];g['textures']=[dict(source=0)]
g['materials']=[dict(name='Painted plumage',doubleSided=True,pbrMetallicRoughness=dict(baseColorTexture={'index':0},metallicFactor=0,roughnessFactor=.85))]
for name,clip in clips.items():
 channels=[];samplers=[];frames=clip['frames'];time=arr(np.linspace(0,clip['duration'],len(frames)),'SCALAR')
 for i,b in enumerate(bones):
  for prop,field,typ in [('rotation','r','VEC4'),('translation','p','VEC3')]:
   a=np.array([f[field][i] for f in frames])
   if np.allclose(a,[0,0,0,1] if field=='r' else [0,0,0]):continue
   a=a*[-1,-1,1,1] if field=='r' else a*sign+g['nodes'][i]['translation']
   samplers.append(dict(input=time,output=arr(a,typ),interpolation='LINEAR'));channels.append(dict(sampler=len(samplers)-1,target=dict(node=i,path=prop)))
 g['animations'].append(dict(name=name,channels=channels,samplers=samplers))
while len(buf)%4:buf.append(0)
g['buffers']=[dict(byteLength=len(buf))];j=json.dumps(g,separators=(',',':')).encode();j+=b' '*(-len(j)%4)
(out/'Stonefeather-Cockatrice.glb').write_bytes(struct.pack('<4sII',b'glTF',2,28+len(j)+len(buf))+struct.pack('<I4s',len(j),b'JSON')+j+struct.pack('<I4s',len(buf),b'BIN\0')+buf)
# Only glTF reflects Z. Undo its winding reversal for the original Unity coordinates.
# Flat streams for Unity's JsonUtility; bone tracks are relative to bind position.
flat=lambda a:np.asarray(a).ravel().tolist()
u=dict(names=[b['name'] for b in bones],parents=[b['parent'] for b in bones],centers=flat(cs),vertices=flat(vert),normals=flat(norm),uv=flat(uv),joints=flat(jn),weights=flat(wt),indices=np.asarray(idx).reshape(-1,3)[:,::-1].ravel().tolist(),clips=[])
for name,c in clips.items():u['clips'].append(dict(name=name,duration=c['duration'],frames=len(c['frames']),rot=flat([f['r'] for f in c['frames']]),pos=flat([f['p'] for f in c['frames']])))
(src/'unity.json').write_text(json.dumps(u,separators=(',',':')))
print(len(vert),'vertices',len(idx)//3,'triangles',len(bones),'bones',list(clips))

