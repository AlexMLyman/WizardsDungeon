# Rune sheet for the book's shots. Run from this folder:
#   python runes.py <path to Junicode .ttf> <output.png>
# Each rune is drawn as straight strokes on the 16x16 grid with a 2x2 pen, the same
# weight as Kenney's letters. Coordinates are the pen's top-left pixel (0..14).
import sys
exec(open('mock.py').read())

RUNES = [  # name, unicode, strokes (each a list of points joined in order)
    # A point is the LEFT pixel of a 2-pixel-wide run (for steep lines) or the TOP pixel of a
    # 2-pixel-tall run (for flat lines), so a centered stem is x=7 and x mirrors as 14-x.
    ('Fehu', 0x16A0, [[(4,2),(4,13)], [(6,5),(9,2)], [(6,9),(11,4)]]),
    ('Uruz', 0x16A2, [[(3,13),(3,2)], [(4,2),(11,9),(11,13)]]),
    ('Thurisaz', 0x16A6, [[(4,2),(4,13)], [(6,4),(9,7),(9,8),(6,11)]]),
    ('Ansuz', 0x16A8, [[(4,2),(4,13)], [(6,3),(9,6)], [(6,7),(9,10)]]),
    ('Raido', 0x16B1, [[(3,13),(3,2)], [(5,2),(8,5),(5,8)], [(5,8),(10,13)]]),
    ('Kenaz', 0x16B2, [[(11,2),(6,7),(6,8),(11,13)]]),
    ('Gebo', 0x16B7, [[(2,2),(12,13)], [(12,2),(2,13)]]),
    ('Wunjo', 0x16B9, [[(4,13),(4,2)], [(6,2),(9,5),(6,8)]]),
    ('Hagalaz', 0x16BA, [[(2,2),(2,13)], [(12,2),(12,13)], [(4,4),(10,10)]]),
    ('Naudiz', 0x16BE, [[(7,2),(7,13)], [(3,5),(11,9)]]),
    ('Isa', 0x16C1, [[(7,2),(7,13)]]),
    ('Jera', 0x16C3, [[(6,2),(3,5),(6,8)], [(8,7),(11,10),(8,13)]]),
    ('Eihwaz', 0x16C7, [[(7,2),(7,13)], [(9,2),(11,4)], [(5,13),(3,11)]]),
    ('Perthro', 0x16C8, [[(3,2),(3,13)], [(5,2),(7,4),(9,2)], [(5,13),(7,11),(9,13)]]),
    ('Algiz', 0x16C9, [[(7,2),(7,13)], [(7,6),(3,2)], [(7,6),(11,2)]]),
    ('Sowilo', 0x16CA, [[(10,2),(5,7)], [(5,7),(10,7)], [(10,8),(5,13)]]),
    ('Tiwaz', 0x16CF, [[(7,2),(7,13)], [(7,2),(3,6)], [(7,2),(11,6)]]),
    ('Berkano', 0x16D2, [[(3,2),(3,13)], [(5,2),(8,5),(6,7)], [(5,8),(8,11),(6,13)]]),
    ('Ehwaz', 0x16D6, [[(2,2),(2,13)], [(12,2),(12,13)], [(2,2),(7,7)], [(12,2),(7,7)]]),
    ('Mannaz', 0x16D7, [[(3,2),(3,13)], [(11,2),(11,13)], [(3,2),(11,10)], [(11,2),(3,10)]]),
    ('Laguz', 0x16DA, [[(4,2),(4,13)], [(6,2),(10,6)]]),
    ('Ingwaz', 0x16DC, [[(7,3),(3,7),(7,11)], [(7,3),(11,7),(7,11)]]),
    ('Dagaz', 0x16DE, [[(2,2),(2,13)], [(12,2),(12,13)], [(2,2),(12,13)], [(12,2),(2,13)]]),
    ('Othala', 0x16DF, [[(7,2),(3,6),(10,13)], [(7,2),(11,6),(4,13)]]),
]
# Suggested for the book: don't read as Latin letters, read as magic, distinct from each other at a glance.
PICK = ['Thurisaz','Kenaz','Algiz','Sowilo','Tiwaz','Ingwaz','Dagaz','Othala']

BOOK = (253,247,74)   # YellowTracer's sprite color

def line(px, a, b, pen):
    # Kenney-style stroke: steep lines get 2 pixels per row, flat lines 2 pixels per column.
    (x0,y0),(x1,y1) = a,b
    steep = abs(y1-y0) >= abs(x1-x0)
    n = max(abs(x1-x0), abs(y1-y0), 1)
    for i in range(n+1):
        x = round(x0 + (x1-x0)*i/n); y = round(y0 + (y1-y0)*i/n)
        for k in range(pen):
            p = (x+k, y) if steep else (x, y+k)
            if 0 <= p[0] < 16 and 0 <= p[1] < 16: px.add(p)

def rune_pixels(strokes, pen=2, center=True):
    px = set()
    for s in strokes:
        for a,b in zip(s, s[1:]): line(px, a, b, pen)
    if center:  # move the pixels' center of mass to the tile's center (7.5, 7.5), whole pixels only
        mx = sum(p[0] for p in px)/len(px); my = sum(p[1] for p in px)/len(px)
        dx = math.floor(7.5-mx+0.5); dy = math.floor(7.5-my+0.5)
        px = {(x+dx, y+dy) for x,y in px}
        assert all(0 <= x < 16 and 0 <= y < 16 for x,y in px)
    return px

def rune(strokes, col=BOOK, pen=2, center=True):
    px = rune_pixels(strokes, pen, center)
    im = Image.new('RGBA', (16,16))
    for p in px: im.putpixel(p, col+(255,))
    return im

def halo(im,x,y,r,c,a=90):
    h=Image.new('RGBA',im.size);q=ImageDraw.Draw(h)
    for i,k in enumerate((1,.72,.45)):q.ellipse((x-r*k,y-r*k,x+r*k,y+r*k),fill=c+(int(a*(i+1)/3),))
    im.alpha_composite(h)

def stamp(im,t,x,y,s):
    q=up(t,s);im.alpha_composite(q,(int(x-q.width/2),int(y-q.height/2)))

if __name__ == '__main__':
    jfont, out = sys.argv[1], sys.argv[2]
    jf = ImageFont.truetype(jfont, 44)
    f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20); f3 = font('alagard.ttf', 24)
    COLS, CW, CH = 8, 176, 236
    top = 120
    W = COLS*CW + 40
    sheetH = top + 3*CH
    o = Image.new('RGBA', (W, sheetH + 430), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,14), 'Runes for the book: the 24 Elder Futhark, drawn on the 16x16 grid', font=f1, fill=(255,255,255))
    d.text((20,60), 'Small grey glyph: Junicode, for reference.  Big: the 16x16 tile at 6x, in the book\'s yellow.  Gold frame: suggested set.',
           font=f2, fill=(190,190,190))
    for i,(name,cp,st) in enumerate(RUNES):
        cx = 20 + (i%COLS)*CW; cy = top + (i//COLS)*CH
        picked = name in PICK
        d.rectangle((cx, cy, cx+CW-12, cy+CH-14), fill=(0,0,0,255), outline=(230,190,60) if picked else (60,60,66), width=3 if picked else 1)
        d.text((cx+12, cy+8), name, font=f2, fill=(255,255,255) if picked else (170,170,170))
        d.text((cx+CW-60, cy-2), chr(cp), font=jf, fill=(140,140,140))
        cell = Image.new('RGBA', (CW-12, CH-60))
        halo(cell, cell.width//2, cell.height//2, 70, BOOK, 60)
        stamp(cell, rune(st), cell.width//2, cell.height//2, 6)
        o.alpha_composite(cell, (cx, cy+46))

    # In the game: on a real screenshot, at the sizes a shot appears.
    y0 = sheetH + 10
    d.text((20, y0), 'In flight, mocked on a screenshot (it holds the staff: picture the book)', font=f1, fill=(255,255,255))
    bg = Image.open('background.png').convert('RGBA')
    jx, jy = 798, 283; cx, cy = 480, 290           # the book's muzzle and the crosshair, as in family.py
    random.seed(3)
    seqs = [('Today: tile 135', [None]*4), ('Runes, one per shot', PICK[:4]), ('Runes, close up', PICK[4:8])]
    for k,(lab, seq) in enumerate(seqs):
        s = bg.copy()
        coin = tint(Image.open(P+'1-bit/colored-transparent_packed_Extracted/colored-transparent_packed_135.png').convert('RGBA'), BOOK)
        scale = 1.0 if k < 2 else 1.7
        for j,nm in enumerate(seq):
            t = coin if nm is None else rune(dict((n,st) for n,_,st in RUNES)[nm])
            f = (j+1)/5
            px = jx + (cx-jx)*f; py = jy + (cy-jy)*f
            sz = (4.0 - 2.6*f)*scale
            halo(s, px, py, 13*sz, BOOK, 70); stamp(s, t, px, py, sz)
        s = s.crop((330,60,960,480)).resize((484, int(420*484/630)), 0)
        o.alpha_composite(s, (12+k*496, y0+56)); d.text((20+k*496, y0+56+s.height+6), lab, font=f3, fill=(220,220,220))
    o.save(out)
    print('saved', out, o.size)
