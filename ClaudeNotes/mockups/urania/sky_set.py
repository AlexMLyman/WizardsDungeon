# One consistent set in the Orion/Cassiopeia style: stars joined by thin dithered bands, no figure fill.
# Real constellations from the catalogue, zodiac signs as a few stars each, and made-up figures as plain star
# patterns. Mockup, 2026-12-28.
import sys, os, math, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image, ImageDraw
import iconic, skydata
from iconic import Fig, arc
W_BAND=6
def build(name, pts, lines, strays=3):
    g=Fig(name); g.boost=0.5; r=np.random.default_rng(zlib.crc32(name.encode()))
    pts=[(x+r.uniform(-1.5,1.5), y+r.uniform(-1.5,1.5), m) for x,y,m in pts]
    for a,b in lines: g.dm.line(g.P([pts[a][:2],pts[b][:2]]),fill=255,width=int(W_BAND*K))
    for x,y,_ in pts: g.ell(x,y,W_BAND/2+1,W_BAND/2+1)
    for x,y,m in pts: g.star(x,y,m)
    g.lines=list(lines); g.nfig=len(pts)
    for _ in range(strays):   # a few faint unconnected stars, as on a real chart
        g.star(r.uniform(8,122), r.uniform(8,122), 4.4)
    return g
K=iconic.K
def chain(*ids): return list(zip(ids,ids[1:]))
def real(name, abbr, names, lines, strays=2):
    full=[n+' '+abbr for n in names.split()]
    st=[skydata.cat[n.replace(' ','')] for n in full]; P=skydata.proj(st)
    xs=[p[0] for p in P]; ys=[-p[1] for p in P]; span=max(max(xs)-min(xs),max(ys)-min(ys)); sc=108/span
    cx=(max(xs)+min(xs))/2; cy=(max(ys)+min(ys))/2
    pts=[(65+(x-cx)*sc,65+(y-cy)*sc,m) for x,y,(_,_,m) in zip(xs,ys,st)]
    nm=names.split(); ln=[(nm.index(a),nm.index(b)) for a,b in lines]
    g=build(name,pts,ln,strays)
    return g
REAL=[
 real('Orion','Ori','Alp Gam Lam Del Eps Zet Kap Bet Mu Xi Nu Pi3 Pi2 Pi1 Pi4 Pi5',
      [('Lam','Alp'),('Lam','Gam'),('Alp','Zet'),('Gam','Del'),('Del','Eps'),('Eps','Zet'),('Zet','Kap'),('Del','Bet'),('Alp','Mu'),('Mu','Xi'),('Xi','Nu'),('Gam','Pi3'),('Pi3','Pi2'),('Pi2','Pi1'),('Pi3','Pi4'),('Pi4','Pi5')]),
 real('Cassiopeia','Cas','Eps Del Gam Alp Bet',[('Eps','Del'),('Del','Gam'),('Gam','Alp'),('Alp','Bet')]),
 real('Big Dipper','UMa','Alp Bet Gam Del Eps Zet Eta',[('Eta','Zet'),('Zet','Eps'),('Eps','Del'),('Del','Alp'),('Alp','Bet'),('Bet','Gam'),('Gam','Del')]),
 real('Cygnus','Cyg','Alp Gam Eta Bet Del Eps',[('Alp','Gam'),('Gam','Eta'),('Eta','Bet'),('Del','Gam'),('Gam','Eps')]),
 real('Leo','Leo','Eps Mu Zet Gam Eta Alp The Del Bet',[('Eps','Mu'),('Mu','Zet'),('Zet','Gam'),('Gam','Eta'),('Eta','Alp'),('Alp','The'),('The','Bet'),('Bet','Del'),('Del','Gam')]),
 real('Scorpius','Sco','Del Pi Bet Sig Alp Tau Eps Mu1 Zet2 Eta The Iot1 Kap Lam',
      [('Pi','Del'),('Del','Bet'),('Del','Sig'),('Sig','Alp'),('Alp','Tau'),('Tau','Eps'),('Eps','Mu1'),('Mu1','Zet2'),('Zet2','Eta'),('Eta','The'),('The','Iot1'),('Iot1','Kap'),('Kap','Lam')]),
]
# ---- zodiac signs, toned down: a handful of stars each, straight lines
def zod(name, groups):
    pts=[]; lines=[]
    for g,closed in groups:
        base=len(pts); pts+= [iconic.nudge((x,y),name)+(m,) for x,y,m in g]
        ids=list(range(base,base+len(g))); lines+=chain(*ids)+([(ids[-1],ids[0])] if closed else [])
    return build(name+' (sign)',pts,lines)
def ring(cx,cy,r,n,a0,mags):
    return [(cx+r*math.cos(math.radians(a0+360*k/n)), cy-r*math.sin(math.radians(a0+360*k/n)), mags[k%len(mags)]) for k in range(n)]
ZOD=[
 zod('Aries',[([(32,64,3),(30,40,3.5),(48,28,2.5),(65,52,2.2),(82,28,3),(100,40,3.5),(98,64,3.2)],False),([(65,52,2.2),(65,84,3.8),(65,116,3)],False)]),
 zod('Taurus',[([(26,22,2.5),(44,48,3.6),(65,58,3)],False),([(65,58,3),(86,48,3.8),(104,24,3)],False),(ring(65,88,24,5,90,[3,3.6,2.4,3.6,3.2]),True)]),
 zod('Leo',[([(46,90,3),(42,58,3.6),(52,30,3),(74,22,2.2),(90,40,3.4),(84,76,3.6),(94,104,3),(112,98,3.8)],False),(ring(34,98,13,4,10,[3,3.8,2.6,3.8]),True)]),
 zod('Scorpio',[([(16,108,3.2),(16,46,3),(30,32,3.8),(42,46,2.6),(42,108,3.6)],False),([(42,46,2.6),(54,32,3.8),(66,46,3),(66,100,3.4),(84,114,3.2),(106,96,2.4)],False),([(94,96,3.8),(106,96,2.4),(106,108,3.8)],False)]),
 zod('Pisces',[([(28,18,3),(46,42,3.6),(50,66,2.6),(46,90,3.6),(28,114,3)],False),([(102,18,3.2),(84,42,3.6),(80,66,2.6),(84,90,3.6),(102,114,3)],False),([(50,66,2.6),(80,66,2.6)],False)]),
 zod('Cancer',[(ring(38,46,10,3,90,[3.6,3.6,3.6]),True),([(48,40,3),(78,28,2.6),(108,46,3.2)],False),(ring(92,84,10,3,270,[3.6,3.6,3.6]),True),([(82,90,3),(52,102,2.6),(22,84,3.2)],False)]),
]
# ---- made-up figures as plain star patterns
def fig(name, pts, lines): return build(name,pts,lines)
rk=ring(36,36,20,5,100,[2.6,3.4,3,3.6,3.2])
MADE=[
 fig('Key', rk+[(52,52,3),(78,78,3.6),(106,106,2.4),(114,94,3.6),(104,86,3.8),(92,92,3.4),(98,80,3.8)],
     chain(0,1,2,3,4,0)+[(4,5)]+chain(5,6,7)+chain(7,8,9)+chain(6,10,11)),
 fig('Owl',[(42,16,3.2),(52,40,1.2),(65,54,3.4),(78,40,1.2),(88,16,3.2),(38,78,3),(92,78,3),(52,112,3.6),(78,112,3.6)],
     chain(0,1,2,3,4)+chain(1,5,7,8,6,3)),
 fig('Hourglass',[(30,14,3),(100,14,3.2),(65,64,2.4),(30,116,3.2),(100,116,3),(65,100,1.4)],
     [(0,1),(0,2),(1,2),(2,3),(2,4),(3,4)]),
 fig("Wizard's Hat",[(98,12,2.6),(76,30,3.4),(56,58,3.6),(82,62,3.6),(46,92,3),(92,94,3),(14,104,3.4),(118,106,3.2),(66,96,1.6)],
     chain(0,1,2,4,6)+chain(1,3,5,7)+[(4,8),(8,5)]),
 fig('Sword',[(16,114,3.4),(28,102,3.6),(22,84,3.2),(46,106,3.2),(38,92,3),(62,68,3.6),(86,44,3.2),(112,16,1.8)],
     chain(0,1,4,5,6,7)+[(2,4),(4,3)]),
 fig('Eye',[(12,66,3),(38,44,3.4),(65,38,3),(92,44,3.4),(118,66,3),(92,86,3.6),(65,92,3.2),(38,86,3.6),(65,65,0.9)],
     chain(0,1,2,3,4,5,6,7,0)),
 fig('Crescent Moon',[(70,10,3),(40,22,3.4),(20,52,2.6),(22,84,3.2),(44,110,3.4),(76,120,3),(58,92,3.8),(48,64,3.6),(56,36,3.8)],
     chain(0,1,2,3,4,5,6,7,8,0)),
 fig('Flask',[(56,10,3.6),(74,10,3.6),(58,40,3.2),(72,40,3.4),(32,66,3),(98,66,3.2),(26,100,3.4),(104,100,3),(50,120,3.6),(80,120,3.4)],
     chain(0,2,4,6,8,9,7,5,3,1)+[(0,1)]),
 fig('Serpent',[(10,92,3.6),(26,70,3.2),(44,84,3.4),(56,104,3),(74,92,3.6),(84,64,3),(96,42,3.4),(112,30,2.2),(122,40,3.4),(114,18,3.6)],
     chain(0,1,2,3,4,5,6,7,8)+[(7,9)]),
 fig('Bat',[(58,36,3.6),(72,36,3.6),(65,50,1.6),(48,50,3.2),(82,50,3.2),(8,34,2.8),(122,40,3),(22,70,3.6),(38,62,3.8),(52,76,3.6),(108,72,3.6),(93,62,3.8),(78,76,3.6),(65,86,3.4)],
     [(0,2),(1,2),(2,3),(2,4),(3,5),(4,6)]+chain(5,7,8,9,13)+chain(6,10,11,12,13)+[(2,13)]),
 fig('Raven',[(66,24,3.6),(65,36,2.2),(65,60,3),(65,88,3.4),(55,104,3.6),(77,102,3.6),(38,46,3),(8,30,2.6),(34,66,3.8),(93,44,3.2),(122,22,2.8),(98,64,3.8)],
     chain(0,1,2,3,4)+[(3,5)]+chain(1,6,7,8,2)+chain(1,9,10,11,2)),
]
def csharp(figs):
    # The Sky[] for Constellation.cs: flat positions (x right, y up, in tenths of the sheet's cells), brightness 0-2, lines.
    out=[]
    for g in figs:
        st=g.stars[:g.nfig]
        def b(m): return 2 if m<1.8 else 1 if m<3.2 else 0
        sv=', '.join('new Vector3(%.1ff, %.1ff, %d)'%(x/10,-y/10,b(m)) for x,y,m in st)
        ln=', '.join('%d, %d'%(a,c) for a,c in g.lines)
        out.append('        new Sky { name = "%s", stars = new[] { %s },\n            lines = new[] { %s } },'%(g.name,sv,ln))
    return '\n'.join(out)
if __name__=='__main__':
    open('sky_set_cs.txt','w').write(csharp(REAL+ZOD+MADE))
    T=230; rows=[('Familiar sky',REAL),('Zodiac signs',ZOD),("Wizard's sky",MADE)]
    cols=max(len(r) for _,r in rows)
    sheet=Image.new('RGB',(cols*(T+8)+20,len(rows)*(T+52)+10)); d=ImageDraw.Draw(sheet); y=10
    os.makedirs('sky_set',exist_ok=True)
    for title,figs in rows:
        d.text((12,y),title.upper(),fill=(150,230,210)); y+=18
        for k,g in enumerate(figs):
            im=g.render(); im.save('sky_set/'+g.name.replace(' ','_').replace("'",'')+'.png')
            big=im.resize((T,T),Image.NEAREST); x=12+k*(T+8); sheet.paste(big,(x,y)); d.text((x,y+T+3),g.name.replace(' (sign)',''),fill=(236,255,246))
        y+=T+34
    sheet.save('../constellation_sky_set.png'); print(sheet.size)
