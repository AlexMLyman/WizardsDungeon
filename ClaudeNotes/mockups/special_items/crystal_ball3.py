# Crystal ball, round 2 (Alex, 2027-01-01): no stand, no mist inside; the orb a pixel rounder; rings of mist around it
# on their own sprite (like the book's runes or the amulet's cord), the far half behind the orb, the near half in front.
from PIL import Image, ImageDraw
import math
exec(open('crystal_ball.py').read().split('def ramp_fill')[0])
SZ = 48
def orb(R, c=SZ / 2):
    im = Image.new('RGBA', (SZ, SZ), (0, 0, 0, 0)); px = im.load()
    # globe() works on a 32 canvas; draw on one and paste centred
    g = Image.new('RGBA', (32, 32), (0, 0, 0, 0)); globe(g.load(), 16, 16, R, mist=False)
    im.paste(g, (int(c - 16), int(c - 16)), g); return im

BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]
# pearly white (Alex, 2027-01-01: not so pink), from the 32 Rogues palette
M_PALE = (222, 249, 252); M_MID = (205, 209, 236); M_PINK = (165, 181, 212)
def ring(R, tilt, spin, width, wisps=3, seed=0.0, c=SZ / 2, front=True):
    # A band of mist round the orb, per pixel: an ellipse R wide and R*tilt tall, turned by spin. The band swells into
    # wisps in places and thins between them, a solid pale core with a dithered pink-violet fringe. front: the near
    # (lower) half, drawn over the orb; otherwise the far half, drawn behind it and a little dimmer.
    im = Image.new('RGBA', (SZ, SZ), (0, 0, 0, 0)); px = im.load()
    cs, sn = math.cos(-spin), math.sin(-spin)
    for yy in range(SZ):
        for xx in range(SZ):
            dx, dy = xx + 0.5 - c, yy + 0.5 - c
            u = dx * cs - dy * sn; v = dx * sn + dy * cs
            if (v > 0) != front: continue
            t = math.atan2(v / tilt, u)
            r = math.hypot(u, v / tilt)
            dens = 0.5 + 0.5 * math.cos(wisps * t + seed)
            w = width * (0.45 + 0.9 * dens)                  # half-thickness in pixels, across the band
            off = abs(r - R) * tilt * 1.6 + abs(r - R) * (1 - tilt) * 0.4
            if off > w: continue
            core = 1 - off / w
            b = (BAYER[(yy & 3) * 4 + (xx & 3)] + 0.5) / 16
            v2 = core * (0.55 + 0.45 * dens) * (1.0 if front else 0.75)
            if v2 > 0.62: px[xx, yy] = M_PALE + (255,)
            elif v2 > 0.35: px[xx, yy] = M_MID + (255,)
            elif v2 > b * 0.6: px[xx, yy] = M_PINK + (255,)
    return im

def compose(R, rings):
    back = Image.new('RGBA', (SZ, SZ), (0, 0, 0, 0)); front = back.copy()
    for a in rings: back.alpha_composite(ring(*a, front=False))
    for a in rings: front.alpha_composite(ring(*a, front=True))
    im = back.copy(); im.alpha_composite(orb(R)); im.alpha_composite(front); return im

orbs = [('R10', orb(10.0))]
styles = [
    ('A one wisp ring', [(15, 0.3, -0.18, 1.6, 3, 0.0)]),
    ('B two crossing rings', [(15, 0.3, -0.35, 1.3, 2, 0.0), (14, 0.3, 0.4, 1.2, 3, 1.5)]),
    ('C a wide and a tight ring', [(17, 0.28, -0.1, 1.5, 3, 0.0), (12.5, 0.36, 0.25, 1.0, 2, 2.0)]),
]
S = 5; W = SZ * S
out = Image.new('RGBA', (20 + 3 * (W + 20), 60 + 2 * (W + 40) + 150), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
d.text((20, 8), 'round 3: orb R10, rings of mist in pearly white (5x)', fill=(255, 210, 120))
for i, (n, im) in enumerate(orbs):
    x = 20 + i * (W + 20); big = im.resize((W, W), Image.NEAREST); out.paste(big, (x, 24), big); d.text((x, 24 + W), n, fill=(230, 230, 230))
y = 24 + W + 40
d.text((20, y - 16), 'rings of mist on their own sprite, far half behind, near half in front (orb R10)', fill=(255, 210, 120))
for i, (n, rg) in enumerate(styles):
    im = compose(10.0, rg); im.save('ball_mist_' + n[0] + '.png')
    x = 20 + i * (W + 20); big = im.resize((W, W), Image.NEAREST); out.paste(big, (x, y), big); d.text((x, y + W), n, fill=(230, 230, 230))
y += W + 40
d.text((20, y - 16), 'at 2x on black and grey', fill=(255, 210, 120))
for i, (n, rg) in enumerate(styles):
    for j, bg in enumerate([(0, 0, 0, 255), (120, 120, 126, 255)]):
        t = Image.new('RGBA', (SZ, SZ), bg); t.alpha_composite(compose(10.0, rg))
        out.paste(t.resize((96, 96), Image.NEAREST), (20 + i * (W + 20) + j * 110, y))
orb(10.0).save('ball_orb_R10.png')
out.save('crystal_ball_options3.png')
