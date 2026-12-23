# Ways to make the book's rune shots look more substantial. Run from this folder:
#   python runes_looks.py <output.png>
# Each look is built at true pixel size on a 24x24 canvas (the 16x16 rune in the middle), so a
# ring or disc uses the same pixel size as the rune. The soft halo is GlowHaloShot's, drawn behind.
import os, sys
sys.path.insert(0, os.getcwd())
import runes
from runes import Image, ImageDraw, BOOK, up, font, halo, P, tint

AMBER = (214,128,26)      # second tone: deeper, warmer than the book's yellow
DEEP = (120,62,10)

def canvas(): return Image.new('RGBA', (24,24))
def put(im, px, col):
    for x,y in px: im.putpixel((x,y), col+(255,))
def rpx(name):
    st = dict((n,s) for n,_,s in runes.RUNES)[name]
    return {(x+4, y+4) for x,y in runes.rune_pixels(st)}
def disc(r0, r1):
    return {(x,y) for x in range(24) for y in range(24) if r0 <= ((x-11.5)**2+(y-11.5)**2)**.5 < r1}
def outline(px):
    o = set()
    for x,y in px:
        for dx in (-1,0,1):
            for dy in (-1,0,1):
                q = (x+dx, y+dy)
                if q not in px: o.add(q)
    return o

def look_plain(n):
    im = canvas(); put(im, rpx(n), BOOK); return im, 1.0
def look_halo(n):
    im = canvas(); put(im, rpx(n), BOOK); return im, 1.8          # same tile, much stronger halo
def look_outline(n):
    im = canvas(); p = rpx(n); put(im, outline(p), AMBER); put(im, p, BOOK); return im, 1.0
def look_ring(n):
    im = canvas(); put(im, disc(10, 12), AMBER); put(im, rpx(n), BOOK); return im, 1.0
def look_dither(n):
    im = canvas(); put(im, {(x,y) for x,y in disc(0, 12) if (x+y)%2==0}, AMBER)
    p = rpx(n); put(im, outline(p) & disc(0, 12.5), DEEP); put(im, p, BOOK); return im, 1.0
def look_stone(n):
    im = canvas(); put(im, disc(0, 12), DEEP); put(im, disc(10, 12), AMBER); put(im, rpx(n), BOOK); return im, 1.0

LOOKS = [
    ('A', 'Today\'s halo', 'For comparison, now centered.', look_plain),
    ('B', 'Thicker halo', 'Same tile, a much stronger halo.', look_halo),
    ('C', 'Amber outline', 'A 1-pixel border in a second tone.\nBolder, still just the rune.', look_outline),
    ('D', 'Amber ring', 'A ring around the rune, like a seal.', look_ring),
    ('E', 'Dithered seal', 'A disc of magic dither behind it\n(dither = magic, per the art rules).', look_dither),
    ('F', 'Rune stone', 'A solid dark disc with a ring:\na physical thing, so no dither.', look_stone),
]
SHOW = ['Kenaz', 'Thurisaz', 'Algiz', 'Othala']

if __name__ == '__main__':
    out = sys.argv[1]
    f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20); f3 = font('alagard.ttf', 26)
    RH = 190; top = 70
    bg = Image.open('background.png').convert('RGBA')
    jx, jy = 798, 283; cx, cy = 480, 290
    W = 1560
    o = Image.new('RGBA', (W, top + RH*len(LOOKS) + 10), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,14), 'Making the rune shots more substantial: six looks', font=f1, fill=(255,255,255))
    for r,(key, name, note, fn) in enumerate(LOOKS):
        y = top + r*RH
        d.text((20, y+10), key + '  ' + name, font=f3, fill=(255,255,255))
        d.text((20, y+50), note, font=f2, fill=(180,180,180))
        for k,n in enumerate(SHOW):    # close up, 6x
            im, hs = fn(n)
            cell = Image.new('RGBA', (170,170), (0,0,0,255))
            halo(cell, 85, 85, min(84, 62*hs), BOOK, int(min(200, 60*hs*hs)))
            q = up(im, 6); cell.alpha_composite(q, (85-q.width//2, 85-q.height//2))
            o.alpha_composite(cell, (360 + k*180, y))
        s = bg.copy()                  # in flight, on the screenshot
        for j,n in enumerate(SHOW):
            im, hs = fn(n)
            f = (j+1)/5; px = jx+(cx-jx)*f; py = jy+(cy-jy)*f; sz = (4.0-2.6*f)*0.8
            halo(s, px, py, 13*sz*min(hs,1.5), BOOK, int(min(200, 70*hs*hs)))
            q = up(im, sz); s.alpha_composite(q, (int(px-q.width/2), int(py-q.height/2)))
        s = s.crop((400,170,880,410)).resize((360,180), 0)
        o.alpha_composite(s, (1090+20, y-5))
    o.save(out); print('saved', out, o.size)
