# Crimson Bloom rethink mockups (2026-12-28): the flight path, flowers under each hit and a huge one at the
# finale, and veins. Painted over an old Arena capture: python staff_special_ideas.py <arena_bg.png>
import sys, math, random
from PIL import Image, ImageDraw, ImageFont
FONT = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 26)

LIGHT, MID, DARK, RING = (255, 150, 128), (255, 76, 50), (160, 22, 16), (70, 8, 6)
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
def bayer(x, y): return (BAYER[y % 4][x % 4] + 0.5) / 16
DOT = 0.09375
H, CX, F, EYE = 380, 720, 700, 1.6   # rough camera: horizon row, middle, focal length, eye height

base = Image.open(sys.argv[1]).convert('RGB')
W, Ht = base.size
src = base.load()

def keep(x, y):
    r, g, b = src[x, y]
    if g > r + 25 and g > b - 10: return True            # goblins
    if x > 1080 and y > 360 and (b > r + 10 or (r > 150 and g < 120) or min(r, g, b) > 190): return True   # the staff
    if 560 < x < 680 and 470 < y < 670 and r + g + b > 60: return True   # potion
    return False

def darkened():
    im = base.copy(); p = im.load()
    for y in range(Ht):
        for x in range(W):
            if keep(x, y): continue
            r, g, b = src[x, y]
            k = 0.08 if bayer(x // 4, y // 4) < 0.9 else 0.35
            p[x, y] = (int(r * k), int(g * k), int(b * k))
    return im

def floor_at(x, y):
    if y <= H + 2: return None
    z = F * EYE / (y - H)
    return ((x - CX) * z / F, z)

def paint_floor(im, shade):
    """shade(X, Z, cellx, cellz) -> amount 0..1 or a color; drawn on the dither grid."""
    p = im.load()
    for y in range(H + 3, Ht):
        for x in range(0, W, 2):
            fz = floor_at(x, y)
            if fz is None: continue
            X, Z = fz
            cx, cz = math.floor(X / DOT), math.floor(Z / DOT)
            col = shade(X, Z, cx, cz)
            if col is None: continue
            if keep(x, y): continue
            p[x, y] = col
            if x + 1 < W and not keep(x + 1, y): p[x + 1, y] = col

def pick(a, cx, cz, hi=0.75, mid=0.4):
    if a <= bayer(cx, cz): return None
    return LIGHT if a > hi else MID if a > mid else DARK

# Where things stand on the floor (X across, Z ahead), roughly under the goblins in the capture.
def screen_to_floor(x, y): return floor_at(x, y)
gob = [(360, 505), (440, 500), (560, 495), (700, 488), (770, 470)]
gobF = [screen_to_floor(x, y) for x, y in gob]
AIM = 3   # the one nearest the crosshair

def flower(X, Z, at, R, open_=1.0, turn=0.0, petals=6):
    dx, dz = X - at[0], Z - at[1]
    d = math.hypot(dx, dz)
    if d > R * 1.05: return 0
    a = math.atan2(dz, dx) + turn
    best = 0
    for layer, (n, rot, size) in enumerate(((petals, 0, 1.0), (petals, math.pi / petals, 0.7))):
        s = abs(math.cos((a + rot) * n / 2))
        edge = R * size * open_ * (0.25 + 0.75 * s ** 0.6)
        if d < edge:
            k = d / edge
            vein = abs(math.sin((a + rot) * n / 2)) < 0.06 and k < 0.8      # a line down each petal
            v = 0.9 if k > 0.95 else 0.6 if vein else (0.5 - 0.15 * layer) * (0.5 + 0.6 * k)   # bright rim, darker in
            if best == 0 or layer == 0 or v > best: best = v if layer == 1 and k < 1 else max(best, v)
    if d < R * 0.16 * open_: best = 0.3 if d < R * 0.1 * open_ else 0.9   # dark heart, light ring
    return best

out = []

# 1. The flight path.
im = darkened(); dr = ImageDraw.Draw(im)
gem = (1190, 405)
path = [gem]
# up and out to the right, off the screen
for t in range(1, 15):
    u = t / 14; path.append((gem[0] + 330 * u, gem[1] - 330 * u * u - 60 * u))
# back in from the left
for t in range(0, 16):
    u = t / 15; path.append((-40 + 330 * u, 170 + 250 * u * u))
order = [0, 1, 2, 4, AIM]
for i in order:
    x, y = gob[i]; path.append((x, y - 50))
def dots(pts, step=14):
    res = []
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if x0 > W + 50 or x1 < -60 and x0 < -60: continue
        n = max(1, int(math.hypot(x1 - x0, y1 - y0) / step))
        for k in range(n): res.append((x0 + (x1 - x0) * k / n, y0 + (y1 - y0) * k / n))
    return res
seg_out = path[:15]; seg_in = path[15:]
for i, (x, y) in enumerate(dots(seg_out) + dots(seg_in)):
    s = 6 if i % 3 else 10
    dr.rectangle([x - s / 2, y - s / 2, x + s / 2, y + s / 2], fill=MID if i % 4 else LIGHT)
for i, idx in enumerate(order):
    x, y = gob[idx]; y -= 50
    big = idx == AIM
    r = 46 if big else 26
    for m in range(6 if big else 3):
        a = m * math.tau / (6 if big else 3) + 0.4
        mx, my = x + math.cos(a) * r, y + math.sin(a) * r * 0.5
        s = 12 if big else 8
        dr.rectangle([mx - s / 2, my - s / 2, mx + s / 2, my + s / 2], fill=LIGHT)
    dr.text((x - 4, y - 75), str(i + 1), fill=(255, 255, 255), font=FONT)
dr.rectangle([714, 399, 726, 411], outline=(255, 255, 255))
dr.text((1080, 60), "1 up and out of view", fill=(255, 200, 190), font=FONT)
dr.text((20, 120), "2 back in from the side", fill=(255, 200, 190), font=FONT)
dr.text((640, 300), "last: the one nearest the crosshair", fill=(255, 200, 190), font=FONT)
dr.text((20, 20), "FLIGHT", fill=(255, 255, 255), font=FONT)
out.append(im)

# 2. Flowers under each hit, mid run (three hit so far, the last just opening).
im = darkened()
blooms = [(gobF[0], 2.4, 1.0), (gobF[1], 2.4, 1.0), (gobF[2], 2.4, 0.55)]
def shade2(X, Z, cx, cz):
    a = max(flower(X, Z, at, R, o, turn=i * 0.7) for i, (at, R, o) in enumerate(blooms))
    return pick(a, cx, cz)
paint_floor(im, shade2)
ImageDraw.Draw(im).text((20, 20), "FLOWERS: one opens under each hit", fill=(255, 255, 255), font=FONT)
out.append(im)

# 3. The finale: a huge one opening at the aimed enemy, the small ones under it.
im = darkened()
def shade3(X, Z, cx, cz):
    a = flower(X, Z, gobF[AIM], 6.5, 1.0, turn=0.3, petals=8)
    for i in (0, 1, 2, 4): a = max(a, flower(X, Z, gobF[i], 2.4, 1.0, turn=i * 0.7))
    return pick(a, cx, cz)
paint_floor(im, shade3)
ImageDraw.Draw(im).text((20, 20), "FINALE: a huge one at the aimed enemy", fill=(255, 255, 255), font=FONT)
out.append(im)

# 4. Veins spreading from the player, a heartbeat pulse running out along them.
random.seed(4)
segs = []
def grow(x, z, a, length, depth):
    for _ in range(int(length / 0.25)):
        a += random.uniform(-0.35, 0.35)
        nx, nz = x + math.sin(a) * 0.25, z + math.cos(a) * 0.25
        segs.append((x, z, nx, nz, depth))
        x, z = nx, nz
        if depth < 3 and random.random() < 0.09: grow(x, z, a + random.choice((-1, 1)) * random.uniform(0.4, 0.9), length * 0.55, depth + 1)
for k in range(5): grow(0, 0.8, (k - 3) * 0.32 + random.uniform(-0.1, 0.1), 16, 0)
# a coarse lookup so each floor cell only checks nearby bits of vein
grid = {}
for s in segs:
    for gx in range(int(math.floor(min(s[0], s[2]))) - 1, int(math.floor(max(s[0], s[2]))) + 2):
        for gz in range(int(math.floor(min(s[1], s[3]))) - 1, int(math.floor(max(s[1], s[3]))) + 2):
            grid.setdefault((gx, gz), []).append(s)
pulse = 6.0
def shade4(X, Z, cx, cz):
    cX, cZ = (cx + 0.5) * DOT, (cz + 0.5) * DOT
    best = None
    for x0, z0, x1, z1, dep in grid.get((math.floor(cX), math.floor(cZ)), ()):
        vx, vz = x1 - x0, z1 - z0
        t = max(0, min(1, ((cX - x0) * vx + (cZ - z0) * vz) / (vx * vx + vz * vz)))
        d = math.hypot(cX - x0 - vx * t, cZ - z0 - vz * t)
        w = DOT * (1.1 - dep * 0.25)
        if d < w:
            far = math.hypot(cX, cZ)
            a = 0.3 + 0.65 * max(0, 1 - abs(far - pulse) / 1.0)
            best = max(best or 0, a)
    return None if best is None else pick(best, cx, cz, hi=0.8, mid=0.5)
paint_floor(im := darkened(), shade4)
ImageDraw.Draw(im).text((20, 20), "VEINS: spreading from you, a heartbeat running out along them", fill=(255, 255, 255), font=FONT)
out.append(im)

for i, im in enumerate(out): im.save(f'staff_special_{i + 1}.png')
sheet = Image.new('RGB', (W, Ht))
for i, im in enumerate(out): sheet.paste(im.resize((W // 2, Ht // 2), Image.NEAREST), ((i % 2) * W // 2, (i // 2) * Ht // 2))
sheet.save('staff_special_ideas.png')
print('ok')
