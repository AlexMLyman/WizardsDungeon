# Replacement for the bouncing flame specks on the staff's hit (2026-12-26): three small sprites in the staff's reds.
from PIL import Image, ImageDraw
import glob
C = {'W': (255, 244, 236), 'p': (255, 150, 128), 'b': (255, 76, 50), 'r': (228, 38, 28), 'd': (160, 22, 16)}
OPTS = {
    'A  droplet': ['.rr.', 'rpbr', 'rbbd', '.dd.'],
    'B  spark': ['..d..', '..b..', 'dbWbd', '..b..', '..d..'],
    'C  mini blob': ['.rrr.', 'rbpbr', 'rpWbd', 'rbbbd', '.ddd.'],
}
def sprite(rows):
    im = Image.new('RGBA', (len(rows[0]), len(rows)), (0, 0, 0, 0))
    for y, row in enumerate(rows):
        for x, ch in enumerate(row):
            if ch in C: im.putpixel((x, y), C[ch] + (255,))
    return im
S = 'C:/Users/alexm/AppData/Local/Temp/claude/s/895663783623/scratchpad/orbtest/'
frame = Image.open(sorted(glob.glob(S + 'w*.png'))[15]).convert('RGBA').crop((400, 200, 1040, 560))
out = Image.new('RGB', (3 * 660 + 20, 620), (24, 24, 28))
d = ImageDraw.Draw(out)
spots = [(250, 300), (300, 330), (205, 340)]
for k, (name, rows) in enumerate(OPTS.items()):
    sp = sprite(rows)
    x0 = 10 + k * 660
    d.text((x0, 8), name, fill=(240, 240, 240))
    out.paste(sp.resize((sp.width * 20, sp.height * 20), 0), (x0, 30), sp.resize((sp.width * 20, sp.height * 20), 0))
    f = frame.copy()
    for i, (x, y) in enumerate(spots):
        s = sp.resize((sp.width * 4, sp.height * 4), 0)
        if i == 1: s = s.rotate(90, expand=True)
        f.alpha_composite(s, (x, y))
    out.paste(f.convert('RGB'), (x0, 140))
    d.text((x0, 506), 'big: the sprite at 20x.  below: three on the floor at game size', fill=(180, 180, 180))
out.save('staff_specks.png')
