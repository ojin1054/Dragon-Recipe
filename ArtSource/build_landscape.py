"""Build the field props from rings of cut stone, swept wood and leaf fans."""
import json
import math
import random
from pathlib import Path

import numpy as np
from build_fauna import Sculpt

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/_Project/Resources/Landscape"


def strata(m, rng, origin, radii, tiers, sides=9, lean=0):
    """Each ring shares the stone footprint, so mineral bands follow its facets."""
    x,y,z = origin
    w,h,d = radii
    phase = rng.uniform(0,1)
    outline = [(math.cos(a+phase)*r,math.sin(a+phase)*r,rng.uniform(-.09,.09))
               for a,r in [(i*math.tau/sides,rng.uniform(.79,1.12)) for i in range(sides)]]
    rings = []
    for dy, radius, shades in tiers:
        ring = []
        for px,pz,dip in outline:
            ring.append(len(m.vertices))
            m.vertices.append((x+w*(px*radius+dy*lean),y+h*(dy+dip*radius),z+d*pz*radius))
        if rings:
            lo=rings[-1]
            for i in range(sides):
                j=(i+1)%sides
                color=rng.choice(shades)
                m.faces.extend([(lo[i],ring[i],ring[j]),(lo[i],ring[j],lo[j])])
                m.colors.extend((color,color))
        rings.append(ring)
    for ring,rev,color in [(rings[0],False,tiers[0][2][0]),(rings[-1],True,tiers[-1][2][0])]:
        for i in range(1,sides-1):
            m.faces.append((ring[0],ring[i+1],ring[i]) if rev else (ring[0],ring[i],ring[i+1]))
            m.colors.append(color)


SHALE=["57616a","637079","515b64","778389"]
MOSS=["8c9b55","a5aa64","758b55"]
GOLD=["f1bf82","d39c6c","ffdaa0"]


def boulder(m,rng,pos,size):
    strata(m,rng,pos,size,[(0,.76,SHALE),(.24,.99,SHALE),(.45,.90,SHALE),
            (.495,.91,GOLD),(.61,.97,SHALE),(.91,.84,SHALE),(1,.68,MOSS)],8,.26)


def stone():
    m=Sculpt(); rng=random.Random(231)
    boulder(m,rng,(-.07,-.50,.01),(.43,.98,.43))
    boulder(m,rng,(.31,-.49,.10),(.23,.48,.23))
    boulder(m,rng,(-.35,-.49,-.18),(.2,.30,.24))
    return m


def tree(seed):
    m=Sculpt(); rng=random.Random(seed)
    bark="79533e"; wood="946646"
    m.sweep([(0,0,0,.14,.13),(-.045,.11,0,.08,.075),(-.085,.36,.025,.059,.06),
             (.04,.59,.01,.052,.048),(.065,.76,-.02,.035,.03),(.21,.96,0,.009,.01)],bark,8)
    for i in range(6):
        a=i*math.tau/6
        m.sweep([(0,.11,0,.069,.066),(.09*math.cos(a),.035,.095*math.sin(a),.037,.031),
                 (.22*math.cos(a),.004,.19*math.sin(a),.006,.006)],bark,6)
    clusters=[(-.30,.70,-.10,.25),(.34,.79,.09,.24),(-.13,.90,.22,.22),
              (.12,.96,-.18,.22),(.18,1.07,.06,.24)]
    for j,(x,y,z,w) in enumerate(clusters):
        m.sweep([(-.02,y-.34,0,.039,.036),(x*.54,y-.18,z*.5,.031,.027),
                 (x*.84,y-.13,z*.8,.018,.019),(x,y-.045,z,.01,.008)],wood,7)
        for k in range(4):
            a=k*2.29+j
            p=(x+math.cos(a)*w*.50,y-.08+(k%3)*.023,z+math.sin(a)*w*.44)
            strata(m,rng,p,(w*1.06,.108,w*1.06),[(0,.6,["28534c"]),(.33,1,["386b57","44775d"]),
                    (.68,.84,["638e67","719864"]),(.98,.28,["90ab63","a3b56c"])],7,.48)
        for k in range(2):
            px=x+(.07 if k else -.07); pz=z+.08
            m.sweep([(px,y-.04,pz,.006,.006),(px-.016,y-.10,pz,.013,.014),
                     (px-.012,y-.145,pz,.004,.005)],"dca653",6)
    return m


def mineral_gate():
    m=Sculpt(); rng=random.Random(61)
    for s in (-1,1):
        for j in range(3):
            boulder(m,rng,(s*(.91+j*.07),-.045,j*.07),(.22,.40-j*.07,.25))
        for j in range(5):
            x=s*(.76+j*.064); z=.13+.09*(j%2)
            h=[.32,.52,.39,.62,.29][j]*(.85 if s==1 else 1)
            colors=["90cbb0","b4e7c4","76b9ae"] if s==-1 else ["e5aa60","f8cc85","ce9057"]
            strata(m,rng,(x,.13,z),(.064,h,.09),[(0,.88,colors),(.76,1,colors),(1,.036,colors)],5,s*.75)
    # Voussoirs fan around the entrance. The opening stays completely traversable.
    for j in range(13):
        a0 = j*math.pi/13+.009
        a1 = (j+1)*math.pi/13-.009
        mid = (a0+a1)/2
        start = len(m.vertices)
        for z in (-.09,.075):
            for radius,a in [(1,a0),(1,a1),(1.22,a1),(1.22,a0)]:
                lift=.02*math.sin(3*a)
                m.vertices.append((math.cos(a)*radius,math.sin(a)*1.16*radius+lift,z+.035*math.sin(5*mid)))
        for side,quad in enumerate([(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]):
            # Front faces point toward the runway (+Z).
            a,b,c,d=[start+k for k in quad]
            m.faces.extend([(a,c,b),(a,d,c)])
            shades = ["75766c","868476","777b79","6d7576"] if side==1 else SHALE
            color = rng.choice(shades)
            m.colors.extend([color,color])
        if 2<=j<=10 and j%3!=0:
            strata(m,rng,(math.cos(mid)*1.16,math.sin(mid)*1.16*1.16,.015),
                   (.12,.045,.11),[(0,1,MOSS),(.9,.83,MOSS)],7)
    return m


def save(name,m):
    p=list(dict.fromkeys(m.colors))
    data=dict(points=np.array(m.vertices).round(5).flatten().tolist(),
              triangles=np.array(m.faces).flatten().tolist(),palette=p,swatches=[p.index(c) for c in m.colors])
    (OUT/(name+".landform")).write_text(json.dumps(data,separators=(",",":")))


if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    save("WindTree",tree(87))
    save("VeinStone",stone())
    save("CalciteGate",mineral_gate())
