# Close up 2-px black gaps between window frames and bricks: frame, 1 px ring, brick.
import sys
from PIL import Image
import numpy as np
src, out, mode = sys.argv[1], sys.argv[2], sys.argv[3]   # mode: fix | show
A=np.array(Image.open(src).convert('RGBA')); H=A.shape[0]
tile=lambda k: A[H-16*(k+1):H-16*k]
white=lambda t: t[...,0]>128
plain=[white(tile(0)),white(tile(1))]
pieces=[('s',k) for k in range(2,26,2) if k not in (4,6,8)]+[('s',26),('s',28)]+[('d',k) for k in range(30,94,4)]
D=((0,1),(0,-1),(1,0),(-1,0))
def stack(rows,vers):
    img=np.concatenate([white(tile(r)) for r in reversed(rows)],0)
    ref=np.concatenate([plain[v] for v in reversed(vers)],0)
    return np.concatenate([ref,img,ref],1), np.concatenate([ref,ref,ref],1)
def doubles(big,F):
    h,w=big.shape; out=[]
    for y in range(h):
        for x in range(16,32):
            if big[y,x] or F[y,x]: continue
            for dy,dx in D:
                qy,qx=y-dy,x-dx; fy,fx=y-2*dy,x-2*dx; by,bx=y+dy,x+dx
                if not(0<=fy<h and 0<=fx<w and 0<=by<h and 0<=bx<w): continue
                if not big[qy,qx] and not F[qy,qx] and F[fy,fx] and big[fy,fx] and big[by,bx] and not F[by,bx]:
                    out.append((y,x,dy,dx)); break
    # only runs of 2+ along the frame: a lone pixel at a rounded corner would grow a spike
    S=set(out); keep=[]
    for y,x,dy,dx in out:
        a=(y+dx,x+dy,dy,dx); b=(y-dx,x-dy,dy,dx)
        if a in S or b in S: keep.append((y,x))
    return keep
total=0; vis=[]
def run(rows,vers):
    global total
    big,ref=stack(rows,vers); h=big.shape[0]
    R=big!=ref
    F=R.copy()
    for y in range(h):
        xs=np.nonzero(R[y])[0]
        if len(xs): F[y,xs[0]:xs[-1]+1]=True
    # the frame is the art's white inside F; its ring (black just outside) is not part of F
    Fw=F&big
    # shrink F to its white pixels plus everything enclosed: fill rows between first and last white
    F2=np.zeros_like(F)
    for y in range(h):
        xs=np.nonzero(Fw[y])[0]
        if len(xs): F2[y,xs[0]:xs[-1]+1]=True
    for x in range(48):
        ys=np.nonzero(Fw[:,x])[0]
        if len(ys): F2[ys[0]:ys[-1]+1,x]|=True
    F2&=F
    # a black pixel inside F2 is window interior; frame whites are F2&big
    found=doubles(big,F2)
    total+=len(found)
    if mode=='fix':
        for y,x in found: big[y,x]=True
        img=big[:,16:32]
        for i,r in enumerate(reversed(rows)):
            t=tile(r); m=img[16*i:16*i+16]; t[...,:3]=np.where(m[...,None],255,0)
    vis.append((rows,vers,found))
for kind,k in pieces:
    if kind=='s':
        for v in (0,1): run([k+v],[v])
    else:
        run([k,k+3],[0,1]); run([k+1,k+2],[1,0])
print('doubles', total)
Image.fromarray(A).save(out)
import pickle; pickle.dump(vis,open(out+'.pkl','wb'))
