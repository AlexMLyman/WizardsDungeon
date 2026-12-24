# Weapon-slot mockups (2026-12-23). slots_game.png and slots_hud.png are a real Arena frame and the PixelHUD texture
# from the same frame (480x270, slots switched off). Bars: recharge (amulet, storm staff) and heat (book); staff has none.
# Run from this folder: python slots.py
import re
from PIL import Image, ImageDraw, ImageFont
P = '../../Assets/Sprites/'
W, H, S = 480, 270, 3
BLACK = (8, 8, 10, 255)
items = Image.open(P + '32_rogues/items.png').convert('RGBA')
meta = open(P + '32_rogues/items.png.meta', encoding='utf-8').read()
pos = {m.group(1): (int(m.group(2)), items.height - int(m.group(3)) - 32)
       for m in re.finditer(r'name: (items_\d+)\s+rect:\s+serializedVersion: 2\s+x: (\d+)\s+y: (\d+)', meta)}
def item(n):
    x, y = pos[n]; t = items.crop((x, y, x + 32, y + 32)); return t.crop(t.getbbox())
staff = Image.open(P + 'weapons/staff.png').convert('RGBA'); staff = staff.crop(staff.getbbox())
# name, icon, color, bar (None = no bar), state
def weapons(held):
    return [('Staff', staff, (220, 50, 52), None, ''),
            ('Amulet', item('items_96'), (176, 84, 148), 0.35, 'recharge'),
            ('Book', item('items_129'), (226, 178, 72), 0.7, 'heat'),
            ('Storm', item('items_64'), (226, 92, 255), 1.0, 'locked')][:4], held

def dark(c, f): return tuple(int(v * f) for v in c[:3]) + (255,)
def light(c): return tuple(min(255, int(v + (255 - v) * 0.5)) for v in c[:3]) + (255,)

def bar(d, x, y, w, h, frac, col, locked):
    d.rectangle((x - 1, y - 1, x + w, y + h), fill=BLACK)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=dark(col, 0.3))
    fw = round(w * frac)
    if fw:
        c = (255, 245, 235, 255) if locked else col + (255,)
        d.rectangle((x, y, x + fw - 1, y + h - 1), fill=c)
        d.line((x, y, x + fw - 1, y), fill=(255, 255, 255, 255) if locked else light(col))

def slot(hud, d, x, y, cell, w, held):
    name, icon, col, frac, state = w
    d.rectangle((x, y, x + cell - 1, y + cell - 1), fill=BLACK)
    fr = col + (255,) if held else (70, 66, 58, 255)
    d.rectangle((x, y, x + cell - 1, y + cell - 1), outline=fr)
    if held: d.rectangle((x + 1, y + 1, x + cell - 2, y + cell - 2), outline=dark(col, 0.5))
    ic = icon.copy()
    a = 1.0 if held else 0.75
    if state == 'locked': a = 0.3
    ic.putalpha(ic.getchannel('A').point(lambda v: int(v * a)))
    hud.alpha_composite(ic, (x + (cell - ic.width) // 2, y + (cell - ic.height) // 2))
    if frac is not None: bar(d, x + 2, y + cell + 2, cell - 4, 3, frac, col, state == 'locked')

def crosshair(d, cx, cy):
    for dx, dy in ((0, 0), (-2, 0), (2, 0), (0, -2), (0, 2)): d.rectangle((cx + dx, cy + dy, cx + dx, cy + dy), fill=(255, 255, 255, 255))

def coins(hud):
    f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 16)
    layer = Image.new('L', hud.size, 0); ImageDraw.Draw(layer).text((22, 4), '37', font=f, fill=255)
    m = layer.point(lambda v: 255 if v > 110 else 0)
    ring = Image.new('L', hud.size, 0)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1): ring.paste(255, (0, 0), m.transform(hud.size, Image.AFFINE, (1, 0, -dx, 0, 1, -dy)))
    hud.paste(BLACK, (0, 0), ring); hud.paste((255, 226, 120, 255), (0, 0), m)

def frame(kind):
    hud = Image.open('slots_hud.png').convert('RGBA'); coins(hud); d = ImageDraw.Draw(hud)
    ws, held = weapons(2)
    cx, cy = W // 2, H // 2
    crosshair(d, cx, cy)
    if kind == 1:
        # The held weapon's bar under the crosshair, the slots in a column on the right edge.
        name, icon, col, frac, state = ws[held]
        if frac is not None: bar(d, cx - 14, cy + 16, 29, 3, frac, col, state == 'locked')
        cell = 26
        y0 = (H - (len(ws) * (cell + 7))) // 2 - 10
        for i, w in enumerate(ws): slot(hud, d, W - 6 - cell, y0 + i * (cell + 7), cell, w, i == held)
    else:
        # A row of slots in the bottom left, sitting on the health bar.
        cell = 28
        y = H - 6 - 9 - 5 - 8 - cell - 5
        for i, w in enumerate(ws): slot(hud, d, 6 + i * (cell + 3), y, cell, w, i == held)
    g = Image.open('slots_game.png').convert('RGBA')
    g.alpha_composite(hud.resize((W * S, H * S), Image.NEAREST))
    return g

def zoom(img, box, f):
    c = img.crop(box); return c.resize((c.width * f, c.height * f), Image.NEAREST)

a, b = frame(1), frame(2)
out = Image.new('RGB', (1440, 810 * 2 + 70 + 300), (24, 22, 26))
d = ImageDraw.Draw(out); f = ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 32)
d.text((16, 6), '1. Bar under the crosshair, slots up the right edge', font=f, fill=(240, 230, 210))
out.paste(a, (0, 40))
d.text((16, 856), '2. Row of slots above health, bottom left', font=f, fill=(240, 230, 210))
out.paste(b, (0, 890))
# Close-ups of the two placements, two times bigger again.
out.paste(zoom(a, (600, 340, 840, 500), 2), (10, 1712))
out.paste(zoom(a, (1290, 200, 1440, 600), 1).resize((112, 300), Image.NEAREST), (510, 1708))
out.paste(zoom(b, (0, 560, 420, 810), 1).resize((360, 214), Image.NEAREST), (640, 1720))
d.text((1020, 1730), 'staff: no bar\namulet: recharging\nbook (held): hot\nstorm: locked, dark,\n  bar white', font=ImageFont.truetype('../../Assets/kenney/Fonts/alagard.ttf', 26), fill=(240, 230, 210))
out.save('slots.png')
