# Staff shot as a drawn orb (2026-12-26): three orb designs in crimson, scarlet and white, how the motes squeeze into
# the shot, and how the orb shatters. Run from this folder: python staff_orb.py
from PIL import Image, ImageDraw, ImageFont
import math
C, S, W = (150, 10, 44), (236, 40, 28), (255, 240, 232)     # crimson, scarlet, white
COL = {'c': C, 's': S, 'w': W}
def sprite(rows):
    im = Image.new('RGBA', (len(rows[0]), len(rows)))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch in COL: im.putpixel((x, y), COL[ch] + (255,))
    return im
ORBS = {
 '1. Plain orb: the white glint turns round it': [
  ["..cccc..", ".csssc..", "cswssscc"[:8], "csssssc.", "csssssc.", ".csssc..", "..ccc...", "........"],
 ],
}
# Drawn properly below: each design is a list of 8x8 frames.
def ring(frame, glint_at):
    rows = []
    for y in range(8):
        r = ''
        for x in range(8):
            d = math.hypot(x - 3.5, y - 3.5)
            ch = '.' if d > 3.9 else 'c' if d > 2.7 else 's'
            r += ch
        rows.append(list(r))
    gx, gy = glint_at
    rows[gy][gx] = 'w'
    return [''.join(r) for r in rows]
plain = [ring(i, p) for i, p in enumerate([(2, 2), (4, 2), (5, 4), (2, 4)])]
gem = [
 ["...c....", "..csc...", ".cswsc..", "cssssscc"[:7] + ".", ".cssssc.", "..cssc..", "...cc...", "........"],
 ["....c...", "...csc..", "..csssc.", ".cswsssc", "..csssc.", "...csc..", "....c...", "........"],
 ["...cc...", "..cssc..", ".csssc..", ".cswsssc", ".cssssc.", "..csc...", "...c....", "........"],
]
def orbit(i):
    rows = [list(r) for r in ring(0, (2, 2))]
    big = Image.new('RGBA', (12, 12))
    small = sprite([''.join(r) for r in rows])
    big.alpha_composite(small, (2, 2))
    for k in range(2):   # two motes going round it
        a = i * math.pi / 2 + k * math.pi
        x, y = 5.5 + math.cos(a) * 5.5, 5.5 + math.sin(a) * 2.5 - math.cos(a) * 1.5
        big.putpixel((max(0, min(11, round(x))), max(0, min(11, round(y)))), (W if math.sin(a) > -0.2 else S) + (255,))
    return big
designs = [('1. Plain orb', 'A round orb; its white glint\nturns round it', [sprite(f) for f in plain]),
           ('2. Gem shot', 'A small copy of the staff\'s\ngem, tumbling', [sprite(f) for f in gem]),
           ('3. Orb with motes', 'The orb carries two of\nthe staff\'s motes round it', [orbit(i) for i in range(4)])]

f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 20)
fs = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 16)
Z = 10
out = Image.new('RGBA', (1260, 900), (24, 22, 26, 255)); d = ImageDraw.Draw(out)
d.text((10, 6), 'The shot: 3 colors (crimson, scarlet, a white glint), drawn and animated like the goblin mage\'s fireball', font=f, fill=(240, 230, 210))
for k, (name, note, frames) in enumerate(designs):
    x0 = 10 + k * 420
    d.text((x0, 40), name, font=f, fill=(240, 230, 210)); d.multiline_text((x0, 64), note, font=fs, fill=(180, 170, 160))
    for i, fr in enumerate(frames):
        big = fr.resize((fr.width * Z, fr.height * Z), Image.NEAREST)
        bg = Image.new('RGBA', (120, 120), (12, 12, 14, 255)); bg.alpha_composite(big, ((120 - big.width) // 2, (120 - big.height) // 2))
        out.alpha_composite(bg, (x0 + (i % 3) * 128, 110 + (i // 3) * 128))

# The motes squeeze into the shot, on the staff.
staff = Image.open('../../Assets/Sprites/weapons/staff.png').convert('RGBA')
d.text((10, 380), 'Firing: the 3 motes squeeze into the gem, it flashes, and the orb leaves. The motes come back out after.', font=f, fill=(240, 230, 210))
gx, gy = 6.5, 6.5
for i, (r, show_orb) in enumerate([(1.0, 0), (0.55, 0), (0.2, 0), (0, 1), (0, 2), (0.6, 3)]):
    cell = Image.new('RGBA', (20, 16)); cell.alpha_composite(staff.crop((0, 0, 20, 16)))
    px = cell.load()
    if r == 0 and show_orb == 1:
        for y in range(16):
            for x in range(20):
                p = px[x, y]
                if p[3] and p[0] > 1.6 * p[1] and p[0] > 120: px[x, y] = (255, 200, 180, 255) if p[1] > 60 else (255, 90, 60, 255)
    for k in range(3):
        if r == 0: break
        a = k * 2.1 + i * 0.6
        x = gx + math.cos(a) * 6 * r; y = gy + math.sin(a) * 2.5 * r + math.cos(a) * 1.5 * r
        cell.putpixel((max(0, min(19, round(x))), max(0, min(15, round(y)))), (255, 190, 160, 255) if math.sin(a) > 0 else S + (255,))
    if show_orb >= 2:
        o = sprite(plain[0]).resize((8, 8))
        ox = round(gx - 4 - (show_orb - 1) * 5); oy = round(gy - 4 - (show_orb - 1) * 5)
        if ox > -8: cell.alpha_composite(o, (max(0, ox), max(0, oy)), (max(0, -ox), max(0, -oy)))
    big = cell.resize((20 * 9, 16 * 9), Image.NEAREST)
    bg = Image.new('RGBA', big.size, (12, 12, 14, 255)); bg.alpha_composite(big)
    out.alpha_composite(bg, (10 + i * 205, 412))
    d.text((10 + i * 205, 560), ['resting', 'pulling in', 'squeezed', 'flash', 'the orb leaves', 'motes return'][i], font=fs, fill=(180, 170, 160))

# The shatter: the orb breaks into a few shards in its own colors, which fly out and bounce.
d.text((10, 600), 'The hit: a white flash, then the orb breaks into shards of its own colors that fly out, fall and bounce.', font=f, fill=(240, 230, 210))
shards = [((1, 0), 'cs', (-1.0, -1.4)), ((0, 1), 'sw', (1.2, -1.6)), ((1, 1), 'sc', (1.6, -0.6)), ((0, 0), 'c', (-1.6, -0.4)),
          ((1, 0), 'ss', (0.3, -2.0)), ((0, 1), 'w', (-0.5, -1.8))]
for i in range(6):
    cell = Image.new('RGBA', (32, 24)); cd = ImageDraw.Draw(cell)
    t = i * 0.12
    if i == 0:
        cell.alpha_composite(sprite(plain[0]), (12, 8))
    elif i == 1:
        for y in range(24):
            for x in range(32):
                dd = math.hypot(x - 15.5, y - 11.5)
                if 3.2 < dd < 4.6: cell.putpixel((x, y), W + (255,))
                elif dd < 2.5: cell.putpixel((x, y), S + (255,))
    else:
        for (sx, sy), cols, (vx, vy) in shards:
            tt = (i - 1) * 0.35
            x = 15.5 + vx * 7 * tt; y = 11.5 + vy * 7 * tt + 9 * tt * tt
            if y > 21: y = 21 - (y - 21) * 0.3
            for j, ch in enumerate(cols):
                cell.putpixel((max(0, min(31, round(x) + j)), max(0, min(23, round(y)))), COL[ch] + (255,))
        if i == 2:
            for y in range(24):
                for x in range(32):
                    if 5.5 < math.hypot(x - 15.5, y - 11.5) < 6.5 and (x + y) % 2 == 0: cell.putpixel((x, y), C + (255,))
    cd.line((0, 22, 31, 22), fill=(70, 66, 80, 255))
    big = cell.resize((32 * 6, 24 * 6), Image.NEAREST)
    bg = Image.new('RGBA', big.size, (12, 12, 14, 255)); bg.alpha_composite(big)
    out.alpha_composite(bg, (10 + i * 205, 632))
    d.text((10 + i * 205, 780), ['the orb lands', 'white flash', 'it breaks', 'shards fly', 'they fall', 'and bounce'][i], font=fs, fill=(180, 170, 160))
d.text((10, 820), 'Each shot could also carry a small halo (like the torches\') or none. Glows are allowed, but not required.', font=f, fill=(180, 170, 160))
out.convert('RGB').save('staff_orb.png')
