# Crystal ball, round 4 (Alex, 2027-01-01): the whole ball a glossy pearly white, with light flashes of other colours
# so it looks opalescent; not pink. Rings of mist pearly too. All colours from the 32 Rogues palette.
from PIL import Image, ImageDraw
import math
src = open('crystal_ball3.py').read()
exec(src.split("orbs = [")[0])   # ring(), compose(), orb() and the palette from rounds 1-3

# pearl ramp: cool grey outline, then blue-grey, pearl, near white; highlight near white
P_OUT = (90, 88, 117); P_DK = (116, 143, 147); P_MD = (165, 181, 212); P_LT = (205, 209, 236); P_HI = (222, 249, 252)
# opal flashes, light: peach, pale gold, pale green, sky, lilac
OPAL = [(252, 168, 157), (250, 232, 152), (211, 217, 178), (165, 181, 212), (181, 152, 178)]

def _h(x, y):
    v = math.sin(x * 12.9898 + y * 78.233) * 43758.5453
    return v - math.floor(v)
def _noise(x, y):
    x0, y0 = math.floor(x), math.floor(y); fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b, c, d = _h(x0, y0), _h(x0 + 1, y0), _h(x0, y0 + 1), _h(x0 + 1, y0 + 1)
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

def pearl(px, cx, cy, R, opal=True, flash=1.0):
    for y in range(32):
        for x in range(32):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(dx, dy)
            if d > R: continue
            if d > R - 1.0: px[x, y] = P_OUT; continue
            nz = math.sqrt(max(0, 1 - (d / R) ** 2)); nx, ny = dx / R, dy / R
            l = -0.5 * nx - 0.55 * ny + 0.67 * nz
            # mostly pearl and near-white body, greyer toward the bottom right: a glossy ball, not a flat one
            c = P_DK if l < 0.12 else P_MD if l < 0.5 else P_LT
            if d > R - 2.4 and nx + ny > 0.95: c = P_LT          # reflected light, low right
            px[x, y] = c
    # opal: small flashes of light colour scattered round the ball's middle, each a different hue (flash scales how
    # many), only on the pearl and blue-grey, never over the highlight or the outline
    if opal:
        spots = [(-0.15, 0.1, 0, 'dia'), (0.35, -0.2, 1, 'bar'), (0.05, 0.45, 2, 'dot2'), (-0.5, 0.25, 3, 'bar'),
                 (0.5, 0.2, 4, 'dot2'), (0.2, 0.05, 3, 'dot'), (-0.3, -0.05, 1, 'dot'), (0.1, -0.45, 4, 'dot')]
        shapes = {'dia': [(0, 0), (1, 0), (0, 1), (-1, 0), (0, -1)], 'bar': [(0, 0), (1, 0), (2, 0), (1, 1)],
                  'dot2': [(0, 0), (1, 0), (0, 1)], 'dot': [(0, 0)]}
        for fx, fy, k, sh in spots[:max(0, min(len(spots), round(len(spots) * flash)))]:
            ox, oy = int(cx + fx * R), int(cy + fy * R)
            for ex, ey in shapes[sh]:
                x, y = ox + ex, oy + ey
                if 0 <= x < 32 and 0 <= y < 32 and px[x, y][:3] in (P_MD, P_LT): px[x, y] = OPAL[k]
    # glossy highlight: a bright window chip top left, a small dot next to it, and a glint low right
    hx, hy = int(cx - R * 0.5), int(cy - R * 0.52)
    for (x, y) in [(hx, hy), (hx + 1, hy), (hx + 2, hy), (hx, hy + 1), (hx + 1, hy + 1), (hx, hy + 2)]: px[x, y] = P_HI
    px[hx + 4, hy - 1] = P_HI
    px[int(cx + R * 0.5), int(cy + R * 0.55)] = P_HI

def porb(R, opal=True, flash=1.0, c=SZ / 2):
    im = Image.new('RGBA', (SZ, SZ), (0, 0, 0, 0))
    g = Image.new('RGBA', (32, 32), (0, 0, 0, 0)); pearl(g.load(), 16, 16, R, opal, flash)
    im.paste(g, (int(c - 16), int(c - 16)), g); return im

def pcompose(o, rings):
    back = Image.new('RGBA', (SZ, SZ), (0, 0, 0, 0)); front = back.copy()
    for a in rings: back.alpha_composite(ring(*a, front=False))
    for a in rings: front.alpha_composite(ring(*a, front=True))
    im = back.copy(); im.alpha_composite(o); im.alpha_composite(front); return im

orbs = [('pearl, no opal', porb(10.0, False)), ('pearl, light opal', porb(10.0, True, 0.5)), ('pearl, more opal', porb(10.0, True, 1.0))]
for n, im in orbs: im.save('ball_pearl_' + n.split(', ')[1].split()[0] + '.png')
styles = [
    ('A one wisp ring', [(15, 0.3, -0.18, 1.6, 3, 0.0)]),
    ('B two crossing rings', [(15, 0.3, -0.35, 1.3, 2, 0.0), (14, 0.3, 0.4, 1.2, 3, 1.5)]),
    ('C a wide and a tight ring', [(17, 0.28, -0.1, 1.5, 3, 0.0), (12.5, 0.36, 0.25, 1.0, 2, 2.0)]),
]
S = 5; W = SZ * S
out = Image.new('RGBA', (20 + 3 * (W + 20), 60 + 2 * (W + 40) + 150), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
d.text((20, 8), 'round 4: the whole ball pearly white, opal flashes (5x)', fill=(255, 210, 120))
for i, (n, im) in enumerate(orbs):
    x = 20 + i * (W + 20); big = im.resize((W, W), Image.NEAREST); out.paste(big, (x, 24), big); d.text((x, 24 + W), n, fill=(230, 230, 230))
y = 24 + W + 40
d.text((20, y - 16), 'with pearly rings of mist (light opal)', fill=(255, 210, 120))
mid = porb(10.0, True, 0.6)
for i, (n, rg) in enumerate(styles):
    im = pcompose(mid, rg); im.save('ball_pearl_mist_' + n[0] + '.png')
    x = 20 + i * (W + 20); big = im.resize((W, W), Image.NEAREST); out.paste(big, (x, y), big); d.text((x, y + W), n, fill=(230, 230, 230))
y += W + 40
d.text((20, y - 16), 'at 2x on black and grey', fill=(255, 210, 120))
for i, (n, rg) in enumerate(styles):
    for j, bg in enumerate([(0, 0, 0, 255), (120, 120, 126, 255)]):
        t = Image.new('RGBA', (SZ, SZ), bg); t.alpha_composite(pcompose(mid, rg))
        out.paste(t.resize((96, 96), Image.NEAREST), (20 + i * (W + 20) + j * 110, y))
out.save('crystal_ball_options4.png')

# Chosen (Alex, 2027-01-01): the plain pearl, no opal, no mist, as the crystal ball for now. 32x32, in the game's props.
final = Image.new('RGBA', (32, 32), (0, 0, 0, 0)); pearl(final.load(), 16, 16, 10.0, opal=False)
final.save('../../../Assets/Sprites/props/crystal_ball.png')
