# Staff head options (2026-12-24): the current 32 Rogues staff and three redrawn heads, same shaft and palette plus
# a dark red and a white. Run from this folder: python staff_heads.py
from PIL import Image, ImageDraw, ImageFont
src = Image.open('../../Assets/Sprites/weapons/staff.png').convert('RGBA')
C = {'s': (90, 88, 117), 't': (116, 143, 147), 'r': (166, 38, 44), 'p': (244, 138, 134),
     'd': (96, 16, 30), 'w': (255, 244, 238), 'k': (52, 8, 18), 'T': (170, 196, 200)}
HEADS = {
 'A. Faceted gem': [
  "................",
  "................",
  "................",
  "....kkkk........",
  "...kprrrk.......",
  "...kwprrdk......",
  "...krrrrdk......",
  "...krrrddkt.....",
  "....kdddkttt....",
  ".....kkkssst....",
  "........tss.....",
  "..........ss....",
 ],
 'B. Gem in prongs': [
  "................",
  "..T....T........",
  "..t.kk.t........",
  "..tkprrkt.......",
  "..kwprrrdk......",
  "..kprrrrdk......",
  "..krrrrddk......",
  "..tkrrddkt......",
  "...tkddkt.......",
  "....tttsss......",
  "......sss.......",
  "........tss.....",
 ],
 'C. Crystal shard': [
  "..w.............",
  "..pk............",
  "..prk...........",
  "...prk..........",
  "...prrk.........",
  "...kprrk........",
  "....kprdk.......",
  ".....kdddt......",
  "......kktst.....",
  ".......tsst.....",
  "........tss.....",
  "..........ss....",
 ],
}
def build(rows):
    im = src.copy()
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 15, 11), fill=(0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch != '.': im.putpixel((x, y), C[ch] + (255,))
    return im
f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 28)
opts = [('Now', src)] + [(k, build(v)) for k, v in HEADS.items()]
Z = 9
out = Image.new('RGB', (len(opts) * 300, 360), (24, 22, 26))
d = ImageDraw.Draw(out)
for i, (name, im) in enumerate(opts):
    d.text((i * 300 + 14, 8), name, font=f, fill=(240, 230, 210))
    big = im.resize((32 * Z, 32 * Z), Image.NEAREST)
    bg = Image.new('RGBA', big.size, (12, 12, 14, 255)); bg.alpha_composite(big)
    out.paste(bg.convert('RGB'), (i * 300 + 6, 50))
out.save('staff_heads.png')
for k, v in HEADS.items(): build(v).save('staff_head_' + k[0] + '.png')
