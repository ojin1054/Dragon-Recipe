from pathlib import Path
import json,sys
import numpy as np
from PIL import Image, ImageDraw,ImageFont
root=Path(__file__).resolve().parents[2]; src=root/'.utmp/CockatriceSculpt'
out=root/'Builds/NamedMonsters/Cockatrice'
d=json.loads((src/'geometry.json').read_text());atlas=np.array(Image.open(src/'Stonefeather.png'));h,w=atlas.shape[:2]
pts=np.concatenate([p['v'] for p in d['parts']]);uv=np.concatenate([p['uv'] for p in d['parts']]);joints=np.concatenate([p['j'] for p in d['parts']]);weights=np.concatenate([p['w'] for p in d['parts']])
indices=[];off=0
for p in d['parts']:indices.extend(np.array(p['idx']).reshape(-1,3)+off);off+=len(p['v'])
indices=np.array(indices);bones=d['bones'];cs=np.array([b['center'] for b in bones]);font=ImageFont.truetype('C:/Windows/Fonts/malgun.ttf',20)
def unit(v):return v/np.linalg.norm(v)
def rm(q):
 x,y,z,w=q
 return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def draw(camera,clip=None,f=0,scale=155,size=(520,460),center=None):
 v=pts
 if clip:
  frame=d['clips'][clip]['frames'][f];world=[];skin=[]
  for i,b in enumerate(bones):
   par=b['parent'];local=np.eye(4);local[:3,:3]=rm(frame['r'][i]);local[:3,3]=cs[i]-(cs[par] if par>=0 else 0)+frame['p'][i]
   m=local if par<0 else world[par]@local;world.append(m); n=m.copy();n[:3,3]-=m[:3,:3]@cs[i];skin.append(n)
  v=np.einsum('nijk,nk,ni->nj',np.array(skin)[joints][:,:,:3,:],np.column_stack([pts,np.ones(len(pts))]),weights)
 camera=unit(camera);right=unit(np.cross(camera,[0,1,0]));up=np.cross(right,camera)
 xy=np.stack([v@right,-v@up],1); scale=min(scale,(size[0]-18)/np.ptp(xy[:,0]),(size[1]-20)/np.ptp(xy[:,1])) if center is None else scale;xy*=scale;xy+=np.array([size[0]/2,size[1]/2])-((xy.max(0)+xy.min(0))/2 if center is None else np.array([np.dot(center,right),-np.dot(center,up)])*scale)
 zz=v@camera;depth=np.full(size[::-1],-np.inf);px=np.full((size[1],size[0],3),[237,234,226],dtype=np.uint8)
 for tri in indices:
  abc=xy[tri];a,b,c=abc; x0,y0=np.maximum(0,np.floor(abc.min(0)).astype(int));x1,y1=np.minimum(size,np.ceil(abc.max(0)).astype(int)+1)
  if x0>=x1 or y0>=y1:continue
  e=b-a;F=c-a;det=e[0]*F[1]-e[1]*F[0]
  if abs(det)<1e-7:continue
  ys,xs=np.ogrid[y0:y1,x0:x1];x=xs+.5-a[0];y=ys+.5-a[1];u=(x*F[1]-y*F[0])/det;t=(y*e[0]-x*e[1])/det
  z=zz[tri];dd=z[0]+u*(z[1]-z[0])+t*(z[2]-z[0]);region=depth[y0:y1,x0:x1];ok=(u>=0)&(t>=0)&(u+t<=1)&(dd>region)
  if not ok.any():continue
  aa,bb,cc=uv[tri];tex=aa+u[ok,None]*(bb-aa)+t[ok,None]*(cc-aa);region[ok]=dd[ok]
  px[y0:y1,x0:x1][ok]=atlas[np.clip((tex[:,1]*h).astype(int),0,h-1),np.clip((tex[:,0]*w).astype(int),0,w-1)]
 return Image.fromarray(px)
def sheet(file,panels,size,scale):
 board=Image.new('RGB',(size[0]*len(panels),size[1]+36),'#edeae2')
 for i,(label,c,clip,f) in enumerate(panels):
  board.paste(draw(c,clip,f,scale,size),(i*size[0],0));ImageDraw.Draw(board).text(((i+.5)*size[0],size[1]+12),label,anchor='mm',font=font,fill='#423d35')
 board.save(out/file,quality=94)
sheet('turnaround.jpg',[('정면',[0,0,1],None,0),('후면',[0,0,-1],None,0),('측면',[1,0,0],None,0)],(490,425),157)
sheet('movement.jpg',[('접힘',[.60,.95,1.25],'Spread',0),('펼치는 중',[.60,.95,1.25],'Spread',16),('펼침',[.60,.95,1.25],'Spread',32),('걷기',[1,.14,.45],'Walk',22)],(390,365),123)

if '--motion' in sys.argv:
 frames=[]
 for i in range(32):
  canvas=Image.new('RGB',(720,318),'#edeae2')
  for col,(name,frame,camera,label) in enumerate([
   ('Walk',i,[1,.14,.34],'걷기'),
   ('Spread' if i<16 else 'Fold',int((i%16)*32/15),[.60,.95,1.25],'날개 펼치기 · 접기')]):
   canvas.paste(draw(camera,name,frame,89,(360,278),[0,.12,-.3]),(360*col,0))
   ImageDraw.Draw(canvas).text((180+360*col,291),label,font=font,anchor='mm',fill='#423d35')
  frames.append(canvas)
 frames[0].save(out/'cockatrice-motion.webp',save_all=True,append_images=frames[1:],loop=0,duration=60,quality=85)
