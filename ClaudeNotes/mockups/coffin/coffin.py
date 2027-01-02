# Coffin spawner mockups (2027-01-01): ways to show an open coffin breaking without drawing cracks across the hole.
from PIL import Image, ImageDraw
import random
T = Image.open('../../../Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
def tile(i): return T.crop((i*32, 23*32, i*32+32, 24*32))
W=(135,74,0); K=(0,0,0); D=(27,11,11); P=(71,33,56); R=(112,22,43); N=(15,24,51)
closed, ajar, opened = tile(0), tile(1), tile(2)
BAYER=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5]

def chips(im, level, seed=3):
    # Knock chunks out of the wooden rim and sides: each level takes more bites, and a bite leaves a dark splintered edge.
    im=im.copy(); px=im.load(); rnd=random.Random(seed)
    bites=[(12,3,2),(24,10,2),(9,16,2),(22,21,2),(14,27,2),(19,4,1),(10,12,1),(24,17,1),(12,23,2),(20,28,2)][:level*3]
    for bx,by,r in bites:
        for y in range(by-r,by+r+1):
            for x in range(bx-r,bx+r+1):
                if 0<=x<32 and 0<=y<32 and px[x,y][3] and (x-bx)**2+(y-by)**2<=r*r+rnd.random()*1.5:
                    if px[x,y][:3] in (W,P,R,N): px[x,y]=(0,0,0,0)
        # splintered edge: pixels next to the bite turn dark
        for y in range(by-r-1,by+r+2):
            for x in range(bx-r-1,bx+r+2):
                if 0<=x<32 and 0<=y<32 and px[x,y][3] and px[x,y][:3]==W and rnd.random()<0.6: px[x,y]=D+(255,)
    return im

def glow(im, strength, col=(120,200,90), mid=(50,110,50)):
    # A grave-light inside the hole, dithered up from the bottom; strength 0..1.
    im=im.copy(); px=im.load()
    for y in range(32):
        for x in range(32):
            if px[x,y][3] and px[x,y][:3] in (K,D):
                v=(y-8)/16  # 0 at top of hole, 1 at bottom
                b=(BAYER[(y&3)*4+(x&3)]+0.5)/16
                h=strength*(0.25+0.9*v)
                if h-b>0.45: px[x,y]=col+(255,)
                elif h>b: px[x,y]=mid+(255,)
    return im

def cell(im, label, d, x, y):
    d.paste(im.resize((160,160),Image.NEAREST),(x,y),im.resize((160,160),Image.NEAREST))
    ImageDraw.Draw(d).text((x+4,y+162),label,fill=(230,230,230))

rows=[
 ('A  chips: bites knocked out of the wood, splintered edges',[opened]+[chips(opened,l) for l in (1,2,3)]),
 ('B  grave-light: a glow in the hole that dims with each hit',[glow(opened,s) for s in (1,0.75,0.5,0.25)]),
 ('C  both (recommended)',[glow(chips(opened,l),s) for l,s in ((0,1),(1,0.75),(2,0.5),(3,0.25))]),
]
out=Image.new('RGBA',(40+6*180,40+len(rows)*210+10),(18,18,22,255))
dd=ImageDraw.Draw(out)
cell(closed,'closed',out,20,30); cell(ajar,'hit: lid swings',out,200,30)
for r,(name,ims) in enumerate(rows):
    y=30+r*210
    if r>0: pass
    dd.text((380,y-18) if r==0 else (20,y-18),name,fill=(255,210,120))
    for i,im in enumerate(ims):
        cell(im,['open','1 hit','2 hits','3 hits'][i],out,380+i*180 if r==0 else 20+i*180+ (0 if r==0 else 360)-360+360,y)
out.save('coffin_options.png')
