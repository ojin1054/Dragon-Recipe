"""따뜻한 편곡 (R-388): 둥지 첫 시안 · 비행 B · 전투 B를 같은 곡으로, 얇고 찌르는 소리 없이 다시 짠다.
휘슬·셀레스타·한 옥타브 위 피들을 빼고 현악 합주·첼로·클라리넷·펠트 피아노로 바꾸며, 믹스 전체의 고음을 누른다.
python Tools/Bgm/songs3.py <출력 폴더> [nest flight war]"""
import os
import sys
from synth import *

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def melody(song, inst, bar0, notes, gain, pan=0.0, transpose=0):
    for b, bar_notes in enumerate(notes):
        for beat, dur, m in bar_notes:
            song.note(inst, m + transpose, bar0 + b, beat, dur, gain, pan)


# ───────── 둥지: F장조 75 BPM ─────────

def nest():
    s = Song(75, 16)
    prog = ["F", "Dm", "Bb", "C", "F", "Am", "Bb", "C", "Dm", "Bb", "F", "C", "Bb", "C", "F", "F"]
    for bar, c in enumerate(prog):
        v = voicing(c, 53)
        b = bass_note(c, 41)
        pattern = [b, v[2], v[0] + 12, v[1] + 12, v[2] + 12, v[1] + 12, v[0] + 12, v[2]]
        for i, m in enumerate(pattern):
            s.note(nylon, m, bar, i * 0.5, 0.5, 0.20 if i else 0.16, pan=-0.25)
        for m in v:
            s.note(strings_sec_soft, m, bar, 0, 4, 0.07, pan=0.2)
        s.note(cello, b, bar, 0, 4, 0.11, pan=0.05)
    for bar in (7, 15):
        up = [53, 57, 60, 65, 67, 69, 72, 77]
        for i, m in enumerate(up):
            s.note(harp_w, m, bar, 2 + i * 0.25, 0.5, 0.12, pan=0.35)
    fl = [
        [(0, 2, 69), (2, 1, 72), (3, 1, 69)],
        [(0, 3, 74), (3, 1, 72)],
        [(0, 2, 70), (2, 1, 74), (3, 1, 72)],
        [(0, 4, 67)],
        [(0, 1, 69), (1, 1, 72), (2, 2, 77)],
        [(0, 2, 76), (2, 2, 72)],
        [(0, 1, 74), (1, 1, 72), (2, 1, 70), (3, 1, 69)],
        [(0, 3, 67)],
    ]
    melody(s, alto_flute, 0, fl, 0.24, pan=0.1)
    melody(s, clarinet, 0, fl, 0.13, pan=-0.1, transpose=-12)
    cel = [
        [(0, 1, 74), (1, 1, 77), (2, 2, 81)],
        [(0, 1, 77), (1, 1, 74), (2, 2, 70)],
        [(0, 1, 72), (1, 1, 77), (2, 1, 81), (3, 1, 79)],
        [(0, 3, 79), (3, 1, 76)],
    ]
    melody(s, felt_piano, 8, cel, 0.30, pan=0.25, transpose=-12)
    melody(s, strings_sec, 8, cel, 0.08, pan=-0.2, transpose=-12)
    fl2 = [
        [(0, 2, 74), (2, 2, 77)],
        [(0, 2, 76), (2, 1, 79), (3, 1, 76)],
        [(0, 4, 77)],
        [(2, 1, 72), (3, 1, 70)],
    ]
    melody(s, alto_flute, 12, fl2, 0.24, pan=0.1)
    melody(s, clarinet, 12, fl2, 0.13, pan=-0.1, transpose=-12)
    return s.render(os.path.join(OUT, "bgm_nest_warm.wav"), wet=0.32, rt=3.0, warm=True)


# ───────── 비행: G장조 6/8 (점4분 76) ─────────

def flight():
    s = Song(228, 32, beats_per_bar=6)
    a = ["G", "C", "G", "D", "Em", "C", "D", "D"]
    b = ["Em", "C", "G", "D", "Em", "C", "Am", "D"]
    prog = a + a + b + a
    for bar, ch in enumerate(prog):
        v = voicing(ch, 55)
        bn = bass_note(ch, 40)
        sect = bar // 8
        for bt, down, g in ((0, True, 0.16), (2, False, 0.09), (3, True, 0.13), (5, False, 0.09)):
            strum(s, nylon, v + [v[0] + 12], bar, bt, 1, g, pan=-0.3, down=down)
        s.note(bass_pluck, bn, bar, 0, 1, 0.55)
        s.note(bass_pluck, bn + 7 if bn + 7 < 52 else bn - 5, bar, 3, 1, 0.45)
        for bt in range(6):
            s.hit(frame_drum, bar, bt, 0.28 if bt in (0, 3) else 0.08, pan=0.15)
        if sect >= 1:
            s.hit(shaker_w, bar, 1.5, 0.5, pan=-0.5)
            s.hit(shaker_w, bar, 4.5, 0.5, pan=-0.5)
            s.note(cello, bn + 12, bar, 0, 6, 0.07, pan=0.1)
        if sect >= 2:
            for m in v:
                s.note(strings_sec_soft, m, bar, 0, 6, 0.06, pan=0.35)
        if bar % 8 == 7 and bar < 31:
            s.add(cymbal_swell_w(1.4, 0.8), s.at(bar + 1, 0) - 1.4, 0.45)
    pa = [
        [(0, 2, 74), (2, 1, 71), (3, 2, 74), (5, 1, 79)],
        [(0, 3, 76), (3, 2, 72), (5, 1, 76)],
        [(0, 2, 74), (2, 1, 71), (3, 1, 67), (4, 1, 71), (5, 1, 74)],
        [(0, 3, 78), (3, 3, 81)],
        [(0, 2, 79), (2, 1, 78), (3, 2, 76), (5, 1, 71)],
        [(0, 2, 72), (2, 1, 76), (3, 2, 79), (5, 1, 76)],
        [(0, 2, 74), (2, 1, 72), (3, 2, 71), (5, 1, 69)],
        [(0, 6, 74)],
    ]
    pb = [
        [(0, 3, 83), (3, 2, 81), (5, 1, 79)],
        [(0, 3, 79), (3, 3, 76)],
        [(0, 2, 74), (2, 1, 79), (3, 2, 83), (5, 1, 81)],
        [(0, 6, 81)],
        [(0, 2, 79), (2, 1, 78), (3, 2, 76), (5, 1, 74)],
        [(0, 2, 76), (2, 1, 79), (3, 3, 72)],
        [(0, 2, 72), (2, 1, 71), (3, 2, 69), (5, 1, 72)],
        [(0, 3, 74), (3, 3, 78)],
    ]
    # 1부: 클라리넷 한 옥타브 아래 + 첼로 같은 높이로 받침
    melody(s, clarinet, 0, pa, 0.24, pan=0.15, transpose=-12)
    # 2부: 현악 합주가 원래 높이, 클라리넷이 아래 옥타브
    melody(s, strings_sec, 8, pa, 0.2, pan=-0.1)
    melody(s, clarinet, 8, pa, 0.12, pan=0.2, transpose=-12)
    # 3부: 현악 + 호른 옥타브 아래
    melody(s, strings_sec, 16, pb, 0.2, pan=-0.1)
    melody(s, horns_w, 16, pb, 0.13, pan=0.1, transpose=-12)
    # 4부: 현악 + 알토 플루트 + 첼로
    melody(s, strings_sec, 24, pa, 0.2, pan=-0.1)
    melody(s, alto_flute, 24, pa, 0.1, pan=0.25)
    melody(s, cello, 24, pa, 0.1, pan=0.0, transpose=-24)
    return s.render(os.path.join(OUT, "bgm_flight_warm.wav"), wet=0.24, rt=2.4, warm=True)


# ───────── 전투: E단조 150 BPM, 3+3+2 ─────────

def war():
    s = Song(150, 32)
    a = ["Em", "Em", "C", "D", "Em", "Em", "C", "B"]
    b = ["Am", "C", "Em", "D", "Am", "C", "B", "B"]
    prog = a + a + b + a
    acc = (0, 1.5, 3)
    for bar, ch in enumerate(prog):
        v = voicing(ch, 52)
        bn = bass_note(ch, 40)
        sect = bar // 8
        for i in range(8):
            bt = i * 0.5
            g = 0.36 if bt in acc else 0.19
            s.note(stacc_w, bn, bar, bt, 0.5, g, pan=-0.05)
            s.note(stacc_w, bn + 12, bar, bt, 0.5, g * 0.55, pan=0.1)
        for bt in acc:
            s.note(brass_stab_w, bn, bar, bt, 0.5, 0.34)
            s.hit(taiko, bar, bt, 0.46 if bt == 0 else 0.32)
        if sect >= 1:
            for i in range(16):
                if i % 4 == 2:
                    s.hit(lambda vel: tom(150, vel), bar, i * 0.25, 0.12, pan=0.3)
            s.hit(snare_w, bar, 1, 0.16, pan=0.15)
            s.hit(snare_w, bar, 3, 0.2, pan=0.15)
        if bar % 4 == 3:
            for i, p in enumerate((180, 160, 140, 120, 105, 95, 85, 75)):
                s.hit(lambda vel, p=p: tom(p, vel), bar, 2 + i * 0.25, 0.22, pan=-0.4 + 0.1 * i)
        if sect >= 2:
            for m in v:
                s.note(choir_w, m + 12, bar, 0, 4, 0.06, pan=-0.25)
            s.note(strings_sec_soft, v[0], bar, 0, 4, 0.06, pan=0.3)
        if bar % 8 == 0 and bar > 0:
            s.add(cymbal_w(1.0), s.at(bar, 0), 0.35)
    p = [
        [(0, 1.5, 71), (1.5, 1.5, 76), (3, 1, 74)],
        [(0, 2, 71), (2, 2, 67)],
        [(0, 1.5, 72), (1.5, 1.5, 76), (3, 1, 79)],
        [(0, 3, 78), (3, 1, 74)],
        [(0, 1.5, 76), (1.5, 1.5, 79), (3, 1, 83)],
        [(0, 2, 79), (2, 2, 76)],
        [(0, 1.5, 72), (1.5, 1.5, 76), (3, 1, 74)],
        [(0, 4, 75)],
    ]
    p2 = [
        [(0, 2, 76), (2, 2, 81)],
        [(0, 2, 79), (2, 2, 76)],
        [(0, 1, 71), (1, 1, 76), (2, 2, 79)],
        [(0, 2, 78), (2, 2, 74)],
        [(0, 2, 72), (2, 2, 76)],
        [(0, 1, 79), (1, 1, 76), (2, 2, 72)],
        [(0, 2, 71), (2, 2, 75)],
        [(0, 2, 78), (2, 2, 83)],
    ]
    melody(s, horns_w, 8, p, 0.32, pan=-0.1, transpose=-12)
    melody(s, cello, 8, p, 0.1, pan=0.2, transpose=-12)
    melody(s, horns_w, 16, p2, 0.32, pan=-0.1, transpose=-12)
    melody(s, choir_w, 16, p2, 0.08)
    melody(s, horns_w, 24, p, 0.32, pan=-0.1, transpose=-12)
    melody(s, strings_sec, 24, p, 0.16, pan=0.3)
    return s.render(os.path.join(OUT, "bgm_war_warm.wav"), wet=0.2, rt=2.2, warm=True)


if __name__ == "__main__":
    which = sys.argv[2:] or ["nest", "flight", "war"]
    for name in which:
        print(name, round(globals()[name](), 1), "s")
