"""Author seven compatible element skins on the Apricot flight rig."""
import json
from copy import deepcopy
from pathlib import Path
import re
import uuid

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from build_fauna import Sculpt, render
from build_settlements import solid

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/_Project/Art/Hatchling/Apricot.hatchling"
OUT = ROOT / "Assets/_Project/Resources/DragonForms"
# Localized label, skin, membrane, belly, crest, accent, vein, wing span and sweep.
FORMS = {
    "Ember": ("불 · 잿불갈기", "b65942 ee9857 f6d6a1 793d43 ffca60 964d40", 1.01, .12),
    "Tide": ("물 · 여울지느러미", "408a9c 8ccec2 e0e7bd 326879 9defd7 598fa0", .99, .03),
    "Hunter": ("땅 · 이끼뿔", "63856a 92a461 e6d6a0 535e48 e8b358 778657", .90, -.13),
    "Grove": ("바람 · 바람제비", "377e7f 32697d e8d3a0 264957 f4a447 438888", 1.20, .39),
    "Radiant": ("빛 · 볕깃", "c8ae6c edce83 f9e8b6 977a53 fff4c9 c79462", 1.05, .05),
    "Umbra": ("어둠 · 밤초승", "685d82 81709b dfcbbe 453d59 d8aacd 584868", 1.04, .23),
    "Prism": ("균형 · 프리즘", "719795 b8a8c9 f0ddbb 576b82 afdbd3 927caa", 1.01, .10),
}


def file_meta(path, template):
    meta = Path(str(path)+".meta")
    if not meta.exists():
        text = template.read_text()
        text = re.sub(r"(?m)^guid: .+$", "guid: "+uuid.uuid5(uuid.NAMESPACE_URL,"dragon-recipe/"+path.name).hex,text)
        meta.write_text("\n".join(l.rstrip() for l in text.splitlines())+"\n")


def growth(mesh, points, color, sides=8):
    mesh.sweep(points,color,sides)


def blade(m, start, tip, width, color):
    """A leaf or flight feather, with a raised midrib and a pointed trailing edge."""
    start,tip=np.array(start),np.array(tip)
    direction=tip-start
    edge=np.array([-direction[2],0,direction[0]])
    edge*=width/np.linalg.norm(edge)
    mid=start+direction*.47
    solid(m,[start,mid+edge,tip,mid-edge,mid+[0,.052,0],mid-[0,.028,0]],
          [(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,1,5),(1,2,5),(2,3,5),(3,0,5)],color)


def accents(form, path):
    m = Sculpt()
    if path == "Body":
        for i in range(4):
            z=.47-i*.30
            y=.48-.025*abs(i-1)
            if form in ("Ember","Tide","Umbra","Prism"):
                h={"Ember":.63,"Tide":.50,"Umbra":.45,"Prism":.48}[form]*(1-i*.11)
                growth(m,[(0,y-.09,z,.075,.14),(.035,y+h*.52,z-.05,.093,.14),
                          (.018,y+h*.83,z-.14,.055,.085),(0,y+h,z-.24,.008,.009)],
                       ["coral","amber","aqua","lilac"][i] if form=="Prism" else "accent" if i%2==0 else "crest")
    if path in ("HornL","HornR"):
        s=-1 if path.endswith("L") else 1
        if form=="Tide":
            for j in range(3):
                growth(m,[(s*.30,.68,1.31,.07,.07),(s*.48,.70+.08*j,1.14,.11,.048),
                          (s*(.67+.055*j),.66+.14*j,.99,.008,.008)],"accent" if j==1 else "wing")
        elif form=="Prism":
            growth(m,[(s*.32,.93,1.14,.06,.06),(s*.40,1.12,1.04,.12,.10),
                      (s*.50,1.34,.93,.006,.006)],"aqua" if s==1 else "lilac",5)
        elif form=="Hunter":
            for i in range(2):
                z=1.12-.14*i
                growth(m,[(s*.37,1.02+i*.14,z,.08,.08),(s*(.53+.07*i),1.22+i*.08,z-.04,.063,.056),
                          (s*(.61+.08*i),1.35+i*.12,z-.16,.008,.008)],"bark")
                m.egg(s*(.57+i*.08),1.29+.11*i,z-.10,.062,.099,.043,"leaf",7)
        elif form in ("Radiant","Umbra"):
            growth(m,[(s*.36,1.02,1.10,.10,.083),(s*.52,1.19,1.02,.08,.07),
                      (s*.62,1.31,.85,.044,.04),(s*(.58 if form=="Umbra" else .68),1.39,.72,.007,.007)],"accent")
    if path=="TailPivot/TailTip":
        for s in (-1,1):
            if form in ("Tide","Grove","Ember","Radiant"):
                span=.54 if form=="Tide" else .34
                blade(m,(.17,.21,-2.36),(.17+s*span,.36,-2.94),.15 if form=="Tide" else .08,
                      "accent" if form!="Tide" else "wing")
    if path.endswith("/Membrane"):
        s=-1 if path.startswith("WingL") else 1
        for j in range(4):
            x=.83+.39*j
            if form=="Hunter":
                blade(m,(s*x,.47,.22),(s*(x+.41),.29,-.67),.23,"leaf" if j%2 else "crest")
            elif form in ("Radiant","Grove","Umbra"):
                blade(m,(s*x,.46,.17),(s*(x+.69),.27,-.62),.105,"accent" if j%2==0 else "crest")
    return m


def shape(points,path,form,span,sweep):
    v=points.copy()
    if path.startswith("Eye"):
        v[:,0]*=.93
        v[:,2]-=.026
    if path=="Head":
        v[:,0]*=1.06
    if path.startswith("Wing"):
        distance=np.maximum(0,np.abs(v[:,0])-.35)
        v[:,0]+=np.sign(v[:,0])*distance*(span-1)
        v[:,2]-=distance*sweep
        v[:,1]+=.17*np.sin(distance*1.65)
        if form=="Hunter": v[:,2]-=.15*np.clip(distance,0,1)
    if path in ("HornL","HornR"):
        height=np.maximum(0,v[:,1]-.9)
        v[:,2]-=height*(.88 if form=="Umbra" else .42)
    if path=="Body" and form=="Hunter": v[:,0]*=1.12
    return v


def generate(form):
    label,colors,span,sweep=FORMS[form]
    skin,wing,cream,crest,accent,vein=colors.split()
    palette=dict(skin=skin,wing=wing,cream=cream,jade=crest,vein=vein,accent=accent,crest=crest,
                 bark="806044",leaf="acb76e",coral="e79d95",aqua="89c9cc",lilac="ac98cd")
    data=json.loads(SOURCE.read_text())
    # Use separate hip anchors so the normal walk, landing and swim cycles drive all four feet.
    for foreleg in [p for p in data["parts"] if p["path"] in ("ClawL","ClawR")]:
        hind=deepcopy(foreleg)
        hind["path"]="Hind"+foreleg["path"]
        hind["anchor"]["z"]-=.89
        hind["anchor"]["x"]*=1.08
        data["parts"].append(hind)
    palette={**{p["key"]:p["hex"] for p in data["palette"]},**palette}
    data["palette"]=[dict(key=k,hex=v) for k,v in palette.items()]
    preview=Sculpt()
    for p in data["parts"]:
        anchor=np.array([p["anchor"][k] for k in "xyz"])
        m=accents(form,p["path"])
        for color in dict.fromkeys(m.colors):
            ids=[f for f,c in zip(m.faces,m.colors) if c==color]
            used=sorted(set(i for f in ids for i in f))
            local={v:i for i,v in enumerate(used)}
            p["groups"].append(dict(color=color,points=(np.array(m.vertices)[used]-anchor).flatten().tolist(),
                                    indices=[local[i] for f in ids for i in f]))
        for g in p["groups"]:
            world=shape(np.array(g["points"]).reshape(-1,3)+anchor,p["path"],form,span,sweep)
            g["points"]=(world-anchor).round(5).flatten().tolist()
            start=len(preview.vertices)
            preview.vertices.extend(world)
            faces=np.array(g["indices"]).reshape(-1,3)
            preview.faces.extend(faces+start)
            preview.colors.extend([palette[g["color"]]]*len(faces))
    path=OUT/(form+".hatchling")
    path.write_text(json.dumps(data,separators=(",",":")))
    file_meta(path,Path(str(SOURCE)+".meta"))
    # Present a three-quarter aerial view so both the face and wing planform are visible.
    yaw=np.deg2rad(34)
    rotation=np.array([[np.cos(yaw),0,np.sin(yaw)],[0,1,0],[-np.sin(yaw),0,np.cos(yaw)]])
    pitch=np.deg2rad(28)
    tilt=np.array([[1,0,0],[0,np.cos(pitch),-np.sin(pitch)],[0,np.sin(pitch),np.cos(pitch)]])
    preview.vertices=np.asarray(preview.vertices) @ tilt.T @ rotation.T
    return preview


if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    file_meta(OUT,OUT.parent/"Landscape.meta")
    page=Image.new("RGB",(1200,645),"#f3efe3")
    d=ImageDraw.Draw(page)
    font=ImageFont.truetype("malgunbd.ttf",20)
    for i,form in enumerate(FORMS):
        model=generate(form)
        x=(i%4)*300+(150 if i>=4 else 0)
        y=(i//4)*315
        tile=render(model,508,404).resize((300,239),Image.Resampling.LANCZOS)
        page.paste(tile,(x,y+22),tile)
        d.text((x+150,y+280),FORMS[form][0],fill="#2e4441",font=font,anchor="mm")
    page.save(ROOT/"Docs/ElementDragons.jpg",quality=94)
