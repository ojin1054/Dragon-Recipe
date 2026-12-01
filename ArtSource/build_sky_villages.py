"""Faceted sky fauna, village landmarks and people. Distances use Unity metres."""
import math
import re
import uuid
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from build_fauna import Sculpt, render
from build_landscape import OUT, ROOT, save
from build_settlements import beam, box, roof

CREATURES = {
    "sky_ray": ("69b6c1", "d1edde", "367891", "efc971"),
    "storm_roc": ("677da4", "f6e6ca", "35465f", "e7b557"),
    "cloud_wyvern": ("76ad98", "e1efd4", "35776d", "e8c77b"),
    "moon_bat": ("927fae", "e3d3e9", "564663", "f1d390"),
}
TRIBES = {
    "Human": ("cf956d", "355d78", "bf7148", "e9c381"),
    "Orc": ("90a462", "884d39", "514140", "e1c99b"),
    "Elf": ("e6bfa4", "417969", "83a08a", "e4c57d"),
}


def plume(m, start, middle, end, width, depth, color):
    m.sweep([(*start, width*.18, depth*.18), (*middle, width, depth),
             (*end, width*.045, depth*.045)], color, 7)


def wing(kind, colors):
    base, light, dark, accent = colors
    m = Sculpt()
    outlines = {
        "sky_ray": [(0,.40),(.52,.51),(1.18,.25),(1.55,-.22),(.89,-.27),(.35,-.53),(0,-.60)],
        "cloud_wyvern": [(0,.34),(.48,.52),(1.19,.34),(1.40,-.29),(.95,-.16),(.78,-.46),(.46,-.33),(.25,-.61),(0,-.39)],
        "moon_bat": [(0,.27),(.49,.51),(1.12,.33),(1.35,-.22),(.99,-.12),(.79,-.46),(.48,-.29),(.28,-.53),(0,-.37)],
        "storm_roc": [(0,.26),(.48,.38),(.85,.25),(1.19,-.06),(.99,-.22),(.56,-.38),(0,-.31)],
        "insect": [(0,.08),(.40,.27),(.86,.29),(1,.15),(.99,-.06),(.77,-.24),(.39,-.19),(0,-.06)],
    }
    outline = outlines[kind]
    ridge = (.42,.13,.13)
    # Closed, two-sided folds share a raised wrist and a contrasting underside.
    for i,(x,z) in enumerate(outline):
        xx,zz = outline[(i+1)%len(outline)]
        a=(x,.035*math.sin(x*2.4),z)
        b=(xx,.035*math.sin(xx*2.4),zz)
        idx=len(m.vertices)
        m.vertices.extend([ridge,a,b,(ridge[0],-.04,ridge[2])])
        m.faces.extend([(idx,idx+1,idx+2),(idx+3,idx+2,idx+1)])
        m.colors.extend([base if i%3 else dark, dark if i%3 else base])
        if i in (2,4,6):
            beam(m,ridge,a,.023,accent if kind=="insect" else light,.006)
    if kind=="storm_roc":
        for i in range(5):
            x=.19+i*.19
            plume(m,(x,.04,.13),(x+.15,.02,-.16),(x+.35,-.03,-.56+i*.043),.112,.054,
                  light if i in (1,4) else dark)
    return m


def creature(kind):
    base,light,dark,accent=CREATURES[kind]
    m=Sculpt()
    ray=kind=="sky_ray"
    bird=kind=="storm_roc"
    bat=kind=="moon_bat"
    h=.22 if ray else .47
    m.egg(0,0,0,.50,h,.70,base,10)
    m.egg(0,-h*.38,.12,.41,h*.71,.56,light,9)
    y=.12 if ray else .29
    m.egg(0,y,.51,.36,.21 if ray else .34,.38,base,10)
    for s in (-1,1):
        x=s*.237
        m.egg(x,y+.09,.76,.11,.115,.085,light)
        m.egg(x+s*.018,y+.092,.823,.068,.078,.042,"303143")
        m.egg(x+.017,y+.12,.858,.022,.022,.01,"fff4da",6)
        if bat or kind=="cloud_wyvern":
            plume(m,(s*.21,y+.18,.48),(s*(.49 if bat else .29),y+.41,.43),
                  (s*(.66 if bat else .34),y+(.33 if bat else .62),.27),.125,.088,dark)
        if ray:
            plume(m,(s*.25,.10,.60),(s*.29,.19,.84),(s*.32,.20,1.01),.077,.073,accent)
        if bird:
            m.egg(s*.19,-.44,.08,.095,.08,.14,accent)
    if bird:
        plume(m,(0,y,.73),(0,y-.01,.87),(0,y-.12,1.04),.16,.088,accent)
        for j in range(3):
            plume(m,((j-1)*.09,.51,.46),((j-1)*.13,.68,.35),((j-1)*.18,.77,.12),.068,.07,dark)
    elif not bat:
        m.sweep([(0.,-.02,-.45,.20,.16),(.04,.01,-.83,.115,.09),
                 (.14,.11,-1.13,.065,.05),(.23,.20,-1.40,.014,.014)],dark)
        for j in range(3):
            m.egg(0,h+.008,.22-j*.19,.083-.012*j,.025,.069,accent,6)
    else:
        m.egg(0,y-.035,.856,.105,.059,.075,dark)
    return m


def person(tribe, guard):
    skin,cloth,leather,trim=TRIBES[tribe]
    m=Sculpt()
    orc=tribe=="Orc"
    elf=tribe=="Elf"
    width=.35 if orc else .24 if elf else .26
    shoulder=1.44 if orc else 1.36 if elf else 1.22
    face=shoulder+.34
    for side in (-1,1):
        x=side*width*.57
        beam(m,(x,.16,0),(x,.84,0),.108,leather,.13)
        m.egg(x,.105,.047,.127,.101,.194,"443c38")
        beam(m,(side*width,shoulder-.02,0),(side*(width+.084),.86,.045),.127,cloth,.085)
        m.egg(side*(width+.085),.82,.057,.088,.119,.089,skin)
    m.sweep([(0.,.65,0.,width*1.05,.206),(0.,.90,0.,width*.89,.18),
             (0.,shoulder-.04,0.,width*1.18,.22),(0.,shoulder+.08,0.,width*.74,.146)],cloth,10)
    box(m,0,.91,0,width*1.94,.092,.39,leather)
    box(m,0,.91,.202,.096,.079,.025,trim)
    m.egg(0,face,0,width*.76,.244,.199,skin,10)
    for s in (-1,1):
        m.egg(s*.084,face+.027,.176,.033,.03,.025,"37303a")
        if orc:
            plume(m,(s*.11,face-.12,.163),(s*.13,face-.067,.221),(s*.14,face+.01,.224),.043,.038,trim)
        if elf:
            plume(m,(s*.13,face+.015,0),(s*.217,face+.05,-.01),(s*.33,face+.16,-.055),.055,.055,skin)
    hair="b7774f" if tribe=="Human" else trim if elf else "443e38"
    m.egg(0,face+.146,-.028,width*.79,.15,.197,hair)
    if guard:
        metal="82939a" if tribe=="Human" else leather if orc else "719b83"
        m.egg(0,face+.17,0,width*.84,.15,.21,metal)
        for s in (-1,1):
            m.egg(s*width,shoulder,0,.155 if orc else .128,.098,.20,metal)
        plume(m,(0,face+.23,-.02),(0,face+.35,-.065),(0,face+.40,-.18),.068,.066,trim)
    elif orc:
        beam(m,(-width,shoulder,.16),(width*.65,.96,.20),.069,trim)
    elif elf:
        for s in (-1,1):
            plume(m,(s*.15,shoulder+.08,-.12),(s*.20,1.05,-.19),(s*.25,.68,-.17),.134,.073,leather)
    else:
        m.egg(0,face+.18,0,.31,.045,.28,trim)
        m.egg(0,face+.238,0,.19,.095,.17,trim)
    return m


def landmark(tribe):
    m=Sculpt()
    if tribe=="Human":
        box(m,0,.24,0,2.65,.48,2.65,"7c8987")
        for x in (-.92,.92):
            for z in (-.92,.92):
                beam(m,(x,.4,z),(x,5.6,z),.16,"745140")
        for s in (-1,1):
            beam(m,(-.92,.62,s*.92),(.92,3.30,s*.92),.112,"966848")
            beam(m,(.92,.62,s*.92),(-.92,3.30,s*.92),.112,"966848")
        box(m,0,3.4,0,2.32,.23,2.32,"846348")
        m.egg(0,4.48,0,.58,.60,.58,"c6934c")
        m.egg(0,4.08,0,.69,.16,.69,"deb363")
        roof(m,2.9,2.92,5.54,7,"ab593e")
    elif tribe=="Orc":
        for x in (-.75,.75):
            beam(m,(x,0,0),(x*.77,5.72,-.12),.29,"695044",.17)
        for y,w in [(1.2,.92),(2.2,1.05),(3.4,1.18)]:
            m.egg(0,y,0,w,.49,.53,"a46742")
        m.egg(0,4.55,.09,1.02,.8,.63,"d2bf96")
        for s in (-1,1):
            m.egg(s*.41,4.63,.584,.22,.19,.10,"513c32")
            plume(m,(s*.79,4.82,0),(s*1.31,5.12,-.09),(s*1.50,5.95,-.21),.231,.18,"ead6a5")
            plume(m,(s*.53,4.18,.33),(s*.48,3.91,.44),(s*.37,3.60,.48),.14,.13,"ead6a5")
    else:
        for s in (-1,1):
            m.sweep([(s*1.24,0.,0.,.31,.29),(s*1.15,2.5,0.,.25,.21),
                     (s*1.52,4.23,0.,.18,.16),(s*.70,5.30,0.,.12,.10),(0.,5.68,0.,.06,.05)],"846448")
            for i in range(3):
                y=3.35+i*.56
                plume(m,(s*1.31,y,0),(s*1.73,y+.39,.05),(s*2.01,y+.75,0),.21,.16,"77956c")
        beam(m,(0,5.65,0),(0,4.86,0),.047,"c6aa6b")
        m.sweep([(0.,3.60,0.,.04,.04),(0.,4.20,0.,.43,.43),(0.,4.83,0.,.08,.08)],"e9cc83",8)
    return m


def combined(body, flap):
    m=Sculpt()
    for model,scale,offset in [(body,1,0),(flap,1,.30),(flap,-1,-.30)]:
        idx=len(m.vertices)
        for x,y,z in model.vertices:
            m.vertices.append((scale*x+offset,y+(.08 if offset else 0),z))
        for face in model.faces:
            m.faces.append(tuple(idx+i for i in (face if scale>0 else face[::-1])))
        m.colors.extend(model.colors)
    return m


def clean_meta(text):
    return "\n".join(line.rstrip() for line in text.splitlines()) + "\n"


def write(name,model):
    save(name,model)
    meta=OUT/(name+".landform.meta")
    if not meta.exists():
        template=clean_meta((OUT/"Cottage.landform.meta").read_text())
        meta.write_text(re.sub(r"(?m)^guid: .+$","guid: "+uuid.uuid5(uuid.NAMESPACE_URL,"dragon-recipe/"+name).hex,template))


def portrait(name, model):
    folder = OUT.parent / "Portraits"
    folder.mkdir(exist_ok=True)
    image = render(model, 320, 320).resize((128, 128), Image.Resampling.LANCZOS)
    image.save(folder / (name + ".png"))
    meta = folder / (name + ".png.meta")
    if not meta.exists():
        template = clean_meta((ROOT / "Assets/_Project/Art/Icons/icon_book.png.meta").read_text())
        template = template.replace("icon_book", name).replace("filterMode: 0", "filterMode: 1")
        meta.write_text(re.sub(r"(?m)^guid: .+$", "guid: " + uuid.uuid5(uuid.NAMESPACE_URL, "portrait/"+name).hex, template))
    folder_meta = folder.with_suffix(".meta")
    if not folder_meta.exists():
        folder_meta.write_text(re.sub(r"(?m)^guid: .+$", "guid: " + uuid.uuid5(uuid.NAMESPACE_URL, "dragon-recipe/portraits").hex,
                                      clean_meta(OUT.with_suffix(".meta").read_text())))


def bust(figure, cutoff):
    model = Sculpt()
    for face, color in zip(figure.faces, figure.colors):
        verts = [figure.vertices[i] for i in face]
        if min(v[1] for v in verts) > cutoff:
            start = len(model.vertices)
            model.vertices.extend(verts)
            model.faces.append((start, start+1, start+2))
            model.colors.append(color)
    return model


if __name__=="__main__":
    cards=[]
    for kind,label in zip(CREATURES,["둥실가오리","뚱보새","꼬마 와이번","졸린박쥐"]):
        body,flap=creature(kind),wing(kind,CREATURES[kind])
        write(kind,body)
        write(kind+"Wing",flap)
        model = combined(body,flap)
        portrait(kind, model)
        cards.append((label,model))
    for name,kind,colors in [
        ("GriffinFlight","storm_roc",("ae835a","f1ddae","69513f","d0b27c")),
        ("OwlFlight","storm_roc",("8795b0","e0e3e9","525c78","b3c2d2")),
        ("EmberFlight","moon_bat",("984836","dc9252","663539","eda853")),
        ("CavernFlight","moon_bat",("716477","bba4ae","504652","977d93")),
        ("WaspFlight","insect",("e2cf91","f2e9ce","a78357","967640")),
        ("LakeFlight","insect",("8bb8b5","c5e8db","639897","447f84"))]:
        write(name,wing(kind,colors))
    for tribe,label in zip(TRIBES,["인간","오크","엘프"]):
        for suffix,model,title in [("Landmark",landmark(tribe),"마을"),("Resident",person(tribe,False),"주민"),("Soldier",person(tribe,True),"병사")]:
            write(tribe+suffix,model)
            if suffix=="Resident":
                portrait(tribe, bust(model, {"Human":1.22,"Orc":1.44,"Elf":1.36}[tribe]))
            cards.append((label+" "+title,model))
    page=Image.new("RGB",(1040,900),"#f3eddf")
    draw=ImageDraw.Draw(page)
    font=ImageFont.truetype("malgunbd.ttf",18)
    for i,(label,model) in enumerate(cards):
        row=0 if i<4 else 1+(i-4)//3
        col=i if i<4 else (i-4)%3
        width=260 if i<4 else 346
        x,y=col*width,row*225
        tile=render(model,width,181)
        page.paste(tile,(x,y+4),tile)
        draw.text((x+width//2,y+201),label,anchor="mm",fill="#373b36",font=font)
    page.save(ROOT/"Docs/SkyAndTribes.jpg",quality=92)
