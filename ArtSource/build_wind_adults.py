"""Wind adult auditions. Each mesh group is local to an existing animated dragon joint."""
import json
import math
from pathlib import Path
import numpy as np
from build_element_dragons import file_meta, ROOT, SOURCE, adult_tail, adult_wing, GUARDIAN_HEAD_OFFSET
from build_fauna import Sculpt

OUT = ROOT / "Assets/_Project/Art/WindAdults"
# Longitudinal sections (forward, height, half-width, half-depth), rump to chest.
PROFILES = {
    "GaleSwallow": [(-1.26,.07,.10,.12),(-1.02,.19,.34,.30),(-.74,.19,.38,.35),
                    (-.34,.20,.24,.20),(.02,.16,.27,.24),(.44,.14,.37,.43),(.83,.23,.30,.38),(1.03,.32,.20,.20)],
    "StormFalcon": [(-1.37,.105,.278,.235),(-1.03,.165,.425,.335),(-.73,.201,.469,.37),
                    (-.32,.217,.408,.345),(.22,.271,.569,.518),(.60,.32,.61,.62),(.85,.42,.49,.53),(1.02,.50,.30,.34)],
    "CloudCurrent": [(-1.56,.19,.11,.12),(-1.23,.24,.25,.23),(-.80,.18,.29,.23),
                     (-.33,.04,.28,.22),(.12,-.03,.26,.22),(.54,-.02,.29,.27),(.94,.09,.28,.30),(1.23,.22,.20,.23)],
}
PALETTES = {
    "GaleSwallow": ("368986","467e85","e4ce9e","245c61","f3ac55"),
    "StormFalcon": ("356470","517977","e1cbaa","233f50","d79151"),
    "CloudCurrent": ("84ae95","a6c4a1","f3dfb6","4f887e","e6b269"),
}


def loft(mesh, sections, coat, under=None, sides=14, first=0, last=None, cap_start=True, cap_end=True, dorsal=False, throat=None):
    """Elliptical sections across a curved spine, with a continuous pale ventral surface."""
    rings=[]
    last = len(sections)-1 if last is None else last
    for i in range(first,last+1):
        z,y,w,h=sections[i]
        a,b=sections[max(i-1,0)],sections[min(len(sections)-1,i+1)]
        dz,dy=b[0]-a[0],b[1]-a[1]
        length=math.hypot(dz,dy)
        ring=[]
        for k in range(sides):
            t=2*math.pi*k/sides
            ring.append(len(mesh.vertices))
            rise,reach=dz/length,dy/length
            if dorsal and math.sin(t)>0:
                # At the inside of the shoulder bend, tangent-normal rings can
                # double back through the previous row. Lift the dorsal arc
                # vertically while retaining the tangent-aligned throat below.
                blend=math.sin(t)**2
                rise+=(1-rise)*blend
                reach*=1-blend
            ventral=max(0.,-math.sin(t))
            forward=0. if throat is None else throat[i]*ventral**2
            mesh.vertices.append((w*math.cos(t),y+h*math.sin(t)*rise,z-h*math.sin(t)*reach+forward))
        rings.append(ring)
    for a,b in zip(rings,rings[1:]):
        for i in range(sides):
            j=(i+1)%sides
            mesh.faces.extend([(a[i],a[j],b[j]),(a[i],b[j],b[i])])
            c=under if under and math.sin((i+.5)*math.tau/sides)<-.55 else coat
            mesh.colors.extend([c,c])
    for ring in ([rings[0][::-1]] if cap_start else [])+([rings[-1]] if cap_end else []):
        for i in range(1,sides-1):
            mesh.faces.append((ring[0],ring[i],ring[i+1]))
            mesh.colors.append(coat)


def sweep(mesh,side,points,color):
    mesh.sweep([(side*x,y,z,w,h) for x,y,z,w,h in points],color,8)


def falcon_breast(body, neck):
    # Sample one breast-to-jaw contour for both joints, including identical seam tangents.
    sections=PROFILES["StormFalcon"][:5]+[
        (.42,.302,.656,.59),(.60,.34,.658,.61),(.72,.42,.565,.566),
        (.81,.54,.483,.482),(.875,.69,.398,.403),(.92,.84,.333,.346),
        (.971,.98,.283,.291),(1.045,1.093,.25,.246),(1.155,1.17,.222,.202),
        (1.285,1.216,.20,.17),(1.39,1.235,.16,.139)]
    # Intermediate sections round the iliac crest and the hollow behind the ribs.
    sections[3:3]=[(-.55,.208,.445,.358)]
    sections[5:5]=[(-.08,.236,.441,.385)]
    seam=11
    for i,t in enumerate((0,.09,.28,.53,.77,.93,1)):
        z,y,w,h=sections[seam+i]
        sections[seam+i]=(z+t*GUARDIAN_HEAD_OFFSET[2],y+t*GUARDIAN_HEAD_OFFSET[1],w,h)

    # Fill just the underside where the climbing chest turns toward the jaw.
    # Sample both joints from one profile, including their shared tangent and weights.
    forward=[0.]*(seam-2)+[.015,.037,.077,.122,.144,.101,.035,0.,0.]
    motion=[(0.,0.)]*seam+[(0,0),(.23,0),(.55,.04),(.70,.18),(.48,.48),(.20,.80),(0,1)]
    # A half-row between authored stations softens the lighting and skinning
    # transition. The first and last points retain their authored positions.
    controls=np.column_stack((sections,forward,motion))
    rows=[]
    for i in range(len(controls)-1):
        a,b=controls[i:i+2]
        if i < seam-2:
            rows.append(a)
            continue
        prev=controls[max(0,i-1)]
        nxt=controls[min(len(controls)-1,i+2)]
        middle=(a+b)*.5
        middle[:5]+=((b-prev)-(nxt-a))[:5]/16
        middle[4]=max(0,middle[4])
        rows.extend((a,middle))
    rows.append(controls[-1])
    rows=np.asarray(rows)
    sections=rows[:,:4]
    forward=rows[:,4]
    seam+=2
    loft(body,sections,"skin","cream",24,last=seam,cap_end=False,dorsal=True,throat=forward)
    loft(neck,sections,"skin","cream",24,first=seam,cap_start=False,dorsal=True,throat=forward)
    # Recess the lining behind the rendered surface even with the jaw raised.
    lining=sections.copy()
    for i,scale in ((seam-1,.94),(seam,.92),(seam+1,.82)):
        lining[i,2:]*=scale
    loft(body,lining,"skin","cream",24,first=seam-1,last=seam+1,
         cap_start=False,dorsal=True,throat=forward)
    neck.blend=[pair for pair in rows[seam:,5:] for _ in range(24)]
    # Stagger overlapping scales on the actual curved flanks of the haunch and shoulder.
    zs,ys,ws,hs=np.array(sections[:seam+1]).T
    for side in (-1,1):
        for row in range(2):
            angle=.20+row*.24
            for j in range(8):
                z=-.88+j*.193+(row%2)*.077
                y,w,h=(np.interp(z,zs,values) for values in (ys,ws,hs))
                # Low oval scales follow the rib surface. The dorsal outline stays clear.
                x=w*math.cos(angle)
                cy=y+h*math.sin(angle)
                sweep(body,side,[(x-.030,cy-.009,z+.088,.018,.015),
                                 (x-.018,cy,z+.045,.032,.046),(x-.014,cy,z-.015,.037,.052),
                                 (x-.018,cy,z-.067,.029,.034),(x-.033,cy-.008,z-.095,.012,.013)],
                      "scale" if (row+j)%4 else "skin")


def falcon_eye(mesh,side,y,z):
    normal=np.array([side*.94,.05,.34]); normal/=np.linalg.norm(normal)
    forward=np.array([-side*.34,0,.94]); forward/=np.linalg.norm(forward)
    up=np.cross(forward,normal)*side
    origin=np.array([side*.299,y+.106,z+.129])

    def lens(dx,dy,width,height,depth,bulge,color,almond=False):
        center=origin+forward*dx+up*dy+normal*(depth+bulge)
        start=len(mesh.vertices)
        mesh.vertices.append(center)
        for j in range(24):
            a=j*math.tau/24
            u=math.cos(a); v=math.sin(a)
            if almond: v*=.68+.32*abs(v)
            mesh.vertices.append(center+forward*(width*u)+up*(height*v-.13*width*u)
                                 -normal*(bulge+.018*u*u if almond else bulge))
        for j in range(24):
            ids=(start,start+1+j,start+1+(j+1)%24)
            p,q,r=(mesh.vertices[i] for i in ids)
            mesh.faces.append(ids if np.dot(np.cross(q-p,r-p),normal)>0 else ids[::-1])
            mesh.colors.append(color)

    lens(0,0,.142,.085,.005,.017,"jade",True)
    lens(.005,-.002,.123,.065,.019,.016,"ink",True)
    lens(.013,-.003,.082,.052,.037,.010,"amber")
    lens(.022,-.004,.021,.044,.048,.004,"ink")
    lens(.041,.022,.013,.012,.054,.002,"ivory")


def panel(mesh,points,center,colors):
    # Closed cambered fan; triangulation follows the wrist into the scalloped trailing edge.
    start=len(mesh.vertices)
    mesh.vertices.extend(points+[center,(center[0],center[1]-.052,center[2])])
    n=len(points)
    for i in range(n):
        a,b=i,(i+1)%n
        if np.cross(np.subtract(points[a],center),np.subtract(points[b],center))[1]<0: a,b=b,a
        mesh.faces.extend([(start+n,start+a,start+b),(start+n+1,start+b,start+a)])
        mesh.colors.extend([colors[i%len(colors)]]*2)


def guardian_sail(mesh, side, rim, hub):
    # Span curved trailing bays with a thin, two-sided cambered membrane.
    # Pin leading edges and wrist, bow the unsupported edges between fingers.
    outline=[]
    for i,a in enumerate(rim):
        b=rim[(i+1)%len(rim)]
        for t in (0,.25,.5,.75):
            v=(1-t)*np.array(a)+t*np.array(b)
            if 3<=i<=9:
                v[2]+=.15*math.sin(math.pi*t)
            outline.append(v)
    center=np.array(hub)
    for bottom in (False,True):
        rings=[]
        for radius in (.012,.28,.54,.78,1.0):
            ring=[]
            for k,edge in enumerate(outline):
                v=center+(edge-center)*radius
                v[1]+=.105*math.sin(math.pi*radius)+(.016 if not bottom else -.016)*(1-radius)
                ring.append(len(mesh.vertices))
                mesh.vertices.append((side*v[0],v[1],v[2]))
            rings.append(ring)
        for inner,outer in zip(rings,rings[1:]):
            for k in range(len(outline)):
                n=(k+1)%len(outline)
                for ids in ((inner[k],outer[k],outer[n]),(inner[k],outer[n],inner[n])):
                    a,b,c=(np.asarray(mesh.vertices[j]) for j in ids)
                    mesh.faces.append(ids if (np.cross(b-a,c-a)[1]<0)==bottom else ids[::-1])
                    mesh.colors.append("wing")
        for k in range(1,len(outline)-1):
            face=(rings[0][0],rings[0][k],rings[0][k+1])
            a,b,c=(np.asarray(mesh.vertices[j]) for j in face)
            mesh.faces.append(face if (np.cross(b-a,c-a)[1]<0)==bottom else face[::-1])
            mesh.colors.append("wing")


def generate(name):
    racer=name=="GaleSwallow"
    falcon=name=="StormFalcon"
    cloud=name=="CloudCurrent"
    body=PROFILES[name]
    ox,oy,oz=(0,.57,1.81) if racer else (0,1.22,1.38) if falcon else (0,1.00,2.16)
    if falcon:
        ox,oy,oz=np.array([ox,oy,oz])+GUARDIAN_HEAD_OFFSET
    parts={}
    def part(path,anchor):
        m=Sculpt()
        parts[path]=(np.array(anchor),m)
        return m
    m=part("Body",(0,0,0))
    z0,y0,w,h=body[-2]
    n=part("Neck",(0,y0,z0))
    bends=[(1.17,.40,.22,.23),(1.47,.46,.16,.18)] if racer else (
           [(.98,.66,.36,.35),(1.02,.98,.27,.28)] if falcon else
           [(1.30,.34,.215,.205),(1.48,.62,.18,.19),(1.59,.93,.15,.175),(1.83,1.04,.15,.16)])
    if falcon:
        falcon_breast(m,n)
    else:
        loft(m,body,"skin","cream")
        loft(n,[(z0-.12,y0,w*.91,h*.83),*bends,(oz,oy,.19,.17)],"skin","cream")
    head=part("Head",(ox,oy,oz))
    factor=1.20 if falcon else 1
    face=[(-.28,.055,.09,.10),(-.17,.08,.24,.235),(.03,.05,.268,.22),
          (.19,.015,.23,.15),(.36,-.02,.178,.102),(.48,-.015,.125,.084),(.52,-.035,.075,.044)]
    if falcon:
        face=[(-.34,.065,.08,.09),(-.26,.09,.212,.18),(-.15,.09,.274,.229),
              (0,.067,.279,.215),(.13,.043,.259,.169),(.27,.008,.216,.135),
              (.42,.006,.195,.112),(.52,.011,.166,.095),(.563,.011,.122,.078),
              (.583,.01,.076,.055),(.59,.01,.014,.015)]
    loft(head,[(oz+z*factor,oy+y*factor,w*factor,h*factor) for z,y,w,h in face],
         "skin","cream",24 if falcon else 14)
    for side,s in (("L",-1),("R",1)):
        ex=.229*factor
        eye=part("Eye"+side,(s*ex,oy+.102,oz+.135))
        if falcon:
            falcon_eye(eye,s,oy,oz)
            sweep(head,s,[(.241,oy+.148,oz+.252,.027,.024),(.293,oy+.183,oz+.127,.042,.037),
                          (.304,oy+.196,oz+.002,.037,.034),(.29,oy+.204,oz-.12,.014,.014)],"skin")
        else:
            eye.egg(s*ex,oy+.103,oz+.125,.047,.081,.088,"ink",10)
            eye.egg(s*(ex+.032),oy+.11,oz+.136,.027,.052,.06,"amber",10)
            eye.egg(s*(ex+.051),oy+.11,oz+.148,.012,.034,.015,"ink",8)
            sweep(head,s,[(.13,oy+.20,oz+.20,.047,.052),(.23,oy+.191,oz+.115,.061,.048),
                          (.31,oy+.196,oz-.12,.022,.018)],"jade")
        if falcon:
            head.egg(s*.127,oy+.110,oz+.564,.030,.015,.046,"ink",12)
            sweep(head,s,[(.265,oy+.02,oz+.24,.011,.008),(.234,oy-.029,oz+.43,.011,.011),
                          (.194,oy-.026,oz+.60,.007,.008),(.143,oy-.017,oz+.66,.003,.004)],"jade")
            horn=part("Horn"+side,(s*.185,oy+.20,oz-.1))
            sweep(horn,s,[(.145,oy+.15,oz+.01,.123,.113),(.215,oy+.26,oz-.095,.115,.105),
                          (.29,oy+.34,oz-.31,.09,.077),(.357,oy+.355,oz-.55,.065,.06),
                          (.43,oy+.357,oz-.77,.042,.041),(.492,oy+.412,oz-.91,.025,.027),
                          (.53,oy+.49,oz-.99,.006,.006)],"ivory")
            for x,y,z in [(.28,.33,-.28),(.385,.35,-.64)]:
                sweep(horn,s,[(x,oy+y,oz+z,.053,.054),(x+.04,oy+y+.065,oz+z-.075,.037,.035),
                              (x+.08,oy+y+.159,oz+z-.11,.008,.007)],"ivory")
            for j in range(4):
                y=oy+.145-.074*j
                sweep(head,s,[(.20,y,oz-.10,.068,.064),(.29,y+.014,oz-.23,.080,.059),
                              (.34,y+.018,oz-.36,.059,.043),(.38,y+.058,oz-.52-.026*j,.009,.009)],
                      "scale" if j%2==0 else "skin")
        else:
            head.egg(s*.093,oy+.040,oz+.42*factor,.025,.012,.034,"ink")
            horn=part("Horn"+side,(s*.185,oy+.20,oz-.1))
            sweep(horn,s,[(.17,oy+.17,oz-.12,.093,.088),(.29,oy+.27,oz-.30,.076,.069),
                          (.38,oy+.33,oz-.51,.051,.045),(.42,oy+(.56 if falcon else .37),oz-.77,.009,.009)],"ivory")
            for j in range(3):
                sweep(head,s,[(.16,oy+.10-j*.045,oz-.09,.064,.054),(.28+j*.025,oy+.15-j*.08,oz-.29,.083,.047),
                              (.39+j*.018,oy+.23-j*.14,oz-.54-j*.02,.009,.008)],"jade" if j!=1 else "accent")
        for hind in (False,True):
            z=(-.91 if hind else .65) if not cloud else (-1.07 if hind else .81)
            x=(.405 if falcon else .28) if not cloud else .23
            y=.12 if not cloud else .02
            r=(.225 if falcon and not hind else .16 if hind else .129) if not cloud else .102
            if falcon and hind:
                # Bury the proximal thigh in the flank, then turn the knee out and
                # forward before the narrower hock sweeps back toward the foot.
                leg=part("HindClaw"+side,(s*.24,.15,-.54))
                sweep(leg,s,[(.21,.23,-.55,.145,.17),(.34,.14,-.53,.201,.215),
                             (.465,-.045,-.41,.187,.193),(.52,-.20,-.30,.13,.133),
                             (.554,-.31,-.43,.096,.105),(.58,-.41,-.61,.077,.08),
                             (.59,-.49,-.66,.084,.073),(.585,-.665,-.61,.061,.064)],"skin")
                x=.505
                r=.16
                foot=-.61
            else:
                leg=part(("HindClaw" if hind else "Claw")+side,(s*x,y,z))
                sweep(leg,s,[(x,y+.11,z,r*.84,r*.87),(x+.055,y-.09,z+( .12 if hind else -.07),r,r),
                             (x+.07,-.32,z+(.15 if hind else -.14),r*.65,r*.65),
                             (x+.075,-.49,z+(-.06 if hind else -.10),r*.56,r*.56),
                             (x+.08,-.68,z+(-.13 if hind else .025),r*.44,r*.43)],"skin")
                foot=z+(-.13 if hind else .025)
            leg.egg(s*(x+.08),-.675,foot+.045,r*.81,.061,r*.99,"jade")
            for j in (-1,0,1):
                sweep(leg,s,[(x+.08+j*r*.35,-.68,foot+.07,.028,.028),
                             (x+.08+j*r*.49,-.70,foot+.16,.024,.021),
                             (x+.08+j*r*.51,-.71,foot+.22,.005,.005)],"ivory")
        w="Wing"+side
        root=(.16,.09,.46) if cloud else (.22,.24,.46) if racer else (.35,.49,.48)
        part(w,(s*root[0],*root[1:]))
        span=3.34 if racer else 2.75 if falcon else 2.88
        wrist=(1.38,.71,.55) if not falcon else (1.25,1.02,.68)
        tip=(span,.55,-.91 if racer else -.20 if falcon else -.65)
        rim=[root,(.83,.55,.57),wrist,tip,(span*.83,.43,-.64),(span*.75,.31,-1.15),
             (span*.62,.39,-.80),(span*.51,.24,-1.19),(span*.41,.34,-.68),(.84,.20,-.91),(.49,.24,-.51),(root[0]*.75,root[1]*.60,-.38)]
        if falcon:
            # Let the trailing membrane meet the flank just ahead of the pelvis.
            rim[1]=(.81,.56,.37)
            rim[-3:]=[(.80,.19,-1.05),(.30,.20,-.89),(-.20,.23,-.69)]
        hub=(wrist[0]-.10,wrist[1]-.045,wrist[2]-.19)
        membrane=part(w+"/Membrane",(s*1.35,.30,-.25))
        mirror=lambda pt:(s*pt[0],pt[1],pt[2])
        if falcon:
            guardian_sail(membrane,s,rim,hub)
        else:
            panel(membrane,[mirror(p) for p in rim],mirror(hub),
                  ["wing","wing","accent","wing","wing","wing","vein","wing","wing","wing","wing","wing"])
        arm=part(w+"/Arm",(s*1.35,.3,.3))
        if falcon:
            sweep(arm,s,[(.16,.36,.48,.082,.066),(.32,.415,.48,.125,.088),
                         (.48,.456,.465,.124,.088),(.61,.49,.43,.109,.084),(.70,.518,.395,.093,.078),
                         (.81,.56,.37,.076,.068),(.99,.775,.50,.063,.054),
                         (*wrist,.062,.053),(*tip,.012,.013)],"skin")
        else:
            sweep(arm,s,[(*root,.115,.101),(.83,.56,.57,.083,.070),(*wrist,.075,.063),(*tip,.012,.013)],"jade")
        for idx in (5,7,9):
            end=np.array(rim[idx]); mid=np.array(wrist)*.5+end*.5
            sweep(arm,s,[(*wrist,.042,.036),(*mid,.032,.026),(*end,.009,.008)],"vein")
        pin=part(w+"/Tip",(s*2.5,.3,-.1))
        sweep(pin,s,[(*wrist,.063,.062),(wrist[0]+.07,wrist[1]+.07,wrist[2]+.07,.043,.039),
                     (wrist[0]+.15,wrist[1]+.11,wrist[2]+.16,.005,.005)],"ivory")
    part("TailPivot",(0,.10,-1.20) if falcon else (0,0,-1))
    tail=part("TailPivot/Tail",(0,.01,-1.55))
    z,y=body[0][:2]
    tipz=z-(2.12 if cloud else 1.61)
    if falcon:
        # Continue the haunch contour through the moving joint. Bury the front
        # cap inside the pelvis so the tail can bend without exposing its rim.
        tipz=-3.48
        loft(tail,[(tipz,.22,.036,.031),(-3.16,.21,.063,.054),(-2.80,.175,.096,.081),
                   (-2.46,.143,.139,.115),(-2.18,.114,.19,.154),(-1.90,.103,.231,.183),
                   (-1.63,.091,.250,.210),(-1.37,.100,.293,.246),(-1.20,.116,.34,.279),
                   (-.99,.145,.375,.302)],"skin","cream",24)
    else:
        loft(tail,[(tipz,.31,.036,.035),(tipz+.37,.18,.075,.065),(z-.69,.045,.12,.115),
                   (z-.24,.10,.16,.14),(z+.24,y+.01,.19,.18)],"skin","cream")
    fan=part("TailPivot/TailTip",(0,.22 if falcon else .31,tipz))
    if falcon:
        loft(fan,[(tipz-.39,.255,.004,.005),(tipz-.26,.247,.014,.014),
                  (tipz-.11,.227,.027,.024),(tipz,.22,.037,.032),
                  (tipz+.12,.216,.043,.037)],"skin","cream",24)
    else:
        for s in (-1,1):
            edge=.83 if cloud else .31
            panel(fan,[(0,.25,tipz+.24),(s*edge*.7,.32,tipz+.03),(s*edge,.43,tipz-.28),
                       (s*edge*.75,.40,tipz-.30),(s*edge*.48,.37,tipz-.24),(0,.30,tipz-.19 if cloud else tipz+.02)],
                  (s*edge*.29,.38,tipz-.01),["wing","accent","cream","wing"])
    skin,wing,cream,jade,accent=PALETTES[name]
    colors=dict(skin=skin,wing=wing,cream=cream,jade=jade,accent=accent,ivory="e9d6b1",vein=jade,ink="182c32",amber="f5bd53")
    if falcon:
        colors["scale"]="70918b"
    data=dict(palette=[dict(key=k,hex=v) for k,v in colors.items()],parts=[])
    for path,(anchor,mesh) in parts.items():
        if falcon and path.startswith("HindClaw"):
            anchor=anchor+np.array([0,0,-.16])
            mesh.vertices=np.asarray(mesh.vertices)+np.array([0,0,-.16])
        if falcon and path.startswith(("Claw", "HindClaw")):
            # Attach on the lower flank while keeping planted toes at ground level.
            mesh.vertices = np.asarray(mesh.vertices)
            mesh.vertices[:,1] = -.70 + .77*(mesh.vertices[:,1]+.70)
            anchor[1] = -.70 + .77*(anchor[1]+.70)
        if falcon and path.startswith("Wing"):
            side = -1 if path.startswith("WingL") else 1
            anchor = adult_wing(anchor, side)
            if mesh.vertices:
                mesh.vertices = adult_wing(mesh.vertices, side)
        if falcon and path in ("TailPivot/Tail","TailPivot/TailTip"):
            # Bend the resting centreline distally; the animated root remains centred.
            mesh.vertices=adult_tail(mesh.vertices)
        groups=[]
        for c in dict.fromkeys(mesh.colors):
            faces=[f for f,shade in zip(mesh.faces,mesh.colors) if shade==c]
            used=sorted(set(i for f in faces for i in f))
            idx={v:i for i,v in enumerate(used)}
            group=dict(color=c,points=(np.array(mesh.vertices)[used]-anchor).round(5).flatten().tolist(),
                       indices=[idx[v] for f in faces for v in f])
            if hasattr(mesh,"blend"):
                group["neckBlend"]=[weight for i in used for weight in mesh.blend[i]]
            groups.append(group)
        data["parts"].append(dict(path=path,anchor=dict(zip("xyz",anchor.tolist())),groups=groups))
    path=OUT/(name+".hatchling")
    path.write_text(json.dumps(data,separators=(",",":")))
    file_meta(path,Path(str(SOURCE)+".meta"))

if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    file_meta(OUT,SOURCE.parent.with_suffix(".meta"))
    for name in PROFILES:
        generate(name)
