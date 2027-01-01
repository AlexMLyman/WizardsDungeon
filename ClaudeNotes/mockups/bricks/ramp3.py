# Ramp side from the wall's own bricks, cut along the slope. style: cut | coping
import sys
from PIL import Image
import numpy as np
sheet, out, style = sys.argv[1], sys.argv[2], sys.argv[3]
w=np.array(Image.open(sheet).convert('RGBA')); H=w.shape[0]
row=lambda k: w[H-16*(k+1):H-16*k]
img=np.zeros((32,32,4),np.uint8); img[...,3]=255
WH=(255,255,255,255); BK=(0,0,0,255)
for v in (0,1):
    t=row(v)
    for h in (0,1):
        for x in range(16):
            s=8*h+8*(x+0.5)/16          # slope height, px up from the tile bottom
            for yb in range(16):
                c=yb+0.5; d=s-c        # depth below the slope
                if d<0: p=BK
                elif style=='coping' and d<2: p=WH
                elif style=='coping' and d<3: p=BK
                else: p=tuple(t[15-yb,x])
                img[(1-v)*16+15-yb, h*16+x]=p
Image.fromarray(img).save(out)
