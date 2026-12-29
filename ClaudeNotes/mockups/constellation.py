# Amulet special "Constellation" mockup, option c (2026-12-28). Drawn over a real Arena frame, using the surfaces found
# by raycasts in that frame (constellation_surf.csv: screen x,y at 1440x810, normal, world point, distance), so stars and
# constellations sit on the walls and ceiling in perspective.
# Beats (slow motion): raise and stream (the amulet's sparkles fly off into the room) / the room fills with stars and real
# constellations draw themselves on the ceiling and walls / every enemy becomes a star, lines join them / the wall stars
# fire into them (a hail from every surface, juggling them) / their constellation ignites and burns along its lines /
# release: everything flashes and fades, they drop.
import numpy as np, math, random
from PIL import Image, ImageDraw
random.seed(7); np.random.seed(7)
SC = 0.5                                                  # drawn at 720x405
BASE = Image.open('constellation_base.png').convert('RGB').resize((720, 405), Image.NEAREST)
W, H = BASE.size
surf = np.loadtxt('constellation_surf.csv', delimiter=',')
surf[:, 0:2] = (surf[:, 0:2] + 2) * SC
PALE = (236, 255, 246); ARM = (150, 230, 210); TEAL = (40, 200, 170); DEEP = (18, 100, 88); LINE = (70, 190, 165)
FPS, T = 15, 6.4
def sm(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)

# --- enemies: the real zombie, plus two goblins pasted on the floor
def gob(name):
    return Image.open(f'../../Assets/Sprites/enemies/goblins/{name}.png').convert('RGBA').crop((0, 0, 48, 48))
def floor_at(sx, sy):
    f = surf[surf[:, 3] > 0.7]; k = np.argmin((f[:, 0] - sx) ** 2 + (f[:, 1] - sy) ** 2); return f[k]
PXM = lambda d: 496 * SC * 2 / d / 2 * 1.0       # screen px per metre at distance d (from the zombie: 92 px for 1.8 m at 9.7 m)
enemies = [dict(img=None, x=270, foot=262, top=205)]   # the zombie is in the frame already
for name, sx, sy, h in (('GoblinKnife', 470, 290, 80), ('GoblinClub', 600, 330, 120), ('GoblinMage', 380, 262, 60)):
    enemies.append(dict(img=gob(name).resize((h, h), Image.NEAREST), x=sx, foot=sy, top=sy - h * 0.85))
base = BASE.copy()
for e in enemies[1:]:
    base.paste(e['img'], (int(e['x'] - e['img'].width / 2), int(e['foot'] - e['img'].height * 0.95)), e['img'])

# --- the amulet: cut out of the frame, raised during the special
AM = (150, 263, 320, 405)
am = BASE.crop(AM); amask = Image.fromarray(((np.asarray(am).sum(axis=2) > 40) * 255).astype(np.uint8))
b = np.asarray(base).copy(); reg = b[AM[1]:AM[3], AM[0]:AM[2]]; reg[np.asarray(amask) > 0] = (0, 0, 0)
basearr = b.astype(np.float32)
# what the dark leaves alone: enemies, the pickup and the HUD (color means you can interact with it)
lit = np.zeros((H, W), bool)
zb = np.asarray(BASE)[198:264, 250:298].astype(int)
lit[198:264, 250:298] = (zb.max(axis=2) - zb.min(axis=2) > 20) | (zb.sum(axis=2) > 560)   # the zombie (not the grey brick)
for e in enemies[1:]:
    x0, y0 = int(e['x'] - e['img'].width / 2), int(e['foot'] - e['img'].height * 0.95)
    a_ = np.asarray(e['img'])[..., 3] > 0
    hh, ww = a_.shape; lit[y0:y0 + hh, x0:x0 + ww] |= a_[:H - y0, :W - x0]
lit[250:335, 340:380] = True                                                      # the potion pickup
lit[270:, :62] = True; lit[270:, 655:] = True                                     # the HUD's potions
lit[np.asarray(base).sum(axis=2) < 1] = False
AMC = (243, 345)                                    # the crystal's middle in the frame

# --- surface sparkles: many small, on every surface, denser on the ceiling
idx = np.random.choice(len(surf), 2600, replace=False)
stars = []
for i in idx:
    x, y, nx, ny, nz, wx, wy, wz, dist = surf[i]
    if y > 395: continue
    ceil = ny < -0.7
    if not ceil and random.random() < 0.35: continue
    born = 0.35 + min(1.6, dist / 18) + random.uniform(0, 0.5)       # spreading out from you
    stars.append((x, y, born, random.uniform(0.6, 1.6), random.uniform(0, 6.28), random.random() < 0.12, dist))

# --- real constellations, laid on the ceiling or a wall in world space, found on screen through the raycast samples
CONS = {
    'Orion': ([(0, 3), (2.2, 2.8), (0.8, 0), (1.2, 0.2), (1.6, 0.4), (0.3, -2.8), (2.6, -2.4), (1.2, 4.2)],
              [0, 0, 1, 1, 0, 1, 0, 2], [(0, 7), (7, 1), (0, 2), (1, 4), (2, 3), (3, 4), (2, 5), (4, 6)]),
    'Big Dipper': ([(0, 1.0), (0.1, 0), (1.4, -0.3), (1.6, 0.6), (2.8, 0.8), (3.9, 1.1), (5.0, 0.5)],
                   [1, 1, 0, 0, 1, 1, 1], [(0, 1), (1, 2), (2, 3), (3, 0), (3, 4), (4, 5), (5, 6)]),
    'Cassiopeia': ([(0, 0), (1, -1), (2, 0), (3, -0.8), (4, 0.4)], [1, 1, 1, 0, 0], [(0, 1), (1, 2), (2, 3), (3, 4)]),
    'Cygnus': ([(0, 3), (0, 1.5), (0, 0.4), (0, -2), (-1.8, 1.0), (1.6, 2.0)], [2, 1, 0, 1, 1, 1],
               [(0, 1), (1, 2), (2, 3), (4, 1), (1, 5)]),
    'Scorpius': ([(0, 0), (0.6, -0.8), (0.7, -2), (0.2, -3), (-0.8, -3.4), (-1.6, -2.9), (-1.7, -2.2), (0.4, 1.0), (-0.2, 1.1)],
                 [2, 1, 0, 0, 1, 1, 0, 1, 0], [(7, 0), (8, 0), (0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (5, 6)]),
}
def place(name, origin, u, v, scale, start):
    pts, mags, lines = CONS[name]
    on = []
    for a, bb in pts:
        w = np.array(origin) + np.array(u) * a * scale + np.array(v) * bb * scale
        k = np.argmin(((surf[:, 5:8] - w) ** 2).sum(axis=1))
        if ((surf[k, 5:8] - w) ** 2).sum() > 1.0: on.append(None)
        else: on.append((surf[k, 0], surf[k, 1]))
    return dict(pts=on, mags=mags, lines=lines, start=start)
cons = [
    place('Orion', (13, 9, 21.5), (1, 0, 0), (0, 0, 1), 1.9, 0.9),
    place('Big Dipper', (2, 9, 26), (1, 0, 0), (0, 0, 1), 1.3, 1.2),
    place('Cassiopeia', (21, 9, 25), (1, 0, 0), (0, 0, 1), 1.6, 1.4),
    place('Cygnus', (9, 4.2, 33), (1, 0, 0), (0, 1, 0), 1.2, 1.6),         # far wall
    place('Scorpius', (25, 6.6, 33), (1, 0, 0), (0, 1, 0), 1.1, 1.8),
]
# where the far wall is: a check, printed
fw = surf[(surf[:, 4] < -0.7)]
print('far wall z', np.round(np.median(fw[:, 7]), 2) if len(fw) else None, [sum(p is not None for p in c['pts']) for c in cons])

# enemy constellation: nearest neighbour chain
order = sorted(range(len(enemies)), key=lambda i: enemies[i]['x'])
elines = [(order[i], order[i + 1]) for i in range(len(order) - 1)] + [(order[0], order[2])]
def chest(e, lift=0): return (e['x'], e['top'] + (e['foot'] - e['top']) * 0.35 - lift)

SPARK = [[(0, 0)], [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)],
         [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (2, 0), (-2, 0), (0, 2), (0, -2)]]
def star(d, x, y, size, col=PALE, arm=ARM, tip=TEAL):
    x, y = int(x), int(y)
    if size <= 0: d.point((x, y), fill=arm); return
    for r in range(1, size + 1):
        c = arm if r < size else tip
        for dx, dy in ((r, 0), (-r, 0), (0, r), (0, -r)): d.point((x + dx, y + dy), fill=c)
    if size >= 3:
        for dx, dy in ((1, 1), (-1, -1), (1, -1), (-1, 1)): d.point((x + dx, y + dy), fill=tip)
    d.point((x, y), fill=col)
def glow(d, x, y, r, col=DEEP):
    for yy in range(int(y - r), int(y + r) + 1):
        for xx in range(int(x - r), int(x + r) + 1):
            q = math.hypot(xx - x, yy - y) / r
            if q < 1 and (xx + yy) % 2 == 0 and (q < 0.55 or (xx // 2 + yy) % 2 == 0): d.point((xx, yy), fill=col)
def dline(d, a, b2, col, k=1.0, step=2):
    if a is None or b2 is None: return
    n = int(math.hypot(b2[0] - a[0], b2[1] - a[1]) * k)
    for i in range(0, n, step):
        t = i / max(1, math.hypot(b2[0] - a[0], b2[1] - a[1]))
        d.point((int(a[0] + (b2[0] - a[0]) * t), int(a[1] + (b2[1] - a[1]) * t)), fill=col)

fire_src = random.sample([s for s in stars if s[5] or s[6] < 25], 70)
def frame(t):
    raise_ = sm(0.0, 0.45, t) * (1 - sm(5.9, 6.3, t))
    fade = 1 - sm(5.6, 6.3, t)
    flash = 5.35 <= t < 5.5
    img = basearr.copy()
    dark = sm(0.0, 0.8, t) * (1 - sm(5.6, 6.3, t))   # darken = special: the room dims in dithered steps
    lum = img.mean(axis=2, keepdims=True)
    keep = np.where(lit[..., None], 1.0, 1 - 0.72 * dark)
    img = img * keep
    out = Image.fromarray(img.astype(np.uint8)); d = ImageDraw.Draw(out)
    # the room's sparkles
    for x, y, born, per, ph, big, dist in stars:
        if t < born or fade <= 0: continue
        if random.random() > fade: continue
        tw = 0.5 + 0.5 * math.sin(t * 6.28 / per + ph)
        age = t - born
        size = 2 if (big and tw > 0.6) else 1 if tw > 0.75 or age < 0.15 else 0
        if flash: size = max(size, 1)
        col = PALE if tw > 0.5 or flash else ARM
        star(d, x, y, size, col, ARM if tw > 0.5 else TEAL, TEAL if tw > 0.5 else DEEP)
    # constellations draw themselves star by star, line by line
    for c in cons:
        k = (t - c['start']) / 0.9
        if k <= 0 or fade <= 0: continue
        n = len(c['pts'])
        for i, p in enumerate(c['pts']):
            if p is None or k * n < i: continue
            glow(d, p[0], p[1], 6 + 3 * c['mags'][i], DEEP)
        for j, (a, b2) in enumerate(c['lines']):
            q = min(1, max(0, k * len(c['lines']) - j))
            if q <= 0: continue
            pa, pb = c['pts'][a], c['pts'][b2]
            if pa is None or pb is None: continue
            end = (pa[0] + (pb[0] - pa[0]) * q, pa[1] + (pb[1] - pa[1]) * q)
            dline(d, (pa[0], pa[1] + 1), (end[0], end[1] + 1), DEEP, step=1)
            dline(d, pa, end, PALE if flash else LINE, step=1)
        for i, p in enumerate(c['pts']):
            if p is None or k * n < i: continue
            tw = 0.5 + 0.5 * math.sin(t * 5 + i)
            star(d, p[0], p[1], 2 + 2 * c['mags'][i] + (1 if tw > 0.7 else 0))
    # enemies: lifted by hits during the hail and the burn, dropped at the end
    lift = 0
    if 3.0 <= t < 5.4: lift = 14 * abs(math.sin((t - 3.0) * 7))
    # the hail: streaks from wall stars into the enemies
    if 3.0 <= t < 4.2:
        for i, s in enumerate(fire_src):
            t0 = 3.0 + (i / len(fire_src)) * 0.9; q = (t - t0) / 0.25
            if not 0 <= q < 1: continue
            e = enemies[i % len(enemies)]; tx, ty = chest(e, lift)
            hx, hy = s[0] + (tx - s[0]) * q, s[1] + (ty - s[1]) * q
            tq = max(0, q - 0.35); qx, qy = s[0] + (tx - s[0]) * tq, s[1] + (ty - s[1]) * tq
            dline(d, (qx, qy), (hx, hy), TEAL, step=1)
            star(d, hx, hy, 1)
    # the enemy constellation: a star on each, lines between, igniting
    if t >= 2.4 and fade > 0:
        for a, b2 in elines:
            pa, pb = chest(enemies[a], lift), chest(enemies[b2], lift)
            burning = 4.2 <= t < 5.4
            dline(d, (pa[0], pa[1] + 1), (pb[0], pb[1] + 1), TEAL if burning else DEEP, step=1)
            dline(d, pa, pb, PALE if burning or flash else LINE, step=1)
            if burning:   # bolts racing along the lines, back and forth
                for k in range(3):
                    q = ((t - 4.2) * 2.2 + k / 3) % 1
                    star(d, pa[0] + (pb[0] - pa[0]) * q, pa[1] + (pb[1] - pa[1]) * q, 2)
        for i, e in enumerate(enemies):
            x, y = chest(e, lift)
            glow(d, x, y, 14, DEEP)
            star(d, x, y, 6 if (t * 4 + i) % 1 > 0.5 else 5)
    # enemies redrawn on top of the hail where lifted (the pasted goblins only)
    if lift:
        for e in enemies[1:]:
            out.paste(e['img'], (int(e['x'] - e['img'].width / 2), int(e['foot'] - e['img'].height * 0.95 - lift)), e['img'])
    # the amulet raised; its sparkles stream off into the room
    ox, oy = AM[0] - int(40 * raise_), AM[1] - int(25 * raise_)
    cx, cy = AMC[0] - int(40 * raise_), AMC[1] - int(25 * raise_)
    if raise_ > 0:
        glow(d, cx, cy, 30 + 6 * math.sin(t * 6), DEEP)
    out.paste(am, (ox, oy), amask)
    if 0.2 < t < 2.6:
        for k in range(24):
            q = ((t * 1.3 + k / 24) % 1)
            s = stars[(k * 37) % len(stars)]
            x = cx + (s[0] - cx) * q; y = cy + (s[1] - cy) * q - 30 * math.sin(q * 3.14)
            star(out and d, x, y, 1 if q < 0.6 else 0)
    if flash:
        arr = np.asarray(out).astype(np.float32); arr = arr * 0.7 + np.array(PALE) * 0.3; out = Image.fromarray(arr.astype(np.uint8))
    if 4.2 <= t < 4.35 or 5.35 <= t < 5.6:
        out = Image.fromarray(np.roll(np.asarray(out), random.randint(-5, 5), 1))
    return out
frames = [frame(i / FPS) for i in range(int(T * FPS))]
frames[0].save('constellation.gif', save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0)
sh = Image.new('RGB', (W * 2, H * 3))
for j, t in enumerate([1.0, 2.2, 2.9, 3.5, 4.6, 5.4]): sh.paste(frame(t), ((j % 2) * W, (j // 2) * H))
sh.save('constellation.png'); print('ok')
