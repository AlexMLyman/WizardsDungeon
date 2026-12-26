# Staff tracer options (2026-12-25): A ember trail, B after-images, C orbiting motes. Drawn over a frame from the
# Arena. Each row: the shot in flight, then the hit. Run from this folder: python staff_tracer.py
from PIL import Image, ImageDraw, ImageFont
import math, random
bg = Image.open('arena_frame.png').convert('RGB')
W_, L_, R_, B_, D_, K_ = (255, 244, 230), (255, 150, 128), (228, 38, 28), (255, 76, 50), (160, 22, 16), (90, 10, 6)
START, END = (1150, 420), (722, 392)      # the staff's tip, and a point on the far door
def lerp(a, b, t): return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)
def scale(t): return 7 - 4 * t            # screen pixels per sprite pixel, smaller as it goes away
def block(d, x, y, s, c): d.rectangle((round(x - s / 2), round(y - s / 2), round(x + s / 2) - 1, round(y + s / 2) - 1), fill=c)
def halo(img, x, y, r, c, a):
    ov = Image.new('RGBA', img.size); od = ImageDraw.Draw(ov)
    for k, f in ((1.0, 0.35), (0.7, 0.6), (0.45, 1.0)):
        od.ellipse((x - r * k, y - r * k, x + r * k, y + r * k), fill=c + (int(255 * a * f),))
    img.alpha_composite(ov)
def spark(img, x, y, s):
    halo(img, x, y, s * 5, R_, 0.28); d = ImageDraw.Draw(img)
    for dx, dy, c in [(0, 0, W_), (-1, 0, L_), (1, 0, L_), (0, -1, L_), (0, 1, L_), (-1, -1, R_), (1, 1, R_), (1, -1, R_), (-1, 1, R_),
                      (-2, 0, D_), (2, 0, D_), (0, -2, D_), (0, 2, D_)]:
        block(d, x + dx * s, y + dy * s, s, c)
def burst(img, x, y, s, stage):
    halo(img, x, y, s * 9, R_, 0.35 if stage == 0 else 0.2); d = ImageDraw.Draw(img)
    r = [2, 4, 5][stage]; c = [W_, B_, D_][stage]
    for a in range(0, 360, 45):
        for k in range(r - (1 if stage else 2), r + 1):
            block(d, x + math.cos(math.radians(a)) * k * s, y + math.sin(math.radians(a)) * k * s, s, c)
    if stage == 0: block(d, x, y, s * 2, W_)
def embers(img, pts, s):
    d = ImageDraw.Draw(img)
    for x, y, age in pts:
        c = L_ if age < 0.2 else B_ if age < 0.45 else R_ if age < 0.7 else D_
        block(d, x, y, max(2, round(s * (1 - age * 0.3))), c)

def trail_points(t, rnd, n=26, fall=10):
    # pixels let go along the path behind the spark, older ones further back, drifting down and aside
    pts = []
    for i in range(n):
        age = i / n
        p = lerp(START, END, max(0, t - age * 0.55))
        pts.append((p[0] + rnd.uniform(-6, 6), p[1] + age * fall + rnd.uniform(-5, 5), age))
    return pts
def scatter(x, y, rnd, n=12):
    return [(x + math.cos(a) * r, y + math.sin(a) * r * 0.6 + r * 0.3, r / 60) for a, r in ((rnd.uniform(0, 6.28), rnd.uniform(14, 56)) for _ in range(n))]

def option(kind, t, hit):
    img = bg.copy().convert('RGBA'); rnd = random.Random(3)
    if not hit:
        x, y = lerp(START, END, t); s = scale(t)
        if kind == 'A': embers(img, trail_points(t, rnd), s)
        if kind == 'B':
            d = ImageDraw.Draw(img)
            for k, c in ((3, D_), (2, R_), (1, B_)):
                px, py = lerp(START, END, t - k * 0.06); ss = scale(t - k * 0.06)
                for dx, dy in [(0, 0), (-1, 0), (1, 0), (0, -1), (0, 1)]:
                    block(d, px + dx * ss, py + dy * ss, ss, c)
        if kind == 'C':
            pts = []
            for m in range(3):
                for k in range(5):   # each mote, and a short trail of where it was
                    tt = t - k * 0.025; a = tt * 40 + m * 2.09
                    px, py = lerp(START, END, tt); r = scale(tt) * 4
                    pts.append((px + math.cos(a) * r * 0.4, py + math.sin(a) * r, k / 6))
            embers(img, pts + trail_points(t, rnd, n=8, fall=6), s)
        spark(img, x, y, s)
    else:
        x, y = END; s = 3
        if kind == 'A': embers(img, [(px + (x - px) * 0.5, py, age) for px, py, age in trail_points(1.0, rnd, 14)], s)
        burst(img, x, y, s, 1)
        sc = scatter(x, y, rnd, 16 if kind == 'C' else 10)
        embers(img, sc, s)
    return img.convert('RGB').crop((620, 290, 1260, 520))

rows = [('A. Ember trail: pixels left behind, drift and fade', 'A'),
        ('B. After-images: fading copies behind the spark', 'B'),
        ('C. Orbiting motes: three motes corkscrew round it', 'C')]
f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 22)
out = Image.new('RGB', (640 * 3 + 40, len(rows) * 270 + 10), (24, 22, 26)); d = ImageDraw.Draw(out)
for r, (name, k) in enumerate(rows):
    d.text((10, r * 270 + 6), name, font=f, fill=(240, 230, 210))
    for c, (t, hit) in enumerate(((0.3, False), (0.75, False), (1, True))):
        out.paste(option(k, t, hit), (10 + c * 650, r * 270 + 34))
d.text((10 + 2 * 650, 6), 'The hit (same burst for all)', font=f, fill=(180, 170, 160))
out.save('staff_tracer.png')
