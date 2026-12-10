"""네임드 여섯 종 × 거처 시안 세 개"""
import math
import numpy as np
from geo import *
from kit import *

# 풍토별 하늘·땅
MEADOW = dict(sky=((0.55, 0.72, 0.9), (0.85, 0.9, 0.92)), ground=((0.36, 0.5, 0.24), (0.47, 0.56, 0.28)))
FOREST = dict(sky=((0.5, 0.6, 0.6), (0.75, 0.8, 0.76)), ground=((0.2, 0.33, 0.18), (0.3, 0.38, 0.2)), fog=0.014)
LAKE = dict(sky=((0.5, 0.68, 0.86), (0.82, 0.88, 0.92)), ground=((0.4, 0.48, 0.3), (0.55, 0.52, 0.4)))
EMBER = dict(sky=((0.32, 0.2, 0.2), (0.62, 0.42, 0.32)), ground=((0.17, 0.14, 0.13), (0.26, 0.2, 0.17)), fog=0.009)
MOON = dict(sky=((0.2, 0.23, 0.42), (0.5, 0.5, 0.66)), ground=((0.33, 0.4, 0.44), (0.42, 0.46, 0.52)), sun_col=(0.9, 0.92, 1.1), exposure=1.45)
CAVE = dict(sky=((0.48, 0.55, 0.62), (0.75, 0.77, 0.78)), ground=((0.36, 0.36, 0.34), (0.44, 0.42, 0.38)))

GRASS = (0.42, 0.56, 0.26)
MOSS = (0.3, 0.48, 0.22)
STONE = (0.5, 0.48, 0.45)


def env(sc, e, seed=3, amp=0.5):
    add_ground(sc, e['ground'][0], e['ground'][1], seed=seed, amp=amp)


def shot(sc, e, eye, target, **kw):
    args = dict(sky=e['sky'], fog=e.get('fog', 0.006))
    for k in ('sun_col', 'exposure'):
        if k in e:
            args[k] = e[k]
    args.update(kw)
    return render(sc, eye, target, **args)


# ───────── 1. 돌깃 코카트리스 (고향, 땅짐승, 모래빛) ─────────
COCK = (0.78, 0.62, 0.42)


def cock_a():
    """바위 언덕 굴 + 입구 앞 깃털 둥지"""
    sc = Scene(); env(sc, MEADOW)
    add_rock(sc, (0, 0, -4), (15, 8.5, 11), 1, (0.55, 0.52, 0.47), GRASS, rough=0.22, flat=-1, squash_top=0.2)
    add_rock(sc, (-11, 0, -1), (6, 4.5, 6), 2, (0.52, 0.5, 0.46), GRASS, rough=0.3, flat=-1)
    add_rock(sc, (10, 0, 0), (5, 3.6, 5), 3, (0.52, 0.5, 0.46), GRASS, rough=0.3, flat=-1)
    add_cave_mouth(sc, (0, 3.4, 6.1), 4.2, 3.6, 0, depth=1.6)
    # 입구 테두리 돌
    for k in range(7):
        a = math.pi * (0.05 + 0.9 * k / 6)
        add_rock(sc, (math.cos(a) * 5.0, 0.6 + math.sin(a) * 4.6, 6.6), (1.2, 1.0, 1.0), 20 + k, (0.6, 0.57, 0.52), GRASS, rough=0.25, res=(16, 10))
    add_twig_nest(sc, (0, 0, 11), 3.4, 4, col=(0.55, 0.42, 0.28), lining=COCK, eggs=3, egg_col=(0.62, 0.6, 0.56), egg_size=0.8)
    add_feathers(sc, (0, 0, 12), 14, 6, 8, COCK)
    add_boulders(sc, (0, 0, 2), 18, 8, 9, (0.55, 0.52, 0.47), GRASS)
    return shot(sc, MEADOW, (22, 15, 38), (0, 3.5, 3))


def cock_b():
    """돌이 된 나무 숲 가운데 높은 바위 단 위 큰 둥지 (노려본 것은 돌이 된다)"""
    sc = Scene(); env(sc, MEADOW, seed=5)
    add_rock(sc, (0, 0, 0), (7.5, 4.2, 7), 31, (0.56, 0.53, 0.48), GRASS, rough=0.18, flat=-1, squash_top=0.5)
    add_twig_nest(sc, (0, 2.3, 0), 5.0, 6, col=(0.52, 0.4, 0.27), lining=COCK, twigs=90, height=1.8, thick=0.14, eggs=3, egg_col=(0.62, 0.6, 0.56), egg_size=1.0)
    stone_bark = (0.6, 0.58, 0.55)
    for k in range(6):
        a = k / 6 * 2 * math.pi + 0.3
        d = 13 + (k % 2) * 3
        add_tree(sc, (math.cos(a) * d, 0, math.sin(a) * d), 9 + (k % 3) * 2, 40 + k, bark=stone_bark, dead=True, trunk_r=0.9, branches=5, bend=1.6 + (k % 2))
    # 돌이 된 짐승 (둥근 덩이 무리)
    for k, (x, z) in enumerate([(-7, 9), (8, 8), (11, -4)]):
        add_rock(sc, (x, 1.0, z), (1.8, 1.3, 1.0), 60 + k, stone_bark, None, rough=0.15, yaw=k * 50)
        add_rock(sc, (x + 1.5, 1.9, z + 0.3), (0.7, 0.6, 0.6), 70 + k, stone_bark, None, rough=0.1)
    add_feathers(sc, (0, 0, 5), 10, 6, 8, COCK)
    return shot(sc, MEADOW, (20, 17, 30), (0, 3, 0))


def cock_c():
    """거대한 고목 뿌리 사이 굴: 뿌리가 지붕처럼 덮인다"""
    sc = Scene(); env(sc, MEADOW, seed=7)
    bark = (0.4, 0.31, 0.22)
    base = np.array([0, 0, -3.0])
    t = np.linspace(0, 1, 16)
    P = base + np.stack([np.zeros(16), t * 9, np.zeros(16)], -1)
    V, F = tube(P, 4.2 * (1 - 0.35 * t) * (1 + 0.4 * np.exp(-t * 6)), sides=24, rough=0.15, seed=3, freq=0.5)
    V[:, 1] = np.minimum(V[:, 1], 9 + Noise(4, freq=0.8)(V) * 1.6)  # 부러진 그루터기 윗면
    sc.add(V, F, rock_col(bark, MOSS, 3, top_amt=0.9))
    for k in range(8):
        a = k / 8 * 2 * math.pi + 0.2
        d = np.array([math.cos(a), 0, math.sin(a)])
        reach = 10 + (k % 3) * 2.5
        Pr = arc(base + d * 3.8 + [0, 2.6, 0], base + d * reach + [0, -0.8, 0], 1.6, n=22)
        V, F = tube(Pr, np.linspace(1.9, 0.3, 22) * (1 + 0.3 * np.exp(-np.linspace(0, 6, 22))), sides=14, rough=0.15, seed=k)
        sc.add(V, F, rock_col(bark, MOSS, 10 + k, top_amt=0.6))
    add_cave_mouth(sc, (0, 2.0, 2.6), 2.6, 2.6, 0, depth=1.2)
    add_twig_nest(sc, (0.5, 0, 6.5), 2.6, 12, col=(0.5, 0.38, 0.25), lining=COCK, twigs=55, height=1.1, eggs=2, egg_col=(0.62, 0.6, 0.56), egg_size=0.7)
    add_feathers(sc, (0, 0, 6), 12, 5, 8, COCK)
    add_boulders(sc, (0, 0, 0), 15, 6, 13, (0.55, 0.52, 0.47), GRASS)
    return shot(sc, MEADOW, (18, 12, 28), (0, 3.5, 0))


# ───────── 2. 이끼뿔 페리톤 (안개 숲, 날짐승, 이끼빛) ─────────
PERY = (0.42, 0.6, 0.38)
FBARK = (0.3, 0.24, 0.18)
FLEAF = (0.18, 0.32, 0.16)


def pery_a():
    """거대한 고목 꼭대기 둥지: 가지 갈래에 얹힌 넓은 둥지"""
    sc = Scene(); env(sc, FOREST)
    P = add_tree(sc, (0, 0, 0), 30, 1, bark=FBARK, leaf=FLEAF, trunk_r=2.6, branches=7, bend=1.5, canopy=False)
    top = P[-1]
    # 둥지를 받치는 갈래 가지
    for k in range(4):
        a = k / 4 * 2 * math.pi + 0.5
        d = np.array([math.cos(a), 0.35, math.sin(a)])
        Pb = top + d * np.linspace(0, 7, 12)[:, None] - [0, 3, 0]
        V, F = tube(Pb, np.linspace(0.8, 0.15, 12), sides=10)
        sc.add(V, F, rock_col(FBARK, MOSS, k))
    add_twig_nest(sc, top + [0, -1.5, 0], 6.0, 2, col=(0.36, 0.3, 0.2), lining=MOSS, twigs=110, height=2.0, thick=0.17)
    # 걸려 있는 이끼 덩굴 + 둘레 수관
    for k in range(5):
        a = k / 5 * 2 * math.pi
        add_rock(sc, top + [math.cos(a) * 8, -9 - (k % 2) * 3, math.sin(a) * 8 - 2], (3.6, 2.4, 3.6), 30 + k, FLEAF, (0.28, 0.45, 0.22), rough=0.35, freq=1.5)
    for k in range(5):
        a = math.radians(150 + k * 40)
        add_tree(sc, (math.cos(a) * 26, 0, math.sin(a) * 26 - 6), 20, 60 + k, bark=FBARK, leaf=FLEAF, trunk_r=1.3)
    # 빛 버섯
    for k in range(8):
        a = k * 0.8
        add_rock(sc, (math.cos(a) * 3.5, 0.3, math.sin(a) * 3.5), (0.5, 0.25, 0.5), 90 + k, (0.6, 0.85, 0.6), None, rough=0.1, res=(14, 8))
    return shot(sc, FOREST, (24, 27, 30), (0, 22, 0), fov=50)


def pery_b():
    """뿔가지 정자: 사슴뿔처럼 휜 가지가 둥글게 엮여 지붕이 된다"""
    sc = Scene(); env(sc, FOREST, seed=4)
    add_rock(sc, (0, 0, 0), (9, 1.2, 9), 5, (0.3, 0.28, 0.22), MOSS, rough=0.12, flat=-0.5, top_amt=1)
    n = 11
    for k in range(n):
        a = k / n * 2 * math.pi
        b = a + math.pi * 0.85
        p0 = np.array([math.cos(a) * 8, 0, math.sin(a) * 8])
        p1 = np.array([math.cos(b) * 3, 9.5, math.sin(b) * 3])
        s = np.linspace(0, 1, 26)[:, None]
        mid = np.array([math.cos(a + 0.6) * 7, 8.5, math.sin(a + 0.6) * 7])
        P = p0 * (1 - s) ** 2 + mid * 2 * s * (1 - s) + p1 * s ** 2
        V, F = tube(P, np.linspace(0.55, 0.12, 26), sides=10, rough=0.15, seed=k)
        sc.add(V, F, rock_col((0.72, 0.66, 0.52), MOSS, k, top_amt=0.7))
        # 뿔 갈래
        for j in (9, 16):
            d = (P[j + 1] - P[j - 1]); d /= np.linalg.norm(d)
            out = np.array([P[j][0], 0, P[j][2]]); out /= np.linalg.norm(out) + 1e-9
            q = P[j] + (out * 1.0 + [0, 1.0, 0] + d * 0.3) * np.linspace(0, 1.8, 10)[:, None]
            V, F = tube(q, np.linspace(0.22, 0.04, 10), sides=8)
            sc.add(V, F, (0.74, 0.68, 0.55))
    add_twig_nest(sc, (0, 0.6, 0), 3.5, 14, col=(0.36, 0.3, 0.2), lining=MOSS, twigs=60, height=1.2)
    for k in range(14):
        a = k * 0.45
        r = 9 + (k % 3)
        add_rock(sc, (math.cos(a) * r, 0.25, math.sin(a) * r), (0.4, 0.3, 0.4), 120 + k, (0.6, 0.9, 0.7), None, rough=0.1, res=(12, 8))
        sc.parts[-1] = sc.parts[-1][:4] + (sc.parts[-1][3] * 0.8,) + sc.parts[-1][5:]
    for k in range(6):
        a = math.radians(120 + k * 45)
        add_tree(sc, (math.cos(a) * 24, 0, -abs(math.sin(a)) * 24 + 4), 17, 70 + k, bark=FBARK, leaf=FLEAF, trunk_r=1.1)
    return shot(sc, FOREST, (20, 13, 26), (0, 4.5, 0), fov=44)


def pery_c():
    """이끼 덮인 바위 아치 위 둥지, 아래로 덩굴이 드리운다"""
    sc = Scene(); env(sc, FOREST, seed=6)
    P = arc((-11, -1, 0), (11, -1, 0), 17, n=40)
    R = 3.0 + 1.8 * (1 - np.sin(np.linspace(0, np.pi, 40)))
    V, F = tube(P, R, sides=20, rough=0.25, seed=2, freq=0.6)
    sc.add(V, F, rock_col((0.42, 0.42, 0.38), MOSS, 2, top_amt=1.0, top_sharp=2.5))
    add_rock(sc, (-11, 0, 0), (5, 4, 5), 3, (0.42, 0.42, 0.38), MOSS, rough=0.3, flat=-1)
    add_rock(sc, (11, 0, 0), (5, 4, 5), 4, (0.42, 0.42, 0.38), MOSS, rough=0.3, flat=-1)
    add_twig_nest(sc, (0, 17.6, 0), 4.0, 3, col=(0.36, 0.3, 0.2), lining=MOSS, twigs=80, height=1.6)
    rng = np.random.default_rng(3)
    for k in range(14):
        x = -7 + k
        top = 16 - abs(x) ** 2 * 0.12
        L = 5 + rng.random() * 6
        Pv = np.stack([np.full(12, x + rng.random() - 0.5), np.linspace(top, top - L, 12), np.full(12, 2.8 + rng.random()) * (1 if k % 2 else -1)], -1)
        Pv[:, 0] += np.sin(np.linspace(0, 3, 12)) * 0.3
        V, F = tube(Pv, np.linspace(0.18, 0.05, 12), sides=6)
        sc.add(V, F, (0.25, 0.42, 0.2))
    for k in range(5):
        a = math.radians(160 + k * 35)
        add_tree(sc, (math.cos(a) * 26, 0, math.sin(a) * 18 - 8), 19, 80 + k, bark=FBARK, leaf=FLEAF, trunk_r=1.2)
    return shot(sc, FOREST, (14, 12, 38), (0, 9, 0), fov=46)


# ───────── 3. 물날개 서펜트 (거울 호수, 날짐승, 물빛) ─────────
SERP = (0.25, 0.55, 0.72)
SHORE = (0.62, 0.58, 0.48)


def lake_env(sc, seed=3):
    add_ground(sc, (0.4, 0.48, 0.3), (0.55, 0.52, 0.4), seed=seed, amp=0.4)
    # 땅을 물 아래로 살짝 파고 물을 덮는다
    sc.parts[0][0][:, 1] -= np.clip(1 - np.linalg.norm(sc.parts[0][0][:, [0, 2]] - [0, 0], axis=1) / 45, 0, 1) * 4
    add_water(sc, (0, -0.3, 0), 48)


def axis_to(d):
    """y축을 방향 d로 돌리는 회전 행렬"""
    d = np.asarray(d, float); d /= np.linalg.norm(d)
    y = np.array([0, 1.0, 0]); v = np.cross(y, d); c = np.dot(y, d)
    vx = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + vx + vx @ vx / (1 + c)


def serp_a():
    """물가에 옆으로 누워 반쯤 잠긴 거대한 소라: 넓은 입구 안쪽이 물빛으로 빛난다"""
    sc = Scene(); lake_env(sc)
    L = 24.0
    t = np.linspace(0, 1, 80)
    r = 7.0 * (1 - t) ** 0.85 * (0.8 + 0.2 * np.sin(np.pi * np.clip(t * 1.4, 0, 1))) + 0.12
    r[0] = 6.2
    prof = list(zip(r, t * L))
    V, F = lathe(prof, sides=72)
    V[-2] = [0, 4.5, 0]  # 입구 쪽 뚜껑 가운데를 안으로 밀어 오목한 굴로
    ang = np.arctan2(V[:, 2], V[:, 0]); y = V[:, 1]
    ridge = 0.5 + 0.5 * np.cos(ang - y / L * 2 * np.pi * 4.5)
    knob = np.clip(np.cos(ang * 8 - y * 0.7), 0, 1) ** 4 * ((y > L * 0.2) & (y < L * 0.75))
    sc_ = 1 + 0.08 * ridge + 0.16 * knob
    side = y > 0.3
    V[side, 0] *= sc_[side]; V[side, 2] *= sc_[side]
    # 색: 입구 안쪽(뚜껑)은 어둡고 물빛, 겉은 진주빛 띠
    inner = ~side
    nz = Noise(5, freq=1.0)
    band = 0.5 + 0.5 * np.sin(ang * 2 + y * 0.9)
    C = mix((0.92, 0.86, 0.78), (0.55, 0.72, 0.82), band * 0.55) * (1 + 0.06 * nz(V)[:, None])
    C[-2] = (0.03, 0.08, 0.1)
    E = np.zeros_like(C); E[-2] = np.array(SERP) * 0.9
    Rm = axis_to((1.0, 0.18, -0.55))
    V = V @ Rm.T + np.array([-3, 3.0, 3])
    sc.add(V, F, np.clip(C, 0, 1), emis=E, spec=0.3)
    for k in range(4):
        add_rock(sc, (math.cos(k * 1.6 + 0.5) * 15, -0.5, math.sin(k * 1.6 + 0.5) * 12), (3, 1.4, 2.6), 40 + k, (0.5, 0.52, 0.5), (0.4, 0.5, 0.3), rough=0.3)
    add_crystal_cluster(sc, (-9, 0, 9), 5, 7, SERP, size=0.9, glow=1.3)
    return shot(sc, LAKE, (2, 13, 36), (4, 4, 0))


def serp_b():
    """물 위로 솟은 바위 기둥 셋을 감아 오르는 돌 고리 (몸을 감고 쉬는 자리)"""
    sc = Scene(); lake_env(sc, seed=4)
    for k in range(3):
        a = k / 3 * 2 * math.pi
        c = np.array([math.cos(a) * 7, -3, math.sin(a) * 7])
        h = 15 + k * 3
        s = np.linspace(0, 1, 24)
        P = c + np.stack([np.sin(s * 2 + k) * 1.2, s * h, np.cos(s * 1.5 + k) * 1.0], -1)
        V, F = tube(P, 2.6 * (1 - 0.45 * s) * (1 + 0.5 * np.exp(-s * 8)), sides=20, rough=0.32, seed=10 + k, freq=0.9)
        sc.add(V, F, rock_col((0.45, 0.48, 0.5), (0.35, 0.5, 0.35), 10 + k, top_amt=0.5))
    # 세 기둥을 감는 나선 고리
    t = np.linspace(0, 1, 160)
    a = t * 1.7 * 2 * np.pi
    P = np.stack([np.cos(a) * (9.0 - 2.5 * t + np.sin(t * 17) * 0.6), 0.5 + t * 12 + np.sin(t * 11) * 0.8, np.sin(a) * (9.0 - 2.5 * t + np.sin(t * 17) * 0.6)], -1)
    V, F = tube(P, 1.7 - 1.0 * t, sides=16, rough=0.3, seed=7, freq=1.4)
    sc.add(V, F, rock_col((0.52, 0.58, 0.6), None, 7))
    add_crystal_cluster(sc, (0, 0, 0), 7, 3, SERP, size=1.4, glow=1.5)
    for k in range(6):
        add_crystal_cluster(sc, (math.cos(k) * 12, -0.3, math.sin(k) * 12), 3, 20 + k, SERP, size=0.6, glow=1.2)
    return shot(sc, LAKE, (16, 12, 36), (0, 8, 0), fov=44)


def serp_c():
    """작은 바위섬의 물가 굴: 굴 안 웅덩이가 빛난다, 둘레는 갈대"""
    sc = Scene(); lake_env(sc, seed=5)
    add_rock(sc, (0, -1, -2), (13, 8, 10), 51, (0.46, 0.48, 0.47), (0.38, 0.52, 0.3), rough=0.25, flat=-2, squash_top=0.3)
    add_rock(sc, (-9, -1, 3), (5, 4, 5), 52, (0.46, 0.48, 0.47), (0.38, 0.52, 0.3), rough=0.3, flat=-2)
    add_cave_mouth(sc, (1, 2.2, 6.8), 4.5, 3.2, 0, depth=1.4, glow=(0.2, 0.6, 0.8))
    # 입구에서 흘러나오는 빛 물줄기
    V, F = blob((1, -0.2, 9), (3.5, 0.2, 2.5), seed=3, rough=0.1)
    sc.add(V, F, (0.2, 0.5, 0.6), emis=lambda Vv, N: np.tile(np.array(SERP) * 1.2, (len(Vv), 1)), shadow=False)
    rng = np.random.default_rng(9)
    for k in range(70):
        a = rng.random() * 2 * np.pi; d = 11 + rng.random() * 5
        base = np.array([math.cos(a) * d, -0.6, math.sin(a) * d])
        if base[2] > 5 and abs(base[0]) < 7:
            continue
        h = 2 + rng.random() * 2
        s = np.linspace(0, 1, 8)[:, None]
        P = base + [0, h, 0] * s + [rng.random() - 0.5, 0, rng.random() - 0.5] * s ** 2
        V, F = tube(P, np.linspace(0.07, 0.02, 8), sides=5)
        sc.add(V, F, (0.5, 0.55, 0.3))
    add_crystal_cluster(sc, (-5, 5.5, 3), 4, 8, SERP, size=0.8)
    return shot(sc, LAKE, (14, 10, 34), (0, 3.5, 0))


# ───────── 4. 잿불 키메라 (불꽃 봉우리, 땅짐승, 잿불빛) ─────────
CHIM = (0.62, 0.27, 0.16)
BASALT = (0.2, 0.18, 0.17)
LAVA = (1.0, 0.42, 0.1)


def lava_cracks(sc, center, n, R, seed, glow=2.2):
    rng = np.random.default_rng(seed)
    for k in range(n):
        a = rng.random() * 2 * np.pi
        p0 = np.asarray(center) + [math.cos(a) * R * 0.3, 0.05, math.sin(a) * R * 0.3]
        pts = [p0]
        d = np.array([math.cos(a), 0, math.sin(a)])
        for j in range(8):
            d = d @ rot_y((rng.random() - 0.5) * 50).T
            pts.append(pts[-1] + d * R * 0.12)
        P = np.array(pts)
        s = np.linspace(0, 1, len(P))
        V, F = tube(P, 0.32 * (1 - s) + 0.08, sides=8)
        V[:, 1] = np.maximum(V[:, 1], 0.02)
        sc.add(V, F, (1, 0.5, 0.2), emis=lambda Vv, N: np.tile(np.array(LAVA) * glow, (len(Vv), 1)), shadow=False)


def chim_a():
    """검은 현무암 언덕 굴: 갈라진 틈에서 용암빛이 새어 나온다"""
    sc = Scene(); env(sc, EMBER, amp=0.6)
    add_rock(sc, (0, 0, -4), (14, 9, 11), 61, BASALT, (0.3, 0.22, 0.18), rough=0.3, flat=-1, freq=1.2)
    for k in range(5):
        a = k / 5 * math.pi + 0.3
        add_rock(sc, (math.cos(a) * 13, 0, -4 + math.sin(a) * 8 - 3), (4, 5 + k % 2 * 3, 4), 62 + k, BASALT, None, rough=0.35, flat=-1, freq=1.4)
    add_cave_mouth(sc, (0, 3.2, 6.3), 4.6, 3.8, 0, depth=1.5, glow=(1.0, 0.35, 0.08))
    lava_cracks(sc, (0, 0, 9), 6, 14, 5, glow=0.9)
    # 굴 위 갈라진 틈 (빛나는 선)
    # 뼈 몇 개
    add_bone(sc, (-4, 0.2, 10), (-1.5, 0.2, 12), 0.18)
    add_horn(sc, (3, 0.3, 11), (1, 0.6, 0.3), 2.5, 0.35, curl=0.5, side=(0, 0, 1))
    return shot(sc, EMBER, (20, 13, 34), (0, 4, 2), bloom=0.7)


def chim_b():
    """바위 처마 아래 굴: 짐승 뼈와 뿔이 쌓인 사냥터"""
    sc = Scene(); env(sc, EMBER, seed=8, amp=0.6)
    # 처마 바위: 뒤에서 앞으로 기운 큰 판
    add_rock(sc, (0, 0, -6), (15, 12, 8), 71, BASALT, None, rough=0.3, flat=-1)
    add_rock(sc, (0, 9.5, -1), (13, 3.6, 8.5), 72, BASALT, (0.32, 0.24, 0.2), rough=0.38, tilt=-14, freq=1.3)
    add_rock(sc, (-11, 0, 1), (3, 7, 3), 73, BASALT, None, rough=0.3, flat=-1)
    add_rock(sc, (11, 0, 0), (3, 6, 3), 74, BASALT, None, rough=0.3, flat=-1)
    add_cave_mouth(sc, (0, 3.5, 1.0), 8, 4.5, 0, depth=1.0, glow=(0.9, 0.3, 0.06))
    rng = np.random.default_rng(4)
    # 뼈 더미
    for k in range(22):
        a = rng.random() * 2 * np.pi; d = 2 + rng.random() * 7
        p = np.array([math.cos(a) * d, 0.25, 6 + math.sin(a) * d * 0.6])
        dd = np.array([rng.random() - 0.5, 0, rng.random() - 0.5]); dd /= np.linalg.norm(dd)
        add_bone(sc, p, p + dd * (1.2 + rng.random() * 1.6), 0.13 + rng.random() * 0.08, bend=0.1, seed=k)
    # 갈비뼈 우리
    for k in range(5):
        z = 7 + k * 0.9
        for sgn in (-1, 1):
            P = np.array([[sgn * 0.2, 2.6 - abs(k - 2) * 0.3, z], [sgn * 1.6, 2.0, z], [sgn * 2.0, 0.5, z + 0.3], [sgn * 1.6, -0.2, z + 0.5]])
            s = np.linspace(0, 1, 14)[:, None]
            Pc = (1 - s) ** 3 * P[0] + 3 * (1 - s) ** 2 * s * P[1] + 3 * (1 - s) * s ** 2 * P[2] + s ** 3 * P[3]
            Pc[:, 0] += 4
            V, F = tube(Pc, np.linspace(0.14, 0.06, 14), sides=8)
            sc.add(V, F, (0.85, 0.8, 0.7))
    add_bone(sc, (4, 2.6, 6.5), (4, 2.2, 11.5), 0.16)
    # 해골 둘 (둥근 머리뼈 + 뿔)
    for k, (x, z) in enumerate([(-5, 8), (-2.5, 10)]):
        add_rock(sc, (x, 0.7, z), (0.9, 0.75, 1.1), 80 + k, (0.86, 0.82, 0.72), None, rough=0.08, res=(20, 14))
        add_horn(sc, (x - 0.5, 1.2, z), (-0.6, 0.8, 0), 1.6, 0.22, curl=0.6, side=(0, 0, -1))
        add_horn(sc, (x + 0.5, 1.2, z), (0.6, 0.8, 0), 1.6, 0.22, curl=0.6, side=(0, 0, -1))
    lava_cracks(sc, (0, 0, 10), 4, 14, 9, glow=0.8)
    return shot(sc, EMBER, (18, 11, 32), (0, 4, 4), bloom=0.7)


def chim_c():
    """무너진 투기장: 부러진 기둥 고리와 불 그릇, 가운데 갈라진 바닥"""
    sc = Scene(); env(sc, EMBER, seed=9, amp=0.5)
    lathe_floor = [(0.1, 0), (13, 0), (13.5, 0.4), (13, 0.8), (0.1, 0.8)]
    V, F = lathe(lathe_floor, sides=64, rough=0.04, seed=3)
    sc.add(V, F, rock_col((0.33, 0.28, 0.25), None, 3, var=0.2))
    n = 10
    rng = np.random.default_rng(5)
    for k in range(n):
        a = k / n * 2 * math.pi
        c = (math.cos(a) * 11, 0.8, math.sin(a) * 11)
        broken = 0 if k in (2, 7) else 0.3 + rng.random() * 0.5
        add_column(sc, c, 10, 0.85, 200 + k, (0.45, 0.36, 0.3), broken=broken)
        if broken > 0.5:
            add_rock(sc, (c[0] * 1.25, 0.6, c[2] * 1.25), (0.9, 0.8, 2.6), 220 + k, (0.45, 0.36, 0.3), None, rough=0.12, yaw=a * 57, res=(20, 12))
    # 서 있는 두 기둥 위를 잇는 휜 들보
    p2 = np.array([math.cos(2 / n * 2 * math.pi) * 11, 11.2, math.sin(2 / n * 2 * math.pi) * 11])
    for k in range(4):
        a = (k + 0.5) / 4 * 2 * math.pi
        add_bowl_fire(sc, (math.cos(a) * 7, 0.8, math.sin(a) * 7), 0.7)
    lava_cracks(sc, (0, 0.82, 0), 7, 10, 3, glow=0.9)
    add_horn(sc, (-2, 1.0, 2), (-1, 0.5, 0.4), 3, 0.4, curl=0.7, side=(0, 0, 1))
    return shot(sc, EMBER, (22, 16, 30), (0, 3, 0), bloom=0.8)


# ───────── 5. 달그림자 만티코어 (달빛 고원, 날짐승, 보랏빛) ─────────
MANT = (0.4, 0.36, 0.6)
MSTONE = (0.42, 0.44, 0.52)
MGRASS = (0.36, 0.42, 0.5)
MOONLIGHT = (0.7, 0.62, 1.0)


def mant_a():
    """높이 솟은 바위 첨탑 꼭대기 둥지, 발치에 달빛 수정"""
    sc = Scene(); env(sc, MOON)
    prof = [(11, -1), (9, 3), (6.5, 8), (4.8, 14), (3.9, 20), (3.5, 25), (4.6, 28), (5.6, 30), (5.0, 31.5), (0.5, 32)]
    V, F = lathe(prof, sides=56, rough=0.22, seed=4, freq=0.8)
    V[:, 0] += np.sin(V[:, 1] * 0.12) * 1.5
    sc.add(V, F, rock_col(MSTONE, MGRASS, 4, top_amt=0.5))
    add_twig_nest(sc, (0.4, 31.2, 0), 5.2, 3, col=(0.3, 0.27, 0.3), lining=MANT, twigs=80, height=1.4, thick=0.15)
    # 둥지 둘레 가시 (전갈 꼬리 같은 휜 가시)
    for k in range(7):
        a = k / 7 * 2 * math.pi
        add_horn(sc, (math.cos(a) * 4.8, 31.5, math.sin(a) * 4.8), (math.cos(a) * 0.5, 1, math.sin(a) * 0.5), 2.6, 0.28, curl=0.5,
                 side=(math.cos(a + 1.6), 0, math.sin(a + 1.6)), col=(0.32, 0.28, 0.4))
    add_crystal_cluster(sc, (10, 0, 9), 6, 3, MOONLIGHT, size=1.3, glow=1.4)
    add_crystal_cluster(sc, (-2, 0, 13), 4, 5, MOONLIGHT, size=1.0, glow=1.4)
    add_boulders(sc, (0, 0, 0), 12, 8, 6, MSTONE, MGRASS)
    return shot(sc, MOON, (30, 22, 42), (0, 17, 0), fov=50)


def mant_b():
    """땅에서 솟아 휘어 오르는 초승달 바위: 뾰족한 끝 아래 오목한 품에 둥지"""
    sc = Scene(); env(sc, MOON, seed=6)
    t = np.linspace(0, 1, 70)
    ang = np.radians(-150 + 215 * t)
    P = np.stack([np.cos(ang) * 13, 13 + np.sin(ang) * 13, np.sin(t * np.pi) * 2], -1)
    P[:, 1] -= 6.5 * (1 - t) ** 3
    R = 0.25 + 4.2 * np.sin(np.pi * np.clip(t * 0.85 + 0.12, 0, 1)) ** 1.2
    V, F = tube(P, R, sides=22, rough=0.15, seed=8, freq=0.7)
    sc.add(V, F, rock_col(MSTONE, MGRASS, 8, top_amt=0.45))
    add_rock(sc, P[0] + [0, 0.5, 0], (5.5, 3.5, 5), 9, MSTONE, MGRASS, rough=0.3, flat=-1)
    j = 46
    add_twig_nest(sc, P[j] + [0, R[j] * 0.85, 0], 3.8, 4, col=(0.3, 0.27, 0.3), lining=MANT, twigs=80, height=1.4)
    for k in range(6):
        a = k / 6 * 2 * math.pi
        c = P[j] + [math.cos(a) * 3.8, R[j] * 0.85 + 1.0, math.sin(a) * 3.8]
        add_horn(sc, c, (math.cos(a) * 0.4, 1, math.sin(a) * 0.4), 2.2, 0.25, curl=0.5, side=(math.cos(a + 1.6), 0, math.sin(a + 1.6)), col=(0.32, 0.28, 0.4))
    add_crystal_cluster(sc, (0, 0, 3), 7, 9, MOONLIGHT, size=1.5, glow=1.5)
    add_boulders(sc, (0, 0, 0), 16, 8, 7, MSTONE, MGRASS)
    return shot(sc, MOON, (4, 14, 46), (0, 11, 0), fov=52)


def mant_c():
    """무너진 둥근 망루: 부서진 꼭대기에 둥지, 창은 어둡게 뚫려 있다"""
    sc = Scene(); env(sc, MOON, seed=7)
    prof = [(7.5, -0.5), (7.2, 1), (6.4, 2.2), (6.2, 10), (6.0, 18), (6.4, 19), (6.4, 21), (0.4, 21.2)]
    V, F = lathe(prof, sides=48, rough=0.04, seed=2)
    top = V[:, 1] > 17
    ang = np.arctan2(V[top, 2], V[top, 0])
    V[top, 1] -= (np.clip(np.sin(ang * 1.0 + 0.5), 0, 1) * 7 + Noise(3, freq=1.2)(V[top]) * 1.5)
    nz = Noise(12, freq=2.2)
    def masonry(Vv, N):
        rows = 0.5 + 0.5 * np.sign(np.sin(Vv[:, 1] * 3.2))
        return np.clip(mix((0.5, 0.5, 0.56), (0.42, 0.42, 0.5), rows * 0.4) * (1 + 0.1 * nz(Vv)[:, None]), 0, 1)
    sc.add(V, F, masonry)
    for k, (h, a) in enumerate([(5, 0.4), (10, 1.2), (14, 0.1), (8, -0.6)]):
        p = np.array([math.cos(a) * 6.3, h, math.sin(a) * 6.3])
        add_cave_mouth(sc, p, 0.9, 1.6, -math.degrees(a) + 90, depth=0.5, glow=np.array(MOONLIGHT) * 0.3 if k == 1 else None)
    add_twig_nest(sc, (0, 15.5, 0), 5.0, 5, col=(0.3, 0.27, 0.3), lining=MANT, twigs=90, height=1.6, thick=0.15)
    rng = np.random.default_rng(2)
    for k in range(12):
        a = rng.random() * 2 * np.pi; d = 8 + rng.random() * 6
        add_rock(sc, (math.cos(a) * d, 0.4, math.sin(a) * d), (1.2, 0.7, 0.9), 300 + k, (0.5, 0.5, 0.56), MGRASS, rough=0.12, yaw=rng.random() * 360, res=(16, 10))
    add_crystal_cluster(sc, (-9, 0, 6), 5, 11, MOONLIGHT, size=1.1, glow=1.4)
    return shot(sc, MOON, (22, 27, 30), (0, 11, 0), fov=50)


# ───────── 6. 바위껍질 가고일 (바위굴, 땅짐승, 잿빛) ─────────
GARG = (0.5, 0.5, 0.52)
GSTONE = (0.48, 0.47, 0.45)


def garg_a():
    """무너진 종탑: 지붕이 내려앉은 높은 탑, 뾰족 아치 창, 꼭대기 모서리 좌대"""
    sc = Scene(); env(sc, CAVE)
    prof = [(6.0, -0.5), (6.0, 1.4), (5.2, 2.2), (5.0, 9), (5.4, 9.6), (5.4, 10.2), (4.8, 10.6), (4.6, 20), (5.0, 20.6), (5.0, 22), (0.4, 22.2)]
    V, F = lathe(prof, sides=64, rough=0.02, seed=3, squarish=0.7)
    top = V[:, 1] > 17
    ang = np.arctan2(V[top, 2], V[top, 0])
    V[top, 1] -= np.clip(np.sin(ang + 2.2), 0, 1) ** 1.5 * 8 + np.abs(Noise(8, freq=1.4)(V[top])) * 2.2
    nz = Noise(22, freq=2)
    def masonry(Vv, N):
        rows = 0.5 + 0.5 * np.tanh(np.sin(Vv[:, 1] * 2.4) * 4)
        c = mix(GSTONE, (0.38, 0.37, 0.36), rows * 0.35) * (1 + 0.1 * nz(Vv)[:, None])
        return np.clip(mix(c, (0.36, 0.44, 0.3), np.clip((N[:, 1] - 0.5) * 2, 0, 1) * 0.6), 0, 1)
    sc.add(V, F, masonry)
    for h, ww, hh in ((4.5, 1.3, 3.2), (13.5, 1.1, 3.6)):
        for k in range(4):
            a = k * 90
            add_pointed_window(sc, np.array([0, h, 5.25 if h < 9 else 4.85]) @ rot_y(a).T, ww, hh, a)
    for k in range(4):
        a = k * 90 + 45
        p = np.array([0, 10.6, 7.4]) @ rot_y(a).T
        add_rock(sc, p, (0.9, 0.9, 1.6), 400 + k, (0.55, 0.54, 0.52), None, rough=0.08, yaw=a, tilt=-15, res=(22, 14))
    rng = np.random.default_rng(4)
    for k in range(14):
        a = rng.random() * 2 * np.pi; d = 7 + rng.random() * 6
        add_rock(sc, (math.cos(a) * d, 0.4, math.sin(a) * d), (1.3, 0.7, 0.9), 420 + k, GSTONE, None, rough=0.12, yaw=rng.random() * 360, res=(18, 10))
    add_rock(sc, (-18, 0, -10), (9, 13, 8), 430, (0.4, 0.4, 0.4), None, rough=0.3, flat=-1)
    return shot(sc, CAVE, (24, 12, 28), (0, 9, 0), fov=50)


def garg_b():
    """좌대 고리: 높이가 다른 돌기둥들 위가 앉을 자리, 가운데 낮은 제단"""
    sc = Scene(); env(sc, CAVE, seed=5)
    V, F = lathe([(0.1, 0), (12, 0), (12.4, 0.5), (12, 0.9), (0.1, 0.9)], sides=64, rough=0.03, seed=5)
    sc.add(V, F, rock_col((0.42, 0.41, 0.4), None, 5, var=0.15))
    for k in range(8):
        a = k / 8 * 2 * math.pi
        h = 6 + (k % 3) * 2.5
        c = (math.cos(a) * 10, 0.9, math.sin(a) * 10)
        add_column(sc, c, h, 0.9, 500 + k, (0.52, 0.51, 0.49), broken=0.0 if k % 3 != 2 else 0.35)
        if k % 3 != 2:
            add_rock(sc, (c[0], 0.9 + h + 0.7, c[2]), (1.3, 0.8, 1.3), 520 + k, (0.5, 0.5, 0.5), None, rough=0.12, res=(18, 12))
    # 가운데 제단 + 그 위 돌 알
    V, F = lathe([(3.2, 0.9), (3.2, 1.6), (2.4, 2.0), (2.2, 2.8), (2.8, 3.2), (2.8, 3.6), (0.1, 3.6)], sides=40, rough=0.03, seed=7)
    sc.add(V, F, rock_col((0.5, 0.49, 0.47), None, 7))
    add_rock(sc, (0, 4.8, 0), (1.0, 1.35, 1.0), 9, (0.55, 0.55, 0.58), None, rough=0.03)
    add_crystal_cluster(sc, (0, 3.6, 0), 5, 4, (0.6, 0.65, 0.75), size=0.5, glow=0.8)
    add_rock(sc, (0, 0, -24), (22, 16, 8), 540, (0.4, 0.4, 0.4), None, rough=0.3, flat=-1)
    return shot(sc, CAVE, (22, 14, 26), (0, 4, 0), fov=50)


def garg_c():
    """절벽을 깎아 만든 굴 입구: 양옆 조각 기둥과 둥근 아치"""
    sc = Scene(); env(sc, CAVE, seed=6)
    add_rock(sc, (0, 0, -8), (22, 16, 9), 601, (0.42, 0.41, 0.4), None, rough=0.25, flat=-1, freq=0.9)
    # 둥근 아치 (반원 관)
    ang = np.linspace(0, np.pi, 40)
    P = np.stack([np.cos(ang) * 5.2, 7 + np.sin(ang) * 5.2, np.full(40, 1.0)], -1)
    V, F = tube(P, 0.9, sides=14, rough=0.04, seed=3)
    sc.add(V, F, rock_col((0.56, 0.55, 0.52), None, 3))
    for sgn in (-1, 1):
        add_column(sc, (sgn * 5.2, 0, 1.0), 7, 0.85, 610 + sgn, (0.56, 0.55, 0.52))
        # 기둥 위 웅크린 돌상 자리
        add_rock(sc, (sgn * 8.5, 0, 2), (1.8, 2.2, 1.6), 620 + sgn, (0.5, 0.5, 0.5), None, rough=0.15, flat=-0.5)
        add_rock(sc, (sgn * 8.5, 3.0, 2.2), (1.1, 1.0, 1.2), 630 + sgn, (0.55, 0.55, 0.55), None, rough=0.08)
    add_cave_mouth(sc, (0, 5.6, 0.6), 4.6, 5.6, 0, depth=1.4, glow=(0.35, 0.4, 0.5))
    # 계단
    for k in range(4):
        V, F = blob((0, 0.15 + k * 0.0, 3 + k * 1.4), (6 - k * 0.3, 0.35, 0.8), seed=k, rough=0.04, res=(24, 10))
        V[:, 1] = np.maximum(V[:, 1], 0) * (1 - k * 0.25)
        sc.add(V, F, rock_col((0.5, 0.49, 0.47), None, k))
    add_boulders(sc, (0, 0, 4), 12, 8, 14, GSTONE, None)
    return shot(sc, CAVE, (12, 9, 32), (0, 6, 0), fov=50)


NAMED = [
    ("① 돌깃 코카트리스", "고향 절벽 · 땅짐승 · 모래빛 깃털, 노려보면 돌이 된다", [
        ("A 바위 언덕 굴", "풀 덮인 바위 언덕에 굴, 입구 앞 깃털 둥지에 돌빛 알", cock_a),
        ("B 돌이 된 숲의 둥지", "바위 단 위 큰 둥지, 둘레는 돌이 된 나무와 짐승", cock_b),
        ("C 고목 뿌리 굴", "부러진 고목 그루터기, 뿌리 지붕 아래 굴", cock_c)]),
    ("② 이끼뿔 페리톤", "안개 숲 · 날짐승 · 사슴뿔 달린 새", [
        ("A 고목 꼭대기 둥지", "30m 고목 갈래에 얹힌 넓은 둥지", pery_a),
        ("B 뿔가지 정자", "사슴뿔처럼 휜 가지가 둥글게 엮인 지붕, 빛 버섯", pery_b),
        ("C 이끼 바위 아치", "아치 꼭대기 둥지, 아래로 드리운 덩굴", pery_c)]),
    ("③ 물날개 서펜트", "거울 호수 · 날짐승 · 날개 달린 물뱀", [
        ("A 나선 조개 굴", "물가에 반쯤 잠긴 거대한 소라, 입구가 물빛으로 빛남", serp_a),
        ("B 감기 기둥", "물 위로 솟은 바위 기둥 셋을 감아 오르는 돌 고리", serp_b),
        ("C 바위섬 물가 굴", "갈대 두른 바위섬, 굴 안 웅덩이가 빛남", serp_c)]),
    ("④ 잿불 키메라", "불꽃 봉우리 · 땅짐승 · 사자·염소·뱀", [
        ("A 현무암 용암 굴", "검은 바위 언덕 굴, 틈에서 용암빛", chim_a),
        ("B 뼈 쌓인 처마 굴", "바위 처마 아래 굴, 갈비뼈·해골·뿔 무더기", chim_b),
        ("C 무너진 투기장", "부러진 기둥 고리, 불 그릇, 갈라진 바닥", chim_c)]),
    ("⑤ 달그림자 만티코어", "달빛 고원 · 날짐승 · 사자 몸, 전갈 꼬리", [
        ("A 바위 첨탑 둥지", "32m 첨탑 꼭대기 둥지, 가시 테두리, 발치에 수정", mant_a),
        ("B 초승달 아치", "초승달처럼 휜 바위, 뾰족한 끝 위 둥지", mant_b),
        ("C 무너진 망루", "부서진 둥근 탑 꼭대기 둥지, 어두운 창", mant_c)]),
    ("⑥ 바위껍질 가고일", "바위굴 · 땅짐승 · 돌 껍질 날개", [
        ("A 무너진 종탑", "뾰족 아치 창, 지붕이 무너진 탑, 모서리 좌대", garg_a),
        ("B 좌대 고리", "높이가 다른 돌기둥 위 앉을 자리, 가운데 제단과 돌 알", garg_b),
        ("C 절벽 조각 입구", "절벽을 깎은 둥근 아치 굴, 양옆 기둥과 돌상 자리", garg_c)]),
]
