exec(open('mock.py').read())
S=2
bg=Image.open('background.png').convert('RGBA').resize((1920,1080),0)
BR=(206,199,181);BK=(12,12,14);
cols=[('Staff',(220,50,52)),('Amulet',(176,84,148)),('Book',(226,178,72)),('Flame',(40,220,240))]
icons=[staff,it(1,16),it(5,21),it(6,10)]
def clean(full=False):
    im=bg.copy();d=ImageDraw.Draw(im)
    d.rectangle((60,950,230,1060),fill=(0,0,0));d.rectangle((1725,950,1900,1060),fill=(0,0,0))
    return im
P4=5
def bar(im,x,y,n,frac,col,h=5,seg=2,px=P4):
    """chunky bar: n cells of seg px, with a brick-coloured frame"""
    d=ImageDraw.Draw(im);w=n*(seg+1)+1
    d.rectangle((x,y,x+(w+2)*px-1,y+(h+4)*px-1),fill=BR);d.rectangle((x+px,y+px,x+(w+1)*px-1,y+(h+3)*px-1),fill=BK)
    dk=tuple(int(c*.25) for c in col);hi=tuple(min(255,int(c*.6+255*.4)) for c in col)
    for i in range(n):
        on=i<round(n*frac);xx=x+(2+i*(seg+1))*px
        d.rectangle((xx,y+2*px,xx+seg*px-1,y+(h+2)*px-1),fill=col if on else dk)
        if on:d.rectangle((xx,y+2*px,xx+seg*px-1,y+3*px-1),fill=hi)
    return (w+2)*px
def slots(im,x,y,heat,sel=0,sc=3,px=4):
    d=ImageDraw.Draw(im);w=26
    for i,ic in enumerate(icons):
        c=cols[i][1];xx=x+i*(w*px+12);b=c if i==sel else tuple(int(v*.45) for v in BR)
        d.rectangle((xx,y,xx+w*px-1,y+w*px-1),fill=b);d.rectangle((xx+px,y+px,xx+w*px-1-px,y+w*px-1-px),fill=BK)
        q=up(ic,sc);
        if heat[i]>=1:
            r_,g_,b_,a_=q.split();f=lambda v:int(v*.35);q=Image.merge('RGBA',(r_.point(f),g_.point(f),b_.point(f),a_))
        im.alpha_composite(q,(xx+(w*px-q.width)//2,y+(w*px-q.height)//2))
        yy=y+w*px+4;d.rectangle((xx,yy,xx+w*px-1,yy+15),fill=BK)
        if i==0:continue
        d.rectangle((xx+4,yy+4,xx+4+int((w*px-8)*heat[i]),yy+11),fill=c)
        if heat[i]>=1:
            d.rectangle((xx+4,yy+4,xx+w*px-5,yy+11),fill=(255,255,255))
def cross(im,col,frac):
    d=ImageDraw.Draw(im);cx,cy=960,540
    d.rectangle((cx-15,cy-15,cx+15,cy+15),fill=None)
    for a in((-3,-12,3,-3),(-3,3,3,12),(-12,-3,12,3)):d.rectangle((cx+a[0],cy+a[1],cx+a[2],cy+a[3]),fill=BR)
    n=8;px=4;x=cx-(n*3)*px//2;y=cy+34
    d.rectangle((x-px,y-px,x+n*3*px,y+2*px+px-1),fill=BK)
    for i in range(n):d.rectangle((x+i*3*px,y,x+i*3*px+2*px-1,y+2*px-1),fill=col if i<round(n*frac) else tuple(int(v*.25) for v in col))
RED,BLU,STL=(204,36,44),(56,110,226),(150,168,190)
heart=tint(K(39,10),RED)
def potion(im,x,y,n,s=3):
    for i in range(3):
        q=up(it(1,19),s)
        if i>=n:q=tint(it(1,19),(50,50,56));q=up(q,s)
        im.alpha_composite(q,(x+i*int(17*s),y))
def weaponswap(im):
    # show the book in hand instead of the staff? keep the staff frame, simple
    return im
# ---- 1: corners
a=clean();cross(a,cols[2][1],.6)
a.alpha_composite(up(it(1,11),2.5),(30,868));a.alpha_composite(up(heart,4),(38,966))
bar(a,112,886,16,.45,STL);bar(a,112,970,20,.64,RED,h=8)
x=1920-30-(16*3+3)*P4
bar(a,x-10,970,16,.7,BLU,h=8);a.alpha_composite(up(it(0,19),2.6),(x-90,960))
slots(a,960-(4*104+36)//2,930,[0,.3,.6,1],2)
potion(a,x-30,860,2)
# ---- 2: status bar
b=clean();H=176;d=ImageDraw.Draw(b);y=1080-H
d.rectangle((0,y,1920,1080),fill=(0,0,0))
for xx in range(0,1920,96):
    for k in range(2):
        t=up(Image.open(P+'1-bit/colored-transparent_packed.png').convert('RGBA').crop((10*16,17*16,11*16,18*16)),6) if 0 else None
d.rectangle((0,y,1920,y+7),fill=BR);d.rectangle((0,y+12,1920,y+15),fill=(90,87,80))
cross(b,cols[2][1],.6)
yy=y+36
b.alpha_composite(up(it(1,11),2),(24,yy-2));b.alpha_composite(up(heart,4),(24,yy+62))
bar(b,100,yy,16,.45,STL,h=5);bar(b,100,yy+62,20,.64,RED,h=8)
# wizard portrait
face=rog.crop((1*32+6,4*32,1*32+24,4*32+17));q=up(face,9)
fx=960-84;d.rectangle((fx-12,y+16,fx+q.width+12,1080),fill=BR);d.rectangle((fx-4,y+24,fx+q.width+4,1080),fill=(26,26,34));b.alpha_composite(q,(fx,1080-q.height))
slots(b,480,yy-10+4,[0,.3,.6,1],2,sc=2.8,px=3) if 0 else None
def slots2(im,x,y):
    slots(im,x,y,[0,.3,.6,1],2,sc=2.8,px=4)
slots2(b,1100,yy-8)
bar(b,1920-24-(13*3+3)*P4,yy+62,13,.7,BLU,h=8);b.alpha_composite(up(it(0,19),2.2),(1920-24-(13*3+3)*P4-64,yy+56))
potion(b,1920-24-190,yy-28,2,2.6)
o=Image.new('RGBA',(1920,2*1080+180),(22,22,26,255));d=ImageDraw.Draw(o);f=font('alagard.ttf',52)
d.text((30,18),'1. Corners: more room to see',font=f,fill=(255,255,255));o.alpha_composite(a,(0,84))
d.text((30,1080+108),'2. Classic status bar, with a wizard who gets more beaten up',font=f,fill=(255,255,255));o.alpha_composite(b,(0,1080+180))
o.convert('RGB').resize((1280,1560),Image.LANCZOS).save('hud_looks.png')
