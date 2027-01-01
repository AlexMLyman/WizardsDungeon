# Hand-designed mockups: each window is a clean shape; bricks are fitted to it by rule.
import numpy as np
from PIL import Image, ImageDraw
SHEET='../../../../Assets/Sprites/1-bit/dungeon/wall_sheet.png'
im=np.array(Image.open(SHEET).convert('L'))<128
Ht=im.shape[0]
def tile(r): return im[Ht-16*(r+1):Ht-16*r].copy()

# ---- brick walls as course lists: (row0,row1, joints) over a 48-wide canvas, wrap 16
def old_courses(h):   # current pattern, h tiles high, v alternates by layer from bottom
    out=[]
    for L in range(h):
        v=L%2; y0=16*(h-1-L); t=tile(v)
        rows=[y for y in range(16) if not t[y].all()]
        # group consecutive rows
        g=[]; 
        for y in rows:
            if g and y==g[-1][-1]+1: g[-1].append(y)
            else: g.append([y])
        for grp in g:
            j=[x for x in range(16) if t[grp[0],x]]
            out.append((y0+grp[0],y0+grp[-1],j))
    return out
def even_courses(h):  # 3-px bricks, 1-px mortar, 8-wide running bond
    out=[]
    for c in range(4*h):
        out.append((4*c,4*c+2,[7,15] if c%2==0 else [3,11]))
    return out

def wall(courses,h):
    a=np.ones((16*h,48),bool)
    for y0,y1,j in courses:
        a[y0:y1+1]=False
        for x in range(48):
            if x%16 in j: a[y0:y1+1,x]=True
    return a

def fit(courses,h,hole,minb=3,quoin=False,halo=0):
    """hole: bool mask of the window incl. its own black outline. Bricks touching it
    (grown by halo) are cut back to a joint; leftover bits under minb px are dropped
    and become surround. The cut joint is drawn black, and so is the edge of the surround."""
    H=16*h; a=wall(courses,h)
    zone=hole.copy()
    if halo:
        from scipy import ndimage as ndi
        zone=ndi.binary_dilation(hole,iterations=halo)
    sur=np.zeros_like(hole)
    for y0,y1,j in courses:
        rows=slice(y0,y1+1)
        occ=zone[rows].any(0)
        if not occ.any(): continue
        xs=np.where(occ)[0]; L,R=xs.min(),xs.max()
        # joints in canvas coords
        J=sorted(x for x in range(48) if x%16 in j)
        # left: last brick run ending before L
        # find brick that contains/straddles L-1
        cutL=L
        # brick start = previous joint+1
        starts=[jx for jx in J if jx<cutL]
        s=(max(starts)+1) if starts else 0
        if cutL-s<minb and starts:  # sliver: drop to previous joint
            cutL=max(starts)
        cutR=R
        ends=[jx for jx in J if jx>cutR]
        e=(min(ends)-1) if ends else 47
        if e-cutR<minb and ends: cutR=min(ends)
        # only the window's own tile (cols 16-31) can change
        if cutL<15: cutL=15
        if cutL==15 and 15 not in J: cutL=16
        if cutR>32: cutR=32
        if cutR==32 and 32 not in J: cutR=31
        a[rows,cutL+1:cutR]=False      # surround white
        sur[rows,cutL+1:cutR]=True
        a[rows,cutL]=True; a[rows,cutR]=True
    # mortar rows crossing the surround: keep them only for quoins, else open them
    mort=[y for y in range(H) if all(not(c[0]<=y<=c[1]) for c in courses)]
    for y in mort:
        above=sur[y-1] if y>0 else np.zeros(48,bool)
        below=sur[y+1] if y<H-1 else np.zeros(48,bool)
        both=above&below
        if not quoin: a[y,both]=False; sur[y,both]=True
    # outline where surround meets bricks vertically (top/bottom of surround)
    for y in mort:
        above=sur[y-1] if y>0 else np.zeros(48,bool)
        below=sur[y+1] if y<H-1 else np.zeros(48,bool)
        a[y,above^below]=True
    from scipy import ndimage as ndi
    inner=ndi.binary_erosion(hole)
    a[inner]=WIN[inner]
    if quoin=='frame': a[hole&~inner]=True
    return a

def rect_window(h, x0,x1,y0,y1, kind='barred'):
    """window drawn into a 48 x 16h canvas: black outline, 1 px white frame, black glass, white bars."""
    global WIN
    H=16*h; m=np.zeros((H,48),bool); w=np.zeros((H,48),bool)
    m[y0:y1+1,x0:x1+1]=True
    w[y0:y1+1,x0:x1+1]=True                    # outline
    w[y0+1:y1,x0+1:x1]=False                   # white frame
    w[y0+2:y1-1,x0+2:x1-1]=True                # glass
    if kind=='barred':
        cx=(x0+x1)//2
        w[y0+3:y1-2,cx:cx+1]=False; w[y0+3:y1-2,cx+1:cx+2]=False
        cy=(y0+y1)//2; w[cy,x0+3:x1-2]=False
    WIN=w; return m
WIN=None

def arch_window(h,x0,x1,y0,y1):
    global WIN
    H=16*h; m=np.zeros((H,48),bool); w=np.zeros((H,48),bool)
    r=(x1-x0)/2; cx=(x0+x1)/2
    for y in range(y0,y1+1):
        for x in range(x0,x1+1):
            if y<y0+r:
                dy=(y0+r)-y-0.5; dx=x-cx
                if dx*dx+dy*dy>(r+0.3)**2: continue
            m[y,x]=True
    from scipy import ndimage as ndi
    e1=ndi.binary_erosion(m); e2=ndi.binary_erosion(e1)
    w=m&~e1 | e2
    cx2=int(cx); w[y0+4:y1-2,cx2]=False; w[(y0+y1)//2+1,x0+3:x1-2]=False
    WIN=w; return m

S=5
def show(a): 
    return Image.fromarray(np.where(a,0,235).astype(np.uint8)).resize((a.shape[1]*S,a.shape[0]*S),Image.NEAREST).convert('RGB')
