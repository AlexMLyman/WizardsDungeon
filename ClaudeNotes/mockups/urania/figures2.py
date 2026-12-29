# The made-up "wizard's sky" figures, cut from public-domain engravings (sources/, see README) and dithered the same
# way as the Urania's Mirror figures. Pass 1 renders each figure with a cell grid so stars can be placed. Mockup, 2026-12-28.
import sys, os, math, json
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd
HERE=os.path.dirname(os.path.abspath(__file__))
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
PALE=(236,255,246); TEAL=(40,200,170); DEEP=(18,100,88); MIDC=(150,230,210)
G=130
def load(n): return Image.open(os.path.join(HERE,'sources',n)).convert('RGB')
def keep_big(m, frac=0.15):
    lab,n=nd.label(m)
    if n==0: return m
    sz=nd.sum(m,lab,range(1,n+1)); return np.isin(lab,[i+1 for i,s in enumerate(sz) if s>=frac*sz.max()])
def fill_small(m, maxhole):
    holes=nd.binary_fill_holes(m)&~m; hl,n=nd.label(holes)
    if n==0: return m
    sz=nd.sum(holes,hl,range(1,n+1)); return m|np.isin(hl,[i+1 for i,v in enumerate(sz) if v<maxhole])
def ink_mask(rgb, thr=150, close=9, frac=0.15, blur=0, maxhole=None):
    im=Image.fromarray(rgb).convert('L')
    if blur: im=im.filter(ImageFilter.GaussianBlur(blur))
    L=np.asarray(im).astype(float)
    m=L<thr; m=nd.binary_closing(m,np.ones((close,close)))
    m=nd.binary_fill_holes(m) if maxhole is None else fill_small(m,maxhole)
    m=nd.binary_opening(m,np.ones((3,3)))
    return keep_big(m,frac)
def color_mask(rgb, dist=60, close=7):
    c=rgb.astype(int); lum=c.sum(2); paper=np.median(c[lum>np.percentile(lum,75)],0)
    m=np.abs(c-paper).sum(2)>dist; m=nd.binary_closing(m,np.ones((close,close))); m=nd.binary_fill_holes(m); m=nd.binary_opening(m,np.ones((3,3)))
    return keep_big(m)
def poly_mask(size, poly, box):
    im=Image.new('L',size,0); ImageDraw.Draw(im).polygon([(x-box[0],y-box[1]) for x,y in poly],fill=1); return np.asarray(im)>0
FIGS={
 'Dragon':   dict(src='dragon.jpg', box=(0,90,1053,500), mask='ink', thr=222, close=13, blur=2.5, gain=1.7,
                  cut=[(480,60),(1053,60),(1053,95),(480,95)]),
 'Dragon2':  dict(src='dragon2.jpg', box=(40,140,1060,670), mask='density', thr=170, rad=6, dens=0.10, maxhole=2500, gain=1.2),
 'Flask':    dict(src='vessels.jpg', box=(355,325,512,512), mask='poly', gain=1.5, poly=[(424,333),(452,333),(455,370),(475,390),(495,415),(505,445),(505,475),(495,495),(470,505),(400,505),(375,495),(365,470),(368,440),(380,410),(398,390),(418,372)]),
 'Skull':    dict(src='skulls.jpg', box=(845,120,1190,492), mask='poly', gain=1.25, poly=[(850,330),(855,280),(875,220),(905,170),(950,140),(1000,128),(1060,132),(1110,150),(1145,180),(1165,230),(1170,290),
                  (1180,320),(1185,345),(1172,365),(1180,385),(1182,410),(1178,440),(1170,460),(1165,482),(1130,488),(1080,485),(1040,470),(1010,445),(985,420),(960,405),(920,395),(880,380),(855,360)]),
 'Owl':      dict(src='owl.jpg', box=(60,20,630,860), mask='color', dist=70, gain=0.75),
 'Key':      dict(src='keys.jpg', box=(100,70,222,282), mask='ink', thr=140, close=7, maxhole=300),
 'Retort':   dict(src='vessels.jpg', box=(270,540,480,725), mask='poly', poly=[(283,557),(300,553),(330,560),(360,568),(390,580),(415,595),(437,615),(452,640),(460,665),(456,690),(440,707),(410,716),(380,714),(358,703),(348,685),(346,660),(350,635),(358,618),(345,608),(320,595),(300,583),(286,573)]),
 'Moon':     dict(src='sunmoon.png', box=(195,30,330,295), mask='poly', poly=[(205,48),(230,40),(260,50),(290,70),(310,100),(320,130),(322,165),(318,200),(308,230),(290,255),(265,275),(235,285),(205,285),(240,278),(258,262),(250,240),(250,205),(240,195),(228,180),(240,165),(235,150),(240,140),(238,115),(245,95),(240,68),(225,55)]),
 'Ouroboros':dict(src='ouroboros.jpg', box=(0,0,625,621), mask='chroma', chroma=45),
}
def figure(name):
    f=FIGS[name]; img=load(f['src']).crop(f['box']); rgb=np.asarray(img)
    if f['mask']=='ink': m=ink_mask(rgb,f['thr'],f['close'],blur=f.get('blur',0),maxhole=f.get('maxhole'))
    elif f['mask']=='color': m=color_mask(rgb,f['dist'])
    elif f['mask']=='density':   # engraved areas are dense with lines; paper with stray specks is not
        L=np.asarray(img.convert('L')).astype(float); ink=((L<f['thr'])*255).astype(np.uint8)
        dens=np.asarray(Image.fromarray(ink).filter(ImageFilter.GaussianBlur(f['rad']))).astype(float)/255
        m=dens>f['dens']; m=nd.binary_closing(m,np.ones((7,7))); m=fill_small(m,f.get('maxhole',3000)); m=nd.binary_opening(m,np.ones((5,5))); m=keep_big(m,0.1)
    elif f['mask']=='poly': m=poly_mask(img.size,f['poly'],f['box'])
    elif f['mask']=='chroma':
        c=rgb.astype(int); R,Gc,B=c[...,0],c[...,1],c[...,2]
        m=((R-Gc>75)&(R-B>60))|((Gc>R-2)&(Gc-B>8)); m=nd.binary_opening(m,np.ones((3,3))); m=nd.binary_closing(m,np.ones((9,9))); m=fill_small(m,2000); m=keep_big(m)
    if 'cut' in f: m&=~poly_mask(img.size,f['cut'],f['box'])
    return img, rgb, m
def render(name, stars=(), lines=()):
    img,rgb,m=figure(name)
    ys,xs=np.nonzero(m); x0,x1,y0,y1=xs.min(),xs.max(),ys.min(),ys.max()
    span=max(x1-x0,y1-y0); cell=span/(G-10); pad=5
    W=int((x1-x0)/cell)+2*pad; H=int((y1-y0)/cell)+2*pad; ox,oy=x0-pad*cell,y0-pad*cell
    L=np.asarray(img.convert('L')).astype(float); c=np.asarray(img).astype(int)
    paper=np.median(L[~nd.binary_dilation(m,np.ones((15,15)))]) if (~m).any() else 230
    L=np.clip(L/paper*0.95*255,0,255)
    Lb=np.asarray(Image.fromarray(L.astype(np.uint8)).filter(ImageFilter.GaussianBlur(cell*0.35))).astype(float)
    gy,gx=np.mgrid[0:H,0:W]
    px=np.clip((ox+(gx+.5)*cell).astype(int),0,L.shape[1]-1); py=np.clip((oy+(gy+.5)*cell).astype(int),0,L.shape[0]-1)
    inside=(ox+(gx+.5)*cell>=0)&(ox+(gx+.5)*cell<L.shape[1])&(oy+(gy+.5)*cell>=0)&(oy+(gy+.5)*cell<L.shape[0])
    Lg=Lb[py,px]/255; Mg=m[py,px]&inside
    dark=np.clip((0.92-Lg)/0.7*FIGS[name].get('gain',1.0),0,1); bay=B4[gy%4,gx%4]; edge=Mg&~nd.binary_erosion(Mg)
    out=np.zeros((H,W,3),np.uint8)
    out[Mg&(bay<0.12+0.45*dark)]=DEEP; out[Mg&(bay<(dark-0.55)*1.6)]=TEAL; out[edge&(bay<0.6)]=TEAL
    pil=Image.fromarray(out)
    def put(x,y,col):
        if 0<=x<W and 0<=y<H: pil.putpixel((x,y),col)
    bx,by=FIGS[name]['box'][:2]
    stars=[((x-bx-ox)/cell,(y-by-oy)/cell,mg) for x,y,mg in stars]
    for a,b in lines:
        (xa,ya,_),(xb,yb,_)=stars[a],stars[b]; n=int(max(abs(xb-xa),abs(yb-ya)))+1
        for t in range(n+1): put(int(round(xa+(xb-xa)*t/n)),int(round(ya+(yb-ya)*t/n)),MIDC)
    for x,y,mag in stars:
        r=3 if mag<0.8 else 2 if mag<1.8 else 1 if mag<3.4 else 0; x,y=int(round(x)),int(round(y))
        if r>=2:
            for dx,dy in ((1,1),(1,-1),(-1,1),(-1,-1)): put(x+dx,y+dy,MIDC)
        for d in range(-r,r+1): put(x+d,y,PALE); put(x,y+d,PALE)
    return pil
def gridded(pil, sc=4):
    big=pil.resize((pil.width*sc,pil.height*sc),Image.NEAREST); d=ImageDraw.Draw(big)
    for x in range(0,pil.width,10):
        d.line([(x*sc,0),(x*sc,big.height)],fill=(120,40,40)); d.text((x*sc+2,2),str(x),fill=(255,120,120))
    for y in range(0,pil.height,10):
        d.line([(0,y*sc),(big.width,y*sc)],fill=(120,40,40)); d.text((2,y*sc+2),str(y),fill=(255,120,120))
    return big
def chain(*ids): return list(zip(ids,ids[1:]))
STARS={   # name -> (stars [(x, y, magnitude)] in source pixels, lines)
 'Dragon': ([(311,257,3.5),(100,154,3),(54,236,3.5),(164,386,3),(400,371,2.5),(607,429,3),(821,471,3.5),(893,300,3),(914,143,2),(1011,121,3),(1000,236,3.5),(843,139,4),
             (486,250,3.5),(582,132,2.5),(671,139,3),(736,171,3),(739,246,3.5),(930,170,0.6)],
            chain(0,1,2,3,4,5,6)+chain(4,7,8,9)+chain(8,11)+chain(9,10)+chain(4,12,13,14,15,16)),
 'Dragon2':([(58,158,3),(54,265,3.5),(250,177,3.5),(154,208,0.7),(135,346,3),(208,531,3),(231,569,3.5),(231,631,3.5),(462,538,3),
             (304,208,3.5),(342,154,3),(446,154,2.5),(573,177,3),(642,238,3.5),(500,331,3),(692,400,3),(846,492,3.5),(1023,538,3),(1023,362,3),(892,385,3.5),(923,208,3),(1000,165,3.5),(1046,254,4)],
            chain(1,0,3,2)+chain(1,4,5,6)+chain(5,8,7)+chain(8,15,16,17,18,19,20,21,22)+chain(14,9,10,11,12,13,14)),
 'Flask':  ([(424,335,3.5),(452,335,3.5),(398,390,3),(475,390,3),(366,455,2.5),(505,455,3),(395,503,3.5),(480,503,3.5),(436,462,1.0)],
            chain(1,0,2,4,6,7,5,3,1)),
 'Skull':  ([(1000,128,3),(1110,150,3.5),(1168,300,3),(1182,385,3.5),(1176,440,3.5),(1150,482,3),(1000,450,3.5),(870,370,3),(855,260,3.5),(1100,330,0.5)],
            chain(0,1,2,3,4,5,6,7,8,0)),
 'Key':    ([(163,73,1.6),(208,97,3.5),(211,150,3),(115,150,3),(117,93,3.5),(140,172,3.5),(139,268,2.5),(150,238,4),(197,238,3),(197,266,3.5)],
            chain(0,1,2,5,3,4,0)+chain(5,6)+chain(7,8,9,6)),
 'Moon':   ([(215,42,3.5),(275,55,3),(312,110,3.5),(320,165,2.5),(305,225,3.5),(265,272,3),(210,285,3.5),(243,80,4),(252,147,0.8),(233,175,3.5),(250,213,4)],
            chain(0,1,2,3,4,5,6)+chain(6,10,9,7,0)),
 'Owl':    ([(262,35,3),(548,48,3),(335,160,0.6),(435,158,0.6),(375,215,3.5),(150,430,3),(595,410,3),(210,845,3.5),(470,845,3.5)],
            chain(0,2,4,3,1)+chain(2,5,7)+chain(3,6,8)+chain(7,8)),
 'Retort': ([(285,562,3),(350,570,3.5),(420,598,3),(458,660,3),(410,715,3.5),(348,680,3),(355,615,3.5),(400,660,1.0)],
            chain(0,1,2,3,4,5,6,1)),
 'Ouroboros': ([(305+245*math.cos(math.radians(a)),315-245*math.sin(math.radians(a)),m) for a,m in zip((40,0,-40,-90,-140,180,140),(3,2.5,3.5,3,3.5,2.5,3))]
               +[(253,63,0.8),(120,83,3),(240,7,3.5)],
               chain(7,0,1,2,3,4,5,6,8)+chain(8,7,9)),
}
if __name__=='__main__':
    out=sys.argv[1]; os.makedirs(out,exist_ok=True)
    for n in (sys.argv[2:] or FIGS):
        st,ln=STARS.get(n,((),()))
        im=render(n,st,ln); im.save(os.path.join(out,n+'.png'))
        if '--grid' in os.environ.get('FIGARGS',''): gridded(im).save(os.path.join(out,n+'_grid.png'))
        print(n,im.size)
