"""Sky riders, road markers, war banners and border stones for the tribes (R-403).

Mounts face +z with the saddle on top; each wing is a separate model (right wing, root at the origin,
spreading along +x) so the game can flap it. Pass a directory to render a preview sheet only:
    python build_sky_riders.py <dir>
Without arguments the models are written to Assets/_Project/Resources/Landscape as .landform files.
"""
import math
import random
import sys

from PIL import Image, ImageDraw, ImageFont

from build_fauna import Sculpt, render
from build_settlements import box, beam, solid
from build_sky_villages import write, plume
from build_strongholds import cyl, cone, ring, STONE, STONE_LIGHT, HUMAN_BLUE, HUMAN_GOLD, WOOD, WOOD_DARK, BONE, BONE_DARK, \
    HIDE, LOG, ORC_RED, IRON, BARK, ELF_GOLD, CRYSTAL, CRYSTAL_CORE, LEAF, MARBLE, skull, tusk

# ───────── 공통: 탄 사람 ─────────

SKIN = {"Human": "cf956d", "Orc": "90a462", "Elf": "e6bfa4"}
CLOTH = {"Human": "355d78", "Orc": "884d39", "Elf": "417969"}
METAL = {"Human": "8e9ea6", "Orc": "6b5a4c", "Elf": "8fb8a2"}
TRIM = {"Human": HUMAN_GOLD, "Orc": "e1c99b", "Elf": ELF_GOLD}


def rider(m, tribe, x, y, z, lean=0.0):
    """A seated rider: legs straddle the saddle, body leans forward, arms reach forward to the weapon."""
    skin, cloth, metal, trim = SKIN[tribe], CLOTH[tribe], METAL[tribe], TRIM[tribe]
    orc, elf = tribe == "Orc", tribe == "Elf"
    w = .3 if orc else .22 if elf else .24
    # 다리: 안장 양옆으로 내려와 무릎을 굽힌다
    for s in (-1, 1):
        beam(m, (x + s * w * .9, y + .05, z), (x + s * (w + .25), y - .35, z + .28), .1, "4a3f38", .09)
        beam(m, (x + s * (w + .25), y - .35, z + .28), (x + s * (w + .22), y - .72, z + .12), .085, "3f3530", .075)
        m.egg(x + s * (w + .22), y - .78, z + .2, .08, .07, .15, "2f2a27", 6)
    # 몸통 (앞으로 숙인다)
    top = (x, y + .62, z + .12 + lean)
    m.sweep([(x, y + .02, z - .02, w * 1.05, .2), (x, y + .32, z + .05 + lean * .5, w * .95, .19), (top[0], top[1], top[2], w * 1.1, .2),
             (x, y + .78, z + .14 + lean, w * .7, .14)], cloth, 9)
    box(m, x, y + .12, z, w * 2.05, .09, .36, "5a4334")
    # 어깨 갑옷
    for s in (-1, 1):
        m.egg(x + s * w * 1.05, y + .68, z + .13 + lean, .13 if orc else .11, .085, .16, metal, 7)
    # 머리와 투구
    hy = y + 1.0
    hz = z + .2 + lean * 1.2
    m.egg(x, hy, hz, w * .78, .2, .18, skin, 9)
    for s in (-1, 1):
        m.egg(x + s * .07, hy + .02, hz + .16, .028, .026, .02, "37303a", 5)
        if orc:
            plume(m, (s * .09 + x, hy - .1, hz + .15), (s * .11 + x, hy - .05, hz + .2), (s * .12 + x, hy + .02, hz + .2), .036, .03, trim)
        if elf:
            plume(m, (x + s * .12, hy + .01, hz), (x + s * .2, hy + .05, hz - .02), (x + s * .3, hy + .15, hz - .06), .045, .045, skin)
    if tribe == "Human":
        m.egg(x, hy + .1, hz - .01, w * .86, .15, .21, metal, 9)
        plume(m, (x, hy + .2, hz - .02), (x, hy + .33, hz - .1), (x, hy + .36, hz - .3), .06, .06, HUMAN_BLUE)
    elif orc:
        m.egg(x, hy + .1, hz - .02, w * .82, .13, .2, metal, 8)
        for s in (-1, 1):
            plume(m, (x + s * .14, hy + .16, hz), (x + s * .24, hy + .3, hz - .02), (x + s * .26, hy + .46, hz - .08), .05, .05, BONE)
    else:
        m.egg(x, hy + .1, hz - .03, w * .8, .12, .19, "c9a35a", 8)
        plume(m, (x, hy + .12, hz - .15), (x, hy + .05, hz - .35), (x, hy - .25, hz - .45), .09, .05, "d8c07a")
    # 망토 (뒤로 펄럭인다)
    solid(m, [(x - w * 1.05, y + .7, z + .02 + lean), (x + w * 1.05, y + .7, z + .02 + lean), (x + w * 1.3, y + .05, z - .55), (x - w * 1.3, y + .05, z - .55)],
          [(0, 1, 2, 3)], cloth)
    solid(m, [(x - w * 1.05, y + .7, z + .0 + lean), (x - w * 1.3, y + .05, z - .57), (x + w * 1.3, y + .05, z - .57), (x + w * 1.05, y + .7, z + .0 + lean)],
          [(0, 1, 2, 3)], trim)
    # 팔: 앞으로 뻗어 무기를 쥔다
    hands = []
    for s in (-1, 1):
        sh = (x + s * w * 1.05, y + .64, z + .14 + lean)
        el = (x + s * (w * .9), y + .42, z + .45 + lean)
        hd = (x + s * .12, y + .5, z + .72 + lean)
        beam(m, sh, el, .075, cloth, .065)
        beam(m, el, hd, .065, cloth, .055)
        m.egg(hd[0], hd[1], hd[2], .06, .06, .07, skin, 6)
        hands.append(hd)
    return hands


def saddle(m, x, y, z, length, width, leather, cloth, trim):
    m.sweep([(x, y, z - length * .5, width * .7, .1), (x, y + .03, z, width, .14), (x, y + .02, z + length * .5, width * .75, .1)], leather, 10)
    # 앞뒤 안장머리
    m.egg(x, y + .16, z + length * .45, width * .45, .14, .1, leather, 7)
    m.egg(x, y + .2, z - length * .45, width * .55, .18, .1, leather, 7)
    # 안장 천 (양옆으로 늘어진다)
    for s in (-1, 1):
        solid(m, [(x + s * width * .85, y + .05, z - length * .35), (x + s * width * .85, y + .05, z + length * .35),
                  (x + s * width * 1.15, y - .55, z + length * .3), (x + s * width * 1.15, y - .55, z - length * .3)],
              [(0, 1, 2, 3)], cloth)
        solid(m, [(x + s * width * .84, y + .05, z - length * .35), (x + s * width * 1.14, y - .55, z - length * .3),
                  (x + s * width * 1.14, y - .55, z + length * .3), (x + s * width * .84, y + .05, z + length * .35)],
              [(0, 1, 2, 3)], cloth)
        beam(m, (x + s * width * 1.15, y - .55, z - length * .3), (x + s * width * 1.15, y - .55, z + length * .3), .03, trim)


def wing_membrane(m, outline, base, dark, spars=(), ridge=(.35, .05, .12), wave=.04, spar_color=None):
    """Two-sided membrane fanned from a raised ridge (like the sky fauna wings) plus raised spars."""
    for i, (x, z) in enumerate(outline):
        xx, zz = outline[(i + 1) % len(outline)]
        a = (x, wave * math.sin(x * 1.7), z)
        b = (xx, wave * math.sin(xx * 1.7), zz)
        idx = len(m.vertices)
        m.vertices.extend([ridge, a, b, (ridge[0], ridge[1] - .06, ridge[2])])
        m.faces.extend([(idx, idx + 1, idx + 2), (idx + 3, idx + 2, idx + 1)])
        m.colors.extend([base if i % 3 else dark, dark if i % 3 else base])
    for (x, z) in spars:
        beam(m, (0, .03, .05), (x, wave * math.sin(x * 1.7) + .02, z), .045, spar_color or dark, .012)


# ───────── 사람: 큰 매 ─────────

HAWK = ["8a6243", "9b7050", "7b5739"]
HAWK_PALE = "efe2c8"
HAWK_DARK = "4e3a2a"


def human_mount():
    m = Sculpt()
    rng = random.Random(11)
    # 몸: 가슴은 밝고 등은 갈색
    m.egg(0, 0, 0, .62, .52, 1.25, HAWK[0], 12)
    m.egg(0, -.18, .3, .5, .4, .85, HAWK_PALE, 10)
    for k in range(6):
        m.egg(rng.uniform(-.25, .25), -.32 - k * .015, .55 - k * .2, .12, .05, .09, "c9b394", 5)  # 가슴 무늬
    # 목과 머리
    m.sweep([(0, .12, .9, .36, .34), (0, .3, 1.25, .3, .3), (0, .42, 1.5, .27, .26)], HAWK[1], 10)
    m.egg(0, .5, 1.62, .3, .28, .32, HAWK[2], 10)
    m.egg(0, .4, 1.62, .22, .14, .26, HAWK_PALE, 8)  # 뺨
    # 굽은 부리
    m.sweep([(0, .5, 1.86, .1, .1), (0, .47, 2.02, .07, .08), (0, .38, 2.1, .035, .04), (0, .28, 2.06, .012, .012)], "e8b84a", 8)
    m.sweep([(0, .51, 1.85, .11, .05), (0, .5, 1.9, .08, .03)], "3c3a36", 6)
    for s in (-1, 1):
        m.egg(s * .17, .58, 1.78, .075, .075, .05, "f2c94c", 6)
        m.egg(s * .19, .585, 1.81, .045, .05, .02, "1f1b18", 5)
        plume(m, (s * .2, .66, 1.7), (s * .24, .7, 1.55), (s * .26, .66, 1.38), .06, .04, HAWK_DARK)  # 눈썹 깃
    # 꼬리 부채
    for k in range(7):
        a = (k - 3) * .16
        plume(m, (0, .08, -1.05), (math.sin(a) * .35, .05, -1.55), (math.sin(a) * .62, .02 - abs(k - 3) * .01, -2.15),
              .16, .035, HAWK_DARK if k % 2 else HAWK[1])
    for k in range(4):
        m.egg((k - 1.5) * .14, .03, -1.8 + abs(k - 1.5) * .05, .045, .03, .12, HAWK_PALE, 5)  # 꼬리 띠
    # 접은 다리와 발톱
    for s in (-1, 1):
        beam(m, (s * .28, -.4, -.25), (s * .3, -.62, -.5), .1, HAWK_PALE, .08)
        for t in (-1, 0, 1):
            beam(m, (s * .3, -.62, -.5), (s * .3 + t * .08, -.7, -.38), .03, "e8b84a", .02)
            beam(m, (s * .3 + t * .08, -.7, -.38), (s * .3 + t * .09, -.76, -.32), .02, "2b2521", .006)
    # 등 깃털 결
    for k in range(5):
        m.egg(rng.uniform(-.2, .2), .45, -.3 - k * .15, .2, .05, .14, HAWK[2], 6)
    # 안장과 기사 (쇠뇌)
    saddle(m, 0, .5, .05, .9, .42, "6b4a33", HUMAN_BLUE, HUMAN_GOLD)
    hands = rider(m, "Human", 0, .62, -.05, lean=.12)
    # 쇠뇌: 손 사이에서 앞으로
    hx, hy, hz = 0, hands[0][1] + .04, hands[0][2] + .05
    box(m, hx, hy, hz + .25, .09, .09, .9, WOOD)
    beam(m, (hx - .42, hy + .02, hz + .62), (hx, hy + .05, hz + .7), .035, WOOD_DARK, .03)
    beam(m, (hx + .42, hy + .02, hz + .62), (hx, hy + .05, hz + .7), .035, WOOD_DARK, .03)
    beam(m, (hx - .42, hy + .02, hz + .62), (hx + .42, hy + .02, hz + .62), .008, "e8e0cc")
    m.egg(hx, hy + .07, hz + .45, .03, .03, .2, IRON, 5)
    # 고삐
    beam(m, (0, hands[0][1], hands[0][2]), (.18, .55, 1.6), .012, "3c2a20")
    beam(m, (0, hands[1][1], hands[1][2]), (-.18, .55, 1.6), .012, "3c2a20")
    return m


def human_wing():
    m = Sculpt()
    outline = [(0, .55), (.8, .62), (1.7, .55), (2.6, .35), (3.3, .05), (3.55, -.25), (3.2, -.55), (2.6, -.7), (1.9, -.8), (1.2, -.85), (.5, -.75), (0, -.45)]
    wing_membrane(m, outline, HAWK[0], HAWK_DARK, spars=[(1.6, .5), (2.9, .2)], ridge=(.4, .06, .25), spar_color=HAWK[2])
    # 날개 끝 첫째깃 (벌어진 손가락처럼)
    for k in range(5):
        a = -.25 - k * .22
        x0 = 2.7 + k * .12
        plume(m, (x0, .02, .1 - k * .15), (x0 + .45, .0, -.1 - k * .2), (x0 + .7 + k * .03, -.03, -.25 - k * .26), .11, .025,
              HAWK_DARK if k % 2 else HAWK[2])
    # 덮깃 줄
    for k in range(6):
        m.egg(.3 + k * .4, .07, .15, .2, .035, .16, HAWK_PALE if k % 2 else HAWK[1], 6)
    return m


# ───────── 오크: 가죽 날개 박쥐 짐승 ─────────

BAT = ["5a4a46", "4c3e3b", "66544f"]
BAT_BELLY = "8a7268"
MEMBRANE = "6e3b32"
MEMBRANE_DARK = "4a2723"


def orc_mount():
    m = Sculpt()
    rng = random.Random(23)
    # 땅딸막한 몸과 털 갈기
    m.egg(0, 0, 0, .78, .62, 1.15, BAT[0], 12)
    m.egg(0, -.22, .2, .6, .45, .8, BAT_BELLY, 10)
    for k in range(9):
        a = rng.uniform(0, math.tau)
        plume(m, (math.cos(a) * .35, .35 + math.sin(a) * .1, .7), (math.cos(a) * .5, .42 + math.sin(a) * .15, .55),
              (math.cos(a) * .55, .46 + math.sin(a) * .2, .3), .1, .08, BAT[1 + k % 2])
    # 머리: 넓은 귀, 들린 코, 엄니
    m.sweep([(0, .15, .8, .5, .45), (0, .25, 1.15, .45, .4)], BAT[2], 10)
    m.egg(0, .28, 1.35, .5, .42, .42, BAT[0], 11)
    m.egg(0, .18, 1.68, .26, .2, .2, BAT_BELLY, 9)
    m.egg(0, .24, 1.83, .16, .12, .06, "2c2220", 6)  # 들린 코
    for s in (-1, 1):
        m.egg(s * .07, .25, 1.88, .03, .035, .02, "120e0d", 4)
        # 귀
        solid(m, [(s * .25, .6, 1.3), (s * .55, 1.35, 1.12), (s * .62, .62, 1.0)], [(0, 1, 2)], BAT[1])
        solid(m, [(s * .26, .6, 1.31), (s * .62, .62, 1.01), (s * .55, 1.35, 1.13)], [(0, 1, 2)], "b27a6a")
        # 붉은 눈
        m.egg(s * .2, .4, 1.68, .07, .06, .04, "e2553a", 6)
        # 엄니
        plume(m, (s * .12, .05, 1.75), (s * .15, -.08, 1.82), (s * .13, -.15, 1.92), .04, .04, BONE)
    # 짧은 꼬리 막
    solid(m, [(-.35, .0, -1.0), (.35, .0, -1.0), (0, -.05, -1.7)], [(0, 1, 2)], MEMBRANE)
    solid(m, [(-.35, -.02, -1.0), (0, -.07, -1.7), (.35, -.02, -1.0)], [(0, 1, 2)], MEMBRANE_DARK)
    # 뒷다리 발톱
    for s in (-1, 1):
        beam(m, (s * .35, -.4, -.5), (s * .4, -.7, -.75), .1, BAT[1], .07)
        for t in (-1, 1):
            beam(m, (s * .4, -.7, -.75), (s * .4 + t * .07, -.78, -.62), .03, BONE_DARK, .01)
    # 뼈 가시 안장과 오크 창잡이
    saddle(m, 0, .58, .0, 1.0, .5, "7a4a31", ORC_RED, BONE)
    for s in (-1, 1):
        plume(m, (s * .3, .72, -.48), (s * .38, 1.0, -.6), (s * .35, 1.25, -.78), .06, .06, BONE)
    skull(m, 0, .75, -.6, .35, -1)
    hands = rider(m, "Orc", 0, .7, -.1, lean=.1)
    # 창: 오른손에 높이 들고, 등에 창 다발
    hx, hy, hz = hands[1]
    beam(m, (hx - .1, hy - .4, hz - 1.0), (hx + .15, hy + .45, hz + 1.1), .045, LOG)
    m.sweep([(hx + .15, hy + .45, hz + 1.1, .09, .03), (hx + .2, hy + .55, hz + 1.38, .05, .02), (hx + .22, hy + .6, hz + 1.55, .01, .01)], IRON, 6)
    for k in range(3):
        beam(m, (-.32 + k * .06, .85, -.55), (-.5 + k * .06, 1.9, -.9), .03, LOG)
        m.egg(-.5 + k * .06, 1.95, -.92, .04, .1, .04, IRON, 5)
    return m


def orc_wing():
    m = Sculpt()
    # 손가락 뼈 사이로 막이 늘어진 박쥐 날개
    outline = [(0, .4), (.9, .62), (1.8, .72), (2.8, .6), (3.5, .2), (3.2, -.35), (2.9, -.2), (2.5, -.75), (2.1, -.5), (1.6, -.95), (1.1, -.6), (.6, -.9), (0, -.4)]
    wing_membrane(m, outline, MEMBRANE, MEMBRANE_DARK, spars=[], ridge=(.45, .07, .25), wave=.06)
    # 팔뼈와 손가락
    beam(m, (0, .05, .3), (1.8, .1, .7), .09, BAT[1], .06)
    for (x, z) in [(3.5, .2), (2.5, -.75), (1.6, -.95), (.6, -.9)]:
        beam(m, (1.8, .1, .7), (x, .05, z), .05, BAT[2], .015)
    plume(m, (1.8, .12, .7), (1.9, .25, .85), (1.85, .3, 1.0), .05, .05, BONE)  # 엄지 발톱
    return m


# ───────── 엘프: 달빛 나방 ─────────

MOTH = ["d9dcd2", "c9cec4", "e6e7df"]
MOTH_FUZZ = "f1efe4"
MOTH_WING = "9cc9b7"
MOTH_WING_DARK = "6d9f92"


def elf_mount():
    m = Sculpt()
    rng = random.Random(37)
    # 길쭉하고 보송한 몸 (마디)
    for k in range(5):
        r = .48 - abs(k - 1.5) * .06
        m.egg(0, -.02 * k, .55 - k * .45, r, r * .92, .32, MOTH[k % 3], 10)
    m.egg(0, .05, .9, .5, .48, .45, MOTH_FUZZ, 12)  # 가슴 털
    for k in range(14):
        a = rng.uniform(0, math.tau)
        plume(m, (math.cos(a) * .35, .05 + math.sin(a) * .35, .95), (math.cos(a) * .5, .05 + math.sin(a) * .48, 1.02),
              (math.cos(a) * .55, .05 + math.sin(a) * .55, 1.0), .07, .05, MOTH_FUZZ)
    # 머리와 큰 겹눈, 깃털 더듬이
    m.egg(0, .12, 1.3, .32, .3, .28, MOTH[1], 10)
    for s in (-1, 1):
        m.egg(s * .22, .2, 1.4, .14, .17, .14, "2e3f4c", 8)
        m.egg(s * .25, .26, 1.47, .04, .05, .03, "cfe9ff", 5)
        path = [(s * .1, .35, 1.4), (s * .3, .75, 1.6), (s * .55, 1.05, 1.62), (s * .7, 1.2, 1.5)]
        for i in range(len(path) - 1):
            beam(m, path[i], path[i + 1], .025, ELF_GOLD, .02)
        for i in range(7):
            t = .15 + i * .12
            p = path[min(2, int(t * 3))]
            q = path[min(3, int(t * 3) + 1)]
            u = t * 3 - int(t * 3)
            c = [p[j] + (q[j] - p[j]) * u for j in range(3)]
            for f in (-1, 1):
                beam(m, tuple(c), (c[0] + s * .12, c[1] + .02, c[2] + f * .12), .012, "f0dc9a", .004)
    # 꼬리 끝 빛 (달 수정)
    m.egg(0, -.08, -1.45, .12, .12, .14, CRYSTAL, 7)
    m.egg(0, -.08, -1.52, .06, .06, .06, CRYSTAL_CORE, 6)
    # 가는 다리
    for s in (-1, 1):
        for k in range(3):
            z = .9 - k * .3
            beam(m, (s * .25, -.3, z), (s * .48, -.55, z + .1), .03, "b8bcb2", .02)
            beam(m, (s * .48, -.55, z + .1), (s * .5, -.75, z - .05), .02, "9aa096", .01)
    # 비단 안장과 엘프 궁수
    saddle(m, 0, .45, .3, .85, .38, "c9b38a", CLOTH["Elf"], ELF_GOLD)
    hands = rider(m, "Elf", 0, .57, .2, lean=.08)
    # 활: 왼손에 세워 들고 시위는 오른손 쪽으로
    hx, hy, hz = hands[0]
    pts = [(hx - .05, hy - .75, hz + .05), (hx - .1, hy - .35, hz + .2), (hx - .08, hy, hz + .26), (hx - .1, hy + .35, hz + .2), (hx - .05, hy + .75, hz + .05)]
    for i in range(4):
        beam(m, pts[i], pts[i + 1], .03, "e6d3a0", .028)
    beam(m, pts[0], (hx + .05, hy, hz - .05), .006, "f5f1e6")
    beam(m, pts[-1], (hx + .05, hy, hz - .05), .006, "f5f1e6")
    # 등에 화살통
    m.sweep([(.22, .9, -.2, .09, .09), (.3, 1.4, -.35, .1, .1)], "6b8a5b", 8)
    for k in range(4):
        beam(m, (.24 + k * .02, 1.35, -.33), (.27 + k * .02, 1.6, -.4), .012, "e8dfc8")
    return m


def elf_wing():
    m = Sculpt()
    # 둥근 앞날개 + 뒤날개, 눈 무늬
    fore = [(0, .45), (.9, .85), (1.9, 1.0), (2.8, .85), (3.3, .45), (3.25, -.05), (2.7, -.35), (1.7, -.4), (.8, -.25), (0, -.05)]
    wing_membrane(m, fore, MOTH_WING, MOTH_WING_DARK, spars=[(2.0, .9), (3.0, .5), (2.5, -.3)], ridge=(.4, .06, .3), wave=.05, spar_color="e9edd9")
    hind = [(0, -.05), (.8, -.3), (1.7, -.45), (2.3, -.8), (2.2, -1.3), (1.6, -1.55), (.9, -1.35), (.3, -.9), (0, -.45)]
    wing_membrane(m, hind, "b8dcc9", MOTH_WING_DARK, spars=[(1.8, -1.2), (1.0, -1.4)], ridge=(.3, .02, -.35), wave=.04, spar_color="e9edd9")
    # 눈 무늬와 가장자리 금빛 점
    for (x, z, r) in [(2.1, .45, .32), (1.4, -1.0, .24)]:
        m.egg(x, .09, z, r, .02, r, "f3e4a4", 10)
        m.egg(x, .1, z, r * .6, .02, r * .6, "3d5f6e", 9)
        m.egg(x + .04, .11, z + .03, r * .2, .02, r * .2, "e8fff9", 6)
    for (x, z) in fore[1:7]:
        m.egg(x * .93, .08, z * .93, .06, .02, .06, ELF_GOLD, 5)
    return m


# ───────── 탄 ─────────

def sky_bolt():
    m = Sculpt()
    beam(m, (0, 0, -.55), (0, 0, .4), .025, WOOD)
    m.sweep([(0, 0, .4, .05, .05), (0, 0, .55, .02, .02), (0, 0, .62, .004, .004)], IRON, 6)
    for s in (-1, 1):
        solid(m, [(0, 0, -.55), (s * .09, 0, -.5), (0, 0, -.3)], [(0, 1, 2)], "e8dfc8")
        solid(m, [(0, 0, -.55), (0, s * .09, -.5), (0, 0, -.3)], [(0, 1, 2)], "c9352c")
    return m


def sky_javelin():
    m = Sculpt()
    beam(m, (0, 0, -1.0), (0, 0, .8), .045, LOG)
    m.sweep([(0, 0, .8, .1, .04), (0, 0, 1.0, .06, .025), (0, 0, 1.18, .006, .006)], IRON, 6)
    for k in range(3):
        plume(m, (0, 0, -.7 + k * .08), (.08 * (k - 1), -.1, -.8 + k * .08), (.1 * (k - 1), -.25, -.85), .03, .02, ORC_RED)
    return m


# ───────── 길가 표지 ─────────

def road_milestone():
    m = Sculpt()
    rng = random.Random(5)
    box(m, 0, .08, 0, .8, .16, .55, STONE[2])
    m.sweep([(0, .16, 0, .3, .2), (0, .9, 0, .27, .18), (0, 1.05, 0, .22, .15), (0, 1.15, 0, .08, .06)], STONE_LIGHT[0], 10)
    box(m, 0, .72, .19, .3, .1, .02, HUMAN_BLUE)  # 파란 띠
    m.egg(0, .5, .2, .08, .08, .02, HUMAN_GOLD, 6)  # 문장
    for k in range(4):
        m.egg(rng.uniform(-.4, .4), .03, rng.uniform(-.35, .35), .12, .05, .1, rng.choice(STONE), 5)
    return m


def orc_totem():
    m = Sculpt()
    rng = random.Random(8)
    for k in range(3):
        m.egg(rng.uniform(-.2, .2), .1, rng.uniform(-.2, .2), .25, .14, .22, rng.choice(["7d6a52", "6f5d47", "87735a"]), 6)
    beam(m, (0, 0, 0), (.05, 2.3, -.02), .12, LOG, .09)
    m.sweep([(.05, 2.3, -.02, .09, .09), (.06, 2.55, -.03, .03, .03)], "4f382a", 6)
    skull(m, .04, 1.95, .08, .5, 1)
    for s in (-1, 1):
        tusk(m, s * .18, .05, .5, s, r=.06)
    # 가죽 띠
    for k in range(3):
        y = 1.55 - k * .22
        solid(m, [(-.1, y, .12), (.12, y, .12), (.16 + k * .03, y - .55, .16), (-.06 + k * .03, y - .5, .15)], [(0, 1, 2, 3)], HIDE[k])
        solid(m, [(-.1, y, .11), (-.06 + k * .03, y - .5, .14), (.16 + k * .03, y - .55, .15), (.12, y, .11)], [(0, 1, 2, 3)], ORC_RED)
    return m


def border_stone(tribe):
    m = Sculpt()
    rng = random.Random({"Human": 3, "Orc": 4, "Elf": 6}[tribe])
    if tribe == "Human":
        box(m, 0, .12, 0, 1.0, .24, .7, STONE[1])
        m.sweep([(0, .24, 0, .38, .22), (0, 1.5, 0, .32, .19), (0, 1.62, 0, .2, .12)], STONE[3], 10)
        m.sweep([(0, 1.62, 0, .2, .12), (0, 1.9, 0, .12, .08)], HUMAN_BLUE, 8)
        m.egg(0, 1.98, 0, .1, .1, .1, HUMAN_GOLD, 7)
        box(m, 0, 1.05, .2, .42, .5, .03, HUMAN_BLUE)
        solid(m, [(-.21, .8, .22), (.21, .8, .22), (0, .6, .22)], [(0, 1, 2)], HUMAN_BLUE)
        m.egg(0, 1.08, .22, .09, .12, .02, HUMAN_GOLD, 6)
    elif tribe == "Orc":
        for k in range(4):
            m.egg(rng.uniform(-.1, .1), .25 + k * .42, rng.uniform(-.08, .08), .5 - k * .08, .25, .45 - k * .07, rng.choice(["6f5d47", "7d6a52", "5f4f3d"]), 7)
        for s in (-1, 1):
            tusk(m, s * .45, 0, 1.6, s, r=.12)
        skull(m, 0, 1.9, .05, .55, 1)
        beam(m, (0, 2.0, -.1), (0, 2.9, -.15), .05, LOG)
        solid(m, [(0, 2.85, -.15), (0, 2.45, -.15), (.6, 2.65, -.1)], [(0, 1, 2)], ORC_RED)
        solid(m, [(0, 2.85, -.17), (.6, 2.65, -.12), (0, 2.45, -.17)], [(0, 1, 2)], ORC_RED)
    else:
        m.sweep([(0, 0, 0, .45, .32), (.05, .9, 0, .36, .26), (.02, 1.9, .02, .22, .17), (0, 2.25, 0, .05, .05)], MARBLE[0], 10)
        for k in range(5):
            a = k * 1.3
            plume(m, (math.cos(a) * .35, .1 + k * .3, math.sin(a) * .25), (math.cos(a) * .45, .3 + k * .3, math.sin(a) * .35),
                  (math.cos(a) * .4, .5 + k * .32, math.sin(a) * .3), .1, .04, LEAF[k % 4])
        m.sweep([(0, 2.05, .26, .02, .02), (0, 2.25, .32, .14, .14), (0, 2.5, .3, .02, .02)], CRYSTAL, 7)
        m.egg(0, 2.25, .33, .06, .06, .06, CRYSTAL_CORE, 6)
    for k in range(5):
        m.egg(rng.uniform(-.6, .6), .03, rng.uniform(-.5, .5), .15, .05, .12, rng.choice(STONE), 5)
    return m


# ───────── 원정 깃발 (병사가 든다) ─────────

def war_banner(tribe):
    m = Sculpt()
    color = {"Human": HUMAN_BLUE, "Orc": ORC_RED, "Elf": "417969"}[tribe]
    trim = TRIM[tribe]
    pole = LOG if tribe == "Orc" else WOOD_DARK if tribe == "Human" else BARK
    beam(m, (0, .3, 0), (0, 3.6, 0), .045, pole)
    beam(m, (-.68, 3.45, 0), (.68, 3.45, 0), .035, pole)  # 가로대
    if tribe == "Human":
        m.egg(0, 3.68, 0, .08, .1, .08, HUMAN_GOLD, 6)
    elif tribe == "Orc":
        skull(m, 0, 3.75, 0, .35, 1)
    else:
        m.sweep([(0, 3.6, 0, .02, .02), (0, 3.78, 0, .1, .1), (0, 3.95, 0, .02, .02)], CRYSTAL, 7)
    # 깃발 천: 아래가 뾰족한 늘어진 천, 앞뒤 두 장
    rows = 6
    pts_front, pts_back = [], []
    for k in range(rows + 1):
        t = k / rows
        y = 3.42 - t * 2.1
        half = .62 * (1 - t * .45) if k < rows else .0
        wave = math.sin(t * 3.2) * .1
        pts_front.append(((-half, y, .02 + wave), (half, y, .02 + wave * .6)))
    for k in range(rows):
        (a, b), (c, d) = pts_front[k], pts_front[k + 1]
        col = color if k % 3 != 1 else trim
        solid(m, [a, b, d, c], [(0, 1, 2, 3)], col)
        solid(m, [(a[0], a[1], a[2] - .03), (c[0], c[1], c[2] - .03), (d[0], d[1], d[2] - .03), (b[0], b[1], b[2] - .03)], [(0, 1, 2, 3)], col)
    # 문양
    if tribe == "Human":
        m.egg(0, 2.65, .07, .2, .24, .02, HUMAN_GOLD, 7)
    elif tribe == "Orc":
        for s in (-1, 1):
            plume(m, (s * .05, 2.6, .06), (s * .16, 2.8, .07), (s * .14, 3.0, .07), .04, .02, BONE)
    else:
        plume(m, (0, 2.45, .06), (.1, 2.75, .07), (0, 3.05, .06), .1, .02, ELF_GOLD)
    return m


MODELS = {
    "HumanSkyMount": human_mount, "HumanSkyMountWing": human_wing,
    "OrcSkyMount": orc_mount, "OrcSkyMountWing": orc_wing,
    "ElfSkyMount": elf_mount, "ElfSkyMountWing": elf_wing,
    "SkyBolt": sky_bolt, "SkyJavelin": sky_javelin,
    "RoadMilestone": road_milestone, "OrcRoadTotem": orc_totem,
    "BorderStoneHuman": lambda: border_stone("Human"), "BorderStoneOrc": lambda: border_stone("Orc"), "BorderStoneElf": lambda: border_stone("Elf"),
    "WarBannerHuman": lambda: war_banner("Human"), "WarBannerOrc": lambda: war_banner("Orc"), "WarBannerElf": lambda: war_banner("Elf"),
}

LABELS = {
    "HumanSkyMount": "사람 매 기사", "OrcSkyMount": "오크 박쥐 짐승 창잡이", "ElfSkyMount": "엘프 달빛 나방 궁수",
    "SkyBolt": "쇠뇌 살·화살", "SkyJavelin": "오크 던지는 창", "RoadMilestone": "사람 이정표", "OrcRoadTotem": "오크 해골 말뚝",
    "BorderStoneHuman": "사람 경계석", "BorderStoneOrc": "오크 경계석", "BorderStoneElf": "엘프 경계석",
    "WarBannerHuman": "사람 원정 깃발", "WarBannerOrc": "오크 원정 깃발", "WarBannerElf": "엘프 원정 깃발",
}


def mounted(body, wing, root):
    """Body + both wings spread, for the preview."""
    m = Sculpt()
    for model, sx, off in [(body, 1, (0, 0, 0)), (wing, 1, root), (wing, -1, (-root[0], root[1], root[2]))]:
        idx = len(m.vertices)
        for x, y, z in model.vertices:
            m.vertices.append((sx * x + off[0], y + off[1], z + off[2]))
        for f in model.faces:
            m.faces.append(tuple(idx + i for i in (f if sx > 0 else f[::-1])))
        m.colors.extend(model.colors)
    return m


ROOTS = {"Human": (.45, .6, .3), "Orc": (.55, .55, .35), "Elf": (.35, .55, .25)}  # TribeSkyRiders.WingRoot 와 맞춘다


def sheet(built, folder):
    font = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 22)
    cards = []
    for t in ("Human", "Orc", "Elf"):
        cards.append((LABELS[t + "SkyMount"], mounted(built[t + "SkyMount"], built[t + "SkyMountWing"], ROOTS[t])))
    for n in ["RoadMilestone", "OrcRoadTotem", "BorderStoneHuman", "BorderStoneOrc", "BorderStoneElf",
              "WarBannerHuman", "WarBannerOrc", "WarBannerElf", "SkyBolt", "SkyJavelin"]:
        cards.append((LABELS[n], built[n]))
    cols, cell = 4, (360, 300)
    rows = math.ceil(len(cards) / cols)
    im = Image.new("RGB", (cols * cell[0], rows * (cell[1] + 36)), (244, 238, 223))
    d = ImageDraw.Draw(im)
    for i, (label, model) in enumerate(cards):
        x, y = (i % cols) * cell[0], (i // cols) * (cell[1] + 36)
        tile = render(model, cell[0] * 2, cell[1] * 2).resize(cell, Image.Resampling.LANCZOS)
        im.paste(tile, (x, y), tile)
        d.text((x + 12, y + cell[1] + 4), label, font=font, fill=(38, 60, 56))
    im.save(f"{folder}/SkyRiders.png")


if __name__ == "__main__":
    built = {n: f() for n, f in MODELS.items()}
    if len(sys.argv) > 1:
        sheet(built, sys.argv[1])
    else:
        for name, model in built.items():
            write(name, model)
