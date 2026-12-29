# Amulet special "Lift and drop" mockup (2026-12-28). The view is cut into crystal facets, each tinted teal a little
# differently (a tint, not a darkening); a ring spreads out over the floor; every enemy it reaches is lifted on a column
# of rising teal motes, with a glowing ring left on the floor under it and debris rising too; they hang, turning, then
# the amulet slams them all down. Rough: the goblins are pasted in, the facets are flat on the screen.
import numpy as np, math, random
from PIL import Image, ImageDraw
random.seed(3)
BASE = Image.open('maelstrom_base.png').convert('RGB').resize((720, 405), Image.NEAREST)
W, H = BASE.size
base = np.asarray(BASE).astype(np.float32)
TEAL = np.array([40, 200, 170], np.float32); PALE = (190, 255, 236); MID = (40, 200, 170); DEEP = (20, 110, 96)
FPS, T = 15, 4.6
AM = (150, 240, 300, 405)
amulet = BASE.crop(AM)
amask = Image.fromarray(((np.asarray(amulet).sum(axis=2) > 30) * 255).astype(np.uint8))
m = np.asarray(amask) > 0                         # the amulet's old spot becomes floor (it's raised for the whole special)
reg = base[AM[1]:AM[3], AM[0]:AM[2]]; reg[m] = base[400, 100]
def sheet_frame(name):
    im = Image.open(f'../../Assets/Sprites/enemies/goblins/{name}.png').convert('RGBA')
    return im.crop((0, 0, 48, 48))
GOBS = [(sheet_frame('GoblinClub'), 270, 225, 2.3), (sheet_frame('GoblinKnife'), 470, 170, 1.6), (sheet_frame('GoblinMage'), 600, 300, 3.0)]
def sm(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)
# Facets: a Voronoi of ~14 points, each its own tint; edges where the nearest two are close in distance.
pts = [(random.uniform(-60, W + 60), random.uniform(-60, H + 60)) for _ in range(14)]
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
d = np.stack([np.hypot(xx - px, yy - py) for px, py in pts])
order = np.sort(d, axis=0)
cell = np.argmin(d, axis=0)
edge = (order[1] - order[0]) < 2.0
tints = np.array([random.uniform(0.06, 0.26) for _ in pts], np.float32)[cell]
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16
bay = np.tile(BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W]
motes = [[random.uniform(-1, 1), random.uniform(0, 1), random.uniform(0.5, 1.2)] for _ in range(14)]
debris = [(random.uniform(0, W), random.uniform(200, 400), random.uniform(0.6, 1.4), random.choice([PALE, MID, DEEP])) for _ in range(26)]
def frame(t):
    on = sm(0.0, 0.5, t) * (1 - sm(3.8, 4.5, t))
    raise_ = sm(0.0, 0.5, t) * (1 - sm(3.3, 3.6, t))
    lift = sm(0.8, 2.4, t) if t < 3.15 else max(0, 1 - (t - 3.15) / 0.12)   # rises slowly, drops in two frames
    slam = t >= 3.27
    shake = (random.randint(-6, 6), random.randint(-4, 4)) if 3.27 <= t < 3.6 else (0, 0)
    k = (tints * on)[..., None]
    img = base * (1 - k) + TEAL * k
    e = (edge & (bay < 0.6 * on))[..., None]
    img = np.where(e, img * 0.4 + np.array(PALE, np.float32) * 0.6, img)
    out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    dr = ImageDraw.Draw(out)
    # the ring spreading out over the floor from the player
    if 0.4 < t < 1.2:
        q = sm(0.4, 1.2, t); ry = 30 + 140 * q; rx = ry * 3.2; cy = 405 + 20 - ry * 0.2
        for a in range(0, 360, 2):
            x, y = 360 + rx * math.cos(math.radians(a)), cy + ry * 0.45 * math.sin(math.radians(a)) - ry * 0.55
            if 0 <= x < W and 90 < y < H: dr.rectangle((x, y, x + 2, y + 2), fill=PALE if q < 0.7 else MID)
    # rising debris
    for x, y, s, c in debris:
        if t < 0.8: continue
        yl = y - (120 * s * lift) - 6 * math.sin(t * 3 + x)
        if slam: yl = y
        dr.rectangle((x, yl, x + 2, yl + 2), fill=c)
    # the enemies: floor ring, mote column, the goblin lifted and turning
    for spr, fx, fy, s in GOBS:
        reached = t > 0.7 + (fy < 200) * 0.2
        if not reached: out.paste(spr.resize((int(48 * s), int(48 * s)), Image.NEAREST), (int(fx - 24 * s), int(fy - 44 * s)), spr.resize((int(48 * s), int(48 * s)), Image.NEAREST)); continue
        pxm = 48 * s / 1.6
        h = 2.0 * pxm * lift
        # floor ring
        rr = 16 * s
        for a in range(0, 360, 8):
            x, y = fx + rr * math.cos(math.radians(a + t * 90)), fy + rr * 0.35 * math.sin(math.radians(a + t * 90))
            dr.rectangle((x, y, x + 1 + s * 0.6, y + 1 + s * 0.6), fill=PALE if a % 32 == 0 else MID)
        # column of rising motes between the floor and the enemy
        if lift > 0.02 and not slam:
            for xx2 in range(int(fx - 12 * s), int(fx + 12 * s), 2):
                for yy2 in range(int(fy - h - 30 * s), int(fy), 2):
                    if ((xx2 // 2 + yy2 // 2) % 3 == 0) and abs(xx2 - fx) < 12 * s * (0.6 + 0.4 * (yy2 - fy + h) / max(1, h)):
                        dr.rectangle((xx2, yy2, xx2 + 1, yy2 + 1), fill=(22, 96, 84))
            for m in motes:
                p = (m[1] + t * m[2]) % 1
                x = fx + m[0] * 10 * s; y = fy - p * (h + 30 * s)
                dr.rectangle((x, y, x + s, y + s), fill=PALE if p > 0.6 else MID)
        # the goblin, lifted and tipping as it turns
        g = spr.resize((int(48 * s), int(48 * s)), Image.NEAREST).rotate(18 * math.sin(t * 2.2 + fx) * lift, Image.NEAREST, expand=True)
        out.paste(g, (int(fx - g.width / 2), int(fy - 44 * s - h + (g.height - 48 * s) / 2 * 0)), g)
        if 3.27 <= t < 3.55:   # the slam: a burst at their feet
            q = (t - 3.27) / 0.28; rr2 = 10 * s + 30 * s * q
            for a in range(0, 360, 6):
                x, y = fx + rr2 * math.cos(math.radians(a)), fy + rr2 * 0.35 * math.sin(math.radians(a))
                dr.rectangle((x, y, x + 2, y + 2), fill=PALE if q < 0.5 else MID)
    # the amulet, raised, its halo swelling
    ox, oy = AM[0] + int(40 * raise_), AM[1] - int(90 * raise_)
    out.paste(amulet, (ox, oy), amask)
    if 3.15 <= t < 3.3:   # the amulet snaps down for the slam
        dr.rectangle((ox + 30, oy + 20, ox + 120, oy + 140), outline=None)
    if shake != (0, 0):
        out = Image.fromarray(np.roll(np.roll(np.asarray(out), shake[0], 1), shake[1], 0))
    return out
frames = [frame(i / FPS) for i in range(int(T * FPS))]
frames[0].save('lift.gif', save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0)
sh = Image.new('RGB', (W * 2, H * 2))
for j, t in enumerate([0.9, 1.8, 2.8, 3.33]): sh.paste(frame(t), ((j % 2) * W, (j // 2) * H))
sh.save('lift.png'); print('ok')
