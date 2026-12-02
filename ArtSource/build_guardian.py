"""Guardian pact props: the envoy's pleading banner and the dragon shrine an allied village raises."""
import math
import random
import re
import sys
import uuid

from build_fauna import Sculpt, render
from build_landscape import OUT, SHALE, MOSS, save, strata

STONE = ["b4ae9f", "a59f90", "c4bead"]
STATUE = "b9b3a3"
STATUE_DARK = "8f8a7d"
STATUE_LIGHT = "d2ccbb"
GOLD = "e9b949"
GOLD_DARK = "b7862f"
WOOD = "6e4b31"


def banner():
    """A tall pole planted beside the envoy, a gold cloth with a swallow-tail hem and a dragon mark."""
    m = Sculpt()
    m.sweep([(0, 0, 0, .05, .05), (0, 1.4, 0, .045, .045), (0, 2.95, 0, .04, .04)], WOOD, 7)
    m.egg(0, 3.02, 0, .085, .085, .085, GOLD, 8)
    # crossbar the cloth hangs from
    m.sweep([(-.48, 2.78, .09, .032, .032), (0, 2.8, .09, .036, .036), (.48, 2.78, .09, .032, .032)], WOOD, 6)
    for x in (-.48, .48):
        m.egg(x, 2.78, .09, .05, .05, .05, GOLD, 6)
    # cloth: one flat panel hanging from the bar, splitting into two swaying tails at the hem
    m.sweep([(0, 2.76, .11, .47, .022), (0, 2.2, .11, .47, .022), (0, 1.62, .115, .45, .022), (0, 1.5, .12, .44, .02)], GOLD, 6)
    for side in (-1, 1):
        path = []
        for k in range(5):
            t = k / 4
            path.append((side * (.23 + .02 * t), 1.56 - t * .5, .12 + .05 * math.sin(t * 2.4 + side), .2 * (1 - .55 * t) + .01, .02))
        m.sweep(path, "dcab3c", 6)
    # hem band across the top of the cloth
    m.sweep([(-.47, 2.64, .135, .025, .025), (.47, 2.64, .135, .025, .025)], GOLD_DARK, 6)
    # dragon mark on the cloth front: head, horns and spread wings
    z = .142
    m.egg(0, 2.18, z, .1, .12, .012, "7c2a1d", 8)
    for side in (-1, 1):
        m.sweep([(side * .05, 2.27, z, .02, .008), (side * .11, 2.42, z, .006, .006)], "7c2a1d", 5)
        m.sweep([(side * .07, 2.14, z, .035, .008), (side * .22, 2.26, z, .026, .008), (side * .32, 2.08, z, .006, .006)], "7c2a1d", 5)
        m.sweep([(side * .05, 2.04, z, .02, .008), (side * .1, 1.9, z, .006, .006)], "7c2a1d", 5)
    return m


def shrine():
    """A stepped stone plinth with a seated dragon statue looking out over the village."""
    m = Sculpt()
    rng = random.Random(31)
    # stepped plinth, each course a little narrower
    strata(m, rng, (0, 0, 0), (2.3, .55, 2.3), [(0, 1.05, STONE), (.7, 1.02, STONE), (1, .96, STONE)], 10)
    strata(m, rng, (0, .55, 0), (1.85, .55, 1.85), [(0, 1, STONE), (.9, 1, STONE), (1, .95, ["d8d2c0"])], 10)
    strata(m, rng, (0, 1.1, 0), (1.45, .5, 1.45), [(0, 1, STONE), (.85, 1, [GOLD_DARK]), (1, .97, ["d8d2c0"])], 10)
    # moss creeping up the base
    strata(m, rng, (0, -.02, 0), (2.36, .16, 2.36), [(0, 1.08, MOSS), (1, 1.02, MOSS)], 10)
    top = 1.6

    # seated body: haunches at the back, chest lifted toward the front
    m.sweep([(0, top + .45, -.55, .62, .5), (0, top + .78, -.1, .66, .62), (0, top + 1.18, .38, .52, .55),
             (0, top + 1.55, .58, .38, .4)], STATUE, 10)
    for side in (-1, 1):
        # haunch and folded hind leg
        m.egg(side * .5, top + .42, -.45, .32, .36, .5, STATUE, 8)
        m.sweep([(side * .55, top + .25, -.05, .14, .12), (side * .58, top + .08, .25, .12, .1),
                 (side * .58, top + .06, .42, .03, .03)], STATUE_DARK, 7)
        # straight foreleg planted on the plinth
        m.sweep([(side * .32, top + 1.05, .55, .16, .16), (side * .36, top + .55, .72, .13, .13),
                 (side * .37, top + .12, .8, .12, .12), (side * .37, top + .06, 1.0, .12, .06)], STATUE, 8)
        for c in (-1, 0, 1):
            m.sweep([(side * .37 + c * .07, top + .07, 1.04, .03, .03), (side * .37 + c * .08, top + .03, 1.14, .006, .006)], STATUE_LIGHT, 5)
    # neck rising and arching forward
    m.sweep([(0, top + 1.5, .55, .34, .34), (0, top + 2.05, .72, .26, .27), (0, top + 2.5, .8, .22, .22),
             (0, top + 2.78, .98, .2, .2)], STATUE, 9)
    # head and snout
    m.egg(0, top + 2.88, 1.14, .24, .23, .3, STATUE, 9)
    m.sweep([(0, top + 2.84, 1.3, .17, .14), (0, top + 2.78, 1.55, .12, .1), (0, top + 2.74, 1.68, .04, .04)], STATUE, 8)
    for side in (-1, 1):
        m.egg(side * .15, top + 2.98, 1.3, .045, .045, .04, GOLD, 6)  # gilded eyes
        m.sweep([(side * .12, top + 3.03, 1.02, .07, .07), (side * .2, top + 3.3, .82, .04, .04),
                 (side * .24, top + 3.45, .62, .008, .008)], STATUE_DARK, 6)  # swept horns
        m.sweep([(side * .2, top + 2.86, 1.0, .05, .03), (side * .34, top + 2.95, .86, .008, .008)], STATUE_DARK, 5)  # cheek frill
    # spine ridge
    for i, (y, z) in enumerate([(2.62, .7), (2.3, .66), (2.0, .6), (1.72, .5), (1.4, .28), (1.2, .02), (1.02, -.3)]):
        s = .13 - i * .008
        m.sweep([(0, top + y, z - .05, s * .6, s * .25), (0, top + y + s * 1.3, z - .14, .006, .006)], STATUE_DARK, 5)
    # folded wings: a bone ridge and a membrane draped down the flank
    for side in (-1, 1):
        m.sweep([(side * .42, top + 1.45, .3, .1, .1), (side * .62, top + 2.15, -.05, .08, .08),
                 (side * .58, top + 2.55, -.45, .05, .05), (side * .5, top + 2.72, -.7, .01, .01)], STATUE_DARK, 7)
        m.sweep([(side * .56, top + 2.05, -.1, .05, .34), (side * .64, top + 1.55, -.32, .05, .44),
                 (side * .62, top + 1.0, -.5, .04, .32), (side * .56, top + .7, -.62, .01, .08)], STATUE_LIGHT, 7)
    # tail curling around the front of the plinth top
    path = []
    for k in range(10):
        t = k / 9
        a = math.radians(200 - t * 230)
        r = .95 + .15 * t
        path.append((math.cos(a) * r, top + .2 - .1 * t, -.2 + math.sin(a) * r * .9, .3 * (1 - .8 * t) + .02, .26 * (1 - .8 * t) + .02))
    m.sweep(path, STATUE, 8)
    # offering bowls of gold on the lower step
    for a in (35, 145):
        x, z = math.cos(math.radians(a)) * 1.95, math.sin(math.radians(a)) * 1.95
        m.sweep([(x, .55, z, .16, .16), (x, .68, z, .26, .26), (x, .72, z, .27, .27)], GOLD_DARK, 9)
        m.egg(x, .72, z, .2, .06, .2, GOLD, 8)
    return m


TERRACE_TOP = ["b8ad93", "c4b99f", "ab9f86"]
EARTH = ["7d6a52", "6c5b46", "8a765b"]


def terrace_cap(rng):
    """The walkable top: a flat slab of worn stone pavers. Origin is where the lead envoy stands."""
    m = Sculpt()
    strata(m, rng, (3.5, -.18, 0), (5.3, .18, 2.5), [(0, .97, EARTH), (.55, 1.0, TERRACE_TOP), (1, .985, TERRACE_TOP)], 14)
    return m


def terrace(seed):
    """A shelf of stone jutting out of the cliff top beside the nest, where tribe envoys line up.
    Local +x runs away from the nest (the way the envoys walk in); its top is flat at y = 0."""
    rng = random.Random(seed)
    m = terrace_cap(rng)
    # rock body hanging under the slab, tapering into the cliff like an outcrop
    strata(m, rng, (3.6, -2.3, .1), (5.0, 2.1, 2.3),
           [(0, .42, SHALE), (.3, .72, SHALE), (.55, .9, SHALE), (.6, .92, ["d39c6c"]),
            (.75, .99, SHALE), (.92, 1.0, STONE), (1, .97, STONE)], 13, -.06)
    strata(m, rng, (6.4, -2.9, -.4), (2.6, 1.9, 1.7),
           [(0, .5, SHALE), (.5, .9, SHALE), (.85, 1.0, SHALE), (1, .9, STONE)], 10, .1)
    # moss creeping over the far rim and the back edge, never across the middle where the envoys stand
    for x, z, rx, rz in [(7.9, .3, 1.1, 1.3), (5.2, -2.2, 1.6, .5), (2.0, 2.0, 1.4, .45), (-.9, -1.0, .6, .7)]:
        strata(m, rng, (x, -.06, z), (rx, .1, rz), [(0, 1.05, MOSS), (1, .9, MOSS)], 9)
    # a few weathered boulders and grass tufts along the edges
    for x, z, s in [(8.0, -1.2, .55), (6.8, 1.7, .4), (-.5, 1.55, .32), (3.6, -2.05, .3)]:
        strata(m, rng, (x, -.1, z), (s, s * 1.1, s * .9),
               [(0, .8, SHALE), (.4, 1.0, SHALE), (.8, .85, STONE), (1, .5, MOSS)], 8, .15)
    for x, z in [(6.6, -2.0), (8.2, 1.2), (1.4, 2.3), (-.6, -1.7), (4.4, 2.35), (8.9, -.3)]:
        for k in range(5):
            a = k * 1.25 + rng.uniform(0, .6)
            h = rng.uniform(.22, .36)
            m.sweep([(x, -.02, z, .045, .03), (x + math.cos(a) * .09, h * .6, z + math.sin(a) * .09, .03, .02),
                     (x + math.cos(a) * .17, h, z + math.sin(a) * .17, .004, .004)], rng.choice(MOSS), 5)
    return m


def covers(seed):
    """True when the paver slab of this seed lies under every envoy spot and the walk-in lane."""
    cap = terrace_cap(random.Random(seed))
    poly = [(v[0], v[2]) for v in cap.vertices[-14:]]  # the top ring of the slab

    def inside(px, pz):
        hit = False
        for i in range(len(poly)):
            (x1, z1), (x2, z2) = poly[i], poly[i - 1]
            if (z1 > pz) != (z2 > pz) and px < x1 + (pz - z1) * (x2 - x1) / (z2 - z1):
                hit = not hit
        return hit
    need = [(x, z) for x in (-.4, 0, 1.5, 3, 4.5, 6, 7.2) for z in (-1.35, 0, 1.35)]
    return all(inside(x, z) for x, z in need)


def meta(name):
    p = OUT / (name + ".landform.meta")
    if p.exists():
        return
    s = (OUT / "Cottage.landform.meta").read_text()
    s = re.sub(r"(?m)^guid: .+$", "guid: " + uuid.uuid5(uuid.NAMESPACE_URL, "dragon-recipe/" + name).hex, s)
    p.write_text("\n".join(line.rstrip() for line in s.splitlines()) + "\n")


if __name__ == "__main__":
    seed = next(s for s in range(1, 500) if covers(s))
    models = {"PleaBanner": banner(), "GuardianShrine": shrine(), "EnvoyTerrace": terrace(seed)}
    if len(sys.argv) > 1:  # preview only
        for name, model in models.items():
            render(model, 520, 620).save(f"{sys.argv[1]}/{name}.png")
    else:
        for name, model in models.items():
            save(name, model)
            meta(name)
