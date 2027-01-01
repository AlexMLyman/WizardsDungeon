# Lock mockups (2027-01-01): switch, pressure plate, rune stone, from pack art, off and on.
from PIL import Image, ImageDraw
import numpy as np
R='Assets/Sprites/'
t=Image.open(R+'32_rogues/tiles.png').convert('RGBA')
k=Image.open(R+'1-bit/colored-transparent_packed.png').convert('RGBA')
runes=Image.open(R+'weapons/book_runes.png').convert('RGBA')
def cell32(col,row=16): return t.crop((col*32,512,col*32+32,544))   # row 17 (door row), image y 512
def ken(c,r): return k.crop((c*16,r*16,c*16+16,r*16+16))
def mono(im,col,dark=None):
    a=np.array(im).astype(float); lum=a[...,:3].mean(axis=2)/255; on=a[...,3]>0
    out=np.zeros_like(a)
    for i in range(3): out[...,i]=np.where(lum>0.5,col[i],dark[i] if dark else col[i]*0.5)
    out[...,3]=a[...,3]; return Image.fromarray(out.astype('uint8'))
def recolor(im,m):
    a=np.array(im); o=a.copy()
    for src,dst in m.items():
        mask=(a[...,0]==src[0])&(a[...,1]==src[1])&(a[...,2]==src[2]); o[mask,:3]=dst
    return Image.fromarray(o)
OFF=(150,150,150); BLUE=(76,99,224); PALE=(165,181,212); GOLD=(255,200,60); EMBER=(232,120,40)
cells=[]   # (label, image)
# 1. Switch: Kenney lever (cols 3/4 row 10), drawn off-white when not yet thrown? No: interactive = colour.
lv_l,lv_r=ken(3,10),ken(4,10)
cells+= [('lever (Kenney) as is',lv_l),('thrown',lv_r),
         ('lever, blue: waiting',mono(lv_l,PALE,BLUE)),('thrown: gold',mono(lv_r,GOLD,(150,90,20)))]
# 2. Pressure plate: 32 Rogues 17.j / 17.k
up,dn=cell32(9),cell32(10)
a=np.array(up); cols=sorted({tuple(p[:3]) for p in a.reshape(-1,4) if p[3]}); print('plate colours',cols)
cells+= [('plate (32R) up',up),('down',dn)]
# recolour: rim stays stone, the inner square takes the link colour
def plate(im,inner,core):
    a=np.array(im).astype(int); o=a.copy()
    pal=sorted({tuple(p[:3]) for p in a.reshape(-1,4) if p[3]},key=lambda c:sum(c))
    return a,pal
cells+= [('plate, blue: waiting',recolor(up,{(116,143,147):PALE,(66,66,143):BLUE})),('down: gold',recolor(dn,{(116,143,147):(255,240,200),(66,66,143):GOLD,(90,88,117):(150,90,20)}))]
# 3. Rune stone: Kenney sigil ring (col 18,row 14) with a book rune in the middle
ring=ken(19,14).resize((32,32),Image.NEAREST)
rune=runes.crop((0,20*3,20,20*4))   # one 20x20 rune from the book's sheet
def stone(col,glow):
    im=Image.new('RGBA',(32,32)); im.alpha_composite(mono(ring,col,tuple(int(c*0.45) for c in col)))
    r=mono(rune,glow); im.alpha_composite(r,((32-r.width)//2,(32-r.height)//2)); return im
cells+= [('sigil ring (Kenney) as is',ring),('rune stone unlit',stone(OFF,(90,90,90))),
         ('rune stone: waiting',stone(PALE,BLUE)),('struck: lit',stone(GOLD,(255,240,200)))]
# 4. Pentagram (set dressing, for later)
pg=cell32(14); cells+= [('pentagram (32R)',pg)]
S=6; W=170; im=Image.new('RGB',(W*4+20,((len(cells)+3)//4)*(32*S//2+40)+20),(12,12,16)); d=ImageDraw.Draw(im)
for i,(lab,c) in enumerate(cells):
    x=10+(i%4)*W; y=10+(i//4)*(32*S//2+40)
    z=c.resize((c.width*S//(2 if c.width==32 else 1), c.height*S//(2 if c.width==32 else 1)),Image.NEAREST)
    im.paste(z,(x,y),z); d.text((x,y+32*S//2+6),lab,fill=(220,220,220))
im.save('ClaudeNotes/mockups/locks/locks.png'); print(im.size, rune.size)
