# The book's rune shot: what surrounds the rune (2026-12-27). Animated, since the rejected looks
# of 2026-12-18 (halo, outline, ring, dither seal, stone) were all static and flat.
# Colors are placeholders: the book's color isn't chosen yet. Run from this folder.
import sys
src = open('runes.py').read().split("BOOK = ")[0]
exec(src)
exec("def line" + open('runes.py').read().split("def line")[1].split("\ndef ")[0])
exec("def rune_pixels" + open('runes.py').read().split("def rune_pixels")[1].split("\ndef ")[0])

BODY, EDGE, DARK, GLINT = (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240)
ARENA = sys.argv[1]
N = 8   # frames
random.seed(4)

def strokes_of(name):
    for n, u, s in RUNES:
        if n == name: return s

def rune_img(px, size=40, off=(12, 12), glint=True):
    im = Image.new('RGBA', (size, size))
    for x, y in px:  # a darker shadow down-right, so it reads as a thing
        if (x + 1, y + 1) not in px: im.putpixel((off[0] + x + 1, off[1] + y + 1), DARK + (255,))
    for x, y in px: im.putpixel((off[0] + x, off[1] + y), BODY + (255,))
    for x, y in px:  # the top-left edge of each stroke a shade warmer
        if (x - 1, y) not in px and (x, y - 1) not in px: im.putpixel((off[0] + x, off[1] + y), EDGE + (255,))
    if glint:
        gx, gy = min(px, key=lambda p: p[0] + p[1])
        im.putpixel((off[0] + gx, off[1] + gy), GLINT + (255,))
    return im

def put(im, x, y, c, a=255):
    x, y = int(round(x)), int(round(y))
    if 0 <= x < im.width and 0 <= y < im.height: im.putpixel((x, y), c + (a,))

# Each look: f(t, px) -> 40x40 RGBA. t in 0..N-1. Travel is "away from you": trails go down, towards the book.
def wisps(t, px):
    im = Image.new('RGBA', (40, 40))
    for k in range(2):
        for tail in range(5):
            a = (t - tail * 0.35) / N * math.pi * 2 + k * math.pi
            x = 20 + math.cos(a) * 13; y = 20 + math.sin(a) * 6 + tail * 1.2
            put(im, x, y, [GLINT, BODY, EDGE, EDGE, DARK][tail])
    r = rune_img(px); im.alpha_composite(r)
    for k in range(2):  # the front half of each orbit passes over the rune
        a = t / N * math.pi * 2 + k * math.pi
        if math.sin(a) > 0: put(im, 20 + math.cos(a) * 13, 20 + math.sin(a) * 6, GLINT)
    return im

EMBERS = [(random.choice(range(16)), random.random(), random.choice([GLINT, BODY, EDGE])) for _ in range(10)]
def shedding(t, px):
    im = Image.new('RGBA', (40, 40))
    pl = sorted(px)
    for i, (k, ph, c) in enumerate(EMBERS):
        x, y = pl[(k * 7 + i * 5) % len(pl)]
        age = ((t / N) + ph) % 1
        col = c if age < 0.4 else EDGE if age < 0.7 else DARK
        put(im, 12 + x + math.sin(i + age * 3) * 1.5, 12 + y + age * 14, col)
    im.alpha_composite(rune_img(px))
    for i in range(2):  # strokes crackle: a few pixels flash white
        x, y = pl[(t * 5 + i * 11) % len(pl)]
        put(im, 12 + x, 12 + y, GLINT)
    return im

def afterimages(t, px):
    im = Image.new('RGBA', (40, 40))
    for k, (dy, dens) in enumerate([(8, 0.25), (4, 0.5)]):
        jitter = (t + k) % 2
        for x, y in px:
            if ((x + y + jitter) % 4) < dens * 4: put(im, 12 + x, 12 + y + dy, EDGE if k else DARK)
    im.alpha_composite(rune_img(px))
    return im

def written(t, px):
    # The rune writes itself in flight: lit pixels appear along its strokes, a bright nib leading.
    order = sorted(px, key=lambda p: (p[1], p[0]))
    n = len(order)
    shown = int(n * min(1, (t + 1) / (N * 0.6)))
    sub = set(order[:shown])
    im = rune_img(sub, glint=False) if sub else Image.new('RGBA', (40, 40))
    if shown < n:
        x, y = order[max(shown - 1, 0)]
        for dx, dy in [(0, 0), (1, 0), (0, 1), (-1, 0), (0, -1)]: put(im, 12 + x + dx, 12 + y + dy, GLINT)
    else:
        gx, gy = min(px, key=lambda p: p[0] + p[1]); put(im, 12 + gx, 12 + gy, GLINT)
    return im

def ticks(t, px):
    im = Image.new('RGBA', (40, 40))
    for k in range(6):  # a broken, turning circle of short marks: a magic circle, not a solid ring
        a0 = k / 6 * math.pi * 2 + t / N * math.pi * 2 / 6
        for s in range(3):
            a = a0 + s * 0.12
            put(im, 20 + math.cos(a) * 16, 20 + math.sin(a) * 16, EDGE if s else BODY)
    im.alpha_composite(rune_img(px))
    return im

FL = [random.random() for _ in range(40)]
def burning(t, px):
    im = Image.new('RGBA', (40, 40))
    tops = [(x, y) for x, y in px if (x, y - 1) not in px]
    for i, (x, y) in enumerate(tops):
        h = int(1 + 3 * ((FL[i % 40] + t * 0.37 * (1 + i % 3)) % 1))
        for k in range(1, h + 1): put(im, 12 + x, 12 + y - k, [BODY, EDGE, EDGE, DARK][min(k - 1, 3)])
    im.alpha_composite(rune_img(px))
    return im

LOOKS = [
    ('A  Wisps', 'Two wisps spiral around it as it flies.', wisps),
    ('B  Shedding', 'Its strokes crackle and shed embers that fall behind.', shedding),
    ('C  Afterimages', 'Two dithered echoes trail behind it.', afterimages),
    ('D  Written', 'It writes itself in flight, a bright nib leading.', written),
    ('E  Turning marks', 'A broken magic circle of short marks turns around it.', ticks),
    ('F  Burning', 'Its top edges burn with little flickering flames.', burning),
]
SHOW = ['Tiwaz', 'Kenaz', 'Othala']
PXS = [rune_pixels(strokes_of(n)) for n in SHOW]

bg = Image.open(ARENA).convert('RGBA').crop((240, 135, 1200, 675))
f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20)
CELL, ROW, TOP = 200, 300, 110
W = 340 + 3 * (CELL + 10) + 500
frames = []
for t in range(N):
    o = Image.new('RGB', (W, TOP + ROW * len(LOOKS)), (20, 20, 26))
    d = ImageDraw.Draw(o)
    d.text((20, 14), "The book's shot: what goes around the rune", font=f1, fill=(255, 255, 255))
    d.text((20, 60), "Colors are placeholders (not chosen yet). Each moves: the rejected looks of 12-18 were static.", font=f2, fill=(200, 200, 200))
    for r, (title, desc, fn) in enumerate(LOOKS):
        y0 = TOP + r * ROW
        d.text((20, y0 + 20), title, font=f1, fill=(255, 255, 255))
        words, line_, yy = desc.split(), '', y0 + 70
        for w_ in words:
            if d.textlength(line_ + ' ' + w_, font=f2) > 300: d.text((20, yy), line_.strip(), font=f2, fill=(200, 200, 200)); line_, yy = '', yy + 26
            line_ += ' ' + w_
        d.text((20, yy), line_.strip(), font=f2, fill=(200, 200, 200))
        for c, px in enumerate(PXS):
            cell = Image.new('RGBA', (40, 40), (0, 0, 0, 255))
            cell.alpha_composite(fn((t + c * 3) % N, px))
            o.paste(cell.resize((CELL, CELL), 0), (340 + c * (CELL + 10), y0 + 20))
        # In flight: four shots in a stream from the book towards an enemy, nearest biggest.
        scene = bg.copy()
        path = [(470, 350), (438, 282), (416, 238), (402, 208)]
        for k, ((x, y), s) in enumerate(zip(path, [5.5, 4, 2.9, 2.1])):
            shot = fn((t + k * 2) % N, PXS[k % 3]).resize((int(40 * s), int(40 * s)), 0)
            scene.alpha_composite(shot, (int(x - 20 * s), int(y - 20 * s)))
        o.paste(scene.resize((480, 270)), (340 + 3 * (CELL + 10) + 10, y0 + 15))
    frames.append(o)
frames[0].save('book_shot_looks.gif', save_all=True, append_images=frames[1:], duration=90, loop=0)
frames[0].save('book_shot_looks.png')
print('ok')
