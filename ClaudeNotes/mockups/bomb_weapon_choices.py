# Candidates from 32 Rogues items.png for the electric bomb launcher, at 4x, grouped, with the cells in use marked.
# Run from this folder:  python bomb_weapon_choices.py <output.png>
import os, sys
sys.path.insert(0, os.getcwd())
from mock import Image, ImageDraw, it, font, up

GROUPS = [
    ('Staves', [((10,0),'crystal staff'),((10,1),'holy staff'),((10,2),'druid staff'),((10,3),'blue staff'),((10,4),'golden staff'),
                ((10,5),'red crystal staff'),((10,6),'flame staff*'),((10,7),'blue crystal staff'),((10,8),'cross staff'),((10,9),"saint's staff")]),
    ('Launchers and poles', [((9,0),'crossbow'),((9,4),'large crossbow'),((6,4),'magic spear'),((6,3),'trident')]),
    ('Pendants and charms', [((16,0),'red pendant'),((16,2),'crystal pendant'),((16,3),'disc pendant'),((16,5),'stone pendant'),((16,6),'ankh'),((16,1),'metal pendant (amulet)')]),
    ('Potions and scrolls', [((19,0),'purple potion'),((20,0),'black potion'),((20,1),'bright green potion'),((20,2),'pink vial'),((20,4),'orange potion'),((21,0),'scroll'),((21,6),'scroll 2')]),
]
if __name__ == '__main__':
    f1 = font('alagard.ttf', 30); f2 = font('alagard.ttf', 16); f3 = font('alagard.ttf', 22)
    CW, CH = 150, 175
    o = Image.new('RGBA', (20 + 10*CW, 80 + len(GROUPS)*(CH+40)), (22,22,26,255)); d = ImageDraw.Draw(o)
    d.text((20,12), 'Electric bomb launcher: what the player could hold (32 Rogues items, 4x)', font=f1, fill=(255,255,255))
    d.text((20,50), '* flame staff is kept for the planned rocket launcher.  The metal pendant is the amulet already.', font=f2, fill=(170,170,170))
    y = 90
    for name, cells in GROUPS:
        d.text((20, y), name, font=f3, fill=(226,92,255)); y += 32
        for i, ((r,c), label) in enumerate(cells):
            x = 20 + i*CW
            d.rectangle((x, y, x+136, y+136), fill=(40,40,48))
            o.alpha_composite(up(it(c, r), 4), (x+4, y+4))
            d.text((x+2, y+140), label, font=f2, fill=(200,200,200))
        y += CH + 8
    o.save(sys.argv[1]); print('saved', o.size)
