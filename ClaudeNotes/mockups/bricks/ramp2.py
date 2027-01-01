import sys
from collections import deque
from PIL import Image
import numpy as np
sheet=sys.argv[1]; out=sys.argv[2]
w=np.array(Image.open(sheet).convert('RGBA')); H=w.shape[0]
row=lambda k: w[H-16*(k+1):H-16*k]
img=np.zeros((32,32,4),np.uint8); img[...,3]=255
for v in (0,1):
    t=row(v); wh=t[...,0]>128
    # whole bricks: white pieces of this tile, which may run on into the next tile
    seen=np.zeros_like(wh)
    comps=[]
    for y in range(16):
        for x in range(16):
            if wh[y,x] and not seen[y,x]:
                q=deque([(y,x)]); seen[y,x]=True; c=[]
                while q:
                    a,b=q.popleft(); c.append((a,b))
                    for da,db in ((1,0),(-1,0),(0,1),(0,-1)):
                        e,f=a+da,b+db
                        if 0<=e<16 and 0<=f<16 and wh[e,f] and not seen[e,f]: seen[e,f]=True; q.append((e,f))
                comps.append(c)
    for h in (0,1):
        for c in comps:
            top=16-min(a for a,b in c)          # brick's top, px up from the tile bottom
            cx=(min(b for a,b in c)+max(b for a,b in c)+1)/2
            slope=16*(h*0.5+0.5*cx/16)
            if top<=slope+0.5:
                for a,b in c: img[(1-v)*16+a, h*16+b]=(255,255,255,255)
Image.fromarray(img).save(out)
