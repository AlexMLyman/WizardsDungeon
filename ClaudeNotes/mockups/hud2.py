# HUD mockup, round 2 (2026-12-23): corners, chunky pixel grid (1 HUD pixel = 3 screen pixels at 1080p),
# continuous bars, Alagard text, coin counter, pickup message. A: each corner on a black plate. B: floating, outlined.
# Run from this folder: python hud2.py
import re
from PIL import Image, ImageDraw, ImageFont
P = '../../Assets/Sprites/'
F = '../../Assets/kenney/Fonts/alagard.ttf'
S = 3                    # screen pixels per HUD pixel
W, H = 640, 360          # the HUD grid

items = Image.open(P + '32_rogues/items.png').convert('RGBA')
meta = open(P + '32_rogues/items.png.meta', encoding='utf-8').read()
pos = {m.group(1): (int(m.group(2)), items.height - int(m.group(3)) - 32)
       for m in re.finditer(r'name: (items_\d+)\s+rect:\s+serializedVersion: 2\s+x: (\d+)\s+y: (\d+)', meta)}
def item(n):
    x, y = pos[n]; t = items.crop((x, y, x + 32, y + 32)); return t.crop(t.getbbox())
def png(path):
    t = Image.open(P + path).convert('RGBA'); return t.crop(t.getbbox())

RED, RED_D, RED_L = (204, 36, 44), (70, 12, 18), (255, 120, 110)
BLU, BLU_D, BLU_L = (56, 110, 226), (16, 26, 70), (150, 190, 255)
STL, STL_D, STL_L = (150, 168, 190), (40, 46, 56), (220, 230, 240)
FRAME, BLACK = (120, 112, 98), (8, 8, 10)
def cell(c, r):   # by place on the sheet, as hud.py did
    t = items.crop((c * 32, r * 32, c * 32 + 32, r * 32 + 32)); return t.crop(t.getbbox())
AMULET, BOOK = cell(1, 16), cell(5, 21)

def font(size): return ImageFont.truetype(F, size)

def text(hud, xy, s, size, color, outline=True, anchor='la'):
    # Pixel-crisp: drawn on the HUD grid with no smoothing, then a 1-pixel black outline.
    layer = Image.new('L', hud.size, 0)
    ImageDraw.Draw(layer).text(xy, s, font=font(size), fill=255, anchor=anchor)
    mask = layer.point(lambda v: 255 if v > 110 else 0)
    if outline:
        ring = Image.new('L', hud.size, 0)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                ring.paste(255, (0, 0), mask.transform(hud.size, Image.AFFINE, (1, 0, -dx, 0, 1, -dy)))
        hud.paste(BLACK + (255,), (0, 0), ring)
    hud.paste(color + (255,), (0, 0), mask)
    return mask.getbbox()

def bar(d, x, y, w, h, frac, col, dark, light, lost=0.0, shimmer=False):
    # Dark trough, solid fill with a lit top row and a dark bottom row, a pale chunk for what was just lost.
    d.rectangle((x - 1, y - 1, x + w, y + h), fill=BLACK)
    d.rectangle((x, y, x + w - 1, y + h - 1), fill=dark)
    fw = round(w * frac)
    if lost > 0: d.rectangle((x + fw, y, x + fw + round(w * lost) - 1, y + h - 1), fill=(255, 236, 220))
    if fw > 0:
        d.rectangle((x, y, x + fw - 1, y + h - 1), fill=col)
        d.line((x, y, x + fw - 1, y), fill=light)
        d.line((x, y + h - 1, x + fw - 1, y + h - 1), fill=tuple(int(c * 0.6) for c in col))
        d.line((x + fw - 1, y, x + fw - 1, y + h - 1), fill=light)
    if shimmer:   # full: a bright diagonal glint sweeping along it, and sparkles off the end
        for k in range(h):
            for g in (0, 1, 2):
                d.point((x + 30 + g - k, y + k), fill=(235, 245, 255))
        for sx, sy in ((x + w + 2, y - 3), (x + w + 4, y + 2), (x + w - 6, y - 4)):
            d.point((sx, sy), fill=(235, 245, 255))

def plate(d, box, on):
    if not on: return
    x0, y0, x1, y1 = box
    d.rectangle(box, fill=BLACK); d.rectangle(box, outline=FRAME)
    d.line((x0 + 1, y1 - 1, x1 - 1, y1 - 1), fill=(48, 44, 38))   # a shade along the bottom edge

def outline_icon(hud, icon, xy, on):
    if on:   # 1 HUD pixel of black around the sprite, so it reads against the bricks
        a = icon.getchannel('A').point(lambda v: 255 if v else 0)
        ring = Image.new('L', (icon.width + 2, icon.height + 2), 0)
        for dx in (0, 1, 2):
            for dy in (0, 1, 2): ring.paste(255, (dx, dy), a)
        hud.paste(BLACK + (255,), (xy[0] - 1, xy[1] - 1), ring)
    hud.alpha_composite(icon, xy)

def build(plates):
    hud = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(hud)
    floating = not plates

    # Bottom left: armor over health.
    plate(d, (4, H - 52, 150, H - 4), plates)
    coat, life = item('items_77'), png('potions/health_potion.png')
    outline_icon(hud, coat, (9, H - 49), floating)
    bar(d, 40, H - 39, 104, 6, 0.4, STL, STL_D, STL_L)
    outline_icon(hud, life, (16, H - 23 - 0), floating)
    bar(d, 40, H - 17, 104, 9, 0.62, RED, RED_D, RED_L, lost=0.12)

    # Bottom right: the potion queue (next one first and bigger), then mana, full and ready.
    plate(d, (W - 150, H - 52, W - 4, H - 4), plates)
    text(hud, (W - 30, H - 47), 'G', 16, (150, 140, 120), anchor='la') if False else None
    q = [png('potions/fire_potion.png'), png('potions/poison_potion.png'), png('potions/poison_potion.png'), png('potions/ice_potion.png')]
    x = W - 144
    for i, b in enumerate(q):
        outline_icon(hud, b, (x, H - 49), floating)
        if i == 0: d.rectangle((x - 1, H - 30, x + b.width, H - 29), fill=(255, 210, 90))   # the one G throws next
        x += b.width + (8 if i == 0 else 3)
    mana = png('potions/mana_potion.png')
    outline_icon(hud, mana, (W - 25, H - 23), floating)
    bar(d, W - 144, H - 17, 112, 9, 1.0, BLU, BLU_D, BLU_L, shimmer=True)

    # Bottom middle: the four weapons, the one in hand framed in its color.
    ws = [(png('weapons/staff.png'), (220, 50, 52)), (AMULET, (176, 84, 148)), (BOOK, (226, 178, 72)), (item('items_64'), (226, 92, 255))]
    n, cell, gap = len(ws), 30, 3
    x0 = (W - (n * cell + (n - 1) * gap)) // 2
    for i, (ic, col) in enumerate(ws):
        x = x0 + i * (cell + gap); y = H - cell - 6
        held = i == 3
        d.rectangle((x, y, x + cell - 1, y + cell - 1), fill=BLACK, outline=col if held else (70, 66, 58))
        if held: d.rectangle((x + 1, y + 1, x + cell - 2, y + cell - 2), outline=tuple(int(c * 0.5) for c in col))
        t = ic.copy()
        if t.width > cell - 4 or t.height > cell - 4: t = t.resize((t.width * 3 // 4, t.height * 3 // 4), Image.NEAREST)
        if not held:
            r, g, b, a = t.split(); t = Image.merge('RGBA', (r.point(lambda v: v // 2), g.point(lambda v: v // 2), b.point(lambda v: v // 2), a))
        hud.alpha_composite(t, (x + (cell - t.width) // 2, y + (cell - t.height) // 2))
        d.line((x + 3, y + cell + 2, x + cell - 4, y + cell + 2), fill=col if held else (0, 0, 0, 0))

    # Top left: coins, the one number left on screen, and keys.
    plate(d, (4, 4, 92, 26), plates)
    coin = item('items_141')
    outline_icon(hud, coin, (8, 8), floating)
    text(hud, (24, 6), '125', 16, (255, 226, 120))
    key = item('items_132')
    outline_icon(hud, key, (62, 9), floating)

    # Top middle: a pickup message, sliding down from the top.
    text(hud, (W // 2, 12), 'Your boots! You can dash now', 16, (255, 240, 210), anchor='ma')

    # Crosshair in the bricks' color.
    for a in ((-1, -5, 0, -3), (-1, 2, 0, 4), (-5, -1, -3, 0), (2, -1, 4, 0)):
        d.rectangle((W // 2 + a[0], H // 2 + a[1], W // 2 + a[2], H // 2 + a[3]), fill=(206, 199, 181))
    return hud

if __name__ == '__main__':
    bg = Image.open('background.png').convert('RGBA').resize((1920, 1080), Image.NEAREST)
    # Paint out the old HUD baked into the screenshot: the coin over the wall (patched from the bricks
    # one course below) and the health and mana numbers on the floor.
    patch = bg.crop((100, 30 + 132, 200, 130 + 132)); bg.paste(patch, (100, 30))
    ImageDraw.Draw(bg).rectangle((80, 960, 215, 1040), fill=(0, 0, 0, 255))
    ImageDraw.Draw(bg).rectangle((1730, 955, 1800, 1035), fill=(0, 0, 0, 255))
    title = font(32)
    out = Image.new('RGBA', (1920, 2 * 1080 + 140), (22, 22, 26, 255)); d = ImageDraw.Draw(out)
    for k, (plates, label) in enumerate(((True, 'A. Corners on black plates'), (False, 'B. Floating, with black outlines'))):
        shot = bg.copy(); shot.alpha_composite(build(plates).resize((1920, 1080), Image.NEAREST))
        y = k * (1080 + 70)
        d.text((24, y + 14), label, font=title, fill=(255, 255, 255))
        out.alpha_composite(shot, (0, y + 70))
    out.convert('RGB').save('hud_looks2.png')
