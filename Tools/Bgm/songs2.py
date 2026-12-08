"""비행·전투 다시 뽑기 (R-386): 장면마다 새 곡 두 개. songs.py의 첫 시안과 곡조·박자·악기를 다르게 했다."""
import os
import sys
from synth import *

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def melody(song, inst, bar0, notes, gain, pan=0.0, transpose=0):
    for b, bar_notes in enumerate(notes):
        for beat, dur, m in bar_notes:
            song.note(inst, m + transpose, bar0 + b, beat, dur, gain, pan)


# ───────── 비행 B: G장조 6/8 켈틱 질주 (피들·틴 휘슬·기타 스트럼·보드란) ─────────

def flight_b():
    # 박 = 8분음표, 한 마디 6박. 점4분 76 → 8분 228
    s = Song(228, 32, beats_per_bar=6)
    a = ["G", "C", "G", "D", "Em", "C", "D", "D"]
    b = ["Em", "C", "G", "D", "Em", "C", "Am", "D"]
    prog = a + a + b + a
    for bar, ch in enumerate(prog):
        v = voicing(ch, 55)
        bn = bass_note(ch, 40)
        sect = bar // 8
        # 기타 스트럼: 쿵-짝짝 쿵-짝짝
        for bt, down, g in ((0, True, 0.16), (2, False, 0.09), (3, True, 0.13), (5, False, 0.09)):
            strum(s, guitar, v + [v[0] + 12], bar, bt, 1, g, pan=-0.3, down=down)
        s.note(pizz, bn, bar, 0, 1, 0.5)
        s.note(pizz, bn + 7 if bn + 7 < 52 else bn - 5, bar, 3, 1, 0.4)
        # 보드란: 1·4박 세게, 사이는 작게
        for bt in range(6):
            s.hit(frame_drum, bar, bt, 0.26 if bt in (0, 3) else 0.08, pan=0.15)
        if sect >= 1:
            s.hit(shaker, bar, 1.5, 0.6, pan=-0.5)
            s.hit(shaker, bar, 4.5, 0.6, pan=-0.5)
        if sect >= 2:
            for m in v:
                s.note(strings, m + 12, bar, 0, 6, 0.04, pan=0.35)
        if bar % 8 == 7 and bar < 31:
            s.add(cymbal_swell(1.4, 0.8), s.at(bar + 1, 0) - 1.4, 0.5)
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
    melody(s, whistle, 0, pa, 0.24, pan=0.2, transpose=12)
    melody(s, fiddle, 8, pa, 0.2, pan=-0.1)
    melody(s, whistle, 8, pa, 0.14, pan=0.25, transpose=12)
    melody(s, fiddle, 16, pb, 0.22, pan=-0.1)
    melody(s, horns, 16, pb, 0.1, pan=0.1, transpose=-12)
    melody(s, fiddle, 24, pa, 0.22, pan=-0.1)
    melody(s, whistle, 24, pa, 0.16, pan=0.25, transpose=12)
    return s.render(os.path.join(OUT, "bgm_flight_b.wav"), wet=0.2, rt=2.0)


# ───────── 비행 C: E♭장조 100 BPM 영화풍 (하프·합창·호른·현악·팀파니) ─────────

def flight_c():
    s = Song(100, 24)
    a = ["Eb", "Bb", "Cm", "Ab", "Eb", "Bb", "Ab", "Bb"]
    b = ["Cm", "Ab", "Eb", "Bb", "Cm", "Ab", "Fm", "Bb"]
    prog = a + b + a
    for bar, ch in enumerate(prog):
        v = voicing(ch, 55)
        bn = bass_note(ch, 36)
        sect = bar // 8
        # 하프 8분 아르페지오, 위아래로
        arp = [v[0], v[1], v[2], v[0] + 12, v[1] + 12, v[0] + 12, v[2], v[1]]
        for i, m in enumerate(arp):
            s.note(harp, m + 12, bar, i * 0.5, 0.5, 0.12, pan=0.4)
        # 합창 바탕
        for m in v:
            s.note(choir, m + 12, bar, 0, 4, 0.05 if sect < 2 else 0.07, pan=-0.2)
        s.note(strings, bn, bar, 0, 4, 0.2)
        s.note(strings, bn + 12, bar, 0, 4, 0.1)
        # 현악 8분 (둘째 부분부터)
        if sect >= 1:
            for i in range(8):
                s.note(stacc, v[i % 3] + 12, bar, i * 0.5, 0.5, 0.1, pan=-0.35)
        if sect >= 2:
            s.add(timpani(bn + 12 if bn + 12 <= 50 else bn, 0.9), s.at(bar, 0), 0.25)
            if bar % 2 == 1:
                s.add(timpani(bn + 12 if bn + 12 <= 50 else bn, 0.6), s.at(bar, 3.5), 0.15)
        if bar % 8 == 7 and bar < 23:
            s.add(cymbal_swell(1.8), s.at(bar + 1, 0) - 1.8, 0.6)
            s.add(cymbal(0.7), s.at(bar + 1, 0), 0.35)
    p1 = [
        [(0, 1, 70), (1, 1, 75), (2, 2, 79)],
        [(0, 3, 77), (3, 1, 74)],
        [(0, 1, 72), (1, 1, 75), (2, 2, 79)],
        [(0, 2, 80), (2, 1, 79), (3, 1, 77)],
        [(0, 3, 79), (3, 1, 75)],
        [(0, 2, 77), (2, 2, 74)],
        [(0, 1, 72), (1, 1, 75), (2, 1, 80), (3, 1, 79)],
        [(0, 4, 77)],
    ]
    p2 = [
        [(0, 2, 79), (2, 2, 84)],
        [(0, 3, 82), (3, 1, 80)],
        [(0, 2, 79), (2, 1, 77), (3, 1, 75)],
        [(0, 4, 77)],
        [(0, 1, 75), (1, 1, 79), (2, 2, 84)],
        [(0, 2, 84), (2, 2, 80)],
        [(0, 2, 80), (2, 2, 77)],
        [(0, 2, 74), (2, 2, 70)],
    ]
    melody(s, horns, 0, p1, 0.3, pan=-0.1, transpose=-12)
    melody(s, strings, 8, p2, 0.16, pan=0.2)
    melody(s, horns, 8, p2, 0.22, pan=-0.1, transpose=-12)
    melody(s, horns, 16, p1, 0.32, pan=-0.1, transpose=-12)
    melody(s, strings, 16, p1, 0.16, pan=0.2)
    melody(s, choir, 16, p1, 0.08, pan=0.0)
    return s.render(os.path.join(OUT, "bgm_flight_c.wav"), wet=0.28, rt=2.8)


# ───────── 전투 B: E단조 150 BPM 3+3+2 리듬 (저음 현악·금관·톰·심벌·합창) ─────────

def war_b():
    s = Song(150, 32)
    a = ["Em", "Em", "C", "D", "Em", "Em", "C", "B"]
    b = ["Am", "C", "Em", "D", "Am", "C", "B", "B"]
    prog = a + a + b + a
    acc = (0, 1.5, 3)  # 3+3+2 (8분음표 기준)
    for bar, ch in enumerate(prog):
        v = voicing(ch, 52)
        bn = bass_note(ch, 40)
        sect = bar // 8
        # 저음 8분 오스티나토, 3+3+2에 강세
        for i in range(8):
            bt = i * 0.5
            g = 0.34 if bt in acc else 0.18
            s.note(stacc, bn, bar, bt, 0.5, g, pan=-0.05)
            s.note(stacc, bn + 12, bar, bt, 0.5, g * 0.6, pan=0.1)
        for bt in acc:
            s.note(brass_stab, bn, bar, bt, 0.5, 0.32)
            s.hit(taiko, bar, bt, 0.42 if bt == 0 else 0.3)
        # 톰 16분 (둘째 부분부터), 마디 끝에 내려오는 연타
        if sect >= 1:
            for i in range(16):
                if i % 4 == 2:
                    s.hit(lambda vel: tom(150, vel), bar, i * 0.25, 0.12, pan=0.3)
            s.hit(snare, bar, 1, 0.16, pan=0.15)
            s.hit(snare, bar, 3, 0.2, pan=0.15)
        if bar % 4 == 3:
            for i, p in enumerate((180, 160, 140, 120, 105, 95, 85, 75)):
                s.hit(lambda vel, p=p: tom(p, vel), bar, 2 + i * 0.25, 0.22, pan=-0.4 + 0.1 * i)
        if sect >= 2:
            for m in v:
                s.note(choir, m + 12, bar, 0, 4, 0.06, pan=-0.25)
        if bar % 8 == 0 and bar > 0:
            s.add(cymbal(1.0), s.at(bar, 0), 0.4)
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
    melody(s, horns, 8, p, 0.3, pan=-0.1, transpose=-12)
    melody(s, horns, 16, p2, 0.3, pan=-0.1, transpose=-12)
    melody(s, choir, 16, p2, 0.08)
    melody(s, horns, 24, p, 0.32, pan=-0.1, transpose=-12)
    melody(s, fiddle, 24, p, 0.12, pan=0.3, transpose=12)
    return s.render(os.path.join(OUT, "bgm_war_b.wav"), wet=0.16, rt=1.9)


# ───────── 전투 C: C단조 120 BPM 묵직한 대작풍 (합창·타이코·저음 금관 길게) ─────────

def war_c():
    s = Song(120, 24)
    a = ["Cm", "Cm", "Ab", "Ab", "Fm", "Fm", "G", "G"]
    b = ["Cm", "Bb", "Ab", "G", "Cm", "Bb", "Ab", "G"]
    c = ["Ab", "Bb", "Cm", "Cm", "Ab", "Bb", "G", "G"]
    prog = a + b + c
    for bar, ch in enumerate(prog):
        v = voicing(ch, 48)
        bn = bass_note(ch, 36)
        sect = bar // 8
        # 현악 8분 오스티나토: 근음-3도-5도-3도
        pat = [v[0], v[1], v[2], v[1]] * 2
        for i, m in enumerate(pat):
            s.note(stacc, m + 12, bar, i * 0.5, 0.5, 0.15 if i % 2 == 0 else 0.1, pan=0.35)
        # 저음 금관 길게
        s.note(horns, bn + 12, bar, 0, 4, 0.18 if sect == 0 else 0.22, pan=-0.1)
        s.note(strings, bn, bar, 0, 4, 0.2)
        # 타이코: 1박, 2박 반, 3박 / 마디 끝 연타
        for bt, g in ((0, 0.55), (1.5, 0.25), (2, 0.4)):
            s.hit(taiko, bar, bt, g)
        if bar % 2 == 1:
            for i, bt in enumerate((3, 3.25, 3.5, 3.75)):
                s.hit(taiko, bar, bt, 0.2 + 0.06 * i, pan=(-0.25 if i % 2 else 0.25))
        if sect >= 1:
            s.hit(snare, bar, 1, 0.14)
            s.hit(snare, bar, 3, 0.18)
        # 합창 바탕
        for m in v:
            s.note(choir, m + 12, bar, 0, 4, 0.06 if sect == 0 else 0.08, pan=-0.2)
        if bar % 8 == 7 and bar < 23:
            s.add(cymbal_swell(1.6), s.at(bar + 1, 0) - 1.6, 0.6)
            s.add(cymbal(1.0), s.at(bar + 1, 0), 0.4)
            s.add(timpani(36, 1.0), s.at(bar + 1, 0), 0.3)
    p2 = [
        [(0, 2, 72), (2, 2, 75)],
        [(0, 3, 74), (3, 1, 70)],
        [(0, 2, 72), (2, 2, 68)],
        [(0, 4, 67)],
        [(0, 2, 72), (2, 1, 75), (3, 1, 79)],
        [(0, 3, 77), (3, 1, 74)],
        [(0, 2, 75), (2, 2, 72)],
        [(0, 2, 74), (2, 2, 71)],
    ]
    p3 = [
        [(0, 2, 75), (2, 2, 80)],
        [(0, 2, 79), (2, 2, 77)],
        [(0, 4, 79)],
        [(0, 2, 75), (2, 2, 72)],
        [(0, 2, 72), (2, 2, 75)],
        [(0, 2, 77), (2, 2, 74)],
        [(0, 4, 74)],
        [(0, 2, 71), (2, 2, 67)],
    ]
    melody(s, choir, 8, p2, 0.14)
    melody(s, horns, 8, p2, 0.24, pan=-0.1, transpose=-12)
    melody(s, choir, 16, p3, 0.16)
    melody(s, horns, 16, p3, 0.26, pan=-0.1, transpose=-12)
    melody(s, strings, 16, p3, 0.12, pan=0.3)
    return s.render(os.path.join(OUT, "bgm_war_c.wav"), wet=0.24, rt=2.6)


if __name__ == "__main__":
    which = sys.argv[2:] or ["flight_b", "flight_c", "war_b", "war_c"]
    for name in which:
        print(name, round(globals()[name](), 1), "s", flush=True)
