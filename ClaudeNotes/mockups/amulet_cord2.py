# The amulet's cord as secondary motion (2026-12-28): a chain of points tied to the knot on the crystal, a little
# weight, springing back towards a loopy rest shape (two lobes with a dip, and small curls where the cord loops over
# itself). The amulet bobs; the cord lags, stretches and settles. Drawn at the sprite's own 32x32 pixels each frame.
# python amulet_cord2.py  ->  amulet_cord2.gif
import math
from PIL import Image

SRC = '../../Assets/Sprites/32_rogues/items.png'
CORD_LIGHT, CORD_DARK = (143, 73, 117, 255), (71, 33, 56, 255)
TEAL = {(52, 148, 203, 255): (34, 168, 150, 255), (205, 209, 236, 255): (190, 236, 222, 255),
        (165, 181, 212, 255): (140, 198, 186, 255), (18, 39, 77, 255): (12, 56, 58, 255),
        (222, 249, 252, 255): (236, 255, 246, 255)}
sheet = Image.open(SRC).convert('RGBA')
amulet = sheet.crop((32, sheet.height - 288 - 32, 64, sheet.height - 288))
crystal = Image.new('RGBA', (32, 32))
for y in range(32):
    for x in range(32):
        p = amulet.getpixel((x, y))
        if p[3] and p not in (CORD_LIGHT, CORD_DARK): crystal.putpixel((x, y), TEAL.get(p, p))

KNOT = (20.0, 17.0)
# The drawn cord, traced from the sprite in order round the loop from the knot, each with its own color (A light, the
# near side; C dark, the far side).
TRACE = [(21, 17, 'C'), (22, 17, 'C'), (23, 16, 'C'), (23, 15, 'C'), (23, 14, 'C'), (24, 13, 'C'), (24, 12, 'C'),
         (25, 11, 'A'), (25, 10, 'A'), (25, 9, 'A'), (24, 8, 'A'), (23, 7, 'A'), (22, 6, 'A'), (21, 6, 'A'), (20, 6, 'A'),
         (19, 7, 'C'), (18, 7, 'C'), (17, 7, 'C'), (16, 6, 'C'), (15, 6, 'C'),
         (14, 5, 'A'), (13, 4, 'A'), (12, 3, 'A'), (11, 3, 'A'), (10, 3, 'A'), (9, 4, 'A'), (8, 5, 'A'), (7, 6, 'A'),
         (6, 7, 'A'), (6, 8, 'A'), (5, 9, 'A'), (5, 10, 'A'),
         (5, 11, 'C'), (5, 12, 'C'), (5, 13, 'C'), (6, 14, 'C'), (6, 15, 'C'),
         (7, 16, 'A'), (8, 17, 'A'), (9, 17, 'A'), (10, 17, 'A'),
         (11, 16, 'C'), (12, 15, 'C'), (13, 14, 'C'),
         (14, 13, 'A'), (15, 13, 'A'), (16, 13, 'A'), (17, 14, 'A'), (18, 15, 'A'), (18, 16, 'A'), (19, 17, 'A')]
SUB = 3   # points per traced pixel, for a smooth simulation
R = []
for i in range(len(TRACE)):
    (x0, y0, c0), (x1, y1, _) = TRACE[i], TRACE[(i + 1) % len(TRACE)]
    for k in range(SUB):
        q = k / SUB
        R.append((x0 + (x1 - x0) * q - KNOT[0], y0 + (y1 - y0) * q - KNOT[1], 1 if c0 == 'C' else -1))
N = len(R)
seg = [math.dist(R[i][:2], R[(i + 1) % N][:2]) for i in range(N)]
# The little arc in the middle of the bottom (traced points 43-48) drifts now and then, so it sometimes crosses over.
ARC = range(43 * SUB, 49 * SUB)

def knot_at(t):
    """The amulet's bob (px): up and down once a cycle, a little sway, as One Rhythm floats."""
    return (KNOT[0] + 0.8 * math.sin(2 * math.pi * t * 0.5), KNOT[1] + 1.6 * math.sin(2 * math.pi * t)), \
           (0.8 * math.sin(2 * math.pi * t * 0.5), 1.6 * math.sin(2 * math.pi * t))

# Simulate: verlet points, each pulled towards its rest place (springy), keeping segment lengths, under a little weight.
FPS, PERIOD = 30, 4.0          # a bob cycle is 1 s; the sway takes 2, so the whole thing loops every 2 s
steps = int(FPS * PERIOD)
pos = [(KNOT[0] + r[0], KNOT[1] + r[1]) for r in R]
old = list(pos)
frames = []
total = steps * 5
for f in range(total):
    t = f / FPS
    k, off = knot_at(t)
    new = []
    for i, (p, o) in enumerate(zip(pos, old)):
        home = (k[0] + R[i][0], k[1] + R[i][1])
        if i in ARC:   # drifting left over the strand beside it, now and then, and back
            w = max(0.0, math.sin(2 * math.pi * t / 4.0)) ** 2
            home = (home[0] - 4.0 * w, home[1] + 1.5 * w)
        stiff = 0.06 + 0.25 * math.exp(-min(i, N - i) / 5)       # stiffer near the knot, looser out along the loop
        vx, vy = (p[0] - o[0]) * 0.9, (p[1] - o[1]) * 0.9
        ax, ay = (home[0] - p[0]) * stiff, (home[1] - p[1]) * stiff + 0.08
        new.append((p[0] + vx + ax, p[1] + vy + ay))
    old, pos = pos, new
    pos[0] = (k[0] + R[0][0], k[1] + R[0][1])                    # tied at the knot
    for _ in range(4):
        for i in range(N):
            j = (i + 1) % N
            (ax_, ay_), (bx, by) = pos[i], pos[j]
            d = math.dist((ax_, ay_), (bx, by)) or 1e-6
            c = (d - seg[i]) / d * 0.5
            if i != 0: pos[i] = (ax_ + (bx - ax_) * c, ay_ + (by - ay_) * c)
            if j != 0: pos[j] = (bx - (bx - ax_) * c, by - (by - ay_) * c)
    if f >= total - steps: frames.append((off, list(pos)))

def put(im, x, y, c, over):
    x, y = round(x), round(y)
    if 0 <= x < 32 and 0 <= y < 32 and (over or im.getpixel((x, y))[3] == 0): im.putpixel((x, y), c)

def draw(off, pts):
    im = Image.new('RGBA', (32, 32))
    def stroke(far):
        for i in range(N):
            a, b = pts[i], pts[(i + 1) % N]
            if (R[i][2] > 0) != far: continue
            n = max(1, int(math.ceil(math.dist(a, b) * 2)))
            for q in range(n + 1):
                put(im, a[0] + (b[0] - a[0]) * q / n, a[1] + (b[1] - a[1]) * q / n, CORD_DARK if far else CORD_LIGHT, not far)
    stroke(True)
    im.alpha_composite(crystal, (round(off[0]), round(off[1])))
    stroke(False)
    return im

S = 10
gif = []
for off, pts in frames[::2]:
    c = Image.new('RGBA', (40 * S, 40 * S), (24, 22, 30, 255))
    c.alpha_composite(draw(off, pts).resize((32 * S, 32 * S), 0), (4 * S, 4 * S))
    gif.append(c)
gif[0].save('amulet_cord2.gif', save_all=True, append_images=gif[1:], duration=66, loop=0, disposal=2)
strip = Image.new('RGBA', (32 * 5 * 10, 32 * 5), (24, 22, 30, 255))
for i, (off, pts) in enumerate(frames[::12][:10]): strip.alpha_composite(draw(off, pts).resize((160, 160), 0), (i * 160, 0))
strip.save('amulet_cord2.png')
print('ok', len(gif))
