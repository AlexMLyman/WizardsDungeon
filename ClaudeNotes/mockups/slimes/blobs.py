# Small slime breaking into blobs that are left behind (2027-01-01).
from PIL import Image, ImageDraw
A=(0,255,140,255); B=(20,96,93,255); C=(130,163,104,255); T=(0,0,0,0)
src=Image.open('../../../Assets/Sprites/enemies/slimes/slime_small.png').convert('RGBA'); sp=src.load()
mask={(x,y) for x in range(32) for y in range(32) if sp[x,y][3]}
seeds=[(11,26),(16,24),(21,26),(16,29)]
cells=[set() for _ in seeds]
for (x,y) in mask:
    d=[(x-sx)**2+((y-sy)*1.3)**2 for sx,sy in seeds]; cells[d.index(min(d))].add((x,y))
def blob(cell):
    # round it: drop pixels with fewer than 2 neighbours on the cut side, i.e. corners
    s=set(cell)
    for _ in range(1):
        s={p for p in s if sum(((p[0]+dx,p[1]+dy) in s) for dx,dy in ((1,0),(-1,0),(0,1),(0,-1)))>=3 or
           sum(((p[0]+dx,p[1]+dy) in s) for dx,dy in ((1,1),(-1,1),(1,-1),(-1,-1),(1,0),(-1,0),(0,1),(0,-1)))>=5}
    img=Image.new('RGBA',(32,32)); px=img.load()
    bottom={}
    for x,y in s: bottom[x]=max(bottom.get(x,-1),y)
    for x,y in s: px[x,y]=B if y==bottom[x] else C
    top=min(s,key=lambda p:(p[1],p[0])); px[top[0],top[1]+1 if (top[0],top[1]+1) in s else top[1]]=A
    return img
parts=[blob(c) for c in cells]
sheet=Image.new('RGBA',(32*len(parts),32))
for i,p in enumerate(parts): sheet.paste(p,(32*i,0))
sheet.save('slime_small_parts.png')
# mockup
S=8; out=Image.new('RGBA',(6*34*S//2+40, 32*S//2*2+60),(18,18,22,255)); d=ImageDraw.Draw(out)
def put(im,x,y,s=S//2): out.alpha_composite(im.resize((32*s,32*s),Image.NEAREST),(x,y))
put(src,10,30); d.text((10,10),'small slime',fill=(230,230,230))
whole=Image.new('RGBA',(32,32))
for p in parts: whole.alpha_composite(p)
put(whole,150,30); d.text((150,10),'cut into 4 blobs',fill=(230,230,230))
ex=Image.new('RGBA',(32,32)); offs=[(-4,-2),(0,-5),(4,-2),(0,2)]
for p,(ox,oy) in zip(parts,offs): ex.alpha_composite(p,(ox,oy))
put(ex,290,30); d.text((290,10),'flying apart',fill=(230,230,230))
# lying on the floor: squashed flat
fl=Image.new('RGBA',(64,32)); 
for i,p in enumerate(parts):
    bb=p.getbbox(); c=p.crop(bb); c=c.resize((c.width, max(2,c.height//2)),Image.NEAREST); fl.alpha_composite(c,(4+i*15,20))
out.alpha_composite(fl.resize((64*S//2,32*S//2),Image.NEAREST),(430,30)); d.text((430,10),'left lying on the floor (seen low)',fill=(230,230,230))
tiles=Image.open('../../../Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
put(tiles.crop((64,704,96,736)),10,200); put(tiles.crop((96,704,128,736)),150,200)
d.text((10,180),'pack floor tiles: slime (small), slime (large)',fill=(230,230,230))
out.save('blobs_mockup.png')
