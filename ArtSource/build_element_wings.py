"""Surface patterns and planform changes for elemental and prism wings."""
from typing import NamedTuple

import numpy as np
from PIL import Image


class Wing(NamedTuple):
    shades: str
    width: float
    depth: float
    trailing_edge: tuple


WINGS = {
    "Ember": Wing("461f29 b24e37 ffc278", 1.00, 1.08, (0,-.18,-.74,.28,-.75,.25,-.80)),
    "Tide": Wing("174967 409caa b9e9d5", .99, 1.15, (0,-.32,-.48,-.16,.18,-.32,-.48)),
    "Hunter": Wing("343f38 797957 c7ad79", .86, 1.24, (0,-.15,-.28,-.20,-.30,.10,.65)),
    "Radiant": Wing("875e3c ddba74 ffecd0", .95, 1.13, (0,-.30,-.60,-.56,-.48,-.10,.25)),
    "Umbra": Wing("23223d 51465f ad95bd", 1.08, 1.04, (0,-.02,-1.15,-.30,.60,.30,-1.10)),
    "Prism": Wing("16394a 445c87 9bddd2", 1.045, 1.03, (0,-.10,-.26,-.48,-.35,-.12,-.72)),
}


def silhouette(points, wing):
    result = points.copy()
    x, _, z = points.T
    reach = np.clip((abs(x)-.68)/4.8, 0, 1)
    flex = reach**2 * (3-2*reach)
    rear = np.clip((1.28-z)/2.8, 0, 1)
    contour = np.interp(reach, np.linspace(0,1,len(wing.trailing_edge)), wing.trailing_edge)
    result[:,2] += (wing.depth-1)*(z-.62)*flex + contour*(.25+.75*rear)
    result[:,0] *= 1+(wing.width-1)*flex
    return result


def apply_element_wing(data, form):
    wing = WINGS[form]
    data["wingTextureName"] = form + "Wing"
    ivory = bytes.fromhex(wing.shades.split()[2])
    next(s for s in data["palette"] if s["key"] == "wingRib")["hex"] = bytes(round(v*.84) for v in ivory).hex()
    for part in data["parts"]:
        if not part["path"].startswith("Wing"):
            continue
        old = np.array([part["anchor"][axis] for axis in "xyz"])
        anchor = silhouette(old.reshape(1,3), wing)[0].round(5)
        for group in part["groups"]:
            points = np.asarray(group["points"]).reshape(-1,3)+old
            group["points"] = (silhouette(points,wing)-anchor).round(5).ravel().tolist()
        part["anchor"] = dict(zip("xyz",anchor.tolist()))


def blend(a,b,t):
    return a + (b-a)*np.clip(t,0,1)[...,None]


def write_texture(form,path):
    # The existing UVs divide the vertical axis into six rib-to-rib panels.
    height,width = 768,512
    y,x = np.mgrid[:height,:width]
    t = (x+.5)/width
    span = (1-(y+.5)/height)*6
    u = span%1
    dark, middle, accent = [np.array(list(bytes.fromhex(h))) for h in WINGS[form].shades.split()]
    edge = np.minimum(u,1-u)
    base = blend(dark,middle,.22+.71*np.sin(np.pi*t))
    if form == "Ember":
        flame = .74+.19*np.sin(2.3*span)+.13*np.cos(span*5.1)
        base = blend(base,dark,(t-flame)*6)
        marks = .8*np.exp(-((t-flame)/.032)**2)+.35*np.exp(-edge/.055)
    elif form == "Tide":
        wave = t+.07*np.cos(span*2.1)+.08*np.sin(span*1.1)
        marks = sum(g*np.exp(-((wave-o)/.023)**2) for o,g in [(.53,.4),(.64,.72),(.80,.45)])
    elif form == "Hunter":
        band = t+.09*np.abs((span*1.25)%1-.5)+.08*np.sin(span*1.8)
        base = blend(base,dark,.6*(band>.78)+.2*(band<.28))
        marks = .72*np.exp(-((band-.75)/.025)**2)+.36*np.exp(-((band-.34)/.024)**2)
    elif form == "Radiant":
        base = blend(base,accent,.25*(1-t))
        marks = .7*np.exp(-(edge/(.06+.07*t))**2)+.58*np.exp(-((t-.84+.12*np.sin(np.pi*u))/.028)**2)
    elif form == "Prism":
        base = blend(dark,middle,.24+.72*np.sin(np.pi*t))
        track = .56+.15*np.sin(span*1.45)+.035*np.sin(span*3.7)
        ribbons = [(-.094,.10,.72,"3ab5a2","648acd"), (.012,.06,.91,"97e6cc","a9a1ec"),
                   (.092,.041,.65,"578fac","b37cb0")]
        for offset,width_fraction,gain,cold,warm in ribbons:
            teal,violet = [np.array(list(bytes.fromhex(h))) for h in (cold,warm)]
            hue = blend(teal,violet,.5+.5*np.sin(.85*span+.5))
            base = blend(base,hue,gain*np.exp(-((t-track-offset)/width_fraction)**2))
        marks = .30*np.exp(-edge/.036)
    else:  # Umbra: the overlapping discs leave two crescents on each wing.
        moon = np.hypot((t-.70)/.20,(u-.49)/.37)
        shadow = np.hypot((t-.66)/.20,(u-.43)/.36)
        marks = .79*np.clip((1-moon)*12,0,1)*np.clip((shadow-1)*12,0,1)*np.isin(np.floor(span),[1,3])+.24*np.exp(-edge/.055)
    Image.fromarray(blend(base,accent,marks).clip(0,255).astype("uint8")).save(path)
