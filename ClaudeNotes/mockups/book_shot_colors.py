# The book's rune shot, look B (shedding) with the dark outline, in candidate colors, on the Arena's
# busiest backgrounds (2026-12-27). Run from this folder: python book_shot_colors.py <arena frame>
import sys
exec(open('book_shot_border.py').read().split("KINDS = [")[0])
PALETTES = [  # body, edge, shadow, glint
    ('Gold', 'Classic spellbook gold.', (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240)),
    ('Teal', 'Arcane sea-green blue. Clear of the ice blue?', (120, 246, 224), (30, 176, 176), (12, 84, 96), (240, 255, 255)),
    ('Bone', 'Pale ivory, like old vellum.', (242, 236, 214), (184, 170, 140), (92, 80, 66), (255, 255, 255)),
    ('Magenta', 'Hot pink-violet. Near the storm violet?', (255, 128, 222), (206, 54, 176), (100, 20, 92), (255, 236, 252)),
    ('Jade', 'Cool green. Near the poison green?', (140, 240, 160), (40, 178, 108), (14, 86, 56), (240, 255, 240)),
]
arena = Image.open(sys.argv[1]).convert('RGBA')
SPOTS = [('Goblins', (690, 400)), ('Torch wall', (60, 280)), ('Brick pillar', (420, 120)), ('Fire and goblins', (840, 400)), ('Dark floor', (300, 600))]
f1 = font('alagard.ttf', 30); f2 = font('alagard.ttf', 18)
C = 300
o = Image.new('RGB', (300 + len(SPOTS) * (C + 10), 120 + len(PALETTES) * (C + 20)), (20, 20, 26))
d = ImageDraw.Draw(o)
d.text((20, 14), "The book's shot in candidate colors (look B, dark outline)", font=f1, fill=(255, 255, 255))
d.text((20, 56), "At game size, shown 2x. Same five busy spots as the border mockup.", font=f2, fill=(200, 200, 200))
for i, (name, _) in enumerate(SPOTS): d.text((300 + i * (C + 10), 90), name, font=f2, fill=(200, 200, 200))
for r, (title, desc, body, edge, dark, glint) in enumerate(PALETTES):
    BODY, EDGE, DARK, GLINT = body, edge, dark, glint
    random.seed(4)
    EMBERS = [(random.choice(range(16)), random.random(), random.choice([GLINT, BODY, EDGE])) for _ in range(10)]
    y0 = 120 + r * (C + 20)
    d.text((20, y0 + 10), title, font=f1, fill=body)
    d.multiline_text((20, y0 + 54), desc.replace('. ', '.\n'), font=f2, fill=(200, 200, 200))
    for i, (name, (x, y)) in enumerate(SPOTS):
        bg = arena.crop((x, y, x + 150, y + 150))
        for k, (px_, (sx, sy), s) in enumerate([(PXS[0], (75, 70), 3), (PXS[2], (30, 30), 2), (PXS[1], (118, 118), 2)]):
            shot = bordered((k * 3) % N, px_, 'outline').resize((40 * s, 40 * s), 0)
            bg.alpha_composite(shot, (sx - 20 * s, sy - 20 * s))
        o.paste(bg.resize((C, C), 0), (300 + i * (C + 10), y0))
o.save('book_shot_colors.png')
print('ok')
