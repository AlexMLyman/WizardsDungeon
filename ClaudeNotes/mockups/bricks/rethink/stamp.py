# Rethinking windows in brick: mock four approaches on the same pieces.
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
SHEET='../../../../Assets/Sprites/1-bit/dungeon/wall_sheet.png'
im=np.array(Image.open(SHEET).convert('L'))<128   # True = black
H=im.shape[0]
def tile(r): return im[H-16*(r+1):H-16*r].copy()
PLAIN={0:tile(0),1:tile(1)}
def plain_new(v):
    t=np.zeros((16,16),bool); t[[3,7,11,15],:]=True
    for y in range(16):
        if y in (3,7,11,15): continue
        c=(y//4)%2
        for x in ((7,15) if c==0 else (3,11)): t[y,x]=True
    return t
NEW={0:plain_new(0),1:plain_new(1)}

def canvas(plain, piece, tall):
    # 3 wide x 3 high tiles, layers 0..2 from bottom; piece in centre column on layer 1 (and 2 if tall)
    c=np.zeros((48,48),bool); W=np.zeros((48,48),bool); P=np.zeros((48,48),bool)
    for L in range(3):
        v=L%2
        for tx in range(3):
            y0=48-16*(L+1); c[y0:y0+16,16*tx:16*tx+16]=plain[v]
    k=piece
    layers=[(1,k+1)] if not tall else [(1,k+1),(2,k+2+0)]
    for L,r in layers:
        y0=48-16*(L+1); P[y0:y0+16,16:32]=tile(r); W[y0:y0+16,16:32]=True
    return c,W,P

def build(plainset, piece, tall, mode):
    base,W,P=canvas(PLAIN, piece, tall)      # original layout, to find the window
    D=W&(P!=base)
    K=ndi.binary_fill_holes(D)
    O=K&~ndi.binary_erosion(K,border_value=0)
    if mode=='now':
        out=base.copy(); out[W]=P[W]; return out
    nb,_,_=canvas(plainset, piece, tall) if plainset is not PLAIN else (base,W,P)
    out=nb.copy()
    inner=K&~O
    # bricks = horizontal white runs per row of the new base, grouped by course
    lab,n=ndi.label(~nb, structure=[[0,0,0],[1,1,1],[0,0,0]])
    # merge runs vertically into bricks (same columns, stacked rows)
    blab,bn=ndi.label(~nb, structure=[[0,1,0],[1,1,1],[0,1,0]])
    keep=~nb.copy()
    for b in range(1,bn+1):
        m=blab==b
        if not (m&W).any(): continue
        ys,xs=np.where(m)
        rows=sorted(set(ys))
        Kx=np.where(K[rows].any(0))[0]
        if len(Kx)==0: continue
        a,bx=xs.min(),xs.max()
        if bx<Kx.min() or a>Kx.max():   # beside the window, not over it
            continue
        keep[m]=False
        # keep a left part a..c-1 (joint at c<=Kmin) and right part, each >=3 wide
        kmin,kmax=Kx.min(),Kx.max()
        if a<kmin:
            c=kmin
            if c-a>=3 or not W[rows[0],a]:
                keep[rows[0]:rows[-1]+1,a:c]=m[rows[0]:rows[-1]+1,a:c]
        if bx>kmax:
            c=kmax
            if bx-c>=3 or not W[rows[0],bx]:
                keep[rows[0]:rows[-1]+1,c+1:bx+1]=m[rows[0]:rows[-1]+1,c+1:bx+1]
        # never change pixels outside the window tiles
        keep[m&~W]=True
    adj=ndi.binary_dilation(keep,structure=np.ones((3,3)))
    region=W&~inner
    out[region]=adj[region]&~keep[region]
    if mode=='quoin':
        hm=nb.all(1)   # full mortar rows
        for y in np.where(hm)[0]:
            row=region[y]&~keep[y]
            out[y,row]=True
    out[inner]=P[inner]
    return out

pieces=[('small barred',2,False),('barred',34,True),('arched',38,True),('gate',26,True),('chapel',30,True)]
modes=[('now',PLAIN,'now'),('A whole bricks',PLAIN,'snap'),('B stone jambs',PLAIN,'quoin'),('C new even bricks',NEW,'snap')]
S=4
cw=48*S; gap=14
img=Image.new('RGB',(len(pieces)*(cw+gap)+gap, len(modes)*(cw+30)+30),(40,40,40))
d=ImageDraw.Draw(img)
for i,(pn,k,tall) in enumerate(pieces):
    d.text((gap+i*(cw+gap),8),pn,fill=(255,255,255))
    for j,(mn,ps,mode) in enumerate(modes):
        o=build(ps,k,tall,mode)
        t=Image.fromarray(np.where(o,0,235).astype(np.uint8)).resize((cw,cw),Image.NEAREST).convert('RGB')
        x=gap+i*(cw+gap); y=30+j*(cw+30)
        img.paste(t,(x,y))
        if i==0: d.text((x,y-12),mn,fill=(255,220,120))
img.save('options.png'); print(img.size)
