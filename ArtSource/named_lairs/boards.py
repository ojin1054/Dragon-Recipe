import sys, os
from PIL import Image, ImageDraw, ImageFont
import scenes
out = sys.argv[1]
os.makedirs(out, exist_ok=True)
F = 'C:/Windows/Fonts/malgun.ttf'; FB = 'C:/Windows/Fonts/malgunbd.ttf'
ft, fs, fc, fcb = ImageFont.truetype(FB, 26), ImageFont.truetype(F, 17), ImageFont.truetype(F, 15), ImageFont.truetype(FB, 18)
ids = ['cockatrice', 'peryton', 'serpent', 'chimera', 'manticore', 'gargoyle']
only = sys.argv[2:] 
for idx, (title, sub, variants) in enumerate(scenes.NAMED):
    if only and ids[idx] not in only: continue
    W, PH, PW, CAP, TOP, GAP = 3 * 520 + 4 * 12, 380, 520, 62, 64, 12
    board = Image.new('RGB', (W, TOP + PH + CAP + 10), (28, 30, 34))
    d = ImageDraw.Draw(board)
    d.text((14, 12), title, font=ft, fill=(240, 236, 226))
    tw = d.textlength(title, font=ft)
    d.text((14 + tw + 16, 20), sub, font=fs, fill=(170, 176, 186))
    for k, (name, desc, fn) in enumerate(variants):
        im = fn()
        x = GAP + k * (PW + GAP)
        board.paste(im, (x, TOP))
        d.text((x + 4, TOP + PH + 8), name, font=fcb, fill=(240, 220, 160))
        d.text((x + 4, TOP + PH + 34), desc, font=fc, fill=(200, 204, 210))
        print(title, name, flush=True)
    board.save(os.path.join(out, f'{idx+1}_{ids[idx]}.png'))
