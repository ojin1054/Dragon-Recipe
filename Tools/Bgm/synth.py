"""작은 합성 엔진: 음표를 배열로 만들어 스테레오 버퍼에 얹고, 리버브를 걸고, 끊김 없이 반복되게 꼬리를 앞에 접는다."""
import numpy as np
import wave

SR = 44100
rng = np.random.default_rng(7)


def mtof(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def tarr(dur):
    return np.arange(int(dur * SR)) / SR


def lowpass(x, k):
    if k <= 1:
        return x
    return np.convolve(x, np.ones(k) / k, mode="same")


def adsr(n, a, d, s, r, hold):
    """hold: 소리를 누르고 있는 시간(초). 그 뒤 r초에 걸쳐 0"""
    t = np.arange(n) / SR
    e = np.ones(n) * s
    if a > 0:
        m = t < a
        e[m] = t[m] / a
    m = (t >= a) & (t < a + d)
    e[m] = 1 - (1 - s) * (t[m] - a) / max(d, 1e-6)
    rel = t >= hold
    lvl = np.interp(hold, t, e) if n else 0
    e[rel] = lvl * np.clip(1 - (t[rel] - hold) / max(r, 1e-6), 0, 1)
    return e


def additive(f, dur, amps, decays=None, detune=0.0, vib=0.0, vib_rate=5.0, vib_delay=0.25, phase_rand=True):
    t = tarr(dur)
    out = np.zeros_like(t)
    vibr = 1 + vib * np.sin(2 * np.pi * vib_rate * t) * np.clip((t - vib_delay) / 0.3, 0, 1)
    ph_base = 2 * np.pi * np.cumsum(f * (1 + detune) * vibr) / SR
    for k, a in enumerate(amps, start=1):
        if f * k > SR / 2 - 500 or a == 0:
            continue
        ph = rng.uniform(0, 2 * np.pi) if phase_rand else 0
        s = a * np.sin(k * ph_base + ph)
        if decays is not None:
            s *= np.exp(-t * decays[k - 1])
        out += s
    return out


# ───────── 악기 ─────────

def pluck(m, dur, bright=1.0, ring=1.6, base_decay=1.2):
    f = mtof(m)
    n = 14
    amps = [(1.0 / k) * (bright ** (k - 1)) * (1 if k % 7 else 0.3) for k in range(1, n + 1)]
    dec = [base_decay * (1 + 0.55 * (k - 1)) for k in range(1, n + 1)]
    x = additive(f, dur + ring, amps, dec)
    e = adsr(len(x), 0.004, 0, 1, 0.25, dur + ring - 0.25)
    return x * e


def harp(m, dur):
    return pluck(m, dur, bright=0.55, ring=2.4, base_decay=0.8)


def guitar(m, dur):
    return pluck(m, dur, bright=0.7, ring=1.4, base_decay=1.4)


def pizz(m, dur):
    return pluck(m, 0.05, bright=0.5, ring=0.5, base_decay=6)


def flute(m, dur, bright=0.25):
    f = mtof(m)
    x = additive(f, dur + 0.3, [1, bright, bright * 0.4, bright * 0.15], vib=0.004, vib_rate=5.2)
    noise = lowpass(rng.standard_normal(len(x)), 6) * 0.04
    x = x + noise * (0.5 + 0.5 * np.abs(np.sin(2 * np.pi * f * tarr(dur + 0.3))))
    return x * adsr(len(x), 0.07, 0.1, 0.85, 0.22, dur)


def whistle(m, dur):
    return flute(m, dur, bright=0.12) * 0.9


def bell(m, dur, partials=(1, 2.0, 3.01, 4.17), decay=2.2):
    f = mtof(m)
    t = tarr(dur + 2.5)
    x = np.zeros_like(t)
    for i, p in enumerate(partials):
        x += (0.6 ** i) * np.sin(2 * np.pi * f * p * t) * np.exp(-t * decay * (1 + 1.2 * i))
    return x * adsr(len(x), 0.002, 0, 1, 0.3, dur + 2.2)


def musicbox(m, dur):
    return bell(m, dur, partials=(1, 2.0, 5.4, 8.9), decay=1.6) * 0.8


def pad(m, dur, att=0.6, rel=0.9, harm=6, tilt=1.5):
    f = mtof(m)
    amps = [1.0 / k ** tilt for k in range(1, harm + 1)]
    x = sum(additive(f, dur + rel, amps, detune=d, vib=0.002, vib_rate=4.5 + d * 300) for d in (-0.004, 0, 0.0045)) / 3
    return x * adsr(len(x), att, 0.2, 0.9, rel, dur)


def strings(m, dur, att=0.12, rel=0.35):
    f = mtof(m)
    amps = [1.0 / k ** 1.1 for k in range(1, 11)]
    x = sum(additive(f, dur + rel, amps, detune=d, vib=0.005, vib_rate=5.5) for d in (-0.003, 0.003)) / 2
    x = lowpass(x, 3)
    return x * adsr(len(x), att, 0.1, 0.85, rel, dur)


def stacc(m, dur):
    """짧게 끊는 현악"""
    f = mtof(m)
    amps = [1.0 / k for k in range(1, 11)]
    x = additive(f, 0.35, amps)
    x = lowpass(x, 3)
    return x * adsr(len(x), 0.008, 0.08, 0.35, 0.08, min(dur, 0.18))


def horn(m, dur, rel=0.18):
    f = mtof(m)
    n = int((dur + rel) * SR)
    t = np.arange(n) / SR
    env = adsr(n, 0.07, 0.15, 0.8, rel, dur)
    x = np.zeros(n)
    ph = 2 * np.pi * np.cumsum(f * (1 + 0.003 * np.sin(2 * np.pi * 5 * t) * np.clip((t - 0.3) / 0.3, 0, 1))) / SR
    for k in range(1, 12):
        if f * k > SR / 2 - 500:
            break
        # 세게 불 때 위 배음이 열린다
        x += (1.0 / k ** 1.4) * (env ** (1 + 0.35 * (k - 1))) * np.sin(k * ph + rng.uniform(0, 6.28))
    return lowpass(x, 2)


def brass_stab(m, dur):
    return horn(m, min(dur, 0.16), rel=0.08)


# ───────── 타악기 ─────────

def taiko(vel=1.0):
    t = tarr(1.2)
    f = 55 + 70 * np.exp(-t * 18)
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 5.5)
    hit = lowpass(rng.standard_normal(len(t)), 8) * np.exp(-t * 45) * 0.6
    return (body + hit) * vel


def frame_drum(vel=1.0):
    t = tarr(0.6)
    f = 95 + 60 * np.exp(-t * 30)
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 11)
    hit = lowpass(rng.standard_normal(len(t)), 4) * np.exp(-t * 60) * 0.4
    return (body + hit) * vel


def snare(vel=1.0):
    t = tarr(0.4)
    tone = np.sin(2 * np.pi * 190 * t) * np.exp(-t * 25) * 0.5
    n = rng.standard_normal(len(t))
    n = n - lowpass(n, 6)
    return (tone + n * np.exp(-t * 16) * 0.8) * vel


def shaker(vel=1.0):
    t = tarr(0.12)
    n = rng.standard_normal(len(t))
    n = n - lowpass(n, 3)
    return n * np.exp(-t * 40) * np.clip(t / 0.01, 0, 1) * 0.3 * vel


def timpani(m, vel=1.0):
    f = mtof(m)
    t = tarr(2.0)
    x = sum((0.7 ** i) * np.sin(2 * np.pi * f * p * t) for i, p in enumerate((1, 1.5, 1.99, 2.44)))
    x *= np.exp(-t * 2.2)
    x += lowpass(rng.standard_normal(len(t)), 10) * np.exp(-t * 30) * 0.5
    return x * vel


# ───────── 곡 ─────────

class Song:
    def __init__(self, bpm, bars, beats_per_bar=4, tail=4.0):
        self.bpm = bpm
        self.beat = 60.0 / bpm
        self.length = bars * beats_per_bar * self.beat
        self.bpb = beats_per_bar
        self.buf = np.zeros((2, int((self.length + tail) * SR) + SR))

    def at(self, bar, beat):
        return (bar * self.bpb + beat) * self.beat

    def add(self, x, sec, gain=1.0, pan=0.0):
        i = int(sec * SR)
        if i < 0:
            return
        x = x[: self.buf.shape[1] - i]
        l = np.cos((pan + 1) * np.pi / 4)
        r = np.sin((pan + 1) * np.pi / 4)
        self.buf[0, i:i + len(x)] += x * gain * l * 1.414
        self.buf[1, i:i + len(x)] += x * gain * r * 1.414

    def note(self, inst, m, bar, beat, beats, gain=1.0, pan=0.0, humanize=0.008):
        sec = self.at(bar, beat) + rng.uniform(-humanize, humanize)
        self.add(inst(m, beats * self.beat), max(0, sec), gain, pan)

    def hit(self, inst, bar, beat, gain=1.0, pan=0.0, vel=1.0):
        self.add(inst(vel), self.at(bar, beat) + rng.uniform(-0.004, 0.004), gain, pan)

    def render(self, path, wet=0.22, rt=2.4, warm=False):
        dry = warm_master(self.buf) if warm else self.buf
        # 리버브: 줄어드는 잡음 응답 (양쪽 다르게)
        n = int(rt * SR)
        t = np.arange(n) / SR
        out = np.zeros_like(dry)
        for ch in range(2):
            ir = rng.standard_normal(n) * np.exp(-t * 6.9 / rt)
            ir = eq(ir, lp=3500) if warm else lowpass(ir, 5)
            ir[: int(0.012 * SR)] = 0  # 앞 반사 지연
            ir /= np.sqrt(np.sum(ir ** 2))
            size = 1 << int(np.ceil(np.log2(dry.shape[1] + n)))
            wetsig = np.fft.irfft(np.fft.rfft(dry[ch], size) * np.fft.rfft(ir, size), size)[: dry.shape[1]]
            out[ch] = dry[ch] + wet * wetsig
        # 끊김 없는 반복: 길이 뒤로 넘친 꼬리를 앞에 더한다
        L = int(self.length * SR)
        tail = out[:, L:]
        out = out[:, :L].copy()
        k = min(tail.shape[1], L)
        out[:, :k] += tail[:, :k]
        # 부드러운 리미터 + 정규화
        out /= np.max(np.abs(out)) + 1e-9
        out = np.tanh(out * 1.4) / np.tanh(1.4)
        out *= 10 ** (-1.0 / 20)
        pcm = (np.clip(out.T, -1, 1) * 32767).astype(np.int16)
        with wave.open(path, "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(pcm.tobytes())
        return self.length


PC = {"C": 0, "C#": 1, "Db": 1, "D": 2, "Eb": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "Ab": 8, "A": 9, "Bb": 10, "B": 11}


def chord(name):
    """'Dm' → (근음 음높이 클래스, 음정들)"""
    minor = name.endswith("m")
    root = name[:-1] if minor else name
    return PC[root], ([0, 3, 7] if minor else [0, 4, 7])


def voicing(name, low=48):
    pc, iv = chord(name)
    r = low + ((pc - low) % 12)
    return [r + i for i in iv]


def bass_note(name, low=36):
    pc, _ = chord(name)
    return low + ((pc - low) % 12)


# ───────── 추가 악기 (R-386 다시 뽑기) ─────────

FORMANTS_AH = ((730, 90, 1.0), (1090, 110, 0.5), (2440, 160, 0.25))


def choir(m, dur, att=0.5, rel=0.8, voices=4):
    """'아' 모음 합창: 배음 크기를 모음 공명대(포먼트)에 맞춘다"""
    f = mtof(m)
    amps = []
    for k in range(1, 40):
        h = f * k
        if h > 5000:
            break
        g = sum(a * np.exp(-((h - fc) / bw) ** 2 / 2) for fc, bw, a in FORMANTS_AH) + 0.05
        amps.append(g / k ** 0.3)
    x = sum(additive(f, dur + rel, amps, detune=rng.uniform(-0.006, 0.006), vib=0.006,
                     vib_rate=rng.uniform(4.6, 5.6), vib_delay=0.1) for _ in range(voices)) / voices
    breath = lowpass(rng.standard_normal(len(x)), 12) * 0.015
    return (x + breath) * adsr(len(x), att, 0.2, 0.9, rel, dur)


def fiddle(m, dur):
    """활 현악 한 대: 빠른 어택, 넓은 비브라토"""
    f = mtof(m)
    amps = [1.0 / k ** 0.9 for k in range(1, 14)]
    x = additive(f, dur + 0.15, amps, vib=0.007, vib_rate=6.0, vib_delay=0.12)
    x = lowpass(x, 2)
    bow = lowpass(rng.standard_normal(len(x)), 3) * 0.02
    return (x + bow) * adsr(len(x), 0.03, 0.08, 0.8, 0.12, dur)


def horns(m, dur):
    """호른 셋이 같이 부는 소리"""
    return (horn(m, dur) + horn(m, dur) * 0.8 + horn(m + 12, dur) * 0.25) / 2.0


def tom(pitch=110, vel=1.0):
    t = tarr(0.8)
    f = pitch * (1 + 0.6 * np.exp(-t * 25))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 7)
    hit = lowpass(rng.standard_normal(len(t)), 5) * np.exp(-t * 50) * 0.5
    return (body + hit) * vel


def cymbal(vel=1.0, length=2.2):
    t = tarr(length)
    n = rng.standard_normal(len(t))
    n = n - lowpass(n, 4)
    return n * np.exp(-t * 2.2) * np.clip(t / 0.004, 0, 1) * 0.5 * vel


def cymbal_swell(sec=1.5, vel=1.0):
    """거꾸로 커지는 심벌: 다음 부분으로 넘어가기 직전에 놓는다"""
    t = tarr(sec)
    n = rng.standard_normal(len(t))
    n = n - lowpass(n, 4)
    return n * (t / sec) ** 2.5 * 0.4 * vel


def strum(song, inst, notes, bar, beat, beats, gain, pan=0.0, spread=0.018, down=True):
    order = notes if down else notes[::-1]
    for i, m in enumerate(order):
        song.add(inst(m, beats * song.beat), song.at(bar, beat) + i * spread, gain * (1 - 0.06 * i), pan)


# ───────── 따뜻한 음색 (R-388): 고음을 깎고, 여러 대가 같이 연주해 두툼하게 ─────────

def eq(x, lp=None, lp_order=2, hp=None, hp_order=1, low_shelf=None, high_shelf=None):
    """주파수 영역에서 깎고 올린다. *_shelf=(기준 Hz, dB)"""
    n = len(x)
    if n == 0:
        return x
    size = 1 << int(np.ceil(np.log2(n + 2048)))
    f = np.fft.rfftfreq(size, 1 / SR)
    h = np.ones_like(f)
    if lp:
        h /= np.sqrt(1 + (f / lp) ** (2 * lp_order))
    if hp:
        h /= np.sqrt(1 + (hp / np.maximum(f, 1e-3)) ** (2 * hp_order))
    if low_shelf:
        fc, db = low_shelf
        h *= (10 ** (db / 20)) ** (1 / (1 + (f / fc) ** 2))
    if high_shelf:
        fc, db = high_shelf
        h *= (10 ** (db / 20)) ** (1 - 1 / (1 + (f / fc) ** 2))
    return np.fft.irfft(np.fft.rfft(x, size) * h, size)[:n]


def _lp_gain(freq, cutoff, order=2):
    return 1 / np.sqrt(1 + (freq / cutoff) ** (2 * order))


def tone(m, dur, harm, cutoff, att, dec, sus, rel, vib=0.004, vib_rate=5.0, vib_delay=0.2, breath=0.0, cents=0.0):
    """파형표 발진기: 배음 크기 harm(k)에 저역 통과를 미리 곱해 둔 한 주기를 돌린다"""
    f = mtof(m) * 2 ** (cents / 1200)
    K = max(1, min(60, int((SR / 2 - 2000) / f)))
    size = 4096
    x = np.arange(size) / size
    table = np.zeros(size)
    for k in range(1, K + 1):
        a = harm(k) * _lp_gain(f * k, cutoff)
        if a > 1e-4:
            table += a * np.sin(2 * np.pi * k * x + rng.uniform(0, 2 * np.pi))
    table /= np.max(np.abs(table)) + 1e-9
    n = int((dur + rel) * SR)
    t = np.arange(n) / SR
    vr = rng.uniform(0.9, 1.1) * vib_rate
    fm = 1 + vib * np.sin(2 * np.pi * vr * t + rng.uniform(0, 6.28)) * np.clip((t - vib_delay) / 0.4, 0, 1)
    ph = (np.cumsum(f * fm) / SR + rng.uniform()) % 1.0
    idx = ph * size
    i0 = idx.astype(int) % size
    frac = idx - np.floor(idx)
    y = table[i0] * (1 - frac) + table[(i0 + 1) % size] * frac
    if breath:
        y = y + eq(rng.standard_normal(n), lp=min(cutoff, 3000), hp=300) * breath
    return y * adsr(n, att, dec, sus, rel, dur)


def ensemble(inst, m, dur, voices=4, cents=8.0, spread=0.012):
    """같은 음을 여럿이 조금씩 다른 음높이·시점으로 — 합주처럼 넓고 두툼하게"""
    parts = []
    for i in range(voices):
        c = cents * (2 * i / max(voices - 1, 1) - 1) + rng.uniform(-1.5, 1.5)
        lead = np.zeros(int(rng.uniform(0, spread) * SR))
        parts.append(np.concatenate([lead, inst(m, dur, c)]))
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[: len(p)] += p
    return out / np.sqrt(voices)


def _saw(k):
    return 1.0 / k


def _string_voice(m, dur, c, cutoff=2300, att=0.2):
    return tone(m, dur, _saw, cutoff, att, 0.3, 0.85, 0.55, vib=0.0045, vib_rate=5.2, vib_delay=0.25, breath=0.012, cents=c)


def strings_sec(m, dur):
    """현악 합주 (바이올린·비올라 여럿)"""
    return ensemble(_string_voice, m, dur, voices=5, cents=9)


def strings_sec_soft(m, dur):
    """느리게 차오르는 깔림 현악"""
    return ensemble(lambda m, d, c: _string_voice(m, d, c, cutoff=1500, att=0.6), m, dur, voices=4, cents=10)


def cello(m, dur):
    return ensemble(lambda m, d, c: tone(m, d, _saw, 1400, 0.09, 0.2, 0.85, 0.4, vib=0.006, vib_rate=5.4,
                                         vib_delay=0.18, breath=0.01, cents=c), m, dur, voices=2, cents=5)


def clarinet(m, dur):
    """홀수 배음이 두드러진 나무 관악기 — 낮고 둥근 멜로디용"""
    harm = lambda k: (1.0 / k) if k % 2 else (0.12 / k)
    return ensemble(lambda m, d, c: tone(m, d, harm, 1700, 0.06, 0.15, 0.9, 0.25, vib=0.003, vib_rate=4.8,
                                         breath=0.02, cents=c), m, dur, voices=2, cents=4)


def alto_flute(m, dur):
    harm = lambda k: (1.0, 0.45, 0.2, 0.1, 0.05)[k - 1] if k <= 5 else 0
    return ensemble(lambda m, d, c: tone(m, d, harm, 2000, 0.09, 0.15, 0.85, 0.3, vib=0.005, vib_rate=5.0,
                                         breath=0.05, cents=c), m, dur, voices=2, cents=5)


def warm_pluck(m, dur, bright=0.6, ring=1.6, base_decay=1.2, cutoff=2400):
    f = mtof(m)
    amps = [(1.0 / k) * (bright ** (k - 1)) * _lp_gain(f * k, cutoff) for k in range(1, 16)]
    dec = [base_decay * (1 + 0.45 * (k - 1)) for k in range(1, 16)]
    x = additive(f, dur + ring, amps, dec)
    return x * adsr(len(x), 0.006, 0, 1, 0.25, dur + ring - 0.25)


def nylon(m, dur):
    return warm_pluck(m, dur, bright=0.65, ring=1.4, base_decay=1.4, cutoff=2600)


def harp_w(m, dur):
    return warm_pluck(m, dur, bright=0.55, ring=2.4, base_decay=0.8, cutoff=2200)


def bass_pluck(m, dur):
    return warm_pluck(m, 0.1, bright=0.5, ring=0.7, base_decay=4, cutoff=900)


def felt_piano(m, dur):
    """해머에 펠트를 댄 피아노: 배음이 조금 어긋나고 고음이 부드럽다"""
    f = mtof(m)
    t = tarr(dur + 2.5)
    x = np.zeros_like(t)
    for k in range(1, 12):
        fk = f * k * np.sqrt(1 + 0.0004 * k * k)
        if fk > 8000:
            break
        a = (1.0 / k ** 1.3) * _lp_gain(fk, 1800)
        x += a * np.sin(2 * np.pi * fk * t + rng.uniform(0, 6.28)) * np.exp(-t * (0.9 + 0.5 * k))
    thump = eq(rng.standard_normal(len(t)), lp=400) * np.exp(-t * 60) * 0.15
    return (x + thump) * adsr(len(x), 0.005, 0, 1, 0.4, dur + 1.8)


def horns_w(m, dur):
    return eq(horns(m, dur), lp=1600, lp_order=2)


def brass_stab_w(m, dur):
    return eq(brass_stab(m, dur), lp=1400, lp_order=2)


def stacc_w(m, dur):
    return ensemble(lambda m, d, c: tone(m, min(d, 0.16), _saw, 1300, 0.01, 0.08, 0.35, 0.09, vib=0, cents=c),
                    m, dur, voices=2, cents=6)


def choir_w(m, dur):
    return eq(choir(m, dur), lp=2600, lp_order=2)


def snare_w(vel=1.0):
    t = tarr(0.4)
    tone_ = np.sin(2 * np.pi * 180 * t) * np.exp(-t * 22) * 0.6
    n = eq(rng.standard_normal(len(t)), lp=4500, hp=700) * np.exp(-t * 18) * 0.7
    return (tone_ + n) * vel


def shaker_w(vel=1.0):
    t = tarr(0.12)
    n = eq(rng.standard_normal(len(t)), lp=5000, hp=1500)
    return n * np.exp(-t * 40) * np.clip(t / 0.012, 0, 1) * 0.22 * vel


def cymbal_w(vel=1.0, length=2.2):
    return eq(cymbal(vel, length), lp=6500)


def cymbal_swell_w(sec=1.5, vel=1.0):
    return eq(cymbal_swell(sec, vel), lp=5500)


def warm_master(x):
    """믹스 전체: 아주 낮은 웅웅거림만 걷고, 저음을 받치고, 귀를 찌르는 대역을 누른다"""
    return np.stack([eq(ch, lp=13000, hp=35, low_shelf=(160, 1.5), high_shelf=(5000, -3)) for ch in x])
