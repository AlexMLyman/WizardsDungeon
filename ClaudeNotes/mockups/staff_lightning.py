# The staff's hit as slow-motion lightning: leaders step outward from the hit in pulses, branching,
# one reaches the floor, the whole channel flashes, then it dithers away.
# In the game this would be ONE billboard quad: the tree is a small texture where each pixel stores how far
# along its branch it is, and a shader shows the pixels the pulse front has reached (hard bands, like the push ring).
# Run from this folder:  python staff_lightning.py <output.png>
import os, sys, math, random
sys.path.insert(0, os.getcwd())
from runes import Image, ImageDraw, up, font, halo
from staff_bolt import bolt, sparks, stamp

PALETTES = [  # light, middle, dark
    ('Violet', [(255,232,255),(226,92,255),(104,28,160)]),
    ('Blue-white', [(240,250,255),(96,204,255),(30,72,200)]),
]
W, H = 104, 60          # tree texture, in texels
ROOT = (52, 24)        # where the bolt hit
FLOOR = 45             # texel row of the floor under the enemy
BAYER = [[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]]

def tree(seed):
    """Grow the lightning tree. Returns {pixel: (distance along branch, on main channel?)}.
    Few leaders near the hit, branching more the farther out they get; branches never cross."""
    rnd = random.Random(seed); px = {}
    def walk(x, y, heading, d, length, gen, main, kink=0.8, mine=None):
        mine = set(mine or ()); side = rnd.choice((-1, 1))
        while length > 0:
            seg = rnd.randint(2, 4); side = -side if rnd.random() < 0.75 else side
            a = heading + side*rnd.uniform(0.3, kink)          # zigzag around the branch's heading
            for _ in range(seg):
                x += math.cos(a); y += math.sin(a); d += 1; length -= 1
                p = (round(x), round(y))
                if not (0 <= p[0] < W and 0 <= p[1] < H) or p[1] > FLOOR: return
                near = [(p[0]+i, p[1]+j) for i in (-1,0,1) for j in (-1,0,1)]
                if d > 4 and any(q in px and q not in mine for q in near): return   # don't run into another branch
                if p not in px: px[p] = (d, main)
                mine.add(p)
                if main and p[1] >= FLOOR: return              # the main leader stops at the floor
            if gen < 3 and d > 6 and length > 5 and rnd.random() < min(0.45, 0.12 + 0.025*d):
                side = rnd.choice((-1, 1))
                walk(x, y, heading + rnd.choice((-1,1))*rnd.uniform(0.5, 1.0), d, length*rnd.uniform(0.4, 0.75), gen+1, False, mine=mine)
                mine |= set(px)                                # the new branch is ours to touch
    walk(*ROOT, math.pi/2 + rnd.uniform(-0.25, 0.25), 0, 60, 0, True, 0.6)   # one heads for the floor
    a0 = -math.pi/2 + rnd.uniform(-0.4, 0.4)
    for k in range(3):                                        # three more fan out up and sideways
        h = a0 + (k-1)*rnd.uniform(1.2, 1.6)
        walk(*ROOT, h, 0, rnd.uniform(28, 40), 0, False)
    return px

STEP_T, STEP_D = 1/30, 5.0     # leaders jump 4 texels every 1/30 s
def frame(px, pal, t):
    """What the shader would draw at time t (s)."""
    L, M, D = pal; im = Image.new('RGBA', (W, H)); dmax = max(d for d, _ in px.values())
    grow = (dmax/STEP_D + 1)*STEP_T
    def put(p, c):
        if 0 <= p[0] < W and 0 <= p[1] < H: im.putpixel(p, c+(255,))
    if t < grow:                                  # stepped leaders: bright tips, middle behind, dark channel
        F = STEP_D*(int(t/STEP_T)+1)
        for p, (d, _) in px.items():
            if d <= F: put(p, L if F-d < 2 else M if F-d < 7 else D)
    elif t < grow + 0.05:                         # return stroke: the main channel flashes, thick and white
        for p, (d, main) in px.items():
            if not main: put(p, M)
        for p, (d, main) in px.items():
            if main:
                for q in ((p[0]-1, p[1]), (p[0]+1, p[1])): put(q, M)
        for p, (d, main) in px.items():
            if main: put(p, L)
    else:                                         # fade: everything drops to dark, then dithers away
        k = (t - grow - 0.05)/0.2*16
        for p, (d, main) in px.items():
            if BAYER[p[1] % 4][p[0] % 4] >= k + (0 if main else 4): put(p, M if main and k < 4 else D)
    return im, grow

def scene(px, pal, t, grow):
    bg = Image.open('background.png').convert('RGBA'); L, M, D = pal
    S = 1.6; ex, ey = 482, 285; ox, oy = ex - ROOT[0]*S, ey - ROOT[1]*S
    im, _ = frame(px, pal, t)
    flash = grow <= t < grow + 0.05
    halo(bg, ex, ey, 30, M if flash else D, 50 if flash else max(0, 120 - int(max(0, t-grow)*500)))
    if t < grow + 0.05: halo(bg, ex, ey, 18, M, 70)
    big = up(im, 2).resize((round(W*S), round(H*S)), Image.NEAREST)
    bg.alpha_composite(big, (round(ox), round(oy)))
    if t < grow: stamp(bg, bolt(pal, 21, 24, 7, 11, 3.0), ex, ey, 1.2)       # the bolt bursting at the hit
    if t >= grow:                                 # sparks where the main channel touched the floor
        fx = [p for p, (d, m) in px.items() if m and p[1] >= FLOOR - 1]
        if fx:
            cx = ox + fx[0][0]*S; cy = oy + FLOOR*S
            bg.alpha_composite(sparks(bg.size, (cx, cy - 2), pal, min(0.3, t - grow + 0.03), 4, 12, cy))
    return bg.crop((385, 222, 580, 335))

if __name__ == '__main__':
    out = sys.argv[1]; seed = 3
    px = tree(seed)
    f1 = font('alagard.ttf', 34); f2 = font('alagard.ttf', 20); f3 = font('alagard.ttf', 24)
    _, grow = frame(px, PALETTES[0][1], 0)
    strip = [0.02, 0.07, 0.12, grow - 0.02, grow + 0.01, grow + 0.09, grow + 0.15, grow + 0.22]
    views = [(0.07, 'Leaders step out'), (grow - 0.02, 'Nearly there'), (grow + 0.01, 'Hits the floor: flash'), (grow + 0.13, 'Dithers away')]
    RH = 500
    o = Image.new('RGBA', (2040, 110 + len(PALETTES)*RH), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,12), 'Staff hit: slow-motion lightning', font=f1, fill=(255,255,255))
    d.text((20,58), f'Leaders pulse outward 5 pixels every 1/30 s and branch.  One reaches the floor (about {grow:.2f} s), the channel flashes, then it dithers out.  '
           'Game views zoomed 2.5x.', font=f2, fill=(190,190,190))
    y = 110
    for name, pal in PALETTES:
        d.text((20, y), name, font=f3, fill=pal[1])
        for i, col in enumerate(pal): d.rectangle((180+i*40, y, 212+i*40, y+28), fill=col)
        x = 20
        for t in strip:
            im, _ = frame(px, pal, t); cell = Image.new('RGBA', (W*2, H*2), (0,0,0,255)); cell.alpha_composite(up(im, 2))
            o.alpha_composite(cell, (x, y+44)); d.text((x+4, y+46), f'{t:.2f} s', font=f2, fill=(150,150,150)); x += W*2 + 12
        x = 20
        for t, lab in views:
            s = scene(px, pal, t, grow); s = s.resize((round(s.width*2.5), round(s.height*2.5)), Image.NEAREST)
            o.alpha_composite(s, (x, y+180)); d.text((x+6, y+184), lab, font=f2, fill=(255,255,255)); x += s.width + 14
        y += RH
    o.save(out); print('saved', out, o.size, 'grow', round(grow, 3), 'pixels', len(px))
