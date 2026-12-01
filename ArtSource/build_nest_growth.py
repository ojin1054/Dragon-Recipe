"""Growth-stage trim for the open rear rim of the dragon's nest."""
import math
import uuid
import re
from PIL import Image, ImageDraw, ImageFont
from build_fauna import Sculpt, render
from build_landscape import OUT, ROOT, save
from build_settlements import nursery


def point(angle, radius, height):
    a = math.radians(angle)
    return (radius*math.sin(a), height, radius*.84*math.cos(a))


def lining():
    m = Sculpt()
    for i in range(13):
        a = 61 + i*19.8
        for j, color in enumerate(("608469", "91a86d", "c7bb7d")):
            m.sweep([(*point(a-7+j*3, 2.00, .27), .045, .025),
                     (*point(a+j*3, 2.11+j*.07, .46+j*.08), .13, .07),
                     (*point(a+8+j*3, 2.18+j*.11, .62+j*.09), .008, .009)], color, 7)
    return m


def crown():
    m = Sculpt()
    for i,a in enumerate((78,112,147,180,213,248,282)):
        height = 1.10 if i%2 else .92
        for sign in (-1,1):
            m.sweep([(*point(a+sign*7,2.28,.26),.12,.11),
                     (*point(a+sign*5,2.33,.66),.105,.085),
                     (*point(a-sign*2,2.32,height),.065,.055),
                     (*point(a-sign*7,2.34,height+.13),.018,.017)], "896249" if sign==1 else "a1764f",7)
        m.sweep([(*point(a,2.28,.67),.06,.06), (*point(a,2.27,.89),.15,.13),
                 (*point(a,2.31,height+.27),.012,.012)], "deba73",6)
    return m


def merge(models):
    m = Sculpt()
    for part in models:
        start = len(m.vertices)
        m.vertices.extend(part.vertices)
        m.faces.extend(tuple(v+start for v in f) for f in part.faces)
        m.colors.extend(part.colors)
    return m


if __name__ == "__main__":
    green, wood = lining(), crown()
    for name, model in (("NestLeafRim",green),("NestBranchCrown",wood)):
        save(name,model)
        meta = OUT/(name+".landform.meta")
        if not meta.exists():
            s = (OUT/"Cottage.landform.meta").read_text()
            s = re.sub(r"(?m)^guid: .+$","guid: "+uuid.uuid5(uuid.NAMESPACE_URL,"dragon-recipe/"+name).hex,s)
            meta.write_text("\n".join(line.rstrip() for line in s.splitlines())+"\n")
    page = Image.new("RGB",(960,286),"#f4eedf")
    draw = ImageDraw.Draw(page)
    base = nursery()
    font = ImageFont.truetype("malgunbd.ttf",17)
    for i,(parts,width,label) in enumerate([([base],166,"해츨링 · 1배"),([base,green],232,"드레이크 · 1.4배"),([base,green,wood],318,"성체 · 1.96배")]):
        tile = render(merge(parts),width,round(width*.65))
        page.paste(tile,(160+i*320-width//2,218-tile.height),tile)
        draw.text((160+i*320,248),label,font=font,anchor="mm",fill="#363c35")
    page.save(ROOT/"Docs/NestGrowth.jpg",quality=94)
