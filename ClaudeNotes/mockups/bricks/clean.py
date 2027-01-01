import sys
from PIL import Image, ImageDraw
import numpy as np
src=sys.argv[1]; out=sys.argv[2]
w=Image.open(src).convert('RGBA'); A=np.array(w); H=A.shape[0]
def tile(k): return A[H-16*(k+1):H-16*k].copy()
def put(k,t): A[H-16*(k+1):H-16*k]=t
white=lambda t: (t[...,3]>0)&(t[...,0]>128)
plain=[white(tile(0)),white(tile(1))]
# mortar rows in plain tiles (full black rows)
def courses(p):
    m=[y for y in range(16) if not p[y].any()]
    bands=[];y=0
    rows=[r for r in range(16) if r not in m]
    cur=[]
    for r in range(16):
        if r in m:
            if cur: bands.append(cur); cur=[]
        else: cur.append(r)
    if cur: bands.append(cur)
    return bands
pieces=[]
for k in range(2,26,2): pieces.append(('s',k))
pieces=[p for p in pieces if p[1] not in (4,6,8)]  # pillar rows
pieces+=[('s',26),('s',28)]
for k in range(30,94,4): pieces.append(('d',k))
log=[]
def fix(stack_rows, versions):
    # stack bottom->top tiles; build image top-down
    tiles=[white(tile(r)) for r in stack_rows]; pl=[plain[v] for v in versions]
    img=np.concatenate(list(reversed(tiles)),0); ref=np.concatenate(list(reversed(pl)),0)
    h=img.shape[0]
    big=np.concatenate([ref,img,ref],1)  # padded 48 wide
    refbig=np.concatenate([ref,ref,ref],1)
    R=big!=refbig
    # windows are solid side to side: fill each row between its first and last change
    for y in range(h):
        xs=np.nonzero(R[y])[0]
        if len(xs): R[y,xs[0]:xs[-1]+1]=True
    # grow R by 1 (the frame's black ring)
    Rg=R.copy(); Rg[1:]|=R[:-1]; Rg[:-1]|=R[1:]; Rg[:,1:]|=R[:,:-1]; Rg[:,:-1]|=R[:,1:]
    changed=0
    # bands per tile in stack coords
    bands=[]
    for i,v in enumerate(reversed(versions)):
        for b in courses(plain[v]): bands.append([y+16*i for y in b])
    for b in bands:
        mid=b[len(b)//2]
        row=big[mid]
        x=0
        runs=[]
        while x<48:
            if row[x] and not Rg[mid,x]:
                s=x
                while x<48 and row[x] and not Rg[mid,x]: x+=1
                runs.append((s,x))
            else: x+=1
        for s,e in runs:
            L=e-s
            if L>=3: continue
            leftR = s>0 and Rg[mid,s-1] and R[b][:,max(0,s-2):s].any()
            rightR = e<48 and Rg[mid,e] and R[b][:,e:e+2].any()
            if not (leftR or rightR): continue
            if s<16 or e>32: continue
            if leftR and rightR:
                for y in b: big[y,s:e]=False
            elif leftR:
                # merge with brick to the right: open the joint at e
                j=e
                while j<48 and not big[mid,j] and not Rg[mid,j]: j+=1
                if j<48 and big[mid,j] and j-e<=1:
                    for y in b: big[y,e:j]=True
                else:
                    for y in b: big[y,s:e]=False
            else:
                j=s-1
                while j>=0 and not big[mid,j] and not Rg[mid,j]: j-=1
                if j>=0 and big[mid,j] and s-1-j<=1:
                    for y in b: big[y,j+1:s]=True
                else:
                    for y in b: big[y,s:e]=False
            changed+=1
    img=big[:,16:32]
    for i,r in enumerate(reversed(stack_rows)):
        t=tile(r); m=img[16*i:16*i+16]
        t[...,:3]=np.where(m[...,None],255,0); t[...,3]=255
        put(r,t)
    return changed
for kind,k in pieces:
    if kind=='s':
        for v in (0,1): log.append((k+v,fix([k+v],[v])))
    else:
        log.append((k,fix([k,k+3],[0,1]))); log.append((k+1,fix([k+1,k+2],[1,0])))
print('changed',sum(c for _,c in log),[l for l in log if l[1]])
Image.fromarray(A).save(out)
