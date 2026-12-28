# Second pass: A and C keep an empty slot where a rune is spent, like B.
# The book's charge shown as runes orbiting it (2026-12-27). Three layouts, animated: hold fire until
# empty, then the runes come back one by one. Run from this folder: python book_charge_runes.py <arena frame>
import sys, math
from PIL import Image, ImageDraw, ImageFont
P = 6                       # screen pixels per book pixel at this mockup's size
GOLD, EDGE, DARK, GLINT = (250, 222, 110), (214, 150, 40), (120, 70, 16), (255, 255, 240)
# 3x5 mini runes, drawn at the book's own pixel size
GLYPHS = ['#.#|###|#..|#..|#..', '#..|##.|#.#|#..|#..', '#..|##.|#.#|##.|#..', '.#.|###|.#.|.#.|.#.',
          '##.|#.#|##.|#.#|#.#', '#.#|.#.|#.#|.#.|#.#', '###|#..|###|..#|###', '#.#|##.|#..|##.|#.#']
N = len(GLYPHS)
def token(g, faint=False):
    # a 9x9 coin: dark disc, gold ring, the rune in the middle
    im = Image.new('RGBA', (9, 9))
    for y in range(9):
        for x in range(9):
            r = math.hypot(x - 4, y - 4)
            if r <= 4.3: im.putpixel((x, y), (40, 22, 6, 230) if r < 3.4 else (EDGE if not faint else (110, 80, 30, 200)))
    if not faint:
        for y, row in enumerate(g.split('|')):
            for x, c in enumerate(row):
                if c == '#': im.putpixel((3 + x, 2 + y), GOLD)
        im.putpixel((2, 1), GLINT)
    return im.resize((9 * P, 9 * P), Image.NEAREST)
TOK = [token(g) for g in GLYPHS]; EMPTY = token(GLYPHS[0], True)
book = Image.open('../../Assets/Sprites/32_rogues/items.png').convert('RGBA').crop((160, 672, 192, 704)).resize((32 * P, 32 * P), Image.NEAREST)
bg0 = Image.open(sys.argv[1]).convert('RGBA').crop((0, 250, 580, 810))   # the room behind the book
W, H = bg0.size
BX, BY = W // 2 - 16 * P, H - 31 * P

def charge_at(t):
    # 0-2.4 s firing (drains 8 -> 0), 2.4-2.9 locked, then one back every 0.3 s
    if t < 2.4: return N - t / 2.4 * N
    if t < 2.9: return 0
    return min(N, (t - 2.9) / 0.3)

def frame(look, t):
    im = bg0.copy()
    c = charge_at(t); full = int(math.ceil(c - 1e-6))
    spin = t * 0.9
    cx, cy = W // 2, BY + 13 * P
    back, front = [], []
    if look == 'A':      # tilted ring round the book, far side behind it
        for i in range(N):
            a = spin + i / N * 2 * math.pi
            x, y = cx + math.cos(a) * 26 * P, cy + math.sin(a) * 9 * P - 4 * P
            (front if math.sin(a) > 0 else back).append((x, y, TOK[i] if i < full else EMPTY))
    elif look == 'B':    # fixed crown of slots above the book; spent ones stay as faint rings
        for i in range(N):
            a = math.pi + (i + 0.5) / N * math.pi
            x, y = cx + math.cos(a) * 25 * P, cy - 6 * P + math.sin(a) * 18 * P + math.sin(t * 3 + i) * P * 0.6
            front.append((x, y, TOK[i] if i < full else EMPTY))
    else:                # flat halo behind the book, like a saint's halo, slowly turning
        for i in range(N):
            a = -spin * 0.6 + i / N * 2 * math.pi - math.pi / 2
            back.append((cx + math.cos(a) * 21 * P, cy - 3 * P + math.sin(a) * 21 * P, TOK[i] if i < full else EMPTY))
    for x, y, tk in back:
        if look == 'A': tk = Image.blend(Image.new('RGBA', tk.size), tk, 0.55)
        im.alpha_composite(tk, (int(x - tk.width / 2), int(y - tk.height / 2)))
    im.alpha_composite(book, (BX, BY))
    for x, y, tk in front: im.alpha_composite(tk, (int(x - tk.width / 2), int(y - tk.height / 2)))
    d = ImageDraw.Draw(im)
    state = 'firing' if t < 2.4 else ('empty: locked' if t < 2.9 else ('recharging' if c < N else 'full'))
    d.text((12, 10), f'{look}  {state}', fill=(255, 255, 255), font=ImageFont.truetype('arial.ttf', 22))
    return im

frames = []
for k in range(int(5.8 * 15)):
    t = k / 15
    row = Image.new('RGBA', (W * 2 + 10, H), (20, 20, 26, 255))
    for j, L in enumerate('AC'): row.paste(frame(L, t), (j * (W + 10), 0))
    frames.append(row.resize((row.width // 2, row.height // 2), Image.NEAREST).convert('RGB'))
frames[0].save('book_charge_runes_slots.gif', save_all=True, append_images=frames[1:], duration=66, loop=0)
sheet = Image.new('RGB', (frames[0].width, frames[0].height * 2 + 6), (20, 20, 26))
sheet.paste(frames[0], (0, 0)); sheet.paste(frames[25], (0, frames[0].height + 6)); sheet.save('book_charge_runes_slots.png')
print('ok', W, H)
