# Wall buttons from the 32 Rogues pressure plate (tiles 17.j up, 17.k down), 2027-01-01.
# Rim recoloured to the door greys; the plate takes the lock's colour. Plain, and with a rune.
from PIL import Image, ImageDraw
import numpy as np
t=Image.open('Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
runes=Image.open('Assets/Sprites/weapons/book_runes.png').convert('RGBA')
K={(0,0,0):'#',(66,66,143):'b',(90,88,117):'m',(111,87,86):'r',(116,143,147):'g'}
def grid(c):
    a=np.array(t.crop((c*32,512,c*32+32,544))); return [[K.get(tuple(p[:3]),'?') if p[3] else '.' for p in row] for row in a]
UP,DN=grid(9),grid(10)
RIMS={'door grey':((116,118,126),(62,62,70)),'dark iron':((90,92,100),(40,40,46)),'stone':((150,150,156),(84,84,92))}
RAMPS={'blue':((165,181,212),(110,130,220),(60,80,190)),'red':((255,170,150),(220,70,60),(130,30,40)),
       'green':((190,240,170),(90,190,90),(40,110,60)),'gold':((255,236,170),(240,180,50),(160,95,20))}
def draw(g,rim,ramp,lit=False,rune=None):
    hi,mid,lo=ramp
    if lit: hi,mid,lo=(255,255,255),hi,mid
    im=Image.new('RGBA',(32,32)); px=im.load()
    for y in range(32):
        for x in range(32):
            c=g[y][x]
            if c=='.': continue
            if c=='r': col=rim[1] if (x in (4,27) or y in (5,26)) else rim[0]
            elif c=='#': col=(0,0,0)
            elif c=='g': col=hi
            elif c=='m': col=mid
            elif c=='b': col=lo
            px[x,y]=col+(255,)
    if rune is not None:
        # fill the face inside the bevel (hiding the inner square) and lay one of the book's runes on it, full size
        pressed = g is DN
        x0,x1,y0,y1 = (9,22,8,19) if not pressed else (9,22,11,22)
        face = (hi if not pressed else mid)
        for y in range(y0,y1+1):
            for x in range(x0,x1+1): px[x,y]=face+(255,)
        r=runes.crop((0,20*rune,20,20*rune+20)); r=r.crop(r.getbbox()); a=np.array(r)
        ox=16-(r.width+1)//2; oy=(y0+y1+1)//2-r.height//2
        ink=(255,255,255) if lit else lo
        for y in range(r.height):
            for x in range(r.width):
                if a[y,x,3]>128:
                    px[ox+x,oy+y]=ink+(255,)
    return im
rows=[]
for rim in RIMS:
    rows.append((f'rim: {rim}', [draw(UP,RIMS[rim],RAMPS['blue']),draw(DN,RIMS[rim],RAMPS['blue'],True),
                                 draw(UP,RIMS[rim],RAMPS['blue'],rune=4),draw(DN,RIMS[rim],RAMPS['blue'],True,rune=4)]))
rows.append(('door grey, other lock colours', [draw(UP,RIMS['door grey'],RAMPS[k]) for k in ('red','green','gold')]+[draw(UP,RIMS['door grey'],RAMPS['gold'],rune=9)]))
S=6; cw=32*S+20; im=Image.new('RGB',(cw*4+20,len(rows)*(32*S+50)+20),(12,12,16)); d=ImageDraw.Draw(im)
labels=['waiting','shot: pressed + lit','with rune: waiting','with rune: shot']
for j,(lab,cells) in enumerate(rows):
    y=10+j*(32*S+50); d.text((10,y),lab,fill=(255,255,255))
    for i,c in enumerate(cells):
        z=c.resize((32*S,32*S),Image.NEAREST); im.paste(z,(10+i*cw,y+16),z)
        if j<3: d.text((10+i*cw,y+20+32*S),labels[i],fill=(200,200,200))
im.save('ClaudeNotes/mockups/locks/buttons.png'); print(im.size)
