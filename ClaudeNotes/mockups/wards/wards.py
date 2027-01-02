# Rune ward mockups (2027-01-01). A: the 32 Rogues pentagram redrawn round (its drawing is squashed for a top-down
# view, so lying on our floor it would be squashed twice). B: a ring of the book's runes. C: both.
# States: armed (embers), flare (white-hot), recharging (dark, the ring filling back round).
import math, random
from PIL import Image, ImageDraw
import numpy as np
runes = Image.open('Assets/Sprites/weapons/book_runes.png').convert('RGBA')
HOT, MID, DARK, DEEP = (255, 214, 120), (240, 110, 40), (178, 48, 26), (82, 20, 14)
def rune(i, half=True):
    r = runes.crop((0, 20 * i, 20, 20 * i + 20)); r = r.crop(r.getbbox())
    a = np.array(r)[..., 3] > 128
    if half: a = a[::2, ::2]
    return a
def canvas(n): return np.zeros((n, n), dtype=np.uint8)   # 0 empty, 1 deep, 2 dark, 3 mid, 4 hot
def ring(g, r0, r1, v):
    n = g.shape[0]; c = (n - 1) / 2
    for y in range(n):
        for x in range(n):
            d = math.hypot(x - c, y - c)
            if r0 <= d < r1: g[y, x] = max(g[y, x], v)
def line(g, p, q, v):
    (x0, y0), (x1, y1) = p, q; n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for i in range(n + 1):
        t = i / n; x, y = round(x0 + (x1 - x0) * t), round(y0 + (y1 - y0) * t); g[y, x] = max(g[y, x], v)
def penta(g, r, v):
    c = (g.shape[0] - 1) / 2
    pts = [(c + r * math.sin(2 * math.pi * k / 5), c - r * math.cos(2 * math.pi * k / 5)) for k in range(5)]
    for k in range(5): line(g, pts[k], pts[(k + 2) % 5], v)
def runering(g, r, count, v, shadow=True):
    c = (g.shape[0] - 1) / 2
    for k in range(count):
        a = rune(k * 2 % 12); h, w = a.shape; ang = 2 * math.pi * k / count
        cx, cy = c + r * math.sin(ang), c - r * math.cos(ang)
        for y in range(h):
            for x in range(w):
                if a[y, x]: g[round(cy - h / 2 + y), round(cx - w / 2 + x)] = v
def A():
    g = canvas(33); ring(g, 14.6, 16.5, 2); penta(g, 14.5, 3); ring(g, 0, 14.6, 0); g[g == 0] = 0
    inside = canvas(33); ring(inside, 0, 14.6, 1); g = np.where((g == 0) & (inside == 1), 1, g); return g
def B():
    g = canvas(41); ring(g, 18.6, 20.5, 2); ring(g, 11.5, 12.6, 3); inside = canvas(41); ring(inside, 0, 18.6, 1)
    g = np.where((g == 0) & (inside == 1), 1, g); runering(g, 15.6, 8, 3); return g
def C():
    g = canvas(41); ring(g, 18.6, 20.5, 2); ring(g, 12.0, 13.2, 3); inside = canvas(41); ring(inside, 0, 18.6, 1)
    g = np.where((g == 0) & (inside == 1), 1, g); penta(g, 12.0, 3); runering(g, 15.9, 8, 3); return g
def paint(g, state, fill=1.0):
    n = g.shape[0]; c = (n - 1) / 2; im = np.zeros((n, n, 4), np.uint8)
    for y in range(n):
        for x in range(n):
            v = g[y, x]
            if not v: continue
            if state == 'armed': col = {1: DEEP, 2: DARK, 3: MID, 4: HOT}[v]
            elif state == 'flare': col = {1: DARK, 2: MID, 3: (255, 250, 230), 4: (255, 255, 255)}[v]
            else:   # recharging: dark, the lines coming back clockwise from the top up to `fill`
                ang = (math.atan2(x - c, -(y - c)) / (2 * math.pi)) % 1
                col = {1: (40, 12, 10), 2: (70, 20, 14), 3: MID if ang < fill else (96, 30, 20)}.get(v, MID)
            im[y, x] = col + (255,)
    return Image.fromarray(im)
def floor_view(sprite, state, seed=1):
    # the ward lying on the floor seen from standing height (squashed), with motes rising off it
    W, H = 360, 250; bg = Image.new('RGBA', (W, H), (0, 0, 0, 255))
    s = sprite.resize((sprite.width * 7, int(sprite.height * 7 * 0.34)), Image.NEAREST)
    bx, by = (W - s.width) // 2, H - s.height - 24
    bg.alpha_composite(s, (bx, by)); d = ImageDraw.Draw(bg); rnd = random.Random(seed)
    n = {'armed': 16, 'flare': 46, 'recharge': 3}[state]
    for i in range(n):
        x = bx + rnd.uniform(0.1, 0.9) * s.width; y0 = by + s.height * rnd.uniform(0.2, 0.8)
        y = y0 - rnd.uniform(5, 150 if state == 'flare' else 110); k = 1 - (y0 - y) / 160
        col = HOT if rnd.random() < 0.35 or state == 'flare' else MID
        col = tuple(int(cc * max(0.35, k)) for cc in col)
        sz = 6 if rnd.random() < 0.4 else 3
        d.rectangle([x, y, x + sz, y + sz], fill=col)
        if state == 'flare' and i < 14: d.rectangle([x, y + 8, x + 2, y + 30], fill=HOT)
    return bg
rows = [('A  pentagram, redrawn round (33 px)', A()), ('B  ring of the book\'s runes (41 px)', B()), ('C  both (41 px)', C())]
out = Image.new('RGB', (10 + 4 * 370 + 200, 10 + len(rows) * 300), (14, 14, 18)); d = ImageDraw.Draw(out)
for j, (lab, g) in enumerate(rows):
    y = 10 + j * 300; d.text((10, y), lab, fill=(255, 255, 255))
    flat = paint(g, 'armed').resize((g.shape[1] * 5, g.shape[0] * 5), Image.NEAREST); out.paste(flat, (10, y + 20), flat)
    for i, (st, f) in enumerate([('armed', 1), ('flare', 1), ('recharge', 0.4)]):
        v = floor_view(paint(g, st, f), st, seed=j * 7 + i); out.paste(v, (10 + 215 + i * 370, y + 20))
        d.text((10 + 215 + i * 370, y + 274), {'armed': 'armed: embers, motes rising', 'flare': 'flare: white-hot, a burst up', 'recharge': 'recharging: dark, lines filling back'}[st], fill=(210, 210, 210))
out.save('ClaudeNotes/mockups/wards/wards.png'); print(out.size)
