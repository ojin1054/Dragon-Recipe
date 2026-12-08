"""월드 배경음악 (R-390): 비행·전투 장면에 같이 쓰는 한 곡.
잔잔하게 뒤에 깔리되(R-389) 같은 음을 오래 끌지 않는다: 화음은 마디마다 바뀌고, 하프가 4분음표로 천천히 움직이고,
베이스는 마디 안에서 한 번 옮겨 가며, 선율은 짧은 구절과 쉼으로 숨을 쉰다. 2박보다 긴 음은 거의 없다.
python Tools/Bgm/songs5.py <출력 폴더>"""
import os
import sys
from synth import *

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def lead_voicing(name, prev, low=55, high=69):
    """앞 화음에서 가장 적게 움직이는 자리바꿈 (속 성부가 조금씩 걸어가게)"""
    pc, iv = chord(name)
    pcs = [(pc + i) % 12 for i in iv]
    best = None
    for root_oct in range(low - 12, high):
        if root_oct % 12 != pcs[0]:
            continue
        for inv in range(3):
            notes = sorted(root_oct + ((p - root_oct) % 12) + (12 if k < inv else 0) for k, p in enumerate(pcs))
            if notes[0] < low or notes[-1] > high:
                continue
            cost = sum(abs(a - b) for a, b in zip(notes, prev)) if prev else abs(notes[0] - 60)
            if best is None or cost < best[0]:
                best = (cost, notes)
    return best[1]


def world():
    s = Song(84, 24)
    # (화음, 1박 베이스, 3박 베이스) — 베이스가 마디 안에서 걸어간다
    A = [("D", 38, 45), ("A", 37, 40), ("Bm", 35, 42), ("G", 43, 38),
         ("D", 42, 38), ("G", 43, 47), ("Em", 40, 43), ("A", 45, 40)]
    B = [("Bm", 35, 42), ("G", 43, 38), ("D", 42, 45), ("A", 37, 40),
         ("G", 43, 47), ("D", 42, 38), ("Em", 40, 43), ("A", 45, 45)]
    prog = A + B + A
    prev = None
    arp_shapes = [(0, 1, 2, 1), (0, 2, 1, 2), (1, 2, 0, 2), (0, 1, 2, 0)]
    for bar, (c, b1, b3) in enumerate(prog):
        v = lead_voicing(c, prev)
        prev = v
        sect = bar // 8
        # 베이스: 첼로가 두 박씩, 매 마디 두 번 옮겨 간다
        s.note(cello, b1, bar, 0, 1.8, 0.10)
        s.note(cello, b3, bar, 2, 1.8, 0.085)
        # 현악: 화음을 두 박만 부풀렸다 놓는다 (길게 끌지 않음)
        for m in v:
            s.note(strings_sec_soft, m, bar, 0, 2.2, 0.05, pan=0.25)
        # 하프: 4분음표로 천천히, 모양을 마디마다 바꿔 한 옥타브 위에서
        shape = arp_shapes[bar % 4]
        for i, k in enumerate(shape):
            m = v[k] + 12
            s.note(harp_w, m, bar, i, 1, 0.10 if i else 0.12, pan=0.35 - 0.1 * i)
        # 아주 작은 북: 둘째 부분부터 첫 박만
        if sect >= 1:
            s.hit(frame_drum, bar, 0, 0.09, pan=0.1)
            s.hit(frame_drum, bar, 2.5, 0.04, pan=0.1)
    # 선율: 짧은 구절 + 쉼. (마디, 박, 길이, 음)
    phrase_a = [
        (0, 1, 1, 66), (0, 2, 1, 69), (0, 3, 1, 71), (1, 0, 2, 73), (1, 2, 1, 71), (1, 3, 1, 69),
        (2, 0, 1.5, 71), (2, 1.5, 0.5, 69), (2, 2, 2, 66),
        (3, 2, 1, 67), (3, 3, 1, 69),
        (4, 0, 1, 66), (4, 1, 1, 69), (4, 2, 1, 74), (4, 3, 1, 73), (5, 0, 2, 71), (5, 2, 1, 74), (5, 3, 1, 71),
        (6, 0, 1, 67), (6, 1, 1, 71), (6, 2, 2, 69),
        (7, 2, 1, 68), (7, 3, 1, 69),
    ]
    phrase_b = [
        (0, 0, 1, 74), (0, 1, 1, 73), (0, 2, 2, 71), (1, 0, 1, 71), (1, 1, 1, 74), (1, 2, 2, 74),
        (2, 0, 1, 73), (2, 1, 1, 71), (2, 2, 1, 69), (2, 3, 1, 66), (3, 0, 2, 69), (3, 3, 1, 69),
        (4, 0, 1, 71), (4, 1, 1, 74), (4, 2, 2, 78), (5, 0, 1, 76), (5, 1, 1, 74), (5, 2, 2, 73),
        (6, 0, 1, 71), (6, 1, 1, 69), (6, 2, 1, 67), (6, 3, 1, 66), (7, 0, 2, 64), (7, 2, 1, 67), (7, 3, 1, 69),
    ]
    def play(bar0, phrase, inst, gain, pan, tr=0):
        for b, bt, d, m in phrase:
            s.note(inst, m + tr, bar0 + b, bt, d, gain, pan)
    play(0, phrase_a, clarinet, 0.15, 0.1, -12)
    play(8, phrase_b, alto_flute, 0.15, 0.1)
    play(8, phrase_b, clarinet, 0.07, -0.15, -12)
    play(16, phrase_a, alto_flute, 0.14, 0.1)
    play(16, phrase_a, strings_sec, 0.05, -0.2, -12)
    s.add(cymbal_swell_w(2.0, 0.4), s.at(8, 0) - 2.0, 0.22)
    s.add(cymbal_swell_w(2.0, 0.4), s.at(16, 0) - 2.0, 0.22)
    return s.render(os.path.join(OUT, "bgm_world.wav"), wet=0.32, rt=2.8, warm=True)


if __name__ == "__main__":
    print("world", round(world(), 1), "s")
