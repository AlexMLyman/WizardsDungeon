# Mockup: flame colours per level, unlit torches, torch door, rune door, switches.
import numpy as np
from PIL import Image, ImageDraw
R='../../../Assets/Sprites/'
sheet=np.array(Image.open(R+'1-bit/dungeon/wall_sheet.png').convert('L'))<128
Hs=sheet.shape[0]
def tile(r): return sheet[Hs-16*(r+1):Hs-16*r]
anim=Image.open(R+'32_rogues/animated-tiles.png').convert('RGBA')
tiles=Image.open(R+'32_rogues/tiles.png').convert('RGBA')
torch=Image.open(R+'props/torch.png').convert('RGBA').crop((0,0,32,32))
def a(r,c=0): return anim.crop((c*32,r*32,c*32+32,r*32+32))
def t(r,c): return tiles.crop((c*32,r*32,c*32+32,r*32+32))
WALL=(206,198,184)
PAL={'orange':((250,250,130),(251,155,114),(168,65,17)),
     'eerie blue':((205,235,255),(80,145,255),(30,50,150)),
     'hellish red':((255,175,120),(225,45,30),(110,12,10)),
     'ghostly green':((228,255,222),(140,232,160),(40,112,70))}
CORE=(250,250,130); OUT=[(251,155,114),(225,123,80)]
def recolor(im,p):
    im=im.copy(); px=im.load()
    for y in range(im.height):
        for x in range(im.width):
            c=px[x,y]
            if c[3]==0: continue
            if c[:3]==CORE: px[x,y]=p[0]+(255,)
            elif c[:3] in OUT: px[x,y]=p[1]+(255,)
    return im
S=4  # wall pixel = 4 prop pixels... walls drawn at 4x of their own pixels
def wall(w,h):
    """w,h in prop pixels; bricks at 4x"""
    tw=(w//(16*S))+2; th=(h//(16*S))+2
    big=np.zeros((th*16,tw*16),bool)
    for j in range(th):
        for i in range(tw): big[j*16:(j+1)*16,i*16:(i+1)*16]=tile((th-1-j)%2)
    big=big.repeat(S,0).repeat(S,1)[:h,:w]
    arr=np.zeros((h,w,3),np.uint8); arr[~big]=WALL
    return arr
def glow(arr,cx,cy,col,r=34,k=0.55):
    h,w,_=arr.shape; yy,xx=np.mgrid[0:h,0:w]; d=np.sqrt((xx-cx)**2+(yy-cy)**2)
    f=np.clip(1-d/r,0,1)**1.5*k
    lit=arr.sum(2)>0
    out=arr.astype(float)
    out[lit]=out[lit]*(1-f[lit,None])+np.array(col)[None]*f[lit,None]
    return out.astype(np.uint8)
def halo(img,cx,cy,col,r=14,alpha=70):
    ov=Image.new('RGBA',img.size,(0,0,0,0)); d=ImageDraw.Draw(ov)
    for i in range(3):
        rr=r*(1-i*0.3); d.ellipse((cx-rr,cy-rr,cx+rr,cy+rr),fill=col+(int(alpha*(0.5+i*0.35)),))
    img.alpha_composite(ov)
def panel(w,h): return wall(w,h)
def paste(img,sp,x,y): img.alpha_composite(sp,(x,y))
def label(d,x,y,s,c=(255,220,120)): d.text((x,y),s,fill=c)

# -------- panel 1: flames per level
TITLES=[]
def p1():
    w,h=4*112+120,150
    arr=panel(w,h); floor=120; arr[floor:]=0
    lights=[]
    for i,(n,p) in enumerate(PAL.items()):
        x0=20+i*112
        for (sx,fy) in [(0,40+13),(36,120-26+11),(72,32+16)]:
            lights.append((x0+sx+16,fy,p[1]))
    for cx,cy,c in lights: arr=glow(arr,cx,cy,c)
    img=Image.fromarray(arr).convert('RGBA')
    for cx,cy,c in lights: halo(img,cx,cy,c)
    d=ImageDraw.Draw(img)
    for i,(n,p) in enumerate(PAL.items()):
        x0=20+i*112
        paste(img,recolor(torch,p),x0,40); paste(img,recolor(a(1),p),x0+36,floor-26); paste(img,recolor(a(7),p),x0+72,32)
        label(d,x0,floor+8,n)
    # unlit
    x0=20+4*112
    ut=torch.copy(); px=ut.load()
    for y in range(32):
        for x in range(32):
            if px[x,y][3] and px[x,y][:3]==CORE: px[x,y]=(0,0,0,0)
    # cold ember: two dull pixels on the head + a cue pixel in the level colour
    for (x,y,c) in [(14,17,(90,40,20)),(15,17,(240,120,40)),(16,17,(140,60,25)),(15,16,(200,90,30)),(15,13,(120,120,120)),(16,11,(90,90,90)),(15,9,(70,70,70))]: px[x,y]=c+(255,)
    paste(img,ut,x0,40); paste(img,a(0),x0+36,floor-26); paste(img,a(6),x0+72,32)
    label(d,x0,floor+8,'unlit (any level)')
    return img
# -------- door helpers
IRON=((23,57,74),(59,105,131),(116,143,147))
def iron_door(sockets_lit,p,n=3):
    im=Image.new('RGBA',(48,56),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.rectangle((0,8,47,55),fill=IRON[0]+(255,))            # frame
    d.rectangle((4,14,43,55),fill=(10,12,14,255))
    d.rectangle((6,16,41,55),fill=IRON[1]+(255,))           # leaf
    for x in (14,23,32): d.line((x,16,x,55),fill=IRON[0]+(255,))
    for y in (24,40): d.line((6,y,41,y),fill=IRON[0]+(255,))
    for (x,y) in [(9,19),(38,19),(9,51),(38,51)]: d.point((x,y),fill=IRON[2]+(255,))
    d.rectangle((0,6,47,9),fill=IRON[2]+(255,))              # lintel
    # sockets on the lintel
    xs=[8+i*(31//(n-1)) if n>1 else 23 for i in range(n)]
    for i,x in enumerate(xs):
        d.rectangle((x,3,x+5,6),fill=IRON[0]+(255,)); d.point((x,3),fill=IRON[2]+(255,)); d.point((x+5,3),fill=IRON[2]+(255,))
        if i<sockets_lit:
            d.rectangle((x+1,-0,x+4,2),fill=p[1]+(255,)); d.rectangle((x+2,0,x+3,1),fill=p[0]+(255,))
        else:
            d.point((x+2,2),fill=(90,40,20,255))
    return im,[(x+3,1) for x in xs[:sockets_lit]]
def p2(pname='eerie blue'):
    p=PAL[pname]; w,h=300,150; arr=panel(w,h); floor=120; arr[floor:]=0
    door,socks=iron_door(2,p)
    dx,dy=126,floor-56
    br=[(40,floor-26,True),(220,floor-26,True),(262,floor-26,False)]
    lights=[(dx+sx,dy+sy,p[1]) for sx,sy in socks]+[(x+16,floor-18,p[1]) for x,y,on in br if on]
    for cx,cy,c in lights: arr=glow(arr,cx,cy,c,r=28 if cy<floor-40 else 34)
    img=Image.fromarray(arr).convert('RGBA')
    for cx,cy,c in lights: halo(img,cx,cy,c,r=8 if cy<floor-40 else 14)
    paste(img,door,dx,dy)
    for x,y,on in br: paste(img,recolor(a(1),p) if on else a(0),x,y)
    d=ImageDraw.Draw(img); TITLES.append(('Torch door: a lamp on the lintel for each brazier it needs, lit as you light them (2 of 3 here)'))
    return img
# -------- runes (5x7)
RUNES=["..#..|.###.|#.#.#|..#..|..#..|..#..|..#..",
       "#...#|.#.#.|..#..|..#..|..#..|.#.#.|#...#",
       "###..|#..#.|###..|#..#.|#...#|#...#|#...#",
       "#...#|##.##|#.#.#|#...#|#...#|#...#|#...#",
       "..#..|.#.#.|#...#|.#.#.|..#..|..#..|..#.."]
def rune(d,x,y,k,c):
    for j,row in enumerate(RUNES[k].split('|')):
        for i,ch in enumerate(row):
            if ch=='#': d.point((x+i,y+j),fill=c+(255,))
STONE=((60,66,70),(116,143,147),(150,170,172))
def rune_door(target,col):
    im=Image.new('RGBA',(48,56),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.rectangle((0,4,47,55),fill=STONE[0]+(255,)); d.rectangle((3,7,44,55),fill=STONE[1]+(255,))
    d.line((24,7,24,55),fill=STONE[0]+(255,))
    for i,k in enumerate(target):
        x=6+i*13; d.rectangle((x,16,x+9,26),fill=(20,22,24,255)); rune(d,x+2,18,k,col)
    return im
def rune_stone(k,lit,col):
    im=Image.new('RGBA',(16,26),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.polygon([(2,25),(1,6),(4,1),(11,0),(14,5),(14,25)],fill=STONE[1]+(255,))
    d.line((2,25,1,6),fill=STONE[2]+(255,)); d.line((13,25,14,6),fill=STONE[0]+(255,))
    d.rectangle((4,6,10,14),fill=(20,22,24,255))
    rune(d,5,7,k,col if lit else (95,110,112))
    return im
def p3(col=(255,120,60)):
    w,h=300,150; arr=panel(w,h); floor=120; arr[floor:]=0
    target=[1,3,0]; stones=[(1,True),(2,False),(4,False)]
    xs=[30,80,220]
    lights=[(x+8,floor-16,col) for x,(k,lit) in zip(xs,stones) if lit and k==target[xs.index(x)]]
    img=Image.fromarray(arr).convert('RGBA')
    paste(img,rune_door(target,col),126,floor-56)
    for i,(x,(k,lit)) in enumerate(zip(xs,stones)):
        m=k==target[i]; paste(img,rune_stone(k,m,col),x,floor-26)
    d=ImageDraw.Draw(img); TITLES.append(('Rune door: shoot a stone to turn its rune; it glows when it matches its place on the door'))
    d.text((24,floor+6),'matches',fill=(200,200,200)); d.text((78,floor+6),'wrong',fill=(200,200,200)); d.text((214,floor+6),'wrong',fill=(200,200,200))
    return img
def lever(on,col):
    im=Image.new('RGBA',(16,22),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.rectangle((3,6,12,20),fill=IRON[0]+(255,)); d.rectangle((4,7,11,19),fill=IRON[1]+(255,))
    d.rectangle((6,12,9,14),fill=(10,12,14,255))
    if on: d.line((8,13,13,20),fill=IRON[2]+(255,),width=2); d.rectangle((12,19,15,21),fill=col+(255,))
    else:  d.line((7,13,3,3),fill=IRON[2]+(255,),width=2); d.rectangle((1,0,4,3),fill=col+(255,))
    return im
def button(on,col):
    im=Image.new('RGBA',(12,12),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.rectangle((0,0,11,11),fill=STONE[0]+(255,)); d.rectangle((1,1,10,10),fill=STONE[1]+(255,))
    c=col if on else tuple(int(v*0.45) for v in col)
    d.ellipse((3,3,8,8),fill=c+(255,))
    return im
def p4(col=(255,200,60)):
    w,h=300,150; arr=panel(w,h); floor=120; arr[floor:]=0
    img=Image.fromarray(arr).convert('RGBA'); d=ImageDraw.Draw(img)
    items=[(lever(False,col),20,72,'lever'),(lever(True,col),66,72,'pulled'),
           (button(False,col),122,80,'button'),(button(True,col),164,80,'pressed')]
    for sp,x,y,n in items:
        img.alpha_composite(sp.resize((sp.width*2,sp.height*2),Image.NEAREST),(x,y)); d.text((x,floor+6),n,fill=(200,200,200))
    paste(img,t(16,9),214,floor-24); paste(img,t(16,10),254,floor-24)
    d.text((214,floor+6),'plate',fill=(200,200,200)); d.text((254,floor+6),'down',fill=(200,200,200))
    TITLES.append(('Switches: levers and buttons drawn new; pressure plates from 32 Rogues'))
    return img
TITLES.append(('Flame colour per level (torch, brazier, lamp), and the unlit set with its ember'))
ps=[p1(),p2(),p3(),p4()]
Z=2; gap=10
W=max(p.width for p in ps)*Z+2*gap; H=sum(p.height*Z+gap for p in ps)+gap
H+=len(ps)*20
out=Image.new('RGB',(W,H),(38,38,38)); y=gap; dd=ImageDraw.Draw(out)
for p,tt in zip(ps,TITLES):
    dd.text((gap,y),tt,fill=(255,220,120)); y+=18
    out.paste(p.resize((p.width*Z,p.height*Z),Image.NEAREST).convert('RGB'),(gap,y)); y+=p.height*Z+gap
out.save('puzzle_doors.png'); print(out.size)
