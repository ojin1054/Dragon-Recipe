"""Guardian standards planted at the home nest rim: one per tribe, showing whose guardian the dragon is.

Each standard rises from a small stone cairn, carries a gold dragon-head finial (the guardian mark)
and hangs a cloth in the tribe's own colours with the tribe's emblem:
  Human - royal blue, square hem with gold trim, white tower
  Orc   - blood-red hide, ragged three-tail hem, bone tusks over a dark jaw
  Elf   - leaf green, long tapered hem, pale gold leaf
"""
import math
import random
import sys

from build_fauna import Sculpt, render
from build_guardian import GOLD, GOLD_DARK, STONE, meta
from build_landscape import save

POLE_TOP = 3.15


def cairn(m, rng):
    """Three flattened stones stacked under the pole so it sits firmly on the nest rim."""
    m.egg(0, .1, 0, .42, .13, .38, STONE[0], 9)
    m.egg(.04, .27, -.02, .31, .11, .29, STONE[1], 9)
    m.egg(-.02, .41, .01, .2, .09, .19, STONE[2], 8)
    for k in range(5):
        a = k / 5 * math.tau + rng.uniform(-.3, .3)
        r = rng.uniform(.38, .5)
        m.egg(math.cos(a) * r, .05, math.sin(a) * r, rng.uniform(.08, .13), rng.uniform(.05, .08), rng.uniform(.08, .12), STONE[k % 3], 7)


def finial(m, y):
    """Gold dragon head looking forward with swept horns and two small wings: the guardian mark."""
    m.egg(0, y - .02, 0, .07, .06, .07, GOLD_DARK, 8)  # collar ring
    m.sweep([(0, y, 0, .055, .055), (0, y + .12, .02, .065, .07), (0, y + .2, .07, .07, .065)], GOLD, 8)  # neck
    m.egg(0, y + .24, .12, .075, .065, .11, GOLD, 8)  # head
    m.sweep([(0, y + .22, .2, .045, .035), (0, y + .21, .28, .026, .022)], GOLD, 7)  # snout
    for side in (-1, 1):
        m.egg(side * .045, y + .27, .19, .014, .014, .014, "7c2a1d", 6)  # eyes
        m.sweep([(side * .04, y + .29, .08, .02, .018), (side * .08, y + .36, .01, .012, .012), (side * .09, y + .4, -.06, .004, .004)], GOLD_DARK, 5)
        # small spread wings on the collar
        m.sweep([(side * .06, y + .06, -.01, .03, .012), (side * .2, y + .16, -.03, .025, .01), (side * .27, y + .08, -.04, .004, .004)], GOLD, 5)
        m.sweep([(side * .08, y + .05, -.012, .02, .008), (side * .18, y + .02, -.03, .004, .004)], GOLD_DARK, 5)


def crossbar(m, wood, y, half):
    m.sweep([(-half, y - .02, .08, .03, .03), (0, y, .08, .034, .034), (half, y - .02, .08, .03, .03)], wood, 6)
    for x in (-half, half):
        m.egg(x, y - .02, .08, .05, .05, .05, GOLD, 6)


def cloth_panel(m, color, top, bottom, half, z=.11):
    """Flat cloth panel hanging from the crossbar, with a gentle wave."""
    path = []
    for k in range(5):
        t = k / 4
        path.append((0, top + (bottom - top) * t, z + .01 * math.sin(t * 3.1), half * (1 - .03 * t), .022))
    m.sweep(path, color, 6)


def pole(m, wood, band):
    m.sweep([(0, .35, 0, .055, .055), (0, 1.6, 0, .05, .05), (0, POLE_TOP, 0, .044, .044)], wood, 8)
    for y in (.62, 1.18):
        m.sweep([(0, y - .035, 0, .062, .062), (0, y + .035, 0, .062, .062)], band, 8)


def human():
    m = Sculpt()
    rng = random.Random(11)
    cairn(m, rng)
    pole(m, "8a6a4a", "6d7178")
    finial(m, POLE_TOP)
    crossbar(m, "8a6a4a", 2.9, .46)
    blue, blue_dark = "2f4f9a", "243d78"
    cloth_panel(m, blue, 2.87, 1.42, .44)
    # square hem with a gold trim band and three gold tassels
    m.sweep([(-.45, 1.44, .135, .028, .028), (.45, 1.44, .135, .028, .028)], GOLD, 6)
    m.sweep([(-.45, 2.74, .14, .02, .02), (.45, 2.74, .14, .02, .02)], GOLD_DARK, 6)
    for x in (-.3, 0, .3):
        m.sweep([(x, 1.43, .13, .018, .018), (x, 1.33, .13, .028, .022), (x, 1.27, .13, .006, .006)], GOLD, 6)
    # side borders
    for x in (-.42, .42):
        m.sweep([(x, 2.72, .165, .018, .012), (x, 1.47, .165, .018, .012)], blue_dark, 5)
    # white tower: body, three crenels, dark gate and window
    z = .178
    white = "eee9df"
    m.sweep([(0, 1.66, z, .15, .012), (0, 2.18, z, .13, .012)], white, 4)
    m.sweep([(0, 2.18, z, .18, .012), (0, 2.26, z, .18, .012)], white, 4)
    for x in (-.13, 0, .13):
        m.sweep([(x, 2.26, z, .045, .012), (x, 2.36, z, .045, .012)], white, 4)
    m.sweep([(0, 1.66, z + .006, .055, .008), (0, 1.8, z + .006, .05, .008)], "1d2a4a", 4)
    m.egg(0, 1.81, z + .006, .05, .04, .008, "1d2a4a", 8)
    m.egg(0, 2.03, z + .006, .025, .04, .008, "1d2a4a", 6)
    return m


def orc():
    m = Sculpt()
    rng = random.Random(23)
    cairn(m, rng)
    pole(m, "4f3826", "d9cfb4")
    # bone spikes lashed under the finial
    for side in (-1, 1):
        m.sweep([(side * .04, 2.98, 0, .03, .03), (side * .16, 3.07, .02, .018, .018), (side * .22, 3.18, .03, .004, .004)], "d9cfb4", 6)
    finial(m, POLE_TOP)
    crossbar(m, "4f3826", 2.9, .48)
    red, red_dark = "8e2a1e", "6a1f17"
    cloth_panel(m, red, 2.87, 1.72, .45)
    # ragged hem: three uneven tails
    for x, length in ((-.3, .52), (0, .7), (.3, .46)):
        path = []
        for k in range(5):
            t = k / 4
            path.append((x + .03 * math.sin(t * 4 + x * 9), 1.76 - t * length, .12 + .04 * math.sin(t * 2.6 + x * 5), .15 * (1 - .7 * t) + .012, .02))
        m.sweep(path, red if x else red_dark, 6)
    # stitched seam across the top and a dark leather lacing at the sides
    m.sweep([(-.46, 2.74, .14, .02, .02), (.46, 2.74, .14, .02, .02)], "3a2a1e", 6)
    for k in range(6):
        y = 2.6 - k * .18
        for x in (-.4, .4):
            m.egg(x, y, .16, .022, .03, .01, "3a2a1e", 6)
    # emblem: a dark jaw with two curved bone tusks
    z = .178
    m.egg(0, 2.2, z, .2, .16, .012, "2b1d16", 10)
    m.sweep([(-.12, 2.08, z + .004, .03, .01), (.12, 2.08, z + .004, .03, .01)], "4a3326", 5)
    for side in (-1, 1):
        m.sweep([(side * .08, 2.05, z + .01, .035, .014), (side * .13, 2.2, z + .012, .028, .012),
                 (side * .1, 2.34, z + .014, .016, .01), (side * .05, 2.4, z + .014, .004, .004)], "ece4cc", 6)
        m.egg(side * .07, 2.17, z + .008, .022, .018, .006, "e5a33a", 6)  # glaring eyes
    return m


def elf():
    m = Sculpt()
    rng = random.Random(37)
    cairn(m, rng)
    # pale birch pole with a slight curve and a vine twisting around it
    m.sweep([(0, .35, 0, .052, .052), (.03, 1.3, .01, .048, .048), (-.01, 2.3, 0, .044, .044), (0, POLE_TOP, 0, .04, .04)], "e3ddcc", 8)
    vine = []
    for k in range(14):
        t = k / 13
        a = t * math.tau * 2.4
        vine.append((math.cos(a) * .058, .45 + t * 2.3, math.sin(a) * .058, .014, .014))
    m.sweep(vine, "4f7f3a", 5)
    for k in range(5):
        t = (k + .5) / 5
        a = t * math.tau * 2.4
        m.egg(math.cos(a) * .09, .45 + t * 2.3, math.sin(a) * .09, .05, .022, .03, "6aa14a", 6)
    finial(m, POLE_TOP)
    crossbar(m, "e3ddcc", 2.9, .42)
    green, green_dark = "3f7d4a", "2f6239"
    cloth_panel(m, green, 2.87, 1.75, .4)
    # long tapered hem ending in a single point with a gold drop
    path = []
    for k in range(6):
        t = k / 5
        path.append((0, 1.78 - t * .72, .12 + .03 * math.sin(t * 2.2), .4 * (1 - t) + .012, .02))
    m.sweep(path, green, 6)
    m.egg(0, 1.02, .12, .035, .05, .035, GOLD, 7)
    # silver-gold vine border down both edges
    for side in (-1, 1):
        edge = [(side * (.38 - .3 * max(0, (1.78 - y) / .72)), y, .165, .014, .01) for y in (2.74, 2.3, 1.78, 1.5, 1.2)]
        m.sweep(edge, "d8c27a", 5)
    m.sweep([(-.4, 2.74, .14, .018, .018), (.4, 2.74, .14, .018, .018)], green_dark, 6)
    # emblem: a pale gold leaf with a midrib and veins
    z = .178
    m.sweep([(0, 1.82, z, .012, .008), (0, 1.92, z, .1, .01), (0, 2.12, z, .15, .01), (0, 2.34, z, .09, .01), (0, 2.46, z, .006, .006)], "e8d48a", 7)
    m.sweep([(0, 1.86, z + .006, .012, .006), (0, 2.42, z + .006, .008, .006)], "b8943a", 5)
    for k in range(3):
        y = 1.98 + k * .13
        for side in (-1, 1):
            m.sweep([(0, y, z + .006, .008, .005), (side * .09, y + .07, z + .006, .004, .004)], "b8943a", 4)
    m.sweep([(0, 1.82, z, .012, .01), (.02, 1.72, z, .006, .006)], "b8943a", 4)  # stem
    return m


if __name__ == "__main__":
    models = {"GuardianStandard_Human": human(), "GuardianStandard_Orc": orc(), "GuardianStandard_Elf": elf()}
    if len(sys.argv) > 1:  # preview only
        for name, model in models.items():
            render(model, 420, 620).save(f"{sys.argv[1]}/{name}.png")
    else:
        for name, model in models.items():
            save(name, model)
            meta(name)
