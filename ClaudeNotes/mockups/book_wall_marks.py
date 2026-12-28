# The book's rune left on the wall: three looks, drawn as sprites (Alex, 2026-12-27). Not in the game yet.
# A burnt in, B written, C a splat with the rune in it. Run from this folder:
#   python book_wall_marks.py <arena frame>
import sys
exec(open('runes.py').read().split("BOOK = ")[0])
exec("def line" + open('runes.py').read().split("def line")[1].split("\ndef ")[0])
exec("def rune_pixels" + open('runes.py').read().split("def rune_pixels")[1].split("\ndef ")[0])
GLINT, BODY, EDGE, SHADOW = (255, 255, 240), (250, 222, 110), (214, 150, 40), (120, 70, 16)
CHAR, CHAR2 = (58, 38, 24), (84, 56, 30)
NF = 16            # frames at 10 a second: 1.6 s, as long as the stamp
C = 40            # canvas, in rune pixels
O = 12            # where the 16x16 rune sits in it

def put(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height: im.putpixel((x, y), c + (255,))

def dith(x, y, level):  # level 0 none, 1 half (checker), 2 quarter
    return True if level == 0 else ((x + y) % 2 == 0) if level == 1 else (x % 2 == 0 and y % 2 == 0)

def burnt(t, name, px, im):
    """A: scorched into the stone; the gold left in its cracks cools out, then the brand fades."""
    rnd = random.Random(sum(map(ord, name)))
    if t == 0:
        for x, y in px: put(im, O + x, O + y, GLINT)
        return
    rough = set()
    for x, y in px:
        for dx, dy in ((1,0),(-1,0),(0,1),(0,-1),(1,1),(-1,-1),(1,-1),(-1,1)):
            q = (x + dx, y + dy)
            if q not in px and rnd.random() < 0.22: rough.add(q)
    specks = {(rnd.randint(-2, 17), rnd.randint(-2, 17)) for _ in range(6)}
    level = 0 if t < 11 else 1 if t < 14 else 2
    for x, y in rough | specks:
        if dith(x, y, level): put(im, O + x, O + y, CHAR)
    for x, y in px:
        if dith(x, y, level): put(im, O + x, O + y, CHAR2)
    order = sorted(px, key=lambda p: rnd.random())          # which crack pixels cool first
    hot = max(0, int(len(order) * (1 - (t - 1) / 9)))
    for i, (x, y) in enumerate(order[:hot]):
        k = i / max(1, hot)                                # the last ones still hot are the brightest
        put(im, O + x, O + y, GLINT if t == 1 else BODY if k > 0.5 else EDGE)

def ordered(strokes):
    """The rune's pixels in the order a pen would draw them."""
    out = []
    whole = rune_pixels(strokes, center=False); cen = rune_pixels(strokes)
    dx = min(x for x, y in cen) - min(x for x, y in whole); dy = min(y for x, y in cen) - min(y for x, y in whole)
    for s in strokes:
        for a, b in zip(s, s[1:]):
            seg = set(); line(seg, a, b, 2)
            for p in sorted(seg, key=lambda p: (p[0] - a[0]) ** 2 + (p[1] - a[1]) ** 2):
                q = (p[0] + dx, p[1] + dy)
                if q not in out: out.append(q)
    return out

def written(t, name, strokes, im):
    """B: the rune writes itself onto the wall in glowing ink, stroke by stroke, then fades."""
    order = ordered(strokes)
    n = len(order) if t >= 4 else int(len(order) * (t + 1) / 4)
    col = BODY if t < 9 else EDGE if t < 12 else SHADOW
    level = 0 if t < 12 else 1 if t < 14 else 2
    if t >= 15: return
    for i, (x, y) in enumerate(order[:n]):
        c = GLINT if t < 4 and i >= n - 3 else col
        if dith(x, y, level): put(im, O + x, O + y, c)
    if t < 4 and n:  # a spark or two off the pen's tip
        rnd = random.Random(t * 13 + len(name))
        x, y = order[n - 1]
        for _ in range(2): put(im, O + x + rnd.randint(-3, 3), O + y + rnd.randint(-3, 3), GLINT)

def splat(t, name, px, im):
    """C: a ragged gold splash, with the rune cut out of its middle as a dark shape."""
    rnd = random.Random(sum(map(ord, name)))
    lobes = [(rnd.uniform(0.6, 1.6), rnd.randint(3, 6), rnd.uniform(0, 6.28)) for _ in range(3)]
    drops = [(rnd.uniform(0, 6.28), rnd.uniform(12, 16)) for _ in range(5)]
    grow = 0.55 if t == 0 else 1.0
    cx = cy = O + 7.5
    if t >= 15: return
    heat = 0 if t < 2 else 1 if t < 7 else 2 if t < 11 else 3
    level = 0 if t < 7 else 1 if t < 13 else 2
    for y in range(C):
        for x in range(C):
            ddx, ddy = x + 0.5 - cx, y + 0.5 - cy
            d = math.hypot(ddx, ddy); a = math.atan2(ddy, ddx)
            r = (10 + sum(m * math.sin(k * a + p) for m, k, p in lobes)) * grow
            if d > r: continue
            inner = d < r * 0.55
            if d > r * 0.8 and not dith(x, y, 1): continue      # the dithered rim
            if not dith(x, y, level): continue
            c = [GLINT if inner else BODY, BODY if inner else EDGE, EDGE, SHADOW][heat]
            put(im, x, y, c)
    for a, dist in drops:
        x = int(cx + math.cos(a) * dist * grow); y = int(cy + math.sin(a) * dist * grow)
        if t < 11: put(im, x, y, [BODY, EDGE, EDGE, SHADOW][heat])
    for x, y in px:  # the rune, dark in the middle; lasts a little longer than the splash
        if dith(x, y, 0 if t < 11 else 1 if t < 14 else 2): put(im, O + x, O + y, CHAR)

LOOKS = [('A  Burnt in', 'Scorched into the stone. Gold glows in the cracks and cools out, then the brand fades.', burnt),
         ('B  Written', 'The rune writes itself on the wall in glowing ink, stroke by stroke, then fades.', written),
         ('C  Splat', 'A ragged gold splash with the rune cut out of its middle, dark. It cools, then goes.', splat)]
SHOW = ['Fehu', 'Othala', 'Sowilo']
DATA = {n: s for n, u, s in RUNES}

def frame(fn, t, name):
    im = Image.new('RGBA', (C, C))
    if fn is written: fn(t, name, DATA[name], im)
    else: fn(t, name, rune_pixels(DATA[name]), im)
    return im

arena = Image.open(sys.argv[1]).convert('RGBA')
wall = arena.crop((430, 130, 430 + 120, 130 + 120))     # plain brick from the Arena
f1 = font('alagard.ttf', 30); f2 = font('alagard.ttf', 18)

# Sheet: each look, each rune, key frames at 3x on the wall (about how big at a few meters), then 6x.
KEY = [0, 1, 3, 6, 9, 12, 14]
S = 3
cell = C * S
sheet = Image.new('RGB', (330 + len(KEY) * (cell + 6), 110 + 3 * (len(SHOW) * (cell + 6) + 30)), (20, 20, 26))
d = ImageDraw.Draw(sheet)
d.text((20, 14), "The book's rune on the wall: three looks", font=f1, fill=(255, 255, 255))
d.text((20, 56), "Frames at 10 a second (1.6 s). Shown at 3x on the Arena's brick, about game size a few meters out.", font=f2, fill=(200, 200, 200))
for i, t in enumerate(KEY):
    d.text((330 + i * (cell + 6), 84), '%.1f s' % (t / 10), font=f2, fill=(160, 160, 160))
y0 = 110
for title, desc, fn in LOOKS:
    d.text((20, y0 + 6), title, font=f1, fill=(255, 255, 255))
    words, ln, yy = desc.split(), '', y0 + 50
    for w_ in words:
        if d.textlength(ln + ' ' + w_, font=f2) > 290: d.text((20, yy), ln.strip(), font=f2, fill=(200, 200, 200)); ln, yy = '', yy + 24
        ln += ' ' + w_
    d.text((20, yy), ln.strip(), font=f2, fill=(200, 200, 200))
    for r, name in enumerate(SHOW):
        for i, t in enumerate(KEY):
            bg = wall.copy()
            bg.alpha_composite(frame(fn, t, name).resize((cell, cell), 0))
            sheet.paste(bg.convert('RGB'), (330 + i * (cell + 6), y0 + r * (cell + 6)))
    y0 += len(SHOW) * (cell + 6) + 30
sheet.save('book_wall_marks.png')

# GIF: the three looks side by side, all three runes, looping with a pause.
frames = []
for t in list(range(NF)) + [NF] * 5:
    o = Image.new('RGB', (3 * (cell * 2 + 20) + 20, cell * 2 + 90), (20, 20, 26))
    dd = ImageDraw.Draw(o)
    for k, (title, desc, fn) in enumerate(LOOKS):
        x0 = 20 + k * (cell * 2 + 20)
        dd.text((x0, 14), title, font=f1, fill=(255, 255, 255))
        bg = wall.resize((cell * 2, cell * 2), 0)
        if t < NF:
            for j, name in enumerate(SHOW):
                im = frame(fn, t, name).resize((cell * 2 // 3, cell * 2 // 3), 0)
                bg.alpha_composite(im, (j * cell * 2 // 3, (cell * 2 - im.height) // 2 + (j - 1) * 30))
        o.paste(bg.convert('RGB'), (x0, 60))
    frames.append(o)
frames[0].save('book_wall_marks.gif', save_all=True, append_images=frames[1:], duration=100, loop=0)
print('ok')
