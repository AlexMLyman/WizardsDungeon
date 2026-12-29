# The amulet (2026-12-28): the crystal recolored teal, and its cord loop animated in a few drawn frames: a 3D loop
# that sways and breathes, redrawn each frame at the sprite's own 32x32 pixels, near side light, far side dark.
# python amulet_cord.py  ->  amulet_cord.gif, amulet_cord.png (frames)
import math
from PIL import Image

SRC = '../../Assets/Sprites/32_rogues/items.png'
CORD_LIGHT, CORD_DARK = (143, 73, 117, 255), (71, 33, 56, 255)
TEAL = {  # the crystal's five shades, blue -> teal
    (52, 148, 203, 255): (34, 168, 150, 255),
    (205, 209, 236, 255): (190, 236, 222, 255),
    (165, 181, 212, 255): (140, 198, 186, 255),
    (18, 39, 77, 255): (12, 56, 58, 255),
    (222, 249, 252, 255): (236, 255, 246, 255),
}
FRAMES = 12

sheet = Image.open(SRC).convert('RGBA')
amulet = sheet.crop((32, sheet.height - 288 - 32, 64, sheet.height - 288))

def crystal(teal):
    im = Image.new('RGBA', (32, 32))
    for y in range(32):
        for x in range(32):
            p = amulet.getpixel((x, y))
            if p[3] == 0 or p in (CORD_LIGHT, CORD_DARK): continue
            im.putpixel((x, y), TEAL.get(p, p) if teal else p)
    return im

def line(im, a, b, color, over):
    (x0, y0), (x1, y1) = a, b
    n = max(int(math.ceil(max(abs(x1 - x0), abs(y1 - y0)))), 1)
    for k in range(n + 1):
        x, y = round(x0 + (x1 - x0) * k / n), round(y0 + (y1 - y0) * k / n)
        if 0 <= x < 32 and 0 <= y < 32:
            if over or im.getpixel((x, y))[3] == 0: im.putpixel((x, y), color)

def cord(t):
    """The loop at time t (0..1, looping): points in 3D, the knot at the crystal's top."""
    knot = (19.0, 17.0, 0.0)
    sway = math.radians(16) * math.sin(2 * math.pi * t)          # turning slowly about the vertical
    tilt = math.radians(62 + 6 * math.sin(2 * math.pi * t + 1))  # how far the loop's plane leans back
    pts = []
    N = 48
    for i in range(N):
        a = 2 * math.pi * i / N
        # A loop hanging from the knot: a circle whose bottom is the knot, breathing a little out of round.
        r = 10.5 * (1 + 0.1 * math.sin(2 * a + 2 * math.pi * t) + 0.05 * math.sin(3 * a - 2 * math.pi * t))
        lx, ly = r * math.sin(a), -r * (1 - math.cos(a))
        # The dip in the middle of its top, like the drawn cord's, drifting a little side to side.
        dip = a - math.pi - 0.25 * math.sin(2 * math.pi * t)
        ly += 4.0 * math.exp(-(dip / 0.45) ** 2)
        # And the fold near the knot: a small inward kink on one side.
        kink = a - 0.9
        lx -= 1.8 * math.exp(-(kink / 0.3) ** 2)
        # Lean the plane back (rotate about x), then sway (rotate about y).
        y, z = ly * math.cos(tilt), -ly * math.sin(tilt)   # leaning back: the top of the loop is the far side
        x = lx
        x, z = x * math.cos(sway) + z * math.sin(sway), -x * math.sin(sway) + z * math.cos(sway)
        pts.append((knot[0] - 4 + x * 1.0, knot[1] + y * 1.3, z))
    return pts

def frame(t, teal=True):
    im = Image.new('RGBA', (32, 32))
    pts = cord(t)
    mid = sum(p[2] for p in pts) / len(pts)   # near and far measured from the loop's own middle
    pts = [(p[0], p[1], p[2] - mid) for p in pts]
    segs = [(pts[i], pts[(i + 1) % len(pts)]) for i in range(len(pts))]
    # far side first, dark; then the crystal; then the near side, light, over it.
    for a, b in segs:
        if (a[2] + b[2]) / 2 > 0: line(im, (a[0], a[1]), (b[0], b[1]), CORD_DARK, False)
    im.alpha_composite(crystal(teal))
    for a, b in segs:
        if (a[2] + b[2]) / 2 <= 0: line(im, (a[0], a[1]), (b[0], b[1]), CORD_LIGHT, True)
    return im

S = 10
frames = []
for f in range(FRAMES):
    t = f / FRAMES
    canvas = Image.new('RGBA', (32 * S * 3 + 40, 32 * S + 20), (24, 22, 30, 255))
    canvas.alpha_composite(amulet.resize((32 * S, 32 * S), 0), (10, 10))
    canvas.alpha_composite(crystal(True).resize((32 * S, 32 * S), 0), (20 + 32 * S, 10))
    # the original cord drawn back over the teal crystal, still
    still = crystal(True)
    for y in range(32):
        for x in range(32):
            p = amulet.getpixel((x, y))
            if p in (CORD_LIGHT, CORD_DARK): still.putpixel((x, y), p)
    canvas.alpha_composite(still.resize((32 * S, 32 * S), 0), (20 + 32 * S, 10))
    canvas.alpha_composite(frame(t).resize((32 * S, 32 * S), 0), (30 + 64 * S, 10))
    frames.append(canvas)
frames[0].save('amulet_cord.gif', save_all=True, append_images=frames[1:], duration=110, loop=0, disposal=2)
strip = Image.new('RGBA', (32 * 6 * FRAMES, 32 * 6), (24, 22, 30, 255))
for f in range(FRAMES): strip.alpha_composite(frame(f / FRAMES).resize((32 * 6, 32 * 6), 0), (f * 32 * 6, 0))
strip.save('amulet_cord.png')
print('ok')
