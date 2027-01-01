import sys
from PIL import Image
import numpy as np
sheet=sys.argv[1]; old=sys.argv[2]; out=sys.argv[3]
w=np.array(Image.open(sheet).convert('RGBA')); H=w.shape[0]
row=lambda k: w[H-16*(k+1):H-16*k]
o=np.array(Image.open(old).convert('RGBA'))
print('old alpha', np.unique(o[...,3]))
img=np.zeros((32,32,4),np.uint8)
for v in (0,1):
    t=row(v)
    for h in (0,1):
        for x in range(16):
            u=(x+0.5)/16
            s=16*(h*0.5+0.5*u)   # slope height in px at this column (0..16, from tile bottom)
            for yb in range(16):
                c=yb+0.5
                if c>s: a=(0,0,0,255)
                elif c>s-1.6: a=(0,0,0,255)
                else: a=tuple(t[15-yb,x])
                img[(1-v)*16+15-yb, h*16+x]=a
Image.fromarray(img).save(out)
# drop brick crumbs the slope leaves behind (pieces under 5 px, or under 3 px wide)
from collections import deque
wh=(img[...,0]>128)
seen=np.zeros_like(wh)
for y in range(32):
    for x in range(32):
        if wh[y,x] and not seen[y,x]:
            q=deque([(y,x)]); seen[y,x]=True; comp=[]
            while q:
                a,b=q.popleft(); comp.append((a,b))
                for da,db in ((1,0),(-1,0),(0,1),(0,-1)):
                    c,d=a+da,b+db
                    # stay in this tile
                    if 0<=c<32 and 0<=d<32 and c//16==a//16 and d//16==b//16 and wh[c,d] and not seen[c,d]:
                        seen[c,d]=True; q.append((c,d))
            xs=[p[1] for p in comp]
            # pieces cut at the tile's left/right edge carry on into the next tile: keep those
            edge=any(p[1]%16 in (0,15) for p in comp)
            if not edge and (len(comp)<5 or max(xs)-min(xs)<2):
                for a,b in comp: img[a,b]=(0,0,0,255)
Image.fromarray(img).save(out)
