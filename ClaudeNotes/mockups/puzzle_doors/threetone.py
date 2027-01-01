# Three tones (Alex, 2026-12-31): the pack's orange glow pixels stay glow, its yellow flame stays the flame, and a
# small, very bright core (HOT, a new key color) goes inside the flame. Built from the original frames in originals/.
from PIL import Image, ImageDraw, ImageFilter
import numpy as np
O='originals/'
FLAME=(250,250,130); GLOW=(251,155,114); GLOW2=(225,123,80); HOT=(255,255,230)

def frames():
    t=Image.open(O+'torch.png').convert('RGBA'); a=Image.open(O+'animated-tiles.png').convert('RGBA')
    return {'torch':[t.crop((i*32,0,i*32+32,32)) for i in range(6)],
            'brazier':[a.crop((i*32,32,i*32+32,64)) for i in range(6)],
            'lamp':[a.crop((i*32,224,i*32+32,256)) for i in range(4)]}

def is_c(a,c): return (a[...,0]==c[0])&(a[...,1]==c[1])&(a[...,2]==c[2])&(a[...,3]>0)

def hot_core(im, share=0.3, down=0, taper=False):
    a=np.array(im); f=is_c(a,FLAME)
    if not f.any(): return im
    d=np.zeros(f.shape,int); cur=f.copy(); k=0
    while cur.any():
        k+=1; d[cur]=k
        sh=np.zeros_like(cur); sh[1:-1,1:-1]=cur[1:-1,1:-1]&cur[:-2,1:-1]&cur[2:,1:-1]&cur[1:-1,:-2]&cur[1:-1,2:]; cur=sh
    ys,xs=np.nonzero(f); top,bot=ys.min(),ys.max()
    low=(np.arange(f.shape[0])[:,None] >= top+(bot-top)*0.3)
    depth=2; core=(d>=depth)&low
    while core.sum()>share*f.sum() and depth<8: depth+=1; core=(d>=depth)&low
    if not core.any():
        y=bot-1 if bot-1>=top else bot; xx=xs[ys==y]; core[y,int(np.round(xx.mean()))]=True
    for x in np.nonzero(core.any(axis=0))[0]:
        y=np.nonzero(core[:,x])[0].max()
        for k in range(1,down+1):
            if y+k<f.shape[0] and f[y+k,x]: core[y+k,x]=True
    # the bottom row's two end pixels go back to flame, so the core tapers (brazier; Alex, 2026-12-31)
    if taper and core.any():
        y=np.nonzero(core.any(axis=1))[0].max(); xs_=np.nonzero(core[y])[0]
        if len(xs_)>=3: core[y,xs_.min()]=False; core[y,xs_.max()]=False
    # at least two pixels: add the flame pixel straight above the lowest one (Alex, 2026-12-31)
    if core.sum()==1:
        y,x=[int(v) for v in np.argwhere(core)[0]]
        if y-1>=0 and f[y-1,x]: core[y-1,x]=True
    out=a.copy(); out[core,:3]=HOT
    return Image.fromarray(out)

def tt(kind, im):
    if kind=='lamp': return hot_core(im, share=0.15)   # a few pixels (Alex, 2026-12-31)
    return hot_core(im, down=3 if kind=='brazier' else 0, taper=kind=='brazier')

# per look: flame, glow, glow dark, hot core (what EnvironmentPalette will use)
LOOK={'orange':[(250,250,130),(251,155,114),(225,123,80),(255,255,230)],
      'eerie blue':[(110,160,255),(60,90,230),(40,60,180),(215,235,255)],
      'hellish red':[(255,130,90),(215,45,40),(150,25,35),(255,228,205)],
      'ghostly green':[(140,235,165),(60,180,100),(35,130,75),(228,255,232)]}

if __name__=='__main__':
    import flames as F0
    fr=frames(); S=3
    def recol(im,fn):
        fc=LOOK[fn]; m={FLAME:fc[0],GLOW:fc[1],GLOW2:fc[2],HOT:fc[3]}
        for s_,t_ in zip([F0.WOOD1,F0.WOOD2]+F0.MET,F0.TINT[fn]): m[s_]=t_
        return F0.recol(im,m)
    cw=260; ch=130
    img=Image.new('RGBA',(40+cw*4,40+(ch+30)+190),(30,30,30,255)); d=ImageDraw.Draw(img)
    for ci,fn in enumerate(LOOK): d.text((40+ci*cw+90,12),fn,fill=(255,220,120))
    POS=[('torch',0,4),('brazier',82,34),('lamp',164,0)]
    y0=40
    for ci,fn in enumerate(LOOK):
        fc=LOOK[fn]
        base=F0.strip(cw//S+1,ch//S+1).resize(((cw//S+1)*S,(ch//S+1)*S),Image.NEAREST).crop((0,0,cw-10,ch))
        glow=Image.new('RGBA',base.size,(0,0,0,0)); gd=ImageDraw.Draw(glow)
        for k,x,y in POS: gd.ellipse([x+8,y,x+88,y+80],fill=fc[1]+(255,))
        g=np.array(glow.filter(ImageFilter.GaussianBlur(16))).astype(float); a=np.array(base).astype(float); al=g[...,3:]/255*0.55
        a[...,:3]=a[...,:3]*(1-al)+g[...,:3]*al; base=Image.fromarray(a.astype(np.uint8))
        for k,x,y in POS: base.alpha_composite(recol(tt(k,fr[k][0]),fn).resize((96,96),Image.NEAREST),(x,y))
        img.alpha_composite(base,(40+ci*cw,y0))
    y0=40+ch+30; d.text((40,y0-13),'every frame (orange, then eerie blue)',fill=(255,220,120))
    for row,fn in enumerate(['orange','eerie blue']):
        x=40
        for k in ['torch','brazier','lamp']:
            for i in range(len(fr[k])):
                tile=Image.new('RGBA',(32,32),(0,0,0,255)); tile.alpha_composite(recol(tt(k,fr[k][i]),fn))
                img.alpha_composite(tile.crop((4,0,28,32)).resize((48,64),Image.NEAREST),(x,y0+row*80)); x+=50
            x+=10
    img.save('threetone.png'); print(img.size)
