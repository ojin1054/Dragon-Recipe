"""Village silhouettes and the woven nursery bed for Dragon Recipe."""
import math
import random

import numpy as np
from build_landscape import Sculpt, save, strata, tree, OUT

WOOD="77513c"
TRIM="a57249"
HONEY="ffd88e"
SHALE=["78868a","80898b","949695","667781"]
HIDE=["c47e4b","ca925a","ae6947","d59c67"]


def solid(m,points,faces,color):
    start=len(m.vertices)
    pts=np.array(points)
    m.vertices.extend(pts)
    center=pts.mean(axis=0)
    for face in faces:
        ids=list(face)
        a,b,c=pts[ids[:3]]
        if np.dot(np.cross(b-a,c-a),a-center)<0:
            ids.reverse()
        for i in range(1,len(ids)-1):
            m.faces.append((start+ids[0],start+ids[i],start+ids[i+1]))
            m.colors.append(color)


def box(m,x,y,z,w,h,d,color):
    points=[(x+i*w/2,y+j*h/2,z+k*d/2) for j in (-1,1) for k in (-1,1) for i in (-1,1)]
    solid(m,points,[(0,1,3,2),(4,5,7,6),(0,1,5,4),(2,3,7,6),(0,2,6,4),(1,3,7,5)],color)


def beam(m,p,q,r,color,end=None):
    end=r if end is None else end
    m.sweep([(*p,r,r),(*q,end,end)],color,6)


def roof(m,width,depth,base,peak,color):
    pts=[(x,y,z) for z in (-depth/2,depth/2) for x,y in [(-width/2,base),(width/2,base),(0,peak)]]
    solid(m,pts,[(0,1,2),(3,4,5),(0,1,4,3),(1,2,5,4),(2,0,3,5)],color)


def cottage():
    m=Sculpt()
    box(m,0,.34,0,4.3,.68,3.65,"798586")
    box(m,0,1.72,0,4,2.2,3.45,"e2c397")
    roof(m,4.65,4.1,2.78,4.65,"ac5940")
    for x in (-1.89,0,1.89):
        for z in (-1.75,1.75):
            box(m,x,1.72,z,.17,2.2,.14,WOOD)
    for z in (-1.76,1.76):
        box(m,0,2.65,z,4.13,.19,.16,WOOD)
        for x in (-1.12,1.12):
            box(m,x,1.91,z,.86,.89,.17,WOOD)
            box(m,x,1.91,z,.64,.64,.19,HONEY)
            box(m,x,1.91,z,.078,.68,.22,TRIM)
    box(m,0,1,1.8,.82,1.7,.17,WOOD)
    for side in (-1,1):
        for k in range(1,5):
            f=k/5
            x=side*2.32*f; y=4.65-1.87*f+.04
            beam(m,(x,y,-2.05),(x,y,2.05),.055,"cc7951")
        for z in (-2.05,2.05):
            beam(m,(0,4.63,z),(side*2.34,2.76,z),.09,WOOD)
    box(m,1.25,3.86,-.87,.67,1.9,.71,"92918a")
    box(m,1.25,4.83,-.87,.83,.17,.88,"6c6c69")
    return m


def tent():
    m=Sculpt(); rng=random.Random(43)
    strata(m,rng,(0,0,0),(2.15,3.85,1.9),[(0,.91,HIDE),(.43,1,HIDE),(.55,.99,HIDE),(.93,.24,HIDE),(1,.15,[WOOD])],10)
    box(m,0,.91,1.7,1.12,1.81,.28,"483932")
    for s in (-1,1):
        m.sweep([(s*.84,0,1.79,.145,.15),(s*.79,1.65,1.80,.13,.13),
                 (s*.53,2.34,1.72,.085,.08),(s*.32,2.49,1.64,.015,.015)],"e2d1a5",7)
        for z in (-.36,.36):
            beam(m,(s*1.78,.22,z),(s*.13,3.98,z),.083,WOOD)
    return m


def arbor():
    m=tree(72)
    m.vertices=[(x*6.7,y*9,z*6.7) for x,y,z in m.vertices]
    rng=random.Random(83)
    strata(m,rng,(0,3.1,.42),(1.82,.35,1.55),[(0,.82,[WOOD]),(.8,1,[TRIM]),(1,.99,[TRIM])],12)
    strata(m,rng,(0,3.4,.45),(1.28,1.75,1.1),[(0,.84,[WOOD]),(.66,.98,["c5ac74"]),(1,.81,[WOOD])],10)
    strata(m,rng,(0,4.98,.46),(1.66,1.24,1.42),[(0,.98,["416c55"]),(.30,.89,["668c60"]),(.87,.26,["8ba467"]),(1,.04,["e4c57d"])],9,.12)
    for j in range(7):
        a=j*math.tau/7
        m.egg(1.15*math.cos(a),4.32,.44+1.02*math.sin(a),.21,.37,.20,HONEY,7)
    return m


def rampart(orc):
    m=Sculpt(); rng=random.Random(42)
    if orc:
        for i in range(9):
            z=-2.68+i*.67; y=rng.uniform(3.28,3.78)
            m.sweep([(0,0,z,.42,.40),(0,y-.48,z,.38,.37),(.03,y,z,.05,.035)],
                    rng.choice([WOOD,TRIM,"956644","845f49"]),7)
        for s in (-1,1):
            for h in (.85,2.5):
                beam(m,(s*.38,h,-3),(s*.38,h,3),.13,"544238")
    else:
        box(m,0,1.48,0,1.10,2.96,6,"5d686c")
        for row in range(4):
            z=-3
            while z<2.99:
                length=min(3-z, .75 if row%2 and z==-3 else 1.53)
                box(m,0,.37+row*.73,z+length/2,1.29,.69,length-.035,rng.choice(SHALE))
                z+=length
        box(m,0,3,0,1.45,.28,6,"b2a993")
        for z in (-2.43,-.81,.81,2.43):
            box(m,0,3.47,z,1.29,.75,.88,"8a9594")
    return m


def nursery():
    m=Sculpt(); rng=random.Random(95)
    strata(m,rng,(0,0,0),(2.65,.22,2.23),[(0,.90,["69734e"]),(.62,1,["83905e"]),(1,.94,["9c9a67"])],21)
    m.egg(0,.18,0,1.99,.17,1.60,"bf9c69",18)
    for j in range(36):
        angle=j*math.tau/12+rng.uniform(-.12,.12)
        path=[]
        for k in range(9):
            a=angle+k*.141
            rad=2.06+.16*math.sin(a*4+j)+.09*(j//12)
            h=.26+.11*(j//12)+.095*math.sin(a*5+j)
            r=.092*(.46 if k in (0,8) else 1)
            path.append((rad*math.cos(a),h,rad*.84*math.sin(a),r,r*.89))
        m.sweep(path,rng.choice(["9c6949","b48051","c1915a","825a42","d6aa69"]),6)
    for j in range(16):
        a=j*math.tau/16+.12
        p=(2.16*math.cos(a),.40,1.86*math.sin(a))
        m.sweep([(*p,.024,.025),(p[0]+.17,.51,p[2]+.13,.16,.047),
                 (p[0]+.40,.56,p[2]+.22,.009,.01)],rng.choice(["91a164","708c62","e4d5a6"]),6)
    return m


def meadow():
    m=Sculpt(); rng=random.Random(84)
    for j in range(4):
        a=j*2.39; r=.2+j*.43
        x=r*math.cos(a);z=r*math.sin(a)
        strata(m,rng,(x,-.16,z),(.5+j*.15,.61+j*.11,.61),
               [(0,1,SHALE),(.64,.88,SHALE),(1,.59,["93a26e"])],7)
    for j in range(18):
        a=rng.uniform(0,math.tau); r=rng.uniform(.6,2.4)
        x=r*math.cos(a);z=r*math.sin(a);h=rng.uniform(.28,.68)
        beam(m,(x,-.1,z),(x+.08,h,z),.048,"7f9051",.029)
        m.egg(x+.08,h,z,.10,.13,.11,rng.choice(["efcb7e","e8d8ad","bca8cb"]),5)
    return m


def shelter():
    m=Sculpt();rng=random.Random(12)
    strata(m,rng,(0,-24.2,0),(6.2,20.5,5.35),[(0,1.14,SHALE),(.64,1,SHALE),(.68,.98,["ac9476"]),(1,.82,SHALE)],13)
    strata(m,rng,(0,-4.2,0),(6.1,4.18,5.45),[(0,.76,SHALE),(.52,.86,SHALE),(.60,.90,["b99870"]),(.96,1,SHALE),(1,.98,["99a078"])],18)
    # Build up the rear bank in uneven courses, leaving the camera-facing side open.
    for j in range(10):
        a=math.pi*(.97+j/9*1.06)
        x=4.68*math.cos(a); z=3.94*math.sin(a)
        h=2.8+.85*math.sin(j*1.28)+.70*(-math.sin(a))
        strata(m,rng,(x,-.2,z),(1.49,h,1.27),[(0,.98,SHALE),(.36,1,SHALE),(.42,.98,["ad9674"]),
               (.76,.86,SHALE),(.96,.81,SHALE),(1,.71,["95a573","84956a"])],8,.12)
        for k in range(3):
            m.sweep([(x,.1+h,z,.03,.04),(x+.17+k*.13,h+.26,z-.08,.16,.045),
                     (x+.40+k*.19,h+.36,z-.17,.007,.009)],["689273","8c9d62","acb577"][k],6)
    return m


if __name__=="__main__":
    OUT.mkdir(exist_ok=True)
    for key,m in [("Cottage",cottage()),("HideLodge",tent()),("ArborHouse",arbor()),
                  ("StoneWall",rampart(False)),("LogWall",rampart(True)),("Nursery",nursery()),("MeadowBloom",meadow()),("NurseryLedge",shelter())]:
        save(key,m)
