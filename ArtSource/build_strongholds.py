"""Strongholds, barracks, workplaces and hand tools for the three tribes (R-400).

Every building stands on its origin with the door facing +z. Pass a directory to render a preview sheet only:
    python build_strongholds.py <dir>
Without arguments the models are written to Assets/_Project/Resources/Landscape as .landform files.
"""
import math
import random
import sys

from PIL import Image, ImageDraw, ImageFont

from build_fauna import Sculpt, render
from build_landscape import strata
from build_settlements import box, beam, solid
from build_sky_villages import write

# ───────── 팔레트 ─────────
STONE = ["8f9493", "9ea2a0", "878d8e", "a6a8a2", "949a97"]
STONE_DARK = ["6f7676", "777e7f"]
STONE_LIGHT = ["b9b8ae", "c3c1b5", "aeb0a8"]
PLASTER = "e6d6b3"
WOOD = "77513c"
WOOD_DARK = "5a3d2c"
TRIM = "a57249"
SLATE = ["3e5568", "46607a", "39505f"]
HUMAN_BLUE = "355d78"
HUMAN_GOLD = "e9c381"
GLOW = "ffd88e"
INK = "2b2f33"
STRAW = ["d8b866", "cba653", "e2c77a"]
SOIL = ["6b4a33", "5e412e", "735139"]
LEAFY = ["6f9a4f", "7fa85a", "5e8a45"]

HIDE = ["a46742", "b27650", "93603e", "bd8459"]
HIDE_DARK = ["7a4a31", "6c412c"]
LOG = "6a4a35"
LOG_DARK = "4f382a"
BONE = "e6d7b0"
BONE_DARK = "c9b88f"
ORC_RED = "8e3f2e"
EARTH = ["7d6a52", "6f5d47", "87735a"]
EMBER = "ff8a3a"
FLAME = ["ffb347", "ffd27a", "ff9440"]
IRON = "4b5157"

BARK = "d3d8d1"
BARK_DARK = "a9b3ad"
LEAF = ["5f9a7e", "76ad8c", "4f8a70", "8cc29b"]
ELF_GOLD = "e4c57d"
CRYSTAL = "a9f0e4"
CRYSTAL_CORE = "e8fff9"
MOON = "dff3ff"
MARBLE = ["e4e2d8", "d8d6cb", "eceadf"]
WATER = "7fc4d6"
PETAL = ["f4c6dc", "fff1b0", "cfe9ff"]


# ───────── 도형 도우미 ─────────

def cyl(m, x, y, z, r, h, color, sides=12, top=None):
    top = r if top is None else top
    m.sweep([(x, y, z, r, r), (x, y + h, z, top, top)], color, sides)


def cone(m, x, y, z, r, h, color, sides=12):
    m.sweep([(x, y, z, r, r), (x, y + h * .55, z, r * .5, r * .5), (x, y + h, z, .02, .02)], color, sides)


def ring(m, cx, y, cz, radius, thick, color, n=24, height=None, rz=None):
    """Closed band around a vertical axis (an oval when rz is given)."""
    h = thick if height is None else height
    rz = radius if rz is None else rz
    path = []
    for i in range(n + 1):
        a = math.tau * i / n
        path.append((cx + math.cos(a) * radius, y, cz + math.sin(a) * rz, h, thick))
    m.sweep(path, color, 6)


def pyramid(m, x, y, z, w, d, h, color, overhang=0.0):
    w += overhang * 2
    d += overhang * 2
    pts = [(x - w / 2, y, z - d / 2), (x + w / 2, y, z - d / 2), (x + w / 2, y, z + d / 2), (x - w / 2, y, z + d / 2), (x, y + h, z)]
    solid(m, pts, [(0, 1, 2, 3), (0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], color)


def courses(m, rng, x, y, z, w, h, d, shades, row=0.62, inset=0.03):
    """Stone wall block made of stacked courses that alternate slightly in shade and depth."""
    rows = max(1, round(h / row))
    rh = h / rows
    for k in range(rows):
        e = inset if k % 2 else 0
        box(m, x, y + rh * (k + .5), z, w - e, rh - .02, d - e, rng.choice(shades))


def round_tower(m, rng, x, z, r, h, cap=None, crenel=True, base_y=0.0, shades=STONE, roof_color=None):
    strata(m, rng, (x, base_y, z), (r * 1.18, .9, r * 1.18), [(0, 1.0, shades), (1, .92, shades)], 14)
    rows = max(2, round(h / .7))
    for k in range(rows):
        y0 = base_y + .8 + k * (h - .8) / rows
        rr = r * (1 - .03 * k / rows)
        cyl(m, x, y0, z, rr + (.02 if k % 2 else 0), (h - .8) / rows + .01, rng.choice(shades), 14)
    top = base_y + h
    # 까치발 돌출 + 성가퀴
    cyl(m, x, top, z, r, .35, rng.choice(STONE_LIGHT), 14, top=r * 1.16)
    cyl(m, x, top + .35, z, r * 1.16, .3, rng.choice(STONE_LIGHT), 14)
    if crenel:
        for i in range(8):
            a = i / 8 * math.tau
            strata(m, rng, (x + math.cos(a) * r * 1.02, top + .62, z + math.sin(a) * r * 1.02), (.36, .65, .36),
                   [(0, 1, STONE_LIGHT), (1, .85, STONE_LIGHT)], 6)
    if roof_color:
        cone(m, x, top + .55, z, r * 1.25, r * 2.3, roof_color, 14)
        # 꼭대기 깃대 + 작은 삼각기
        beam(m, (x, top + .55 + r * 2.2, z), (x, top + .55 + r * 2.2 + 1.6, z), .05, WOOD_DARK)
        fy = top + .55 + r * 2.2 + 1.3
        solid(m, [(x, fy, z), (x, fy + .5, z), (x + 1.0, fy + .2, z + .05)], [(0, 1, 2)], roof_color if cap is None else cap)
        solid(m, [(x, fy, z + .02), (x + 1.0, fy + .2, z + .07), (x, fy + .5, z + .02)], [(0, 1, 2)], roof_color if cap is None else cap)
        m.egg(x, top + .55 + r * 2.3, z, .12, .12, .12, HUMAN_GOLD, 6)
    return top


def arch_door(m, x, y, z, w, h, color=INK, depth=.25):
    """Arched opening on a +z facing wall: rectangle + half disk."""
    box(m, x, y + (h - w / 2) / 2, z, w, h - w / 2, depth, color)
    m.sweep([(x, y + h - w / 2, z - depth / 2, w / 2, w / 2), (x, y + h - w / 2, z + depth / 2, w / 2, w / 2)], color, 12)


def arch_frame(m, x, y, z, w, h, color, thick=.16):
    rad = w / 2 + thick * .5
    path = []
    for i in range(13):
        a = math.pi * i / 12
        path.append((x + math.cos(a) * rad, y + h - w / 2 + math.sin(a) * rad, z, thick, thick))
    m.sweep(path, color, 6)
    for s in (-1, 1):
        beam(m, (x + s * rad, y, z), (x + s * rad, y + h - w / 2, z), thick, color)


def window(m, x, y, z, w=.5, h=.85, lit=True, frame=WOOD_DARK):
    box(m, x, y, z, w + .14, h + .14, .12, frame)
    box(m, x, y, z + .02, w, h, .13, GLOW if lit else INK)
    box(m, x, y, z + .04, .06, h, .14, frame)


def banner(m, x, top, z, length, width, color, trim=HUMAN_GOLD, emblem=None, facing=1):
    """Hanging cloth banner on a +z (or -z) wall, with a tapered tail."""
    zz = z + .06 * facing
    m.sweep([(x, top, zz, width / 2, .03), (x, top - length * .55, zz + .03 * facing, width / 2, .03),
             (x, top - length * .9, zz + .04 * facing, width * .3, .03), (x, top - length, zz + .04 * facing, .03, .02)], color, 6)
    m.sweep([(x - width / 2 - .05, top + .04, zz, .04, .04), (x + width / 2 + .05, top + .04, zz, .04, .04)], trim, 5)
    if emblem:
        m.egg(x, top - length * .38, zz + .05 * facing, width * .2, width * .24, .02, emblem, 7)


def merlons(m, rng, x0, x1, z0, z1, y, step=1.1, size=(.55, .7, .55), shades=STONE_LIGHT):
    """Crenellation along a rectangle's edge (x0..x1, z0..z1)."""
    w, h, d = size
    nx = max(2, round((x1 - x0) / step))
    nz = max(2, round((z1 - z0) / step))
    for i in range(nx + 1):
        if i % 2: continue
        x = x0 + (x1 - x0) * i / nx
        for z in (z0, z1):
            box(m, x, y + h / 2, z, w, h, d, rng.choice(shades))
    for i in range(1, nz):
        if i % 2: continue
        z = z0 + (z1 - z0) * i / nz
        for x in (x0, x1):
            box(m, x, y + h / 2, z, d, h, w, rng.choice(shades))


def straw_dummy(m, x, z, rng, face=0.0, color=None):
    beam(m, (x, 0, z), (x, 2.0, z), .07, WOOD_DARK)
    beam(m, (x - .65, 1.45, z), (x + .65, 1.45, z), .06, WOOD_DARK)
    m.egg(x, 1.25, z, .32, .48, .28, color or rng.choice(STRAW), 8)
    m.egg(x, 1.95, z, .22, .22, .22, rng.choice(STRAW), 8)
    box(m, x, 1.2, z + .26, .36, .3, .05, "b23a2c")


def weapon_rack(m, x, z, rng, spears=5, length=2.4, tip=IRON, wood=WOOD, facing=1):
    for s in (-1, 1):
        beam(m, (x + s * .95, 0, z), (x + s * .95, 1.4, z), .07, wood)
    beam(m, (x - 1.05, 1.25, z), (x + 1.05, 1.25, z), .06, wood)
    beam(m, (x - 1.05, .35, z), (x + 1.05, .35, z), .06, wood)
    for k in range(spears):
        px = x - .75 + 1.5 * k / max(1, spears - 1)
        lean = .18 * facing
        beam(m, (px, .05, z - lean), (px, length, z + lean * .3), .035, rng.choice([WOOD, TRIM]))
        cone(m, px, length, z + lean * .3, .07, .32, tip, 5)


def crate(m, x, y, z, s, rng):
    box(m, x, y + s / 2, z, s, s, s, rng.choice([TRIM, "9a6b45", "b07c50"]))
    for dx in (-1, 1):
        box(m, x + dx * s * .45, y + s / 2, z, s * .1, s * 1.01, s * 1.01, WOOD_DARK)
    box(m, x, y + s / 2, z, s * 1.01, s * .1, s * 1.01, WOOD_DARK)


def barrel(m, x, y, z, r, h, rng):
    m.sweep([(x, y, z, r * .85, r * .85), (x, y + h * .5, z, r, r), (x, y + h, z, r * .85, r * .85)], rng.choice([TRIM, "8d603e"]), 10)
    for t in (.18, .82):
        ring(m, x, y + h * t, z, r * (.93 if t else .9) + .01, .03, IRON, 14)


# ───────── 사람 ─────────

def human_keep():
    """Stone keep: square donjon on a plinth, four round turrets with blue cones, gatehouse to +z."""
    m = Sculpt()
    rng = random.Random(401)
    # 기단: 낮은 돌 받침 두 단
    courses(m, rng, 0, 0, 0, 14.5, .7, 14.5, STONE_DARK, row=.35)
    courses(m, rng, 0, .7, 0, 13.4, .45, 13.4, STONE, row=.45)
    # 본관 (돌 켜 무늬)
    courses(m, rng, 0, 1.15, 0, 10.2, 9.0, 10.2, STONE, row=.6, inset=.06)
    # 까치발 띠 + 성가퀴
    box(m, 0, 10.35, 0, 10.9, .35, 10.9, rng.choice(STONE_LIGHT))
    merlons(m, rng, -5.3, 5.3, -5.3, 5.3, 10.5, step=1.0)
    # 가운데 높은 탑 (주탑) + 파란 지붕
    courses(m, rng, 0, 10.2, -.6, 5.2, 4.4, 5.2, STONE, row=.6, inset=.05)
    box(m, 0, 14.75, -.6, 5.7, .3, 5.7, rng.choice(STONE_LIGHT))
    pyramid(m, 0, 14.85, -.6, 5.6, 5.6, 4.3, SLATE[1], overhang=.15)
    beam(m, (0, 19.0, -.6), (0, 21.0, -.6), .06, WOOD_DARK)
    solid(m, [(0, 20.3, -.6), (0, 21.0, -.6), (1.5, 20.7, -.55)], [(0, 1, 2)], HUMAN_BLUE)
    solid(m, [(0, 20.3, -.58), (1.5, 20.7, -.53), (0, 21.0, -.58)], [(0, 1, 2)], HUMAN_BLUE)
    m.egg(0, 19.05, -.6, .16, .16, .16, HUMAN_GOLD, 7)
    for s in (-1, 1):
        window(m, s * 1.2, 12.6, 2.05, .45, .9, lit=True)
    # 네 모서리 둥근 탑
    for sx in (-1, 1):
        for sz in (-1, 1):
            round_tower(m, rng, sx * 5.3, sz * 5.3, 1.75, 11.6, roof_color=SLATE[0], cap=HUMAN_BLUE)
    # 창: 층마다 불 켜진 아치 창
    for y in (4.4, 7.6):
        for x in (-3.0, 3.0):
            window(m, x, y, 5.12, .55, 1.0, lit=(y > 5 or x > 0))
        for z in (-3.0, 0.0, 3.0):
            for s in (-1, 1):
                box(m, s * 5.12, y, z, .13, 1.0, .55, GLOW if (z + y) % 2 > .5 else INK)
    # 성문: 튀어나온 문루 + 아치 + 나무 문짝 + 내리닫이 쇠창살 + 계단
    courses(m, rng, 0, 1.15, 5.9, 4.6, 5.6, 1.8, STONE, row=.6)
    box(m, 0, 6.95, 5.9, 5.0, .3, 2.2, rng.choice(STONE_LIGHT))
    merlons(m, rng, -2.3, 2.3, 5.0, 6.9, 7.1, step=.9, size=(.45, .6, .45))
    arch_door(m, 0, 1.15, 6.75, 2.4, 3.7, color="241f1c", depth=.4)
    arch_frame(m, 0, 1.15, 6.85, 2.4, 3.7, rng.choice(STONE_LIGHT), .2)
    for s in (-1, 1):
        box(m, s * .6, 2.6, 6.95, 1.1, 2.9, .12, WOOD)
        for k in range(3):
            box(m, s * .6, 1.7 + k * .95, 7.02, 1.12, .1, .08, IRON)
    for k in range(5):
        beam(m, (-1.0 + k * .5, 3.9, 6.98), (-1.0 + k * .5, 4.75, 6.98), .03, IRON)
    for k in range(3):
        box(m, 0, .2 + k * .3, 7.9 + (2 - k) * .45, 3.4, .3, .5 + (2 - k) * .9, rng.choice(STONE_LIGHT))
    # 문루 양옆 횃불
    for s in (-1, 1):
        beam(m, (s * 1.85, 3.0, 6.85), (s * 1.95, 3.6, 7.2), .05, WOOD_DARK)
        m.egg(s * 1.95, 3.75, 7.2, .14, .22, .14, FLAME[0], 6)
    # 벽에 늘어뜨린 파란 깃발 (금빛 문장)
    for x in (-3.0, 3.0):
        banner(m, x, 10.1, 5.12, 3.6, 1.3, HUMAN_BLUE, emblem=HUMAN_GOLD)
    for s in (-1, 1):
        for z in (-2.2, 2.2):
            # 옆벽 깃발: 옆면을 바라보게
            x = s * 5.12
            m.sweep([(x + .06 * s, 10.1, z, .03, .55), (x + .08 * s, 8.0, z, .03, .55),
                     (x + .08 * s, 6.9, z, .03, .2), (x + .08 * s, 6.6, z, .02, .02)], HUMAN_BLUE, 6)
    return m


def human_barracks():
    """Long timber hall on a stone footing, slate roof, porch with spear rack, training yard to +z."""
    m = Sculpt()
    rng = random.Random(402)
    W, D = 11.0, 5.6
    courses(m, rng, 0, 0, 0, W + .4, .9, D + .4, STONE, row=.45)
    box(m, 0, 2.35, 0, W, 2.9, D, PLASTER)
    # 기둥·가로대 목조 골조
    for k in range(7):
        x = -W / 2 + W * k / 6
        for z in (-D / 2 - .01, D / 2 + .01):
            box(m, x, 2.35, z, .2, 2.9, .14, WOOD)
    for z in (-D / 2 - .02, D / 2 + .02):
        box(m, 0, .98, z, W + .1, .18, .14, WOOD)
        box(m, 0, 3.72, z, W + .1, .2, .15, WOOD)
        for k in range(6):
            x0 = -W / 2 + W * k / 6
            beam(m, (x0 + .1, 1.05, z), (x0 + W / 6 - .1, 3.65, z), .06, WOOD)
    for s in (-1, 1):
        x = s * (W / 2 + .01)
        for z in (-D / 2, -D / 6, D / 6, D / 2):
            box(m, x, 2.35, z, .14, 2.9, .2, WOOD)
        box(m, x, 3.72, 0, .15, .2, D, WOOD)
        window(m, x + s * .02, 2.5, 0, .6, .75, lit=s > 0)
    # 지붕 (슬레이트) + 용마루
    pts = [(x, y, z) for x in (-(W + 1.0) / 2, (W + 1.0) / 2) for z, y in [(-(D + 1.3) / 2, 3.65), ((D + 1.3) / 2, 3.65), (0, 6.3)]]
    solid(m, pts, [(0, 1, 2), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], SLATE[0])
    # 슬레이트 줄
    for k in range(1, 6):
        f = k / 6
        y = 6.3 - 2.65 * f + .03
        for s in (-1, 1):
            beam(m, (-(W + 1.0) / 2, y, s * (D + 1.3) / 2 * f), ((W + 1.0) / 2, y, s * (D + 1.3) / 2 * f), .05, SLATE[2])
    beam(m, (-(W + 1.1) / 2, 6.33, 0), ((W + 1.1) / 2, 6.33, 0), .12, WOOD_DARK)
    # 박공 끝 나무
    for s in (-1, 1):
        x = s * (W / 2 + .02)
        solid(m, [(x, 3.8, -D / 2), (x, 3.8, D / 2), (x, 6.1, 0)], [(0, 1, 2)], PLASTER)
        beam(m, (x + .05 * s, 3.8, -D / 2 - .3), (x + .05 * s, 6.25, 0), .08, WOOD)
        beam(m, (x + .05 * s, 3.8, D / 2 + .3), (x + .05 * s, 6.25, 0), .08, WOOD)
    # 굴뚝 둘
    for x in (-3.6, 3.6):
        courses(m, rng, x, 4.6, -1.3, .9, 2.6, .9, STONE_DARK, row=.4)
    # 문 + 창 + 방패
    arch_door(m, 0, .9, D / 2 + .08, 1.5, 2.4, color=WOOD_DARK, depth=.12)
    arch_frame(m, 0, .9, D / 2 + .12, 1.5, 2.4, WOOD, .1)
    for x in (-3.8, -2.0, 2.0, 3.8):
        window(m, x, 2.5, D / 2 + .05, .55, .75, lit=x > 0)
    for x in (-1.25, 1.25):
        m.egg(x, 3.05, D / 2 + .16, .38, .45, .05, HUMAN_BLUE, 9)
        m.egg(x, 3.05, D / 2 + .2, .12, .3, .03, HUMAN_GOLD, 6)
    # 현관 지붕 (기둥 둘)
    for s in (-1, 1):
        beam(m, (s * 1.3, .9, D / 2 + 1.4), (s * 1.3, 3.4, D / 2 + 1.4), .09, WOOD)
    pts = [(x, y, z) for x in (-1.75, 1.75) for z, y in [(D / 2, 3.95), (D / 2 + 1.8, 3.3), (D / 2, 3.8), (D / 2 + 1.8, 3.15)]]
    solid(m, pts, [(0, 1, 5, 4), (2, 3, 7, 6), (0, 2, 6, 4), (1, 3, 7, 5), (0, 1, 3, 2), (4, 5, 7, 6)], SLATE[1])
    # 연병장: 다진 흙 바닥, 허수아비 표적 셋, 창 걸이 둘, 과녁
    strata(m, rng, (0, -.08, D / 2 + 5.2), (6.5, .18, 3.6), [(0, 1, SOIL), (1, .96, ["8a7253", "937b5a"])], 16)
    for x in (-3.4, 0.0, 3.4):
        straw_dummy(m, x, D / 2 + 6.4, rng)
    weapon_rack(m, -5.0, D / 2 + 3.2, rng)
    weapon_rack(m, 5.0, D / 2 + 3.2, rng)
    barrel(m, -5.9, .9, -1.6 + D / 2 + 1.2, .45, 1.0, rng)
    crate(m, 5.8, .9, D / 2 + .7, .8, rng)
    return m


def human_townhouse():
    """Two-storey house: stone ground floor, jettied timber upper floor, steep roof and chimney."""
    m = Sculpt()
    rng = random.Random(403)
    W, D = 4.6, 3.8
    courses(m, rng, 0, 0, 0, W, 2.4, D, STONE, row=.48)
    box(m, 0, 2.5, 0, W + .5, .2, D + .5, WOOD)
    box(m, 0, 3.9, 0, W + .5, 2.6, D + .5, PLASTER)
    for k in range(5):
        x = -(W + .5) / 2 + (W + .5) * k / 4
        for z in (-(D + .5) / 2 - .01, (D + .5) / 2 + .01):
            box(m, x, 3.9, z, .18, 2.6, .12, WOOD)
    for z in (-(D + .5) / 2 - .02, (D + .5) / 2 + .02):
        beam(m, (-(W + .5) / 2 + .1, 2.65, z), (-.2, 5.1, z), .06, WOOD)
        beam(m, ((W + .5) / 2 - .1, 2.65, z), (.2, 5.1, z), .06, WOOD)
        box(m, 0, 5.18, z, W + .55, .18, .12, WOOD)
    for s in (-1, 1):
        box(m, s * ((W + .5) / 2 + .01), 3.9, 0, .12, 2.6, D + .5, WOOD)
    # 가파른 지붕 (붉은 기와) + 기와 줄
    pts = [(x, y, z) for z in (-(D + 1.3) / 2, (D + 1.3) / 2) for x, y in [(-(W + 1.2) / 2, 5.1), ((W + 1.2) / 2, 5.1), (0, 8.2)]]
    solid(m, pts, [(0, 1, 2), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], "a9543c")
    for s in (-1, 1):
        for k in range(1, 6):
            f = k / 6
            x = s * (W + 1.2) / 2 * f
            beam(m, (x, 8.2 - 3.1 * f + .03, -(D + 1.35) / 2), (x, 8.2 - 3.1 * f + .03, (D + 1.35) / 2), .05, "c06a4a")
    for z in (-(D + .5) / 2 - .02, (D + .5) / 2 + .02):
        solid(m, [(-(W + .5) / 2, 5.27, z), ((W + .5) / 2, 5.27, z), (0, 7.95, z)], [(0, 1, 2)], PLASTER)
    beam(m, (0, 8.25, -(D + 1.4) / 2), (0, 8.25, (D + 1.4) / 2), .1, WOOD_DARK)
    courses(m, rng, 1.3, 6.0, -.8, .8, 3.1, .8, STONE_DARK, row=.4)
    # 문, 창, 꽃 상자
    arch_door(m, -.9, 0, D / 2 + .05, 1.0, 1.9, color=WOOD_DARK, depth=.12)
    arch_frame(m, -.9, 0, D / 2 + .09, 1.0, 1.9, STONE_LIGHT[0], .1)
    window(m, 1.0, 1.35, D / 2 + .03, .6, .7, lit=True)
    for x in (-1.1, 1.1):
        window(m, x, 4.0, (D + .5) / 2 + .03, .55, .85, lit=x < 0)
        box(m, x, 3.45, (D + .5) / 2 + .22, .8, .2, .26, WOOD)
        for k in range(4):
            m.egg(x - .3 + k * .2, 3.62, (D + .5) / 2 + .25, .1, .1, .1, rng.choice(["e05a6b", "f2c94c", "f6f0ea"]), 5)
    # 장작 더미
    for k in range(6):
        y = .2 + (k // 3) * .36
        z = -.5 + (k % 3) * .4 + (k // 3) * .2
        beam(m, (W / 2 + .35, y, z), (W / 2 + .35 + .02, y, z + .01), .17, rng.choice([TRIM, "9a6b45"]))
        m.sweep([(W / 2 + .1, y, z, .17, .17), (W / 2 + .95, y, z, .17, .17)], rng.choice([TRIM, "9a6b45", "b07c50"]), 7)
    return m


def human_well():
    m = Sculpt()
    rng = random.Random(404)
    for k in range(3):
        ring(m, 0, .25 + k * .32, 0, 1.25, .26, rng.choice(STONE), 18, height=.17)
    cyl(m, 0, .02, 0, 1.08, .9, "2a3a40", 18)
    cyl(m, 0, .9, 0, 1.0, .02, WATER, 18)
    for s in (-1, 1):
        beam(m, (s * 1.25, .3, 0), (s * 1.25, 2.7, 0), .1, WOOD)
    beam(m, (-1.4, 2.25, 0), (1.4, 2.25, 0), .07, WOOD_DARK)
    m.sweep([(-.55, 2.25, 0, .15, .15), (.55, 2.25, 0, .15, .15)], TRIM, 10)
    beam(m, (1.45, 2.25, 0), (1.45, 1.85, .3), .04, IRON)
    beam(m, (0, 2.2, 0), (0, 1.4, 0), .02, "d8c9a4")
    m.sweep([(0, 1.05, 0, .2, .2), (0, 1.4, 0, .24, .24)], TRIM, 9)
    pts = [(x, y, z) for x in (-1.75, 1.75) for z, y in [(-1.15, 2.45), (1.15, 2.45), (0, 3.4)]]
    solid(m, pts, [(0, 1, 2), (3, 4, 5), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5)], "a9543c")
    beam(m, (-1.8, 3.43, 0), (1.8, 3.43, 0), .07, WOOD_DARK)
    return m


def human_market():
    """Market stall: counter, four posts, striped awning, crates of produce."""
    m = Sculpt()
    rng = random.Random(405)
    box(m, 0, .55, .6, 3.2, 1.1, .9, TRIM)
    box(m, 0, 1.12, .6, 3.4, .08, 1.05, WOOD_DARK)
    for sx in (-1.55, 1.55):
        for z, h in ((1.15, 2.6), (-.9, 3.1)):
            beam(m, (sx, 0, z), (sx, h, z), .07, WOOD)
    # 줄무늬 차양
    stripes = 8
    for k in range(stripes):
        x0 = -1.75 + 3.5 * k / stripes
        x1 = x0 + 3.5 / stripes
        col = "f3ecd9" if k % 2 else "b8403a"
        solid(m, [(x0, 3.15, -1.05), (x1, 3.15, -1.05), (x1, 2.5, 1.45), (x0, 2.5, 1.45),
                  (x0, 3.2, -1.05), (x1, 3.2, -1.05), (x1, 2.55, 1.45), (x0, 2.55, 1.45)],
              [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], col)
        m.egg((x0 + x1) / 2, 2.43, 1.5, 3.5 / stripes / 2, .12, .05, col, 7)
    # 진열 상품: 사과·양배추·빵
    for k in range(9):
        x = -1.3 + (k % 5) * .62
        z = .4 + (k // 5) * .4
        kind = k % 3
        if kind == 0:
            m.egg(x, 1.27, z, .14, .13, .14, rng.choice(["c9352c", "d9472f", "a8c44a"]), 7)
        elif kind == 1:
            m.egg(x, 1.3, z, .2, .17, .2, rng.choice(["8fbf5a", "a3cf6b"]), 8)
        else:
            m.egg(x, 1.25, z, .24, .1, .12, "d39a54", 7)
    crate(m, -2.3, 0, .9, .75, rng)
    crate(m, -2.2, .75, .85, .6, rng)
    barrel(m, 2.3, 0, .5, .4, .95, rng)
    for k in range(5):
        m.egg(-2.3 + (k % 3) * .18 - .18, .82 + (k // 3) * .1, .9 + (k % 2) * .14, .1, .1, .1, "c9352c", 6)
    return m


def human_field():
    """Crop plot about 10 x 7 m: tilled furrows, wheat in rows, a haystack and a scarecrow."""
    m = Sculpt()
    rng = random.Random(406)
    strata(m, rng, (0, -.12, 0), (5.4, .2, 3.8), [(0, 1, SOIL), (1, .98, SOIL)], 16)
    rows = 7
    for r in range(rows):
        z = -2.7 + 5.4 * r / (rows - 1)
        m.sweep([(-4.4, .05, z, .22, .12), (0, .08, z, .24, .14), (4.4, .05, z, .22, .12)], rng.choice(SOIL), 6)
        if r % 3 == 2: continue  # 몇 줄은 갓 갈아엎은 이랑
        for k in range(14):
            x = -4.1 + 8.2 * k / 13 + rng.uniform(-.12, .12)
            h = rng.uniform(.75, 1.05)
            col = rng.choice(STRAW) if r < 4 else rng.choice(LEAFY)
            beam(m, (x, .1, z), (x + rng.uniform(-.06, .06), h, z), .03, col, .02)
            if r < 4:
                m.egg(x, h + .08, z, .05, .14, .05, rng.choice(STRAW), 5)
            else:
                m.egg(x, h * .55, z, .18, .14, .18, rng.choice(LEAFY), 6)
    # 건초 더미
    m.sweep([(4.9, 0, -3.0, 1.0, 1.0), (4.9, .8, -3.0, .95, .95), (4.9, 1.5, -3.0, .55, .55), (4.9, 1.8, -3.0, .05, .05)], STRAW[1], 12)
    # 허수아비
    beam(m, (-4.9, 0, 3.2), (-4.9, 2.4, 3.2), .06, WOOD_DARK)
    beam(m, (-5.6, 1.8, 3.2), (-4.2, 1.8, 3.2), .05, WOOD_DARK)
    m.egg(-4.9, 1.55, 3.2, .3, .45, .22, "8a5a8c", 8)
    m.egg(-4.9, 2.35, 3.2, .2, .2, .2, STRAW[0], 7)
    cone(m, -4.9, 2.45, 3.2, .38, .4, "6b4a33", 9)
    return m


def human_wall_tower():
    m = Sculpt()
    rng = random.Random(407)
    round_tower(m, rng, 0, 0, 2.0, 6.4, roof_color=SLATE[1], cap=HUMAN_BLUE)
    for a in (0, 120, 240):
        r = math.radians(a + 30)
        x, z = math.cos(r) * 2.02, math.sin(r) * 2.02
        m.sweep([(x * .98, 3.8, z * .98, .07, .38), (x * 1.04, 3.8, z * 1.04, .07, .38)], INK, 6)
    return m


# ───────── 오크 ─────────

def tusk(m, x, z, h, side, r=.32, color=BONE):
    """Curved mammoth tusk: rises from the ground at x and bends inward (toward x=0) and up, tip flicking out."""
    path = []
    for k in range(9):
        t = k / 8
        bend = math.sin(t * math.pi / 2) ** 2
        px = x - side * abs(x) * .78 * bend + side * .35 * max(0, t - .8) * 5
        y = h * (1 - (1 - t) ** 1.7)
        rr = r * (1 - .88 * t) + .02
        path.append((px, y, z + .25 * math.sin(t * math.pi), rr, rr))
    m.sweep(path, color, 8)


def skull(m, x, y, z, s=1.0, facing_z=1):
    m.egg(x, y, z, .32 * s, .3 * s, .36 * s, BONE, 8)
    m.egg(x, y - .2 * s, z + .18 * s * facing_z, .2 * s, .12 * s, .18 * s, BONE_DARK, 7)
    for dx in (-1, 1):
        m.egg(x + dx * .12 * s, y + .02 * s, z + .3 * s * facing_z, .07 * s, .08 * s, .04 * s, INK, 5)
        # 뿔
        m.sweep([(x + dx * .26 * s, y + .12 * s, z, .07 * s, .07 * s), (x + dx * .5 * s, y + .32 * s, z - .05 * s, .05 * s, .05 * s),
                 (x + dx * .58 * s, y + .62 * s, z - .1 * s, .01, .01)], BONE_DARK, 6)


def orc_stronghold():
    """Warlord's great hall: hide longhouse on an earth mound, tusk arches at the door, log watch towers."""
    m = Sculpt()
    rng = random.Random(411)
    strata(m, rng, (0, -.4, 0), (9.5, 1.3, 8.2), [(0, 1.0, EARTH), (.7, .95, EARTH), (1, .86, ["6f7a4a", "7a7f50"])], 18)
    # 긴 가죽 대전 (타원 몸통, 위로 둥근 지붕)
    body = []
    for k, (y, rx, rz) in enumerate([(.85, 6.2, 4.4), (2.2, 6.4, 4.5), (3.6, 6.1, 4.2), (5.0, 5.2, 3.3), (6.2, 3.6, 2.2), (6.9, 1.6, 1.0), (7.15, .3, .2)]):
        body.append((y, rx, rz))
    rings = []
    sides = 20
    for y, rx, rz in body:
        ring_ids = []
        for i in range(sides):
            a = i / sides * math.tau
            ring_ids.append(len(m.vertices))
            wob = 1 + .025 * math.sin(a * 5 + y)
            m.vertices.append((math.cos(a) * rx * wob, y, math.sin(a) * rz * wob))
        rings.append(ring_ids)
    for li, (lo, hi) in enumerate(zip(rings, rings[1:])):
        for i in range(sides):
            j = (i + 1) % sides
            col = rng.choice(HIDE if li < 4 else HIDE_DARK)
            m.faces.extend([(lo[i], hi[j], lo[j]), (lo[i], hi[i], hi[j])])
            m.colors.extend([col, col])
    # 가죽을 누르는 갈빗대 장대 (뼈)
    for k in range(9):
        a = (k + .5) / 9 * math.tau
        path = [(math.cos(a) * rx * 1.03, y, math.sin(a) * rz * 1.03, .1, .1) for y, rx, rz in body[:-1]]
        m.sweep(path, LOG_DARK if k % 2 else BONE_DARK, 6)
    # 꿰맨 자국 띠
    for y, rx, rz in body[1:4]:
        ring(m, 0, y, 0, rx * 1.02, .05, LOG_DARK, 30, rz=rz * 1.02)
    # 연기 구멍
    cyl(m, 0, 6.9, 0, .7, .9, LOG_DARK, 10)
    for k in range(3):
        m.egg(.2 * k, 8.3 + k * .9, -.1 * k, .5 + k * .2, .45 + k * .15, .5 + k * .2, ["8d8a86", "a19e99", "b8b5af"][k], 8)
    # 입구: 앞으로 튀어나온 가죽 현관 + 거대 엄니 아치 두 쌍
    m.sweep([(0, .9, 3.6, 2.0, 2.3), (0, 1.8, 5.0, 1.85, 2.1), (0, 2.0, 5.6, 1.7, 1.9)], HIDE[0], 14)
    box(m, 0, 2.0, 5.65, 1.9, 2.6, .25, "2a1f19")
    for z, h, spread in ((5.9, 6.6, 3.0), (7.2, 5.6, 2.6)):
        for s in (-1, 1):
            tusk(m, s * spread, z, h, s, r=.4)
    skull(m, 0, 5.5, 6.0, 1.6)
    # 문 옆 해골 장대
    for s in (-1, 1):
        beam(m, (s * 3.8, .6, 7.6), (s * 3.8, 4.4, 7.6), .12, LOG)
        skull(m, s * 3.8, 4.7, 7.6, 1.0)
        m.sweep([(s * 3.8, 4.1, 7.75, .55, .03), (s * 3.8, 2.4, 7.8, .55, .03), (s * 3.8, 1.9, 7.8, .05, .03)], ORC_RED, 6)
    # 뒤쪽 통나무 망루 둘
    for s in (-1, 1):
        x, z = s * 6.6, -4.6
        for dx in (-1, 1):
            for dz in (-1, 1):
                beam(m, (x + dx * 1.0, 0, z + dz * 1.0), (x + dx * .8, 7.0, z + dz * .8), .16, LOG)
        for y in (2.2, 4.6):
            for dz in (-1, 1):
                beam(m, (x - 1.0, y, z + dz * .9), (x + 1.0, y + .8, z - dz * .9), .08, LOG_DARK)
        box(m, x, 7.1, z, 2.6, .25, 2.6, LOG_DARK)
        for k in range(10):
            a = k / 10 * math.tau
            m.sweep([(x + math.cos(a) * 1.25, 7.1, z + math.sin(a) * 1.25, .12, .12),
                     (x + math.cos(a) * 1.3, 8.3, z + math.sin(a) * 1.3, .11, .11),
                     (x + math.cos(a) * 1.32, 8.75, z + math.sin(a) * 1.32, .02, .02)], rng.choice([LOG, LOG_DARK]), 6)
        cone(m, x, 8.6, z, 1.9, 1.8, rng.choice(HIDE_DARK), 10)
        beam(m, (x, 10.2, z), (x, 11.8, z), .05, LOG_DARK)
        m.sweep([(x, 11.7, z, .03, .4), (x + .9, 11.5, z, .03, .3), (x + 1.5, 11.3, z, .02, .02)], ORC_RED, 5)
    # 둘레의 뼈 가시 방책 (뒤쪽 반원)
    for k in range(26):
        a = math.pi * (1.08 + .84 * k / 25)
        x, z = math.cos(a) * 9.0, math.sin(a) * 7.8
        h = rng.uniform(2.2, 2.9)
        m.sweep([(x, 0, z, .24, .24), (x, h - .4, z, .22, .22), (x * 1.02, h, z * 1.02, .02, .02)], rng.choice([LOG, LOG_DARK, "5e4331"]), 6)
    # 전쟁 북
    m.sweep([(-4.6, 0, 5.6, .7, .7), (-4.6, .9, 5.6, .8, .8), (-4.6, 1.0, 5.6, .78, .78)], HIDE_DARK[0], 12)
    cyl(m, -4.6, 1.0, 5.6, .78, .04, BONE, 12)
    return m


def orc_barracks():
    """War camp: sunken fighting ring with log stakes, a big war tent, axe racks and spiked dummies."""
    m = Sculpt()
    rng = random.Random(412)
    # 투기장 바닥 (다진 흙) + 둘레 말뚝
    strata(m, rng, (0, -.1, 2.2), (5.2, .2, 5.2), [(0, 1, ["8a7253", "7f684c"]), (1, .97, ["94795a"])], 18)
    for k in range(22):
        a = k / 22 * math.tau
        if abs(math.sin(a) - 1) < .05: continue
        x, z = math.cos(a) * 5.0, 2.2 + math.sin(a) * 5.0
        if z > 6.6 and abs(x) < 1.4: continue  # 앞쪽 입구
        h = rng.uniform(1.3, 1.8)
        m.sweep([(x, 0, z, .18, .18), (x, h - .3, z, .17, .17), (x, h, z, .02, .02)], rng.choice([LOG, LOG_DARK]), 6)
    for k in range(2):
        a = .3 + k * .9
        skull(m, math.cos(a) * 5.0, 2.0, 2.2 + math.sin(a) * 5.0, .8)
    # 뒤쪽 큰 막사 천막 (긴 등마루 + 늘어진 가죽)
    for x in (-3.2, 0, 3.2):
        for s in (-1, 1):
            beam(m, (x, 0, -3.2 + s * 2.2), (x, 4.1, -3.2), .13, LOG)
            beam(m, (x, 4.1, -3.2), (x + .1, 4.7, -3.2 - s * .35), .1, LOG)
    beam(m, (-3.6, 4.05, -3.2), (3.6, 4.05, -3.2), .14, LOG_DARK)
    for side in (-1, 1):
        for k in range(6):
            x0 = -3.5 + 7.0 * k / 6
            x1 = x0 + 7.0 / 6
            sag = .15
            solid(m, [(x0, 4.0, -3.2), (x1, 4.0, -3.2), (x1, .15, -3.2 + side * 2.6), (x0, .15, -3.2 + side * 2.6),
                      (x0, 3.85, -3.2), (x1, 3.85, -3.2), (x1, .1, -3.2 + side * 2.45), (x0, .1, -3.2 + side * 2.45)],
                  [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], rng.choice(HIDE))
            m.egg((x0 + x1) / 2, 2.05 + sag, -3.2 + side * 1.3, .5, .06, .9, rng.choice(HIDE_DARK), 6)
    for s in (-1, 1):
        solid(m, [(s * 3.5, .15, -5.8), (s * 3.5, .15, -.6), (s * 3.5, 4.0, -3.2)], [(0, 1, 2)], HIDE_DARK[0])
    # 막사 입구 붉은 휘장
    for s in (-1, 1):
        m.sweep([(s * .45, 3.6, -.75, .4, .04), (s * .5, 1.6, -.6, .38, .04), (s * .55, .2, -.55, .32, .04)], ORC_RED, 6)
    # 도끼 걸이 둘 + 가시 허수아비 둘
    for x in (-4.2, 4.2):
        weapon_rack(m, x, 6.9, rng, spears=4, length=2.0, tip=BONE_DARK, wood=LOG)
    for x in (-1.8, 1.8):
        beam(m, (x, 0, 2.4), (x, 2.2, 2.4), .14, LOG)
        m.egg(x, 1.5, 2.4, .45, .65, .4, rng.choice(HIDE), 8)
        for k in range(5):
            a = k / 5 * math.tau
            m.sweep([(x + math.cos(a) * .35, 1.6 + .2 * math.sin(a * 2), 2.4 + math.sin(a) * .35, .06, .06),
                     (x + math.cos(a) * .8, 1.65, 2.4 + math.sin(a) * .8, .01, .01)], BONE, 5)
    # 큰 전쟁 북 둘
    for x in (-5.8, 5.8):
        m.sweep([(x, 0, -.4, .75, .75), (x, 1.0, -.4, .85, .85), (x, 1.1, -.4, .82, .82)], HIDE_DARK[1], 12)
        cyl(m, x, 1.1, -.4, .82, .04, BONE, 12)
    return m


def orc_forge():
    """Smithy: stone hearth with glowing coals, a chimney of stacked stones, anvil, quench tub, tool rack."""
    m = Sculpt()
    rng = random.Random(413)
    strata(m, rng, (0, -.1, 0), (3.4, .2, 2.8), [(0, 1, ["5c5550", "665e57"]), (1, .96, ["6f6760"])], 14)
    # 화덕
    strata(m, rng, (-.9, 0, -.6), (1.4, 1.1, 1.2), [(0, 1, STONE_DARK), (.8, 1.0, STONE_DARK), (1, .92, STONE)], 10)
    for k in range(7):
        m.egg(-.9 + rng.uniform(-.7, .7), 1.12, -.6 + rng.uniform(-.55, .55), .22, .1, .22, rng.choice([EMBER, "ff6a2a", "ffb347"]), 6)
    # 굴뚝 (쌓은 돌, 위로 가늘게)
    for k in range(7):
        r = .85 - k * .06
        strata(m, rng, (-.95, 1.1 + k * .62, -1.25), (r, .62, r * .85), [(0, 1, STONE_DARK), (1, .95, STONE_DARK)], 8)
    m.egg(-.95, 5.9, -1.25, .5, .4, .5, "8d8a86", 7)
    # 풀무
    m.sweep([(.3, .9, -1.4, .05, .3), (.3, .9, -.9, .45, .35), (.3, .9, -.5, .1, .1)], HIDE_DARK[0], 8)
    # 모루 (받침 통나무 + 쇠 모루)
    cyl(m, 1.2, 0, .7, .4, .7, LOG, 10)
    m.sweep([(.7, .85, .7, .08, .1), (.95, .9, .7, .22, .16), (1.45, .92, .7, .24, .17), (1.75, .9, .7, .14, .12)], IRON, 8)
    box(m, 1.25, .78, .7, .5, .18, .35, IRON)
    # 담금질 통
    barrel(m, 2.3, 0, -.6, .5, .7, rng)
    cyl(m, 2.3, .62, -.6, .45, .02, "4d6a72", 12)
    # 도구 걸이: 망치·집게
    beam(m, (-2.6, 0, .8), (-2.6, 1.8, .8), .07, LOG)
    beam(m, (-2.6, 1.6, .8), (-1.6, 1.6, .8), .05, LOG)
    for k, x in enumerate((-2.3, -2.0, -1.75)):
        beam(m, (x, 1.6, .8), (x, .9, .8), .03, LOG_DARK)
        box(m, x, .9, .8, .25 if k != 1 else .1, .18, .14, IRON)
    # 무기 더미 (만든 도끼)
    for k in range(3):
        beam(m, (2.0 + k * .25, .1, 1.5), (2.4 + k * .25, 1.3, 1.6), .04, LOG_DARK)
        m.egg(2.4 + k * .25, 1.25, 1.66, .18, .22, .03, IRON, 6)
    return m


def orc_bonfire():
    m = Sculpt()
    rng = random.Random(414)
    for k in range(12):
        a = k / 12 * math.tau
        strata(m, rng, (math.cos(a) * 1.45, -.05, math.sin(a) * 1.45), (.35, .35, .3), [(0, 1, STONE_DARK), (1, .7, STONE)], 7)
    for k in range(7):
        a = k / 7 * math.tau
        beam(m, (math.cos(a) * 1.0, .05, math.sin(a) * 1.0), (math.cos(a) * .12, 1.5, math.sin(a) * .12), .12, rng.choice([LOG, LOG_DARK]))
    for k, (r, h, c) in enumerate([(.95, 1.6, FLAME[2]), (.65, 2.2, FLAME[0]), (.35, 2.7, FLAME[1])]):
        m.sweep([(0, .1, 0, r, r), (0, h * .4, 0, r * .9, r * .9), (.1 * k, h, .05, .03, .03)], c, 9)
    for k in range(5):
        m.egg(rng.uniform(-.6, .6), .2, rng.uniform(-.6, .6), .2, .08, .2, EMBER, 6)
    # 고기 꼬치
    for s in (-1, 1):
        beam(m, (s * 1.9, 0, 0), (s * 1.9, 2.0, 0), .07, LOG)
        m.sweep([(s * 1.95, 1.95, 0, .1, .1), (s * 2.1, 2.1, 0, .02, .02)], LOG, 5)
    beam(m, (-2.1, 1.95, 0), (2.1, 1.95, 0), .04, LOG_DARK)
    m.egg(0, 1.85, 0, .55, .35, .3, "9a4b2e", 8)
    # 통나무 의자
    for k in range(4):
        a = k / 4 * math.tau + .4
        x, z = math.cos(a) * 3.2, math.sin(a) * 3.2
        ca, sa = -math.sin(a), math.cos(a)
        m.sweep([(x - ca * 1.0, .32, z - sa * 1.0, .33, .33), (x + ca * 1.0, .32, z + sa * 1.0, .33, .33)], LOG, 9)
    return m


def orc_rack():
    """Drying rack: two A-frames with stretched hides and hanging meat."""
    m = Sculpt()
    rng = random.Random(415)
    for x in (-1.8, 1.8):
        for s in (-1, 1):
            beam(m, (x, 0, s * .8), (x, 2.4, 0), .08, LOG)
    beam(m, (-2.0, 2.35, 0), (2.0, 2.35, 0), .07, LOG_DARK)
    for k, x in enumerate((-1.1, .1, 1.2)):
        col = rng.choice(HIDE)
        m.sweep([(x, 2.25, 0, .55, .03), (x, 1.6, .02, .65, .03), (x, .9, .03, .55, .03), (x, .7, .03, .2, .03)], col, 7)
        for dx in (-.5, .5):
            beam(m, (x + dx, 2.3, 0), (x + dx * 1.1, 1.0, .05), .015, LOG_DARK)
    for x in (-1.5, -.5, .6, 1.6):
        beam(m, (x, 2.3, .35), (x, 1.9, .35), .015, LOG_DARK)
        m.egg(x, 1.7, .35, .14, .25, .1, rng.choice(["9a4b2e", "7f3a24"]), 6)
    return m


# ───────── 엘프 ─────────

def elf_sanctum():
    """Great silver tree palace: root arches at the foot, spiral platforms, tiers of leaf crowns, a moon crystal."""
    m = Sculpt()
    rng = random.Random(421)
    # 뿌리 아치 (여섯 갈래가 땅을 짚고 줄기로 모인다)
    for k in range(6):
        a = k / 6 * math.tau + .25
        ca, sa = math.cos(a), math.sin(a)
        m.sweep([(ca * 5.6, -.2, sa * 5.6, .45, .45), (ca * 4.6, 1.6, sa * 4.6, .7, .7), (ca * 3.2, 3.2, sa * 3.2, .9, .9),
                 (ca * 1.8, 4.6, sa * 1.8, 1.0, 1.0)], BARK if k % 2 else BARK_DARK, 9)
    # 줄기: 비틀린 은빛 기둥
    path = []
    for k in range(9):
        t = k / 8
        y = 3.0 + t * 15.5
        r = 2.1 * (1 - .55 * t) + .3
        path.append((.4 * math.sin(t * 4), y, .3 * math.cos(t * 3), r, r))
    m.sweep(path, BARK, 14)
    for k in range(4):
        a = k / 4 * math.tau
        p2 = [(x + math.cos(a + y * .25) * r * .85, y, z + math.sin(a + y * .25) * r * .85, .22, .22) for x, y, z, r, _ in path[:-1]]
        m.sweep(p2, BARK_DARK, 6)
    # 문: 뿌리 사이 빛나는 아치
    arch_door(m, 0, 0, 2.05, 1.8, 3.2, color="cfe9e4", depth=.3)
    arch_frame(m, 0, 0, 2.2, 1.8, 3.2, ELF_GOLD, .13)
    # 둘레 테라스 (나선 고리 셋)
    for k, (y, rr) in enumerate([(6.2, 5.0), (10.4, 4.0), (14.2, 3.2)]):
        cyl(m, 0, y, 0, rr, .3, rng.choice(MARBLE), 20, top=rr * 1.02)
        ring(m, 0, y + .55, 0, rr * 1.0, .05, ELF_GOLD, 26, height=.05)
        for j in range(10):
            a = j / 10 * math.tau
            beam(m, (math.cos(a) * rr, y + .3, math.sin(a) * rr), (math.cos(a) * rr, y + .6, math.sin(a) * rr), .04, ELF_GOLD)
        # 받침 가지
        for j in range(4):
            a = j / 4 * math.tau + k
            m.sweep([(math.cos(a) * 1.5, y - 1.6, math.sin(a) * 1.5, .25, .25), (math.cos(a) * rr * .85, y, math.sin(a) * rr * .85, .12, .12)], BARK_DARK, 6)
        # 잎 지붕을 이고 있는 작은 정자 두 채
        for j in range(2):
            a = j * math.pi + k * 1.1
            px, pz = math.cos(a) * rr * .72, math.sin(a) * rr * .72
            for q in range(4):
                b = q / 4 * math.tau + .4
                beam(m, (px + math.cos(b) * .7, y + .3, pz + math.sin(b) * .7), (px + math.cos(b) * .6, y + 2.0, pz + math.sin(b) * .6), .05, BARK)
            m.sweep([(px, y + 1.95, pz, 1.25, 1.25), (px, y + 2.35, pz, .95, .95), (px, y + 2.9, pz, .05, .05)], rng.choice(LEAF), 10)
            m.egg(px, y + 1.4, pz, .22, .3, .22, CRYSTAL, 7)
    # 잎 왕관 세 층
    for k, (y, rr, hh) in enumerate([(16.0, 6.8, 2.4), (18.6, 5.2, 2.2), (20.8, 3.4, 1.9)]):
        for j in range(7 - k):
            a = j / (7 - k) * math.tau + k * .4
            strata(m, rng, (math.cos(a) * rr * .45, y, math.sin(a) * rr * .45), (rr * .55, hh, rr * .55),
                   [(0, .55, [LEAF[2]]), (.35, 1.0, LEAF[:2]), (.75, .8, LEAF[1:]), (1, .25, [LEAF[3]])], 9, .2)
    # 달 수정
    m.sweep([(0, 22.3, 0, .02, .02), (0, 23.4, 0, .7, .7), (0, 25.2, 0, .02, .02)], CRYSTAL, 6)
    m.sweep([(0, 22.9, 0, .02, .02), (0, 23.5, 0, .35, .35), (0, 24.4, 0, .02, .02)], CRYSTAL_CORE, 6)
    ring(m, 0, 23.4, 0, 1.15, .06, ELF_GOLD, 26)
    # 늘어진 꽃 등불
    for j in range(8):
        a = j / 8 * math.tau + .2
        x, z = math.cos(a) * 5.4, math.sin(a) * 5.4
        beam(m, (x, 16.0, z), (x, 13.6, z), .02, "c8d3c8")
        m.egg(x, 13.4, z, .22, .32, .22, rng.choice([CRYSTAL, GLOW, PETAL[0]]), 7)
    # 발치의 빛나는 꽃
    for j in range(16):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(5.8, 7.4)
        x, z = math.cos(a) * r, math.sin(a) * r
        beam(m, (x, 0, z), (x, .45, z), .03, LEAF[2])
        m.egg(x, .5, z, .14, .1, .14, rng.choice(PETAL), 6)
    return m


def elf_barracks():
    """Warden hall: an open pavilion on a curved marble platform, leaf-shaped roofs, bow racks and archery targets."""
    m = Sculpt()
    rng = random.Random(422)
    # 반달 모양 대리석 단 (계단 둘)
    for k, (r, y) in enumerate([(5.6, 0), (5.0, .35)]):
        strata(m, rng, (0, y - .3, -1.0), (r, .65, r * .62), [(0, 1, MARBLE), (1, .98, MARBLE)], 20)
    # 은빛 기둥 여덟 (덩굴 감김)
    for k in range(8):
        a = math.pi * (k / 7) + math.pi
        x, z = math.cos(a) * 4.2, -1.0 - math.sin(a) * 2.4
        path = [(x, .7, z, .2, .2), (x, 2.0, z, .16, .16), (x, 3.4, z, .17, .17), (x, 3.9, z, .26, .26)]
        m.sweep(path, BARK, 9)
        m.sweep([(x + math.cos(t * 6) * .22, .8 + t * 3.0, z + math.sin(t * 6) * .22, .04, .04) for t in [i / 8 for i in range(9)]], LEAF[2], 5)
    # 잎 모양 지붕: 길게 휜 잎 세 장이 겹친다
    for j, (dx, rot, s) in enumerate([(0, 0, 1.0), (-2.4, .25, .75), (2.4, -.25, .75)]):
        path = []
        for k in range(9):
            t = k / 8
            w = math.sin(t * math.pi) * 3.2 * s + .05
            y = 4.0 + math.sin(t * math.pi) * 1.1 * s + t * .2
            z = -1.0 + (t - .5) * 7.0 * s
            x = dx + math.sin(rot) * (t - .5) * 3
            path.append((x, y, z, w, .18))
        m.sweep(path, LEAF[j % 3], 10)
        m.sweep([(p[0], p[1] + .19, p[2], .06, .04) for p in path], ELF_GOLD, 5)
    # 뒤쪽 휘어진 벽 (은빛 막)
    for k in range(10):
        a = math.pi * (1 + k / 9)
        x, z = math.cos(a) * 4.0, -1.0 - math.sin(a) * 2.3 * -1
        if z > -1.0: z = -1.0 - (z + 1.0)
        box(m, x, 1.9, z - .2, .8, 2.4, .12, rng.choice(MARBLE))
    # 활 걸이
    for x in (-2.0, 2.0):
        beam(m, (x - .7, .7, -2.3), (x - .7, 2.2, -2.3), .05, BARK_DARK)
        beam(m, (x + .7, .7, -2.3), (x + .7, 2.2, -2.3), .05, BARK_DARK)
        beam(m, (x - .8, 2.0, -2.3), (x + .8, 2.0, -2.3), .04, ELF_GOLD)
        for k in range(3):
            px = x - .4 + k * .4
            path = [(px, 1.95 - .9 * math.sin(t * math.pi) * 0 - t * 1.2, -2.25 + .25 * math.sin(t * math.pi), .03, .03) for t in [i / 6 for i in range(7)]]
            m.sweep(path, "d9c9a0", 5)
    # 과녁 셋 (앞쪽 풀밭)
    for x in (-3.4, 0.0, 3.4):
        z = 5.2
        for s in (-1, 1):
            beam(m, (x + s * .5, 0, z - .3), (x + s * .3, 1.9, z), .05, BARK_DARK)
        for k, (r, c) in enumerate([(.85, "f3ecd9"), (.62, "5f9a7e"), (.4, "f3ecd9"), (.18, ELF_GOLD)]):
            m.sweep([(x, 1.5, z + .02 * k, r, r), (x, 1.5, z + .02 * k + .1, r, r)], c, 16)
    # 등불 기둥 둘
    for x in (-5.2, 5.2):
        beam(m, (x, 0, 1.4), (x, 2.6, 1.4), .06, BARK)
        m.sweep([(x, 2.6, 1.4, .04, .04), (x + .3, 2.9, 1.4, .04, .04), (x + .5, 2.7, 1.4, .03, .03)], BARK, 5)
        m.egg(x + .5, 2.4, 1.4, .16, .24, .16, CRYSTAL, 7)
    return m


def elf_lantern():
    m = Sculpt()
    path = [(0, 0, 0, .12, .12), (.05, 1.2, 0, .08, .08), (-.05, 2.3, 0, .07, .07), (.2, 2.9, 0, .05, .05), (.65, 3.05, 0, .04, .04), (.95, 2.85, 0, .03, .03)]
    m.sweep(path, BARK, 7)
    m.sweep([(.95, 2.8, 0, .015, .015), (.95, 2.55, 0, .015, .015)], ELF_GOLD, 4)
    m.sweep([(.95, 2.55, 0, .05, .05), (.95, 2.4, 0, .2, .2), (.95, 2.1, 0, .18, .18), (.95, 1.95, 0, .03, .03)], CRYSTAL, 8)
    m.egg(.95, 2.25, 0, .1, .14, .1, CRYSTAL_CORE, 6)
    for k in range(3):
        a = k / 3 * math.tau
        m.sweep([(0, .05, 0, .05, .05), (math.cos(a) * .4, .02, math.sin(a) * .4, .01, .01)], BARK_DARK, 5)
    m.sweep([(.05 + math.cos(t * 7) * .1, .3 + t * 2.2, math.sin(t * 7) * .1, .025, .025) for t in [i / 10 for i in range(11)]], LEAF[0], 5)
    return m


def elf_garden():
    m = Sculpt()
    rng = random.Random(424)
    # 휘어진 돌 화단 두 개
    for k, (cx, cz, r) in enumerate([(-1.6, 0, 2.2), (1.9, .6, 1.7)]):
        ring(m, cx, .2, cz, r, .22, rng.choice(MARBLE), 20, height=.25)
        strata(m, rng, (cx, -.05, cz), (r * .95, .3, r * .95), [(0, 1, SOIL), (1, .98, ["5e5a3a"])], 14)
        for j in range(int(r * 9)):
            a = rng.uniform(0, math.tau)
            rr = rng.uniform(0, r * .85)
            x, z = cx + math.cos(a) * rr, cz + math.sin(a) * rr
            h = rng.uniform(.3, .75)
            beam(m, (x, .2, z), (x, h, z), .025, rng.choice(LEAF))
            if j % 2:
                m.egg(x, h, z, .12, .09, .12, rng.choice(PETAL + [CRYSTAL]), 6)
            else:
                m.egg(x, h * .7, z, .16, .1, .16, rng.choice(LEAF), 6)
    # 물뿌리개 대신 물 항아리
    m.sweep([(.2, 0, -1.9, .2, .2), (.2, .3, -1.9, .32, .32), (.2, .55, -1.9, .18, .18), (.2, .65, -1.9, .2, .2)], "9fc1c9", 10)
    return m


def elf_moonwell():
    m = Sculpt()
    rng = random.Random(425)
    ring(m, 0, .3, 0, 2.2, .35, MARBLE[0], 28, height=.32)
    ring(m, 0, .62, 0, 2.2, .14, ELF_GOLD, 28, height=.05)
    cyl(m, 0, -.1, 0, 2.0, .45, WATER, 24)
    cyl(m, 0, .35, 0, 1.95, .02, "a9e3ef", 24)
    m.sweep([(0, .3, 0, .35, .35), (0, .9, 0, .25, .25), (0, 1.6, 0, .3, .3)], MARBLE[1], 10)
    m.sweep([(0, 1.6, 0, .02, .02), (0, 2.1, 0, .32, .32), (0, 2.9, 0, .02, .02)], CRYSTAL, 6)
    m.egg(0, 2.2, 0, .14, .22, .14, CRYSTAL_CORE, 6)
    for k in range(6):
        a = k / 6 * math.tau
        m.egg(math.cos(a) * 1.2, .38, math.sin(a) * 1.2, .3, .05, .3, rng.choice(["9fd3a8", "b5e0b0"]), 7)
        m.egg(math.cos(a) * 1.2, .44, math.sin(a) * 1.2, .08, .08, .08, PETAL[k % 3], 5)
    return m


# ───────── 손에 드는 도구 (손잡이 아래 끝이 원점, +y로 선다) ─────────

def tool_hoe():
    m = Sculpt()
    beam(m, (0, 0, 0), (0, 1.5, 0), .035, TRIM)
    m.sweep([(0, 1.45, -.02, .03, .05), (0, 1.48, .25, .14, .02), (0, 1.38, .32, .15, .02)], IRON, 6)
    return m


def tool_hammer():
    m = Sculpt()
    beam(m, (0, 0, 0), (0, .75, 0), .03, TRIM)
    m.sweep([(0, .78, -.16, .09, .09), (0, .78, .16, .1, .1)], IRON, 8)
    return m


def tool_axe():
    m = Sculpt()
    beam(m, (0, 0, 0), (0, 1.0, 0), .035, TRIM)
    m.sweep([(0, .95, -.02, .03, .06), (0, .9, .18, .2, .03), (0, .86, .27, .24, .02)], IRON, 6)
    return m


def tool_bucket():
    m = Sculpt()
    m.sweep([(0, 0, 0, .17, .17), (0, .32, 0, .21, .21)], TRIM, 10)
    cyl(m, 0, .27, 0, .19, .02, WATER, 10)
    ring(m, 0, .3, 0, .21, .02, IRON, 12)
    m.sweep([(-.21, .3, 0, .015, .015), (0, .55, 0, .015, .015), (.21, .3, 0, .015, .015)], IRON, 4)
    return m


def tool_sack():
    m = Sculpt()
    m.egg(0, .3, 0, .3, .32, .25, "c7ab7a", 9)
    m.sweep([(0, .58, 0, .1, .1), (0, .72, 0, .06, .06), (0, .8, 0, .11, .09)], "b8996a", 7)
    return m


def tool_basket():
    m = Sculpt()
    rng = random.Random(9)
    m.sweep([(0, 0, 0, .2, .16), (0, .25, 0, .3, .24)], "b48051", 10)
    for k in range(5):
        m.egg(rng.uniform(-.15, .15), .28, rng.uniform(-.1, .1), .09, .08, .09, rng.choice(["c9352c", "8fbf5a", "f2c94c"]), 6)
    m.sweep([(-.3, .25, 0, .02, .02), (0, .55, 0, .02, .02), (.3, .25, 0, .02, .02)], "9c6949", 5)
    return m


def tool_log():
    m = Sculpt()
    m.sweep([(-.7, 0, 0, .16, .16), (.7, 0, 0, .15, .15)], LOG, 8)
    cyl(m, -.71, -.01, 0, .14, .02, "c7a47a", 8)
    return m


MODELS = {
    "HumanKeep": human_keep, "HumanBarracks": human_barracks, "Townhouse": human_townhouse,
    "VillageWell": human_well, "MarketStall": human_market, "CropField": human_field, "HumanWallTower": human_wall_tower,
    "OrcStronghold": orc_stronghold, "OrcBarracks": orc_barracks, "OrcForge": orc_forge, "OrcBonfire": orc_bonfire, "HideRack": orc_rack,
    "ElfSanctum": elf_sanctum, "ElfBarracks": elf_barracks, "ElfLantern": elf_lantern, "ElfGarden": elf_garden, "MoonWell": elf_moonwell,
    "ToolHoe": tool_hoe, "ToolHammer": tool_hammer, "ToolAxe": tool_axe, "ToolBucket": tool_bucket,
    "ToolSack": tool_sack, "ToolBasket": tool_basket, "ToolLog": tool_log,
}

LABELS = {
    "HumanKeep": "사람 성채", "HumanBarracks": "사람 병영", "Townhouse": "이층집", "VillageWell": "우물", "MarketStall": "장터 노점",
    "CropField": "밭", "HumanWallTower": "성벽 탑", "OrcStronghold": "오크 족장 대전", "OrcBarracks": "오크 투기장 병영",
    "OrcForge": "오크 대장간", "OrcBonfire": "오크 모닥불", "HideRack": "가죽 건조대", "ElfSanctum": "엘프 성수 궁",
    "ElfBarracks": "엘프 파수대", "ElfLantern": "엘프 등불", "ElfGarden": "엘프 정원", "MoonWell": "달 샘",
    "ToolHoe": "괭이", "ToolHammer": "망치", "ToolAxe": "도끼", "ToolBucket": "물동이", "ToolSack": "자루", "ToolBasket": "바구니", "ToolLog": "통나무",
}


def sheet(built, folder, names, filename, cols=4, cell=(360, 300)):
    font = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 22)
    rows = math.ceil(len(names) / cols)
    im = Image.new("RGB", (cols * cell[0], rows * (cell[1] + 36)), (244, 238, 223))
    d = ImageDraw.Draw(im)
    for i, name in enumerate(names):
        x, y = (i % cols) * cell[0], (i // cols) * (cell[1] + 36)
        tile = render(built[name], cell[0] * 2, cell[1] * 2).resize(cell, Image.Resampling.LANCZOS)
        im.paste(tile, (x, y), tile)
        d.text((x + 12, y + cell[1] + 4), LABELS.get(name, name), font=font, fill=(38, 60, 56))
    im.save(f"{folder}/{filename}")


if __name__ == "__main__":
    only = [a for a in sys.argv[2:]]
    built = {n: f() for n, f in MODELS.items() if not only or n in only}
    if len(sys.argv) > 1:
        names = list(built)
        sheet(built, sys.argv[1], [n for n in names if not n.startswith("Tool")], "Strongholds.png")
        tools = [n for n in names if n.startswith("Tool")]
        if tools: sheet(built, sys.argv[1], tools, "Tools.png", cols=8, cell=(180, 220))
    else:
        for name, model in built.items():
            write(name, model)
