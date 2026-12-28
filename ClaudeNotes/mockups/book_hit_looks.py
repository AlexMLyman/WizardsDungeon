# The book's rune hit: three looks, animated, at game size on the Arena (2026-12-27). Gold, no outline.
# Run from this folder: python book_hit_looks.py <arena frame>
import sys
exec(open('runes.py').read().split("BOOK = ")[0])
exec("def line" + open('runes.py').read().split("def line")[1].split("\ndef ")[0])
exec("def rune_pixels" + open('runes.py').read().split("def rune_pixels")[1].split("\ndef ")[0])
BODY, EDGE, SHADOW, GLINT = (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240)
random.seed(3)
N = 12  # frames at 30 a second: 0.4 s

def strokes_px(strokes):
    whole = rune_pixels(strokes, center=False); cen = rune_pixels(strokes)
    dx = min(x for x, y in cen) - min(x for x, y in whole); dy = min(y for x, y in cen) - min(y for x, y in whole)
    out = []
    for s in strokes:
        px = set()
        for a, b in zip(s, s[1:]): line(px, a, b, 2)
        out.append({(x + dx, y + dy) for x, y in px})
    return out

def paint(im, px, ox, oy, col=None, flash=False):
    for x, y in px:
        if (x + 1, y + 1) not in px and not flash: put(im, ox + x + 1, oy + y + 1, SHADOW)
    for x, y in px:
        c = GLINT if flash else col or (EDGE if (x - 1, y) not in px and (x, y - 1) not in px else BODY)
        put(im, ox + x, oy + y, c)

def put(im, x, y, c):
    x, y = int(round(x)), int(round(y))
    if 0 <= x < im.width and 0 <= y < im.height: im.putpixel((x, y), c + (255,))

def fade(k):  # color over a piece's life
    return BODY if k < 0.35 else EDGE if k < 0.7 else SHADOW

def piece_img(px):
    xs = [x for x, y in px]; ys = [y for x, y in px]
    im = Image.new('RGBA', (max(xs) - min(xs) + 3, max(ys) - min(ys) + 3))
    paint(im, {(x - min(xs), y - min(ys)) for x, y in px}, 0, 0)
    return im, (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2

def tinted(im, col):
    o = im.copy()
    for y in range(o.height):
        for x in range(o.width):
            r, g, b, a = o.getpixel((x, y))
            if a: o.putpixel((x, y), (SHADOW if (r, g, b) == SHADOW else col) + (255,))
    return o

# Each look: f(t, strokes, canvas 48x48) draws the hit at the canvas centre. Travel: into the screen.
def shatter(t, st, im):
    """A: the rune flashes white for a frame, then its strokes fly apart, tumble, fall and burn out."""
    if t == 0:
        allpx = set().union(*st); paint(im, allpx, 16, 16, flash=True); return
    k = (t - 1) / (N - 1)
    for i, px in enumerate(st):
        pim, cx, cy = piece_img(px)
        rnd = random.Random(i * 7 + len(st))
        ang = math.atan2(cy - 7.5, cx - 7.5) if (cx, cy) != (7.5, 7.5) else rnd.uniform(0, 6.28)
        sp = rnd.uniform(14, 22)
        x = 16 + cx + math.cos(ang) * sp * k; y = 16 + cy + math.sin(ang) * sp * k + 30 * k * k
        rot = rnd.choice([-1, 1]) * 300 * k
        p = tinted(pim, fade(k)).rotate(rot, expand=True, resample=0)
        im.alpha_composite(p, (int(x - p.width / 2), int(y - p.height / 2)))

def pop(t, st, im):
    """B: the rune swells to 1.5x and flashes, then bursts into embers (no strokes)."""
    allpx = set().union(*st)
    if t < 3:
        s = [1.0, 1.3, 1.5][t]
        r = Image.new('RGBA', (20, 20)); paint(r, allpx, 2, 2, flash=t == 2)
        r = r.resize((int(20 * s), int(20 * s)), 0)
        im.alpha_composite(r, (24 - r.width // 2, 24 - r.height // 2)); return
    k = (t - 3) / (N - 3)
    rnd = random.Random(5)
    for i in range(16):
        x0, y0 = rnd.choice(sorted(allpx)); a = math.atan2(y0 - 7.5, x0 - 7.5) + rnd.uniform(-0.4, 0.4)
        sp = rnd.uniform(10, 22)
        put(im, 16 + x0 + math.cos(a) * sp * k, 16 + y0 + math.sin(a) * sp * k + 20 * k * k, GLINT if k < 0.2 else fade(k))

def stamp(t, st, im):
    """C: on a wall the rune stamps itself flat and glows for a moment, while its strokes fall off it."""
    allpx = set().union(*st)
    k = t / (N - 1)
    if t < 2: paint(im, allpx, 16, 16, flash=True)
    else:  # the imprint: drawn one shade dimmer each few frames, then gone
        col = EDGE if k < 0.45 else SHADOW if k < 0.8 else None
        if col:
            for x, y in allpx:
                if (x + y + t) % (1 if k < 0.45 else 2) == 0: put(im, 16 + x, 16 + y, col)
    for i, px in enumerate(st[:2]):  # two strokes peel off and drop
        if t < 2: continue
        kk = (t - 2) / (N - 2)
        pim, cx, cy = piece_img(px)
        rnd = random.Random(i + 11)
        x = 16 + cx + rnd.uniform(-6, 6) * kk; y = 16 + cy + 26 * kk * kk
        p = tinted(pim, fade(kk)).rotate(rnd.choice([-1, 1]) * 200 * kk, expand=True, resample=0)
        im.alpha_composite(p, (int(x - p.width / 2), int(y - p.height / 2)))

LOOKS = [('A  Shatter into strokes', 'A white flash for one frame, then its strokes fly apart, tumble, fall and burn out.', shatter),
         ('B  Pop', 'It swells and flashes white, then bursts into embers. No strokes.', pop),
         ('C  Stamp', 'On walls: it stamps flat and glows for a moment, dimming, while strokes fall off.', stamp)]
SHOW = ['Tiwaz', 'Othala', 'Sowilo']
STS = [strokes_px([s for n, u, s in RUNES if n == name][0]) for name in SHOW]
arena = Image.open(sys.argv[1]).convert('RGBA')
SPOTS = [('Brick pillar', (420, 120)), ('Goblins', (690, 400)), ('Torch wall', (60, 280))]
f1 = font('alagard.ttf', 30); f2 = font('alagard.ttf', 18)
C = 300
frames = []
for t in range(N + 6):
    tt = min(t, N - 1) if t < N else None
    o = Image.new('RGB', (330 + 3 * (C + 10), 110 + 3 * (C + 20)), (20, 20, 26))
    d = ImageDraw.Draw(o)
    d.text((20, 14), "The book's hit: three looks", font=f1, fill=(255, 255, 255))
    d.text((20, 56), "At game size (about 3 m out), shown 2x, 30 frames a second. Gold, no outline.", font=f2, fill=(200, 200, 200))
    for r, (title, desc, fn) in enumerate(LOOKS):
        y0 = 110 + r * (C + 20)
        d.text((20, y0 + 10), title.split('  ')[0] + '  ' + title.split('  ')[1], font=f1, fill=(255, 255, 255))
        words, ln, yy = desc.split(), '', y0 + 56
        for w_ in words:
            if d.textlength(ln + ' ' + w_, font=f2) > 290: d.text((20, yy), ln.strip(), font=f2, fill=(200, 200, 200)); ln, yy = '', yy + 24
            ln += ' ' + w_
        d.text((20, yy), ln.strip(), font=f2, fill=(200, 200, 200))
        for i, (name, (x, y)) in enumerate(SPOTS):
            bg = arena.crop((x, y, x + 150, y + 150))
            if tt is not None:
                for k, (cx, cy) in enumerate([(75, 75), (32, 40), (115, 110)]):
                    ttt = tt - k * 3
                    if ttt < 0: continue
                    c = Image.new('RGBA', (48, 48)); fn(ttt, STS[k], c)
                    c = c.resize((96, 96), 0) if k == 0 else c.resize((72, 72), 0)
                    bg.alpha_composite(c, (cx - c.width // 2, cy - c.height // 2))
            o.paste(bg.resize((C, C), 0), (330 + i * (C + 10), y0))
    frames.append(o)
frames[0].save('book_hit_looks.gif', save_all=True, append_images=frames[1:], duration=33, loop=0)
frames[4].save('book_hit_looks.png')
print('ok')
