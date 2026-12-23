# The staff's electricity bolt: sprite frames, and four moments in the game, in three color sets.
# Run from this folder:  python staff_bolt.py <output.png>
import os, sys, math, random
sys.path.insert(0, os.getcwd())
from runes import Image, ImageDraw, up, font, halo, P

PALETTES = [  # light, middle, dark
    ('Red, as the staff is now', [(255,236,228),(255,72,60),(140,16,40)]),
    ('Violet, a hue nothing else uses', [(255,232,255),(226,92,255),(104,28,160)]),
    ('Classic blue-white (near the push spell)', [(240,250,255),(96,204,255),(30,72,200)]),
]

def put(im, x, y, c):
    if 0 <= x < im.width and 0 <= y < im.height: im.putpixel((x,y), c+(255,))

def bolt(pal, seed, size=16, arcs=4, reach=7.5, core=1.9):
    """A crackling ball: light core, middle ring, jagged arcs that change every frame, dark afterglow."""
    L, M, D = pal; im = Image.new('RGBA', (size,size)); c = (size-1)/2; rnd = random.Random(seed)
    after = []
    a0 = rnd.random()*math.tau
    for k in range(arcs):
        a = a0 + k*math.tau/arcs + rnd.uniform(-0.5,0.5)
        dx, dy = math.cos(a), math.sin(a); px, py = -dy, dx; j = 0.0
        r = core + 0.6; end = reach*rnd.uniform(0.75,1.0)
        side = rnd.choice((-1,1)); branched = False
        while r < end:
            if rnd.random() < 0.6: side = -side
            j = max(-2.2, min(2.2, j + side*1.0))
            if not branched and r > core+2.5 and rnd.random() < 0.3:
                branched = True; bj = j
                for s in range(1, 3):
                    put(im, round(c + dx*(r+s) + px*(bj+side*(s+1))), round(c + dy*(r+s) + py*(bj+side*(s+1))), D if s == 2 else M)
            x = round(c + dx*r + px*j); y = round(c + dy*r + py*j)
            put(im, x, y, M); after.append((x+rnd.choice((-1,0,1)), y+rnd.choice((-1,0,1))))
            r += 1
        put(im, round(c+dx*r+px*j), round(c+dy*r+py*j), L)   # bright tip
    for x,y in after:
        if 0 <= x < size and 0 <= y < size and im.getpixel((x,y))[3] == 0 and rnd.random() < 0.45: put(im, x, y, D)
    for x in range(size):
        for y in range(size):
            d = math.hypot(x-c, y-c)
            if d < core: put(im, x, y, L)
            elif d < core+1.1 and rnd.random() < 0.8: put(im, x, y, M)
    return im

def zigzag(a, b, rnd, step=7, jit=5):
    (x0,y0),(x1,y1) = a,b; n = max(2, int(math.hypot(x1-x0,y1-y0)/step)); pts = [a]
    px, py = -(y1-y0), x1-x0; l = math.hypot(px,py); px/=l; py/=l
    for i in range(1,n):
        t = i/n; o = rnd.uniform(-jit,jit); pts.append((x0+(x1-x0)*t+px*o, y0+(y1-y0)*t+py*o))
    return pts + [b]

def lowres_line(im, pts, col):
    for (x0,y0),(x1,y1) in zip(pts, pts[1:]):
        n = int(max(abs(x1-x0), abs(y1-y0)))+1
        for i in range(n+1):
            put(im, round(x0+(x1-x0)*i/n), round(y0+(y1-y0)*i/n), col)

def fork(size, a, b, pal, seed):
    """An arc drawn at half resolution (chunky pixels): dark glow, middle body, light core."""
    L, M, D = pal; rnd = random.Random(seed)
    lo = Image.new('RGBA', (size[0]//2, size[1]//2))
    pts = zigzag((a[0]/2,a[1]/2), (b[0]/2,b[1]/2), rnd)
    for ox,oy in ((-1,0),(1,0),(0,-1),(0,1)):
        lowres_line(lo, [(x+ox,y+oy) for x,y in pts], D)
    lowres_line(lo, [(x+0.5,y) for x,y in pts], M)
    lowres_line(lo, pts, L)
    # a short branch off the middle
    m = pts[len(pts)//2]; br = zigzag(m, (m[0]+rnd.uniform(-10,10), m[1]+rnd.uniform(6,12)), rnd, 4, 2)
    lowres_line(lo, br, M)
    return up(lo, 2)

def sparks(size, origin, pal, t, seed, n=16, floor=None):
    """Sparks thrown out and up, falling with gravity and bouncing once on the floor, at time t (s)."""
    L, M, D = pal; rnd = random.Random(seed); lo = Image.new('RGBA', (size[0]//2, size[1]//2))
    ox, oy = origin[0]/2, origin[1]/2; fl = floor/2 if floor else 1e9
    for i in range(n):
        vx = rnd.uniform(-85,85); vy = rnd.uniform(-110,-25); g = 300
        x, y = ox, oy; tt = 0; dt = 0.01; trail = []
        while tt < t:
            vy += g*dt; x += vx*dt; y += vy*dt; tt += dt
            if y > fl and vy > 0: y = fl; vy *= -0.45; vx *= 0.7
            trail.append((x,y))
        life = t/rnd.uniform(0.4,0.7)
        col = L if life < 0.35 else M if life < 0.75 else D
        if life > 1.1: continue
        for k,(x2,y2) in enumerate(trail[-5:-1:2]):
            put(lo, round(x2), round(y2), M if k < 2 and col == L else col)
        put(lo, round(x), round(y), col)
    return up(lo, 2)

def stamp(im, t, x, y, s):
    q = up(t, s); im.alpha_composite(q, (int(x-q.width/2), int(y-q.height/2)))

def scene(pal, moment):
    bg = Image.open('background.png').convert('RGBA'); L, M, D = pal
    gob = Image.open(P+'enemies/goblins/GoblinKnife.png').convert('RGBA'); gob = gob.crop((0,0,gob.height,gob.height))
    g2 = (410, 306)                                   # second enemy, for the fork
    stamp(bg, gob, g2[0], g2[1]-10, 1.6)
    jx, jy = 798, 281; ex, ey = 482, 285; floor = 318
    if moment == 1:      # fire, and the bolt on its way
        halo(bg, jx-4, jy, 30, D, 110); stamp(bg, bolt(pal, 11, 16, 5, 7.5, 1.2), jx-6, jy, 2.4)
        bx, by = jx+(ex-jx)*0.4, jy+(ey-jy)*0.4
        bg.alpha_composite(sparks(bg.size, (bx+40, by), pal, 0.25, 5, 10))
        halo(bg, bx, by, 34, D, 130); halo(bg, bx, by, 18, M, 70)
        stamp(bg, bolt(pal, 3), bx, by, 2.6)
    elif moment == 2:    # hit: burst, fork to the nearby goblin, sparks thrown
        halo(bg, ex, ey, 44, D, 140); halo(bg, ex, ey, 24, M, 80)
        bg.alpha_composite(fork(bg.size, (ex-6, ey), (g2[0], g2[1]+10), pal, 2))
        halo(bg, g2[0], g2[1]+10, 18, M, 90)
        bg.alpha_composite(sparks(bg.size, (ex, ey), pal, 0.11, 9, 26, floor))
        stamp(bg, bolt(pal, 21, 24, 7, 11, 3.0), ex, ey, 1.7)
    else:                # a third of a second later: sparks fall, bounce and fade
        halo(bg, ex, ey+20, 30, D, 50)
        bg.alpha_composite(sparks(bg.size, (ex, ey), pal, 0.34, 9, 26, floor))
    return bg.crop((540,200,860,340)) if moment == 1 else bg.crop((360,215,580,345))

if __name__ == '__main__':
    out = sys.argv[1]
    f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20); f3 = font('alagard.ttf', 24)
    RH = 470
    o = Image.new('RGBA', (1600, 100 + len(PALETTES)*RH), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,12), 'Staff: a bolt of electricity', font=f1, fill=(255,255,255))
    d.text((20,58), 'Frames swap every 1/20 s so it crackles.  Sparks are world particles: thrown out and up, they fall and bounce once.  Game views zoomed 2x.',
           font=f2, fill=(190,190,190))
    y = 100
    for name,pal in PALETTES:
        d.text((20, y), name, font=f3, fill=pal[1])
        for i,col in enumerate(pal): d.rectangle((20+i*40, y+40, 52+i*40, y+72), fill=col)
        for k in range(4):
            cell = Image.new('RGBA', (110,110), (0,0,0,255)); halo(cell, 55, 55, 50, pal[2], 120)
            cell.alpha_composite(up(bolt(pal, k*7+1), 6), (7,7)); o.alpha_composite(cell, (520+k*118, y))
        cell = Image.new('RGBA', (150,150), (0,0,0,255)); halo(cell, 75, 75, 70, pal[2], 120)
        cell.alpha_composite(up(bolt(pal, 21, 24, 7, 11, 2.6), 6), (3,3)); o.alpha_composite(cell, (1000, y-20))
        d.text((400, y+44), 'Flight frames', font=f2, fill=(150,150,150)); d.text((1160, y+44), 'Hit burst', font=f2, fill=(150,150,150))
        x = 20
        for k,lab in ((1,'Fire, and the bolt on its way'),(2,'Hit: bursts, forks to the goblin'),(3,'A third of a second later')):
            s = scene(pal, k); s = up(s, 2)
            o.alpha_composite(s, (x, y+140)); d.text((x+6, y+140+4), lab, font=f2, fill=(255,255,255)); x += s.width + 14
        y += RH
    o.save(out); print('saved', out, o.size)
