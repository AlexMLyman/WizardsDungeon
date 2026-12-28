# Draws the book's rune shots (2026-12-27): Assets/Sprites/weapons/book_runes.png, 24 runes (rows, in RUNES
# order) x 3 crackle frames (columns), 20x20 each; and book_ember.png, a 3x3 ember with a dark ring.
# Gold for now (Alex). Look B: body, warm top-left edge, shadow down-right, a glint, a one-pixel dark outline
# (runes only, Alex). Run from this folder.
# The outline was taken off the same day (Alex): nothing else in the game is outlined, so it looked out of place.
OUTLINE = False
exec(open('runes.py').read().split("BOOK = ")[0])
exec("def line" + open('runes.py').read().split("def line")[1].split("\ndef ")[0])
exec("def rune_pixels" + open('runes.py').read().split("def rune_pixels")[1].split("\ndef ")[0])

BODY, EDGE, SHADOW, GLINT, OUT = (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240), (14, 10, 6)
C, OFF = 20, 1   # cell size; the rune's 16x16 starts 1 pixel in, so the outline fits round the shadow too
random.seed(7)

sheet = Image.new('RGBA', (C * 3, C * len(RUNES)))
for r, (name, code, strokes) in enumerate(RUNES):
    px = rune_pixels(strokes)
    shadow = {(x + 1, y + 1) for x, y in px} - px
    solid = px | shadow
    outline = {(x + dx, y + dy) for x, y in solid for dx in (-1, 0, 1) for dy in (-1, 0, 1) if abs(dx) + abs(dy) == 1} - solid
    glint = min(px, key=lambda p: p[0] + p[1])
    order = sorted(px)
    for f in range(3):
        cell = {}
        if OUTLINE:
            for p in outline: cell[p] = OUT
        for p in shadow: cell[p] = SHADOW
        for x, y in px: cell[(x, y)] = EDGE if (x - 1, y) not in px and (x, y - 1) not in px else BODY
        cell[glint] = GLINT
        if f > 0:  # crackle: a couple of stroke pixels flash white
            for p in random.sample(order, 2): cell[p] = GLINT
        for (x, y), c in cell.items():
            sheet.putpixel((f * C + OFF + x, r * C + OFF + y), c + (255,))
sheet.save('../../Assets/Sprites/weapons/book_runes.png')

ember = Image.new('RGBA', (1, 1), (255, 255, 255, 255))   # one white pixel (no ring, with the outline gone): the particle tints it gold, amber, dark
ember.save('../../Assets/Sprites/weapons/book_ember.png')
sheet.resize((sheet.width * 4, sheet.height * 4), 0).save('book_runes_preview.png')
print([n for n, _, _ in RUNES])
