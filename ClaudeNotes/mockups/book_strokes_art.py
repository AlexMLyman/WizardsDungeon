# The book's rune hit, look "Shatter" (2026-12-27): Assets/Sprites/weapons/book_rune_strokes.png.
# One row per rune (RUNES order), 7 cells of 20x20: up to 6 pieces (each straight part of a stroke; a rune
# that would still be one piece is cut in half) (each where it sits in the rune,
# so placed together they rebuild it), then the whole rune in white for the hit's flash. Gold, no outline.
# Also book_rune_strokes.json: each piece's cell and its centre, so Unity can pivot each piece there.
# Run from this folder.
import json
exec(open('runes.py').read().split("BOOK = ")[0])
exec("def line" + open('runes.py').read().split("def line")[1].split("\ndef ")[0])
exec("def rune_pixels" + open('runes.py').read().split("def rune_pixels")[1].split("\ndef ")[0])
BODY, EDGE, SHADOW, GLINT = (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240)
C, OFF, COLS = 20, 1, 7

def strokes_px(strokes):
    whole = rune_pixels(strokes, center=False); cen = rune_pixels(strokes)
    dx = min(x for x, y in cen) - min(x for x, y in whole); dy = min(y for x, y in cen) - min(y for x, y in whole)
    out = []
    for s in strokes:
        for a, b in zip(s, s[1:]):
            if max(abs(a[0] - b[0]), abs(a[1] - b[1])) < 2 and out: continue   # a tiny joint: left to its neighbours
            px = set(); line(px, a, b, 2)
            out.append({(x + dx, y + dy) for x, y in px})
    if len(out) == 1:  # one straight stroke (Isa): cut across its middle
        px = sorted(out[0], key=lambda p: (p[1], p[0])); h = len(px) // 2
        out = [set(px[:h]), set(px[h:])]
    return out

sheet = Image.new('RGBA', (C * COLS, C * len(RUNES)))
pieces = []
H = C * len(RUNES)
for r, (name, code, strokes) in enumerate(RUNES):
    whole = rune_pixels(strokes)
    parts = strokes_px(strokes)
    assert len(parts) <= COLS - 1, (name, len(parts))
    # Strokes that share pixels: give each shared pixel to the first, so the pieces don't double up.
    taken = set()
    for k, px in enumerate(parts):
        px = px - taken; taken |= px
        if not px: continue
        ox, oy = k * C + OFF, r * C + OFF
        for x, y in px:
            if (x + 1, y + 1) not in px: sheet.putpixel((ox + x + 1, oy + y + 1), SHADOW + (255,))
        for x, y in px:
            sheet.putpixel((ox + x, oy + y), (EDGE if (x - 1, y) not in px and (x, y - 1) not in px else BODY) + (255,))
        cx = sum(x for x, y in px) / len(px) + OFF + 0.5; cy = sum(y for x, y in px) / len(px) + OFF + 0.5
        # Unity's rects count from the bottom left.
        pieces.append({'name': 'stroke_%02d_%d' % (r, k), 'x': k * C, 'y': H - (r + 1) * C, 'w': C, 'h': C,
                       'px': cx / C, 'py': 1 - cy / C})
    ox, oy = (COLS - 1) * C + OFF, r * C + OFF
    for x, y in whole: sheet.putpixel((ox + x, oy + y), GLINT + (255,))
    pieces.append({'name': 'flash_%02d' % r, 'x': (COLS - 1) * C, 'y': H - (r + 1) * C, 'w': C, 'h': C, 'px': 0.5, 'py': 0.5})
sheet.save('../../Assets/Sprites/weapons/book_rune_strokes.png')
json.dump(pieces, open('book_rune_strokes.json', 'w'), indent=0)
sheet.resize((sheet.width * 4, sheet.height * 4), 0).save('book_strokes_preview.png')
print(len(pieces))
