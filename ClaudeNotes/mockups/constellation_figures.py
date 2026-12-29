# Constellation figures drawn round the real stars, dithered (mockup, 2026-12-28).
import sys; sys.path.insert(0,'.')
import numpy as np, math
from PIL import Image, ImageDraw
from skydata import figs, proj
G=112; R=1.4   # grid cells across, figure space half-width
def e(cx,cy,rx,ry,a=0): return ('e',cx,cy,rx,ry,a)
def l(pts,w): return ('l',pts,w)
def p(pts): return ('p',pts)
SH={
"Orion":[e(0,1.02,.11,.13), p([(-.6,.8),(.32,.7),(.12,-.08),(-.22,-.18)]), p([(-.24,-.14),(.14,-.04),(.32,-.48),(-.34,-.52)]),
  l([(-.15,-.3),(-.33,-1.0)],.14), l([(.1,-.3),(.51,-.85)],.14),
  l([(-.55,.75),(-.82,1.02),(-.62,1.28)],.09), l([(-.7,1.2),(-.3,1.36)],.12),
  l([(.26,.64),(.62,.58)],.08), e(.82,.42,.1,.42,-8)],
"Cygnus":[e(-.4,.45,.46,.2,-50), p([(-.71,1.0),(-.98,1.25),(-.75,1.3),(-.5,1.28)]), l([(-.34,.39),(.25,-.2),(.94,-1.0)],.11), e(.94,-1.0,.12,.09,-40), l([(.98,-1.04),(1.2,-1.22)],.05),
  p([(-.25,.3),(-.94,-.3),(-1.18,-.05),(-.8,.42),(-.45,.62)]), p([(-.25,.3),(.44,.97),(.32,1.2),(-.12,1.02),(-.45,.62)])],
"Scorpius":[e(.62,.56,.36,.17,20), l([(.85,.62),(1.08,.92),(.92,1.16)],.07), l([(.92,.46),(1.18,.4),(1.24,.15)],.07),
  l([(.36,.45),(.24,.3),(-.03,-.21)],.22), l([(-.03,-.21),(-.05,-.52),(-.08,-.89)],.16),
  l([(-.08,-.89),(-.36,-.98),(-.76,-1.0),(-.96,-.78),(-.89,-.67),(-.76,-.49)],.1), p([(-.8,-.5),(-.55,-.36),(-.66,-.62)]),
  l([(.18,.15),(-.15,.32)],.04), l([(.05,-.05),(-.25,.08)],.04), l([(.3,.25),(.52,.05)],.04), l([(.1,-.15),(.35,-.25)],.04)],
"Leo":[e(-.1,-.05,.68,.25), e(.74,.28,.3,.3), e(1.0,.22,.13,.1), l([(.6,-.2),(.66,-.85)],.1), l([(.4,-.2),(.34,-.85)],.1),
  l([(-.45,-.15),(-.55,-.85)],.11), l([(-.62,-.1),(-.78,-.8)],.1), l([(-.7,-.05),(-1.0,-.25),(-1.17,-.1)],.05), e(-1.17,-.08,.07,.07)],
"Corona Borealis":[l([(.68,.73),(1.0,.12),(.6,-.55),(.11,-.67),(-.31,-.73),(-.79,-.5),(-1.0,.33)],.2),
  p([(.75,-.6),(.95,-.95),(.5,-.75)]), p([(.25,-.75),(.15,-1.12),(-.05,-.8)]), p([(-.4,-.82),(-.6,-1.12),(-.7,-.7)]), e(.1,-.68,.07,.07)],
"Draco":[e(-.73,-.8,.24,.18,10), p([(-.92,-.92),(-1.2,-1.05),(-.95,-.75)]), l([(-.6,-.62),(-.45,-.4)],.04), l([(-.75,-.62),(-.72,-.38)],.04),
  l([(-.73,-.62),(-.95,.13),(-.6,.26),(-.35,-.2),(-.08,-.43)],.15), l([(-.08,-.43),(.09,-.57),(.34,-.49),(.69,.02)],.11), l([(.69,.02),(.82,.61),(1.0,.91)],.06), l([(-.95,.13),(-1.0,.36)],.06),
  p([(-.6,.26),(-.75,.7),(-.4,.6)]), p([(-.35,-.2),(-.2,.25),(-.1,-.2)])],
"Corvus":[e(-.02,.12,.62,.38,-55), e(.6,-.48,.2,.2), p([(.66,-.56),(.72,-1.0),(.52,-.62)]), p([(-.5,.75),(-.82,1.25),(-.35,1.2),(-.2,.85)]),
  l([(-.25,-.35),(-.38,-.82)],.04), l([(-.05,-.4),(-.12,-.85)],.04)],
"Pegasus":[e(-.52,.22,.58,.42), l([(0,-.1),(.21,-.4),(.65,-.64)],.2), e(.88,-.52,.2,.12,15), l([(-.1,.5),(.3,.88),(.5,.78)],.08), l([(-.05,.28),(.35,.52),(.5,.38)],.08),
  p([(-.75,.55),(-.6,1.32),(-.1,1.2),(-.3,.62)])],
"Sagittarius":[p([(.39,-.67),(.51,.01),(-.29,.44),(-.84,-.01)]), p([(-.29,.44),(.3,.67),(.51,.01)]), p([(.51,.01),(1.05,-.03),(1.05,-.2),(.39,-.6)]),
  l([(-.29,.44),(-.62,.54),(-1.0,.31),(-.84,-.01)],.09), l([(.2,.85),(.3,1.05),(.18,1.25),(.3,1.38)],.05)],
"Delphinus":[e(-.3,.72,.52,.26,-5), l([(.23,.36),(.68,-1.0)],.12), p([(.68,-1.0),(.42,-1.18),(.92,-1.15)]), e(-.88,.95,.12,.07,10), p([(-.1,.92),(.05,1.25),(.15,.85)])],
"Ursa Minor":[e(.08,-.65,.42,.3,-30), e(.5,-1.05,.17,.15), e(.6,-.92,.06,.06), l([(-.08,-.38),(-.31,.1),(-.25,.59),(-.11,1.0)],.07),
  l([(.0,-.9),(-.08,-1.2)],.08), l([(.3,-.88),(.3,-1.22)],.08), l([(-.25,-.6),(-.45,-.9)],.08)],
}
yy,xx=np.mgrid[0:G,0:G]; X=(xx+.5)/G*2*R-R; Y=R-(yy+.5)/G*2*R
def mask(sh):
    m=np.zeros((G,G),bool)
    for s in sh:
        if s[0]=='e':
            _,cx,cy,rx,ry,a=s; c,sn=math.cos(math.radians(a)),math.sin(math.radians(a))
            u=(X-cx)*c+(Y-cy)*sn; v=-(X-cx)*sn+(Y-cy)*c; m|=(u/rx)**2+(v/ry)**2<=1
        elif s[0]=='l':
            pts,w=s[1],s[2]
            for (ax,ay),(bx,by) in zip(pts,pts[1:]):
                dx,dy=bx-ax,by-ay; t=np.clip(((X-ax)*dx+(Y-ay)*dy)/(dx*dx+dy*dy),0,1)
                m|=np.hypot(X-ax-t*dx,Y-ay-t*dy)<=w/2
        else:
            im=Image.new('L',(G,G),0); ImageDraw.Draw(im).polygon([((x+R)/(2*R)*G,(R-y)/(2*R)*G) for x,y in s[1]],fill=1); m|=np.array(im)>0
    return m
def grow(m,k):
    o=m.copy()
    for _ in range(k):
        n=o.copy(); n[1:]|=o[:-1]; n[:-1]|=o[1:]; n[:,1:]|=o[:,:-1]; n[:,:-1]|=o[:,1:]; o=n
    return o
B=np.array([[0,8,2,10],[12,4,14,6],[3,11,1,9],[15,7,13,5]])/16+1/32
bay=B[yy%4,xx%4]
PALE=(236,255,246); TEAL=(40,200,170); DEEP=(18,100,88); MIDC=(150,230,210)
def render(name,style,scale=3):
    f=[x for x in figs if x[0]==name][0]; st,ln=f[1],f[2]
    pp=proj(st); xs=[a for a,b in pp]; ys=[b for a,b in pp]
    span=max(max(xs)-min(xs),max(ys)-min(ys)); mx,my=(max(xs)+min(xs))/2,(max(ys)+min(ys))/2
    P=[((a-mx)/span*2,(b-my)/span*2) for a,b in pp]
    cell=lambda x,y:(int((x+R)/(2*R)*G),int((R-y)/(2*R)*G))
    img=np.zeros((G,G,3),np.uint8)
    m=mask(SH[name]); edge=grow(m,1)&~m if style!='thick' else grow(m,1)&~(~grow(~m,1))  # outer ring / inner ring
    if style=='thick': edge=(grow(m,1)&~m)|(m&grow(~m,1))
    if style=='fill': img[m&(bay<0.22)]=DEEP
    img[edge&(bay<0.55)]=TEAL if style=='bright' else DEEP
    if style in('outline','fill','thick'): img[edge&(bay<0.55)]=TEAL if style=='thick' else (30,150,128)
    pil=Image.fromarray(img); d=ImageDraw.Draw(pil)
    for a,b in ln:
        (x0,y0),(x1,y1)=cell(*P[a]),cell(*P[b]); n=max(abs(x1-x0),abs(y1-y0))
        for i in range(n+1):
            x=round(x0+(x1-x0)*i/max(n,1)); y=round(y0+(y1-y0)*i/max(n,1)); pil.putpixel((x,y),MIDC)
    for (x,y),(_,_,mag) in zip(P,st):
        cx,cy=cell(x,y); r=2 if mag<1.5 else 1 if mag<3 else 0
        for dx in range(-r,r+1):
            pil.putpixel((cx+dx,cy),PALE); pil.putpixel((cx,cy+dx),PALE)
    return pil.resize((G*scale,G*scale),Image.NEAREST)
names=list(SH)
for style in ('outline','fill','thick'):
    cols=4; rows=math.ceil(len(names)/cols); C=G*3
    sheet=Image.new('RGB',(C*cols,C*rows))
    for k,n in enumerate(names):
        t=render(n,style); ImageDraw.Draw(t).text((6,4),n,fill=(236,255,246)); sheet.paste(t,((k%cols)*C,(k//cols)*C))
    sheet.save('figures_%s.png'%style)
print('ok')
