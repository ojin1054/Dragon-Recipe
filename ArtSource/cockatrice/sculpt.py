"""Build the cockatrice from cross-sections traced on the three-view painting.
Coordinates in the sculpt are (lateral offset, illustration y, profile x), in pixels.
The closed wing is the bind pose. Skin weights follow the wing and leg chains.
"""
from pathlib import Path
import json, math, sys
import numpy as np
from PIL import Image
import cv2

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'.utmp/CockatriceSculpt'
OUT.mkdir(parents=True,exist_ok=True)
REF=ROOT/'Docs/Art/Cockatrice/Stonefeather-Turnaround.png'
image=np.array(Image.open(REF).convert('RGB'))
H,W=image.shape[:2]
# Extend the painted edge into the UV padding rather than sampling the paper at thin tips.
hsv=cv2.cvtColor(image,cv2.COLOR_RGB2HSV)
paper=((hsv[:,:,2]>187)&(hsv[:,:,1]<95)&(image[:,:,0].astype(int)>image[:,:,2].astype(int)+8)).astype('uint8')
contours,_=cv2.findContours(1-paper,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE)
mask=np.zeros_like(paper)
for contour in contours:
    if cv2.contourArea(contour)>12000:cv2.drawContours(mask,[contour],-1,1,-1)
_,labels=cv2.distanceTransformWithLabels(1-mask,cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL)
atlas=image.copy();atlas[mask==0]=image[mask==1][labels[mask==0]-1]
Image.fromarray(atlas).save(OUT/'Stonefeather.png',optimize=True)

def loc(p): return (np.asarray(p,dtype=float)-[0,480,1420])*[1/320,-1/320,1/320]
def unit(v):return v/max(1e-12,np.linalg.norm(v))
bones=[]; ids={}; centers=[]
def bone(name,parent,p):
    ids[name]=len(bones); centers.append(loc(p)); bones.append(dict(name=name,parent=ids.get(parent,-1),center=loc(p).tolist()));return name
bone('Body',None,(0,455,1450));bone('Neck','Body',(0,335,1560));bone('Head','Neck',(0,180,1628));bone('Jaw','Head',(0,162,1691))
for side,s in [('L',-1),('R',1)]:
    for name,parent,p in [('Shoulder','Body',(s*93,334,1536)),('Elbow','Shoulder',(s*121,397,1413)),('Wrist','Elbow',(s*143,410,1470)),('Hip','Body',(s*58,480,1442)),('Knee','Hip',(s*62,556,1481)),('Hock','Knee',(s*66,636,1413)),('Foot','Hock',(s*67,751,1442))]:
        bone(name+side,parent if parent=='Body' else parent+side,p)
for side,s in [('L',-1),('R',1)]:
    for j in range(8):
        bone('Primary'+str(j)+side,'Wrist'+side,(s*(128+j*3.1),387+4*j,1470-9*j))
tailpath=[(0,500,1285),(0,535,1160),(0,554,1045),(0,583,946),(0,630,869),(0,693,836),(0,754,823)]
for i,p in enumerate(tailpath[:-1]):bone('Tail'+str(i),'Body' if not i else 'Tail'+str(i-1),p)
parts=[]
def fixed(b):return lambda p:{b:1}
def chain(p,anchors,names):
    distances=[]
    for a,b in zip(anchors,anchors[1:]):
        a=np.array(a); d=np.array(b)-a
        k=np.clip(np.dot(p-a,d)/np.dot(d,d),0,1);distances.append((np.linalg.norm(p-a-k*d),float(k)))
    i=min(range(len(distances)),key=lambda k:distances[k][0]); t=distances[i][1]
    return {names[i]:1-t,names[min(i+1,len(names)-1)]:t} if i+1<len(names) else {names[-1]:1}

def surface(name,rings,weight,projection='auto',base=None):
    rings=np.array(rings); rows,cols,_=rings.shape
    world=loc(rings); vertices=[]; normals=[]; uv=[]; joints=[]; weights=[]; indices=[]; cache={}
    def put(i,j,view):
        j%=cols;k=(i,j,view)
        if k in cache:return cache[k]
        p=rings[i,j];x,y,z=p; w=world[i,j]; d=weight(p)
        around=world[i,(j+1)%cols]-world[i,(j-1)%cols]; along=world[min(i+1,rows-1),j]-world[max(i-1,0),j]
        n=unit(np.cross(around,along))
        if np.dot(n,w-world[i].mean(axis=0))<0:n=-n
        u=212+x if view=='front' else 622-x if view=='back' else z
        if base: u,y=base(p,view,u,y)
        entries=sorted(((ids[b],v) for b,v in d.items() if v>0),key=lambda e:-e[1])[:4];total=sum(e[1] for e in entries)
        jj=[e[0] for e in entries]; ww=[e[1]/total for e in entries]
        idx=len(vertices);cache[k]=idx;vertices.append(w.tolist());normals.append(n.tolist());uv.append([u/W,y/H]);joints.append(jj+[0]*(4-len(jj)));weights.append(ww+[0]*(4-len(ww)));return idx
    for i in range(rows-1):
        for j in range(cols):
            a=world[i,j];b=world[i,(j+1)%cols];c=world[i+1,j]
            normal=np.cross(b-a,c-a);out=(a+b+c)/3-(2*world[i].mean(0)+world[i+1].mean(0))/3
            flip=np.dot(normal,out)<0
            if flip:normal=-normal
            view=projection if projection!='auto' else ('side' if abs(normal[2])<abs(normal[0])*1.04 else 'front' if normal[2]>0 else 'back')
            idx=[put(i,j,view),put(i,j+1,view),put(i+1,j,view),put(i+1,j+1,view)]
            for face in [(0,1,2),(1,3,2)]:
                indices.extend(idx[h] for h in (face[::-1] if flip else face))
    parts.append(dict(name=name,v=vertices,n=normals,uv=uv,j=joints,w=weights,idx=indices))
A=np.arange(24)*2*np.pi/24
def vertical(name,rows,w,view='auto',base=None):
    # y, center x, half width, back and front profile limits.
    rings=[np.stack([x+r*np.cos(A),np.full_like(A,y),(z1+z0)/2+(z1-z0)/2*np.sin(A)],1) for y,x,r,z0,z1 in rows]
    surface(name,rings,w,view,base)
def side_loft(name,rows,w,view='auto',base=None):
    # z, center x, half width, upper and lower contours.
    rings=[np.stack([x+r*np.cos(A),(y0+y1)/2+(y1-y0)/2*np.sin(A),np.full_like(A,z)],1) for z,x,r,y0,y1 in rows]
    surface(name,rings,w,view,base)
def tube(name,path,radii,b,view='auto',base=None):
    pts=np.asarray(path,float); rings=[]
    for i,p in enumerate(pts):
        d=unit(pts[min(i+1,len(pts)-1)]-pts[max(i-1,0)]);h=unit(np.cross(d,[0,1,0] if abs(d[1])<.9 else [0,0,1]));v=np.cross(d,h)
        rx,ry=radii[i] if isinstance(radii[i],tuple) else (radii[i],radii[i])
        rings.append(p+h*rx*np.cos(A[:,None])+v*ry*np.sin(A[:,None]))
    surface(name,rings,b,view,base)
def breast_uv(p,view,u,y):
    if view=='side' and p[2]<1580:
        return 210+(p[2]-1430)*.22, np.clip(y,418,575)
    return u,y
vertical('Breast',[(615,0,4,1398,1418),(594,0,49,1285,1498),(544,0,86,1218,1552),(465,0,111,1200,1610),(380,0,109,1244,1656),(327,0,92,1360,1670),(286,0,63,1490,1662),(250,0,8,1550,1582)],fixed('Body'),base=breast_uv)
vertical('Copper mantle',[(415,0,6,1572,1620),(377,0,54,1424,1657),(322,0,100,1327,1675),(282,0,109,1400,1686),(256,0,86,1504,1692),(218,0,67,1524,1694),(175,0,62,1540,1689),(144,0,46,1571,1688),(118,0,22,1611,1661)],lambda p:chain(p,[(0,380,1550),(0,265,1590),(0,145,1630)],['Body','Neck','Head']))
vertical('Face',[(210,0,9,1618,1645),(185,0,41,1553,1697),(153,0,58,1554,1710),(130,0,55,1558,1704),(102,0,46,1566,1691),(88,0,27,1605,1661)],fixed('Head'))
side_loft('Ivory hooked bill',[(1680,0,19,147,187),(1696,0,24,144,178),(1712,0,19,152,177),(1725,0,9,166,180),(1732,0,1,181,191)],fixed('Head'),'side')
side_loft('Lower mandible',[(1682,0,16,168,187),(1700,0,17,166,181),(1721,0,1,169,174)],fixed('Jaw'),'side')
for s in (-1,1):
 vertical('Wattle',[(243,s*19,2,1666,1674),(230,s*22,10,1656,1680),(206,s*21,14,1650,1683),(180,s*15,10,1652,1675)],fixed('Jaw'))
# Individually tapered, swept mineral lobes produce the crown in front and profile.
for i,(x,y,z,r) in enumerate([(0,23,1652,24),(-42,50,1601,19),(42,49,1601,19),(-64,91,1558,18),(64,90,1558,18),(0,46,1550,19),(0,77,1511,15)]):
 tube('Crest lobe',[(x*.36,129,1630),(x*.68,110,(1630+z)*.5),(x*.91,(y+100)*.52,z+12),(x,y,z)],[(r,22),(r,19),(r*.54,12),1.3],fixed('Head'))
for s in (-1,1):
 side='L' if s<0 else 'R'
 # Three feather tracts. Each covers its joint through the entire folding arc.
 for name,x,rows,bn in [
  ('Primaries',142,[(1107,3,551,563),(1180,12,488,551),(1300,17,421,523),(1425,20,374,481),(1490,10,381,432)],'Wrist'),
  ('Secondaries',124,[(1175,2,515,522),(1240,12,438,506),(1340,22,376,482),(1445,28,336,430),(1500,13,350,402)],'Elbow'),
  ('Shoulder coverts',104,[(1280,2,425,430),(1342,20,351,432),(1430,39,308,420),(1514,36,300,397),(1564,10,316,362)],'Shoulder')]:
  side_loft(name+side,[(z,s*x,r,y0,y1) for z,r,y0,y1 in rows],fixed(bn+side))
 # Distinct tapered primaries with warm worn ends, visible both folded and extended.
 for j in range(8):
  x=s*(128+j*3.1); z=1470-9*j; y=387+4*j
  tipz=1122+13*j; tipy=553-16*j
  rows=[(tipz,x,1,tipy-1,tipy+1),(tipz+28,x,4,tipy-17,tipy+1),((z+tipz)*.5,x+s*4,7,(y+tipy)*.5-16,(y+tipy)*.5+10),(z-24,x,6,y-12,y+12),(z,x,2,y-4,y+4)]
  side_loft('Flight feather '+side+str(j),rows,fixed('Primary'+str(j)+side),'side')
 # Feathered drumstick, scaled shank, opposable rear toe and three forward claws.
 vertical('Thigh'+side,[(632,s*66,12,1393,1433),(617,s*66,22,1380,1460),(590,s*65,32,1374,1480),(556,s*65,40,1375,1502),(502,s*65,45,1341,1504),(465,s*60,23,1408,1480)],lambda p:chain(p,[(s*60,485,1440),(s*65,618,1340)],['Hip'+side,'Knee'+side]))
 # Both limbs use the same painted side anatomy; separate toes are genuinely rounded.
 def leguv(p,view,u,y):
  if view=='side':return 1298+(y-633)*.53+np.clip((p[2]-1413-(y-633)*.23)*.55,-13,13),y
  return u,y
 tube('Shin'+side,[(s*61,555,1481),(s*65,605,1448),(s*66,636,1413)], [23,21,21],fixed('Knee'+side),'front')
 tube('Tarsus'+side,[(s*66,627,1415),(s*68,651,1412),(s*70,708,1431),(s*67,751,1442)],[22,20,15,20],fixed('Hock'+side),'auto',leguv)
 for j in (-1,0,1,2):
  fore=j!=2; x=s*67; dx=j*36 if fore else 0; dz=(75-abs(j)*17) if fore else -39
  path=[(x,749,1442),(x+dx*.48,758,1442+dz*.45),(x+dx*.83,770,1442+dz*.81),(x+dx,778,1442+dz),(x+dx*1.13,794,1442+dz*1.12)]
  tube('Talon'+side+str(j),path,[14,12,9,6,1.2],fixed('Foot'+side),'front')
tube('Scaled tail',tailpath,[(65,54),(50,41),(39,32),(30,24),(20,18),(14,12),2],lambda p:chain(p,tailpath,['Tail'+str(i) for i in range(6)]),'side')
# The tail blade and underlying scale taper share the terminal joint.
tube('Garnet tail tip',[(0,681,844),(0,705,836),(0,732,826),(0,759,821)],[12,16,10,1],fixed('Tail5'),'side')
def qmul(a,b):
 x,y,z,w=a; X,Y,Z,W=b
 return np.array([w*X+x*W+y*Z-z*Y,w*Y+y*W+z*X-x*Z,w*Z+z*W+x*Y-y*X,w*W-x*X-y*Y-z*Z])
def euler(x=0,y=0,z=0):
 a,b,c=np.radians([x,y,z])/2
 return qmul(qmul([0,np.sin(b),0,np.cos(b)],[np.sin(a),0,0,np.cos(a)]),[0,0,np.sin(c),np.cos(c)])
def frame(direction,normal):
    f=unit(np.array(direction,dtype=float)); u=unit(normal-np.dot(normal,f)*f)
    return np.stack([f,u,np.cross(f,u)],axis=1)
def target_orientations(side):
    sign=1 if side=='R' else -1
    n=np.array([sign,0,0.]); up=np.array([0,1.,0])
    shoulder,elbow,wrist=[centers[ids[k+side]] for k in ('Shoulder','Elbow','Wrist')]
    tip=loc((sign*145,540,1140))
    rest=[elbow-shoulder,wrist-elbow,tip-wrist]
    spread=[[sign*.93,.05,-.32],[sign*.92,.10,.42],[sign*.95,-.07,-.33]]
    targets=[frame(b,up)@frame(a,n).T for a,b in zip(rest,spread)]
    return [targets[0],targets[0].T@targets[1],targets[1].T@targets[2]]
axes={side:[cv2.Rodrigues(m)[0].flatten() for m in target_orientations(side)] for side in ('L','R')}
def wing_rotation(side,index,blend,flap):
    axis=axes[side][index]; half=np.linalg.norm(axis)*blend/2
    q=[*(unit(axis)*np.sin(half)),np.cos(half)]
    return qmul(euler(z=(1 if side=='R' else -1)*flap),q)
def pose(clip,u):
 rot={}; off={}; a=2*np.pi*u; damp=np.sin(a)
 openwing={'Flight':1,'Spread':u*u*(3-2*u),'Fold':1-u*u*(3-2*u)}.get(clip,0)
 flight=1 if clip=='Flight' else 0; walk=clip=='Walk'; limp=clip=='Limp'
 bob=2.5*np.cos(2*a) if walk else 0
 off['Body']=[0,bob/320,0]
 rot['Neck']=euler(3*damp if walk else 1.6*damp);rot['Head']=euler(-1.5*damp,2*np.sin(a))
 rot['Jaw']=euler(12 if limp else 2+1.8*damp)
 for i in range(6):rot['Tail'+str(i)]=euler(1.2*np.cos(a-i*.5), (3.2 if walk else 2.4)*np.sin(a-i*.52))
 for side,s in [('L',-1),('R',1)]:
  bend=openwing
  # Shoulder initiates extension. Hand follows the elbow as the flight feathers fan out.
  elbow=bend*bend*(3-2*bend);wrist=elbow*elbow*(3-2*elbow)
  rot['Shoulder'+side]=wing_rotation(side,0,bend,flight*damp*30)
  rot['Elbow'+side]=wing_rotation(side,1,elbow,flight*np.sin(a-.6)*9)
  rot['Wrist'+side]=wing_rotation(side,2,wrist,flight*np.sin(a-1.2)*7)
  for j in range(8):
   rot['Primary'+str(j)+side]=euler(x=(j-2)*7.0*wrist)
  if walk:
   # Constant backward travel on the stance half, eased return and clearance on swing.
   phase=(u+(0 if side=='R' else .5))%1; span=73
   if phase<.5: travel=span*(.5-2*phase);lift=0;ankle=4*np.sin(4*np.pi*phase)
   else:
    v=2*phase-1;travel=span*(-.5+v-np.sin(2*np.pi*v)/(2*np.pi));lift=25*np.sin(np.pi*v)**2;ankle=12*np.sin(2*np.pi*v)
   h,k,t,f=[centers[ids[b+side]][[1,2]]*320 for b in ['Hip','Knee','Hock','Foot']]
   def angle(d):return math.atan2(d[1],-d[0])
   L=np.linalg.norm(k-h);M=np.linalg.norm(t-k);shank=np.linalg.norm(f-t)
   sh=angle(f-t)+np.radians(ankle); target=f+[lift-bob,travel]-shank*np.array([-np.cos(sh),np.sin(sh)])-h
   d=np.linalg.norm(target);heading=angle(target);alpha=heading+np.arccos(np.clip((L*L+d*d-M*M)/(2*L*d),-1,1))
   beta=angle(target-L*np.array([-np.cos(alpha),np.sin(alpha)]))
   hip=np.degrees(angle(k-h)-alpha); knee=np.degrees(angle(t-k)-beta)-hip; hock=-ankle-hip-knee
   foot=ankle
  else:hip,knee,hock,foot=(31*bend,35*bend,-41*bend,15*bend)
  for joint,ang in [('Hip',hip),('Knee',knee),('Hock',hock),('Foot',foot)]:rot[joint+side]=euler(ang)
 return dict(r=[rot.get(b['name'],np.array([0,0,0,1])).tolist() for b in bones],p=[off.get(b['name'],[0,0,0]) for b in bones])
clips={}
for name,duration in [('Idle',2.8),('Walk',1.08),('Flight',1.12),('Spread',.52),('Fold',.60),('Limp',1.6)]:
 clips[name]=dict(duration=duration,frames=[pose(name,i/32) for i in range(33)])
with (OUT/'geometry.json').open('w') as f:json.dump(dict(bones=bones,parts=parts,clips=clips),f,separators=(',',':'))
