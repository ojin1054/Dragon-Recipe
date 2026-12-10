"""작은 소프트웨어 렌더러: 매끈한 메시(블롭·관·회전체)를 만들고 그림자·안개·빛번짐까지 넣어 그린다."""
import math
import numpy as np
from PIL import Image, ImageFilter

# ───────────────────────── 노이즈 ─────────────────────────
class Noise:
    def __init__(self, seed, octaves=5, freq=0.35):
        rng = np.random.default_rng(seed)
        ks, amps, ph = [], [], []
        for o in range(octaves):
            for _ in range(6):
                d = rng.normal(size=3); d /= np.linalg.norm(d)
                ks.append(d * freq * (2.0 ** o) * (0.8 + 0.4 * rng.random()))
                amps.append(0.5 ** o / 6 * 2.0)
                ph.append(rng.random() * 6.283)
        self.k = np.array(ks); self.a = np.array(amps); self.p = np.array(ph)

    def __call__(self, P):
        return (np.sin(P @ self.k.T + self.p) * self.a).sum(1)


def srgb(c):
    return np.asarray(c, float)


# ───────────────────────── 메시 묶음 ─────────────────────────
class Scene:
    def __init__(self):
        self.parts = []

    def add(self, V, F, col, emis=0.0, spec=0.0, shadow=True):
        V = np.asarray(V, float); F = np.asarray(F, int)
        a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
        if np.einsum('ij,ij->i', a, np.cross(b, c)).sum() < 0:
            F = F[:, ::-1].copy()
        N = smooth_normals(V, F)
        n = len(V)
        C = np.broadcast_to(np.asarray(col(V, N) if callable(col) else col, float), (n, 3)).copy()
        if callable(emis):
            E = emis(V, N)
        else:
            E = np.broadcast_to(np.asarray(emis, float) * np.ones(3) if np.ndim(emis) == 0 else np.asarray(emis, float), (n, 3)).copy()
            if np.ndim(emis) == 0:
                E = C * emis
        S = np.full((n, 1), spec)
        self.parts.append((V, F, N, C, np.asarray(E, float), S, shadow))


def smooth_normals(V, F):
    key = np.round(V * 400).astype(np.int64)
    _, inv = np.unique(key, axis=0, return_inverse=True)
    inv = inv.ravel()
    a, b, c = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    fn = np.cross(b - a, c - a)
    acc = np.zeros((inv.max() + 1, 3))
    for k in range(3):
        np.add.at(acc, inv[F[:, k]], fn)
    N = acc[inv]
    N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
    return N


def grid_faces(rows, cols, wrap=True, off=0):
    F = []
    cc = cols if wrap else cols - 1
    for i in range(rows - 1):
        for j in range(cc):
            a = off + i * cols + j
            b = off + i * cols + (j + 1) % cols
            c = off + (i + 1) * cols + j
            d = off + (i + 1) * cols + (j + 1) % cols
            F += [(a, c, b), (b, c, d)]
    return F


def rot_y(deg):
    r = math.radians(deg); c, s = math.cos(r), math.sin(r)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rot_x(deg):
    r = math.radians(deg); c, s = math.cos(r), math.sin(r)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def rot_z(deg):
    r = math.radians(deg); c, s = math.cos(r), math.sin(r)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


# ───────────────────────── 형태 ─────────────────────────
def blob(center, radii, seed=0, rough=0.22, res=(30, 18), R=None, flat=None, freq=1.0, squash_top=0.0):
    """노이즈로 다듬은 둥근 덩이 (바위·언덕·알). flat = 이 높이 아래는 눌러 평평하게"""
    nu, nv = res
    u = np.linspace(0, 2 * np.pi, nu, endpoint=False)
    v = np.linspace(0, np.pi, nv + 1)[1:-1]
    uu, vv = np.meshgrid(u, v)
    D = np.stack([np.sin(vv) * np.cos(uu), np.cos(vv), np.sin(vv) * np.sin(uu)], -1).reshape(-1, 3)
    D = np.vstack([D, [0, 1, 0], [0, -1, 0]])
    nz = Noise(seed, freq=freq * 1.6)
    d = 1 + rough * nz(D * 1.0)
    if squash_top:
        d *= 1 - squash_top * np.clip(D[:, 1], 0, 1) ** 2
    P = D * d[:, None] * np.asarray(radii, float)
    if R is not None:
        P = P @ np.asarray(R).T
    P = P + np.asarray(center, float)
    if flat is not None:
        P[:, 1] = np.maximum(P[:, 1], flat)
    rows = nv - 1
    F = grid_faces(rows + 0, nu) if rows > 0 else []
    F = grid_faces(nv - 1, nu)
    top, bot = len(D) - 2, len(D) - 1
    for j in range(nu):
        F.append((top, j, (j + 1) % nu))
        F.append((bot, (nv - 2) * nu + (j + 1) % nu, (nv - 2) * nu + j))
    return P, np.array(F)


def tube(P, R, sides=12, closed=False, rough=0.0, seed=0, freq=1.0):
    """경로를 따라 매끈한 관 (가지·뼈·뿌리·아치). R은 점마다 반지름"""
    P = np.asarray(P, float); n = len(P)
    R = np.broadcast_to(np.asarray(R, float), (n,)).copy()
    if closed:
        T = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    else:
        T = np.gradient(P, axis=0)
    T /= np.linalg.norm(T, axis=1, keepdims=True) + 1e-12
    a = np.array([0, 1, 0.]) if abs(T[0, 1]) < 0.9 else np.array([1, 0, 0.])
    Nn = np.cross(T[0], a); Nn /= np.linalg.norm(Nn)
    Ns, Bs = [], []
    for i in range(n):
        Nn = Nn - np.dot(Nn, T[i]) * T[i]; Nn /= np.linalg.norm(Nn) + 1e-12
        Ns.append(Nn); Bs.append(np.cross(T[i], Nn))
    Ns, Bs = np.array(Ns), np.array(Bs)
    ang = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    D = np.cos(ang)[None, :, None] * Ns[:, None, :] + np.sin(ang)[None, :, None] * Bs[:, None, :]
    V = P[:, None, :] + D * R[:, None, None]
    if rough:
        nz = Noise(seed, freq=freq)
        flatV = V.reshape(-1, 3)
        V = V + D * (rough * R[:, None, None]) * nz(flatV).reshape(n, sides, 1)
    V = V.reshape(-1, 3)
    F = grid_faces(n, sides)
    if closed:
        for j in range(sides):
            a_, b_ = (n - 1) * sides + j, (n - 1) * sides + (j + 1) % sides
            F += [(a_, j, b_), (b_, j, (j + 1) % sides)]
    else:
        V = np.vstack([V, P[0], P[-1]])
        c0, c1 = len(V) - 2, len(V) - 1
        for j in range(sides):
            F.append((c0, (j + 1) % sides, j))
            F.append((c1, (n - 1) * sides + j, (n - 1) * sides + (j + 1) % sides))
    return V, np.array(F)


def lathe(profile, sides=40, center=(0, 0, 0), rough=0.0, seed=0, freq=1.0, R=None, squarish=0.0):
    """(반지름, 높이) 단면을 돌려 만든 몸체 (기둥·탑·줄기·둥지 그릇)"""
    prof = np.asarray(profile, float); n = len(prof)
    ang = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    ca, sa = np.cos(ang), np.sin(ang)
    if squarish:
        # 모서리가 둥근 네모: 초타원
        pw = 2.0 / (2.0 + squarish * 8)
        ca = np.sign(ca) * np.abs(ca) ** pw; sa = np.sign(sa) * np.abs(sa) ** pw
    V = np.stack([prof[:, 0:1] * ca[None], np.repeat(prof[:, 1:2], sides, 1), prof[:, 0:1] * sa[None]], -1).reshape(-1, 3)
    if rough:
        nz = Noise(seed, freq=freq)
        radial = np.stack([np.tile(ca, n), np.zeros(n * sides), np.tile(sa, n)], -1)
        V = V + radial * (rough * nz(V))[:, None] * np.repeat(prof[:, 0], sides)[:, None]
    F = grid_faces(n, sides)
    V = np.vstack([V, [0, prof[0, 1], 0], [0, prof[-1, 1], 0]])
    c0, c1 = len(V) - 2, len(V) - 1
    for j in range(sides):
        F.append((c0, (j + 1) % sides, j))
        F.append((c1, (n - 1) * sides + j, (n - 1) * sides + (j + 1) % sides))
    if R is not None:
        V = V @ np.asarray(R).T
    return V + np.asarray(center, float), np.array(F)


def disk_ground(radius=160, rings=48, sides=120, seed=1, amp=0.6, hole=None):
    r = (np.linspace(0, 1, rings) ** 1.6) * radius
    ang = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    V = np.stack([r[:, None] * np.cos(ang)[None], np.zeros((rings, sides)), r[:, None] * np.sin(ang)[None]], -1).reshape(-1, 3)
    nz = Noise(seed, freq=0.05)
    V[:, 1] = amp * nz(V) * np.clip(np.linalg.norm(V[:, [0, 2]], axis=1) / 25, 0.15, 1)
    return V, np.array(grid_faces(rings, sides))


def arc(p0, p1, height, n=24, lateral=None):
    """두 점을 잇는 휘어진 경로"""
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    t = np.linspace(0, 1, n)[:, None]
    P = p0 * (1 - t) + p1 * t
    P[:, 1] += height * np.sin(np.pi * t[:, 0])
    if lateral is not None:
        P += np.asarray(lateral, float) * np.sin(np.pi * t)
    return P


# ───────────────────────── 렌더 ─────────────────────────
def look_at(eye, target):
    eye, target = np.asarray(eye, float), np.asarray(target, float)
    f = target - eye; f /= np.linalg.norm(f)
    r = np.cross(f, [0, 1, 0]); r /= np.linalg.norm(r)
    u = np.cross(r, f)
    return eye, r, u, f


def _raster(S, Z, A, W, H, zbuf, abuf):
    """S: (M,3,2) 화면 좌표, Z: (M,3) 깊이, A: (M,3,K) 속성 (없으면 None → 깊이만)"""
    for t in range(len(S)):
        (x0, y0), (x1, y1), (x2, y2) = S[t]
        minx = max(int(math.floor(min(x0, x1, x2))), 0); maxx = min(int(math.ceil(max(x0, x1, x2))), W - 1)
        miny = max(int(math.floor(min(y0, y1, y2))), 0); maxy = min(int(math.ceil(max(y0, y1, y2))), H - 1)
        if minx > maxx or miny > maxy:
            continue
        area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(area) < 1e-9:
            continue
        xs = np.arange(minx, maxx + 1) + 0.5; ys = np.arange(miny, maxy + 1) + 0.5
        X, Y = np.meshgrid(xs, ys)
        w0 = ((x1 - X) * (y2 - Y) - (x2 - X) * (y1 - Y)) / area
        w1 = ((x2 - X) * (y0 - Y) - (x0 - X) * (y2 - Y)) / area
        w2 = 1 - w0 - w1
        m = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
        if not m.any():
            continue
        z = w0 * Z[t, 0] + w1 * Z[t, 1] + w2 * Z[t, 2]
        sub = zbuf[miny:maxy + 1, minx:maxx + 1]
        m &= z < sub
        if not m.any():
            continue
        sub[m] = z[m]
        if A is not None:
            asub = abuf[miny:maxy + 1, minx:maxx + 1]
            asub[m] = w0[m, None] * A[t, 0] + w1[m, None] * A[t, 1] + w2[m, None] * A[t, 2]


def render(scene, eye, target, W=520, H=380, ss=2, fov=40, sun=(-0.55, 0.72, 0.42), sky=((0.62, 0.74, 0.88), (0.86, 0.9, 0.94)),
           sun_col=(1.0, 0.95, 0.85), amb=0.42, ground_bounce=(0.35, 0.33, 0.28), fog=0.006, fog_col=None, exposure=1.15, bloom=1.0,
           night=False):
    W2, H2 = W * ss, H * ss
    eye, r, u, f = look_at(eye, target)
    V = np.vstack([p[0] for p in scene.parts])
    off = 0; Fs, Ns, Cs, Es, Ss, shadowF = [], [], [], [], [], []
    for (Vp, Fp, Np, Cp, Ep, Sp, sh) in scene.parts:
        Fs.append(Fp + off); Ns.append(Np); Cs.append(Cp); Es.append(Ep); Ss.append(Sp)
        if sh:
            shadowF.append(Fp + off)
        off += len(Vp)
    F = np.vstack(Fs); N = np.vstack(Ns); C = np.vstack(Cs) ** 2.2; E = np.vstack(Es) ** 2.2; Sp = np.vstack(Ss)
    # 카메라 투영
    rel = V - eye
    xc, yc, zc = rel @ r, rel @ u, rel @ f
    fpx = 0.5 * H2 / math.tan(math.radians(fov) / 2)
    zc_s = np.maximum(zc, 0.1)
    sx = W2 / 2 + xc / zc_s * fpx; sy = H2 / 2 - yc / zc_s * fpx
    keep = (zc[F] > 0.5).all(1)
    Fk = F[keep]
    S = np.stack([sx, sy], -1)[Fk]; Z = zc[Fk]
    attrs = np.hstack([V, N, C, E, Sp])
    A = attrs[Fk]
    zbuf = np.full((H2, W2), np.inf); abuf = np.zeros((H2, W2, attrs.shape[1]))
    _raster(S, Z, A, W2, H2, zbuf, abuf)

    # 그림자 지도 (태양 방향 직교 투영)
    L = np.asarray(sun, float); L /= np.linalg.norm(L)
    lr = np.cross(L, [0, 1, 0.0001]); lr /= np.linalg.norm(lr); lu = np.cross(lr, L)
    SM = 2048
    Fsh = np.vstack(shadowF)
    tgt = np.asarray(target, float)
    lx, ly, lz = (V - tgt) @ lr, (V - tgt) @ lu, -(V - tgt) @ L
    ext = 75.0
    scale = SM / (2 * ext)
    ssx = (lx + ext) * scale; ssy = (ext - ly) * scale
    sbuf = np.full((SM, SM), np.inf)
    _raster(np.stack([ssx, ssy], -1)[Fsh], lz[Fsh], None, SM, SM, sbuf, None)

    hit = np.isfinite(zbuf)
    P = abuf[..., 0:3]; Nrm = abuf[..., 3:6]; Alb = abuf[..., 6:9]; Em = abuf[..., 9:12]; Spec = abuf[..., 12]
    Nrm = Nrm / (np.linalg.norm(Nrm, axis=-1, keepdims=True) + 1e-9)
    Vd = eye - P; Vd /= np.linalg.norm(Vd, axis=-1, keepdims=True) + 1e-9
    flip = (Nrm * Vd).sum(-1) < 0
    Nrm[flip] *= -1
    # 그림자 판정 (PCF)
    q = P - tgt
    px = ((q @ lr) + ext) * scale; py = (ext - (q @ lu)) * scale; pz = -(q @ L)
    shadow = np.zeros(zbuf.shape)
    taps = [(-1.5, -1.5), (0, -1.5), (1.5, -1.5), (-1.5, 0), (0, 0), (1.5, 0), (-1.5, 1.5), (0, 1.5), (1.5, 1.5)]
    for dx, dy in taps:
        ix = np.clip((px + dx).astype(int), 0, SM - 1); iy = np.clip((py + dy).astype(int), 0, SM - 1)
        shadow += (pz - 0.35 > sbuf[iy, ix])
    lit = 1 - shadow / len(taps)
    ndl = np.clip((Nrm * L).sum(-1), 0, 1)
    sky_top, sky_hor = np.asarray(sky[0]) ** 2.2, np.asarray(sky[1]) ** 2.2
    gb = np.asarray(ground_bounce) ** 2.2
    hemi = Nrm[..., 1:2] * 0.5 + 0.5
    ambient = (gb * (1 - hemi) + sky_top * hemi) * amb
    # 오목한 곳은 어둡게 (아래를 향한 면, 땅 가까운 곳)
    occl = np.clip(0.55 + 0.45 * hemi[..., 0] + 0.02 * np.clip(P[..., 1], 0, 10), 0, 1.0)[..., None]
    col = Alb * (np.asarray(sun_col) ** 2.2 * (ndl * lit)[..., None] * 1.7 + ambient * occl)
    # 물: 하늘을 비춘다
    fres = (0.08 + 0.9 * (1 - np.clip((Nrm * Vd).sum(-1), 0, 1)) ** 4)[..., None] * Spec[..., None]
    H_ = Vd + L; H_ /= np.linalg.norm(H_, axis=-1, keepdims=True) + 1e-9
    glint = (np.clip((Nrm * H_).sum(-1), 0, 1) ** 120 * 3.0 * lit)[..., None] * Spec[..., None]
    col = col * (1 - fres) + sky_hor * fres + glint * np.asarray(sun_col)
    col = col + Em
    # 안개
    dist = np.linalg.norm(P - eye, axis=-1)
    fc = np.asarray(fog_col if fog_col else sky[1]) ** 2.2
    fa = (1 - np.exp(-np.maximum(dist - 25, 0) * fog))[..., None]
    col = col * (1 - fa) + fc * fa
    # 하늘
    yy = np.linspace(0, 1, H2)[:, None, None]
    skyimg = sky_top * (1 - yy) + sky_hor * yy
    skyimg = np.broadcast_to(skyimg, (H2, W2, 3))
    img = np.where(hit[..., None], col, skyimg)
    # 빛번짐
    if bloom:
        em = np.where(hit[..., None], Em, 0) * (1 - fa * 0.5)
        emimg = Image.fromarray(np.clip(em / 2 * 255, 0, 255).astype(np.uint8))
        b1 = np.asarray(emimg.filter(ImageFilter.GaussianBlur(6 * ss)), float) / 255 * 2
        b2 = np.asarray(emimg.filter(ImageFilter.GaussianBlur(22 * ss)), float) / 255 * 2
        img = img + (b1 * 0.9 + b2 * 1.1) * bloom
    img = img * exposure
    img = img / (1 + img * 0.35)  # 부드러운 톤 매핑
    img = np.clip(img, 0, 1) ** (1 / 2.2)
    out = Image.fromarray((img * 255).astype(np.uint8))
    return out.resize((W, H), Image.LANCZOS)
