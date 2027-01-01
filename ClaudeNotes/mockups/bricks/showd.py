import sys, pickle
from PIL import Image
import numpy as np
sheet=sys.argv[1]; vis=pickle.load(open(sys.argv[2],'rb')); outp=sys.argv[3]; pick=[int(x) for x in sys.argv[4].split(',')]
A=np.array(Image.open(sheet).convert('RGB')); H=A.shape[0]
tile=lambda k: A[H-16*(k+1):H-16*k]
cells=[]
for rows,vers,found in vis:
    if rows[0] not in pick: continue
    plain=[tile(0),tile(1)]
    col=lambda arr: np.concatenate([arr[i] for i in range(len(arr))],0)
    img=np.concatenate([tile(r) for r in reversed(rows)],0)
    ref=np.concatenate([plain[v] for v in reversed(vers)],0)
    big=np.concatenate([ref,img,ref],1).copy()
    for y,x in found: big[y,x]=(255,0,0)
    cells.append(big)
hmax=max(c.shape[0] for c in cells)
out=np.full((hmax, sum(c.shape[1]+4 for c in cells),3),(80,0,80),np.uint8); x=0
for c in cells: out[:c.shape[0],x:x+48]=c; x+=52
Image.fromarray(out).resize((out.shape[1]*8,out.shape[0]*8),Image.NEAREST).save(outp)
