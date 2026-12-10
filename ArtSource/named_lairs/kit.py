"""거처 시안용 부품: 바위·둥지·나무·수정·뼈·기둥·굴 입구"""
import math
import numpy as np
from geo import *


def mix(a, b, t):
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.asarray(t, float)
    if t.ndim:
        t = t[:, None]
    return a * (1 - t) + b * t


def rock_col(base, top=None, seed=0, var=0.12, top_amt=0.8, top_sharp=3.0, dark=None):
    """바위 색: 얼룩 + 위를 본 면에 이끼/풀/눈 (top)"""
    nz = Noise(seed + 77, freq=0.6)
    def f(V, N):
        c = mix(base, dark if dark is not None else np.asarray(base) * 0.6, np.clip(0.5 + nz(V) * 1.4, 0, 1) * 0.6)
        c = c * (1 + var * Noise(seed + 9, freq=2.0)(V)[:, None])
        if top is not None:
            t = np.clip((N[:, 1] - 0.35) * top_sharp, 0, 1) * top_amt
            t = t * np.clip(0.6 + nz(V * 1.7) * 1.5, 0, 1)
            c = mix(c, top, t)
        return np.clip(c, 0, 1)
    return f


def ground_col(base, alt, seed=3, scale=0.04):
    nz = Noise(seed, freq=scale)
    nz2 = Noise(seed + 1, freq=scale * 6)
    def f(V, N):
        t = np.clip(0.5 + nz(V) * 1.2 + nz2(V) * 0.3, 0, 1)
        return mix(base, alt, t)
    return f


def add_ground(sc, base, alt, seed=3, amp=0.5, spec=0.0):
    V, F = disk_ground(seed=seed, amp=amp)
    sc.add(V, F, ground_col(base, alt, seed), spec=spec)


def add_rock(sc, c, radii, seed, col, top=None, rough=0.25, yaw=0, tilt=0, res=None, flat=None, freq=1.0, top_amt=0.8, squash_top=0.0):
    if res is None:
        big = max(radii)
        res = (56, 32) if big > 8 else (40, 24) if big > 3 else (24, 14)
    V, F = blob(c, radii, seed=seed, rough=rough, res=res, R=rot_y(yaw) @ rot_x(tilt), flat=flat, freq=freq, squash_top=squash_top)
    sc.add(V, F, rock_col(col, top, seed, top_amt=top_amt))


def add_boulders(sc, center, ring_r, count, seed, col, top=None, size=(0.8, 2.2), spread=0.6):
    rng = np.random.default_rng(seed)
    for i in range(count):
        a = rng.random() * 2 * np.pi
        rr = ring_r * (1 + (rng.random() - 0.5) * spread)
        s = size[0] + rng.random() * (size[1] - size[0])
        c = np.asarray(center) + [math.cos(a) * rr, s * 0.25, math.sin(a) * rr]
        add_rock(sc, c, (s, s * 0.7, s * 0.85), seed * 31 + i, col, top, rough=0.3, yaw=rng.random() * 360, res=(18, 12))


def add_cave_mouth(sc, c, w, h, facing_deg, depth=1.0, glow=None, col=(0.04, 0.035, 0.03)):
    """바위 면에 박힌 어두운 굴 입구 (가장자리가 둥근 납작한 덩이). glow면 안쪽에서 은은히 빛남"""
    R = rot_y(facing_deg)
    V, F = blob((0, 0, 0), (w, h, depth), seed=11, rough=0.06, res=(36, 20))
    V = V @ R.T + np.asarray(c, float)
    if glow is None:
        sc.add(V, F, col, shadow=False)
    else:
        g = np.asarray(glow, float)
        cc = np.asarray(c, float)
        def em(Vv, N):
            d = np.linalg.norm((Vv - cc) / [w, h, w], axis=1)
            return np.clip(1 - d, 0, 1)[:, None] ** 1.5 * g
        sc.add(V, F, col, emis=em, shadow=False)


def add_twig_nest(sc, c, R, seed, col=(0.45, 0.33, 0.2), lining=(0.7, 0.6, 0.45), twigs=70, height=1.4, thick=0.11, eggs=0, egg_col=(0.85, 0.82, 0.75), egg_size=0.9):
    """가지를 엮은 둥지: 테두리를 따라 휘어 감긴 가지 여러 개 + 안쪽 깔개"""
    rng = np.random.default_rng(seed)
    c = np.asarray(c, float)
    # 그릇 (안쪽 깔개)
    prof = [(R * 0.05, 0.05), (R * 0.55, 0.15), (R * 0.85, height * 0.45), (R * 0.98, height * 0.8), (R * 0.9, height * 0.85), (R * 0.6, height * 0.4), (R * 0.05, height * 0.3)]
    V, F = lathe(prof, sides=48, center=c, rough=0.06, seed=seed)
    sc.add(V, F, rock_col(lining, None, seed, var=0.2))
    for i in range(twigs):
        a0 = rng.random() * 2 * np.pi
        span = 0.6 + rng.random() * 1.2
        rr = R * (0.85 + rng.random() * 0.25)
        yb = height * (0.15 + rng.random() * 0.75)
        tilt = (rng.random() - 0.5) * 0.9
        t = np.linspace(0, 1, 14)
        a = a0 + span * t
        y = yb + tilt * (t - 0.5) * height + np.sin(t * np.pi) * 0.15
        r_ = rr + np.sin(t * 3 + i) * 0.12
        P = np.stack([np.cos(a) * r_, y, np.sin(a) * r_], -1) + c
        tk = thick * (0.6 + rng.random() * 0.8)
        Rr = tk * (1 - 0.6 * np.abs(t - 0.4))
        V, F = tube(P, Rr, sides=6)
        shade = 0.75 + rng.random() * 0.5
        sc.add(V, F, np.clip(np.asarray(col) * shade, 0, 1))
    for k in range(eggs):
        a = k / max(eggs, 1) * 2 * np.pi + 0.4
        p = c + [math.cos(a) * R * 0.3, height * 0.55 + egg_size * 0.5, math.sin(a) * R * 0.3]
        V, F = blob(p, (egg_size * 0.75, egg_size, egg_size * 0.75), seed=seed + k, rough=0.02, res=(20, 14), R=rot_z(20 + k * 30) @ rot_y(k * 70))
        sc.add(V, F, rock_col(egg_col, None, seed + k, var=0.08))


def add_tree(sc, base, height, seed, bark=(0.32, 0.24, 0.17), leaf=(0.25, 0.42, 0.2), canopy=True, trunk_r=1.2, branches=6, bend=0.0, leaf_glow=0.0, dead=False, spread=1.0):
    rng = np.random.default_rng(seed)
    base = np.asarray(base, float)
    t = np.linspace(0, 1, 18)
    P = base + np.stack([np.sin(t * 2.2) * bend, t * height, np.cos(t * 1.7) * bend * 0.5], -1)
    R = trunk_r * (1.0 - 0.65 * t) * (1 + 0.6 * np.exp(-t * 14))
    V, F = tube(P, R, sides=16, rough=0.12, seed=seed, freq=0.8)
    sc.add(V, F, rock_col(bark, None, seed, var=0.18))
    # 뿌리
    for k in range(5):
        a = k / 5 * 2 * np.pi + rng.random()
        d = np.array([math.cos(a), 0, math.sin(a)])
        Pr = np.array([base + [0, 1.2, 0], base + d * trunk_r * 1.2 + [0, 0.5, 0], base + d * trunk_r * 2.4 + [0, -0.2, 0]])
        Pr = np.array([Pr[0] * (1 - s) ** 2 + Pr[1] * 2 * s * (1 - s) + Pr[2] * s * s for s in np.linspace(0, 1, 10)])
        V, F = tube(Pr, np.linspace(trunk_r * 0.45, 0.08, 10), sides=10)
        sc.add(V, F, rock_col(bark, None, seed + k, var=0.18))
    tips = []
    for k in range(branches):
        h0 = 0.45 + 0.5 * (k / max(branches - 1, 1))
        o = P[int(h0 * 17)]
        a = k * 2.4 + rng.random()
        d = np.array([math.cos(a), 0.55 + rng.random() * 0.5, math.sin(a)])
        L = height * (0.32 + rng.random() * 0.18) * spread * (1.1 - h0 * 0.5)
        s = np.linspace(0, 1, 12)[:, None]
        Pb = o + d * L * s + np.array([0, -0.15 * L, 0]) * s ** 2
        V, F = tube(Pb, np.linspace(trunk_r * 0.4 * (1.1 - h0), 0.06, 12), sides=8)
        sc.add(V, F, rock_col(bark, None, seed + 50 + k, var=0.18))
        tips.append(Pb[-1])
        if dead:
            for j in range(2):
                q = Pb[7]
                d2 = d + np.array([rng.random() - 0.5, 0.4, rng.random() - 0.5])
                Pc = q + d2 * L * 0.4 * s
                V, F = tube(Pc, np.linspace(0.12, 0.03, 12), sides=6)
                sc.add(V, F, rock_col(bark, None, seed + 90 + k, var=0.18))
    if canopy and not dead:
        tips.append(P[-1])
        for k, tp in enumerate(tips):
            s = height * (0.16 + rng.random() * 0.06)
            V, F = blob(tp + [0, s * 0.25, 0], (s * 1.2, s * 0.8, s * 1.1), seed=seed * 7 + k, rough=0.3, res=(26, 16), freq=1.5)
            sc.add(V, F, rock_col(leaf, np.asarray(leaf) * 1.35, seed + k, var=0.25, top_amt=0.5), emis=leaf_glow)
    return P


def add_crystal(sc, c, h, r, seed, color, glow=1.2, tilt=(0, 0)):
    prof = [(r * 0.8, 0), (r, h * 0.15), (r * 0.92, h * 0.7), (r * 0.45, h * 0.9), (0.02, h)]
    V, F = lathe(prof, sides=7, center=(0, 0, 0))
    V = V @ (rot_y(seed * 47) @ rot_x(tilt[0]) @ rot_z(tilt[1])).T + np.asarray(c, float)
    col = np.asarray(color, float)
    sc.add(V, F, np.clip(col * 0.7 + 0.25, 0, 1), emis=lambda Vv, N: np.clip(col * glow * (0.4 + 0.6 * ((Vv[:, 1] - c[1]) / h)[:, None]), 0, 3), spec=0.3)


def add_crystal_cluster(sc, c, n, seed, color, size=1.0, glow=1.2):
    rng = np.random.default_rng(seed)
    c = np.asarray(c, float)
    for i in range(n):
        a = rng.random() * 2 * np.pi; d = rng.random() * size * 0.8
        h = size * (1.2 + rng.random() * 1.8) * (1.4 if i == 0 else 1)
        add_crystal(sc, c + [math.cos(a) * d, -0.2, math.sin(a) * d], h, size * (0.2 + rng.random() * 0.15), seed * 10 + i, color, glow,
                    tilt=((rng.random() - 0.5) * 50 if i else 0, (rng.random() - 0.5) * 50 if i else 0))


def add_bone(sc, p0, p1, r, col=(0.86, 0.82, 0.72), bend=0.0, seed=0):
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    s = np.linspace(0, 1, 16)
    P = p0[None] * (1 - s[:, None]) + p1[None] * s[:, None]
    P[:, 1] += np.sin(np.pi * s) * bend
    R = r * (0.65 + 0.8 * (np.exp(-((s - 0) / 0.08) ** 2) + np.exp(-((s - 1) / 0.08) ** 2)))
    V, F = tube(P, R, sides=10)
    sc.add(V, F, rock_col(col, None, seed, var=0.08))


def add_horn(sc, base, direction, length, r, curl=0.6, col=(0.85, 0.8, 0.68), side=(1, 0, 0)):
    base = np.asarray(base, float); d = np.asarray(direction, float); d /= np.linalg.norm(d)
    sd = np.asarray(side, float)
    s = np.linspace(0, 1, 20)[:, None]
    P = base + d * length * s + sd * length * curl * s ** 2
    V, F = tube(P, r * (1 - s[:, 0] * 0.95), sides=10)
    sc.add(V, F, rock_col(col, None, 5, var=0.1))


def add_column(sc, c, h, r, seed, col, broken=0.0, fluted=False, top_glow=None):
    prof = [(r * 1.45, 0), (r * 1.45, r * 0.5), (r * 1.15, r * 0.75), (r, r * 1.1)]
    top = h * (1 - broken)
    for k in range(1, 9):
        prof.append((r * (1 - 0.08 * k / 8), r * 1.1 + (top - r * 1.1 - (0 if broken else r * 1.2)) * k / 8))
    if not broken:
        prof += [(r * 1.2, h - r * 0.8), (r * 1.55, h - r * 0.35), (r * 1.55, h), (r * 0.3, h + 0.02)]
    else:
        prof += [(r * 0.85, top + r * 0.3), (r * 0.3, top + r * 0.6)]
    V, F = lathe(prof, sides=28, center=c, rough=0.08 if broken else 0.03, seed=seed, freq=1.2)
    if broken:
        # 꺾인 윗면: 노이즈로 들쭉날쭉
        topmask = V[:, 1] > c[1] + top - r * 0.2
        V[topmask, 1] += Noise(seed, freq=1.5)(V[topmask]) * r * 1.5
    sc.add(V, F, rock_col(col, None, seed, var=0.1))


def add_bowl_fire(sc, c, r, color=(1.0, 0.55, 0.18), bowl=(0.25, 0.22, 0.2)):
    prof = [(0.05, 0), (r * 0.4, 0.05), (r * 0.35, r * 0.9), (r * 0.8, r * 1.3), (r * 1.1, r * 1.9), (r * 1.0, r * 2.0), (r * 0.6, r * 1.6), (0.05, r * 1.5)]
    V, F = lathe(prof, sides=24, center=c)
    sc.add(V, F, bowl)
    for k in range(3):
        V, F = blob(np.asarray(c) + [0, r * (2.1 + k * 0.5), 0], (r * (0.8 - k * 0.2), r * (0.7 + k * 0.1), r * (0.8 - k * 0.2)), seed=k, rough=0.25, res=(16, 10))
        sc.add(V, F, (1, 0.8, 0.4), emis=lambda Vv, N, k=k: np.tile(np.asarray(color) * (2.5 - k * 0.5), (len(Vv), 1)), shadow=False)


def add_ring_path(sc, P, r, col, seed=0, rough=0.3, sides=14, closed=False, top=None, freq=1.0):
    V, F = tube(P, r, sides=sides, rough=rough, seed=seed, closed=closed, freq=freq)
    sc.add(V, F, rock_col(col, top, seed))


def add_feathers(sc, c, n, R, seed, col):
    rng = np.random.default_rng(seed)
    for i in range(n):
        a = rng.random() * 2 * np.pi; d = R * (0.3 + rng.random())
        p = np.asarray(c) + [math.cos(a) * d, 0.08, math.sin(a) * d]
        dir_ = np.array([math.cos(a + 1.3), 0.15, math.sin(a + 1.3)])
        s = np.linspace(0, 1, 10)[:, None]
        P = p + dir_ * 1.3 * s + np.array([0, 0.25, 0]) * np.sin(s * np.pi)
        V, F = tube(P, 0.16 * np.sin(np.pi * np.clip(s[:, 0], 0.05, 0.95)) + 0.02, sides=6)
        V[:, 1] = np.maximum(V[:, 1], p[1] - 0.02)
        sc.add(V, F, np.clip(np.asarray(col) * (0.8 + rng.random() * 0.4), 0, 1))


def add_water(sc, c, radius, col=(0.18, 0.32, 0.4), seed=5):
    V, F = disk_ground(radius=radius, rings=30, sides=96, seed=seed, amp=0.0)
    V[:, 1] = 0.0
    sc.add(V + np.asarray(c, float), F, col, spec=1.0, shadow=False)


def add_pointed_window(sc, c, w, h, facing_deg, col=(0.05, 0.05, 0.06)):
    """뾰족 아치 창: 아래는 곧고 위는 두 호가 만나 뾰족한 어두운 구멍 (벽에 얇게 붙인 판)"""
    pts = []
    rr = w * 1.4
    for t in np.linspace(0, 1, 16):
        a = np.radians(180 - t * 62)
        pts.append((w / 2 + rr * math.cos(a) + rr - w, h * 0.55 + rr * math.sin(a) * 0.95))
    right = [(x, y) for x, y in pts]
    left = [(-x, y) for x, y in reversed(pts)]
    outline = [(w / 2 - w, -h * 0.45 + 0), (w / 2, -h * 0.45)]
    outline = [(-w / 2, -h * 0.45), (w / 2, -h * 0.45)] + [(-x, y) for x, y in pts] [::-1][:0]
    ring = [(-w / 2, -h * 0.45), (w / 2, -h * 0.45), (w / 2, h * 0.55)] + [(-x, y) for x, y in pts][::-1][1:] + [(x, y) for x, y in pts][1:] + [(-w / 2, h * 0.55)]
    ring = np.array(ring)
    n = len(ring)
    V = [(0, 0.05, 0)] + [(x, y, 0) for x, y in ring]
    F = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    V = np.array(V, float)
    back = V.copy(); back[:, 2] -= 0.4
    V2 = np.vstack([V, back])
    F2 = F + [(a + n + 1, c_ + n + 1, b) for (a, b, c_) in [(f[0], f[1], f[2]) for f in F]]
    F2 = F + [(f[0] + n + 1, f[2] + n + 1, f[1] + n + 1) for f in F]
    for i in range(n):
        a, b = 1 + i, 1 + (i + 1) % n
        F2 += [(a, a + n + 1, b), (b, a + n + 1, b + n + 1)]
    V2 = V2 @ rot_y(facing_deg).T + np.asarray(c, float)
    sc.add(V2, np.array(F2), col, shadow=False)
