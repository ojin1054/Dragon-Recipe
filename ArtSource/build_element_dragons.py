"""Build the playable elemental adults from the approved Storm Falcon rig and sculpture."""
import json
from pathlib import Path
import re
import uuid

import numpy as np
from build_fauna import Sculpt
from build_settlements import solid

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/_Project/Art/Hatchling/Apricot.hatchling"
FALCON = ROOT / "Assets/_Project/Art/WindAdults/StormFalcon.hatchling"
OUT = ROOT / "Assets/_Project/Resources/DragonForms"

GUARDIAN_HEAD_OFFSET = np.array([0, -.12, .49])


def adult_wing(points, side):
    # Set the hinge in the outer shoulder, lift the wrist, and rake the long
    # outer fingers aft. Apply the same contour to ribs, membrane and ornaments.
    v = np.asarray(points, dtype=float).copy()
    reach = np.maximum(side*v[...,0] - .35, 0)
    v[...,0] += side*(.12 + .30*reach)
    v[...,1] += .15 + .49*np.minimum(reach/.90, 1) - .19*np.maximum(reach-.90, 0)
    v[...,2] += .20 - .37*np.maximum(.48-v[...,2], 0) - .86*np.maximum(reach-.90, 0)
    # Relax wrist camber and fan the fingers outward in the selected first wing design.
    f=np.clip(reach/.65,0,1)
    v[...,0]+=side*.11*reach
    v[...,1]+=(.73-v[...,1])*.50*f
    v[...,2]+=.44*np.clip(reach/2.4,0,1)
    return v


# Skin, wing membrane, throat, ridges, accent, horns, iris.
PALETTES = {
    "Ember":   "a94f3c df8046 f2cb87 623741 ffaf48 c29267 ffd677",
    "Tide":    "357a8d 71bbbb c7dfcd 28586c 9ce4d6 d0ded1 f0c66f",
    "Hunter":  "6a8064 839357 d8c597 495648 cb9b56 91744d f6c96e",
    "Radiant": "bd9c62 e5bd75 f5e5b1 846649 ffe8a5 e9d39a fff0a8",
    "Umbra":   "554e70 756588 c8bcc5 38354f bd8eb9 c7acc2 e8afda",
    "Prism":   "66918e b4a2c3 e9d9be 536878 96dbcf d1ccd3 f3d6a1",
}


def file_meta(path, template):
    meta = Path(str(path)+".meta")
    if not meta.exists():
        text = template.read_text()
        text = re.sub(r"(?m)^guid: .+$","guid: "+uuid.uuid5(uuid.NAMESPACE_URL,"dragon-recipe/"+path.name).hex,text)
        meta.write_text("\n".join(l.rstrip() for l in text.splitlines())+"\n")


def proportions(points, form, path):
    # Use the same continuous deformation on both sides of each moving joint.
    v = points.copy()
    x,y,z = points.T
    high = np.clip((y-.15)/1.15,0,1)
    # Smoothstep flattens the curve around the head, keeping the eyelids seated.
    high = high*high*(3-2*high)
    width, length, lift, reach, span = {
        "Ember":(1.03,1.05,.01,.12,1.04), "Tide":(.83,1.24,-.09,.28,1.01),
        "Hunter":(1.20,.96,-.17,.12,.94), "Radiant":(.92,1.04,.22,.02,1.11),
        "Umbra":(.90,1.12,-.13,.24,1.13), "Prism":(1.03,1.06,.07,.03,1.02),
    }[form]
    v[:,0] *= width
    v[:,2] = z*length + high*reach
    v[:,1] += high*lift
    if path.startswith("Wing"):
        distal=np.maximum(np.abs(x)-.60,0)
        v[:,0]+=np.sign(x)*distal*(span-width)
        if form=="Umbra": v[:,2]-=.35*distal
        if form=="Tide": v[:,1]+=.10*np.sin(2.1*distal)
    if path.startswith("TailPivot") and form in ("Tide","Umbra"):
        v[:,2]-=.19*np.maximum(-z-1.15,0)
    return v


def leaf(mesh,base,tip,width,color):
    base,tip=np.array(base),np.array(tip)
    axis=tip-base
    side=np.array([-axis[2],0,axis[0]])
    side*=width/np.linalg.norm(side)
    middle=base+.49*axis
    solid(mesh,[base,middle+side,tip,middle-side,middle+[0,.055,0],middle-[0,.036,0]],
          [(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,1,5),(1,2,5),(2,3,5),(3,0,5)],color)


def crystal(mesh,x,y,z,h,r,lean,color):
    mesh.sweep([(x,y,z,r*.52,r*.54),(x+lean*.34,y+h*.33,z-.04,r,r*.8),
                (x+lean*.76,y+h*.75,z-.10,r*.74,r*.64),
                (x+lean,y+h,z-.15,.008,.008)],color,5)


def motifs(form,path):
    m=Sculpt()
    side=-1 if "L" in path else 1
    if path in ("HornL","HornR"):
        s=side
        if form=="Hunter":
            for j in range(3):
                x=.26+.072*j; y=1.45+.10*j; z=1.16-.14*j
                m.sweep([(s*x,y,z,.077,.081),(s*(x+.17),y+.17,z-.08,.062,.056),
                         (s*(x+.24),y+.32,z-.17,.010,.010)],"ivory",8)
                leaf(m,(s*(x+.10),y+.14,z-.06),(s*(x+.34),y+.31,z-.22),.084,"leaf")
        elif form=="Umbra":
            m.sweep([(s*.25,1.45,1.19,.095,.087),(s*.46,1.62,1.04,.082,.073),
                     (s*.58,1.79,.81,.054,.048),(s*.53,1.88,.62,.033,.031),
                     (s*.42,1.89,.53,.007,.007)],"jade",9)
        elif form=="Prism":
            crystal(m,s*.24,1.46,1.18,.50,.13,s*.20,"aqua" if s==1 else "violet")
    if path=="Head" and form=="Tide":
        for s in (-1,1):
            bases=[(s*.22,1.32,1.32),(s*.58,1.69,1.10),(s*.50,1.48,1.05),
                   (s*.69,1.47,.94),(s*.49,1.33,1.01),(s*.58,1.22,.95),(s*.24,1.24,1.22)]
            solid(m,bases+[(s*.36,1.37,1.24)],
                  [(i,(i+1)%7,7) for i in range(7)]+[(6,5,4,3,2,1,0)],"accent")
    if path=="Body":
        for j in range(5):
            z=.53-j*.28
            y=[.89,.78,.57,.43,.40][j]
            h=.67-.067*j
            if form=="Prism":
                crystal(m,0,y-.06,z,h,.135,(-1)**j*.10,["aqua","violet","coral","accent","aqua"][j])
            elif form in ("Ember","Tide","Umbra"):
                sweep=.48 if form=="Umbra" else .30
                m.sweep([(0,y-.085,z,.105,.15),(.02,y+h*.27,z-.04,.135,.19),
                         (.035,y+h*.66,z-.14,.077,.11),(0,y+h,z-sweep,.008,.008)],
                        "accent" if form=="Ember" or j%2 else "wing",8)
        if form=="Hunter":
            for s in (-1,1):
                for j in range(4):
                    z=.55-.28*j
                    leaf(m,(s*.21,.88-.13*j,z),(s*.49,.63-.10*j,z-.50),.20,"leaf" if j%2 else "wing")
    if path.endswith("/Membrane") and form in ("Hunter","Umbra"):
        for j in range(5):
            x=.63+.32*j
            y=.59+.18*np.sin(j*.72)
            endx=x+(.71 if form=="Umbra" else .43)
            leaf(m,(side*x,y,.28),(side*endx,.34,-.83-.06*(j%2)),.22 if form=="Hunter" else .13,
                 ("leaf" if form=="Hunter" else "accent") if j%2==0 else "wing")
    if path=="TailPivot/TailTip":
        for s in (-1,1):
            if form in ("Tide","Hunter"):
                width=.71 if form=="Tide" else .43
                leaf(m,(0,.29,-2.63),(s*width,.42,-3.20),.21,"leaf" if form=="Hunter" else "accent")
            if form=="Prism":
                crystal(m,s*.07,.27,-2.83,.26,.083,s*.13,"violet" if s==1 else "aqua")
    return m


def append_motifs(groups,mesh,anchor):
    for shade in dict.fromkeys(mesh.colors):
        faces=[f for f,c in zip(mesh.faces,mesh.colors) if c==shade]
        ids=sorted({i for f in faces for i in f})
        lookup={v:i for i,v in enumerate(ids)}
        group=next((g for g in groups if g["color"]==shade),None)
        if group is None:
            group=dict(color=shade,points=[],indices=[])
            groups.append(group)
        start=len(group["points"])//3
        group["points"].extend((np.asarray(mesh.vertices)[ids]-anchor).flatten().tolist())
        group["indices"].extend(start+lookup[i] for f in faces for i in f)


def generate(form):
    data=json.loads(FALCON.read_text())
    colors=dict(zip(("skin","wing","cream","jade","accent","ivory","amber"),PALETTES[form].split()))
    colors.update(vein=colors["jade"],leaf="9bac68",aqua="81cec8",violet="aa93d0",coral="e79d8d")
    palette={p["key"]:p["hex"] for p in data["palette"]}
    skin=bytes.fromhex(colors["skin"])
    cream=bytes.fromhex(colors["cream"])
    colors["scale"]=bytes(round(.72*a+.28*b) for a,b in zip(skin,cream)).hex()
    palette.update(colors)
    data["palette"]=[dict(key=k,hex=v) for k,v in palette.items()]
    for part in data["parts"]:
        path=part["path"]
        old=np.array([part["anchor"][axis] for axis in "xyz"],dtype=float)
        new=proportions(old.reshape(1,3),form,path)[0]
        motif=motifs(form,path)
        if path in ("Head","HornL","HornR") and motif.vertices:
            motif.vertices=np.asarray(motif.vertices)+GUARDIAN_HEAD_OFFSET
        if path.startswith("Wing") and len(motif.vertices):
            motif.vertices=adult_wing(motif.vertices, -1 if path.startswith('WingL') else 1)
        append_motifs(part["groups"],motif,old)
        for group in part["groups"]:
            points=np.asarray(group["points"]).reshape(-1,3)+old
            group["points"]=(proportions(points,form,path)-new).round(5).flatten().tolist()
        part["anchor"]=dict(zip("xyz",new.round(5).tolist()))
    return json.dumps(data,separators=(",",":"))


if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    for form in PALETTES:
        (OUT/(form+".hatchling")).write_text(generate(form))
    (OUT/"Grove.hatchling").write_bytes(FALCON.read_bytes())
