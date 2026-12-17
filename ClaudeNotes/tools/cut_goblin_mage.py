import sys
from PIL import Image
D=sys.argv[1]+'/Sprites/enemies/'
im=Image.open(D+'goblins/GoblinMage.png').convert('RGBA');FIRE={(255,77,0,255),(250,250,130,255)}
def meta(src,dst,g):
    import re
    m=open(src).read();m=re.sub(r'\nguid: \w+','\nguid: '+g,m,1);open(dst,'w',newline='\n').write(m)
PM=D+'goblins/GoblinKnife_parts.png.meta'
# the flame it holds up, as three flickering frames
f=im.crop((48+13,26,48+18,32));fr=[Image.new('RGBA',(8,8)) for _ in range(3)]
fr[0].paste(f,(1,1));m=f.transpose(Image.FLIP_LEFT_RIGHT);fr[1].paste(m,(1,1))
fr[2].paste(f.crop((0,2,5,6)),(1,3));fr[2].paste(m.crop((0,0,5,2)),(2,1))
out=Image.new('RGBA',(24,8))
for i,p in enumerate(fr):out.paste(p,(i*8,0))
out.save(D+'fireball.png');meta(PM,D+'fireball.png.meta','4b1e7c93d2a8465fb07c5e9a13d86f20')
# what's left when its fire goes out
dead=im.crop((96,0,144,48));a=dead.load()
for y in range(37):
    for x in range(20):
        if a[x,y] in FIRE:a[x,y]=(0,0,0,0)
dead.save(D+'goblins/GoblinMage_dead.png');meta(PM,D+'goblins/GoblinMage_dead.png.meta','9c3d5a1f7e604b82a6d4f0c8b2e17a35')
st=im.crop((0,0,48,48));P=Image.new('RGBA',(160,32))
for y in range(16,48):
    for x in range(8,40):
        c=st.getpixel((x,y))
        if not c[3] or x<=20 and y<=36 and c in FIRE:continue
        k=4 if x>=31 else 2 if y<=36 or y==37 and x>=20 else 3 if x<=19 and y<=42 else 0 if y<=42 else 1
        P.putpixel((k*32+x-8,y-16),c)
P.save(D+'goblins/GoblinMage_parts.png');meta(PM,D+'goblins/GoblinMage_parts.png.meta','e27f4d60b9c1483a95d8a07b6c3f12e4')
v=Image.new('RGBA',(1280,600),(30,30,36,255));v.alpha_composite(P.resize((1280,256),0));v.alpha_composite(out.resize((576,192),0),(0,300));v.alpha_composite(dead.crop((8,16,40,48)).resize((288,288),0),(800,280));v.save('mageparts.png')
