# The staff's gem shot, drawn better (2026-12-26): a cut gem in crimson, scarlet and white that spins as it flies,
# the squeeze on the staff, the shatter, and the shot in the Arena with and without a small halo.
# Run from this folder: python staff_gemshot.py
from PIL import Image, ImageDraw, ImageFont
import math
C, S, W = (150, 10, 44), (236, 40, 28), (255, 240, 232)
COL = {'c': C, 's': S, 'w': W}
def sprite(rows):
    im = Image.new('RGBA', (max(len(r) for r in rows), len(rows)))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in COL: im.putpixel((x, y), COL[ch] + (255,))
    return im
# A cut gem seen from the side (flat table on top, point below), spinning about its upright axis:
# wide, turning, edge-on, turning back. The facet line and the glint slide across as it turns.
FRAMES = [
 ["..cccc..",
  ".cwsscsc",
  "cwssscssc"[:8],
  "cccccccc",
  ".csscsc.",
  "..cscc..",
  "...cc...",
  "........"],
 ["...ccc..",
  "..cwscc.",
  ".cwsscsc",
  ".ccccccc",
  "..cscsc.",
  "...ccc..",
  "....c...",
  "........"],
 ["...cc...",
  "...wc...",
  "..cwsc..",
  "..cccc..",
  "..cssc..",
  "...cc...",
  "...cc...",
  "........"],
 ["..ccc...",
  ".ccsswc.",
  "cscsswc."[:7] + "c",
  "ccccccc.",
  ".cscsc..",
  "..ccc...",
  "...c....",
  "........"],
]
# Shards it breaks into: little chips of the gem, two or three pixels each.
SHARDS = [["cs", ".s"], ["sw"], ["c", "s"], ["sc", "c."], ["ws"], ["s.", "cs"]]

f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 20)
fs = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 16)
out = Image.new('RGBA', (1260, 1150), (24, 22, 26, 255)); d = ImageDraw.Draw(out)
def panel(im, x, y, z, w=None, h=None):
    big = im.resize((im.width * z, im.height * z), Image.NEAREST)
    w = w or big.width; h = h or big.height
    bg = Image.new('RGBA', (w, h), (12, 12, 14, 255)); bg.alpha_composite(big, ((w - big.width) // 2, (h - big.height) // 2))
    out.alpha_composite(bg, (x, y))

d.text((10, 6), 'The gem shot: a cut gem, crimson and scarlet with a white glint, spinning as it flies (4 frames, 8x8)', font=f, fill=(240, 230, 210))
for i, fr in enumerate(FRAMES):
    panel(sprite(fr), 10 + i * 130, 40, 12, 120, 120)
d.text((540, 50), 'Next to the staff\'s gem and the goblin\nmage\'s fireball, at the same zoom:', font=fs, fill=(180, 170, 160))
staff = Image.open('../../Assets/Sprites/weapons/staff.png').convert('RGBA')
fire = Image.open('../../Assets/Sprites/enemies/fireball.png').convert('RGBA').crop((0, 0, 8, 8))
panel(staff.crop((2, 2, 12, 12)), 540, 100, 6, 70, 70); panel(sprite(FRAMES[0]), 620, 100, 6, 70, 70); panel(fire, 700, 100, 6, 70, 70)

# Firing on the staff: the motes squeeze into the gem, it flashes, the gem shot leaves from it.
d.text((10, 180), 'Firing: the 3 motes squeeze into the staff\'s gem, it flashes, and the gem shot leaves. The motes come back out after.', font=f, fill=(240, 230, 210))
gx, gy = 6.5, 6.5
for i, (r, step) in enumerate([(1.0, 0), (0.55, 0), (0.2, 0), (0, 1), (0, 2), (0.6, 3)]):
    cell = Image.new('RGBA', (22, 16)); cell.alpha_composite(staff.crop((0, 0, 22, 16)))
    px = cell.load()
    if step == 1:
        for y in range(16):
            for x in range(22):
                p = px[x, y]
                if p[3] and p[0] > 1.6 * p[1] and p[0] > 120: px[x, y] = (255, 200, 180, 255) if p[1] > 60 else (255, 96, 64, 255)
    for k in range(3):
        if r == 0: break
        a = k * 2.1 + i * 0.6
        x = gx + math.cos(a) * 6 * r; y = gy + math.sin(a) * 2.5 * r + math.cos(a) * 1.5 * r
        cell.putpixel((max(0, min(21, round(x))), max(0, min(15, round(y)))), (255, 190, 160, 255) if math.sin(a) > 0 else S + (255,))
    if step == 2:
        cell.alpha_composite(sprite(FRAMES[1]).crop((1, 1, 8, 8)), (0, 0))
    panel(cell, 10 + i * 205, 212, 9, 198, 144)
    d.text((10 + i * 205, 360), ['resting', 'pulling in', 'squeezed', 'flash', 'the gem shot leaves', 'motes return'][i], font=fs, fill=(180, 170, 160))

# The hit: a white flash, then it breaks into chips of gem that fly out, fall and bounce.
d.text((10, 395), 'The hit: a white flash, then the gem breaks into chips of itself that fly out, fall and bounce.', font=f, fill=(240, 230, 210))
vel = [(-1.1, -1.5), (1.2, -1.7), (1.7, -0.7), (-1.7, -0.5), (0.3, -2.1), (-0.4, -1.1)]
for i in range(6):
    cell = Image.new('RGBA', (32, 24))
    if i == 0: cell.alpha_composite(sprite(FRAMES[0]), (12, 8))
    elif i == 1:
        for y in range(24):
            for x in range(32):
                dd = math.hypot(x - 15.5, y - 11.5)
                if 3.4 < dd < 4.6 and (abs(x - 15.5) < 1 or abs(y - 11.5) < 1 or abs(abs(x - 15.5) - abs(y - 11.5)) < 1): cell.putpixel((x, y), W + (255,))
                elif dd < 2.2: cell.putpixel((x, y), W + (255,)) if dd < 1.2 else cell.putpixel((x, y), S + (255,))
    else:
        tt = (i - 1.6) * 0.42
        for sh, (vx, vy) in zip(SHARDS, vel):
            x = 15.5 + vx * 8 * tt; y = 11.5 + vy * 8 * tt + 10 * tt * tt
            if y > 19: y = 19 - (y - 19) * 0.35
            spr = sprite(sh)
            if i >= 4 and int(x * 3) % 2: spr = spr.transpose(Image.FLIP_LEFT_RIGHT)   # tumbling
            cell.alpha_composite(spr, (max(0, min(30, round(x))), max(0, min(21, round(y)))))
    ImageDraw.Draw(cell).line((0, 21, 31, 21), fill=(70, 66, 80, 255))
    panel(cell, 10 + i * 205, 428, 6)
    d.text((10 + i * 205, 576), ['it lands', 'white flash', 'it breaks', 'chips fly', 'they fall', 'and bounce'][i], font=fs, fill=(180, 170, 160))

# In the Arena, about as big as it would be, with and without a small halo.
d.text((10, 612), 'In the Arena at about its real size: without a halo (left), with a faint one (right).', font=f, fill=(240, 230, 210))
bg = Image.open('arena_frame.png').convert('RGBA').crop((560, 250, 1180, 530))
for k, halo in enumerate((False, True)):
    im = bg.copy()
    for (x, y, z, fr) in [(470, 170, 7, 0), (300, 150, 5, 1), (150, 140, 3, 3)]:   # three moments, smaller as it goes
        spr = sprite(FRAMES[fr]); big = spr.resize((8 * z, 8 * z), Image.NEAREST)
        if halo:
            ov = Image.new('RGBA', im.size); od = ImageDraw.Draw(ov)
            for rr, a in ((2.4, 40), (1.7, 60), (1.15, 80)):
                R = 4 * z * rr; od.ellipse((x - R, y - R, x + R, y + R), fill=S + (a,))
            im.alpha_composite(ov)
        im.alpha_composite(big, (x - 4 * z, y - 4 * z))
    out.alpha_composite(im, (10 + k * 630, 644))
out.convert('RGB').save('staff_gemshot.png')
