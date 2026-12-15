"""Cockatrice A. Coordinates are (offset from symmetry plane, y, x) in Side.png.
Run this file and then package.py before importing via ImportCockatrice.
"""
from pathlib import Path
import json, math
import numpy as np
from PIL import Image

OUT = Path(__file__).resolve().parents[2]/'.utmp/CockatriceSculpt'
OUT.mkdir(parents=True,exist_ok=True)
palette=[]
parts=[]
bones=[]
ids={}
centers=[]
def loc(p): return (np.asarray(p)-[0,365,275])*[1,-1,-1]/250.
def unit(v): return v/max(np.linalg.norm(v),1e-10)
def bone(name,parent,p):
    ids[name]=len(bones)
    centers.append(loc(p))
    bones.append(dict(name=name,parent=ids.get(parent,-1),center=loc(p).tolist()))

bone('Body',None,[0,355,271])
bone('Neck','Body',[0,288,212])
bone('Head','Neck',[0,163,211])
bone('Jaw','Head',[0,149,178])
sides=[('L',-1),('R',1)]
for side,s in sides:
    for name,parent,x,y,z in [
        ('Shoulder','Body',83,322,221),('Elbow','Shoulder',100,353,287),
        ('Wrist','Elbow',104,380,315),('Hip','Body',56,384,275),
        ('Knee','Hip',56,432,237),('Hock','Knee',56,489,290),('Foot','Hock',56,574,273)]:
        bone(name+side,parent if parent=='Body' else parent+side,[s*x,y,z])
    for i in range(5):
        bone('Primary'+str(i)+side,'Wrist'+side,[s*(97+i*2),360+i*10,304-i*6])

tail=[(330,402,36),(380,417,37),(427,411,35),(452,386,34),(464,352,32),
      (456,319,30),(433,286,30),(412,254,30),(409,223,29),(419,193,27),
      (443,168,25),(477,156,23),(508,160,21),(533,176,17),(547,200,13),
      (550,222,9),(546,244,5),(539,260,.5)]
for i in range(0,17,3):
    bone('Tail'+str(i//3),'Body' if not i else 'Tail'+str(i//3-1),[0,tail[i][1],tail[i][0]])

# Shared-vertex loft. Duplicate rings only along hard palette boundaries.
def loft(name,rings,material,joint):
    world=loc(rings)
    rows,cols,_=world.shape
    center=world.mean(axis=1)
    radial=world-center[:,None,:]
    normal=np.cross(np.roll(world,-1,axis=1)-np.roll(world,1,axis=1),np.gradient(world,axis=0))
    orientation=np.sign((normal*radial).sum())
    normal*=orientation
    normal/=np.maximum(1e-10,np.linalg.norm(normal,axis=2)[:,:,None])
    cache={}
    p=dict(name=name,v=[],n=[],uv=[],j=[],w=[],idx=[])
    def add(i,j,color):
        k=(i,j,color)
        if k in cache:return cache[k]
        index=cache[k]=len(p['v'])
        if color not in palette: palette.append(color)
        tile=palette.index(color)
        p['v'].append(world[i,j].tolist())
        p['n'].append(normal[i,j].tolist())
        p['uv'].append([((tile%8)+.5)/8,(tile//8+.5)/8])
        weights=joint(i) if callable(joint) else {joint:1}
        ww=sorted(((w,ids[b]) for b,w in weights.items() if w>0),reverse=True)
        p['j'].append([b for w,b in ww]+[0]*(4-len(ww)))
        p['w'].append([w for w,b in ww]+[0]*(4-len(ww)))
        return index
    for i in range(rows-1):
        color=material[i] if isinstance(material,list) else material
        for j in range(cols):
            k=(j+1)%cols
            a,b,c,d=add(i,j,color),add(i,k,color),add(i+1,j,color),add(i+1,k,color)
            p['idx'].extend([a,b,c,c,b,d] if orientation>=0 else [a,c,b,c,d,b])
    parts.append(p)

def sweep(name,path,radii,color,joint,n=10,axis=(1,0,0)):
    # Parallel transport for curved spurs, feathers, crest and tail.
    pts=np.array(path,dtype=float)
    u=np.array(axis,dtype=float)
    rings=[]
    a=(np.arange(n)*2*np.pi/n)[:,None]
    for i,t in enumerate(np.gradient(pts,axis=0)):
        t=unit(t)
        v=unit(np.cross(t,u))
        u=np.cross(v,t)
        r=radii[i]
        x,y=r if isinstance(r,tuple) else (r,r)
        rings.append(pts[i]+x*np.cos(a)*u+y*np.sin(a)*v)
    loft(name,rings,color,joint)
def oval(name,c,r,color,joint,n=10):
    sweep(name,[np.array(c)+[0,r[1]*np.sin(t),0] for t in lat],
        [(r[0]*np.cos(t),r[2]*np.cos(t)) for t in lat],color,joint,n)
lat=np.linspace(-1.568,1.568,7)
def torso(name,rows,color,joint,n=16):
    a=np.arange(n)*2*np.pi/n
    loft(name,[[[x*np.cos(t),y,(f+b)/2+(b-f)/2*np.sin(t)] for t in a]
               for y,x,f,b in rows],color,joint)

plum='432f39';wing='62384b';wheat='e6af66';cream='ffead0';red='cc4434'
rust='a8372a';mask='572f39';mint='83daa9';ink='201e27';talon='5e493f'
torso('Keel',[(236,1,210,212),(270,63,156,295),(304,94,133,354),
      (351,106,123,393),(391,97,137,394),(431,72,173,359),(458,45,230,314),
      (469,1,275,277)],plum,'Body')
torso('Neck',[(108,1,202,205),(141,42,169,245),(196,52,153,264),
      (245,56,146,275),(277,65,135,286),(301,48,154,265),(321,1,201,205)],
      cream,lambda i: {'Head':1-i*.5,'Neck':i*.5} if i<2 else {'Neck':1})
# Ivory ruff scalloped into lancet shaped feathers.
for i in range(12):
    t=i*np.pi/6
    dx,dz=np.sin(t),-np.cos(t)
    m=min(i,12-i)
    y=[351,325,296,279,299,313,300][m]
    r=[87,94,94,91,98,94,97][m]
    def point(R,h):return [dx*R,h,209+dz*R]
    sweep('Hackle', [point(39,195),point(56,244),point(71,262),point(r-4,(262+y)*.5),point(r,y)],
          [3,(25,10),(28,13),(21,11),.45], cream if i%2==0 else 'f4dcbc','Neck',8,(dz,0,-dx))

oval('Face',[0,136,205],[46,44,51],mask,'Head',14)
sweep('Upper bill',[(0,137,185),(0,137,172),(0,136,151),(0,141,134),(0,150,121),(0,162,116)],
      [6,(23,20),(21,17),(14,11),(7,7),.5],'f0bd70','Head',10)
sweep('Mandible',[(0,151,179),(0,159,170),(0,156,147),(0,152,128)],
      [6,(21,14),(15,7),.8],'ce944b','Jaw')
for side,s in sides:
    oval('Nostril',[s*21,131,160],[2,4,5],'68442c','Head',8)
    sweep('Wattle',[(s*14,145,175),(s*16,170,168),(s*21,210,163),(s*24,229,163),(s*23,245,164),(s*25,255,164)],
          [10,(14,21),(20,24),(23,26),(16,18),1],red,'Jaw',9)
    sweep('Cheek lappet',[(s*30,139,196),(s*38,159,203),(s*44,190,212),(s*44,201,212),(s*42,212,212)],
          [7,13,16,13,1],rust,'Head',8)
    # Angled eyes readable in both elevations.
    d=np.array([s*.76,0,-.65])
    c=np.array([s*27,135,183])
    def optic(name,rings,color):
        sweep(name,[c+d*k for k,w in rings],[w for k,w in rings],color,'Head',12,(0,1,0))
    optic('Orbital rim',[(-12,3),(-5,21),(3,20),(7,17),(9,1)],'35212e')
    optic('Iris',[(3,4),(6,17),(10,16),(13,11),(14.5,1)],mint)
    oval('Pupil',c+d*13+[0,-2,-4],[3,7,3],ink,'Head',8)
    oval('Glint',c+d*15+[0,-7,-4],[1.7,2,1.7],'ebfff9','Head',6)
    sweep('Brow',[(s*6,130,161),(s*16,127,164),(s*36,115,177),(s*46,112,196),(s*43,121,227)],
          [2,7,9,9,2],mask,'Head',8,(0,1,0))

# Crown seen edge-on in profile, paired curling side lobes in front.
sweep('Crown base',[(0,99,183),(0,90,210),(0,78,243),(0,61,279),(0,52,303)],
      [14,(29,26),(31,25),(21,24),.5],'be392e','Head')
sweep('Central crest',[(0,116,182),(0,97,183),(0,74,204),(0,53,239),(0,43,274),(0,40,299),(0,37,311)],
      [11,(20,21),(28,26),(32,25),(26,21),(14,11),.5],'df503f','Head')
for side,s in sides:
    def crest(path,rr,color):
        curve=[]
        for i in range(len(path)-1):
            a,b,c,d=[np.array(path[k]+(rr[k],)) for k in
                     [max(0,min(k,len(path)-1)) for k in (i-1,i,i+1,i+2)]]
            curve.extend([b,(9*(b+c)-a-d)/16])
        curve.append(path[-1]+(rr[-1],))
        sweep('Crest',[(s*x,y,z) for x,y,z,r in curve],[r for x,y,z,r in curve],color,'Head',10,(0,1,0))
    crest([(9,106,176),(22,88,189),(42,72,205),(63,62,223),(76,54,234),(69,36,242)],
          [9,18,21,15,8,1],'d74936')
    crest([(7,112,189),(26,83,222),(49,70,269),(67,66,318),(79,66,343),(77,67,354),(73,73,357)],
          [12,19,22,17,11,6,.8],red)
    crest([(20,104,194),(41,92,233),(61,98,285),(77,121,334),(87,140,365),(103,133,389),(111,116,402),(106,99,407)],
          [12,23,29,28,24,17,8,2],'bd3f30')
    crest([(12,107,206),(36,122,246),(53,146,281),(59,184,308),(74,196,334),(87,192,347),(91,182,353)],
          [14,23,22,17,12,7,1],'a93628')
def tail_weights(i):
    j=min(i//6,5)
    f=(i%6)/6 if j<5 else 0
    return {'Tail'+str(j):1-f,'Tail'+str(j+1):f}
# Subdivide the centreline, retaining stripe boundaries at the original keys.
curve=[]
bands=[]
for i in range(len(tail)-1):
    a,b,c,d=[np.array(tail[max(0,min(k,len(tail)-1))]) for k in (i-1,i,i+1,i+2)]
    curve.extend([b,(9*(b+c)-a-d)/16])
    bands.extend(['ae4937' if i in (0,1,4,5,7,8,11,12,15,16) else '987567']*2)
curve.append(tail[-1])
sweep('Banded coil',[(0,y,z) for z,y,r in curve],[r for z,y,r in curve],bands,tail_weights,12)

for side,s in sides:
    # Shoulder mass and a hinged fan under the coverts.
    a=np.arange(14)*2*np.pi/14
    rows=[(175,98,2,336,341),(188,97,15,307,381),(214,98,26,287,402),
          (253,101,30,281,422),(295,104,28,284,439),(338,104,22,295,448),
          (380,102,13,324,447),(411,102,7,362,421),(430,99,1,412,415)]
    def wing_point(x,y,z):
        tilt=.225*(y-363)+.245*(z-284)
        return [s*(x+17*np.tanh(tilt/17)),y,z]
    loft('Mantle '+side,[[wing_point(x+r*np.cos(t),(u+v)/2+(v-u)/2*np.sin(t),z) for t in a]
        for z,x,r,u,v in rows],wing,'Shoulder'+side)
    sweep('Secondaries '+side,[(s*83,323,230),(s*95,355,277),(s*99,391,338),(s*99,436,390),(s*94,469,414)],
          [8,(24,56),(21,56),(14,30),.5],'512e40','Elbow'+side)
    for i,(z,y) in enumerate([(428,413),(453,475),(439,508),(367,489),(318,470)]):
        x=97+i*2
        u,v=304-i*6,360+i*10
        sweep('Primary '+side+str(i),[(s*x,v-8,u-21),(s*x,v,u),
              (s*x,(v+y)*.5,(u+z)*.5),(s*(x-3),y*.79+v*.21,z*.79+u*.21),(s*(x-7),y,z)],
              [3,(15,30),(15,31),(9,19),.5],['512d40','482738','542d42','4e2a3d','4c2a3d'][i],
              'Primary'+str(i)+side,8)
    # Elliptical emblem: convex, pointed almond in gold, inset border and domed iris.
    # Follow the mantle's varying curvature. A shallow relief also keeps the
    # motif readable from overhead without a flat plaque hovering over the wing.
    section=np.asarray(rows)
    def badge(name,rings,color,shape=False):
        loop=[]
        for depth,w,h in rings:
            ring=[]
            for t in np.arange(20)*2*np.pi/20:
                u=w*np.cos(t)
                v=h*np.sin(t)*(1-.48*abs(np.cos(t)) if shape else 1)
                y,z=363+.455*u+.89*v,284+.89*u-.455*v
                x,r,hi,lo=[np.interp(z,section[:,0],a) for a in section.T[1:]]
                offset=(2*y-hi-lo)/(lo-hi)
                x+=r*math.sqrt(max(0,1-offset**2))
                ring.append(wing_point(x+depth,y,z))
            loop.append(ring)
        loft(name+' '+side,loop,color,'Shoulder'+side)
    badge('Almond',[(-25,1,1),(-9,78,42),(.8,78,42),(2,75,40),(2,62,34),
                    (2,50,27),(2,39,21),(2,27,15),(2,14,8),(2,.3,.2)],'deaa61',True)
    badge('Border',[(-12,1,1),(-2,39,37),(3,38,36),(3,19,18),(3,.2,.2)],'765032')
    badge('Iris',[(-12,1,1),(1,36,34),(4,35,33),(5.5,31,30),(7,23,22),(8,13,13),(8.5,.2,.2)],mint)
    badge('Slit',[(-6,.1,.1),(9,6,27),(10,3,14),(10,.2,.2)],ink,True)
    x=s*56
    hip,knee,hock,foot=[b+side for b in ('Hip','Knee','Hock','Foot')]
    sweep('Thigh '+side,[(x,347,267),(x,397,270),(x,431,264),(x,456,270),(x,475,276),(x,487,280)],
          [9,(46,61),(44,57),(34,43),(26,34),2],plum,
          lambda i: {hip:1-i/5,knee:i/5},12)
    sweep('Shank '+side,[(x,430,252),(x,455,271),(x,481,287),(x,495,290),(x,505,288)],
          [10,25,21,18,2],wheat,knee,9)
    sweep('Tarsus '+side,[(x,469,288),(x,486,290),(x,515,288),(x,544,280),(x,567,275),(x,580,272),(x,590,269)],
          [5,19,14,13,17,21,3],wheat,hock,9)
    for j in range(3):
        t=j*2*np.pi/3
        u=x+np.sin(t)*20
        z=287+np.cos(t)*22
        sweep('Cuff',[((u+x)*.5,441,(z+271)*.5),(u,460,z),(u,473,z),(u,498,z)],
              [4,(12,18),14,.5],plum,knee,7)
    for j in [-1,0,1,2]:
        dx=0 if j==2 else 49*j
        dz=72 if j==2 else (-99 if not j else -66)
        def toe(t,y):return (x+dx*t,y,273+dz*t)
        sweep('Digit', [toe(0,566),toe(.1,577),toe(.36,585),toe(.62,583),toe(.76,586),toe(.79,588)],
              [4,18,13,15,12,4],wheat,foot,8,(0,1,0))
        sweep('Claw',[toe(.62,582),toe(.73,584),toe(.85,587),toe(.95,595),toe(1,604 if j else 609)],
              [3,11,10,6,.7],talon,foot,7,(0,1,0))

# Palette atlas: each UV is at the centre of its own solid colour tile.
assert len(palette)<=64
atlas=Image.new('RGB',(256,256))
for i,color in enumerate(palette):
    x,y=(i%8)*32,(i//8)*32
    atlas.paste('#'+color,(x,y,x+32,y+32))
atlas.save(OUT/'Stonefeather.png')
def qmul(a,b):
 x,y,z,w=a; X,Y,Z,W=b
 return np.array([w*X+x*W+y*Z-z*Y,w*Y+y*W+z*X-x*Z,w*Z+z*W+x*Y-y*X,w*W-x*X-y*Y-z*Z])
def euler(x=0,y=0,z=0):
 a,b,c=np.radians([x,y,z])/2
 return qmul(qmul([0,np.sin(b),0,np.cos(b)],[np.sin(a),0,0,np.cos(a)]),[0,0,np.sin(c),np.cos(c)])
def wing_rotation(side,index,blend,flap):
    sign=1 if side=='R' else -1
    # Rotate the dorsal surface up, swing the wing out, then straighten the wrist.
    if index==0:
        roll=euler(z=sign*flap)
        lift=euler(y=-sign*64*blend)
        pitch=euler(x=22*blend)
        twist=euler(z=sign*83*blend)
        return qmul(roll,qmul(lift,qmul(pitch,twist)))
    return euler(x=(19 if index==1 else 15)*blend+flap,y=sign*4*blend)
def pose(clip,u):
 rot={}; off={}; a=2*np.pi*u; damp=np.sin(a)
 openwing={'Flight':1,'Spread':u*u*(3-2*u),'Fold':1-u*u*(3-2*u)}.get(clip,0)
 flight=1 if clip=='Flight' else 0; walk=clip=='Walk'; limp=clip=='Limp'
 bob=2.5*np.cos(2*a) if walk else 0
 off['Body']=[0,bob/250,0]
 rot['Neck']=euler(3*damp if walk else 1.6*damp);rot['Head']=euler(-1.5*damp,2*np.sin(a))
 rot['Jaw']=euler(12 if limp else 2+1.8*damp)
 for i in range(6):rot['Tail'+str(i)]=euler(1.2*np.cos(a-i*.5), (3.2 if walk else 2.4)*np.sin(a-i*.52))
 for side,s in [('L',-1),('R',1)]:
  bend=openwing
  # Shoulder initiates extension. Hand follows the elbow as the flight feathers fan out.
  elbow=bend*bend*(3-2*bend);wrist=elbow*elbow*(3-2*elbow)
  rot['Shoulder'+side]=wing_rotation(side,0,bend,flight*damp*30)
  rot['Elbow'+side]=wing_rotation(side,1,elbow,(flight*np.sin(a-.6)-(1-flight)*elbow*np.sin(.6))*9)
  rot['Wrist'+side]=wing_rotation(side,2,wrist,(flight*np.sin(a-1.2)-(1-flight)*wrist*np.sin(1.2))*7)
  for j in range(5):
   rot['Primary'+str(j)+side]=euler(x=(j-2)*(-7.0)*wrist)
  if walk:
   # Constant backward travel on the stance half, eased return and clearance on swing.
   phase=(u+(0 if side=='R' else .5))%1; span=72
   if phase<.5: travel=span*(.5-2*phase);lift=0;ankle=4*np.sin(4*np.pi*phase)
   else:
    v=2*phase-1;travel=span*(-.5+v-np.sin(2*np.pi*v)/(2*np.pi));lift=24*np.sin(np.pi*v)**2;ankle=12*np.sin(2*np.pi*v)
   h,k,t,f=[centers[ids[b+side]][[1,2]]*250 for b in ['Hip','Knee','Hock','Foot']]
   def angle(d):return math.atan2(d[1],-d[0])
   L=np.linalg.norm(k-h);M=np.linalg.norm(t-k);shank=np.linalg.norm(f-t)
   sh=angle(f-t)+np.radians(ankle); target=f+[lift-bob,travel]-shank*np.array([-np.cos(sh),np.sin(sh)])-h
   d=np.linalg.norm(target);heading=angle(target);alpha=heading+np.arccos(np.clip((L*L+d*d-M*M)/(2*L*d),-1,1))
   beta=angle(target-L*np.array([-np.cos(alpha),np.sin(alpha)]))
   hip=np.degrees(angle(k-h)-alpha); knee=np.degrees(angle(t-k)-beta)-hip; hock=-ankle-hip-knee
   foot=ankle
  else:hip,knee,hock,foot=(31*bend,35*bend,-41*bend,-25*bend+40*bend**3)
  for joint,ang in [('Hip',hip),('Knee',knee),('Hock',hock),('Foot',foot)]:rot[joint+side]=euler(ang)
 return dict(r=[rot.get(b['name'],np.array([0,0,0,1])).tolist() for b in bones],p=[off.get(b['name'],[0,0,0]) for b in bones])
clips={}
for name,duration in [('Idle',2.8),('Walk',1.08),('Flight',1.12),('Spread',.52),('Fold',.60),('Limp',1.6)]:
 clips[name]=dict(duration=duration,frames=[pose(name,i/32) for i in range(33)])
with (OUT/'geometry.json').open('w') as f:json.dump(dict(bones=bones,parts=parts,clips=clips),f,separators=(',',':'))
