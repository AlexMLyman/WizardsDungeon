# Writes the wall button sprites (Alex, 2027-01-01: door grey rim, plain, pressed must pop).
# From the 32 Rogues pressure plate (tiles 17.j up, 17.k down). Blue plate for now.
import sys; sys.path.insert(0,'ClaudeNotes/mockups/locks')
from PIL import Image
import numpy as np
t=Image.open('Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
K={(0,0,0):'#',(66,66,143):'b',(90,88,117):'m',(111,87,86):'r',(116,143,147):'g'}
def grid(c):
    a=np.array(t.crop((c*32,512,c*32+32,544))); return [[K.get(tuple(p[:3]),'?') if p[3] else '.' for p in row] for row in a]
UP,DN=grid(9),grid(10)
RIM=((116,118,126),(62,62,70))
def draw(g,hi,mid,lo,blk=(0,0,0)):
    im=Image.new('RGBA',(32,32)); px=im.load()
    for y in range(32):
        for x in range(32):
            c=g[y][x]
            if c=='.': continue
            col={'#':blk,'g':hi,'m':mid,'b':lo}.get(c) or (RIM[1] if (x in (4,27) or y in (5,26)) else RIM[0])
            px[x,y]=col+(255,)
    return im
out='Assets/Sprites/props/'
draw(UP,(165,181,212),(110,130,220),(60,80,190)).save(out+'button_up.png')
draw(DN,(255,255,255),(255,255,255),(220,232,255),(150,170,255)).save(out+'button_flash.png')
# pressed: visibly darker than waiting, pushed in (Alex, 2027-01-01); the white flash before it is the pop
draw(DN,(84,98,160),(56,68,130),(36,42,88)).save(out+'button_down.png')
big=Image.new('RGBA',(32*3*6,32*6),(12,12,16,255))
for i,f in enumerate(['button_up','button_flash','button_down']):
    big.alpha_composite(Image.open(out+f+'.png').resize((192,192),Image.NEAREST),(i*192,0))
big.save('ClaudeNotes/mockups/locks/button_final.png')
