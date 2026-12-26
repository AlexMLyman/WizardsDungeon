# Redder staff heads (2026-12-25): three shapes in crimson and in scarlet, next to the current head.
# Run from this folder: python staff_reds.py
from PIL import Image, ImageDraw, ImageFont
src = Image.open('../../Assets/Sprites/weapons/staff.png').convert('RGBA')
BASE = {'s': (90, 88, 117), 't': (116, 143, 147), 'T': (170, 196, 200)}
REDS = {
 'Crimson': {'k': (70, 4, 22), 'd': (140, 8, 40), 'r': (208, 18, 58), 'b': (240, 52, 84), 'p': (255, 150, 165), 'w': (255, 240, 240)},
 'Scarlet': {'k': (80, 10, 8), 'd': (160, 22, 16), 'r': (228, 38, 28), 'b': (255, 76, 50), 'p': (255, 150, 128), 'w': (255, 244, 230)},
}
HEADS = {
 '1. Same shape': [
  "................", "................", "................", "................",
  ".....bbr........",
  "....bprrr.......",
  "....brrrdt......",
  "....rrddtt......",
  ".....ddtsst.....",
  "......ssst......",
  "........tss.....",
  "..........ss....",
 ],
 '2. Faceted gem': [
  "................", "................", "................",
  "....kkkk........",
  "...kbwbrk.......",
  "...kpbrrdk......",
  "...kbrrrdk......",
  "...krrrddkt.....",
  "....kdddkttt....",
  ".....kkkssst....",
  "........tss.....",
  "..........ss....",
 ],
 '3. Gem in prongs': [
  "................",
  "..T....T........",
  "..t.kk.t........",
  "..tkbrrkt.......",
  "..kwbrrrdk......",
  "..kbrrrrdk......",
  "..krrrrddk......",
  "..tkrrddkt......",
  "...tkddkt.......",
  "....tttsss......",
  "......sss.......",
  "........tss.....",
 ],
}
def build(rows, pal):
    C = dict(BASE, **pal)
    im = src.copy()
    ImageDraw.Draw(im).rectangle((0, 0, 15, 11), fill=(0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != '.': im.putpixel((x, y), C[ch] + (255,))
    return im
f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 22)
Z, CW, CH = 7, 300, 230
out = Image.new('RGB', (CW * 4, 40 + CH * 2), (24, 22, 26))
d = ImageDraw.Draw(out)
def cell(col, row, name, im):
    x, y = col * CW, 40 + row * CH
    d.text((x + 10, y + 2), name, font=f, fill=(240, 230, 210))
    big = im.crop((0, 0, 24, 24)).resize((24 * Z, 24 * Z), Image.NEAREST)   # the head, close up
    bg = Image.new('RGBA', big.size, (12, 12, 14, 255)); bg.alpha_composite(big)
    out.paste(bg.convert('RGB'), (x + 10, y + 32))
    small = im.resize((96, 96), Image.NEAREST)   # the whole staff, about its size on screen
    bg = Image.new('RGBA', small.size, (40, 36, 44, 255)); bg.alpha_composite(small)
    out.paste(bg.convert('RGB'), (x + 20 + 24 * Z, y + 32 + 24 * Z - 96))
cell(0, 0, 'Now', src)
d.text((10, 40 + CH + 2), 'Top row: crimson\nBottom row: scarlet', font=f, fill=(240, 230, 210))
for r, (rname, pal) in enumerate(REDS.items()):
    for c, (hname, rows) in enumerate(HEADS.items()):
        im = build(rows, pal)
        cell(c + 1, r, rname + ' ' + hname, im)
d.text((10, 8), 'Close up, and the whole staff at about its size on screen', font=f, fill=(180, 170, 160))
out.save('staff_reds.png')
