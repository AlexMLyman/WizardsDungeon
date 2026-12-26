# Staff shot options in motion (2026-12-26), after Alex found the shaded orb lifeless ("an art class sketch perfectly
# translating along"). Each is drawn in the staff head's reds and moves, flickers or wobbles as it flies.
# Writes staff_shot_motion.gif. Run from this folder: python staff_shot_motion.py
from PIL import Image, ImageDraw, ImageFont
import math, random
W, L, B, R, D = (255, 244, 236), (255, 150, 128), (255, 76, 50), (228, 38, 28), (160, 22, 16)
def put(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height: im.putpixel((int(x), int(y)), c + (255,))

def motes(t):
    """A: the staff's three motes, braided round a hot core, each leaving a pixel behind."""
    im = Image.new('RGBA', (12, 12)); c = 5.5
    for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1)): put(im, 5 + dx, 5 + dy, W if (dx + dy) % 2 == 0 else L)
    for k in range(3):
        for back, col in ((0, None), (1, R), (2, D)):
            a = t * 14 + k * 2.094 - back * 0.55
            x = c + math.cos(a) * 4.2; y = c + math.sin(a) * 2.2 + math.cos(a) * 1.2
            put(im, round(x), round(y), (L if math.sin(a) > 0 else B) if col is None else col)
    return im

def blob(t):
    """B: an unstable blob of magic: its outline boils every frame, hot white core, crimson rim."""
    im = Image.new('RGBA', (12, 12)); rnd = random.Random(int(t * 15))
    bumps = [rnd.uniform(-0.9, 0.9) for _ in range(8)]
    for y in range(12):
        for x in range(12):
            dx, dy = x - 5.5, y - 5.5; d = math.hypot(dx, dy); a = math.atan2(dy, dx)
            rr = 3.6 + bumps[int((a + math.pi) / (2 * math.pi) * 8) % 8]
            if d < 1.3: put(im, x, y, W)
            elif d < 2.4: put(im, x, y, L)
            elif d < rr - 0.9: put(im, x, y, B)
            elif d < rr: put(im, x, y, R if rnd.random() < 0.8 else D)
    for _ in range(2):   # a spark or two flicking off
        a = rnd.uniform(0, 6.28); r = rnd.uniform(4.6, 5.6); put(im, 5.5 + math.cos(a) * r, 5.5 + math.sin(a) * r, rnd.choice((L, B, D)))
    return im

def star(t):
    """C: a spinning four-point star: white heart, scarlet points, crimson tips, pulsing."""
    im = Image.new('RGBA', (13, 13)); c = 6; turn = int(t * 16) % 2; pulse = 4 + (int(t * 10) % 2)
    for dx, dy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)): put(im, c + dx, c + dy, W)
    dirs = [(1, 0), (0, 1), (-1, 0), (0, -1)] if turn == 0 else [(1, 1), (-1, 1), (-1, -1), (1, -1)]
    for ux, uy in dirs:
        for k in range(2, pulse + 1 if turn == 0 else pulse):
            put(im, c + ux * k, c + uy * k, L if k == 2 else B if k < pulse - 1 else R)
        put(im, c + ux * (pulse + (1 if turn == 0 else 0)), c + uy * (pulse + (1 if turn == 0 else 0)), D)
    return im

OPTIONS = [('A. Braided motes', 'The three motes, braided round a hot\ncore: the motes really become the shot', motes),
           ('B. Boiling blob', 'Its outline boils every frame, like the\ngoblin mage\'s fireball; sparks flick off', blob),
           ('C. Spinning star', 'A four-point star that spins and pulses', star)]
f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 18)
fs = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 14)
bg = Image.open('arena_frame.png').convert('RGBA').crop((560, 250, 1240, 520))
START, END = (600, 175), (160, 140)
frames = []
N = 48
for i in range(N):
    t = i / 30
    out = Image.new('RGBA', (1060, 3 * 290 + 10), (24, 22, 26, 255)); d = ImageDraw.Draw(out)
    for k, (name, note, fn) in enumerate(OPTIONS):
        y0 = 5 + k * 290
        d.text((10, y0), name, font=f, fill=(240, 230, 210)); d.multiline_text((10, y0 + 24), note, font=fs, fill=(180, 170, 160))
        spr = fn(t)
        big = spr.resize((spr.width * 12, spr.height * 12), Image.NEAREST)
        panel = Image.new('RGBA', (160, 160), (12, 12, 14, 255)); panel.alpha_composite(big, ((160 - big.width) // 2, (160 - big.height) // 2))
        out.alpha_composite(panel, (40, y0 + 70))
        scene = bg.copy()
        p = (i % 16) / 16   # a shot every 16 frames, crossing the room
        x = START[0] + (END[0] - START[0]) * p; y = START[1] + (END[1] - START[1]) * p
        # every option also wobbles off its line a little, so it never slides along perfectly
        x += math.sin(p * 18) * 4; y += math.cos(p * 18) * 3
        z = max(2, round(6 - 4 * p))
        sp = spr.resize((spr.width * z, spr.height * z), Image.NEAREST)
        ov = Image.new('RGBA', scene.size); od = ImageDraw.Draw(ov)
        for rr, a in ((2.0, 30), (1.4, 45)):
            Rr = spr.width * z * 0.5 * rr; od.ellipse((x - Rr, y - Rr, x + Rr, y + Rr), fill=B + (a,))
        scene.alpha_composite(ov); scene.alpha_composite(sp, (int(x - sp.width / 2), int(y - sp.height / 2)))
        out.alpha_composite(scene, (370, y0 + 10))
    frames.append(out.convert('RGB').convert('P', palette=Image.ADAPTIVE))
frames[0].save('staff_shot_motion.gif', save_all=True, append_images=frames[1:], duration=66, loop=0)
frames[5].convert('RGB').save('staff_shot_motion.png')
