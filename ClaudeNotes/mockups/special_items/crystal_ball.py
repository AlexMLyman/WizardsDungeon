# Crystal ball mockups (Alex, 2027-01-01): 32 Rogues style (light from the top left, outlined in a dark shade of its
# own colour, hard highlight chips, colours from 32rogues-palette.png), pale violet glass, three stands.
from PIL import Image, ImageDraw
import math
# glass ramp, from the 32 Rogues palette
OUT=(47,29,90); DK=(66,66,143); MD=(118,66,138); LT=(181,152,178); PL=(205,209,236); HI=(222,249,252)
MIST=(215,123,186)
# gold (the rings' colours) and iron (the stone pendant's)
G_LT=(250,250,130); G_MD=(186,163,104); G_DK=(135,74,0); G_OUT=(69,54,37)
I_LT=(153,159,142); I_MD=(105,106,106); I_DK=(50,60,57); I_OUT=(33,29,29)
W_LT=(161,92,82); W_MD=(111,87,86); W_DK=(69,54,37); W_OUT=(27,11,11)

def globe(px, cx, cy, R, mist=True):
    for y in range(32):
        for x in range(32):
            dx, dy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(dx, dy)
            if d > R: continue
            if d > R - 1.0: px[x, y] = OUT; continue
            nz = math.sqrt(max(0, 1 - (d / R) ** 2))
            nx, ny = dx / R, dy / R
            l = -0.55 * nx - 0.6 * ny + 0.58 * nz          # light from the top left, a little in front
            c = DK if l < 0.05 else MD if l < 0.42 else LT if l < 0.78 else PL
            # reflected light: a thin band low on the far (bottom right) side
            if d > R - 2.6 and nx + ny > 0.9: c = MD
            px[x, y] = c
    # mist swirling inside: an S of pink-violet, in the mid and dark areas only
    if mist:
        for t in range(0, 60):
            a = t / 60 * math.pi * 1.6
            r = R * (0.15 + 0.55 * t / 60)
            x = int(cx + math.cos(a + 2.2) * r); y = int(cy + math.sin(a + 2.2) * r * 0.75)
            if 0 <= x < 32 and 0 <= y < 32 and px[x, y][:3] in (DK, MD): px[x, y] = MIST
    # highlight chips, as the pack does on gems: a block top left and a dot beside it, and a glint low right
    hx, hy = int(cx - R * 0.45), int(cy - R * 0.5)
    for (x, y) in [(hx, hy), (hx + 1, hy), (hx, hy + 1), (hx + 1, hy + 1), (hx + 2, hy), (hx - 1, hy + 2) if False else (hx, hy + 2)]:
        px[x, y] = HI
    px[hx + 3, hy - 1 if hy > 0 else hy] = HI if px[hx + 3, hy - 1][:3] != (0, 0, 0) else px[hx + 3, hy - 1]
    gx, gy = int(cx + R * 0.5), int(cy + R * 0.55)
    px[gx, gy] = PL

def ramp_fill(px, pts, lt, md, dk, out, lightx):
    # fills a polygon-ish row span list: rows {y: (x0, x1)}; shades by x (left light), outline on the edges
    for y, (x0, x1) in pts.items():
        for x in range(x0, x1 + 1):
            edge = x == x0 or x == x1 or y == max(pts) or (y == min(pts))
            k = (x - x0) / max(1, x1 - x0)
            c = out if edge else lt if k < lightx else md if k < 0.72 else dk
            px[x, y] = c

def stand_cup(px, lt, md, dk, out):
    # A: a low cup the ball sits in, on a round foot
    rows = {20: (9, 22), 21: (9, 22), 22: (10, 21), 23: (12, 19), 24: (13, 18), 25: (12, 19), 26: (10, 21), 27: (9, 22), 28: (9, 22)}
    ramp_fill(px, rows, lt, md, dk, out, 0.3)
    for x in range(10, 22): px[x, 27] = md if x > 11 else lt   # the foot's top face
    for x in range(10, 22): px[x, 20] = lt if x < 16 else md     # the cup's lip catches the light

def stand_claws(px, lt, md, dk, out):
    # B: three claws hugging the ball from below, on a short stem and foot
    for (x0, x1, y) in [(8, 9, 14), (8, 9, 15), (8, 10, 16), (9, 10, 17), (9, 11, 18), (10, 12, 19),
                        (22, 23, 14), (22, 23, 15), (21, 23, 16), (21, 22, 17), (20, 22, 18), (19, 21, 19)]:
        for x in range(x0, x1 + 1): px[x, y] = lt if x == x0 else dk if x == x1 else md
    for y in range(18, 22):
        for x in (15, 16): px[x, y] = md if x == 15 else dk
    px[15, 17] = out; px[16, 17] = out
    rows = {22: (13, 18), 23: (12, 19), 24: (11, 20), 25: (10, 21), 26: (10, 21)}
    ramp_fill(px, rows, lt, md, dk, out, 0.3)
    # claw tips
    px[8, 13] = out; px[23, 13] = out

def stand_ring(px, lt, md, dk, out):
    # C: a simple ring collar, like the pack's signet ring band seen side on, the ball resting in it
    rows = {21: (10, 21), 22: (9, 22), 23: (9, 22), 24: (10, 21), 25: (11, 20), 26: (10, 21), 27: (10, 21)}
    ramp_fill(px, rows, lt, md, dk, out, 0.3)
    for x in range(11, 21): px[x, 22] = lt if (x & 1) == 0 and x < 17 else md   # a band of studs

def make(stand, metal, R=9.0, cy=12.5, mist=True):
    im = Image.new('RGBA', (32, 32), (0, 0, 0, 0)); px = im.load()
    globe(px, 16, cy, R, mist)
    stand(px, *metal)
    return im

GOLD = (G_LT, G_MD, G_DK, G_OUT); IRON = (I_LT, I_MD, I_DK, I_OUT); WOOD = (W_LT, W_MD, W_DK, W_OUT)
variants = [
    ('A  gold cup', make(stand_cup, GOLD)),
    ('B  gold claws', make(stand_claws, GOLD, R=9.0, cy=11.5)),
    ('C  gold ring', make(stand_ring, GOLD, R=9.5, cy=12.0)),
    ('A2 iron cup', make(stand_cup, IRON)),
    ('B2 dark wood claws', make(stand_claws, WOOD, R=9.0, cy=11.5)),
    ('A3 no mist', make(stand_cup, GOLD, mist=False)),
]
for n, im in variants: im.save('ball_' + n.split()[0] + '.png')

# Sheet: each at 6x, then a row at 2x beside real 32 Rogues items for style, on black and on grey.
T = Image.open('../../../Assets/Sprites/32_rogues/items.png').convert('RGBA')
ref = [T.crop((c * 32, (r - 1) * 32, c * 32 + 32, r * 32)) for r, c in [(17, 2), (18, 3), (22, 3), (17, 5)]]
S = 6
out = Image.new('RGBA', (20 + 6 * (32 * S + 20), 40 + 32 * S + 40 + 2 * (32 * 3 + 30)), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
d.text((20, 10), 'crystal ball: 32 Rogues shading, pale violet glass (6x)', fill=(255, 210, 120))
for i, (n, im) in enumerate(variants):
    big = im.resize((32 * S, 32 * S), Image.NEAREST); x = 20 + i * (32 * S + 20)
    out.paste(big, (x, 30), big); d.text((x, 30 + 32 * S + 4), n, fill=(230, 230, 230))
y0 = 30 + 32 * S + 30
for row, bg in enumerate([(0, 0, 0, 255), (120, 120, 126, 255)]):
    y = y0 + row * (32 * 3 + 30)
    d.text((20, y - 14), 'beside pack items (3x), ' + ('on black' if row == 0 else 'on grey'), fill=(255, 210, 120))
    items = ref[:2] + [variants[0][1], variants[1][1], variants[2][1]] + ref[2:]
    for i, im in enumerate(items):
        tile = Image.new('RGBA', (32, 32), bg); tile.alpha_composite(im)
        out.paste(tile.resize((96, 96), Image.NEAREST), (20 + i * 110, y))
out.save('crystal_ball_options.png')
