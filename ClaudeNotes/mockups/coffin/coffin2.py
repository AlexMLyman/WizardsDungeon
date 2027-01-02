# Coffin spawner mockups, round 2 (Alex, 2027-01-01): a two-tone grey glow instead of green (read as poison), and
# cracks drawn across the wooden edges instead of bites (read as disintegrating).
from PIL import Image, ImageDraw
exec(open('coffin.py').read().split('def cell')[0])
G1=(206,206,214); G2=(112,112,124)
CR=(40,14,14)   # crack: darker than the wood's dark
# Each crack: a jagged run of pixels across the rim and side band, from the hole outward. Listed in the order they appear.
CRACKS=[
  [(11,7),(10,8),(10,9),(9,9)],                     # upper left
  [(23,12),(24,12),(24,13),(25,14)],                # right, mid
  [(12,19),(11,20),(11,21),(10,21)],                # lower left
  [(19,3),(19,4),(20,5)],                           # top
  [(22,22),(23,22),(23,23),(24,23)],                # lower right
  [(13,25),(13,26),(14,27),(14,28)],                # foot
  [(10,14),(9,15),(9,16)],                          # left, mid
  [(21,25),(21,26),(20,27),(20,28)],                # foot right
]
def cracks(im, level):
    im=im.copy(); px=im.load()
    for crack in CRACKS[:[0,3,5,8][level]]:
        for i,(x,y) in enumerate(crack):
            if px[x,y][3] and px[x,y][:3]!=K: px[x,y]=CR+(255,)
        # the outer end breaks the silhouette by a pixel, so it reads as split wood
        x,y=crack[-1]
        if px[x,y][3]: px[x,y]=(0,0,0,0)
    return im
def cell(im, label, d, x, y):
    big=im.resize((160,160),Image.NEAREST); d.paste(big,(x,y),big)
    ImageDraw.Draw(d).text((x+4,y+162),label,fill=(230,230,230))
out=Image.new('RGBA',(20+4*180,30+2*210),(18,18,22,255)); dd=ImageDraw.Draw(out)
dd.text((20,8),'grey grave-light dimming + cracks across the edges',fill=(255,210,120))
for i,(l,s) in enumerate(((0,1),(1,0.75),(2,0.5),(3,0.25))):
    cell(glow(cracks(opened,l),s,G1,G2),['open','1 hit','2 hits','3 hits'][i],out,20+i*180,30)
dd.text((20,238),'same, on the level floor colour (how it sits in game, roughly)',fill=(255,210,120))
bg=Image.new('RGBA',(32,32),(0,0,0,255))
for i,(l,s) in enumerate(((0,1),(1,0.75),(2,0.5),(3,0.25))):
    im=Image.alpha_composite(bg,glow(cracks(opened,l),s,G1,G2)); cell(im,'',out,20+i*180,258)
out.save('coffin_options2.png')
