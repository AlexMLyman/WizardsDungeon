# Rune ward recharge (Alex, 2027-01-01): the star's five points light one at a time, clockwise from the top,
# then it's ready (ward_armed). Frame k has k points lit. Writes ward_recharge_0..5.
import math, sys
from PIL import Image
import numpy as np
exec(open('ClaudeNotes/mockups/wards/wards.py').read().split("rows = [")[0])
g = A(); n = g.shape[0]; c = (n - 1) / 2; R = 14.5
INNER = R * math.cos(math.radians(72)) / math.cos(math.radians(36))   # the inner pentagon's corners
def frame(lit):
    im = np.zeros((n, n, 4), np.uint8)
    for y in range(n):
        for x in range(n):
            v = g[y, x]
            if not v: continue
            col = {1: (40, 12, 10), 2: (70, 20, 14)}.get(v, (96, 30, 20))
            if v == 3:
                d = math.hypot(x - c, y - c)
                k = round(((math.atan2(x - c, -(y - c)) / (2 * math.pi)) % 1) * 5) % 5   # nearest point, 0 at the top
                if d > INNER - 0.4 and k < lit: col = MID
            im[y, x] = col + (255,)
    return Image.fromarray(im)
out = 'Assets/Sprites/props/'
for k in range(6): frame(k).save(out + f'ward_recharge_{k}.png')
big = Image.new('RGBA', (33 * 7 * 4, 33 * 4), (12, 12, 16, 255))
for i, f in enumerate([f'recharge_{k}' for k in range(6)] + ['armed']):
    big.alpha_composite(Image.open(out + f'ward_{f}.png').resize((132, 132), Image.NEAREST), (i * 132, 0))
big.save('ClaudeNotes/mockups/wards/ward_points.png')
