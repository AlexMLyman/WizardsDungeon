# Torch door, redrawn at 33x33 so the plate and its sockets sit dead centre (Alex, 2026-12-31), in greys.
# Writes the frame, a leaf per torch count (1-3) and the socket flame into Assets/Sprites/doors, plus a mockup sheet.
from PIL import Image, ImageDraw
OUT='../../../Assets/Sprites/doors/'
N=33; C=16
EDGE=(62,62,70,255); FACE=(116,118,126,255)
RIM=(30,30,34,255); PLANK=(90,92,100,255); STRIPE=(56,56,64,255); PLATEDGE=(40,40,46,255)
IRON=dict(hi=(116,143,147,255), mid=(59,105,131,255), lo=(50,60,57,255))
BLACK=(0,0,0,255); ASH=(105,106,106,255)
FLAME=[".E.","EDE","EDE","DGD","EDE"]      # 3x5 under a black top row
KEY=dict(D=(250,250,130,255),E=(225,123,80,255),G=(255,255,230,255))   # FlameProp key colours
BLUE=dict(D=(110,160,255,255),E=(60,90,230,255),G=(215,235,255,255))

def frame():
    im=Image.new('RGBA',(N,N),(0,0,0,0)); p=im.load()
    for y in range(N):
        for x in range(N):
            side = x<=3 or x>=N-4
            top = y<=5
            if not (side or top): continue
            edge = x in (0,N-1) or y==0 or (x in (3,N-4) and y>=5) or (y==5 and 3<=x<=N-4)
            p[x,y]=EDGE if edge else FACE
    return im

Y0,Y1=14,23   # plate rows (edge to edge)
def plate_box(n):
    w=4*n+3; x0=C-w//2; return x0, x0+w-1
def sockets(n):
    x0,_=plate_box(n); return [x0+2+i*4 for i in range(n)]

def leaf(n):
    im=Image.new('RGBA',(N,N),(0,0,0,0)); p=im.load()
    # The rim runs one pixel under the frame on each side and at the top, so the rattle never opens a crack (Alex, 2026-12-31).
    for y in range(5,N):
        for x in range(3,N-3):
            rim = x<=5 or x>=N-6 or y<=7 or y==N-1
            p[x,y]=RIM if rim else (STRIPE if x in (C-4,C+4) else PLANK)
    x0,x1=plate_box(n)
    for y in range(Y0,Y1+1):
        for x in range(x0-1,x1+2): p[x,y]=PLATEDGE
    for y in range(Y0+1,Y1):
        for x in range(x0,x1+1):
            p[x,y]=IRON['hi'] if (y==Y0+1 or x==x0) else IRON['lo'] if y==Y1-1 else IRON['mid']
    for sx in sockets(n):
        for y in range(Y0+2,Y1-1):
            for x in range(sx,sx+3): p[x,y]=BLACK
        p[sx+1,Y1-2]=ASH
    return im

def flame(cols=KEY):
    im=Image.new('RGBA',(3,5),(0,0,0,0)); p=im.load()
    for r,row in enumerate(FLAME):
        for c,ch in enumerate(row):
            if ch!='.': p[c,r]=cols[ch]
    return im

def door(n,lit,cols=KEY):
    im=frame(); im.alpha_composite(leaf(n))
    for i,sx in enumerate(sockets(n)[:lit]):
        im.alpha_composite(flame(cols),(sx,Y0+3))   # below the black top row of the socket
    return im

if __name__=='__main__':
    frame().save(OUT+'torch_door_frame.png')
    for n in (1,2,3): leaf(n).save(OUT+'torch_door_leaf_%d.png'%n)
    flame().save(OUT+'torch_door_flame.png')
    S=8; rows=[(2,KEY,'2 torches'),(2,BLUE,'2 torches, blue level'),(3,KEY,'3 torches'),(1,KEY,'1 torch')]
    sheet=Image.new('RGBA',(200+4*(N*S+20),len(rows)*(N*S+40)+20),(0,0,0,255)); d=ImageDraw.Draw(sheet)
    for r,(n,cols,label) in enumerate(rows):
        y=20+r*(N*S+40); d.text((10,y+120),label,fill=(255,255,255))
        for lit in range(n+1):
            x=200+lit*(N*S+20)
            sheet.alpha_composite(door(n,lit,cols).resize((N*S,N*S),Image.NEAREST),(x,y))
            d.text((x,y+N*S+4),'%d of %d lit'%(lit,n),fill=(200,200,200))
    sheet.save('torchdoor33.png'); print('ok', sockets(2), plate_box(2))
