# Barrel recolored toward the chest's colors (Alex, 2026-12-31). Both sprites are in 32_rogues/tiles.png.
import sys
from PIL import Image
SRC='../../../Assets/Sprites/32_rogues/tiles.png'
OPTS={
 'A': {(161,92,82):(225,123,80),(111,87,86):(168,65,17),(23,57,74):(141,118,138),(34,32,52):(49,49,75),(49,49,75):(34,32,52)},
 'B': {(161,92,82):(168,65,17),(111,87,86):(112,22,43),(23,57,74):(141,118,138),(34,32,52):(49,49,75),(49,49,75):(34,32,52)},
}
def tile(im,x,y): H=im.height; return im.crop((x,H-y-32,x+32,H-y))
def recolor(t,m):
    t=t.copy(); p=t.load()
    for y in range(32):
        for x in range(32):
            c=p[x,y]
            if c[3] and c[:3] in m: p[x,y]=m[c[:3]]+(255,)
    return t
if __name__=='__main__':
    im=Image.open(SRC).convert('RGBA')
    if len(sys.argv)>1:   # apply an option to tiles.png
        t=recolor(tile(im,128,256),OPTS[sys.argv[1]]); im.paste(t,(128,im.height-256-32)); im.save(SRC); print('applied',sys.argv[1])
    else:
        ch=tile(im,0,256); ba=tile(im,128,256)
        s=Image.new('RGBA',(32*4+24,32),(0,0,0,255))
        for i,t in enumerate([ch,ba,recolor(ba,OPTS['A']),recolor(ba,OPTS['B'])]): s.alpha_composite(t,(i*40,0))
        s.resize((s.width*8,s.height*8),Image.NEAREST).save('barrel.png')
