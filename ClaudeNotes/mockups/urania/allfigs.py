# Every constellation in Urania's Mirror (1824), cut from its plate, lined up with the real stars and dithered in the
# game's teal: one PNG each in out/. Mockup, 2026-12-28.
import sys, os, gzip, math, re
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd
from scipy.spatial import cKDTree
HERE=os.path.dirname(os.path.abspath(__file__))
PLATES={
 'Aquarius_Piscis_Australis_Ballon_Aerostatique':['Aqr','PsA'], 'Aries_and_Musca_Borealis':['Ari'], 'Auriga':['Aur'],
 'Bootes_Canes_Venatici_Coma_Berenices_and_Quadrans_Muralis':['Boo','CVn','Com'], 'Camelopardalis_Tarandus_and_Custos_Messium':['Cam'],
 'Cancer':['Cnc'], 'Canis_Major_Lepus_Columba_Noachi_Cela_Sculptoris':['CMa','Lep','Col','Cae'], 'Capricornus':['Cap'],
 'Cassiopeia':['Cas'], 'Cepheus':['Cep'], 'Delphinus_Sagitta_Aquila_and_Antinous':['Del','Sge','Aql'], 'Draco_and_Ursa_Minor':['Dra','UMi'],
 'Gemini':['Gem'], 'Gloria_Frederici_Andromeda_and_Triangula':['And','Tri'], 'Hercules_and_Corona_Borealis':['Her','CrB'],
 'Lacerta_Cygnus_Lyra_Vulpecula_and_Anser':['Lac','Cyg','Lyr','Vul'], 'Leo_Major_and_Leo_Minor':['Leo','LMi'], 'Libra':['Lib'],
 'Lynx_and_Telescopium_Herschilii':['Lyn'], 'Monoceros_Canis_Minor_and_Atelier_Typographique':['Mon','CMi'],
 'Noctua_Corvus_Crater_Sextans_Urani_Hydra_Felis_Lupus_Centaurus_Antlia_Pneumatica_Argo_Navis_and_Pyxis_Nautica':['Crv','Crt','Sex','Hya','Lup','Cen','Ant','Pyx'],
 'Orion':['Ori'], 'Pegasus_and_Equuleus':['Peg','Equ'], 'Perseus':['Per'], 'Pisces':['Psc'],
 'Psalterium_Georgii_Fluvius_Eridanus_Cetus_Officina_Sculptoris_Fornax_Chemica_and_Machina_Electrica':['Eri','Cet','Scl','For'],
 'Sagittarius_and_Corona_Australis_Microscopium_and_Telescopium':['Sgr','CrA','Mic','Tel'], 'Scorpio':['Sco'], 'Taurus':['Tau'],
 'Taurus_Poniatowski_Serpentarius_Scutum_Sobiesky_and_Serpens':['Oph','Sct','Ser'], 'Ursa_Major':['UMa'], 'Virgo':['Vir'],
}
NAMES=dict(Aqr='Aquarius',PsA='Piscis Austrinus',Ari='Aries',Aur='Auriga',Boo='Bootes',CVn='Canes Venatici',Com='Coma Berenices',Cam='Camelopardalis',
 Cnc='Cancer',CMa='Canis Major',Lep='Lepus',Col='Columba',Cae='Caelum',Cap='Capricornus',Cas='Cassiopeia',Cep='Cepheus',Del='Delphinus',Sge='Sagitta',
 Aql='Aquila',Dra='Draco',UMi='Ursa Minor',Gem='Gemini',And='Andromeda',Tri='Triangulum',Her='Hercules',CrB='Corona Borealis',Lac='Lacerta',Cyg='Cygnus',
 Lyr='Lyra',Vul='Vulpecula',Leo='Leo',LMi='Leo Minor',Lib='Libra',Lyn='Lynx',Mon='Monoceros',CMi='Canis Minor',Crv='Corvus',Crt='Crater',Sex='Sextans',
 Hya='Hydra',Lup='Lupus',Cen='Centaurus',Ant='Antlia',Pyx='Pyxis',Ori='Orion',Peg='Pegasus',Equ='Equuleus',Per='Perseus',Psc='Pisces',Eri='Eridanus',
 Cet='Cetus',Scl='Sculptor',For='Fornax',Sgr='Sagittarius',CrA='Corona Australis',Mic='Microscopium',Tel='Telescopium',Sco='Scorpius',Tau='Taurus',
 Oph='Ophiuchus',Sct='Scutum',Ser='Serpens',UMa='Ursa Major',Vir='Virgo')
# ---- catalogue
CAT=[]
for l in gzip.open(os.path.join(HERE,'bsc5.dat.gz'),'rt',encoding='latin1'):
    if len(l)<107 or not l[75:77].strip() or not l[102:107].strip(): continue
    ra=int(l[75:77])+int(l[77:79])/60+float(l[79:83])/3600
    d=int(l[84:86])+int(l[86:88])/60+int(l[88:90])/3600
    if l[83]=='-': d=-d
    CAT.append((l[11:14].strip(), ra*15, d, float(l[102:107])))
def stars_of(abbrs, maglim):
    return [(c,ra,d,m) for c,ra,d,m in CAT if c in abbrs and m<=maglim]
def project(stars, centre=None):
    v=np.array([[math.cos(math.radians(d))*math.cos(math.radians(r)),math.cos(math.radians(d))*math.sin(math.radians(r)),math.sin(math.radians(d))] for _,r,d,_ in stars])
    c=v.mean(0) if centre is None else centre; c=c/np.linalg.norm(c)
    e=np.cross([0,0,1],c); e/=np.linalg.norm(e); n=np.cross(c,e)
    k=v@c
    return np.stack([-(v@e)/k, -(v@n)/k],1), c   # x east-left, y down (image)
# ---- plate
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
PALE=(236,255,246); TEAL=np.array((40,200,170)); DEEP=np.array((18,100,88)); MIDC=(150,230,210)
def markers(L):
    k=max(3,int(round(5*L.shape[1]/1920)))
    core=nd.binary_opening(L<75,structure=np.ones((k,k)))
    lab,n=nd.label(core); out=[]
    for i,sl in enumerate(nd.find_objects(lab),1):
        h=sl[0].stop-sl[0].start; w=sl[1].stop-sl[1].start
        lo=max(3,4*L.shape[1]//1920); hi=70*L.shape[1]//1920
        if lo<=h<=hi and lo<=w<=hi and 0.4<h/w<2.5:
            y,x=nd.center_of_mass(lab[sl]==i); x+=sl[1].start; y+=sl[0].start
            if 0.06*L.shape[1]<x<0.94*L.shape[1] and 0.05*L.shape[0]<y<0.95*L.shape[0]:   # not the card's frame
                out.append((x, y, (lab[sl]==i).sum()))
    return np.array(out)
def ransac(P, mags, M, size):
    tree=cKDTree(M[:,:2])
    bright=np.argsort(mags)[:8]; big=np.argsort(-M[:,2])[:45]
    zP=P[:,0]+1j*P[:,1]; zM=M[:,0]+1j*M[:,1]
    best=(-1,None)
    span=np.ptp(P,0).max()
    tol=32*size/1920
    bigok=M[:,2]>=np.percentile(M[:,2],45)
    w=np.clip(5.5-mags,0.3,5)
    for i in bright:
        for j in bright:
            if i==j: continue
            for k in big:
                for l in big:
                    if k==l: continue
                    a=(zM[l]-zM[k])/(zP[j]-zP[i])
                    if not (0.5*size < abs(a)*span < 1.6*size): continue
                    b=zM[k]-a*zP[i]; q=a*zP+b
                    d,ix=tree.query(np.stack([q.real,q.imag],1)); hit=(d<tol)&(bigok[ix]|(mags>3.0)); s=(hit*w).sum()-0.5*((~hit)*w*(mags<3.5)).sum()
                    if s>best[0]: best=(s,(a,b))
    return best
def refine(P, M, a, b, tol=30):
    tol=tol*M[:,0].max()/1900 if len(M) else tol
    tree=cKDTree(M[:,:2])
    A=np.c_[P, np.ones(len(P))]
    q=a*(P[:,0]+1j*P[:,1])+b; T=np.stack([q.real,q.imag],1)
    for it in range(5):
        d,idx=tree.query(T); ok=d<tol
        if ok.sum()<4: break
        X=A[ok]; Y=M[idx[ok],:2]
        if ok.sum()>=16 and it>=2:   # quadratic: the plate's own projection differs a little
            Q=lambda Z: np.c_[Z[:,0],Z[:,1],np.ones(len(Z)),Z[:,0]**2,Z[:,0]*Z[:,1],Z[:,1]**2]
            C,*_=np.linalg.lstsq(Q(P[ok]),Y,rcond=None); T=Q(P)@C
        else:
            C,*_=np.linalg.lstsq(X,Y,rcond=None); T=A@C
        tol=max(18,tol*0.8)
    d,_=tree.query(T)
    return T, ok.sum(), float(np.median(d[d<40])) if (d<40).any() else 99
def figure_mask(rgb):
    c=rgb.astype(int); chroma=c.max(2)-c.min(2); lum=c.sum(2)
    paper=np.median(c[lum>np.percentile(lum,70)],0)
    m=(chroma>32)|(np.abs(c-paper).sum(2)>70)
    m=nd.binary_opening(m,np.ones((9,9))); m=nd.binary_closing(m,np.ones((15,15)))
    # the card's ruled lines near its edge: rows or columns there with a long unbroken run
    H0,W0=m.shape
    def longrun(r, lim):
        d=np.diff(np.r_[0,r.astype(np.int8),0]); st=np.nonzero(d==1)[0]; en=np.nonzero(d==-1)[0]
        return len(st) and (en-st).max()>lim
    for i in list(range(int(H0*0.12)))+list(range(int(H0*0.88),H0)):
        if longrun(m[i],0.3*W0): m[max(0,i-4):i+5]=False
    for i in list(range(int(W0*0.12)))+list(range(int(W0*0.88),W0)):
        if longrun(m[:,i],0.3*H0): m[:,max(0,i-4):i+5]=False
    # not the card's frame: clear a band round the edge, then drop what still touches it (the frame itself)
    H,W=m.shape; bx,by=int(W*0.045),int(H*0.035)
    m[:by]=0; m[-by:]=0; m[:,:bx]=0; m[:,-bx:]=0
    return m
def fill_small(m):
    holes=nd.binary_fill_holes(m)&~m; hl,n=nd.label(holes)
    if n==0: return m
    sizes=nd.sum(holes,hl,range(1,n+1))
    return m|np.isin(hl,[i+1 for i,s in enumerate(sizes) if s<6000])
def lines_for(name):
    try:
        from skydata import figs
    except Exception: return None
    for f in figs:
        if f[0]==name: return f
    return None
def render_one(rgb, L, mask, T, stars, name, G=160):
    ys,xs=np.nonzero(mask)
    if len(xs)<500: return None
    x0,x1,y0,y1=xs.min(),xs.max(),ys.min(),ys.max()
    span=max(x1-x0,y1-y0); cellpx=span/G; pad=5
    W=int((x1-x0)/cellpx)+2*pad; H=int((y1-y0)/cellpx)+2*pad
    ox,oy=x0-pad*cellpx,y0-pad*cellpx
    Lb=np.asarray(Image.fromarray(L.astype(np.uint8)).filter(ImageFilter.GaussianBlur(cellpx*0.35))).astype(float)
    gy,gx=np.mgrid[0:H,0:W]
    px=np.clip((ox+(gx+.5)*cellpx).astype(int),0,L.shape[1]-1); py=np.clip((oy+(gy+.5)*cellpx).astype(int),0,L.shape[0]-1)
    Lg=Lb[py,px]/255; Mg=mask[py,px]
    # keep only cells mostly inside (sample a few points per cell)
    dark=np.clip((0.92-Lg)/0.7,0,1); bay=B4[gy%4,gx%4]
    edge=Mg&~nd.binary_erosion(Mg)
    img=np.zeros((H,W,3),np.uint8)
    img[Mg&(bay<0.12+0.45*dark)]=DEEP
    img[Mg&(bay<(dark-0.55)*1.6)]=TEAL
    img[edge&(bay<0.6)]=TEAL
    pil=Image.fromarray(img); d=ImageDraw.Draw(pil)
    cell=lambda p:((p[0]-ox)/cellpx,(p[1]-oy)/cellpx)
    def put(x,y,c):
        if 0<=x<W and 0<=y<H: pil.putpixel((x,y),c)
    f=lines_for(name)
    if f is not None:
        # match the game's figure stars to these catalogue stars by position
        from skydata import proj as _p
        idx=[]
        for r,dd,_ in f[1]:
            k=min(range(len(stars)),key=lambda i:((stars[i][1]-r*15)*math.cos(math.radians(dd)))**2+(stars[i][2]-dd)**2)
            idx.append(k)
        for i,j in f[2]:
            (xa,ya),(xb,yb)=cell(T[idx[i]]),cell(T[idx[j]]); n=int(max(abs(xb-xa),abs(yb-ya)))+1
            for t in range(n+1): put(int(round(xa+(xb-xa)*t/n)),int(round(ya+(yb-ya)*t/n)),MIDC)
    for p,(_,_,_,mag) in zip(T,stars):
        cx,cy=cell(p); cx,cy=int(round(cx)),int(round(cy))
        r=2 if mag<1.5 else 1 if mag<3.2 else 0
        for dd in range(-r,r+1): put(cx+dd,cy,PALE); put(cx,cy+dd,PALE)
    return pil
# White (uncoloured) parts of a figure the colour cut misses, added back by hand: plate pixels.
EXTRA={'Leo_Major_and_Leo_Minor':[[(1470,1080),(1580,1090),(1625,1120),(1615,1200),(1585,1245),(1520,1285),(1400,1275),(1405,1160)],
                                  [(1290,500),(1390,495),(1425,560),(1385,625),(1300,605)]]}
def do_plate(fn, abbrs, report):
    img=Image.open(os.path.join(HERE,'plates',fn+'.jpg')).convert('RGB')
    rgb=np.asarray(img); L=np.asarray(img.convert('L')).astype(float)
    M=markers(L)
    allst=stars_of(abbrs,5.0); P,c=project(allst)
    mags=np.array([s[3] for s in allst])
    score,(a,b)=ransac(P,mags,M,max(img.size))
    Pm=P*np.array([-1,1]); sm,(am,bm)=ransac(Pm,mags,M,max(img.size))
    if sm>score: score,a,b,P=sm,am,bm,Pm; print('  mirrored fit for',fn[:30])
    T,n,err=refine(P,M,a,b)
    dbg=img.copy(); dd=ImageDraw.Draw(dbg)
    for (x,y),s_ in zip(T,allst): r=9 if s_[3]<3 else 5; dd.ellipse([x-r,y-r,x+r,y+r],outline=(255,0,0),width=3)
    os.makedirs(os.path.join(HERE,'dbg'),exist_ok=True); dbg.resize((dbg.width//3,dbg.height//3)).save(os.path.join(HERE,'dbg',fn[:30]+'.png'))
    fig=figure_mask(rgb)
    if fn in EXTRA:
        ex=Image.new('L',img.size,0)
        for poly in EXTRA[fn]: ImageDraw.Draw(ex).polygon(poly,fill=1)
        fig=fig|(np.asarray(ex)>0)
    # each constellation owns the figure pixels nearest its own stars (only inside components holding its stars)
    lab,_=nd.label(fig)
    own=np.full(fig.shape,-1)
    dist=[]
    for k,ab in enumerate(abbrs):
        pts=T[[i for i,s in enumerate(allst) if s[0]==ab]]
        seed=np.ones(fig.shape,bool)
        for x,y in pts:
            if 0<=int(y)<fig.shape[0] and 0<=int(x)<fig.shape[1]: seed[int(y),int(x)]=False
        dist.append(nd.distance_transform_edt(seed) if (~seed).any() else np.full(fig.shape,1e9))
    dist=np.array(dist); nearest=dist.argmin(0)
    for k,ab in enumerate(abbrs):
        pts=T[[i for i,s in enumerate(allst) if s[0]==ab and s[3]<=4.0]]
        comps=set()
        for x,y in pts:
            xi,yi=int(x),int(y)
            if 0<=yi<fig.shape[0] and 0<=xi<fig.shape[1]:
                w=lab[max(0,yi-25):yi+25,max(0,xi-25):xi+25]; comps|=set(np.unique(w))
        comps-={0}
        m=np.isin(lab,list(comps))&(nearest==k)
        m=nd.binary_opening(m,np.ones((5,5)))
        if m.any():
            l2,_=nd.label(m); sizes=nd.sum(m,l2,range(1,l2.max()+1)); keep=[i+1 for i,s in enumerate(sizes) if s>=0.05*sizes.max()]
            m=fill_small(np.isin(l2,keep))
        sel=[i for i,s in enumerate(allst) if s[0]==ab and s[3]<=4.6]
        st=[allst[i] for i in sel]; Tk=T[sel]
        out=render_one(rgb,L,m,Tk,st,NAMES[ab])
        report.append((NAMES[ab],fn,score,len(allst),n,err,out is not None))
        if out is None: continue
        sc=max(2,int(480/max(out.size)))
        big=out.resize((out.width*sc,out.height*sc),Image.NEAREST)
        canvas=Image.new('RGB',(big.width,big.height+22)); canvas.paste(big,(0,22)); ImageDraw.Draw(canvas).text((6,5),NAMES[ab],fill=PALE)
        canvas.save(os.path.join(HERE,'out',NAMES[ab].replace(' ','_')+'.png'))
if __name__=='__main__':
    os.makedirs(os.path.join(HERE,'out'),exist_ok=True)
    only=sys.argv[1:]
    report=[]
    for fn,abbrs in PLATES.items():
        if only and not any(o.lower() in fn.lower() for o in only): continue
        do_plate(fn,abbrs,report)
        r=report[-1]; print(fn[:40], [(x[0],x[2],x[4],round(x[5],1)) for x in report if x[1]==fn], flush=True)
