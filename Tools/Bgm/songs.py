"""장면별 배경음악 세 곡 (직접 작곡). 실행하면 out/ 에 wav를 쓴다."""
import os
import sys
from synth import *

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)


def melody(song, inst, bar0, notes, gain, pan=0.0, transpose=0):
    """notes: 마디 안 (박, 길이, 음) 목록을 마디마다"""
    for b, bar_notes in enumerate(notes):
        for beat, dur, m in bar_notes:
            song.note(inst, m + transpose, bar0 + b, beat, dur, gain, pan)


# ───────── 둥지: F장조 75 BPM, 기타 아르페지오 + 플루트 + 셀레스타, 북 없음 ─────────

def nest():
    s = Song(75, 16)
    prog = ["F", "Dm", "Bb", "C", "F", "Am", "Bb", "C", "Dm", "Bb", "F", "C", "Bb", "C", "F", "F"]
    for bar, c in enumerate(prog):
        v = voicing(c, 53)
        b = bass_note(c, 41)
        # 기타: 베이스-5도-옥타브-3도 … 8분음표
        pattern = [b, v[2], v[0] + 12, v[1] + 12, v[2] + 12, v[1] + 12, v[0] + 12, v[2]]
        for i, m in enumerate(pattern):
            s.note(guitar, m, bar, i * 0.5, 0.5, 0.20 if i else 0.15, pan=-0.25)
        # 따뜻한 현악 패드
        for m in v:
            s.note(pad, m, bar, 0, 4, 0.06, pan=0.2)
        s.note(pad, b + 12, bar, 0, 4, 0.03)
    # 마디 8·16 끝에 하프 글리산도
    for bar in (7, 15):
        up = [53, 57, 60, 65, 67, 69, 72, 77]
        for i, m in enumerate(up):
            s.note(harp, m, bar, 2 + i * 0.25, 0.5, 0.12, pan=0.35)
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
    melody(s, flute, 0, fl, 0.32, pan=0.1)
    cel = [
        [(0, 1, 74), (1, 1, 77), (2, 2, 81)],
        [(0, 1, 77), (1, 1, 74), (2, 2, 70)],
        [(0, 1, 72), (1, 1, 77), (2, 1, 81), (3, 1, 79)],
        [(0, 3, 79), (3, 1, 76)],
    ]
    melody(s, bell, 8, cel, 0.22, pan=0.3)
    fl2 = [
        [(0, 2, 74), (2, 2, 77)],
        [(0, 2, 76), (2, 1, 79), (3, 1, 76)],
        [(0, 4, 77)],
        [(2, 1, 72), (3, 1, 70)],  # 처음으로 돌아가는 못갖춘마디
    ]
    melody(s, flute, 12, fl2, 0.32, pan=0.1)
    return s.render(os.path.join(OUT, "bgm_nest_composed.wav"), wet=0.3, rt=2.8)


# ───────── 비행: D장조 110 BPM, 현악 오스티나토 + 호른 + 틴 휘슬 + 하프 + 북 ─────────

def flight():
    s = Song(110, 32)
    a = ["D", "A", "Bm", "G", "D", "A", "G", "A"]
    c = ["Bm", "G", "D", "A", "Bm", "G", "Em", "A"]
    prog = a + a + c + a
    for bar, ch in enumerate(prog):
        v = voicing(ch, 55)
        b = bass_note(ch, 38)
        sect = bar // 8
        # 현악 8분 오스티나토 (근음-5도-옥타브-5도)
        pat = [v[0], v[2], v[0] + 12, v[2]] * 2
        for i, m in enumerate(pat):
            s.note(stacc, m, bar, i * 0.5, 0.5, 0.16 if i % 2 else 0.2, pan=-0.3)
        # 저음 현악 길게
        s.note(strings, b, bar, 0, 4, 0.22, pan=0.0)
        if sect >= 1:
            for m in v:
                s.note(strings, m + 12, bar, 0, 4, 0.05, pan=0.3)
        # 하프: 두 마디마다 위로 쓸어 올림
        if bar % 2 == 1:
            run = [v[0] + 12, v[1] + 12, v[2] + 12, v[0] + 24, v[1] + 24, v[2] + 24, v[0] + 36, v[1] + 36]
            for i, m in enumerate(run):
                s.note(harp, m, bar, 2 + i * 0.25, 0.4, 0.09, pan=0.45)
        # 북: 프레임 드럼 박마다, 둘째 부분부터 타이코
        for beat in range(4):
            s.hit(frame_drum, bar, beat, 0.22 if beat % 2 == 0 else 0.15, pan=0.1)
            s.hit(shaker, bar, beat + 0.5, 0.5, pan=-0.4)
        if sect >= 1:
            s.hit(taiko, bar, 0, 0.35)
            if bar % 4 == 3:
                for i, bt in enumerate((2, 2.5, 3, 3.5)):
                    s.hit(taiko, bar, bt, 0.2 + 0.05 * i)
    p1 = [
        [(0, 1.5, 69), (1.5, 0.5, 74), (2, 2, 78)],
        [(0, 3, 76), (3, 1, 73)],
        [(0, 1.5, 74), (1.5, 0.5, 71), (2, 2, 78)],
        [(0, 2, 79), (2, 1, 78), (3, 1, 76)],
        [(0, 1.5, 78), (1.5, 0.5, 76), (2, 2, 74)],
        [(0, 2, 73), (2, 2, 76)],
        [(0, 1, 74), (1, 1, 71), (2, 1, 67), (3, 1, 71)],
        [(0, 4, 69)],
    ]
    p2 = [
        [(0, 3, 78), (3, 1, 76)],
        [(0, 2, 74), (2, 2, 71)],
        [(0, 1, 69), (1, 1, 74), (2, 1, 78), (3, 1, 81)],
        [(0, 4, 76)],
        [(0, 1.5, 78), (1.5, 0.5, 79), (2, 2, 81)],
        [(0, 2, 83), (2, 1, 81), (3, 1, 79)],
        [(0, 2, 79), (2, 1, 78), (3, 1, 76)],
        [(0, 2, 76), (2, 2, 73)],
    ]
    melody(s, horn, 0, p1, 0.22, pan=-0.1, transpose=-12)
    melody(s, horn, 8, p1, 0.26, pan=-0.1, transpose=-12)
    melody(s, whistle, 8, p1, 0.16, pan=0.25, transpose=12)
    melody(s, horn, 16, p2, 0.28, pan=-0.1, transpose=-12)
    melody(s, strings, 16, p2, 0.12, pan=0.25)
    melody(s, horn, 24, p1, 0.28, pan=-0.1, transpose=-12)
    melody(s, whistle, 24, p1, 0.18, pan=0.25, transpose=12)
    return s.render(os.path.join(OUT, "bgm_flight_composed.wav"), wet=0.22, rt=2.4)


# ───────── 전투: D단조 140 BPM, 저음 금관 오스티나토 + 끊는 현악 + 타이코·스네어 + 호른 ─────────

def war():
    s = Song(140, 32)
    a = ["Dm", "Dm", "Bb", "C", "Dm", "Dm", "Gm", "A"]
    b2 = ["Bb", "C", "Dm", "Dm", "Bb", "C", "A", "A"]
    prog = a + a + b2 + a
    for bar, ch in enumerate(prog):
        v = voicing(ch, 50)
        bn = bass_note(ch, 38)
        sect = bar // 8
        # 저음 금관: 따-앗 따따 앗따따 앗
        for bt in (0, 1, 1.5, 2.5, 3):
            s.note(brass_stab, bn, bar, bt, 0.5, 0.42, pan=-0.1)
            s.note(brass_stab, bn + 12, bar, bt, 0.5, 0.18, pan=-0.1)
        # 끊는 현악 16분: 근음-5도
        for i in range(16):
            m = v[0] + 12 if i % 2 == 0 else v[2] + 12
            s.note(stacc, m, bar, i * 0.25, 0.25, 0.12 if i % 4 else 0.17, pan=0.35)
        if sect >= 2:
            for m in v:
                s.note(strings, m + 12, bar, 0, 4, 0.05, pan=-0.3)
        # 타이코
        for bt, g in ((0, 0.5), (1.5, 0.3), (2, 0.42), (3.5, 0.25)):
            s.hit(taiko, bar, bt, g)
        if bar % 4 == 3:
            for i in range(8):
                s.hit(taiko, bar, 2 + i * 0.25, 0.15 + 0.03 * i, pan=(-0.3 if i % 2 else 0.3))
        # 스네어: 둘째 부분부터 2·4박, 8마디 끝에 연타
        if sect >= 1:
            s.hit(snare, bar, 1, 0.22, pan=0.15)
            s.hit(snare, bar, 3, 0.22, pan=0.15)
        if bar % 8 == 7:
            for i in range(8):
                s.hit(snare, bar, 2 + i * 0.25, 0.08 + 0.025 * i, pan=0.15)
            s.add(timpani(38, 1.0), s.at(bar, 3.5), 0.3)
        for bt in range(4):
            s.hit(shaker, bar, bt + 0.5, 0.4, pan=-0.5)
    p = [
        [(0, 1, 62), (1, 1.5, 69), (2.5, 0.5, 67), (3, 1, 69)],
        [(0, 3, 74), (3, 1, 72)],
        [(0, 1.5, 70), (1.5, 0.5, 69), (2, 2, 67)],
        [(0, 1.5, 72), (1.5, 0.5, 70), (2, 1, 69), (3, 1, 67)],
        [(0, 1, 69), (1, 1.5, 74), (2.5, 0.5, 76), (3, 1, 77)],
        [(0, 2, 76), (2, 2, 74)],
        [(0, 1, 70), (1, 1, 74), (2, 2, 79)],
        [(0, 2, 69), (2, 2, 73)],
    ]
    p2 = [
        [(0, 2, 77), (2, 2, 74)],
        [(0, 2, 76), (2, 2, 72)],
        [(0, 1, 74), (1, 1, 77), (2, 2, 81)],
        [(0, 1.5, 81), (1.5, 0.5, 79), (2, 2, 77)],
        [(0, 1, 77), (1, 1, 74), (2, 2, 70)],
        [(0, 1, 79), (1, 1, 76), (2, 2, 72)],
        [(0, 2, 73), (2, 2, 76)],
        [(0, 4, 81)],
    ]
    melody(s, horn, 8, p, 0.3, pan=-0.15, transpose=-12)
    melody(s, horn, 8, p, 0.14, pan=0.15)
    melody(s, horn, 16, p2, 0.3, pan=-0.15, transpose=-12)
    melody(s, horn, 16, p2, 0.16, pan=0.15)
    melody(s, horn, 24, p, 0.3, pan=-0.15, transpose=-12)
    melody(s, strings, 24, p, 0.14, pan=0.3, transpose=12)
    return s.render(os.path.join(OUT, "bgm_war_composed.wav"), wet=0.16, rt=2.0)


if __name__ == "__main__":
    which = sys.argv[2:] or ["nest", "flight", "war"]
    for name in which:
        secs = globals()[name]()
        print(name, round(secs, 1), "s")
