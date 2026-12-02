"""종족 호감도 칸에 쓰는 2D 얼굴 (사람·오크·엘프).

크게(1024) 그린 뒤 256으로 줄여 윤곽이 매끄럽다. 빛은 왼쪽 위에서 온다.
부위마다 진한 테두리를 두르고(스티커처럼), 그림자·하이라이트는 부위 안에만 칠한다.

    python ArtSource/draw_tribe_portraits.py            # Resources/Portraits/{Human,Orc,Elf}.png
    python ArtSource/draw_tribe_portraits.py --preview  # 비교판만 (scratch 폴더 대신 인자로 경로)
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets/_Project/Resources/Portraits"
S = 1024
FINAL = 256
INK = (46, 30, 28)
LINE = 14  # 테두리 두께 (1024 기준)


def hexc(h, a=255):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


# ---------- 모양 ----------

def bezier(points, n=40):
    """[p0, c1, c2, p1, c1, c2, p2, ...] 이어진 3차 곡선을 점 목록으로"""
    out = []
    full = (len(points) - 1) // 3 * 3
    for k in range(0, full, 3):
        p0, c1, c2, p1 = (np.array(p, float) for p in points[k:k + 4])
        for t in np.linspace(0, 1, n, endpoint=False):
            u = 1 - t
            out.append(tuple(u ** 3 * p0 + 3 * u * u * t * c1 + 3 * u * t * t * c2 + t ** 3 * p1))
    out.extend(tuple(p) for p in points[full:])  # 남는 점은 직선으로 잇는다
    return out


def mirror(path, cx=512):
    """왼쪽 절반 윤곽을 좌우로 이어 붙인다 (위→아래로 그린 왼쪽 반)"""
    right = [(2 * cx - x, y) for x, y in reversed(path)]
    return path + right


def mask_of(kind, data):
    m = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(m)
    if kind == "poly":
        d.polygon(data, fill=255)
    elif kind == "ellipse":
        d.ellipse(data, fill=255)
    elif kind == "line":
        pts, w = data
        d.line(pts, fill=255, width=w, joint="curve")
        r = w / 2
        for x, y in (pts[0], pts[-1]):
            d.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return m


def poly(pts):
    return mask_of("poly", pts)


def ell(cx, cy, rx, ry):
    return mask_of("ellipse", (cx - rx, cy - ry, cx + rx, cy + ry))


def stroke(pts, w):
    return mask_of("line", (pts, w))


def union(*ms):
    a = np.maximum.reduce([np.asarray(m) for m in ms])
    return Image.fromarray(a)


def inter(a, b):
    return Image.fromarray((np.asarray(a).astype(np.uint16) * np.asarray(b) // 255).astype(np.uint8))


def minus(a, b):
    return Image.fromarray((np.asarray(a).astype(np.int16) - np.asarray(b)).clip(0, 255).astype(np.uint8))


def grow(m, r):
    """r 픽셀만큼 둥글게 부풀린다 (흐림 + 문턱)"""
    if r <= 0:
        return m
    b = np.asarray(m.filter(ImageFilter.GaussianBlur(r * 0.55))).astype(float)
    return Image.fromarray(np.clip((b - 18) * 6, 0, 255).astype(np.uint8))


def soft(m, r):
    return m.filter(ImageFilter.GaussianBlur(r))


def shift(m, dx, dy):
    out = Image.new("L", (S, S), 0)
    out.paste(m, (int(dx), int(dy)))
    return out


class Canvas:
    def __init__(self):
        self.img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

    def paint(self, m, color, alpha=1.0):
        c = Image.new("RGBA", (S, S), color)
        if alpha < 1 or len(color) == 4 and color[3] < 255:
            a = alpha * (color[3] / 255 if len(color) == 4 else 1)
            m = m.point(lambda v: int(v * a))
        self.img.paste(c, (0, 0), m)

    def part(self, m, color, line=LINE, ink=INK):
        """테두리 두른 부위 하나"""
        if line:
            self.paint(grow(m, line), ink)
        self.paint(m, color)

    def shade(self, base, m, color, alpha=1.0):
        """base 안에만 칠한다"""
        self.paint(inter(base, m), color, alpha)

    def line(self, pts, w, color=INK):
        self.paint(stroke(pts, w), color)


def light_cut(base, dx, dy, blur=0):
    """빛 반대쪽 그림자: 부위를 빛 쪽으로 밀어 겹치지 않는 곳"""
    m = minus(base, shift(base, dx, dy))
    return soft(m, blur) if blur else m


# ---------- 공통 부위 ----------

def eye(c, x, y, rx, ry, iris, look=(6, 2), lid=None, lash=False):
    white = ell(x, y, rx, ry)
    c.part(white, (250, 246, 238), line=8)
    c.shade(white, ell(x + look[0], y + look[1], rx * 0.62, ry * 0.82), iris)
    c.shade(white, ell(x + look[0] + 2, y + look[1] + 3, rx * 0.34, ry * 0.46), INK)
    c.paint(ell(x + look[0] - rx * 0.22, y + look[1] - ry * 0.3, rx * 0.17, ry * 0.17), (255, 255, 255))
    if lid:
        c.shade(white, ell(x, y - ry * 1.35, rx * 1.4, ry * 1.0), lid)
        c.line(bezier([(x - rx - 4, y - ry * 0.3), (x - rx * 0.5, y - ry * 0.95), (x + rx * 0.5, y - ry * 0.95), (x + rx + 4, y - ry * 0.3)]), 9)
    if lash:
        side = 1 if x > 512 else -1
        tip = (x + side * (rx + 22), y - ry * 0.75)
        c.line([(x + side * (rx - 4), y - ry * 0.45), tip], 9)


def blush(c, base, x, y, r, color=(236, 120, 110)):
    c.shade(base, soft(ell(x, y, r, r * 0.62), r * 0.35), color, 0.45)


# ---------- 사람: 밀짚모자 쓴 마을 농부 ----------

def human():
    c = Canvas()
    skin, skin_d, skin_l = hexc("eab48a"), hexc("cf8f68"), hexc("f6cfa8")
    hair, hair_d = hexc("6e4428"), hexc("4e2f1d")
    straw, straw_d, straw_l = hexc("ebc76c"), hexc("c99c45"), hexc("f7e19c")
    band = hexc("b9472f")
    shirt, shirt_d = hexc("3f74a6"), hexc("2d5680")
    scarf, scarf_d = hexc("e0603e"), hexc("b4452c")

    # 어깨 (작업복)
    body = poly(bezier([(180, 1024), (190, 900), (300, 842), (440, 830), (500, 826), (524, 826), (584, 830),
                        (724, 842), (834, 900), (844, 1024)]))
    c.part(body, shirt)
    c.shade(body, light_cut(body, -70, -40, 10), shirt_d)
    # 멜빵
    for sx in (-1, 1):
        strap = poly([(512 + sx * 150, 845), (512 + sx * 205, 842), (512 + sx * 178, 1024), (512 + sx * 120, 1024)])
        c.shade(body, strap, hexc("8a5a35"))
        c.shade(body, ell(512 + sx * 160, 930, 16, 16), straw_l)
    # 목
    neck = poly([(438, 700), (586, 700), (592, 880), (432, 880)])
    c.part(neck, skin_d)
    # 목에 두른 수건
    sc = poly(bezier([(402, 836), (450, 900), (574, 900), (622, 836)]) + bezier([(630, 870), (580, 950), (444, 950), (394, 870)]))
    c.part(sc, scarf)
    c.shade(sc, light_cut(sc, -30, -26, 4), scarf_d)
    knot = poly(bezier([(560, 890), (620, 900), (660, 960), (640, 1010)]) + bezier([(600, 1010), (600, 960), (566, 930), (540, 920)]))
    c.part(knot, scarf)
    c.shade(knot, light_cut(knot, -20, -20, 3), scarf_d)

    # 귀
    for sx in (-1, 1):
        ear = ell(512 + sx * 212, 600, 44, 60)
        c.part(ear, skin)
        c.shade(ear, ell(512 + sx * 218, 604, 20, 32), skin_d)
    # 머리 (둥근 달걀형)
    head = poly(mirror(bezier([(512, 360), (390, 360), (300, 440), (300, 580), (300, 720), (400, 812), (512, 812)])))
    c.part(head, skin)
    c.shade(head, light_cut(head, -60, -46, 14), skin_d)
    c.shade(head, soft(ell(420, 520, 70, 50), 30), skin_l, 0.8)

    # 머리카락 (모자 아래 삐져나온 앞머리와 구레나룻)
    fringe = poly(bezier([(318, 520), (330, 470), (380, 440), (440, 446), (430, 480), (450, 500), (470, 506),
                          (480, 470), (520, 460), (560, 470), (570, 500), (600, 512), (628, 486), (650, 470),
                          (700, 470), (712, 540)]) + [(712, 440), (318, 440)])
    for sx in (-1, 1):
        side = poly([(512 + sx * 196, 470), (512 + sx * 214, 470), (512 + sx * 206, 590), (512 + sx * 186, 560)])
        fringe = union(fringe, side)
    c.part(fringe, hair)
    c.shade(fringe, light_cut(fringe, -20, -24, 3), hair_d)

    # 얼굴
    eye(c, 432, 612, 34, 40, hexc("5a3b22"), look=(5, 3))
    eye(c, 592, 612, 34, 40, hexc("5a3b22"), look=(5, 3))
    for sx in (-1, 1):
        c.line(bezier([(512 + sx * 52, 552), (512 + sx * 70, 536), (512 + sx * 100, 532), (512 + sx * 124, 546)]), 15, hair_d)
    c.line(bezier([(520, 640), (548, 680), (546, 700), (514, 702)]), 10, skin_d[:3] + (255,))
    c.line(bezier([(452, 740), (486, 774), (540, 774), (576, 738)]), 11)
    blush(c, head, 382, 700, 46)
    blush(c, head, 642, 700, 46)
    for x, y in ((370, 676), (390, 694), (360, 700), (650, 672), (668, 690)):
        c.shade(head, ell(x, y, 5, 5), skin_d)  # 주근깨

    # 밀짚모자
    brim = poly(bezier([(140, 452), (150, 400), (330, 360), (512, 360), (694, 360), (874, 400), (884, 452),
                        (874, 500), (694, 492), (512, 492), (330, 492), (150, 500), (140, 452)]))
    c.part(brim, straw)
    c.shade(brim, light_cut(brim, 0, -40, 6), straw_d)
    crown = poly(bezier([(330, 430), (320, 300), (400, 200), (512, 196), (624, 200), (704, 300), (694, 430)]) +
                 bezier([(694, 430), (620, 460), (404, 460), (330, 430)]))
    c.part(crown, straw)
    c.shade(crown, light_cut(crown, -50, -30, 8), straw_d)
    c.shade(crown, soft(ell(440, 270, 50, 40), 20), straw_l, 0.9)
    bandm = inter(crown, poly([(300, 372), (724, 372), (724, 440), (300, 440)]))
    c.paint(bandm, band)
    c.shade(bandm, light_cut(bandm, -30, -12, 2), hexc("8d3322"))
    # 밀짚 결
    for i in range(9):
        x = 360 + i * 38
        c.shade(crown, stroke(bezier([(x, 360), (x - 6, 300), (x + 4, 260), (512 + (x - 512) * 0.5, 210)]), 5), straw_d, 0.55)
    for i in range(14):
        a = -1 + i / 6.5
        x = 512 + a * 330
        c.shade(brim, stroke([(x, 470 - abs(a) * 8), (x * 0.92 + 512 * 0.08, 400)], 5), straw_d, 0.45)
    # 모자에 꽂은 밀 이삭
    wheat = stroke(bezier([(640, 380), (670, 320), (700, 280), (730, 250)]), 9)
    c.part(wheat, hexc("c69a3e"), line=6)
    for k in range(4):
        t = 0.35 + k * 0.17
        x, y = 640 + 90 * t, 380 - 130 * t
        for sx in (-1, 1):
            g = ell(x + sx * 14, y - 6, 12, 20)
            c.part(g, hexc("e8c157"), line=6)
    return c.img


# ---------- 오크: 엄니·전투 칠·상투 ----------

def orc():
    c = Canvas()
    skin, skin_d, skin_l = hexc("7ea548"), hexc("587e2f"), hexc("a3c46a")
    hair, hair_d = hexc("2c2724"), hexc("171412")
    pelt, pelt_d, pelt_l = hexc("8b5636"), hexc("643b22"), hexc("b07a50")
    tusk, tusk_d = hexc("f2e6c6"), hexc("cdbb92")
    paint = hexc("b8342a")
    gold = hexc("e2ad3a")

    # 털가죽 어깨 (삐죽한 털 끝)
    edge = []
    for i in range(13):
        t = i / 12
        x = 150 + t * 724
        y = 860 - 70 * np.sin(np.pi * t)
        edge.append((x, y + (0 if i % 2 else 34)))
    body = poly([(130, 1024)] + edge + [(894, 1024)])
    c.part(body, pelt)
    c.shade(body, light_cut(body, -70, -40, 10), pelt_d)
    for i in range(7):
        x = 230 + i * 95
        c.shade(body, stroke(bezier([(x, 880), (x + 10, 920), (x - 8, 960), (x + 6, 1010)]), 7), pelt_l, 0.6)
    # 뼈 목걸이
    for i in range(7):
        t = (i - 3) / 3
        x, y = 512 + t * 200, 880 + 40 * (1 - t * t)
        tooth = poly([(x - 16, y - 8), (x + 16, y - 8), (x, y + 46)])
        c.part(tooth, tusk, line=7)
    # 굵은 목
    neck = poly([(392, 700), (632, 700), (660, 880), (364, 880)])
    c.part(neck, skin_d)

    # 귀 (짧고 뾰족, 옆으로)
    for sx in (-1, 1):
        ear = poly([(512 + sx * 230, 560), (512 + sx * 330, 520), (512 + sx * 238, 650)])
        ear = grow(ear, 10)
        c.part(ear, skin)
        c.shade(ear, poly([(512 + sx * 246, 574), (512 + sx * 300, 548), (512 + sx * 248, 620)]), skin_d)
        ring = minus(ell(512 + sx * 262, 642, 26, 26), ell(512 + sx * 262, 642, 15, 15))
        c.part(inter(ring, poly([(0, 642), (S, 642), (S, S), (0, S)])), gold, line=6)
    # 머리 (넓은 턱)
    head = poly(mirror(bezier([(512, 360), (400, 360), (300, 420), (296, 540), (290, 640), (300, 760), (380, 830),
                               (430, 860), (470, 864), (512, 864)])))
    c.part(head, skin)
    c.shade(head, light_cut(head, -64, -50, 14), skin_d)
    c.shade(head, soft(ell(410, 470, 70, 50), 30), skin_l, 0.7)

    # 민 머리에 남긴 삐죽한 닭볏 머리 (가운데 한 줄)
    scalp = inter(head, ell(512, 470, 196, 104))
    c.shade(head, soft(scalp, 6), skin_d, 0.55)
    ridge = poly(bezier([(450, 452), (430, 380), (420, 330), (414, 300), (450, 318), (466, 330), (470, 344),
                         (468, 290), (470, 240), (476, 214), (500, 250), (506, 270), (512, 286),
                         (512, 230), (520, 176), (534, 146), (548, 190), (550, 226), (552, 262),
                         (566, 236), (588, 222), (606, 210), (604, 260), (596, 300), (590, 330),
                         (608, 326), (622, 320), (634, 318), (620, 360), (600, 410), (574, 452)]) + [(512, 470)])
    ridge = grow(ridge, 4)
    c.part(ridge, hair)
    c.shade(ridge, light_cut(ridge, -22, -18, 3), hair_d)
    for k in range(4):
        x = 470 + k * 30
        c.shade(ridge, stroke(bezier([(x, 440), (x - 4, 380), (x + 6, 320), (x + 16, 270)]), 5), hexc("4a423c"), 0.8)
    # 뼈 머리꽂이
    bone = stroke([(560, 268), (636, 224)], 16)
    c.part(bone, tusk, line=7)
    for x, y in ((560, 268), (636, 224)):
        c.part(union(ell(x - 4, y - 8, 12, 12), ell(x + 4, y + 8, 12, 12)), tusk, line=6)

    # 눈두덩 (두툼한 이마 뼈)
    brow = poly(bezier([(338, 540), (380, 500), (460, 500), (500, 548), (524, 548)]) +
                bezier([(524, 548), (564, 500), (644, 500), (686, 540)]) + [(690, 570), (334, 570)])
    c.shade(head, brow, skin_d, 0.55)
    # 작은 눈, 노려보는 눈썹
    eye(c, 432, 590, 26, 24, hexc("e8c23a"), look=(4, 2), lid=skin_d)
    eye(c, 592, 590, 26, 24, hexc("e8c23a"), look=(4, 2), lid=skin_d)
    for sx in (-1, 1):
        c.line([(512 + sx * 30, 552), (512 + sx * 128, 526)], 22, hair)
    # 흉터 (왼쪽 눈썹을 가로지름)
    c.line([(400, 500), (452, 650)], 9, skin_d)
    c.line([(392, 540), (418, 532)], 6, skin_d)
    # 전투 칠: 오른쪽 볼 발톱 세 줄
    for k in range(3):
        c.shade(head, stroke([(620 + k * 26, 640), (600 + k * 26, 730)], 14), paint)
    # 넓적한 코
    nose = poly(bezier([(484, 600), (470, 650), (452, 690), (470, 704), (512, 712), (554, 704), (572, 690), (554, 650), (540, 600)]))
    c.shade(head, nose, skin_l, 0.5)
    c.paint(ell(488, 694, 11, 8), hexc("3a5120"))
    c.paint(ell(536, 694, 11, 8), hexc("3a5120"))
    # 아래턱이 나온 입
    c.line(bezier([(420, 770), (470, 752), (554, 752), (604, 770)]), 12)
    lip = poly(bezier([(430, 770), (470, 760), (554, 760), (594, 770), (580, 800), (444, 800), (430, 770)]))
    c.shade(head, lip, skin_d, 0.6)
    # 엄니
    for sx in (-1, 1):
        x = 512 + sx * 72
        t = poly(bezier([(x - 20, 778), (x - 22, 730), (x - 8, 690), (x + sx * 10, 662), (x + 8, 700), (x + 22, 740), (x + 20, 778)]))
        c.part(t, tusk, line=8)
        c.shade(t, light_cut(t, -10 * sx, -8, 2), tusk_d)
    return c.img


# ---------- 엘프: 긴 귀·긴 머리·잎 머리띠 ----------

def elf():
    c = Canvas()
    skin, skin_d, skin_l = hexc("f7dfc8"), hexc("e2b99c"), hexc("fff1e2")
    hair, hair_d, hair_l = hexc("f2dc94"), hexc("cfae5c"), hexc("fff3c4")
    cloak, cloak_d = hexc("3e8f74"), hexc("2a6a55")
    leaf, leaf_d = hexc("6cbf5a"), hexc("438a3a")
    gold = hexc("e6bb48")

    # 망토 어깨
    body = poly(bezier([(196, 1024), (210, 910), (320, 852), (450, 838), (512, 836), (574, 838), (704, 852),
                        (814, 910), (828, 1024)]))
    # 뒤로 길게 늘어진 머리 (몸보다 먼저)
    back = poly(mirror(bezier([(512, 236), (390, 236), (270, 310), (256, 450), (244, 600), (250, 780), (228, 910),
                               (250, 970), (380, 985), (512, 985)])))
    c.part(back, hair_d)
    c.shade(back, light_cut(back, -40, -20, 8), hexc("b49448"))
    c.part(body, cloak)
    c.shade(body, light_cut(body, -70, -40, 10), cloak_d)
    # 앞으로 내려온 머리 두 갈래
    for sx in (-1, 1):
        lock = poly(bezier([(512 + sx * 180, 560), (512 + sx * 200, 700), (512 + sx * 170, 830), (512 + sx * 210, 960),
                            (512 + sx * 250, 950), (512 + sx * 250, 830), (512 + sx * 250, 700), (512 + sx * 230, 560)]))
        c.part(lock, hair)
        c.shade(lock, light_cut(lock, -16 * sx, -10, 3), hair_d)
        c.shade(lock, stroke(bezier([(512 + sx * 214, 600), (512 + sx * 222, 720), (512 + sx * 200, 840), (512 + sx * 226, 930)]), 6), hair_l, 0.7)
    # 잎 모양 브로치
    clasp = poly(bezier([(512, 870), (550, 880), (556, 920), (512, 960), (468, 920), (474, 880), (512, 870)]))
    c.part(clasp, gold, line=8)
    c.paint(ell(512, 912, 14, 18), leaf)
    # 가는 목
    neck = poly([(456, 700), (568, 700), (574, 860), (450, 860)])
    c.part(neck, skin_d)

    # 길게 뻗은 귀 (머리카락 밖으로)
    for sx in (-1, 1):
        ear = poly(bezier([(512 + sx * 196, 560), (512 + sx * 260, 540), (512 + sx * 330, 470), (512 + sx * 380, 380),
                           (512 + sx * 330, 500), (512 + sx * 270, 640), (512 + sx * 200, 660)]))
        c.part(ear, skin)
        c.shade(ear, poly(bezier([(512 + sx * 210, 590), (512 + sx * 270, 570), (512 + sx * 320, 500), (512 + sx * 350, 440),
                                  (512 + sx * 310, 530), (512 + sx * 260, 610), (512 + sx * 214, 630)])), skin_d)
    # 갸름한 얼굴, 뾰족한 턱
    head = poly(mirror(bezier([(512, 340), (400, 340), (316, 420), (316, 560), (316, 680), (400, 790), (512, 830)])))
    c.part(head, skin)
    c.shade(head, light_cut(head, -54, -40, 14), skin_d)
    c.shade(head, soft(ell(420, 520, 70, 50), 30), skin_l, 0.9)

    # 가운데 가르마 앞머리
    bangs = poly(bezier([(512, 300), (400, 290), (300, 380), (296, 520), (310, 600), (330, 640), (340, 560),
                         (360, 490), (420, 440), (480, 420), (512, 400)]))
    bangs = union(bangs, poly([(2 * 512 - x, y) for x, y in bezier([(512, 300), (400, 290), (300, 380), (296, 520), (310, 600), (330, 640), (340, 560),
                                                                       (360, 490), (420, 440), (480, 420), (512, 400)])]))
    c.part(bangs, hair)
    c.shade(bangs, light_cut(bangs, -30, -24, 4), hair_d)
    for sx in (-1, 1):
        c.shade(bangs, stroke(bezier([(512 + sx * 30, 320), (512 + sx * 110, 330), (512 + sx * 170, 380), (512 + sx * 196, 470)]), 8), hair_l, 0.85)

    # 금 머리띠와 잎
    band = inter(union(head, bangs), stroke(bezier([(300, 470), (380, 410), (644, 410), (724, 470)]), 18))
    c.paint(band, gold)
    for sx in (-1, 1):
        lf = poly(bezier([(512 + sx * 20, 414), (512 + sx * 50, 370), (512 + sx * 96, 370), (512 + sx * 120, 390),
                          (512 + sx * 96, 426), (512 + sx * 50, 432), (512 + sx * 20, 414)]))
        c.part(lf, leaf, line=7)
        c.line([(512 + sx * 26, 412), (512 + sx * 110, 392)], 4, leaf_d)
    gem = poly([(512, 380), (538, 414), (512, 450), (486, 414)])
    c.part(gem, hexc("5fd0c0"), line=8)
    c.paint(ell(504, 404, 6, 8), (255, 255, 255))

    # 아몬드 눈, 초록 눈동자
    eye(c, 436, 600, 38, 30, hexc("3f9f6a"), look=(6, 2), lash=True)
    eye(c, 588, 600, 38, 30, hexc("3f9f6a"), look=(6, 2), lash=True)
    for sx in (-1, 1):
        c.line(bezier([(512 + sx * 40, 548), (512 + sx * 70, 530), (512 + sx * 110, 526), (512 + sx * 136, 538)]), 8, hair_d)
    c.line(bezier([(516, 630), (530, 670), (528, 684), (510, 688)]), 7, skin_d)
    c.line(bezier([(474, 742), (496, 758), (528, 758), (550, 742)]), 8, hexc("b06a5c"))
    blush(c, head, 392, 690, 40, (240, 150, 140))
    blush(c, head, 632, 690, 40, (240, 150, 140))
    return c.img


def finish(img):
    small = img.resize((FINAL, FINAL), Image.Resampling.LANCZOS)
    return small


def board(images, path):
    page = Image.new("RGBA", (3 * 300 + 40, 340 + 140), (52, 60, 70, 255))
    for i, im in enumerate(images):
        page.alpha_composite(im.resize((280, 280), Image.Resampling.LANCZOS), (20 + i * 300, 20))
        for j, size in enumerate((96, 56, 36)):
            page.alpha_composite(im.resize((size, size), Image.Resampling.LANCZOS), (20 + i * 300 + j * 100, 320 + (96 - size) // 2))
    page.save(path)


if __name__ == "__main__":
    faces = {"Human": finish(human()), "Orc": finish(orc()), "Elf": finish(elf())}
    args = [a for a in sys.argv[1:] if a != "--preview"]
    if "--preview" not in sys.argv:
        for name, im in faces.items():
            im.save(OUT / (name + ".png"))
    if args:
        board(list(faces.values()), args[0])
