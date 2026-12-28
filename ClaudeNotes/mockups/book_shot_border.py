# The book's rune shot on the Arena's busiest backgrounds: does it need a dark border, like the
# crosshair and HUD numbers? (2026-12-27). Look B (shedding), placeholder gold. Run from this folder.
import sys
exec(open('book_shot_looks.py').read().split("LOOKS = [")[0].replace("ARENA = sys.argv[1]", "ARENA = None"))
OUT = (14, 10, 6)
PXS = [rune_pixels(strokes_of(n)) for n in ["Tiwaz", "Kenaz", "Othala"]]

def bordered(t, px, kind):
    base = shedding(t, px)
    if kind == 'none': return base
    im = Image.new('RGBA', (40, 40))
    solid = {(x, y) for y in range(40) for x in range(40) if base.getpixel((x, y))[3] > 0}
    if kind == 'shadow':  # a soft dark patch behind, dithered at the edge
        cx = sum(x for x, y in solid) / len(solid); cy = sum(y for x, y in solid) / len(solid)
        for y in range(40):
            for x in range(40):
                d = math.hypot(x - cx, y - cy)
                if d < 9 or (d < 12 and (x + y) % 2 == 0): im.putpixel((x, y), OUT + (200,))
    else:
        ring = {(x + dx, y + dy) for x, y in solid for dx, dy in [(1,0),(-1,0),(0,1),(0,-1)]} - solid
        for p in ring:
            if 0 <= p[0] < 40 and 0 <= p[1] < 40: im.putpixel(p, OUT + (255,))
        if kind == 'double':
            ring2 = {(x + dx, y + dy) for x, y in ring for dx, dy in [(1,0),(-1,0),(0,1),(0,-1)]} - solid - ring
            for p in ring2:
                if 0 <= p[0] < 40 and 0 <= p[1] < 40 and (p[0] + p[1]) % 2 == 0: im.putpixel(p, OUT + (255,))
    im.alpha_composite(base)
    return im

KINDS = [('none', 'No border', 'As in the last mockup.'),
         ('outline', 'Dark outline', 'One dark pixel all round, embers too, like the HUD numbers.'),
         ('double', 'Outline + dither', 'The dark outline, then a dithered second pixel.'),
         ('shadow', 'Dark patch', 'A soft dark patch behind, no hard edge.')]
arena = Image.open(sys.argv[1]).convert('RGBA')
SPOTS = [('Goblins', (690, 400)), ('Torch wall', (60, 280)), ('Brick pillar', (420, 120)), ('Fire and goblins', (840, 400)), ('Dark floor', (300, 600))]
f1 = font('alagard.ttf', 30); f2 = font('alagard.ttf', 18)
C = 300
o = Image.new('RGB', (300 + len(SPOTS) * (C + 10), 120 + len(KINDS) * (C + 20)), (20, 20, 26))
d = ImageDraw.Draw(o)
d.text((20, 14), "Can the rune get lost? On the Arena's busiest backgrounds", font=f1, fill=(255, 255, 255))
d.text((20, 56), "At game size (a rune about 3 m out), shown 2x. Placeholder gold, look B (shedding).", font=f2, fill=(200, 200, 200))
for i, (name, _) in enumerate(SPOTS): d.text((300 + i * (C + 10), 90), name, font=f2, fill=(200, 200, 200))
for r, (kind, title, desc) in enumerate(KINDS):
    y0 = 120 + r * (C + 20)
    d.text((20, y0 + 10), title, font=f1, fill=(255, 255, 255))
    d.multiline_text((20, y0 + 54), desc.replace(', ', ',\n').replace('. ', '.\n'), font=f2, fill=(200, 200, 200))
    for i, (name, (x, y)) in enumerate(SPOTS):
        bg = arena.crop((x, y, x + 150, y + 150))
        for k, (px_, (sx, sy), s) in enumerate([(PXS[0], (75, 70), 3), (PXS[2], (30, 30), 2), (PXS[1], (118, 118), 2)]):
            shot = bordered((k * 3) % N, px_, kind).resize((40 * s, 40 * s), 0)
            bg.alpha_composite(shot, (sx - 20 * s, sy - 20 * s))
        o.paste(bg.resize((C, C), 0), (300 + i * (C + 10), y0))
o.save('book_shot_border.png')
print('ok')
