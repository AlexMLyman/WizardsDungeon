# Ramp side: the original's slope edge (white above, black line), filled with the wall's own bricks.
# 64x32: left half for sides whose texture runs the same way as the wall, right half with each cell's
# bricks flipped, for sides that run the other way (the stair climbs to the viewer's left).
import sys
from PIL import Image
import numpy as np
sheet, orig, out = sys.argv[1:4]
w=np.array(Image.open(sheet).convert('RGBA')); H=w.shape[0]
row=lambda k: w[H-16*(k+1):H-16*k]
o=np.array(Image.open(orig).convert('RGBA'))
img=np.zeros((32,64,4),np.uint8)
for flip in (0,1):
    for v in (0,1):
        t=row(v)
        if flip: t=t[:,::-1]
        for x in range(32):
            col=o[(1-v)*16:(1-v)*16+16, x]
            wh=col[:,0]>128
            # top down: white above, then the black line, then bricks
            y=0
            while y<16 and wh[y]: y+=1
            while y<16 and not wh[y]: y+=1
            for yy in range(16):
                img[(1-v)*16+yy, flip*32+x] = col[yy] if yy<y else t[yy, x%16]
Image.fromarray(img).save(out)
