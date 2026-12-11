"""이끼뿔 페리톤 3면도(앞·옆·뒤) 시안.

거처 시안 렌더러(../named_lairs/geo.py)로 형태를 빚어 세 방향에서 같은 모델을 그린다.
단위: 1 = 약 0.1m. 머리는 +Z, 위는 +Y, 몸 오른쪽은 +X.
사용: python peryton.py <출력 폴더>
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'named_lairs'))
from geo import Scene, Noise, blob, tube, render, rot_x, rot_y, rot_z, disk_ground, grid_faces  # noqa: E402


def mix(a, b, t):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.asarray(t, float)
    if t.ndim:
        t = t[..., None]
    return a * (1 - t) + b * t


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def catmull(P, n_out):
    """점들을 지나는 매끈한 곡선"""
    P = np.asarray(P, float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    seg = len(P) - 3
    out = []
    for k in range(n_out):
        s = k / (n_out - 1) * seg
        i = min(int(s), seg - 1); t = s - i
        p0, p1, p2, p3 = P[i], P[i + 1], P[i + 2], P[i + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return np.array(out)


def interp(keys, n):
    keys = np.asarray(keys, float)
    xs = np.linspace(0, 1, len(keys))
    t = np.linspace(0, 1, n)
    return np.stack([np.interp(t, xs, keys[:, j]) for j in range(keys.shape[1])], -1) if keys.ndim > 1 else np.interp(t, xs, keys)


def loft(P, rx, ry, lateral=(1, 0, 0), sides=20, rough=0.0, seed=0, freq=1.0, cap=True):
    """타원 단면 관. lateral = 단면의 rx 방향 기준"""
    P = np.asarray(P, float); n = len(P)
    rx = np.broadcast_to(np.asarray(rx, float), (n,)); ry = np.broadcast_to(np.asarray(ry, float), (n,))
    T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
    lat = np.broadcast_to(np.asarray(lateral, float), (n, 3))
    X = lat - (lat * T).sum(1, keepdims=True) * T; X /= np.linalg.norm(X, axis=1, keepdims=True) + 1e-12
    Y = np.cross(T, X)
    a = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    D = np.cos(a)[None, :, None] * X[:, None] * rx[:, None, None] + np.sin(a)[None, :, None] * Y[:, None] * ry[:, None, None]
    V = P[:, None] + D
    if rough:
        nz = Noise(seed, freq=freq)
        V = V + D * rough * nz(V.reshape(-1, 3)).reshape(n, sides, 1)
    V = V.reshape(-1, 3)
    F = grid_faces(n, sides)
    if cap:
        V = np.vstack([V, P[0], P[-1]]); c0, c1 = len(V) - 2, len(V) - 1
        for j in range(sides):
            F.append((c0, (j + 1) % sides, j))
            F.append((c1, (n - 1) * sides + j, (n - 1) * sides + (j + 1) % sides))
    return V, np.array(F)


def mirror(V, F):
    V = V.copy(); V[:, 0] *= -1
    return V, F[:, ::-1].copy()


# ───────────────────────── 색 ─────────────────────────
HIDE = (0.55, 0.38, 0.22)
HIDE_DARK = (0.30, 0.21, 0.13)
BELLY = (0.88, 0.80, 0.64)
HOOF = (0.10, 0.08, 0.07)
BONE = (0.86, 0.80, 0.64)
BONE_DARK = (0.52, 0.44, 0.32)
MOSS = (0.30, 0.48, 0.20)
MOSS_DARK = (0.16, 0.28, 0.12)
LICHEN = (0.62, 0.68, 0.50)
COVERT = (0.34, 0.47, 0.24)
FLIGHT = (0.42, 0.36, 0.22)
FLIGHT_TIP = (0.15, 0.13, 0.10)
BAR = (0.86, 0.82, 0.66)
GLOW = (0.55, 1.0, 0.55)


_rng = np.random.default_rng(31)
SPOTS = [(y + _rng.normal() * 0.18, z + _rng.normal() * 0.25, 0.33 + _rng.random() * 0.12)
         for row, (y, z0, z1, n) in enumerate([(15.6, -7.5, 4.0, 11), (14.4, -8.2, 3.0, 10), (13.1, -7.8, 1.5, 7)])
         for z in np.linspace(z0, z1, n)]


def hide_col(V, N):
    """등은 짙게, 배는 밝게, 옆구리에 새끼 사슴 같은 흰 점, 엉덩이에 흰 반점"""
    nz = Noise(11, freq=0.25)(V)
    up = N[:, 1]
    c = mix(HIDE, HIDE_DARK, smooth((up - 0.55) * 2.5) * 0.8 * (np.abs(V[:, 0]) < 2.2))
    c = c * (1 + 0.08 * nz[:, None])
    belly = smooth((-up - 0.15) * 2.2)
    c = mix(c, BELLY, belly)
    # 옆구리 점: 등줄 아래 두세 줄로 박힌 작고 둥근 흰 점
    d2 = np.full(len(V), 9.0)
    for (y, z, r) in SPOTS:
        d2 = np.minimum(d2, ((V[:, 1] - y) ** 2 + (V[:, 2] - z) ** 2) / r ** 2)
    side = (np.abs(N[:, 0]) > 0.35) & (np.abs(V[:, 0]) > 2.0)
    c = mix(c, BELLY, np.where(side, smooth((1 - d2) * 3), 0) * 0.9)
    # 엉덩이 흰 반점
    rump = smooth((-V[:, 2] - 9.0) * 1.2) * smooth(-N[:, 2] * 2.0 - 0.4) * smooth((V[:, 1] - 10.0) * 0.8) * smooth((2.6 - np.abs(V[:, 0])) * 1.5)
    c = mix(c, BELLY, rump * 0.9)
    return np.clip(c, 0, 1)


def leg_col(V, N):
    c = hide_col(V, N)
    low = smooth((6.5 - V[:, 1]) / 4.0)
    c = mix(c, HIDE_DARK, low * 0.85)
    return c


def moss_col(seed, base=MOSS, dark=MOSS_DARK):
    nz = Noise(seed, freq=1.6)
    def f(V, N):
        t = np.clip(0.5 + nz(V) * 1.4, 0, 1)
        c = mix(dark, base, t)
        return mix(c, LICHEN, smooth(N[:, 1]) * 0.25)
    return f


# ───────────────────────── 몸 ─────────────────────────
def body(sc):
    # 몸통: 엉덩이 → 가슴 → 목 밑동
    keys = [  # z, y(중심), rx, ry
        (-10.4, 13.4, 1.2, 1.4),
        (-9.8, 13.3, 2.8, 3.2),
        (-8.4, 13.0, 3.8, 4.3),
        (-5.5, 12.7, 3.7, 4.2),
        (-1.5, 12.7, 3.5, 3.9),
        (1.8, 12.4, 3.8, 4.8),
        (4.6, 12.8, 3.6, 4.7),
        (6.6, 14.3, 3.0, 3.8),
        (7.8, 16.6, 2.2, 2.8),
        (8.8, 19.2, 1.7, 2.1),
        (9.7, 21.8, 1.42, 1.72),
        (10.3, 23.4, 1.3, 1.55),
    ]
    K = np.array(keys)
    P = catmull(np.stack([np.zeros(len(K)), K[:, 1], K[:, 0]], -1), 64)
    rx = interp(K[:, 2], 64); ry = interp(K[:, 3], 64)
    sc.add(*loft(P, rx, ry, sides=32, rough=0.03, seed=3, freq=0.5), hide_col)
    # 어깨·허벅지 근육
    for s in (-1, 1):
        sc.add(*blob((s * 2.2, 13.4, 4.2), (1.3, 3.0, 2.2), seed=5 + s, rough=0.03, R=rot_x(-12)), hide_col)

    # 목
    neck = catmull([(0, 13.2, 5.2), (0, 17.0, 8.0), (0, 20.2, 9.4), (0, 23.0, 10.4)], 24)
    nrx = interp([2.4, 1.9, 1.45, 1.3], 24); nry = interp([3.2, 2.5, 1.9, 1.6], 24)
    # 목덜미 이끼 갈기
    for i, t in enumerate(np.linspace(0.05, 0.95, 9)):
        k = int(t * 23)
        p = neck[k] + np.array([0, nry[k] * 0.55, -nry[k] * 0.62])
        sc.add(*blob(p, (1.05 - t * 0.35, 0.85, 1.0), seed=40 + i, rough=0.35, freq=2.2), moss_col(40 + i))

    # 머리: 정수리 → 코끝
    hk = [  # y, z, rx, ry
        (24.3, 9.9, 1.25, 1.35),
        (24.2, 11.0, 1.55, 1.75),
        (23.6, 12.5, 1.35, 1.6),
        (22.8, 13.9, 0.95, 1.2),
        (22.2, 15.2, 0.78, 0.95),
        (21.8, 16.1, 0.66, 0.78),
        (21.65, 16.6, 0.42, 0.5),
    ]
    H = np.array(hk)
    HP = catmull(np.stack([np.zeros(len(H)), H[:, 0], H[:, 1]], -1), 30)
    hrx = interp(H[:, 2], 30); hry = interp(H[:, 3], 30)

    def head_col(V, N):
        c = hide_col(V, N)
        nose = smooth((V[:, 2] - 15.7) * 2.5)
        c = mix(c, (0.12, 0.10, 0.09), nose * 0.9)
        # 눈 위·입 둘레 흰 띠
        muzzle = smooth((V[:, 2] - 14.2) * 1.5) * smooth((22.3 - V[:, 1]) * 2.0) * (1 - nose)
        c = mix(c, BELLY, muzzle * 0.8)
        brow = np.exp(-((V[:, 1] - 24.1) ** 2 + (V[:, 2] - 12.3) ** 2) / 0.5) * (np.abs(V[:, 0]) > 0.7)
        c = mix(c, BELLY, brow * 0.7)
        return c
    sc.add(*loft(HP, hrx, hry, sides=26, rough=0.02, seed=15), head_col)
    # 아래턱
    jaw = catmull([(0, 22.9, 11.4), (0, 22.0, 13.4), (0, 21.2, 15.4), (0, 21.05, 16.0)], 14)
    sc.add(*loft(jaw, interp([1.0, 0.8, 0.55, 0.35], 14), interp([0.8, 0.5, 0.35, 0.25], 14), sides=16), head_col)

    for s in (-1, 1):
        # 눈: 안개 숲에서 빛나는 초록
        sc.add(*blob((s * 1.18, 23.55, 12.55), (0.32, 0.34, 0.44), rough=0, res=(14, 10), R=rot_y(s * 20)), (0.05, 0.08, 0.05), emis=0)
        sc.add(*blob((s * 1.32, 23.6, 12.62), (0.2, 0.25, 0.32), rough=0, res=(14, 10), R=rot_y(s * 20)), GLOW, emis=1.8)
        # 눈 밑 눈물샘 자국
        sc.add(*blob((s * 1.2, 23.1, 13.4), (0.18, 0.14, 0.5), rough=0, res=(10, 8), R=rot_x(25) @ rot_y(s * 15)), HIDE_DARK)
        # 귀: 넓은 잎 모양
        ear = catmull([(s * 1.3, 24.6, 10.6), (s * 2.6, 25.3, 10.3), (s * 3.8, 25.7, 9.8)], 14)
        erx = interp([0.35, 0.75, 0.72, 0.1], 14); ery = interp([0.22, 0.12, 0.1, 0.05], 14)
        sc.add(*loft(ear, ery, erx, lateral=(0, 0, 1), sides=14),
               lambda V, N: mix(HIDE, BELLY, smooth(-N[:, 2]) * 0.6 + smooth(N[:, 1]) * 0.0))


def leg(sc, pts, radii, hoof_at, hoof_dir, seed):
    P = catmull(pts, 30)
    R = interp(radii, 30)
    sc.add(*loft(P, R * 0.92, R, sides=16, rough=0.03, seed=seed), leg_col)
    # 무릎·발목 털: 이끼 같은 장식 술
    # 발굽: 갈라진 두 쪽
    for k in (-1, 1):
        c = np.asarray(hoof_at) + np.array([k * 0.22, 0, 0])
        sc.add(*blob(c, (0.36, 0.5, 0.62), rough=0, res=(14, 10), R=rot_x(hoof_dir)), HOOF, spec=0.15)


def legs(sc):
    for s in (-1, 1):
        x = s * 2.2
        # 앞다리
        leg(sc, [(x, 12.5, 4.6), (x, 9.5, 4.2), (x * 0.95, 6.8, 4.4), (x * 0.92, 5.0, 4.6), (x * 0.9, 2.2, 4.7), (x * 0.9, 1.1, 5.1), (x * 0.9, 0.55, 5.5)],
            [1.75, 1.2, 0.85, 0.72, 0.55, 0.56, 0.5], (x * 0.9, 0.42, 5.75), -30, 30 + s)
        # 뒷다리: 무릎은 앞으로, 뒤꿈치(비절)는 뒤로
        leg(sc, [(x, 12.6, -7.0), (x, 9.6, -5.6), (x * 0.95, 7.2, -7.0), (x * 0.92, 5.6, -8.9), (x * 0.9, 2.2, -8.4), (x * 0.9, 1.1, -7.9), (x * 0.9, 0.55, -7.5)],
            [2.3, 1.7, 1.1, 0.74, 0.56, 0.56, 0.5], (x * 0.9, 0.42, -7.25), -30, 40 + s)


# ───────────────────────── 가지뿔 ─────────────────────────
def antlers(sc):
    rng = np.random.default_rng(5)
    bones, mosses, glows = [], [], []

    def branch(p0, d, length, r0, depth, seed):
        d = np.asarray(d, float) / np.linalg.norm(d)
        n = 10
        bend = np.array([0, 0.25, 0.55]) * (1 if depth == 0 else 0.4)
        pts = [np.asarray(p0, float)]
        dd = d.copy()
        for i in range(1, n):
            dd = dd + bend * 0.06
            dd /= np.linalg.norm(dd)
            pts.append(pts[-1] + dd * length / (n - 1))
        pts = np.array(pts)
        r = np.linspace(r0, r0 * 0.28, n)
        bones.append((pts, r))
        if depth == 0:
            # 앞으로 굽는 굵은 줄기에서 가지가 앞·위로 갈라진다
            for k, (t, dir_, ln) in enumerate([(0.18, (0.15, 0.25, 1.0), 4.2), (0.36, (0.1, 0.6, 0.9), 4.6),
                                                (0.6, (0.35, 0.9, 0.35), 4.0), (0.82, (0.55, 0.8, -0.2), 3.2),
                                                (0.95, (-0.2, 0.9, 0.5), 2.6)]):
                i = int(t * (n - 1))
                sd = np.array([dir_[0] * np.sign(d[0]), dir_[1], dir_[2]])
                branch(pts[i], sd, ln * 1.25, r[i] * 0.62, 1, seed + k)
        # 이끼 덩이와 늘어진 지의류
        for i in range(2, n, 3 if depth == 0 else 4):
            if rng.random() < 0.75:
                mosses.append(('clump', pts[i] + np.array([0, r[i] * 0.4, 0]), r[i] * 1.6 + 0.25))
            if rng.random() < (0.6 if depth == 0 else 0.35):
                mosses.append(('strand', pts[i], 1.2 + rng.random() * 2.6))
        if depth == 1 and rng.random() < 0.55:
            glows.append(pts[-3])

    for s in (-1, 1):
        branch((s * 0.95, 24.9, 10.7), (s * 0.8, 0.7, -0.45), 14.0, 0.85, 0, 100 + s)

    for i, (P, R) in enumerate(bones):
        P2 = catmull(P, 16); R2 = np.interp(np.linspace(0, 1, 16), np.linspace(0, 1, len(R)), R)
        def bone_col(V, N, P2=P2):
            # 끝으로 갈수록 밝은 뼈색, 밑동은 짙게
            d0 = np.linalg.norm(V - P2[0], axis=1)
            t = smooth(d0 / (np.linalg.norm(P2[-1] - P2[0]) + 1e-6))
            return mix(BONE_DARK, BONE, 0.35 + 0.65 * t) * (1 + 0.07 * Noise(70 + i, freq=1.5)(V)[:, None])
        sc.add(*tube(P2, R2, sides=12, rough=0.12, seed=70 + i, freq=2.0), bone_col)
    for i, (kind, p, size) in enumerate(mosses):
        if kind == 'clump':
            sc.add(*blob(p, (size, size * 0.7, size), seed=200 + i, rough=0.4, freq=2.4, res=(16, 10)), moss_col(200 + i), shadow=False)
        else:
            sway = rng.normal(size=3) * 0.25; sway[1] = 0
            strand = catmull([p, p + np.array([0, -size * 0.45, 0]) + sway, p + np.array([0, -size, 0]) + sway * 2.2], 10)
            sc.add(*tube(strand, np.linspace(0.16, 0.04, 10), sides=6, rough=0.4, seed=300 + i), moss_col(300 + i, LICHEN, (0.36, 0.42, 0.28)), shadow=False)
    # 빛 버섯: 거처의 버섯과 같은 빛
    for i, p in enumerate(glows):
        cap = blob(p + np.array([0, 0.25, 0]), (0.35, 0.16, 0.35), rough=0, res=(12, 8))
        sc.add(*cap, (0.7, 1.0, 0.75), emis=1.3, shadow=False)


# ───────────────────────── 날개 ─────────────────────────
def feather(base, direction, length, width, normal, droop=0.12, thick=0.07):
    d = np.asarray(direction, float); d /= np.linalg.norm(d)
    n = np.asarray(normal, float); n = n - d * (n @ d); n /= np.linalg.norm(n)
    w = np.cross(n, d)
    t = np.linspace(0, 1, 12)
    P = np.asarray(base, float) + d[None] * (t * length)[:, None] - n[None] * (droop * length * t ** 2)[:, None]
    rise = np.clip(0.35 + t * 4.0, 0, 1)
    tip = np.sqrt(np.clip(1 - ((t - 0.62) / 0.38).clip(0) ** 2, 0, 1))
    wid = width * np.maximum(rise * tip, 0.06)
    V, F = loft(P, wid, np.full(12, thick), lateral=w, sides=10)
    return V, F, t


def feather_col(V, base, direction, length, kind):
    d = np.asarray(direction, float); d /= np.linalg.norm(d)
    t = np.clip(((V - base) @ d) / length, 0, 1)
    if kind == 'covert':
        return mix(COVERT, MOSS_DARK, smooth(t) * 0.35)
    c = mix(COVERT, FLIGHT, smooth(t * 2.2))
    c = mix(c, BAR, np.exp(-((t - 0.62) / 0.06) ** 2) * 0.75)  # 옅은 띠
    c = mix(c, FLIGHT_TIP, smooth((t - 0.72) * 4))
    return c


def wings(sc):
    """반쯤 치켜든 날개: 앞에서는 V자, 옆에서는 돛처럼 넓게 보인다"""
    S = np.array([2.7, 17.0, 4.2]); E = np.array([6.2, 21.8, 1.6]); Wr = np.array([9.8, 27.6, -0.6]); T = np.array([14.8, 33.0, -4.2])
    arm = catmull([S, E, Wr, T], 60)
    dorsal_ref = np.array([-0.55, 0.75, 0.35])

    def at(u):
        k = u * 59; i = min(int(k), 58); f = k - i
        p = arm[i] * (1 - f) + arm[i + 1] * f
        tng = arm[i + 1] - arm[i]
        return p, tng / np.linalg.norm(tng)

    # 깃마다: 붙는 자리 u, 향하는 방향, 길이, 폭
    trail = [(0.0, (-0.35, -0.55, -0.76)), (0.35, (0.0, -0.62, -0.78)), (0.6, (0.3, -0.5, -0.81)),
             (0.8, (0.55, -0.05, -0.83)), (1.0, (0.62, 0.42, -0.66))]
    tu = np.array([k for k, _ in trail]); td = np.array([d for _, d in trail])

    def dir_at(u):
        d = np.array([np.interp(u, tu, td[:, j]) for j in range(3)])
        return d / np.linalg.norm(d)

    flights = []
    for i in range(5):    # 셋째 날개깃
        flights.append((0.06 + i * 0.055, 5.6 + i * 0.5, 1.35))
    for i in range(12):   # 둘째 날개깃
        flights.append((0.34 + i * 0.024, 8.2, 1.3))
    for i in range(11):   # 첫째 날개깃
        u = 0.63 + i * 0.037
        flights.append((u, 9.8 + 3.2 * math.sin((i / 10) * math.pi * 0.75), 1.25 - i * 0.02))
    for s in (1, -1):
        parts = []
        parts.append((*loft(arm, interp([1.35, 1.0, 0.72, 0.4], 60), interp([1.05, 0.8, 0.58, 0.32], 60), sides=12), COVERT))
        for i, (u, ln, wd) in enumerate(flights):
            p, tng = at(u)
            d = dir_at(u)
            nrm = np.cross(tng, d); nrm *= np.sign(nrm @ dorsal_ref) or 1; nrm /= np.linalg.norm(nrm)
            V, F, _ = feather(p - nrm * 0.035 * i, d, ln, wd, nrm, droop=0.07)
            parts.append((V, F, lambda V, N, b=p, d=d, l=ln: feather_col(V, b, d, l, 'flight')))
        # 덮깃 세 줄: 이끼빛
        for row, (ln, wd, off, n) in enumerate([(4.6, 1.05, 0.25, 22), (3.0, 0.9, 0.42, 20), (1.8, 0.75, 0.58, 16)]):
            for i in range(n):
                u = 0.04 + 0.86 * i / (n - 1)
                p, tng = at(u)
                d = dir_at(u)
                nrm = np.cross(tng, d); nrm *= np.sign(nrm @ dorsal_ref) or 1; nrm /= np.linalg.norm(nrm)
                l2 = ln * (1.1 - 0.45 * u)
                V, F, _ = feather(p + nrm * off - d * 0.2 * row, d, l2, wd, nrm, droop=0.05, thick=0.09)
                parts.append((V, F, lambda V, N, b=p, d=d, l=l2: feather_col(V, b, d, l, 'covert')))
        # 어깨를 덮는 이끼
        for k in range(5):
            p, _ = at(k * 0.07)
            parts.append((*blob(p + np.array([-0.2, 0.7, 0.1]), (1.4 - k * 0.12, 0.8, 1.3 - k * 0.1), seed=500 + k + s, rough=0.35, freq=2.2, res=(14, 10)), moss_col(500 + k)))
        for V, F, col in parts:
            if s < 0:
                V, F = mirror(V, F)
            sc.add(V, F, (lambda V, N, c=col: c(V * np.array([s, 1, 1]), N)) if callable(col) else col)


def tail(sc):
    # 깃털 꼬리: 사슴 엉덩이 끝에 부채처럼 펼쳐져 늘어진다
    root = np.array([0, 13.8, -10.1])
    for i in range(7):
        a = (i - 3) / 3
        dirn = np.array([a * 0.3, -0.75, -0.6])
        ln = 5.0 - abs(a) * 1.2
        V, F, _ = feather(root + np.array([a * 0.45, 0.04 * abs(a), 0]), dirn, ln, 0.8, (0, 0.75, -0.65), droop=0.22)
        sc.add(V, F, lambda V, N, b=root, d=dirn, l=ln: feather_col(V, b, d, l, 'flight'))


def build():
    sc = Scene()
    body(sc); legs(sc); antlers(sc); wings(sc); tail(sc)
    # 땅: 안개 숲 이끼 바닥
    V, F = disk_ground(radius=140, seed=4, amp=0.15)
    nz = Noise(8, freq=0.08)
    sc.add(V, F, lambda V, N: mix((0.20, 0.27, 0.16), (0.30, 0.34, 0.22), np.clip(0.5 + nz(V), 0, 1)))
    return sc


LOOK = dict(sky=((0.46, 0.55, 0.52), (0.74, 0.80, 0.76)), sun=(-0.5, 0.78, 0.55), sun_col=(1.0, 0.96, 0.88),
            amb=0.5, fog=0.0, exposure=1.25, bloom=0.7)


def views(sc, W=720, H=640):
    tgt = np.array([0, 17.5, 0])
    d = 120
    cams = [
        ('앞', np.array([0, 21, d])),
        ('옆', np.array([d, 21, 0.0])),
        ('뒤', np.array([0, 21, -d])),
    ]
    out = []
    for name, eye in cams:
        sun = LOOK['sun'] if name != '뒤' else (0.5, 0.78, -0.55)
        im = render(sc, eye, tgt, W=W, H=H, ss=2, fov=24, **{**LOOK, 'sun': sun})
        out.append((name, im))
        print(name, flush=True)
    return out


def board(views_, path):
    F = 'C:/Windows/Fonts/malgun.ttf'; FB = 'C:/Windows/Fonts/malgunbd.ttf'
    ft, fs, fl = ImageFont.truetype(FB, 28), ImageFont.truetype(F, 17), ImageFont.truetype(FB, 22)
    W1, H1 = views_[0][1].size
    gap, top, bottom = 14, 70, 118
    B = Image.new('RGB', (gap + len(views_) * (W1 + gap), top + H1 + bottom), (28, 30, 34))
    d = ImageDraw.Draw(B)
    d.text((gap, 16), '이끼뿔 페리톤', font=ft, fill=(240, 236, 226))
    d.text((gap + d.textlength('이끼뿔 페리톤', font=ft) + 16, 26), '안개 숲 네임드 · 날짐승 · 3면도 시안', font=fs, fill=(170, 176, 186))
    for k, (name, im) in enumerate(views_):
        x = gap + k * (W1 + gap)
        B.paste(im, (x, top))
        d.text((x + 10, top + 8), name, font=fl, fill=(250, 246, 236))
    # 색 견본
    sw = [('가죽', HIDE), ('등줄', HIDE_DARK), ('배·점', BELLY), ('뿔', BONE), ('이끼', MOSS), ('지의류', LICHEN),
          ('덮깃', COVERT), ('날개깃', FLIGHT), ('깃 끝', FLIGHT_TIP), ('눈·버섯', GLOW)]
    y = top + H1 + 16
    for i, (n, c) in enumerate(sw):
        x = gap + i * 112
        d.rectangle([x, y, x + 28, y + 28], fill=tuple(int(v * 255) for v in c), outline=(80, 84, 90))
        d.text((x + 36, y + 3), n, font=fs, fill=(210, 214, 220))
    notes = ('사슴 몸 + 앞으로 굽는 큰 가지뿔(이끼 덩이·늘어진 지의류·빛 버섯) + 이끼빛 덮깃의 새 날개 + 부채꼴 깃털 꼬리. '
             '옆구리 흰 점, 엉덩이 흰 반점, 목덜미 이끼 갈기, 빛나는 초록 눈.')
    d.text((gap, y + 46), notes, font=fs, fill=(190, 196, 204))
    B.save(path)
    return B


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    os.makedirs(out, exist_ok=True)
    sc = build()
    vs = views(sc)
    for name, im in vs:
        im.save(os.path.join(out, {'앞': 'Front', '옆': 'Side', '뒤': 'Back'}[name] + '.png'))
    board(vs, os.path.join(out, 'Turnaround.png'))
