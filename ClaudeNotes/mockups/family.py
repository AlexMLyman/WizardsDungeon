exec(open('mock.py').read())
X='1-bit/colored-transparent_packed_Extracted/colored-transparent_packed_%d.png'
T=lambda n:Image.open(P+X%n).convert('RGBA')
def white(im):return tint(im,(255,255,255))
red,blue,yel,cyan=(255,80,50),(70,200,255),(255,225,90),(60,235,205)
hits=[K(28,12),K(29,12),K(30,12)]
def mix(c,t):return tuple(int(a+(255-a)*t) for a in c)
def dim(c,t):return tuple(int(a*t) for a in c)
def halo(im,x,y,r,c,a=90):
    h=Image.new('RGBA',im.size);q=ImageDraw.Draw(h)
    for i,k in enumerate((1,.72,.45)):q.ellipse((x-r*k,y-r*k,x+r*k,y+r*k),fill=c+(int(a*(i+1)/3),))
    im.alpha_composite(h)
def stamp(im,t,c,x,y,s,native=False):
    q=up(t if native else tint(t,c),s);im.alpha_composite(q,(int(x-q.width/2),int(y-q.height/2)))
W1=[('Staff',staff,T(504),red,False),('Amulet',it(1,16),T(218),blue,False),('Book',it(5,21),T(135),yel,False),('Flame staff (new)',it(6,10),K(28,11),cyan,False)]
CW,CH=150,150
o=Image.new('RGBA',(1500,1330),(22,22,26,255));d=ImageDraw.Draw(o);f1=font('alagard.ttf',34);f2=font('alagard.ttf',24)
d.text((20,14),'One family: Kenney tiles in each weapon\'s color',font=f1,fill=(255,255,255))
heads=['','Flash','Shot','Hit 1','Hit 2','Hit 3']
for i,h in enumerate(heads):
    d.text((250+i*160,62),h,font=f2,fill=(190,190,190))
for r,(n,ic,sh,c,nat) in enumerate(W1):
    y=96+r*160;q=up(ic,4);o.alpha_composite(q,(20,y+10));d.text((160,y+8) if 0 else (160,y+60),n.replace(' (new)','\n(new)') ,font=f2,fill=c)
    big=1.35 if r==3 else 1
    for k in range(5):
        x=410+k*160;cell=Image.new('RGBA',(CW,CH),(0,0,0,255))
        if k==0:
            halo(cell,75,75,70,c,110);stamp(cell,hits[0],mix(c,.75),75,75,6)
        elif k==1:
            halo(cell,75,75,50,c,90);stamp(cell,sh,c,75,75,5)
        else:
            halo(cell,75,75,[74,66,50][k-2],c,[130,80,35][k-2])
            stamp(cell,hits[k-2],[mix(c,.6),c,dim(c,.62)][k-2],75,75,[7,8,8][k-2]*(1.12 if r==3 else 1))
        o.alpha_composite(cell,(x,y))
# labels for enemies
d.text((1225,110),'Enemy shots would\nburst the same way',font=f2,fill=(190,190,190))
for j,(t,c,nt) in enumerate(((Image.open(P+'fx/skull.png').convert('RGBA'),(140,140,255),1),((lambda f:f.crop((0,0,f.width//3,f.height)))(Image.open(P+'enemies/fireball.png').convert('RGBA')),(255,120,30),1))):
    y=180+j*160
    for k in range(2):
        cell=Image.new('RGBA',(120,120),(0,0,0,255));halo(cell,60,60,52,c,90)
        if k==0:
            s=80/max(t.size);stamp(cell,t,c,60,60,s,True)
        else:stamp(cell,hits[0],mix(c,.5),60,60,6)
        o.alpha_composite(cell,(1225+k*130,y))
# three moments in game
bg=Image.open('background.png').convert('RGBA')
jx,jy=798,283;cx,cy=480,290
for i,lab in enumerate(('Fire','In flight','Hit')):
    s=bg.copy()
    if i==0:
        halo(s,jx,jy,105,red,100);stamp(s,hits[0],mix(red,.75),jx,jy,8)
        px,py=jx-85,jy-4;halo(s,px,py,50,red,70);stamp(s,T(504),red,px,py,4.2)
    if i==1:
        px,py=jx+(cx-jx)*.6,jy+(cy-jy)*.6;halo(s,px,py,38,red,80);stamp(s,T(504),red,px,py,2.6)
    if i==2:
        halo(s,cx,cy,62,red,110);stamp(s,hits[1],red,cx,cy,4.5)
    s=s.crop((330,60,960,480)).resize((630*0+484,int(420*484/630)),0)
    o.alpha_composite(s,(12+i*496,772+20));d.text((20+i*496,756-2),lab,font=f2,fill=(255,255,255))
# size note
y=770
o=o.crop((0,0,1500,1125));o.convert('RGB').save('one_family.png')
