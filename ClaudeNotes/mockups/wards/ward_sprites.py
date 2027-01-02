# Writes the rune ward frames (Alex, 2027-01-01: the pentagram, A in wards.png). 33x33, lying on the floor.
import math, sys
sys.argv = ['x']
from PIL import Image
import numpy as np
exec(open('ClaudeNotes/mockups/wards/wards.py').read().split("rows = [")[0])
g = A()
out = 'Assets/Sprites/props/'
paint(g, 'armed').save(out + 'ward_armed.png')
def windup():
    n = g.shape[0]; im = np.zeros((n, n, 4), np.uint8)
    for y in range(n):
        for x in range(n):
            v = g[y, x]
            if v: im[y, x] = {1: DARK, 2: MID, 3: HOT}[v] + (255,)
    return Image.fromarray(im)
windup().save(out + 'ward_windup.png')
paint(g, 'flare').save(out + 'ward_flare.png')
for i in range(8): paint(g, 'recharge', i / 8).save(out + f'ward_recharge_{i}.png')
big = Image.new('RGBA', (33 * 11 * 4, 33 * 4), (12, 12, 16, 255))
for i, f in enumerate(['armed', 'windup', 'flare'] + [f'recharge_{k}' for k in range(8)]):
    big.alpha_composite(Image.open(out + f'ward_{f}.png').resize((132, 132), Image.NEAREST), (i * 132, 0))
big.save('ClaudeNotes/mockups/wards/ward_frames.png')
