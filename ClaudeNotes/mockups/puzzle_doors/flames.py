# Flame colour per level, with the wood and metal recoloured to suit (Alex, 2026-12-30).
# Row 1: only the flame recoloured. Row 2: wood and metal tinted toward the flame. Row 3: one darker brown for all.
from PIL import Image, ImageDraw, ImageFilter
import numpy as np
R='../../../Assets/Sprites/'
S=3
torch=Image.open(R+'props/torch.png').convert('RGBA').crop((0,0,32,32))
anim=Image.open(R+'32_rogues/animated-tiles.png').convert('RGBA')
braz=anim.crop((0,32,32,64)); lamp=anim.crop((0,224,32,256))
wall=Image.open(R+'1-bit/dungeon/wall_sheet.png').convert('L')
CORE=(250,250,130); OUT1=(251,155,114); OUT2=(225,123,80)
WOOD1=(168,65,17); WOOD2=(129,38,17)
MET=[(59,105,131),(23,57,74),(71,33,56),(116,143,147),(50,60,57)]
F={'orange':[CORE,OUT1,OUT2],'eerie blue':[(210,235,255),(110,150,255),(70,100,230)],
   'hellish red':[(255,190,150),(230,60,50),(180,30,40)],'ghostly green':[(215,255,215),(120,230,150),(70,180,110)]}
TINT={'orange':[WOOD1,WOOD2]+MET,
 'eerie blue':[(92,62,70),(62,42,52)]+MET,
 'hellish red':[(84,36,30),(56,22,22),(64,56,62),(36,30,36),(52,26,32),(104,94,100),(44,40,42)],
 'ghostly green':[(60,78,46),(40,54,32),(58,104,90),(26,58,50),(40,50,42),(118,148,128),(44,58,50)]}
DARK=[(78,46,30),(52,30,22)]+MET
def recol(im,m):
    a=np.array(im); out=a.copy()
    for s,d in m.items():
        k=(a[...,0]==s[0])&(a[...,1]==s[1])&(a[...,2]==s[2])&(a[...,3]>0); out[k,:3]=d
    return Image.fromarray(out)
def strip(w,h):
    t=np.array(wall)[-32:]; tile=np.tile(t,(h//32+1,w//16+1))[:h,:w]
    rgb=np.where(tile[...,None]>128,np.array([200,194,182]),np.array([0,0,0])).astype(np.uint8)
    return Image.fromarray(rgb).convert('RGBA')
cw=260; ch=130
rows=[('flame only',None),('wood + metal tinted',TINT),('one darker brown',DARK)]
POS=[(torch,0,4),(braz,82,34),(lamp,164,0)]
img=Image.new('RGBA',(40+cw*4,40+(ch+30)*3),(30,30,30,255)); d=ImageDraw.Draw(img)
for ci,fn in enumerate(F): d.text((40+ci*cw+90,12),fn,fill=(255,220,120))
for ri,(rn,tm) in enumerate(rows):
    y0=40+ri*(ch+30); d.text((40,y0-13),rn,fill=(255,220,120))
    for ci,(fn,fc) in enumerate(F.items()):
        m={CORE:fc[0],OUT1:fc[1],OUT2:fc[2]}
        if tm is not None:
            for s_,t_ in zip([WOOD1,WOOD2]+MET,tm if isinstance(tm,list) else tm[fn]): m[s_]=t_
        base=strip(cw//S+1,ch//S+1).resize(((cw//S+1)*S,(ch//S+1)*S),Image.NEAREST).crop((0,0,cw-10,ch))
        glow=Image.new('RGBA',base.size,(0,0,0,0)); gd=ImageDraw.Draw(glow)
        for sp,x,y in POS:
            cx,cy=x+48,y+40; gd.ellipse([cx-40,cy-40,cx+40,cy+40],fill=fc[1]+(255,))
        g=np.array(glow.filter(ImageFilter.GaussianBlur(16))).astype(float)
        a=np.array(base).astype(float); al=g[...,3:]/255*0.55
        a[...,:3]=a[...,:3]*(1-al)+g[...,:3]*al
        base=Image.fromarray(a.astype(np.uint8))
        for sp,x,y in POS: base.alpha_composite(recol(sp,m).resize((32*S,32*S),Image.NEAREST),(x,y))
        img.alpha_composite(base,(40+ci*cw,y0))
img.save('flames.png'); print(img.size)
