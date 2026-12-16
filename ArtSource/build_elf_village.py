"""Elf village homes, grove trees and the living-wood fence (R-428).

Every home stands on its origin with the door facing +z. Fence sections run 6 m along z, centred on the origin,
with a post at z = -3 only (the next section supplies the post at +3). Pass a directory to render a preview sheet only:
    python build_elf_village.py <dir>
Without arguments the models are written to Assets/_Project/Resources/Landscape as .landform files.
"""
import math
import random
import sys

from build_fauna import Sculpt
from build_landscape import strata
from build_settlements import beam
from build_sky_villages import write
from build_strongholds import (cyl, ring, arch_door, arch_frame, sheet, LABELS,
                               BARK, BARK_DARK, LEAF, ELF_GOLD, CRYSTAL, CRYSTAL_CORE, MARBLE, PETAL, GLOW)

# 엘프 마을 전용 색
BARK_SHADE = "bcc6bf"
MOSS = ["7fa77a", "6c9a70", "8fb487"]
LEAF_DEEP = ["3f7f6b", "4a8b74", "37715f"]
LEAF_MID = ["5f9a7e", "6aa586", "579276"]
LEAF_LIGHT = ["78b58c", "86be92", "6faa84"]
LEAF_TIP = ["a9d6a2", "b5dca6"]
SHINGLE = ["4f8a70", "5f9a7e", "45806a", "6aa586"]
WALL_WOOD = ["e9e1cc", "efe8d6", "e2d9c1"]
DOOR = "7c5a3e"
WINDOW = "ffe6a8"
VINE = "4f8a70"


# ───────── 공통 조각 ─────────

def twist_trunk(m, rng, base, top, r0, r1, height, turns=1.2, strands=5, color=BARK, dark=BARK_DARK, y0=0.0):
    """Silver trunk: a tapering core with strands wound round it, so the bark reads as braided wood."""
    bx, bz = base
    tx, tz = top
    path = []
    for k in range(10):
        t = k / 9
        e = t * t * (3 - 2 * t)
        r = r0 + (r1 - r0) * t
        path.append((bx + (tx - bx) * e + .12 * math.sin(t * 5.1), y0 + height * t, bz + (tz - bz) * e + .1 * math.cos(t * 4.3), r, r))
    m.sweep(path, color, 14)
    for s in range(strands):
        a0 = s / strands * math.tau
        p2 = []
        for x, y, z, r, _ in path[:-1]:
            a = a0 + (y - y0) / height * turns * math.tau
            p2.append((x + math.cos(a) * r * .9, y, z + math.sin(a) * r * .9, r * .2, r * .2))
        m.sweep(p2, dark if s % 2 else BARK_SHADE, 6)
    return path


def roots(m, rng, cx, cz, r_trunk, n=6, reach=2.4, phase=0.0, skip=None):
    """Flared roots that grip the ground and climb into the trunk."""
    for k in range(n):
        a = k / n * math.tau + phase + rng.uniform(-.15, .15)
        if skip and skip(a):
            continue
        ca, sa = math.cos(a), math.sin(a)
        rr = reach * rng.uniform(.85, 1.15)
        m.sweep([(cx + ca * rr, -.15, cz + sa * rr, .09, .07), (cx + ca * rr * .72, .12, cz + sa * rr * .72, .24, .2),
                 (cx + ca * r_trunk * 1.25, .7, cz + sa * r_trunk * 1.25, .36, .34),
                 (cx + ca * r_trunk * .6, 1.6, cz + sa * r_trunk * .6, .3, .3)], BARK if k % 2 else BARK_SHADE, 8)


def leaf_cloud(m, rng, x, y, z, w, h, layers=(LEAF_DEEP, LEAF_MID, LEAF_LIGHT, LEAF_TIP), lean=.3, sides=9):
    """One soft leaf mass: dark underside, lighter crown, a pale rim on top."""
    deep, mid, light, tip = layers
    strata(m, rng, (x, y, z), (w, h, w), [(0, .4, deep), (.2, .88, deep), (.45, 1.0, mid), (.7, .86, mid + light), (.88, .58, light), (1, .2, tip)], sides, lean)


def canopy(m, rng, cx, cy, cz, spread, height, clusters=7, layers=None):
    """A crown made of overlapping leaf clouds on a few branches, never a single ball."""
    layers = layers or (LEAF_DEEP, LEAF_MID, LEAF_LIGHT, LEAF_TIP)
    phase = rng.uniform(0, math.tau)
    for j in range(clusters):
        a = j / clusters * math.tau + phase
        rr = spread * rng.uniform(.45, .72)
        x, z = cx + math.cos(a) * rr, cz + math.sin(a) * rr
        y = cy + rng.uniform(-.15, .35) * height
        m.sweep([(cx, cy - height * .55, cz, .22, .22), (cx + (x - cx) * .5, y - height * .3, cz + (z - cz) * .5, .14, .14),
                 (x, y - height * .1, z, .06, .06)], BARK_SHADE, 6)
        leaf_cloud(m, rng, x, y - height * .35, z, spread * rng.uniform(.4, .52), height * rng.uniform(.85, 1.1), layers, sides=11)
    leaf_cloud(m, rng, cx, cy, cz, spread * .55, height * 1.15, layers, sides=11)


def hanging_lantern(m, x, y, z, drop=.9, color=CRYSTAL):
    beam(m, (x, y, z), (x, y - drop, z), .018, "c8d3c8")
    m.sweep([(x, y - drop, z, .03, .03), (x, y - drop - .12, z, .15, .15), (x, y - drop - .38, z, .13, .13), (x, y - drop - .5, z, .02, .02)], color, 8)
    m.egg(x, y - drop - .25, z, .07, .1, .07, CRYSTAL_CORE, 6)


def leaf_dome(m, rng, cx, y, cz, rx, rz, h, rows=5, tip_curl=True):
    """Overlapping rows of pointed leaf shingles that close into a curled tip."""
    for k in range(rows):
        t0 = k / rows
        rad = 1 - t0 ** 1.6
        n = max(6, int(22 * rad))
        yy = y + h * t0
        for j in range(n):
            a = (j + (k % 2) * .5) / n * math.tau
            ca, sa = math.cos(a), math.sin(a)
            lx, lz = cx + ca * rx * rad * 1.06, cz + sa * rz * rad * 1.06
            ux, uz = cx + ca * rx * (1 - ((k + 1.4) / rows) ** 1.6) * .9, cz + sa * rz * (1 - ((k + 1.4) / rows) ** 1.6) * .9
            w = (rx + rz) * .5 * rad * math.tau / n * .62
            m.sweep([(lx, yy - .1, lz, w * .25, .05), (lx * .7 + ux * .3, yy + h / rows * .35, lz * .7 + uz * .3, w, .07),
                     (ux, yy + h / rows * 1.35, uz, w * .35, .05)], rng.choice(SHINGLE), 5)
    top = y + h
    m.sweep([(cx, top - .3, cz, rx * .18, rz * .18), (cx, top + .2, cz, rx * .1, rz * .1), (cx + .15, top + .7, cz, .06, .06),
             (cx + .45, top + .95, cz, .04, .04), (cx + .62, top + .78, cz, .03, .03)] if tip_curl else
            [(cx, top - .3, cz, rx * .18, rz * .18), (cx, top + .5, cz, .03, .03)], LEAF_DEEP[0], 7)
    m.egg(cx + .62, top + .68, cz, .09, .12, .09, CRYSTAL, 6)


def round_window(m, x, y, z, r=.32, face=(0, 0, 1)):
    fx, _, fz = face
    m.sweep([(x - fx * .06, y, z - fz * .06, r, r), (x + fx * .08, y, z + fz * .08, r, r)], WINDOW, 12)
    ring_pts = []
    for i in range(17):
        a = i / 16 * math.tau
        # 창틀: 벽과 같은 면에 놓인 금빛 고리
        px = x + (math.cos(a) * r * 1.12) * (1 if fz else 0)
        pz = z + (math.cos(a) * r * 1.12) * (1 if fx else 0)
        ring_pts.append((px + fx * .1, y + math.sin(a) * r * 1.12, pz + fz * .1, .045, .045))
    m.sweep(ring_pts, ELF_GOLD, 5)


def flowers(m, rng, cx, cz, r0, r1, n, y=0.0):
    for _ in range(n):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(r0, r1)
        x, z = cx + math.cos(a) * r, cz + math.sin(a) * r
        h = rng.uniform(.25, .5)
        beam(m, (x, y, z), (x, y + h, z), .025, rng.choice(LEAF_MID))
        m.egg(x, y + h + .04, z, .11, .08, .11, rng.choice(PETAL), 6)


# ───────── 집 ─────────

def elf_root_home():
    """A round home grown into the flared roots of a great silver tree: leaf-shingle dome, arched door, lit round windows,
    a balcony ring higher up the trunk and a layered crown above."""
    m = Sculpt()
    rng = random.Random(4281)
    # 집 뒤쪽 큰 나무 (줄기가 지붕을 뚫고 오른다)
    tx, tz = 0, -.9
    roots(m, rng, tx, tz, 1.0, n=7, reach=3.0, phase=.3, skip=lambda a: math.sin(a) > .55)
    path = twist_trunk(m, rng, (tx, tz), (tx + .3, tz - .2), 1.05, .45, 10.5, turns=.9)
    # 돌 기단 (대리석 낮은 띠, 살짝 타원)
    strata(m, rng, (0, -.2, 0), (3.0, .55, 2.6), [(0, 1, MARBLE), (.8, 1.02, MARBLE), (1, .97, MOSS)], 18)
    # 벽: 흰 나무 판 벽을 은빛 갈비 기둥이 감싼다
    walls = 20
    for j in range(walls):
        a0, a1 = j / walls * math.tau, (j + 1) / walls * math.tau
        am = (a0 + a1) / 2
        x, z = math.cos(am) * 2.62, math.sin(am) * 2.25
        w = 2.45 * math.tau / walls * 1.02
        # 판자 한 장: 위로 갈수록 살짝 안으로 기운다
        m.sweep([(x, .35, z, .12, w * .55), (x * .95, 2.45, z * .95, .12, w * .55)], rng.choice(WALL_WOOD), 4)
    for j in range(10):
        a = j / 10 * math.tau + .16
        x, z = math.cos(a) * 2.72, math.sin(a) * 2.34
        m.sweep([(x * 1.03, .3, z * 1.03, .12, .12), (x, 1.4, z, .1, .1), (x * .96, 2.45, z * .96, .11, .11), (x * .86, 2.85, z * .86, .07, .07)], BARK, 7)
    ring(m, 0, 2.45, 0, 2.6, .1, ELF_GOLD, 32, height=.06, rz=2.24)
    # 잎 지붕
    leaf_dome(m, rng, 0, 2.35, -.05, 3.2, 2.85, 2.6, rows=6, tip_curl=False)
    # 문 (+z), 문 위 차양 잎
    arch_door(m, 0, .3, 2.28, 1.15, 2.05, color=DOOR, depth=.28)
    arch_door(m, 0, .34, 2.36, .9, 1.8, color="8e6a49", depth=.1)
    arch_frame(m, 0, .3, 2.42, 1.15, 2.05, ELF_GOLD, .1)
    m.egg(.3, 1.2, 2.45, .05, .05, .05, ELF_GOLD, 5)
    for s in (-1, 1):
        m.sweep([(s * .2, 2.55, 2.4, .05, .05), (s * .8, 2.6, 2.75, .35, .05), (s * 1.3, 2.3, 2.9, .05, .03)], rng.choice(LEAF_MID), 6)
    # 문 앞 디딤돌
    for k, (x, z) in enumerate([(0, 2.95), (.25, 3.6), (-.1, 4.25)]):
        strata(m, rng, (x, -.12, z), (.45, .2, .36), [(0, 1, MARBLE), (1, .9, MARBLE)], 8)
    # 둥근 창 (양옆)
    for s in (-1, 1):
        a = math.pi / 2 + s * .95
        x, z = math.cos(a) * 2.6, math.sin(a) * 2.23
        m.sweep([(x * .94, 1.45, z * .94, .34, .34), (x * 1.04, 1.45, z * 1.04, .34, .34)], WINDOW, 12)
        rot = (math.cos(a), math.sin(a))
        m.sweep([(x * 1.05 + -rot[1] * math.cos(t) * .4, 1.45 + math.sin(t) * .4, z * 1.05 + rot[0] * math.cos(t) * .4, .05, .05)
                 for t in [i / 16 * math.tau for i in range(17)]], ELF_GOLD, 5)
    # 위쪽 발코니 고리 (줄기 둘레)
    by = 6.4
    bx, bz = path[6][0], path[6][2]
    cyl(m, bx, by, bz, 1.9, .2, MARBLE[1], 18, top=1.95)
    ring(m, bx, by + .55, bz, 1.95, .04, ELF_GOLD, 24, height=.04)
    for j in range(12):
        a = j / 12 * math.tau
        beam(m, (bx + math.cos(a) * 1.95, by + .2, bz + math.sin(a) * 1.95), (bx + math.cos(a) * 1.95, by + .58, bz + math.sin(a) * 1.95), .03, ELF_GOLD)
    for j in range(4):
        a = j / 4 * math.tau + .4
        m.sweep([(bx + math.cos(a) * .5, by - 1.5, bz + math.sin(a) * .5, .18, .18), (bx + math.cos(a) * 1.6, by + .05, bz + math.sin(a) * 1.6, .08, .08)], BARK_SHADE, 6)
    # 가지와 잎 갓
    top = path[-1]
    canopy(m, rng, top[0], top[1] + .6, top[2], 4.6, 2.4, clusters=8)
    canopy(m, rng, top[0] - .2, top[1] - 1.8, top[2] + .1, 5.6, 2.2, clusters=7)
    for j in range(6):
        a = j / 6 * math.tau + .5
        hanging_lantern(m, top[0] + math.cos(a) * 3.6, top[1] - 2.5, top[2] + math.sin(a) * 3.6, drop=.7 + .3 * (j % 2),
                        color=[CRYSTAL, GLOW, PETAL[0]][j % 3])
    flowers(m, rng, 0, 0, 2.9, 3.8, 14)
    return m


def elf_pod_home():
    """A seed-pod home lifted on arching roots, reached by a curling stair; a slim tree grows from its crown."""
    m = Sculpt()
    rng = random.Random(4282)
    py = 3.0
    # 네 갈래 아치 뿌리가 꼬투리를 받친다
    for k in range(4):
        a = k / 4 * math.tau + math.pi / 4
        ca, sa = math.cos(a), math.sin(a)
        m.sweep([(ca * 3.0, -.2, sa * 2.7, .16, .14), (ca * 2.8, .9, sa * 2.5, .28, .26), (ca * 2.3, 2.1, sa * 2.0, .32, .3),
                 (ca * 1.4, py + .2, sa * 1.2, .3, .3), (ca * .5, py + .6, sa * .4, .2, .2)], BARK if k % 2 else BARK_SHADE, 9)
        m.sweep([(ca * 3.0, -.1, sa * 2.7, .05, .05), (ca * 2.6, 1.4, sa * 2.3, .06, .06), (ca * 2.1, 2.5, sa * 1.8, .05, .05)], VINE, 5)
    # 가운데 기둥 줄기
    twist_trunk(m, rng, (0, 0), (0, 0), .45, .4, py + .5, turns=.6, strands=4)
    roots(m, rng, 0, 0, .45, n=5, reach=1.4)
    # 꼬투리 몸통: 아래가 둥근 달걀형, 흰 판 + 은빛 테
    body = []
    for k in range(9):
        t = k / 8
        r = math.sin(math.pi * (.08 + t * .84)) * 2.35
        body.append((0, py + t * 3.0, 0, r, r * .92))
    m.sweep(body, WALL_WOOD[0], 18)
    for j in range(8):
        a = j / 8 * math.tau
        m.sweep([(math.cos(a) * b[3] * 1.02, b[1], math.sin(a) * b[4] * 1.02, .07, .07) for b in body[1:-1]], BARK, 6)
    ring(m, 0, py + 1.5, 0, 2.38, .08, ELF_GOLD, 30, height=.05, rz=2.2)
    # 잎 모자 (꼬투리 위)
    leaf_dome(m, rng, 0, py + 2.35, 0, 2.3, 2.15, 1.9, rows=5)
    # 문·창: 앞(+z)
    arch_door(m, 0, py + .35, 2.08, .95, 1.75, color=DOOR, depth=.35)
    arch_frame(m, 0, py + .35, 2.24, .95, 1.75, ELF_GOLD, .08)
    for s in (-1, 1):
        a = math.pi / 2 + s * 1.1
        x, z = math.cos(a) * 2.3, math.sin(a) * 2.15
        m.sweep([(x * .94, py + 1.55, z * .94, .28, .28), (x * 1.04, py + 1.55, z * 1.04, .28, .28)], WINDOW, 12)
    # 문 앞 작은 턱 + 난간
    cyl(m, 0, py + .15, 2.35, .95, .18, MARBLE[0], 14)
    for j in range(7):
        a = math.pi * (j / 6)
        beam(m, (math.cos(a) * .95, py + .33, 2.35 + math.sin(a) * .95), (math.cos(a) * .95, py + .85, 2.35 + math.sin(a) * .95), .03, ELF_GOLD)
    # 휘감아 내려가는 계단 (턱 → 오른쪽으로 돌아 앞 땅)
    steps = 11
    for k in range(steps):
        t = k / (steps - 1)
        a = math.pi * .5 - t * math.pi * .95
        r = 2.9 + t * .6
        x, z = math.cos(a) * r + .6, math.sin(a) * r * .9 + 1.3
        y = py + .1 - t * py
        strata(m, rng, (x, y - .12, z), (.55, .14, .32), [(0, 1, MARBLE), (1, .94, MARBLE)], 7)
        if k % 2 == 0:
            m.sweep([(x, y - .1, z, .06, .06), (x, y - 1.0 if y > 1 else -.1, z, .06, .06)], BARK_SHADE, 5)
    # 위로 자라는 가는 나무 + 갓
    twist_trunk(m, rng, (0, -.2), (-.4, -.5), .42, .26, 3.4, turns=.8, strands=4, y0=py + 3.4)
    canopy(m, rng, -.4, py + 7.4, -.5, 4.2, 1.8, clusters=7)
    for j in range(4):
        a = j / 4 * math.tau + .8
        hanging_lantern(m, -.4 + math.cos(a) * 3.0, py + 6.0, -.5 + math.sin(a) * 3.0, .5, [CRYSTAL, GLOW][j % 2])
    flowers(m, rng, 0, 0, 1.5, 3.6, 16)
    return m


def elf_leaf_hall():
    """A long low hall under one great curved leaf, walls of white planks between silver ribs, a lit window row."""
    m = Sculpt()
    rng = random.Random(4283)
    strata(m, rng, (0, -.2, 0), (2.6, .5, 3.6), [(0, 1, MARBLE), (.85, 1.02, MARBLE), (1, .96, MOSS)], 16)
    # 벽: 앞뒤가 둥근 긴 타원 고리
    n = 22
    for j in range(n):
        a = j / n * math.tau
        x, z = math.cos(a) * 2.15, math.sin(a) * 3.1
        w = 2.6 * math.tau / n * .78
        m.sweep([(x, .3, z, .12, w), (x * .96, 2.2, z * .96, .12, w)], rng.choice(WALL_WOOD), 4)
    for j in range(12):
        a = j / 12 * math.tau
        x, z = math.cos(a) * 2.25, math.sin(a) * 3.2
        m.sweep([(x * 1.04, .3, z * 1.04, .11, .11), (x, 1.3, z, .09, .09), (x * .96, 2.25, z * .96, .1, .1)], BARK, 7)
    ring(m, 0, 2.2, 0, 2.2, .08, ELF_GOLD, 30, height=.05, rz=3.15)
    # 큰 잎 지붕: 길쭉한 잎 비늘 지붕, 꼭대기 잎자루가 말려 올라간다
    leaf_dome(m, rng, 0, 2.1, 0, 2.75, 3.75, 2.3, rows=7)
    # 문 위 차양
    for sd in (-1, 1):
        m.sweep([(sd * .15, 2.45, 3.1, .05, .05), (sd * .75, 2.5, 3.6, .38, .05), (sd * 1.3, 2.2, 3.85, .05, .03)], rng.choice(LEAF_MID), 6)
    # 문 (+z 끝)
    arch_door(m, 0, .3, 3.05, 1.2, 1.95, color=DOOR, depth=.3)
    arch_frame(m, 0, .3, 3.2, 1.2, 1.95, ELF_GOLD, .1)
    hanging_lantern(m, 0, 3.5, 4.3, .8, GLOW)
    # 옆 창 줄
    for side in (-1, 1):
        for z in (-1.6, 0, 1.6):
            m.sweep([(side * 2.05, 1.45, z, .26, .26), (side * 2.25, 1.45, z, .26, .26)], WINDOW, 12)
    for z in (-2.8, 2.6):
        leaf_cloud(m, rng, 2.75, -.1, z, .62, .85, sides=10)
        m.egg(2.95, .62, z + .2, .08, .07, .08, PETAL[0], 5)
    flowers(m, rng, 0, 0, 2.8, 4.2, 14)
    return m


# ───────── 숲 나무 ─────────

def elf_tall_tree():
    """Tall silver tree with a narrow waist and three stepped leaf crowns, blossoms tucked in the lower crown."""
    m = Sculpt()
    rng = random.Random(4284)
    roots(m, rng, 0, 0, .7, n=6, reach=2.3)
    path = twist_trunk(m, rng, (0, 0), (.4, .2), .72, .3, 13.0, turns=1.1)
    for k, (y, spread, h) in enumerate([(6.8, 5.4, 2.0), (9.8, 4.2, 1.9), (12.6, 2.8, 1.8)]):
        t = y / 13.0
        cx, cz = .4 * t, .2 * t
        canopy(m, rng, cx, y, cz, spread, h, clusters=7 - k)
    for j in range(5):
        a = j / 5 * math.tau + .4
        m.egg(math.cos(a) * 3.2, 6.1, math.sin(a) * 3.2, .22, .2, .22, rng.choice(PETAL), 7)
    m.sweep([(.4, 14.2, .2, .02, .02), (.4, 14.6, .2, .3, .3), (.4, 15.3, .2, .02, .02)], CRYSTAL, 6)
    return m


def elf_willow_tree():
    """Weeping moon willow: a broad dome of leaves with long glowing strands hanging to head height."""
    m = Sculpt()
    rng = random.Random(4285)
    roots(m, rng, 0, 0, .85, n=7, reach=2.6)
    path = twist_trunk(m, rng, (0, 0), (-.3, .3), .85, .4, 7.5, turns=.7)
    top = path[-1]
    # 큰 가지 넷이 둥글게 벌어진다
    for j in range(5):
        a = j / 5 * math.tau + .3
        m.sweep([(top[0], top[1] - 1.5, top[2], .32, .32), (top[0] + math.cos(a) * 2.2, top[1] + .3, top[2] + math.sin(a) * 2.2, .18, .18),
                 (top[0] + math.cos(a) * 3.8, top[1] + .1, top[2] + math.sin(a) * 3.8, .08, .08)], BARK_SHADE, 7)
    canopy(m, rng, top[0], top[1] + .8, top[2], 6.2, 2.0, clusters=9)
    # 늘어진 잎 가닥
    for j in range(34):
        a = j / 34 * math.tau + rng.uniform(-.05, .05)
        r = rng.uniform(4.4, 5.4)
        x, z = top[0] + math.cos(a) * r, top[2] + math.sin(a) * r
        y0 = top[1] + rng.uniform(-.2, .6)
        drop = rng.uniform(3.2, 5.2)
        strand = [(x, y0, z, .09, .05), (x * 1.02, y0 - drop * .4, z * 1.02, .14, .06), (x * 1.03, y0 - drop * .8, z * 1.03, .1, .05),
                  (x * 1.03, y0 - drop, z * 1.03, .03, .03)]
        m.sweep(strand, rng.choice(LEAF_MID + LEAF_LIGHT), 5)
        if j % 3 == 0:
            m.egg(x * 1.03, y0 - drop - .08, z * 1.03, .09, .13, .09, rng.choice([CRYSTAL, PETAL[1], PETAL[2]]), 6)
    return m


def elf_spiral_tree():
    """Two silver trunks braid round each other and part into a crown shaped like an open hand of leaves."""
    m = Sculpt()
    rng = random.Random(4286)
    roots(m, rng, 0, 0, .9, n=6, reach=2.5, phase=.4)
    H = 10.5
    for s in (0, 1):
        path = []
        for k in range(12):
            t = k / 11
            a = s * math.pi + t * math.tau * 1.15
            r = .55 + t * t * 1.6
            path.append((math.cos(a) * r, t * H, math.sin(a) * r, .55 - .35 * t, .55 - .35 * t))
        m.sweep(path, BARK if s else BARK_SHADE, 12)
        end = path[-1]
        canopy(m, rng, end[0] * 1.2, H + .8, end[2] * 1.2, 4.0, 2.1, clusters=6)
    canopy(m, rng, 0, H + 2.0, 0, 3.6, 2.0, clusters=5, layers=(LEAF_MID, LEAF_LIGHT, LEAF_TIP, ["f1cfe0", "f6dde8"]))
    for j in range(5):
        a = j / 5 * math.tau
        hanging_lantern(m, math.cos(a) * 3.1, H + .1, math.sin(a) * 3.1, .9, [CRYSTAL, GLOW, PETAL[0]][j % 3])
    flowers(m, rng, 0, 0, 1.6, 3.2, 10)
    return m


# ───────── 울타리 ─────────

def elf_fence():
    """6 m section of living-wood fence: curled silver stakes, two woven wattle rails that wind over and under each other,
    a climbing vine with leaves and a few blossoms, a mossy kerb of white stones."""
    m = Sculpt()
    rng = random.Random(4287)
    L = 6.0
    # 이끼 낀 흰 돌 턱
    z = -L / 2
    while z < L / 2 - .1:
        ln = rng.uniform(.6, .95)
        ln = min(ln, L / 2 - z)
        strata(m, rng, (rng.uniform(-.04, .04), -.12, z + ln / 2), (.3, .24, ln / 2 * 1.02), [(0, 1, MARBLE), (.75, 1.02, MARBLE), (1, .8, MARBLE)], 7)
        z += ln
    # 말뚝: 끝이 고사리처럼 말린 은빛 말뚝 (z = -3, -1, 1)
    for k, pz in enumerate((-3.0, -1.0, 1.0)):
        big = k == 0
        h = 1.75 if big else 1.45
        r = .13 if big else .1
        curl = 1 if k % 2 == 0 else -1
        m.sweep([(0, -.1, pz, r * 1.4, r * 1.4), (0, .5, pz, r * 1.1, r * 1.1), (.02, h * .8, pz, r, r), (0, h, pz, r * .85, r * .85),
                 (curl * .12, h + .2, pz + .05, r * .7, r * .7), (curl * .28, h + .18, pz + .08, r * .5, r * .5),
                 (curl * .3, h + .02, pz + .06, r * .35, r * .35), (curl * .18, h - .02, pz + .04, r * .2, r * .2)], BARK, 8)
        m.sweep([(r * .9 * math.cos(t * 9), .1 + t * h * .85, pz + r * .9 * math.sin(t * 9), .025, .025) for t in [i / 10 for i in range(11)]], BARK_DARK, 4)
        if big:
            m.egg(curl * .22, h + .05, pz + .07, .07, .09, .07, CRYSTAL, 6)
    # 엮은 가로대: 위·아래 두 줄. 줄마다 가지 셋이 말뚝 사이를 앞뒤로 넘나들며 꼬인다
    for base in (.5, 1.05):
        for strand in range(3):
            pts = []
            steps = 37
            for i in range(steps):
                u = i / (steps - 1)
                zz = -L / 2 + u * L
                ph = u * L * math.pi * .75 + strand * math.tau / 3
                pts.append((math.sin(ph) * .085, base + math.cos(ph) * .07, zz, .05, .05))
            m.sweep(pts, ["e0e4db", "c3ccc4", "d2d9d0"][strand], 6)
    # 덩굴: 위 가로대를 따라 기어가며 잎을 단다
    vine = []
    for i in range(31):
        u = i / 30
        zz = -L / 2 + u * L
        vine.append((math.cos(u * 17) * .1, 1.2 + math.sin(u * 11) * .12, zz, .03, .03))
    m.sweep(vine, VINE, 5)
    for i in range(18):
        u = (i + .5) / 18
        zz = -L / 2 + u * L
        y = 1.2 + math.sin(u * 11) * .12
        side = 1 if i % 2 else -1
        m.sweep([(side * .05, y, zz, .015, .015), (side * .17, y + .07, zz + .06, .08, .02), (side * .3, y + .05, zz + .12, .01, .01)],
                rng.choice(LEAF_MID + LEAF_LIGHT), 5)
    for pz in (-2.1, .1, 2.0):
        m.egg(.12, 1.32, pz, .09, .07, .09, rng.choice(PETAL), 6)
        m.egg(-.12, 1.28, pz + .3, .07, .06, .07, rng.choice(PETAL), 6)
    # 말뚝 발치의 풀
    for pz in (-3.0, -1.0, 1.0):
        for k in range(4):
            a = k * 1.7 + pz
            m.sweep([(math.cos(a) * .18, .05, pz + math.sin(a) * .18, .03, .03), (math.cos(a) * .3, .35, pz + math.sin(a) * .3, .015, .015)],
                    rng.choice(LEAF_LIGHT), 4)
    return m


def elf_fence_gate():
    """Gate post: a tall silver stake that bows outward (+z) like a shepherd's crook and carries a crystal lantern."""
    m = Sculpt()
    rng = random.Random(4288)
    strata(m, rng, (0, -.2, 0), (.6, .45, .6), [(0, 1, MARBLE), (.8, 1, MARBLE), (1, .7, MOSS)], 9)
    path = [(0, -.1, 0, .22, .22), (0, 1.0, 0, .18, .18), (.02, 2.2, 0, .16, .16), (0, 3.0, .1, .14, .14), (0, 3.45, .45, .11, .11),
            (0, 3.45, .9, .08, .08), (0, 3.2, 1.1, .06, .06), (0, 2.95, 1.0, .04, .04)]
    m.sweep(path, BARK, 9)
    m.sweep([(.2 * math.cos(t * 10), .1 + t * 3.0, .2 * math.sin(t * 10), .035, .035) for t in [i / 14 for i in range(15)]], VINE, 5)
    for k in range(9):
        t = (k + .5) / 9
        a = t * 10
        y = .1 + t * 3.0
        side = 1 if k % 2 else -1
        m.sweep([(.2 * math.cos(a), y, .2 * math.sin(a), .015, .015), (.2 * math.cos(a) + side * .2, y + .1, .2 * math.sin(a) + .08, .09, .02),
                 (.2 * math.cos(a) + side * .38, y + .08, .2 * math.sin(a) + .14, .01, .01)], rng.choice(LEAF_MID + LEAF_LIGHT), 5)
    hanging_lantern(m, 0, 3.4, .95, .55, CRYSTAL)
    leaf_cloud(m, rng, 0, 3.25, .2, .55, .45)
    m.egg(0, 3.7, .2, .14, .12, .14, PETAL[0], 6)
    return m


MODELS = {
    "ElfRootHome": elf_root_home, "ElfPodHome": elf_pod_home, "ElfLeafHall": elf_leaf_hall,
    "ElfTallTree": elf_tall_tree, "ElfWillowTree": elf_willow_tree, "ElfSpiralTree": elf_spiral_tree,
    "ElfFence": elf_fence, "ElfFenceGate": elf_fence_gate,
}

LABELS.update({
    "ElfRootHome": "뿌리 집", "ElfPodHome": "꼬투리 집", "ElfLeafHall": "잎 지붕 집",
    "ElfTallTree": "은빛 큰 나무", "ElfWillowTree": "달빛 버드나무", "ElfSpiralTree": "꼬인 쌍둥이 나무",
    "ElfFence": "덩굴 울타리", "ElfFenceGate": "울타리 문 기둥",
})


if __name__ == "__main__":
    built = {n: f() for n, f in MODELS.items()}
    if len(sys.argv) > 1:
        sheet(built, sys.argv[1], list(built), "ElfVillage.png", cols=4, cell=(400, 340))
    else:
        for name, model in built.items():
            write(name, model)
