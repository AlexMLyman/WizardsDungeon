import sys; sys.path.insert(0,'.')
import numpy as np, math
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd
from fit import fit
B4=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
PALE=np.array((236,255,246)); TEAL=np.array((40,200,170)); DEEP=np.array((18,100,88)); MIDC=(150,230,210)
def figure_mask(rgb, seeds, cut=None):
    hsv=np.asarray(Image.fromarray(rgb).convert('HSV')).astype(float)
    L=np.asarray(Image.fromarray(rgb).convert('L')).astype(float)
    c=rgb.astype(int); chroma=c.max(2)-c.min(2)
    lum=c.sum(2); paper=np.median(c[lum>np.percentile(lum,70)],0)
    m=(chroma>32)|(np.abs(c-paper).sum(2)>70)
    m=nd.binary_opening(m,np.ones((9,9)))
    m=nd.binary_closing(m,np.ones((15,15)))
    if cut is not None: m&=~cut
    lab,_=nd.label(m); keep=set()
    for x,y in seeds:
        w=lab[max(0,int(y)-25):int(y)+25,max(0,int(x)-25):int(x)+25]; keep|=set(np.unique(w))
    keep-={0}
    m=np.isin(lab,list(keep)); holes=nd.binary_fill_holes(m)&~m
    hl,_=nd.label(holes); sizes=nd.sum(holes,hl,range(1,hl.max()+1))
    small=np.isin(hl,[i+1 for i,s in enumerate(sizes) if s<6000])
    return m|small
def render(name, figname, guess, G, cutpoly=None, ink=False):
    a,b,P=fit(name,figname,guess)
    plate=Image.open(name+'.jpg').convert('RGB'); rgb=np.asarray(plate)
    cut=None
    if cutpoly:
        c=Image.new('L',plate.size,0); ImageDraw.Draw(c).polygon(cutpoly,fill=1); cut=np.asarray(c)>0
    z=a*(P[:,0]+1j*P[:,1])+b
    M=figure_mask(rgb,[(q.real,q.imag) for q in z],cut)
    ys,xs=np.nonzero(M); x0,x1,y0,y1=xs.min(),xs.max(),ys.min(),ys.max()
    # grid over the figure's box (plate pixels), square cells
    span=max(x1-x0,y1-y0); cellpx=span/G; pad=4
    W=int((x1-x0)/cellpx)+2*pad; H=int((y1-y0)/cellpx)+2*pad
    ox,oy=x0-pad*cellpx,y0-pad*cellpx
    small=plate.resize((int(plate.width/cellpx),int(plate.height/cellpx)),Image.LANCZOS)
    L=np.asarray(plate.convert('L').filter(ImageFilter.GaussianBlur(cellpx*0.35))).astype(float)
    gy,gx=np.mgrid[0:H,0:W]; px=np.clip((ox+(gx+.5)*cellpx).astype(int),0,plate.width-1); py=np.clip((oy+(gy+.5)*cellpx).astype(int),0,plate.height-1)
    Lg=L[py,px]/255; Mg=M[py,px]
    dark=np.clip((0.92-Lg)/0.7,0,1)
    bay=B4[gy%4,gx%4]
    edge=Mg&~nd.binary_erosion(Mg)
    img=np.zeros((H,W,3),np.uint8)
    if ink:
        img[Mg&(bay<0.10+0.25*dark)]=DEEP
        img[Mg&(bay<(dark-0.35)*2.2)]=TEAL
    else:
        img[Mg&(bay<0.12+0.45*dark)]=DEEP
        img[Mg&(bay<(dark-0.55)*1.6)]=TEAL
    img[edge&(bay<0.6)]=TEAL
    pil=Image.fromarray(img); d=ImageDraw.Draw(pil)
    cells=[((q.real-ox)/cellpx,(q.imag-oy)/cellpx) for q in z]
    f=[x for x in __import__('skydata').figs if x[0]==figname][0]
    for i,j in f[2]:
        (xa,ya),(xb,yb)=cells[i],cells[j]; n=int(max(abs(xb-xa),abs(yb-ya)))+1
        for t in range(n+1):
            pil.putpixel((int(round(xa+(xb-xa)*t/n)),int(round(ya+(yb-ya)*t/n))),MIDC)
    for (cx,cy),(_,_,mag) in zip(cells,f[1]):
        r=2 if mag<1.5 else 1 if mag<3 else 0; cx,cy=int(round(cx)),int(round(cy))
        for dd in range(-r,r+1): pil.putpixel((cx+dd,cy),tuple(PALE)); pil.putpixel((cx,cy+dd),tuple(PALE))
    return pil
if __name__=='__main__':
    LEO=('leo','Leo',{0:(1196,1736),6:(562,1378),7:(230,1526),2:(1080,1406)})
    leo_minor_cut=[(560,300),(1640,300),(1640,840),(1440,880),(1280,910),(1180,960),(1090,1060),(940,1300),(560,1300)]
    SCO=('scorpio','Scorpius',{0:(984,1410),1:(1394,1116),6:(780,1906)})
    from PIL import ImageDraw as D
    tiles=[]
    for args,cut in ((LEO,leo_minor_cut),(SCO,None)):
        for G,ink in ((96,False),(160,False),(160,True)):
            im=render(*args,G,cut,ink); tiles.append((im,'%s, %d dots across%s'%(args[1],G,', engraving lines' if ink else '')))
    sc=3; Wt=max(t.width for t,_ in tiles)*sc; Ht=max(t.height for t,_ in tiles)*sc+24
    sheet=Image.new('RGB',(Wt*3,Ht*2),(0,0,0)); d=D.Draw(sheet)
    for k,(t,lab) in enumerate(tiles):
        x,y=(k%3)*Wt,(k//3)*Ht; s3=sc if '160' in lab else sc*160//96
        big=t.resize((t.width*s3,t.height*s3),Image.NEAREST)
        sheet.paste(big,(x+(Wt-big.width)//2,y+24+(Ht-24-big.height)//2)); d.text((x+8,y+6),lab,fill=(236,255,246))
    sheet.save('urania_dither.png'); print(sheet.size)
