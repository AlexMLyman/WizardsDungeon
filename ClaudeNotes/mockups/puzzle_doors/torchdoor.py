# Torch-locked door mockup: the key door's leaf with its gold lock swapped for a plate of flame sockets.
from PIL import Image, ImageDraw
SRC='../../../Assets/Sprites/doors/'
leaf=Image.open(SRC+'key_door_leaf.png').convert('RGBA')
frame=Image.open(SRC+'key_door_frame.png').convert('RGBA')
WOOD=(168,65,17,255); STRIPE=(112,22,43,255); EDGE=(90,40,20,255); BLACK=(0,0,0,255)
IRON=dict(hi=(116,143,147,255), mid=(59,105,131,255), lo=(50,60,57,255))
GOLD=dict(hi=(255,236,130,255), mid=(255,200,70,255), lo=(214,130,50,255))
ASH=(105,106,106,255)
LOOK={'orange':dict(D=(250,250,130,255),E=(225,123,80,255),G=(255,255,230,255)),
      'blue':  dict(D=(110,160,255,255),E=(60,90,230,255), G=(215,235,255,255))}
FLAME=["...",".E.","EDE","EDE","DGD","EDE"]   # 3x6, read top-down

def door(n, lit, plate, look):
    im=leaf.copy(); px=im.load()
    # clear the old lock back to planks
    for y in range(13,23):
        for x in range(10,20): px[x,y]=STRIPE if x in (11,18) else WOOD
    w=4*n+1+2           # sockets 3 wide with 1 px between, plus rim
    x0=15-w//2; x1=x0+w-1; y0=13; y1=22
    for y in range(y0,y1+1):
        for x in range(x0-1,x1+2):
            px[x,y]=EDGE
    for y in range(y0+1,y1):
        for x in range(x0,x1+1):
            px[x,y]=plate['hi'] if y==y0+1 or x==x0 else plate['lo'] if y==y1-1 else plate['mid']
    for i in range(n):
        sx=x0+2+i*4
        for r,row in enumerate(FLAME):
            for c,ch in enumerate(row):
                y=y0+2+r if r<6 else None
                if y>=y1-1: continue
                px[sx+c,y]=BLACK
        if i<lit:
            for r,row in enumerate(FLAME):
                y=y0+2+r
                if y>=y1-1: continue
                for c,ch in enumerate(row):
                    if ch!='.': px[sx+c,y]=LOOK[look][ch]
        else:
            px[sx+1,y1-2]=ASH
    out=frame.copy(); out.alpha_composite(im); return out

S=8; cells=[]
rows=[('Iron plate, 2 torches','orange',2,IRON),('Iron plate, 2 torches, blue level','blue',2,IRON),
      ('Gold plate, 2 torches','orange',2,GOLD),('Iron plate, 3 torches','orange',3,IRON)]
W=4*(30*S+20)+260; H=len(rows)*(30*S+40)+20
sheet=Image.new('RGBA',(W,H),(0,0,0,255)); d=ImageDraw.Draw(sheet)
for r,(label,look,n,plate) in enumerate(rows):
    y=20+r*(30*S+40); d.text((10,y+100),label,fill=(255,255,255))
    states=list(range(n+1))
    for k,lit in enumerate(states[:4]):
        x=260+k*(30*S+20)
        sheet.alpha_composite(door(n,lit,plate,look).resize((30*S,30*S),Image.NEAREST),(x,y))
        d.text((x,y+30*S+4),'%d of %d lit'%(lit,n),fill=(200,200,200))
sheet.save('torchdoor.png'); print(sheet.size)
