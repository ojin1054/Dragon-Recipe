import math
from PIL import Image, ImageDraw, ImageFont
F='C:/Windows/Fonts/malgun.ttf'; FB='C:/Windows/Fonts/malgunbd.ttf'
ft, f, fs = ImageFont.truetype(FB, 24), ImageFont.truetype(F, 16), ImageFont.truetype(F, 14)
W, H = 1608, 760
im = Image.new('RGB', (W, H), (28, 30, 34)); d = ImageDraw.Draw(im, 'RGBA')
d.text((14, 12), '거처 위치 제안 — 둥지에서 멀리 (먼 둥지 하나를 위에서 본 모습, 단위 m)', font=ft, fill=(240, 236, 226))
# 지도: 둥지 (0,0), 구역 가운데 (0,190) 북쪽이 위
cx, cy, sc = 420, 690, 0.95
def P(x, z): return (cx + x * sc, cy - z * sc)
d.rectangle([40, 60, 800, 740], fill=(44, 58, 40))
# 폭풍 안쪽 경계 (구역 가운데에서 300m)
ac = (0, 190)
def circ(c, r, **kw):
    x, y = P(*c); d.ellipse([x - r * sc, y - r * sc, x + r * sc, y + r * sc], **kw)
circ(ac, 300, outline=(150, 170, 220, 200), width=3)
circ(ac, 300 + 120, outline=(150, 170, 220, 90), width=2)
# 사냥 구역 320m 네모
x0, y0 = P(-160, 190 + 160); x1, y1 = P(160, 190 - 160)
d.rectangle([x0, y0, x1, y1], fill=(90, 120, 70, 120), outline=(160, 200, 120), width=2)
# 지금 서식지가 놓이는 범위: 구역 안, 둥지에서 110~385m
for r, a in ((170, 160), (110, 90)):
    pass
# 지금 자리 예시 (씨앗으로 고르면 대개 170~300m)
cur = [(-90, 150), (120, 190), (40, 260), (-130, 230)]
for (x, z) in cur:
    px, py = P(x, z); d.ellipse([px - 9, py - 9, px + 9, py + 9], fill=(220, 90, 70, 150))
# 제안 부채꼴: 구역 가운데에서 270~290m, 앞쪽 ±45°
pts = []
for k in range(0, 31):
    a = math.radians(-45 + 90 * k / 30); pts.append(P(ac[0] + math.sin(a) * 290, ac[1] + math.cos(a) * 290))
for k in range(30, -1, -1):
    a = math.radians(-45 + 90 * k / 30); pts.append(P(ac[0] + math.sin(a) * 250, ac[1] + math.cos(a) * 250))
d.polygon(pts, fill=(255, 210, 90, 110), outline=(255, 210, 90))
for a in (-30, 0, 30):
    r = math.radians(a); x, z = ac[0] + math.sin(r) * 275, ac[1] + math.cos(r) * 275
    px, py = P(x, z); d.ellipse([px - 11, py - 11, px + 11, py + 11], fill=(255, 220, 110), outline=(60, 40, 0), width=2)
# 둥지
nx, ny = P(0, 0); d.ellipse([nx - 14, ny - 14, nx + 14, ny + 14], fill=(240, 240, 240), outline=(30, 30, 30), width=3)
d.text((nx + 18, ny - 12), '둥지 (바위산)', font=f, fill=(240, 240, 240))
d.text(P(-150, 190 + 150), '사냥 구역 320m', font=fs, fill=(200, 230, 170))
d.text((52, 70), '폭풍 안쪽 경계 (구역 가운데에서 300m)', font=fs, fill=(170, 190, 230))
# 거리 화살표
ax_, ay_ = P(0, 0); bx, by = P(0, 190 + 275)
d.line([ax_, ay_ - 16, bx, by + 14], fill=(255, 220, 110), width=2)
d.text((bx + 12, by + 40), '둥지에서 약 465m', font=f, fill=(255, 220, 110))
d.text((nx + 18, ny + 10), '↓ 고향 쪽', font=fs, fill=(190, 190, 190))
d.text(P(-150, 510), '다음 둥지까지 1,500m 넘게 ↑', font=fs, fill=(190, 190, 190))
# 설명
X = 830; Y = 70
def line(t, fnt=f, col=(220, 224, 230), dy=28):
    global Y; d.text((X, Y), t, font=fnt, fill=col); Y += dy
d.ellipse([X, Y + 4, X + 16, Y + 20], fill=(220, 90, 70, 150)); d.text((X + 26, Y), '지금 (R-349): 사냥 구역 안, 둥지에서 170m 넘게', font=f, fill=(230, 160, 150)); Y += 26
line('    → 못 찾으면 128m, 110m까지 줄여 다시 찾는다. 대개 둥지에서 150~300m', fs, (190, 190, 190), 34)
d.polygon([(X, Y + 18), (X + 8, Y + 2), (X + 16, Y + 18)], fill=(255, 210, 90)); d.text((X + 26, Y), '제안: 사냥 구역 밖, 폭풍 경계 안쪽 띠', font=f, fill=(255, 220, 120)); Y += 30
for t in ['· 구역 가운데에서 250~290m, 둥지 반대쪽(앞) ±45° 부채꼴',
          '· 둥지에서 약 430~480m (지금의 2~3배). 둥지 바위산에서는 안 보이고,',
          '   사냥 구역을 가로질러 더 나아가야 만난다',
          '· 폭풍 띠 안쪽이라 둥지를 찾은 뒤(폭풍이 걷힌 뒤)에만 닿는다',
          '· 평지를 못 찾으면 각도를 ±70°로, 거리를 230m까지만 줄인다',
          '   (지금처럼 110m까지 내려오지 않게: 최소 둥지에서 400m)',
          '· 마을·길(TribeRoutes)·착지대·물·산은 지금처럼 피한다',
          '· 바위굴은 둥지가 굴 안 깊숙이 있어 같은 규칙이면 더 멀어진다',
          '· 고향은 폭풍이 없어 같은 거리(구역 가운데에서 250~290m)만 쓴다']:
    line(t, fs, (210, 214, 220), 26)
Y += 14
line('거처 크기: 지금 서식지 반지름 15m → 시안 기준 20~30m (첨탑·고목은 높이 30m)', fs, (190, 200, 210), 26)
line('덤비는 거리 150m · 돌아가는 거리는 지금 그대로 (거처 기준)', fs, (190, 200, 210), 26)
im.save('C:/Users/gyujin/Documents/GitHub/Dragon-Recipe/Docs/NamedLairs/0_placement.png')
