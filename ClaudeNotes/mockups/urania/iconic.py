# Invented constellations for the amulet special: wizard things and zodiac glyphs, drawn in code and dithered the
# same way as the Urania's Mirror figures. Mockup, 2026-12-28.
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math, numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
PALE=(236,255,246); TEAL=(40,200,170); DEEP=(18,100,88); MIDC=(150,230,210)
N=130; K=6   # cells across, hi-res factor
class Fig:
    def __init__(s, name):
        s.name=name; s.m=Image.new('L',(N*K,N*K),0); s.i=Image.new('L',(N*K,N*K),0)
        s.engrave=False; s.boost=0; s.dm=ImageDraw.Draw(s.m); s.di=ImageDraw.Draw(s.i); s.stars=[]; s.lines=[]
    P=staticmethod(lambda pts:[(x*K,y*K) for x,y in pts])
    def poly(s,pts,v=255): s.dm.polygon(s.P(pts),fill=v)
    def ell(s,cx,cy,rx,ry,v=255): s.dm.ellipse([(cx-rx)*K,(cy-ry)*K,(cx+rx)*K,(cy+ry)*K],fill=v)
    def stroke(s,pts,w,v=255):
        s.dm.line(s.P(pts),fill=v,width=int(w*K),joint='curve')
        for x,y in (pts[0],pts[-1]): s.ell(x,y,w/2,w/2,v)
    def ink(s,pts,w=1.5,v=255): s.di.line(s.P(pts),fill=v,width=int(w*K))
    def inkpoly(s,pts,v): s.di.polygon(s.P(pts),fill=v)
    def star(s,x,y,mag=3): s.stars.append((x,y,mag)); return len(s.stars)-1
    def chain(s,ids,closed=False):
        for a,b in zip(ids,ids[1:]+(ids[:1] if closed else [])): s.lines.append((a,b))
    def render(s, shade=(0.3,0.2)):
        m=np.asarray(s.m.resize((N,N),Image.BOX)).astype(float)/255>0.5
        ink=np.asarray(s.i.filter(ImageFilter.GaussianBlur(K*0.6)).resize((N,N),Image.BOX)).astype(float)/255
        gy,gx=np.mgrid[0:N,0:N]
        if s.engrave:
            sh=m&~np.roll(np.roll(m,-3,0),-3,1)                       # cells whose lower-right neighbour is outside: shadow edge
            band=np.asarray(Image.fromarray((sh*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.2))).astype(float)/255
            dist=nd.distance_transform_edt(m); core=np.clip(dist/max(dist.max(),1),0,1)
            rng=np.random.default_rng(len(s.name))
            noise=np.asarray(Image.fromarray((rng.random((N//6+1,N//6+1))*255).astype(np.uint8)).resize((N,N),Image.BICUBIC)).astype(float)/255
            dark=0.38+1.6*band+0.25*(1-core)-0.18*core+0.18*(noise-0.5)+0.6*ink
        else:
            dark=0.42+shade[0]*(gx/N-0.5)+shade[1]*(gy/N-0.5)+0.75*ink   # light from the upper left, engraving lines darker
        dark=np.clip(dark,0,1); bay=B4[gy%4,gx%4]
        edge=m&~nd.binary_erosion(m)
        img=np.zeros((N,N,3),np.uint8)
        img[m&(bay<0.12+0.45*dark)]=DEEP; img[m&(bay<(dark-0.55)*1.6)]=TEAL; img[edge&(bay<0.6)]=TEAL
        pil=Image.fromarray(img)
        def put(x,y,c):
            if 0<=x<N and 0<=y<N: pil.putpixel((x,y),c)
        for a,b in s.lines:
            (xa,ya,_),(xb,yb,_)=s.stars[a],s.stars[b]; n=int(max(abs(xb-xa),abs(yb-ya)))+1
            for t in range(n+1): put(int(round(xa+(xb-xa)*t/n)),int(round(ya+(yb-ya)*t/n)),MIDC)
        for x,y,mag in s.stars:
            mag-=s.boost
            r=3 if mag<0.8 else 2 if mag<1.8 else 1 if mag<3.4 else 0; x,y=int(round(x)),int(round(y))
            if r>=2:
                for dx,dy in ((1,1),(1,-1),(-1,1),(-1,-1)): put(x+dx,y+dy,MIDC)
            for d in range(-r,r+1): put(x+d,y,PALE); put(x,y+d,PALE)
        return pil
def arc(cx,cy,r,a0,a1,n=24):   # degrees, y up
    return [(cx+r*math.cos(math.radians(a0+(a1-a0)*t/n)), cy-r*math.sin(math.radians(a0+(a1-a0)*t/n))) for t in range(n+1)]
def cr(pts,n=8):               # Catmull-Rom through the points
    p=[pts[0]]+pts+[pts[-1]]; out=[]
    for i in range(1,len(p)-2):
        for t in np.linspace(0,1,n,endpoint=False):
            out.append(tuple(0.5*((2*p[i][k])+(-p[i-1][k]+p[i+1][k])*t+(2*p[i-1][k]-5*p[i][k]+4*p[i+1][k]-p[i+2][k])*t*t+(-p[i-1][k]+3*p[i][k]-3*p[i+1][k]+p[i+2][k])*t**3) for k in (0,1)))
    return out+[pts[-1]]
W=[]
# ---- wizard things
f=Fig("Wizard's Hat")
f.poly([(30,100),(100,100),(80,58),(74,32),(96,12),(66,24),(54,52)]); f.ell(65,103,54,13)
f.ink([(36,90),(95,90)],6,170); f.ink([(66,25),(58,52),(44,92)],1.5,200); f.ink([(16,106),(65,116),(114,106)],1.5,200)
a=f.star(96,12,1.2); b=f.star(70,30,3); c=f.star(52,60,3.5); d=f.star(80,60,3.5); e=f.star(12,104,2.5); g=f.star(118,104,2.5); h=f.star(65,116,3); f.star(65,90,1.4)
f.chain([a,b]); f.chain([b,c]); f.chain([b,d]); f.chain([c,e]); f.chain([d,g]); f.chain([e,h,g]); W.append(f)
f=Fig("Staff")
f.stroke([(30,124),(80,32)],6); f.ell(92,18,12,12)
f.stroke(cr([(80,34),(72,22),(76,8)]),4); f.stroke(cr([(82,36),(100,36),(110,24)]),4)
for t in np.linspace(0.15,0.8,6): x,y=30+50*t,124-92*t; f.ink([(x-4,y-1),(x+4,y+3)],2,220)
f.ink(arc(92,18,8,100,200,8),2,90)
a=f.star(30,124,3); b=f.star(46,95,4); c=f.star(63,63,3.5); d=f.star(80,32,2.5); e=f.star(92,18,0.8); g=f.star(76,7,3); h=f.star(111,23,3)
f.chain([a,b,c,d]); f.chain([d,g]); f.chain([d,h]); W.append(f)
f=Fig("Open Book")
L=[(8,42)]+cr([(8,42),(36,40),(64,52)])+[(64,110)]+cr([(64,110),(36,98),(8,98)]); f.poly(L)
R=cr([(64,52),(92,40),(122,42)])+[(122,98)]+cr([(122,98),(92,98),(64,110)]); f.poly(R)
f.ink([(64,52),(64,110)],2,255)
for k in range(6):
    y=56+k*8; f.ink([(16,y-4+k*0.2),(56,y+4)],1.2,170); f.ink([(72,y+4),(114,y-4)],1.2,170)
a=f.star(8,42,3); b=f.star(64,52,2.5); c=f.star(122,42,3); d=f.star(122,98,3.5); e=f.star(64,110,2.5); g=f.star(8,98,3.5); f.star(65,22,1.0); f.star(52,14,4); f.star(80,12,4)
f.chain([a,b,c,d,e,g],True); f.chain([b,e]); W.append(f)
f=Fig("Skull")
f.ell(65,54,40,38); f.poly([(40,74),(90,74),(86,108),(44,108)])
f.ell(50,62,10,11,0); f.ell(80,62,10,11,0); f.poly([(65,72),(59,86),(71,86)],0)
for x in (52,58,65,72,78): f.ink([(x,94),(x,108)],1.5,255)
f.ink([(44,94),(86,94)],1.5,200)
a=f.star(65,16,2.5); b=f.star(27,50,3); c=f.star(103,50,3); d=f.star(44,108,3.5); e=f.star(86,108,3.5); f.star(50,62,1.0); f.star(80,62,1.0)
f.chain([a,b,d,e,c],True); W.append(f)
f=Fig("Key")
import cmath
rot=cmath.exp(1j*math.radians(-35)); C0=65+65j
R_=lambda pts:[((complex(x,y)-C0)*rot+C0).real for x,y in pts], 
def rp(pts): return [(((complex(x,y)-C0)*rot+C0).real,((complex(x,y)-C0)*rot+C0).imag) for x,y in pts]
f.dm.ellipse([0,0,1,1]); 
f.poly(rp(arc(26,65,22,0,360,40))); f.poly(rp(arc(26,65,10,0,360,30)),0)
f.poly(rp([(46,60),(122,60),(122,70),(46,70)])); f.poly(rp([(100,70),(108,70),(108,88),(100,88)])); f.poly(rp([(112,70),(120,70),(120,82),(112,82)]))
f.ink(rp(arc(26,65,16,30,150,10)),1.5,200)
pts=rp([(4,65),(26,43),(26,87),(48,65),(104,65),(122,65),(104,88),(118,82)])
a,b,c,d,e,g,h,i=[f.star(x,y,m) for (x,y),m in zip(pts,[3,3.5,3.5,2.5,4,3,3,3.5])]
f.chain([a,b,d,c],True); f.chain([d,e,g]); f.chain([e,h]); f.chain([g,i]); W.append(f)
f=Fig("Potion")
f.ell(65,82,34,34); f.poly([(56,26),(74,26),(74,52),(56,52)]); f.poly([(52,21),(78,21),(78,28),(52,28)]); f.poly([(58,8),(72,8),(72,21),(58,21)])
f.inkpoly(cr([(31,84),(48,78),(65,84),(82,78),(99,84)])+[(99,116),(31,116)],140)
f.ink(cr([(31,84),(48,78),(65,84),(82,78),(99,84)]),1.5,255)
for x,y,r in ((58,98,4),(74,92,3),(66,106,2.5)): f.ell(x,y,r,r,0)
a=f.star(65,8,3); b=f.star(52,24,3.5); c=f.star(78,24,3.5); d=f.star(42,58,3); e=f.star(88,58,3); g=f.star(38,104,3); h=f.star(92,104,3); i=f.star(65,116,2.5); f.star(58,98,1.0)
f.chain([a,b]); f.chain([a,c]); f.chain([b,d,g,i,h,e,c]); W.append(f)
f=Fig("Crescent Moon")
f.ell(62,65,52,52); f.ell(88,50,46,46,0)
f.ink(arc(62,65,46,120,250,16),1.5,200)
def cpt(c,r,a): return (c[0]+r*math.cos(a), c[1]+r*math.sin(a))   # image coords, a in radians
A,RA,Bc,RB=(62,65),52,(88,50),46
dx,dy=Bc[0]-A[0],Bc[1]-A[1]; dd=math.hypot(dx,dy); aa=(RA*RA-RB*RB+dd*dd)/(2*dd); hh=math.sqrt(RA*RA-aa*aa)
mx,my=A[0]+aa*dx/dd,A[1]+aa*dy/dd
H1=(mx+hh*dy/dd,my-hh*dx/dd); H2=(mx-hh*dy/dd,my+hh*dx/dd)
def arcpts(c,r,p,q,through,n):
    a0=math.atan2(p[1]-c[1],p[0]-c[0]); a1=math.atan2(q[1]-c[1],q[0]-c[0]); t=math.atan2(through[1]-c[1],through[0]-c[0])
    sweep=(a1-a0)%(2*math.pi)
    if not ((t-a0)%(2*math.pi)<sweep): sweep-=2*math.pi
    return [cpt(c,r,a0+sweep*k/(n-1)) for k in range(n)]
o=arcpts(A,RA,H1,H2,(A[0]-RA,A[1]),6)
ids=[f.star(x,y,m) for (x,y),m in zip(o,[3,3.5,2.5,3,3.5,3])]
inn=arcpts(Bc,RB,H2,H1,(Bc[0]-RB,Bc[1]),5)[1:-1]
ids2=[f.star(x,y,4) for x,y in inn]
f.chain(ids+ids2,True); f.star(110,96,1.2); W.append(f)
# ---- zodiac glyphs
Z=[]
def nudge(p, name):   # a smooth, gentle warp, different per glyph: breaks the symmetry without kinking curves
    import zlib; r=np.random.default_rng(zlib.crc32(name.encode()))
    ph=r.uniform(0,6.3,4); sh=r.uniform(-0.08,0.08); sc=r.uniform(0.9,1.1)
    x,y=p[0]-65,p[1]-65
    x,y=x*sc+sh*y, y/sc
    return (65+x+4*math.sin(y*0.045+ph[0]), 65+y+4*math.sin(x*0.05+ph[1]))
def glyph(name, strokes, w=9):
    g=Fig(name); g.engrave=True; g.boost=1.1
    for pts,keys,closed in strokes:
        pts=[nudge(p,name) for p in pts]
        line=cr(pts+(pts[:1] if closed else []),10)
        g.dm.line(g.P(line),fill=255,width=int(w*K),joint='curve')
        if not closed:
            for x,y in (line[0],line[-1]): g.ell(x,y,w/2,w/2)
        ids=[g.star(*pts[k],m) for k,m in keys]
        g.chain(ids,closed)
    Z.append(g)
# ---- the same glyphs drawn like Orion and Cassiopeia: thin bands between stars, no brush stroke
Z2=[]
def glyph_lines(name, strokes, w=6):
    g=Fig(name+' (lines)'); g.engrave=True; g.boost=0.6; idx={}
    for pts,keys,closed in strokes:
        pts=[nudge(p,name) for p in pts]; km=dict(keys)
        ids=[]
        for k,p in enumerate(pts):
            key=(round(p[0]),round(p[1]))
            if key not in idx: idx[key]=g.star(p[0],p[1],km.get(k,4.2))
            ids.append(idx[key])
        g.chain(ids,closed)
    for a,b in g.lines:
        (xa,ya,_),(xb,yb,_)=g.stars[a],g.stars[b]; g.dm.line(g.P([(xa,ya),(xb,yb)]),fill=255,width=int(w*K))
    for x,y,_ in g.stars: g.ell(x,y,w/2+1,w/2+1)
    Z2.append(g)
_glyph=glyph
def glyph(name, strokes, w=9):
    _glyph(name, strokes, w); glyph_lines(name, strokes)
glyph("Aries", [([(65,118),(65,90),(65,58)],[(0,3),(1,4),(2,2.5)],False),
                ([(65,58),(62,36),(46,28),(30,38),(30,58),(38,70)],[(0,2.5),(2,3),(3,3.5),(5,3)],False),
                ([(65,58),(68,36),(84,28),(100,38),(100,58),(92,70)],[(0,2.5),(2,3),(3,3.5),(5,3)],False)])
glyph("Taurus", [(arc(65,86,26,90,450,8)[:-1],[(k,m) for k,m in zip(range(8),[3,3.5,3,3.5,2.5,3.5,3,3.5])],True),
                 ([(28,30),(38,48),(52,58),(65,60),(78,58),(92,48),(102,30)],[(0,2.5),(2,3.5),(4,3.5),(6,2.5)],False)])
glyph("Leo", [(arc(32,92,15,0,360,8)[:-1],[(0,3),(2,3.5),(4,2.5),(6,3.5)],True),
              ([(46,86),(42,60),(48,34),(66,22),(84,28),(90,48),(84,72),(82,94),(92,108),(108,108),(114,96)],[(0,3),(2,3.5),(3,2.5),(5,3),(7,3.5),(9,3),(10,3.5)],False)])
glyph("Cancer", [(arc(36,46,11,90,450,6)[:-1],[(0,3.5),(2,4),(4,3.5)],True),
                 ([(36,35),(58,26),(84,28),(104,40),(112,52)],[(0,3.5),(2,2.5),(4,3)],False),
                 (arc(94,84,11,270,630,6)[:-1],[(0,3.5),(2,4),(4,3.5)],True),
                 ([(94,95),(72,104),(46,102),(26,90),(18,78)],[(0,3.5),(2,2.5),(4,3)],False)])
glyph("Scorpio", [([(14,104),(14,60),(18,40),(30,34),(40,44),(40,104)],[(0,3),(2,3.5),(3,2.5),(5,3)],False),
                  ([(40,48),(46,36),(56,34),(64,46),(64,96),(70,110),(86,114),(104,98)],[(2,3),(3,3.5),(5,3.5),(6,3),(7,2)],False),
                  ([(92,96),(104,96),(104,108)],[(0,3.5),(2,3.5)],False)], 8)
glyph("Pisces", [([(26,16),(44,40),(48,65),(44,90),(26,114)],[(0,3),(1,3.5),(2,2.5),(3,3.5),(4,3)],False),
                 ([(104,16),(86,40),(82,65),(86,90),(104,114)],[(0,3),(1,3.5),(2,2.5),(3,3.5),(4,3)],False),
                 ([(48,65),(65,65),(82,65)],[(1,4)],False)])
# ---- familiar real constellations drawn as star patterns (catalogue positions), banded like the glyphs
R=[]
def realfig(name, names, lines, w=6):
    import skydata
    st=[skydata.cat[n.replace(' ','')] for n in names]; P=skydata.proj(st)
    xs=[p[0] for p in P]; ys=[-p[1] for p in P]; span=max(max(xs)-min(xs),max(ys)-min(ys))
    sc=108/span; cx=(max(xs)+min(xs))/2; cy=(max(ys)+min(ys))/2
    pts=[(65+(x-cx)*sc,65+(y-cy)*sc) for x,y in zip(xs,ys)]
    g=Fig(name)
    for a,b in lines:
        i,j=names.index(a),names.index(b); g.dm.line(g.P([pts[i],pts[j]]),fill=255,width=int(w*K))
    for x,y in pts: g.ell(x,y,w/2+1,w/2+1)
    for (x,y),(_,_,m) in zip(pts,st): g.star(x,y,m)
    for a,b in lines: g.lines.append((names.index(a),names.index(b)))
    R.append(g)
O=lambda s:[x+' Ori' for x in s.split()]
on=O('Alp Gam Lam Del Eps Zet Kap Bet Mu Xi Nu Pi3 Pi2 Pi1 Pi4 Pi5')
realfig('Orion',on,[(a+' Ori',b+' Ori') for a,b in [('Lam','Alp'),('Lam','Gam'),('Alp','Zet'),('Gam','Del'),('Del','Eps'),('Eps','Zet'),('Zet','Kap'),('Del','Bet'),
   ('Alp','Mu'),('Mu','Xi'),('Xi','Nu'),('Gam','Pi3'),('Pi3','Pi2'),('Pi2','Pi1'),('Pi3','Pi4'),('Pi4','Pi5')]])
cn=[x+' Cas' for x in 'Eps Del Gam Alp Bet'.split()]
realfig('Cassiopeia',cn,list(zip(cn,cn[1:])))
# glyph stars: link the key stars of each stroke in order (glyph() already chains them); join stroke ends that meet
if __name__=='__main__':
    import os
    os.makedirs('iconic',exist_ok=True)
    for f in W+Z+R+Z2:
        im=f.render(); im.save('iconic/'+f.name.replace(' ','_').replace("'",'')+'.png')
    print([f.name for f in W+Z+R])
