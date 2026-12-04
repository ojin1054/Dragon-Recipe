"""업그레이드 아이콘 (32x32 픽셀 아트) 만들기.

모양은 8배 크기 마스크에 그린 뒤 반 이상 덮인 칸만 남겨 32x32로 줄인다(계단이 고르게).
층마다 3단 색(어두움·중간·밝음)으로 칠하고, 빛은 왼쪽 위에서: 위·왼쪽이 비어 있는 칸은 밝게,
아래·오른쪽이 비어 있는 칸은 어둡게. 마지막에 바깥 1칸 테두리를 옆 칸 색의 어두운 판으로 두른다.

실행: python ArtSource/build_upgrade_icons.py
 → Assets/_Project/Resources/UpgradeIcons/<이름>.png (+ .meta, 처음 한 번)
 → Docs/Art/UpgradeIcons/board.png (모아 본 판)
"""
import math
import os
import uuid

import numpy as np
from PIL import Image, ImageDraw, ImageFont

N = 32
S = 8  # 마스크를 그리는 배율
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "_Project", "Resources", "UpgradeIcons")
BOARD = os.path.join(ROOT, "Docs", "Art", "UpgradeIcons")

# ───────── 색 (어두움, 중간, 밝음) ─────────
TEAL = ((28, 88, 96), (52, 156, 158), (140, 222, 200))
GREEN = ((38, 86, 48), (78, 158, 78), (168, 220, 118))
RED = ((118, 28, 34), (204, 58, 50), (255, 146, 110))
FLAME = ((176, 64, 22), (250, 140, 40), (255, 228, 120))
GOLD = ((148, 92, 20), (234, 174, 48), (255, 240, 150))
BLUE = ((30, 58, 128), (70, 128, 220), (170, 214, 255))
PURPLE = ((68, 38, 108), (138, 88, 200), (210, 170, 255))
BROWN = ((88, 52, 28), (150, 98, 54), (212, 160, 100))
GRAY = ((68, 74, 90), (130, 140, 160), (206, 212, 226))
WHITE = ((150, 158, 178), (222, 228, 240), (255, 255, 255))
PINK = ((138, 48, 70), (220, 108, 128), (255, 192, 200))
OBSID = ((24, 18, 40), (58, 48, 90), (132, 110, 184))
LEAF = ((38, 98, 40), (88, 168, 60), (180, 230, 110))
SOIL = ((68, 44, 28), (110, 74, 44), (152, 110, 70))
SKY = ((88, 138, 170), (168, 214, 236), (240, 250, 255))
ICE = ((60, 120, 170), (150, 210, 240), (235, 250, 255))


class Icon:
    def __init__(self):
        self.layers = []  # (mask, ramp, shade)

    def _new(self):
        img = Image.new("L", (N * S, N * S), 0)
        return img, ImageDraw.Draw(img)

    def _add(self, img, ramp, shade=True):
        a = np.asarray(img.resize((N, N), Image.BOX)) >= 128
        self.layers.append((a, ramp, shade))
        return self

    @staticmethod
    def _p(pts):
        return [(x * S, y * S) for x, y in pts]

    def poly(self, pts, ramp, shade=True):
        img, d = self._new()
        d.polygon(self._p(pts), fill=255)
        return self._add(img, ramp, shade)

    def ellipse(self, cx, cy, rx, ry, ramp, shade=True):
        img, d = self._new()
        d.ellipse([(cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S], fill=255)
        return self._add(img, ramp, shade)

    def circle(self, cx, cy, r, ramp, shade=True):
        return self.ellipse(cx, cy, r, r, ramp, shade)

    def ring(self, cx, cy, r, w, ramp, shade=True):
        img, d = self._new()
        d.ellipse([(cx - r) * S, (cy - r) * S, (cx + r) * S, (cy + r) * S], fill=255)
        d.ellipse([(cx - r + w) * S, (cy - r + w) * S, (cx + r - w) * S, (cy + r - w) * S], fill=0)
        return self._add(img, ramp, shade)

    def line(self, pts, w, ramp, shade=True):
        img, d = self._new()
        pp = self._p(pts)
        d.line(pp, fill=255, width=int(w * S))
        for x, y in pp:
            r = w * S / 2
            d.ellipse([x - r, y - r, x + r, y + r], fill=255)
        return self._add(img, ramp, shade)

    def taper(self, pts, w0, w1, ramp, shade=True):
        """굵기가 w0에서 w1로 가늘어지는 곡선 (점들을 이은 원)"""
        img, d = self._new()
        dense = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(2, int(math.hypot(x1 - x0, y1 - y0) * 3))
            for i in range(n):
                t = i / n
                dense.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
        dense.append(pts[-1])
        for i, (x, y) in enumerate(dense):
            r = (w0 + (w1 - w0) * i / max(1, len(dense) - 1)) / 2 * S
            d.ellipse([x * S - r, y * S - r, x * S + r, y * S + r], fill=255)
        return self._add(img, ramp, shade)

    def arc(self, cx, cy, r, a0, a1, w, ramp, shade=True):
        """각도(도, 0 = 오른쪽, 시계 방향)"""
        pts = []
        steps = max(6, int(abs(a1 - a0) / 6))
        for i in range(steps + 1):
            a = math.radians(a0 + (a1 - a0) * i / steps)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
        return self.line(pts, w, ramp, shade)

    def rect(self, x0, y0, x1, y1, ramp, shade=True):
        return self.poly([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], ramp, shade)

    def star(self, cx, cy, r0, r1, n, ramp, rot=-90, shade=True):
        pts = []
        for i in range(n * 2):
            r = r0 if i % 2 == 0 else r1
            a = math.radians(rot + 180 * i / n)
            pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
        return self.poly(pts, ramp, shade)

    def sparkle(self, cx, cy, r, ramp=GOLD):
        return self.star(cx, cy, r, r * 0.3, 4, ramp)

    def render(self):
        rgba = np.zeros((N, N, 4), np.uint8)
        filled = np.zeros((N, N), bool)
        for mask, ramp, shade in self.layers:
            dark, mid, light = (np.array(c, np.uint8) for c in ramp)
            pad = np.pad(mask, 1)
            up = ~pad[:-2, 1:-1]
            left = ~pad[1:-1, :-2]
            down = ~pad[2:, 1:-1]
            right = ~pad[1:-1, 2:]
            col = np.empty((N, N, 3), np.uint8)
            col[:] = mid
            if shade:
                col[(down | right) & mask] = dark
                col[(up | left) & mask] = light
            rgba[mask, :3] = col[mask]
            rgba[mask, 3] = 255
            filled |= mask
        # 바깥 테두리: 옆 칸(위·아래·왼쪽·오른쪽) 색을 어둡게
        out = rgba.copy()
        for y in range(N):
            for x in range(N):
                if filled[y, x]:
                    continue
                near = [(y + dy, x + dx) for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1))
                        if 0 <= y + dy < N and 0 <= x + dx < N and filled[y + dy, x + dx]]
                if not near:
                    continue
                c = np.mean([rgba[p][:3] for p in near], axis=0) * 0.32
                out[y, x, :3] = c.astype(np.uint8)
                out[y, x, 3] = 255
        return Image.fromarray(out, "RGBA")


# ───────── 공용 조각 ─────────

def wing(ic, ox=0, oy=0, sc=1.0, ramp=TEAL, bones=BROWN, flip=False):
    """박쥐 날개 (뼈 + 막). 왼쪽 아래 어깨에서 오른쪽 위로 펼친다"""
    def t(p):
        x, y = p
        if flip:
            x = 32 - x
        return (ox + (x - 16) * sc + 16, oy + (y - 16) * sc + 16)
    memb = [(4, 22), (14, 9), (28, 5), (27, 13), (24, 13), (25, 21), (20, 18), (18, 26), (14, 20), (10, 25), (7, 21)]
    ic.poly([t(p) for p in memb], ramp)
    ic.line([t((4, 22)), t((14, 9)), t((28, 5))], 1.8 * sc, bones)
    for tip in ((24, 13), (20, 18), (14, 20)):
        ic.line([t((14, 9)), t(tip)], 1.0 * sc, bones, shade=False)
    return ic


def lungs(ic, ramp=PINK):
    ic.ellipse(10.5, 19, 6.5, 9.5, ramp)
    ic.ellipse(21.5, 19, 6.5, 9.5, ramp)
    ic.line([(16, 3), (16, 12)], 3, GRAY)
    ic.line([(16, 12), (11.5, 15.5)], 2, GRAY)
    ic.line([(16, 12), (20.5, 15.5)], 2, GRAY)
    return ic


def scale_shield(ic, ramp):
    ic.poly([(16, 3), (27, 7), (27, 17), (16, 29), (5, 17), (5, 7)], ramp)
    # 겹친 비늘: 줄마다 반씩 엇갈린 작은 U자
    line = (ramp[0], ramp[0], ramp[0])
    for y, xs in ((9, (11.5, 16, 20.5)), (14, (9.5, 14, 18.5, 23)), (19, (12, 16.5, 21)), (24, (16,))):
        for x in xs:
            ic.arc(x, y, 2.4, 10, 170, 0.9, line, shade=False)
    return ic


def heart(ic, cx=16, cy=16, s=1.0, ramp=RED):
    ic.circle(cx - 5 * s, cy - 3.5 * s, 6 * s, ramp)
    ic.circle(cx + 5 * s, cy - 3.5 * s, 6 * s, ramp)
    ic.poly([(cx - 10.6 * s, cy - 1.5 * s), (cx + 10.6 * s, cy - 1.5 * s), (cx, cy + 12 * s)], ramp)
    return ic


def speed_lines(ic, ys, x0=2, x1=12, ramp=SKY):
    for i, y in enumerate(ys):
        ic.line([(x0 + i * 2, y), (x1 - i, y)], 2, ramp)
    return ic


def orb(ic, cx, cy, r, ramp=FLAME):
    ic.circle(cx, cy, r, ramp)
    ic.circle(cx - r * 0.35, cy - r * 0.35, max(1.2, r * 0.28), (ramp[2], ramp[2], (255, 255, 240)), shade=False)
    return ic


def clock(ic, cx, cy, r):
    ic.circle(cx, cy, r, WHITE)
    ic.line([(cx, cy), (cx, cy - r * 0.65)], 1.2, (GRAY[0],) * 3, shade=False)
    ic.line([(cx, cy), (cx + r * 0.5, cy)], 1.2, (GRAY[0],) * 3, shade=False)
    return ic


def flame(ic, cx, cy, s, ramp=FLAME):
    ic.poly([(cx, cy - 12 * s), (cx + 7 * s, cy), (cx + 6 * s, cy + 6 * s), (cx, cy + 9 * s),
             (cx - 6 * s, cy + 6 * s), (cx - 7 * s, cy), (cx - 2 * s, cy - 5 * s)], ramp)
    ic.poly([(cx, cy - 3 * s), (cx + 3.5 * s, cy + 3 * s), (cx, cy + 7 * s), (cx - 3.5 * s, cy + 3 * s)],
            (ramp[1], ramp[2], ramp[2]), shade=False)
    return ic


def eye(ic, iris=GOLD):
    ic.poly([(2, 16), (9, 9), (16, 7), (23, 9), (30, 16), (23, 23), (16, 25), (9, 23)], WHITE)
    ic.circle(16, 16, 7.5, iris)
    ic.ellipse(16, 16, 1.6, 6, (OBSID[0],) * 3, shade=False)
    ic.circle(13, 13, 1.4, ((255, 255, 255),) * 3, shade=False)
    return ic


def nest(ic, cx=16, cy=22, w=12):
    ic.ellipse(cx, cy, w, 5.5, BROWN)
    for dx in (-7, -2, 3, 8):
        ic.line([(cx + dx - 3, cy - 2), (cx + dx + 3, cy + 2)], 1, (BROWN[0],) * 3, shade=False)
    return ic


def egg(ic, cx, cy, ramp=WHITE):
    ic.ellipse(cx, cy, 4.5, 6, ramp)
    ic.circle(cx - 1.5, cy - 2.5, 1.2, ((255, 255, 255),) * 3, shade=False)
    return ic


def drumstick(ic):
    ic.line([(8, 25), (14, 19)], 3, WHITE)
    ic.circle(6.5, 26.5, 2.2, WHITE)
    ic.circle(8.5, 27.5, 2.0, WHITE)
    ic.ellipse(19, 13, 9, 7.5, ((120, 50, 30), (178, 92, 52), (226, 150, 96)))
    return ic


def claw(ic, y0=0):
    """용의 앞발: 초록 발등 + 안으로 굽은 흰 발톱 셋"""
    ic.ellipse(16, y0 + 7, 10, 6, GREEN)
    for sx in (-1, 1):
        ic.taper([(16 + sx * 7, y0 + 9), (16 + sx * 10.5, y0 + 15), (16 + sx * 10, y0 + 21), (16 + sx * 6.5, y0 + 25)], 4, 1.2, WHITE)
    ic.taper([(16, y0 + 11), (16, y0 + 17), (15.5, y0 + 22)], 4, 1.2, WHITE)
    return ic


def sprout(ic, cx, cy, s=1.0):
    ic.line([(cx, cy), (cx, cy - 8 * s)], 1.8, LEAF)
    ic.ellipse(cx - 4.5 * s, cy - 9 * s, 4.5 * s, 2.6 * s, LEAF)
    ic.ellipse(cx + 4.5 * s, cy - 11 * s, 4.5 * s, 2.6 * s, LEAF)
    return ic


def animal(ic, cx, cy, s=1.0, ramp=BROWN):
    """토끼 같은 작은 동물 (옆모습)"""
    ic.ellipse(cx, cy, 8 * s, 6 * s, ramp)
    ic.circle(cx + 7 * s, cy - 5 * s, 4 * s, ramp)
    ic.ellipse(cx + 6 * s, cy - 12 * s, 1.6 * s, 4 * s, ramp)
    ic.ellipse(cx + 9 * s, cy - 11.5 * s, 1.6 * s, 4 * s, ramp)
    ic.circle(cx - 8 * s, cy - 2 * s, 2.2 * s, WHITE)
    ic.circle(cx + 8.4 * s, cy - 5.6 * s, 0.9 * s, ((20, 20, 20),) * 3, shade=False)
    return ic


def arrow_up(ic, cx, top, h, ramp=LEAF):
    ic.line([(cx, top + 4), (cx, top + h)], 3, ramp)
    ic.poly([(cx, top), (cx + 5, top + 6), (cx - 5, top + 6)], ramp)
    return ic


def spiral(ic, cx, cy, r, turns, w0, w1, ramp):
    pts = []
    n = int(turns * 40)
    for i in range(n + 1):
        t = i / n
        a = math.radians(-90 + 360 * turns * t)
        rr = r * (0.25 + 0.75 * t)
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    return ic.taper(pts, w0, w1, ramp)


# ───────── 아이콘 ─────────
ICONS = {}


def icon(name):
    def deco(f):
        ICONS[name] = f
        return f
    return deco


@icon("u_membrane")
def _(ic): wing(ic, 0, 1, 1.05)


@icon("u_lungs")
def _(ic): lungs(ic)


@icon("u_lungs_plus")
def _(ic):
    lungs(ic, PINK)
    ic.sparkle(26, 6, 5)


@icon("u_gale")
def _(ic):
    wing(ic, 4, 0, 0.82)
    speed_lines(ic, (9, 15, 21), 1, 11)


@icon("u_breath")
def _(ic):
    ic.arc(14, 18, 9, -60, 230, 3, SKY)
    ic.arc(14, 18, 4.5, 60, 300, 2.4, SKY)
    ic.rect(22, 3, 25, 13, LEAF)
    ic.rect(18.5, 6.5, 28.5, 9.5, LEAF)


@icon("u_whiptail")
def _(ic):
    ic.arc(18, 17, 12, 200, 260, 1.6, SKY, shade=False)
    ic.taper([(4, 28), (10, 22), (14, 14), (20, 9), (25, 7)], 7, 2, GREEN)
    ic.poly([(23, 4), (30, 3), (28, 11)], RED)


@icon("u_scale")
def _(ic): scale_shield(ic, GRAY)


@icon("u_obsidian")
def _(ic):
    scale_shield(ic, OBSID)
    ic.sparkle(23, 9, 4, PURPLE)


@icon("u_heart")
def _(ic):
    heart(ic, 16, 15, 1.05)
    ic.sparkle(25, 6, 4)


@icon("u_cobra")
def _(ic):
    ic.poly([(15, 13), (2, 3), (4, 11), (7, 18)], TEAL)
    ic.poly([(17, 13), (30, 3), (28, 11), (25, 18)], TEAL)
    ic.ellipse(16, 18, 4.2, 10, GREEN)
    ic.circle(16, 6.5, 3.6, GREEN)
    ic.line([(8, 30), (24, 30)], 2, SKY)
    ic.line([(11, 27), (21, 27)], 1.6, SKY)


@icon("u_legs")
def _(ic):
    ic.ellipse(16, 12, 8, 7, GREEN)
    for tx, ty in ((7, 24), (16, 26), (25, 24)):
        ic.line([(16 + (tx - 16) * 0.4, 15), (tx, ty)], 4, GREEN)
        ic.poly([(tx - 2, ty), (tx + 2, ty), (tx + (tx - 16) * 0.1, ty + 5)], WHITE)


@icon("u_dash")
def _(ic):
    ic.ellipse(21, 11, 6, 5.5, GREEN)
    for tx, ty in ((14, 21), (21, 23), (28, 21)):
        ic.line([(21 + (tx - 21) * 0.4, 14), (tx, ty)], 3.4, GREEN)
        ic.poly([(tx - 1.6, ty), (tx + 1.6, ty), (tx, ty + 4)], WHITE)
    speed_lines(ic, (8, 14, 20), 1, 10)


@icon("u_crouch")
def _(ic):
    pts = [(9, 29), (23, 26), (9, 23), (23, 20), (9, 17), (23, 14)]
    ic.line(pts, 2.4, GRAY)
    arrow_up(ic, 16, 1, 11, GOLD)


@icon("u_leap")
def _(ic):
    ic.rect(2, 20, 11, 31, BROWN)
    ic.arc(18, 22, 12, 190, 330, 2.6, GOLD)
    ic.poly([(29, 12), (30, 21), (23, 16)], GOLD)


@icon("u_roll")
def _(ic):
    ic.arc(16, 16, 11, -30, 260, 3.2, BLUE)
    ic.poly([(23, 3), (29, 11), (21, 12)], BLUE)
    wing(ic, 0, 0, 0.45)


@icon("u_tornado")
def _(ic):
    for i, (y, rx) in enumerate(((5, 13), (10, 10.5), (15, 8), (20, 5.5), (25, 3.5))):
        ic.ellipse(16 + (i - 2) * 1.2, y, rx, 2.6, SKY)
    ic.line([(16, 26), (18, 30)], 2, SKY)


@icon("u_finblade")
def _(ic):
    ic.taper([(3, 28), (9, 22), (14, 18), (19, 16)], 6, 3, GREEN)
    ic.poly([(17, 13), (30, 2), (27, 17), (20, 21)], GRAY)
    ic.line([(19, 15), (28, 5)], 1, ((255, 255, 255),) * 3, shade=False)


@icon("u_spiraltip")
def _(ic):
    wing(ic, -3, 3, 0.8)
    spiral(ic, 24, 9, 7, 1.2, 1.2, 3, PURPLE)


@icon("u_hover")
def _(ic):
    for dy, a in ((0, SKY), (5, SKY)):
        ic.ellipse(8, 9 + dy, 6.5, 2.6, a)
        ic.ellipse(24, 9 + dy, 6.5, 2.6, a)
    ic.ellipse(16, 17, 4, 7, GREEN)
    ic.circle(16, 8, 3, GREEN)
    ic.line([(10, 29), (22, 29)], 1.6, GRAY)


@icon("u_feather")
def _(ic):
    ic.poly([(26, 3), (29, 6), (14, 25), (8, 25), (8, 19)], WHITE)
    ic.line([(27, 4), (6, 28)], 1.2, (GRAY[0],) * 3, shade=False)
    for i in range(3):
        ic.line([(13 + i * 4, 18 - i * 4.5), (17 + i * 4, 21 - i * 4.5)], 0.8, (GRAY[1],) * 3, shade=False)


@icon("u_windbreath")
def _(ic):
    # 끝이 말려 올라가는 바람 줄기 셋
    for i, (y, x1, r) in enumerate(((9, 22, 4), (17, 26, 4), (25, 18, 3.4))):
        ic.line([(2 + i * 2, y), (x1, y)], 2.4, SKY)
        ic.arc(x1, y - r, r, 90, -150, 2.4, SKY)


@icon("u_ring")
def _(ic):
    ic.ring(18, 16, 11, 3.4, GOLD)
    ic.line([(2, 16), (26, 16)], 2.6, SKY)
    ic.poly([(31, 16), (24, 11), (24, 21)], SKY)


@icon("u_rings2")
def _(ic):
    ic.ring(12, 16, 9, 3, GOLD)
    ic.ring(22, 16, 9, 3, GOLD)
    ic.line([(1, 16), (27, 16)], 2.4, SKY)
    ic.poly([(31, 16), (25, 11.5), (25, 20.5)], SKY)


@icon("u_wings4")
def _(ic):
    ic.poly([(15, 12), (2, 2), (4, 9), (8, 14)], TEAL)
    ic.poly([(17, 12), (30, 2), (28, 9), (24, 14)], TEAL)
    ic.poly([(15, 18), (5, 17), (6, 22), (10, 22)], TEAL)
    ic.poly([(17, 18), (27, 17), (26, 22), (22, 22)], TEAL)
    ic.ellipse(16, 17, 3.6, 10, GREEN)
    ic.circle(16, 6, 3, GREEN)


@icon("u_endure")
def _(ic):
    ic.star(22, 10, 9, 6, 8, GOLD)
    ic.circle(22, 10, 5.2, (GOLD[1], GOLD[2], GOLD[2]))
    wing(ic, -4, 4, 0.85)


@icon("u_orbclock")
def _(ic):
    orb(ic, 13, 13, 10)
    clock(ic, 24, 24, 6.5)


@icon("u_orb3")
def _(ic):
    orb(ic, 9, 22, 6.5)
    orb(ic, 23, 22, 6.5)
    orb(ic, 16, 9, 6.5)


@icon("u_burst")
def _(ic):
    ic.star(16, 16, 14, 7, 8, FLAME)
    ic.star(16, 16, 8, 4, 8, GOLD)


@icon("u_bigblast")
def _(ic):
    ic.ring(16, 17, 14.5, 2, FLAME)
    ic.star(16, 17, 11, 5.5, 10, RED)
    ic.star(16, 17, 6.5, 3.5, 6, GOLD)


@icon("u_breathlong")
def _(ic):
    ic.poly([(8, 14), (16, 9), (30, 3), (31, 16), (30, 29), (16, 23), (8, 18)], FLAME)
    ic.poly([(9, 15), (17, 12), (26, 10), (27, 16), (26, 22), (17, 20), (9, 17)], (FLAME[1], FLAME[2], (255, 250, 200)), shade=False)
    ic.poly([(1, 11), (8, 12), (10, 16), (8, 20), (1, 21)], GREEN)


@icon("u_breathcalm")
def _(ic):
    flame(ic, 16, 17, 1.1, BLUE)
    ic.ellipse(9, 26, 6, 2, SKY)
    ic.ellipse(23, 27, 6, 2, SKY)


@icon("u_slash")
def _(ic):
    for i in range(3):
        ic.taper([(6 + i * 6, 3), (14 + i * 6, 15), (20 + i * 6, 29)], 1, 4, RED)


@icon("u_brand")
def _(ic):
    ic.ring(16, 16, 13, 2.4, PURPLE)
    ic.star(16, 16, 9, 3.6, 5, PURPLE)
    ic.circle(16, 16, 2, ((255, 220, 255),) * 3, shade=False)


@icon("u_chest")
def _(ic):
    for cx in (10, 16, 22):
        ic.circle(cx, 9, 3.4, GOLD)
    ic.rect(3, 12, 29, 28, BROWN)
    ic.rect(3, 17, 29, 19.5, GOLD)
    ic.rect(14, 15, 18, 23, GOLD)


@icon("u_pen")
def _(ic):
    for x in (5, 13, 21, 27):
        ic.poly([(x - 2, 9), (x, 5), (x + 2, 9), (x + 2, 29), (x - 2, 29)], BROWN)
    ic.rect(2, 12, 30, 15, BROWN)
    ic.rect(2, 21, 30, 24, BROWN)


@icon("u_cauldron")
def _(ic):
    ic.ellipse(16, 20, 13, 10, OBSID)
    ic.ellipse(16, 12, 12, 3.4, LEAF)
    for cx, cy, r in ((11, 7, 2.4), (19, 4, 1.8), (23, 8, 1.4)):
        ic.circle(cx, cy, r, LEAF)
    ic.line([(7, 30), (9, 27)], 2, GRAY)
    ic.line([(25, 30), (23, 27)], 2, GRAY)


@icon("u_alchemy")
def _(ic):
    ic.rect(13, 2, 19, 10, GRAY)
    ic.poly([(13, 9), (19, 9), (28, 27), (4, 27)], PURPLE)
    ic.poly([(9, 19), (23, 19), (27, 26), (5, 26)], (PURPLE[1], PURPLE[2], PURPLE[2]), shade=False)
    clock(ic, 25, 25, 5.5)


@icon("u_petnest")
def _(ic):
    egg(ic, 13, 14)
    egg(ic, 20, 15, GOLD)
    nest(ic, 16, 22, 13)


@icon("u_skynest")
def _(ic):
    ic.ellipse(8, 6, 6, 3, SKY)
    ic.ellipse(13, 5, 5, 3.4, SKY)
    ic.poly([(9, 31), (11, 18), (21, 18), (24, 31)], BROWN)
    nest(ic, 16, 16, 10)
    egg(ic, 16, 11)


@icon("u_meat")
def _(ic): drumstick(ic)


@icon("u_healnest")
def _(ic):
    ic.poly([(4, 28), (8, 12), (20, 4), (28, 4), (26, 16), (18, 26)], LEAF)
    ic.line([(5, 27), (22, 9)], 1.2, (LEAF[0],) * 3, shade=False)
    heart(ic, 24, 23, 0.5)


@icon("u_garden")
def _(ic):
    ic.ellipse(16, 27, 14, 5, SOIL)
    sprout(ic, 16, 25, 1.25)


@icon("u_compost")
def _(ic):
    ic.poly([(2, 30), (10, 20), (16, 22), (22, 18), (30, 30)], GRAY)
    sprout(ic, 17, 21, 1.0)
    ic.sparkle(26, 7, 4)


@icon("u_grip")
def _(ic):
    ic.circle(16, 22, 7.5, BROWN)
    claw(ic, 1)


@icon("u_strength")
def _(ic):
    ic.rect(5, 19, 27, 31, GRAY)
    ic.line([(8, 25), (14, 23)], 1, (GRAY[0],) * 3, shade=False)
    claw(ic, -1)


@icon("u_quiet")
def _(ic):
    ic.poly([(24, 3), (28, 7), (13, 26), (6, 26), (7, 19)], PURPLE)
    ic.line([(26, 5), (5, 29)], 1.2, (OBSID[0],) * 3, shade=False)
    for i, r in enumerate((3, 6)):
        ic.arc(25, 23, r, -60, 60, 1.4, (GRAY[1],) * 3, shade=False)


@icon("u_mist")
def _(ic):
    ic.ellipse(11, 12, 8, 5, WHITE)
    ic.ellipse(20, 10, 9, 6, WHITE)
    ic.ellipse(16, 20, 13, 5, GRAY)
    ic.ellipse(10, 27, 8, 3, GRAY)
    ic.ellipse(23, 27, 7, 3, GRAY)


@icon("u_thunderwing")
def _(ic):
    wing(ic, -2, 2, 0.95)
    ic.poly([(22, 1), (15, 15), (20, 15), (14, 31), (28, 12), (22, 12), (27, 1)], GOLD)


@icon("u_gust")
def _(ic):
    for i, r in enumerate((13, 9, 5)):
        ic.arc(16, 16, r, 200 + i * 30, 330 + i * 30, 2.2, SKY)
    animal(ic, 15, 24, 0.6)


@icon("u_shadow")
def _(ic):
    ic.poly([(16, 9), (2, 2), (6, 12), (12, 15), (20, 15), (26, 12), (30, 2)], OBSID)
    ic.ellipse(16, 11, 3.4, 6, OBSID)
    ic.star(16, 24, 7, 2.6, 6, ICE)


@icon("u_roar")
def _(ic):
    # 입을 크게 벌린 용 머리 (옆모습) + 퍼지는 소리
    ic.poly([(1, 7), (7, 4), (15, 9), (16, 12), (7, 13), (1, 13)], GREEN)
    ic.poly([(1, 18), (7, 18), (15, 22), (12, 25), (1, 24)], GREEN)
    ic.poly([(1, 13), (8, 13), (14, 19), (8, 18), (1, 18)], RED, shade=False)
    ic.circle(6, 8, 1.2, GOLD, shade=False)
    for r in (7, 11.5, 16):
        ic.arc(12, 16, r, -42, 42, 2.2, RED)


@icon("u_eye")
def _(ic): eye(ic)


@icon("u_eyegold")
def _(ic):
    eye(ic, GOLD)
    ic.sparkle(26, 5, 5)


@icon("u_eyewatch")
def _(ic):
    eye(ic, RED)
    ic.line([(22, 30), (30, 22)], 2, GRAY)
    ic.line([(21, 25), (27, 31)], 1.6, BROWN)


@icon("u_herd")
def _(ic):
    for cx, cy in ((7, 25), (16, 16), (25, 7)):
        ic.ellipse(cx - 2.2, cy, 1.8, 3.2, BROWN)
        ic.ellipse(cx + 2.2, cy, 1.8, 3.2, BROWN)
    sprout(ic, 26, 30, 0.6)


@icon("u_goldprey")
def _(ic):
    animal(ic, 14, 21, 0.9, GOLD)
    ic.sparkle(26, 6, 5)


@icon("u_bigprey")
def _(ic):
    animal(ic, 13, 21, 1.1)
    arrow_up(ic, 27, 2, 12)


@icon("u_offering")
def _(ic):
    flame(ic, 16, 9, 0.55)
    ic.rect(5, 16, 27, 21, GRAY)
    ic.rect(8, 21, 24, 30, GRAY)


def write_meta(path):
    meta = path + ".meta"
    if os.path.exists(meta):
        return
    with open(meta, "w", newline="\n") as f:
        f.write(META.replace("@GUID@", uuid.uuid4().hex))


META = """fileFormatVersion: 2
guid: @GUID@
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 0
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {x: 0.5, y: 0.5}
  spritePixelsToUnits: 32
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(BOARD, exist_ok=True)
    images = {}
    for name, draw in ICONS.items():
        ic = Icon()
        draw(ic)
        img = ic.render()
        path = os.path.join(OUT, name + ".png")
        img.save(path)
        write_meta(path)
        images[name] = img

    # 모아 본 판: 4배, 이름 밑에
    cols = 10
    cell = 32 * 4 + 16
    rows = (len(images) + cols - 1) // cols
    board = Image.new("RGBA", (cols * cell, rows * (cell + 18)), (34, 38, 52, 255))
    d = ImageDraw.Draw(board)
    try:
        font = ImageFont.truetype("arial.ttf", 13)
    except OSError:
        font = ImageFont.load_default()
    for i, (name, img) in enumerate(images.items()):
        x, y = (i % cols) * cell, (i // cols) * (cell + 18)
        d.rectangle([x + 4, y + 4, x + cell - 4, y + cell - 4], fill=(52, 58, 76, 255))
        board.alpha_composite(img.resize((128, 128), Image.NEAREST), (x + 8, y + 8))
        d.text((x + 8, y + cell), name, fill=(220, 226, 240, 255), font=font)
    board.save(os.path.join(BOARD, "board.png"))
    print(len(images), "icons")


if __name__ == "__main__":
    main()
