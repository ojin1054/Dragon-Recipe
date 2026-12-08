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

    def render(self, path, wet=0.22, rt=2.4):
        dry = self.buf
        # 리버브: 줄어드는 잡음 응답 (양쪽 다르게)
        n = int(rt * SR)
        t = np.arange(n) / SR
        out = np.zeros_like(dry)
        for ch in range(2):
            ir = rng.standard_normal(n) * np.exp(-t * 6.9 / rt)
            ir = lowpass(ir, 5)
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
