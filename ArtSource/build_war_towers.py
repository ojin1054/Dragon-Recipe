"""War towers that guard each tribe's lanes and villages: a base that stays put and a head that turns to aim.

Each tribe gets `<Tribe>Tower` (base, origin on the ground) and `<Tribe>TowerHead` (pivot at the turntable,
bolt pointing +z). The head sits on the base at HEAD_Y[tribe]. Pass a directory to render previews only.
"""
import math
import random
import sys

from PIL import Image

from build_fauna import Sculpt, render
from build_landscape import strata
from build_settlements import beam
from build_sky_villages import write

HEAD_Y = {"Human": 8.4, "Orc": 8.0, "Elf": 9.2}

STONE = ["8f9493", "9ea2a0", "838a8b", "a9aba6"]
STONE_LIGHT = ["b9b8ae", "c3c1b5"]
MORTAR = ["6f7676"]
WOOD = "7a5338"
WOOD_DARK = "5c3e2b"
IRON = "4b5157"
HUMAN_BLUE = "355d78"
HUMAN_GOLD = "e9c381"

LOG = "6a4a35"
LOG_DARK = "4f382a"
HIDE = ["a46742", "b27650", "93603e"]
BONE = "e6d7b0"
BONE_DARK = "c9b88f"
ORC_RED = "884d39"

BARK = "c9cfc9"
BARK_DARK = "9fa9a4"
LEAF = ["77956c", "5f8a68", "8fb07a"]
ELF_GOLD = "e4c57d"
CRYSTAL = "a9f0e4"
CRYSTAL_CORE = "e8fff9"


def merge(*models):
    m = Sculpt()
    for part, (dx, dy, dz) in models:
        start = len(m.vertices)
        m.vertices.extend((x + dx, y + dy, z + dz) for x, y, z in part.vertices)
        m.faces.extend(tuple(v + start for v in f) for f in part.faces)
        m.colors.extend(part.colors)
    return m


# ───────── 사람: 돌 쇠뇌탑 ─────────

def human_tower():
    m = Sculpt()
    rng = random.Random(11)
    # 비탈진 돌 기단과 둥근 탑 몸통 (위로 갈수록 조금 가늘다)
    strata(m, rng, (0, 0, 0), (3.0, 1.2, 3.0), [(0, 1.08, STONE), (.6, 1.0, STONE), (1, .9, STONE_LIGHT)], 14)
    strata(m, rng, (0, 1.1, 0), (2.35, 6.2, 2.35),
           [(0, 1.0, STONE), (.3, .97, STONE), (.31, .99, MORTAR), (.33, .97, STONE), (.62, .93, STONE),
            (.63, .95, MORTAR), (.65, .93, STONE), (1, .9, STONE)], 14)
    # 위가 넓어지는 돌출부(까치발)와 쇠뇌를 올린 단
    strata(m, rng, (0, 7.1, 0), (2.25, .7, 2.25), [(0, .95, STONE), (1, 1.25, STONE_LIGHT)], 14)
    strata(m, rng, (0, 7.75, 0), (2.85, .55, 2.85), [(0, 1.0, STONE_LIGHT), (1, 1.0, STONE_LIGHT)], 14)
    # 톱니 성가퀴
    for i in range(10):
        a = i / 10 * math.tau
        x, z = math.cos(a) * 2.55, math.sin(a) * 2.55
        strata(m, rng, (x, 8.25, z), (.42, .85, .42), [(0, 1.0, STONE_LIGHT), (1, .82, STONE_LIGHT)], 6)
    # 화살 구멍과 나무 문
    for a in (0, 120, 240):
        r = math.radians(a)
        x, z = math.cos(r) * 2.22, math.sin(r) * 2.22
        m.sweep([(x * .98, 4.2, z * .98, .09, .45), (x * 1.04, 4.2, z * 1.04, .09, .45)], "2f3436", 6)
    m.sweep([(0, 1.1, 2.3, .62, .1), (0, 2.4, 2.3, .62, .1), (0, 2.75, 2.3, .38, .1)], WOOD_DARK, 8)
    # 사람 깃발 둘: 성가퀴에서 늘어뜨린 푸른 천, 금빛 테
    for s in (-1, 1):
        x = s * 1.25
        m.sweep([(x, 7.55, 2.2, .42, .03), (x, 6.2, 2.12, .42, .03), (x, 5.25, 2.08, .38, .03), (x, 4.95, 2.08, .05, .03)], HUMAN_BLUE, 6)
        m.sweep([(x - .42, 7.4, 2.26, .03, .03), (x + .42, 7.4, 2.26, .03, .03)], HUMAN_GOLD, 5)
        m.egg(x, 6.5, 2.17, .16, .2, .02, HUMAN_GOLD, 7)
    return m


def human_head():
    m = Sculpt()
    # 돌림판
    m.sweep([(0, 0, 0, 1.1, 1.1), (0, .22, 0, 1.1, 1.1), (0, .3, 0, .9, .9)], WOOD_DARK, 12)
    # 받침 다리와 몸체
    for s in (-1, 1):
        beam(m, (s * .55, .25, -.3), (s * .2, 1.15, .1), .1, WOOD)
    m.sweep([(0, 1.15, -1.3, .2, .16), (0, 1.2, 0, .24, .18), (0, 1.22, 1.5, .18, .14)], WOOD, 8)
    # 활 팔: 쇠를 덧댄 두 갈래 활대
    for s in (-1, 1):
        path = []
        for k in range(6):
            t = k / 5
            path.append((s * (.2 + t * 1.6), 1.25 + .05 * t, 1.25 - .55 * t * t, .1 - .05 * t, .12 - .06 * t))
        m.sweep(path, WOOD_DARK, 7)
        m.egg(s * 1.8, 1.3, .7, .08, .08, .08, IRON, 6)
        # 시위
        m.sweep([(s * 1.78, 1.3, .7, .02, .02), (0, 1.27, -.55, .02, .02)], "e6dcc4", 4)
    # 커다란 쇠 촉 화살
    m.sweep([(0, 1.36, -.6, .05, .05), (0, 1.36, 1.9, .05, .05)], "8a6a48", 6)
    m.sweep([(0, 1.36, 1.9, .14, .14), (0, 1.36, 2.35, .01, .01)], IRON, 6)
    for s in (-1, 1):
        m.sweep([(s * .02, 1.36, -.5, .01, .13), (s * .02, 1.36, -.15, .01, .02)], "d9c49a", 4)
    # 감는 바퀴
    for s in (-1, 1):
        m.sweep([(s * .3, 1.0, -1.15, .26, .26), (s * .38, 1.0, -1.15, .26, .26)], IRON, 10)
    return m


# ───────── 오크: 뼈 창 던지개 탑 ─────────

def orc_tower():
    m = Sculpt()
    rng = random.Random(23)
    # 흙 둔덕
    strata(m, rng, (0, 0, 0), (3.2, .7, 3.2), [(0, 1.05, ["6e5a44", "7a6249"]), (1, .85, ["7f6a4c"])], 12)
    # 네 기둥 통나무가 안으로 기운다
    legs = []
    for i in range(4):
        a = math.radians(45 + i * 90)
        bx, bz = math.cos(a) * 2.6, math.sin(a) * 2.6
        tx, tz = math.cos(a) * 1.55, math.sin(a) * 1.55
        beam(m, (bx, .2, bz), (tx, 7.7, tz), .24, LOG, .18)
        legs.append(((bx, bz), (tx, tz)))
    # 엇갈린 버팀목 두 층
    for y0, y1, f0, f1 in [(1.4, 4.0, 0, 1), (4.2, 6.6, .45, 1)]:
        for i in range(4):
            (b0, t0), (b1, t1) = legs[i], legs[(i + 1) % 4]
            def at(leg, y):
                (bx, bz), (tx, tz) = leg
                k = (y - .2) / 7.5
                return (bx + (tx - bx) * k, y, bz + (tz - bz) * k)
            beam(m, at(legs[i], y0), at(legs[(i + 1) % 4], y1), .1, LOG_DARK)
    # 가죽을 두른 망루 바구니
    strata(m, rng, (0, 6.9, 0), (2.25, 1.15, 2.25),
           [(0, .88, HIDE), (.45, 1.0, HIDE), (.5, 1.02, [ORC_RED]), (.6, 1.0, HIDE), (1, 1.04, HIDE)], 10)
    m.sweep([(0, 7.95, 0, 2.05, 2.05), (0, 8.0, 0, 2.05, 2.05)], LOG_DARK, 12)
    # 뾰족 말뚝 가시와 상아
    for i in range(12):
        a = i / 12 * math.tau
        x, z = math.cos(a) * 2.35, math.sin(a) * 2.35
        m.sweep([(x, 7.6, z, .11, .11), (x * 1.04, 8.55, z * 1.04, .08, .08), (x * 1.06, 9.0, z * 1.06, .01, .01)], LOG if i % 2 else LOG_DARK, 6)
    for s in (-1, 1):
        x = s * 1.0
        m.sweep([(x, 7.2, 2.25, .12, .12), (x * 1.25, 6.75, 2.75, .09, .09), (x * 1.45, 6.9, 3.1, .02, .02)], BONE, 7)
    # 문 위 해골
    m.egg(0, 7.25, 2.33, .42, .38, .3, BONE, 8)
    for s in (-1, 1):
        m.egg(s * .15, 7.32, 2.6, .09, .08, .05, "2d2521", 6)
        m.sweep([(s * .32, 7.42, 2.3, .07, .07), (s * .62, 7.75, 2.38, .05, .05), (s * .66, 8.05, 2.55, .01, .01)], BONE_DARK, 6)
    m.egg(0, 7.04, 2.58, .22, .1, .08, BONE_DARK, 6)
    # 줄로 매단 해골 두 개
    for s in (-1, 1):
        x, z = s * 1.6, 1.4
        m.sweep([(x, 6.0, z, .02, .02), (x, 5.2, z, .02, .02)], "8b7355", 4)
        m.egg(x, 4.95, z, .24, .24, .2, BONE, 7)
    return m


def orc_head():
    m = Sculpt()
    m.sweep([(0, 0, 0, 1.0, 1.0), (0, .25, 0, 1.0, 1.0), (0, .32, 0, .8, .8)], LOG_DARK, 10)
    # 받침 통나무
    for s in (-1, 1):
        beam(m, (s * .5, .25, -.4), (s * .18, 1.1, .1), .12, LOG)
    m.sweep([(0, 1.1, -1.2, .2, .18), (0, 1.15, 1.3, .17, .15)], LOG, 8)
    # 엄니 활 팔: 크게 휜 뼈 두 개
    for s in (-1, 1):
        path = []
        for k in range(7):
            t = k / 6
            path.append((s * (.18 + t * 1.5), 1.2 + .25 * math.sin(t * 2.2), 1.15 - .8 * t * t, .13 - .09 * t, .13 - .09 * t))
        m.sweep(path, BONE, 7)
        m.sweep([(s * 1.66, 1.25, .38, .02, .02), (0, 1.22, -.6, .02, .02)], "8b7355", 4)
    # 굵은 돌촉 창
    m.sweep([(0, 1.32, -.75, .07, .07), (0, 1.32, 1.75, .07, .07)], "6b4b33", 6)
    m.sweep([(0, 1.32, 1.7, .2, .09), (0, 1.32, 2.0, .16, .07), (0, 1.32, 2.45, .01, .01)], "5a5f63", 6)
    # 뒤에 매단 해골 균형추
    m.egg(0, .95, -1.35, .32, .3, .27, BONE, 8)
    for s in (-1, 1):
        m.egg(s * .12, 1.0, -1.6, .07, .07, .04, "2d2521", 6)
    # 붉은 술
    for s in (-1, 1):
        m.sweep([(s * .9, 1.32, .75, .03, .03), (s * .95, .95, .78, .1, .04), (s * .97, .7, .8, .01, .01)], ORC_RED, 5)
    return m


# ───────── 엘프: 빛의 첨탑 ─────────

def elf_tower():
    m = Sculpt()
    rng = random.Random(37)
    # 이끼 낀 뿌리 둔덕
    strata(m, rng, (0, 0, 0), (2.6, .45, 2.6), [(0, 1.05, ["6b7f5a", "758b55"]), (1, .8, LEAF)], 12)
    # 세 갈래 은빛 줄기가 서로 감아 오른다
    for k in range(3):
        path = []
        for i in range(12):
            t = i / 11
            a = k * math.tau / 3 + t * 2.4
            r = 1.35 * (1 - t) + .45 * t + .25 * math.sin(t * math.pi)
            path.append((math.cos(a) * r, t * 8.6, math.sin(a) * r, .42 - .22 * t, .42 - .22 * t))
        m.sweep(path, BARK if k else BARK_DARK, 8)
        # 뿌리
        a = k * math.tau / 3 + .4
        m.sweep([(math.cos(a) * 1.2, .5, math.sin(a) * 1.2, .3, .25), (math.cos(a) * 2.3, .15, math.sin(a) * 2.3, .16, .12),
                 (math.cos(a) * 2.9, .0, math.sin(a) * 2.9, .02, .02)], BARK_DARK, 7)
    # 가운데 빛줄기 (줄기 사이로 보이는 수정 심)
    m.sweep([(0, .8, 0, .16, .16), (0, 6.0, 0, .12, .12), (0, 8.6, 0, .2, .2)], CRYSTAL, 8)
    # 꼭대기 받침: 줄기 끝이 꽃받침처럼 벌어진다
    for k in range(6):
        a = k * math.tau / 6
        m.sweep([(math.cos(a) * .55, 8.4, math.sin(a) * .55, .18, .12), (math.cos(a) * 1.3, 8.95, math.sin(a) * 1.3, .12, .08),
                 (math.cos(a) * 1.6, 9.45, math.sin(a) * 1.6, .02, .02)], BARK, 7)
    m.sweep([(0, 8.6, 0, 1.0, 1.0), (0, 8.85, 0, 1.15, 1.15), (0, 9.0, 0, .9, .9)], ELF_GOLD, 12)
    # 줄기를 따라 난 잎 다발
    for i in range(9):
        t = .25 + i * .07
        a = i * 2.1
        x, z = math.cos(a) * (1.1 - t * .6), math.sin(a) * (1.1 - t * .6)
        y = t * 8.6
        c = rng.choice(LEAF)
        m.sweep([(x, y, z, .05, .03), (x * 1.6, y + .35, z * 1.6, .32, .05), (x * 2.1, y + .5, z * 2.1, .01, .01)], c, 6)
    # 줄기를 묶은 금빛 매듭
    for k in range(3):
        for t in (.36, .7):
            a = k * math.tau / 3 + t * 2.4
            r = 1.35 * (1 - t) + .45 * t + .25 * math.sin(t * math.pi)
            m.egg(math.cos(a) * r, t * 8.6, math.sin(a) * r, .36 - .18 * t, .12, .36 - .18 * t, ELF_GOLD, 8)
    return m


def elf_head():
    m = Sculpt()
    # 떠 있는 수정: 길쭉한 팔면 결정, 앞(+z)으로 기울어 겨눈다
    m.sweep([(0, .55, -.55, .02, .02), (0, .9, -.15, .42, .42), (0, 1.25, .45, .48, .48), (0, 1.55, 1.15, .3, .3), (0, 1.7, 1.7, .02, .02)], CRYSTAL, 6)
    m.sweep([(0, .95, -.1, .02, .02), (0, 1.25, .45, .22, .22), (0, 1.5, 1.05, .02, .02)], CRYSTAL_CORE, 6)
    # 수정을 감싼 잎 날개 고리
    for k in range(5):
        a = k * math.tau / 5
        cx, cy = math.cos(a), math.sin(a)
        m.sweep([(cx * .55, 1.2 + cy * .55, .35, .04, .04), (cx * .95, 1.2 + cy * .95, .55, .2, .05), (cx * 1.25, 1.2 + cy * 1.25, .85, .01, .01)],
                LEAF[k % 3], 6)
    m.sweep([(0, 1.2, .15, .62, .62), (0, 1.2, .25, .62, .62)], ELF_GOLD, 14)
    return m


def scaled(make, k):
    """Heads read small from the air: blow them up around their pivot"""
    def build():
        m = make()
        m.vertices = [(x * k, y * k, z * k) for x, y, z in m.vertices]
        return m
    return build


MODELS = {
    "HumanTower": human_tower, "HumanTowerHead": scaled(human_head, 1.35),
    "OrcTower": orc_tower, "OrcTowerHead": scaled(orc_head, 1.3),
    "ElfTower": elf_tower, "ElfTowerHead": scaled(elf_head, 1.55),
}


if __name__ == "__main__":
    built = {name: make() for name, make in MODELS.items()}
    if len(sys.argv) > 1:  # preview only: each tower with its head on top
        sheet = Image.new("RGBA", (1140, 520), (244, 238, 223, 255))
        for i, tribe in enumerate(("Human", "Orc", "Elf")):
            whole = merge((built[tribe + "Tower"], (0, 0, 0)), (built[tribe + "TowerHead"], (0, HEAD_Y[tribe], 0)))
            tile = render(whole, 360, 500)
            sheet.paste(tile, (10 + i * 375, 10), tile)
        sheet.save(f"{sys.argv[1]}/WarTowers.png")
    else:
        for name, model in built.items():
            write(name, model)
