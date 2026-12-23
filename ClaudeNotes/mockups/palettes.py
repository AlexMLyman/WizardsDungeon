# Color map: the effect palettes already in the game, and proposed 3-color sets for the weapons
# and potions. Run from this folder:  python palettes.py <output.png>
import os, sys
sys.path.insert(0, os.getcwd())
import runes
from runes import Image, ImageDraw, up, font, halo, P, it, K, tint
import random

def T(n): return Image.open(P + '1-bit/colored-transparent_packed_Extracted/colored-transparent_packed_%d.png' % n).convert('RGBA')
burst = Image.open(P + '1-bit/burst_sheet.png').convert('RGBA')
B = lambda i: burst.crop((i*16, 0, i*16+16, 16))

TAKEN = [  # group, name, colors (light to dark)
    ('Status: protected', 'Hurt', [(255,52,52),(214,36,44),(128,14,30)]),
    ('Status: protected', 'Burn (lava)', [(255,176,60),(230,84,24)]),
    ('Status: protected', 'Poison', [(172,236,144),(88,190,52),(20,88,38)]),
    ('Status: protected', 'Freeze', [(255,255,255),(220,234,240),(146,170,186),(166,214,250)]),
    ('Enemies', 'Goblins + fireball', [(250,250,130),(255,77,0),(226,130,48),(178,88,30)]),
    ('Enemies', 'Zombies (green)', [(130,163,104),(76,116,63)]),
    ('Enemies', 'Phantom + skull', [(222,249,252),(160,170,255),(112,112,255),(69,63,148)]),
    ('You', 'Push spell', [(170,236,255),(58,140,255),(28,52,170)]),
    ('You', 'Mana (HUD mock)', [(110,170,255),(40,100,230),(20,40,100)]),
    ('You', 'Health (HUD mock)', [(240,60,60),(110,20,30)]),
]

# Proposed: (light, middle, dark). First option is the suggestion.
WEAPONS = [
    ('Staff', 'pistol', lambda: runes.Image.open(P+'weapons/staff.png').convert('RGBA'), B(0), [
        ('Red, from its jewel', [(255,206,190),(236,56,52),(122,18,40)]),
        ('Crimson-pink', [(255,214,226),(226,48,96),(110,16,52)])]),
    ('Amulet', 'shotgun', lambda: it(1,16), T(218), [
        ('Magenta, from its cord', [(255,200,238),(226,64,170),(104,22,86)]),
        ('Blue, as now (crowded)', [(225,245,255),(70,200,255),(24,70,160)])]),
    ('Book', 'machine gun', lambda: it(5,21), None, [
        ('Gold, gilded pages', [(255,248,196),(248,206,58),(160,92,18)]),
        ('Lemon, as now', [(255,255,220),(250,240,80),(140,130,24)])]),
    ('Flame staff', 'rocket', lambda: it(6,10), K(28,11), [
        ('Cyan, from its flame', [(236,255,255),(0,222,240),(0,96,140)]),
        ('Orange (goblin clash)', [(255,250,220),(255,150,40),(170,50,10)])]),
]
POTIONS = [('Fire potion', 'shares Burn', [(255,236,160),(255,176,60),(230,84,24)]),
           ('Ice potion', 'shares Freeze', [(255,255,255),(166,214,250),(146,170,186)]),
           ('Poison potion', 'shares Poison', [(172,236,144),(88,190,52),(20,88,38)])]

def swatches(d, x, y, cols, s=30):
    for i,c in enumerate(cols): d.rectangle((x+i*(s+4), y, x+i*(s+4)+s, y+s), fill=c, outline=(70,70,76))

def shot(tile, pal, w=150, h=110):
    """The shot as the Phantom's skull is built: tile in the light tone, trail specks fading
    middle to dark behind it, glow in the dark tone."""
    L, M, D = pal; c = Image.new('RGBA', (w, h), (0,0,0,255))
    rnd = random.Random(4)
    for k in range(9):
        t = k/8; x = 95 - 10*k - rnd.randint(0,4); y = h//2 + rnd.randint(-6,6)
        col = tuple(int(M[j] + (D[j]-M[j])*t) for j in range(3)); s = 4 if k < 4 else 3
        c.paste(col+(255,), (x, y, x+s, y+s))
    halo(c, 105, h//2, 40, D, 150); halo(c, 105, h//2, 24, M, 70)
    q = up(tint(tile, L), 3); c.alpha_composite(q, (105-q.width//2, h//2-q.height//2))
    return c

def hit(pal, w=150, h=110):
    c = Image.new('RGBA', (w, h), (0,0,0,255))
    for i,col in enumerate(pal):
        q = up(tint(B(i+1), col), 2.5); c.alpha_composite(q, (8+i*46, h//2-q.height//2))
    return c

def bar(d, x, y, pal, fill=0.65, n=14):
    L, M, D = pal
    d.rectangle((x-3, y-3, x+n*9+1, y+19), outline=(200,190,170))
    for i in range(n):
        on = i < n*fill; d.rectangle((x+i*9, y, x+i*9+6, y+16), fill=M if on else D)
        if on: d.rectangle((x+i*9, y, x+i*9+6, y+3), fill=L)

if __name__ == '__main__':
    out = sys.argv[1]
    f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20); f3 = font('alagard.ttf', 24)
    o = Image.new('RGBA', (1600, 1330), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,12), 'Color map: what effects use now, and 3-color sets for the weapons', font=f1, fill=(255,255,255))
    # Left: taken
    d.text((20,66), 'Already in the game', font=f3, fill=(255,255,255))
    y = 104; last = None
    for g,n,cols in TAKEN:
        if g != last: d.text((20,y), g, font=f2, fill=(230,190,60)); y += 28; last = g
        d.text((30,y+4), n, font=f2, fill=(200,200,200)); swatches(d, 220, y, cols); y += 38
    # Right: proposed weapons
    X = 400
    d.text((X,66), 'Proposed: light, middle, dark.  Shot built like the skull: tile light, trail middle to dark, glow dark.', font=f2, fill=(200,200,200))
    hdr = ['', 'Colors', 'Shot', 'Hit', 'Heat bar']
    y = 100
    for wn,role,icon,tile,opts in WEAPONS:
        o.alpha_composite(up(icon(),3), (X, y+10))
        d.text((X, y+108), wn, font=f3, fill=(255,255,255)); d.text((X, y+136), role, font=f2, fill=(160,160,160))
        for k,(lab,pal) in enumerate(opts):
            yy = y + k*120; x = X+150
            d.text((x, yy+2), ('Suggested: ' if k == 0 else 'Or: ') + lab, font=f2, fill=(230,190,60) if k == 0 else (170,170,170))
            swatches(d, x, yy+34, pal, 34)
            t = tile if tile is not None else runes.rune(dict((n,s) for n,_,s in runes.RUNES)['Kenaz'], (255,255,255))
            o.alpha_composite(shot(t, pal), (x+300, yy))
            o.alpha_composite(hit(pal), (x+460, yy))
            bar(d, x+630, yy+40, pal)
        y += 250
    # Potions
    y = 1110
    d.text((20, y), 'Potions use the status colors, so a color means the same thing on you and on them:', font=f3, fill=(255,255,255))
    for i,(n,note,pal) in enumerate(POTIONS):
        x = 20 + i*520
        d.text((x, y+44), n, font=f3, fill=(255,255,255)); d.text((x, y+74), note, font=f2, fill=(160,160,160))
        swatches(d, x+190, y+48, pal, 34)
        o.alpha_composite(hit(pal, 150, 80), (x+330, y+30))
    o.save(out); print('saved', out, o.size)
