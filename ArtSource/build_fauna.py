"""Build faceted wildlife meshes and the contact sheets from the same triangle data.

Coordinates in the sculpt are lateral X, height Y, nose-forward Z. Each section
is (x, y, z, width radius, vertical radius) along a swept centreline.
"""
import json
import math
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/_Project/Resources/Fauna"
DATA = ROOT / "Assets/_Project/Data"

# Body, secondary coat, horn/element, muzzle/belly.
SPECIES = {
    "goblin": ("biped", "869754 526846 cdb67b adc489"),
    "lizardman": ("biped", "568e77 446961 e2ac67 a2be85"),
    "rabbit": ("hare", "b9855e 825745 f6b4a2 f5d9ab"),
    "lumen_hare": ("hare", "ede4ad 92b8a4 96ffdd fff8d8"),
    "deer": ("stag", "bd8050 785345 684838 f8ddaf"),
    "moon_deer": ("stag", "65749c 394764 b8ebff d6e0ef"),
    "sun_stag": ("stag", "d98244 995744 ffce54 ffe5a2"),
    "breeze_deer": ("stag", "80ae87 456f64 b6ec87 e3eac1"),
    "boar": ("boar", "986343 634643 f4d3a4 c68e78"),
    "shade_boar": ("boar", "695678 38394e cfb3ed a27f9f"),
    "iron_boar": ("boar", "697780 444957 c3dadd ae9490"),
    "moss_boar": ("boar", "826749 669451 d7d7a1 af9071"),
    "sheep": ("ram", "efdfbb b9aa93 b49167 625854"),
    "fire_goat": ("goat", "a25137 674044 ffa044 ffcd90"),
    "ember_ram": ("ram", "61515c 3c3947 ff9154 b47862"),
    "cinder_sheep": ("ram", "aa8277 775861 ff7847 e4bba1"),
    "cow": ("ox", "efe3ca 6c5048 c5ac84 e6afa2"),
    "bison": ("ox", "98704d 56423e dec39a 815e50"),
    "sea_ox": ("ox", "609891 395c67 9fe5df c8d9b6"),
    "wolf": ("hound", "8895a2 515b70 b9c4cb dbe1dc"),
    "cinder_fox": ("hound", "cf663d 673f46 ffab59 ffe1b5"),
    "ember_lizard": ("lizard", "b5523c 80414a ff9f49 efb36d"),
    "sun_lizard": ("lizard", "d18e43 9e5f43 ffe477 f5d896"),
    "rock_tortoise": ("tortoise", "8e996a 677569 c4b999 c6bf92"),
    "crab": ("crab", "a66b58 735657 d09a72 f2be91"),
    "salmon": ("fish", "72978f 475e69 e39285 d9d7b1"),
    "cloud_carp": ("fish", "92bbce 6889a9 dfefff f2e8d7"),
    "golden_koi": ("fish", "e2ac50 b36d3f ffe4a0 fff0cc"),
    "steam_eel": ("eel", "72a6a7 497885 dcefee eac8a1"),
    "thunder_eel": ("eel", "685c97 494366 ffc854 c6b9da"),
    "lotus_frog": ("frog", "8db575 527d68 f1a7b2 ccdd99"),
}
INK = "282a36"


class Sculpt:
    def __init__(self):
        self.vertices, self.faces, self.colors = [], [], []
        self.limbs = []

    def limb(self, start, pivot, phase):
        self.limbs.append((start, len(self.vertices), pivot, phase))

    def sweep(self, path, color, sides=7):
        """Join elliptical rings perpendicular to the spine, cap both ends."""
        points = np.array([p[:3] for p in path])
        rings = []
        for i, (x, y, z, rx, ry) in enumerate(path):
            direction = points[min(i+1, len(path)-1)] - points[max(i-1, 0)]
            direction /= np.linalg.norm(direction)
            ref = [0, 1, 0] if abs(direction[0]) > .9 else [1, 0, 0]
            v = np.cross(direction, ref)
            v /= np.linalg.norm(v)
            u = np.cross(v, direction)
            ring = []
            for j in range(sides):
                a = j * math.tau / sides
                ring.append(len(self.vertices))
                self.vertices.append(points[i] + rx*math.cos(a)*u + ry*math.sin(a)*v)
            rings.append(ring)
        def face(*ids):
            self.faces.append(ids)
            self.colors.append(color)
        for lo, hi in zip(rings, rings[1:]):
            for j in range(sides):
                k = (j+1) % sides
                face(lo[j], lo[k], hi[k])
                face(lo[j], hi[k], hi[j])
        for j in range(1, sides-1):
            face(rings[0][0], rings[0][j+1], rings[0][j])
            face(rings[-1][0], rings[-1][j], rings[-1][j+1])

    def egg(self, x, y, z, w, h, d, color, sides=8):
        self.sweep([(x,y,z+k*d,w*r,h*r) for k,r in
                    [(-1,.11),(-.68,.78),(0,1),(.68,.78),(1,.11)]], color, sides)


def sculpt(key, family, colors):
    coat, dark, accent, pale = colors.split()
    m = Sculpt()
    egg, tube = m.egg, m.sweep
    # Dimensions are relative to a nominal metre-long torso before fitting.
    def eyes(x,y,z,r=.04):
        for s in (-1,1):
            egg(s*x,y,z,r*.56,r,r,INK,6)
            egg(s*(x+r*.42),y+r*.34,z+r*.22,r*.19,r*.22,r*.2,"fff2cf",5)

    def legs(x,y,z,wide, color, bent=.0):
        for s in (-1,1):
            for e in (-1,1):
                start = len(m.vertices)
                toe = e*z + s*.027
                tube([(s*x,y,toe,wide,wide),(s*x,y*.50,toe-e*bent,wide*.72,wide*.7),
                      (s*x,.065,toe+.02,wide*.55,wide*.55)],color)
                egg(s*x,.063,toe+.04,wide*.67,.064,wide*.93,dark,6)
                m.limb(start,(s*x,y,toe),0 if s==e else .5)

    def ears(x,y,z,length,width):
        for s in (-1,1):
            tube([(s*x,y,z,width,.085),(s*(x+.07),y+length*.52,z-.035,width*.95,.055),
                  (s*(x+.13),y+length,z-.09,.009,.013)],coat)
            tube([(s*x,y+.05,z+.07,width*.45,.019),(s*(x+.07),y+length*.54,z+.015,width*.5,.018),
                  (s*(x+.11),y+length*.84,z-.055,.008,.009)],accent)

    if family in ("stag","ox","ram","goat","boar","hound"):
        tall = family == "stag"
        stocky = family in ("ox","boar","ram")
        y = .82 if tall else .54 if stocky else .60
        w = .38 if stocky else .235
        h = .34 if stocky else .235
        legs(w*.69,y,.39,.108 if stocky else .074,coat,.075)
        egg(0,y,-.035,w,h,.66,coat,10)
        hy = y + {"stag":.43,"ox":.12,"ram":.16,"goat":.28,"boar":.02,"hound":.19}[family]
        tube([(0,y,.27,w*.82,h*.88),(0,hy,.50,w*.69,h*.68)],dark if key=="bison" else coat,9)
        hw = .225 if stocky else .162
        egg(0,hy,.57,hw,hw*1.05,.245,coat)
        egg(0,hy-.063,.76,hw*.80,hw*.63,.17,pale)
        eyes(hw*.90,hy+.045,.655)
        if family in ("stag","hound","goat"):
            ears(hw*.67,hy+.10,.52,.27 if family=="hound" else .17,.08)
        else:
            for s in (-1,1):
                tube([(s*hw*.72,hy+.07,.53,.085,.07),(s*(hw+.16),hy+.09,.47,.025,.035)],coat)
        if tall:
            for s in (-1,1):
                tube([(s*.08,hy+.13,.55,.043,.049),(s*.19,hy+.39,.48,.038,.039),
                      (s*.31,hy+.58,.32,.028,.027),(s*.36,hy+.72,.37,.008,.009)],accent)
                for x,dy,z in [(.19,.39,.48),(.29,.56,.36)]:
                    tube([(s*x,hy+dy,z,.033,.032),(s*(x+.055),hy+dy+.13,z+.14,.009,.009)],accent)
                for j in range(3):
                    egg(s*w*.91,y+.07,-.26+j*.14,.019,.036,.046,pale,5)
        elif family in ("ram","ox","goat"):
            for s in (-1,1):
                if family=="ram":
                    path=[(.14,.12,.54,.09),(.27,.23,.50,.085),(.34,.12,.40,.068),(.32,-.015,.46,.049),(.28,.016,.56,.018)]
                else:
                    path=[(.13,.13,.54,.077),(.29,.23,.51,.069),(.39,.36,.42,.042),(.40,.49,.32,.012)]
                tube([(s*x,hy+dy,z,r,r) for x,dy,z,r in path],accent)
            if family=="ram":
                for s in (-1,1):
                    for j in range(3):
                        egg(s*.21,y+.13,-.39+j*.31,.21,.225,.24,coat)
            if key=="cinder_sheep":
                for x,z in [(-.09,-.24),(.13,.04)]:
                    egg(x,y+.42,z,.14,.083,.14,accent)
            if key=="cow":
                for s in (-1,1):
                    for dy,z,r in [(.04,-.26,.18),(.105,.095,.11)]:
                        egg(s*w*.87,y+dy,z,.065,r,r*1.36,dark)
            if key=="bison":
                egg(0,y+.15,.25,.41,.38,.40,dark)
            if family=="goat":
                tube([(0,hy-.11,.71,.10,.08),(0,hy-.39,.67,.01,.01)],accent)
        elif family=="boar":
            for s in (-1,1):
                tube([(s*.13,hy-.09,.78,.055,.06),(s*.21,hy-.03,.81,.045,.045),
                      (s*.25,hy+.11,.79,.009,.009)],accent)
            for j in range(5):
                z=-.39+j*.17
                egg(0,y+.285,z,.14,.11+(j%2)*.037,.14,dark,6)
        if family=="hound":
            tube([(0,y,-.51,.105,.10),(.04,y+.04,-.78,.17,.15),
                  (.11,y+.20,-.97,.14,.14)],coat)
            tube([(.11,y+.20,-.97,.14,.14),(.15,y+.35,-1.10,.014,.02)],pale)
            egg(0,hy-.034,.888,.072,.055,.062,INK)
        else:
            tube([(0,y+.10,-.58,.073,.065),(.04,y-.13,-.67,.055,.048),
                  (.045,y-.19,-.65,.03,.03)],dark)
    elif family=="biped":
        reptile = key=="lizardman"
        egg(0,.53,0,.20,.27,.15,coat)
        egg(0,.87,.055,.19,.17,.17,coat)
        egg(0,.83,.18,.144,.092,.17 if reptile else .076,pale)
        eyes(.163,.90,.12,.031)
        for side in (-1,1):
            start=len(m.vertices)
            tube([(side*.10,.42,0,.085,.08),(side*.12,.23,.04,.065,.06),
                  (side*.12,.065,0,.046,.05)],dark)
            egg(side*.12,.06,.04,.067,.059,.097,coat)
            m.limb(start,(side*.1,.42,0),0 if side<0 else .5)
            start=len(m.vertices)
            tube([(side*.15,.69,0,.07,.07),(side*.245,.52,-.025,.052,.048),
                  (side*.24,.42,.08,.048,.052)],coat)
            m.limb(start,(side*.15,.69,0),.5 if side<0 else 0)
            if not reptile:
                tube([(side*.14,.89,.01,.075,.07),(side*.33,.96,-.03,.015,.015)],coat)
        if reptile:
            tube([(0,.41,-.06,.11,.095),(0,.24,-.28,.08,.066),
                  (.075,.13,-.49,.024,.022)],coat)
            for j in range(3):
                tube([(0,.89+j*.032,-.10+j*.055,.036,.05),
                      (0,1.01+j*.037,-.13+j*.054,.007,.009)],accent)
    elif family=="hare":
        egg(0,.30,-.13,.27,.30,.36,coat)
        egg(0,.49,.21,.21,.21,.23,coat)
        for s in (-1,1):
            start=len(m.vertices)
            egg(s*.18,.19,-.20,.15,.175,.19,dark)
            egg(s*.17,.065,-.08,.10,.061,.22,coat)
            m.limb(start,(s*.16,.28,-.2),0)
            start=len(m.vertices)
            egg(s*.12,.085,.18,.078,.085,.12,pale)
            m.limb(start,(s*.12,.2,.18),.5)
        ears(.083,.62,.18,.43,.079)
        eyes(.182,.535,.29)
        egg(0,.46,.42,.056,.039,.04,dark)
        egg(0,.33,-.48,.12,.14,.13,pale)
    elif family in ("lizard","tortoise","frog"):
        turtle = family=="tortoise"
        frog = family=="frog"
        egg(0,.26,0,.34,.22,.49,coat)
        for s in (-1,1):
            for e in (-1,1):
                start=len(m.vertices)
                tube([(s*.23,.22,e*.26,.09,.09),(s*.40,.13,e*.30-.08,.08,.07),
                      (s*.43,.06,e*.30+.09,.055,.039)],coat)
                egg(s*.43,.045,e*.30+.13,.075,.042,.10,pale)
                m.limb(start,(s*.23,.22,e*.26), (0 if e<0 else .5) if frog else (0 if s==e else .5))
        egg(0,.27,.43,.26 if frog else .18,.14,.20,coat)
        eyes(.215 if frog else .155,.34,.51)
        if turtle:
            egg(0,.39,-.06,.40,.305,.52,dark,10)
            for x,z in [(0,.20),(-.20,-.025),(.20,-.025),(0,-.26)]:
                egg(x,.59,z,.16,.094,.16,accent,6)
        elif frog:
            egg(0,.46,-.07,.32,.038,.31,dark)
            for j in range(5):
                a=j*math.tau/5
                egg(.081*math.cos(a),.515,-.08+.081*math.sin(a),.069,.056,.075,accent)
        else:
            tube([(0,.24,-.34,.14,.13),(.045,.18,-.65,.09,.075),(.18,.16,-.91,.044,.04),
                  (.27,.18,-1.06,.008,.009)],coat)
            for j in range(5):
                z=-.38+j*.17
                tube([(0,.41,z,.059,.08),(0,.57+.05*(j%2),z-.06,.01,.012)],accent)
    elif family=="crab":
        egg(0,.27,-.02,.43,.22,.34,coat)
        for s in (-1,1):
            for j in range(3):
                start=len(m.vertices)
                z=-.25+j*.16
                tube([(s*.31,.22,z,.068,.07),(s*.50,.19,z-.07,.057,.05),
                      (s*.63,.025,z-.12,.015,.012)],dark)
                m.limb(start,(s*.31,.22,z),((j+(s>0))%2)*.5)
            tube([(s*.29,.23,.17,.083,.09),(s*.48,.30,.30,.09,.088)],coat)
            egg(s*.49,.33,.38,.145,.10,.15,accent)
            for k in (-1,1):
                tube([(s*.49+k*.069,.34,.45,.052,.05),(s*.49+k*.044,.38,.61,.013,.014)],accent)
        eyes(.18,.42,.19,.055)
    elif family in ("fish","eel"):
        eel=family=="eel"
        path=[(.20,.32,-1.04,.018,.03),(.20,.28,-.74,.083,.09),(-.11,.29,-.28,.11,.12),
              (0,.32,.14,.14,.15),(0,.34,.49,.155,.135),(0,.32,.64,.064,.06)] if eel else [
              (0,.35,-.66,.041,.059),(0,.35,-.38,.095,.146),(0,.35,.01,.18,.265),
              (0,.35,.35,.156,.21),(0,.33,.57,.066,.08)]
        tube(path,coat,10)
        eyes(.142,.385,.41,.036)
        for sign in (-1,1):
            tube([(path[0][0],.33,path[0][2],.045,.071),
                  (path[0][0],.33+sign*.20,path[0][2]-.17,.022,.08),
                  (path[0][0],.33+sign*.25,path[0][2]-.22,.009,.011)],accent)
            tube([(sign*.10,.28,.21,.06,.06),(sign*.27,.16,.02,.012,.03)],pale)
        tube([(0,.49,-.15,.057,.17),(0,.78 if not eel else .60,-.19,.022,.10),
              (0,1.06 if key=="salmon" else .81,-.27,.008,.012)],accent)
        for j in range(4):
            for s in (-1,1):
                egg(s*(.15 if not eel else .12),.39,-.12+j*.087,.035,.025,.032,dark,6)
    # Elemental anatomy is visible from the rider's high three-quarter view.
    if key=="iron_boar":
        for z in (-.31,-.06,.19):
            egg(0,.78,z,.36,.145,.20,"98a7a7",6)
    if key in ("moss_boar","breeze_deer"):
        for side in (-1,1):
            for j in range(3):
                z=-.30+j*.17 if key=="moss_boar" else .42+j*.045
                y=.86 if key=="moss_boar" else 1.59+j*.09
                x=.12 if key=="moss_boar" else .21
                tube([(side*x,y,z,.016,.022),(side*(x+.075),y+.065,z-.06,.036,.07),
                      (side*(x+.13),y+.09,z-.15,.005,.009)],accent if key=="breeze_deer" else "92af64",5)
    if key=="moon_deer":
        for side in (-1,1):
            tube([(side*.31,hy+.57,.32,.033,.035),(side*.39,hy+.72,.33,.029,.03),
                  (side*.39,hy+.83,.44,.018,.02),(side*.36,hy+.85,.52,.005,.008)],accent)
    if key=="sun_stag":
        for side in (-1,1):
            for j in range(3):
                tube([(side*(.12+j*.065),hy+.27+j*.10,.49-j*.055,.027,.03),
                      (side*(.095+j*.058),hy+.52+j*.12,.51-j*.055,.008,.01)],accent,5)
    if key=="golden_koi":
        for x,z,r in [(.08,.17,.115),(-.055,-.10,.10),(.065,-.27,.065)]:
            egg(x,.50,z,r,.068,r*1.35,"f9de98",7)
    if key=="thunder_eel":
        for j in range(3):
            z=-.56+j*.23
            tube([(0,.39,z,.028,.06),(0,.52,z-.07,.025,.042),
                  (0,.57,z-.035,.008,.009)],accent,5)
    return m

def prepare(key):
    family, colors = SPECIES[key]
    model = sculpt(key, family, colors)
    path = DATA / f"Food_{key}.asset"
    hybrid = not path.exists()
    if hybrid:
        path = DATA / f"Farm/Hybrid_{key}.asset"
    data = path.read_text(encoding="utf-8-sig")
    name = json.loads(re.search(r'^  displayName: (.+)$', data, re.M)[1])
    size = np.array([.99,.77,1.32]) if hybrid else np.array([
        float(v) for v in re.search(r'bodySize: {x: (.*?), y: (.*?), z: (.*?)}', data).groups()])
    pts = np.array(model.vertices)
    low, high = pts.min(axis=0), pts.max(axis=0)
    center = np.array([(low[0]+high[0])/2,low[1],(low[2]+high[2])/2])
    pts -= center
    # Keep the species' sculpt proportions. Anchor feet at the gameplay floor.
    fit = size[1]/(high[1]-low[1]) if family=="biped" else size[2]*1.12/(high[2]-low[2])
    pts *= fit
    if key=="salmon":
        pts[:,1] *= (size[1]+.42/math.sqrt(2))/max(pts[:,1])
    pts[:,1] -= size[1]/2
    model.vertices = pts
    palette = list(dict.fromkeys(model.colors))
    payload = dict(points=(pts/size).round(5).flatten().tolist(),
                   triangles=np.array(model.faces).flatten().tolist(),
                   palette=palette, swatches=[palette.index(c) for c in model.colors])
    payload["gait"] = {"biped":"Biped","hare":"Hop","frog":"Hop","crab":"Crab","fish":"Fish","eel":"Eel"}.get(family,"Walk")
    payload["size"] = size.tolist()
    payload["limbs"] = [dict(start=start,end=end,phase=phase,
                             pivot=((np.array(pivot)-center)*fit/size-[0,.5,0]).round(5).tolist())
                        for start,end,pivot,phase in model.limbs]
    (OUT/f"{key}.fauna").write_text(json.dumps(payload,separators=(",",":")),encoding="ascii")
    return name, model


def render(model, width, height, wire=False, plain=False):
    pts = np.array(model.vertices)
    view = np.array([.82,.42,.54])
    view /= np.linalg.norm(view)
    side = np.cross(view,[0,1,0])
    side /= np.linalg.norm(side)
    up = np.cross(side,view)
    xy = np.column_stack([pts@side, -pts@up])
    scale = min((width*.83)/np.ptp(xy[:,0]), (height*.86)/np.ptp(xy[:,1]))
    xy = (xy-(xy.max(0)+xy.min(0))*.5)*scale + [width*.5,height*.50]
    img = Image.new("RGBA",(width,height))
    draw = ImageDraw.Draw(img)
    light = np.array([.38,.85,-.15])
    faces = np.asarray(model.faces)
    tri = pts[faces]
    normals = np.cross(tri[:,1]-tri[:,0],tri[:,2]-tri[:,0])
    normals /= np.maximum(np.linalg.norm(normals,axis=1)[:,None],1e-9)
    for i in np.argsort(tri.mean(axis=1)@view):
        if normals[i]@view <= 0: continue
        col = "bfa887" if plain else model.colors[i]
        shade = .76 + .28*max(0,normals[i]@light)
        rgb = tuple(min(255,int(int(col[j:j+2],16)*shade)) for j in (0,2,4))
        draw.polygon([tuple(p) for p in xy[faces[i]]],fill=rgb,outline=(103,87,72) if wire else rgb)
    return img


def sheets(models):
    fonts = Path("C:/Windows/Fonts")
    def font(size,bold=False):
        return ImageFont.truetype(str(fonts/("malgunbd.ttf" if bold else "malgun.ttf")),size)
    paper="#f4efdf"; ink="#263c38"; muted="#51665b"
    for hybrid, title, filename in [(False,"야생 동물","WildFauna"),(True,"농장 조합 동물","FarmFauna")]:
        keys = [k for k in models if (DATA/f"Farm/Hybrid_{k}.asset").exists()==hybrid]
        cols=4; cell=252; row=200
        rows=math.ceil(len(keys)/cols)
        im=Image.new("RGB",(cols*cell+48,122+row*rows),paper); d=ImageDraw.Draw(im)
        d.text((30,18),"DRAGON RECIPE    /    FIELD NOTES",font=font(16,True),fill=muted)
        d.text((26,40),title,font=font(40,True),fill=ink)
        for i,k in enumerate(keys):
            x=24+i%cols*cell; y=106+i//cols*row
            name,m=models[k]
            d.line((x+7,y,x+cell-7,y),fill="#c7c8b5",width=1)
            pic=render(m,480,286).resize((240,143),Image.Resampling.LANCZOS)
            im.paste(pic,(x+6,y+6),pic)
            d.text((x+12,y+148),name,font=font(22,True),fill=ink)
            for j,c in enumerate(SPECIES[k][1].split()):
                d.rectangle((x+13+j*18,y+181,x+26+j*18,y+185),fill="#"+c)
        im.save(ROOT/f"Docs/{filename}.png")
    m=models["moon_deer"][1]
    im=Image.new("RGB",(1008,355),paper); d=ImageDraw.Draw(im)
    d.text((24,12),"달사슴 제작 과정",font=font(28,True),fill=ink)
    for i,(label,wire,plain) in enumerate([("삼각형 메시",True,True),("면과 실루엣",False,True),("달빛 팔레트",False,False)]):
        pic=render(m,600,425,wire,plain).resize((300,212),Image.Resampling.LANCZOS)
        im.paste(pic,(i*336+18,66),pic)
        d.text((i*336+30,293),label,font=font(22,True),fill=ink)
    im.save(ROOT/"Docs/FaunaMaking.png")


if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    sheets({k:prepare(k) for k in SPECIES})
