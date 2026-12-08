"""잔잔한 바탕 음악 (R-389): 비행·전투에서 귀를 끌지 않고 뒤에 깔리도록 음을 적게 쓴다.
화음은 길게 깔고, 선율은 긴 음 몇 개만, 리듬은 마디 첫 박 정도만.
python Tools/Bgm/songs4.py <출력 폴더> [flight war]"""
import os
import sys
from synth import *

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def n(s, inst, m, bar, beat, beats, gain, pan=0.0):
    s.note(inst, m, bar, beat, beats, gain, pan)


# ───────── 비행: D장조 72 BPM, 넓게 펼친 화음 + 가끔 긴 선율 ─────────

def flight():
    s = Song(72, 16)
    # 두 마디씩 머무는 화음 (넓고 열린 느낌의 IV·vi)
    prog = ["D", "D", "G", "G", "Bm", "Bm", "A", "A", "D", "D", "G", "G", "Em", "Em", "A", "A"]
    for bar in range(0, 16, 2):
        c = prog[bar]
        v = voicing(c, 57)
        b = bass_note(c, 38)
        for m in v:
            n(s, strings_sec_soft, m, bar, 0, 8, 0.07, pan=0.25)
        n(s, cello, b, bar, 0, 8, 0.09)
        n(s, strings_sec_soft, b + 12, bar, 0, 8, 0.05, pan=-0.25)
        # 두 마디에 한 번, 하프가 천천히 화음을 쓸어 올림 (세 음)
        for i, m in enumerate((v[0], v[1] + 12 if v[1] < 62 else v[1], v[2] + 12)):
            n(s, harp_w, m, bar, i * 0.5, 2, 0.10, pan=0.35)
    # 선율: 뒤쪽 여덟 마디에만, 긴 음 위주
    mel = [
        (8, 0, 6, 69), (9, 2, 2, 74), (10, 0, 6, 71), (11, 2, 2, 74),
        (12, 0, 4, 73), (13, 0, 2, 71), (13, 2, 2, 69), (14, 0, 8, 69),
    ]
    for bar, beat, beats, m in mel:
        n(s, alto_flute, m - 12, bar, beat, beats, 0.13, pan=0.1)
        n(s, strings_sec, m - 12, bar, beat, beats, 0.06, pan=-0.15)
    # 바람처럼 부드럽게 부푸는 심벌, 여덟 마디마다
    s.add(cymbal_swell_w(2.5, 0.5), s.at(8, 0) - 2.5, 0.25)
    s.add(cymbal_swell_w(2.5, 0.5), s.at(16, 0) - 2.5, 0.25)
    return s.render(os.path.join(OUT, "bgm_flight_calm.wav"), wet=0.38, rt=3.4, warm=True)


# ───────── 전투: E단조 84 BPM, 낮은 지속음 + 느린 북 + 가끔 호른 ─────────

def war():
    s = Song(84, 16)
    prog = ["Em", "Em", "C", "C", "Am", "Am", "B", "B", "Em", "Em", "C", "C", "Am", "D", "B", "B"]
    for bar, c in enumerate(prog):
        v = voicing(c, 52)
        b = bass_note(c, 40)
        if bar % 2 == 0 or prog[bar] != prog[bar - 1]:
            span = 8 if bar + 1 < 16 and prog[bar + 1] == c else 4
            for m in v:
                n(s, strings_sec_soft, m, bar, 0, span, 0.07, pan=0.25)
            n(s, cello, b, bar, 0, span, 0.11)
        # 북: 첫 박 타이코, 셋째 박 작은 톰 — 심장 박동처럼
        s.hit(taiko, bar, 0, 0.32)
        s.hit(lambda vel: tom(90, vel), bar, 2.5, 0.10, pan=0.2)
        s.hit(lambda vel: tom(80, vel), bar, 3, 0.14, pan=0.2)
        # 저음 현악이 박마다 한 번 짧게 (네 음만)
        if bar >= 4:
            for bt in range(4):
                n(s, stacc_w, b, bar, bt, 1, 0.12 if bt else 0.18, pan=-0.05)
        if bar >= 8:
            for m in v:
                n(s, choir_w, m + 12, bar, 0, 4, 0.035, pan=-0.3)
    # 호른: 네 마디에 두 음쯤, 길게
    horn_line = [(4, 0, 4, 64), (6, 0, 4, 66), (8, 0, 6, 67), (10, 0, 4, 64), (12, 0, 4, 69), (13, 0, 4, 66), (14, 0, 8, 63)]
    for bar, beat, beats, m in horn_line:
        n(s, horns_w, m - 12, bar, beat, beats, 0.22, pan=-0.1)
    s.add(cymbal_swell_w(2.0, 0.6), s.at(8, 0) - 2.0, 0.3)
    return s.render(os.path.join(OUT, "bgm_war_calm.wav"), wet=0.3, rt=3.0, warm=True)


if __name__ == "__main__":
    which = sys.argv[2:] or ["flight", "war"]
    for name in which:
        sec = globals()[name]()
        print(name, round(sec, 1), "s")
