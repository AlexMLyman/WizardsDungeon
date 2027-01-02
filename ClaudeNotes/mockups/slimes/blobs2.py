# Small slime bursting into four hand-drawn blobs that are left behind (2027-01-01).
from PIL import Image, ImageDraw
P={'A':(0,255,140,255),'B':(20,96,93,255),'C':(130,163,104,255)}
BLOBS=[  # drawing, where its top left goes in the 32x32 sprite
 (["..CCC..",
   ".CCCCC.",
   "CCACCCC",
   "CCCCCCC",
   ".BBBBB."], (9,26)),
 ([".CCCC.",
   "CCACCC",
   "CCCCCC",
   "CCCCCC",
   ".BBBB."], (17,26)),
 ([".CCC.",
   "CACCC",
   "CCCCC",
   ".BBB."], (13,22)),
 ([".CC.",
   "CACC",
   "CCCC",
   ".BB."], (18,22)),
]
parts=[]
for rows,(ox,oy) in BLOBS:
    im=Image.new('RGBA',(32,32)); px=im.load()
    for y,r in enumerate(rows):
        for x,ch in enumerate(r):
            if ch in P: px[ox+x,oy+y]=P[ch]
    parts.append(im)
sheet=Image.new('RGBA',(32*len(parts),32))
for i,p in enumerate(parts): sheet.paste(p,(32*i,0))
sheet.save('slime_small_parts.png')
src=Image.open('../../../Assets/Sprites/enemies/slimes/slime_small.png').convert('RGBA')
S=4; out=Image.new('RGBA',(760,200),(18,18,22,255)); d=ImageDraw.Draw(out)
def put(im,x,y): out.alpha_composite(im.resize((im.width*S,im.height*S),Image.NEAREST),(x,y))
put(src,10,40); d.text((10,14),'small slime',fill=(230,230,230))
whole=Image.new('RGBA',(32,32))
for p in parts: whole.alpha_composite(p)
put(whole,160,40); d.text((160,14),'the 4 blobs where they start',fill=(230,230,230))
ex=Image.new('RGBA',(32,32))
for p,(ox,oy) in zip(parts,[(-4,-1),(4,-1),(-2,-6),(3,-6)]): ex.alpha_composite(p,(ox,oy))
put(ex,320,40); d.text((320,14),'flying apart',fill=(230,230,230))
fl=Image.new('RGBA',(48,32))
for i,p in enumerate(parts):
    c=p.crop(p.getbbox()); c=c.resize((c.width,max(2,(c.height+1)//2)),Image.NEAREST); fl.alpha_composite(c,(2+i*11,20))
put(fl,480,40); d.text((480,14),'left on the floor (seen low, lying flat)',fill=(230,230,230))
out.save('blobs_mockup2.png')
