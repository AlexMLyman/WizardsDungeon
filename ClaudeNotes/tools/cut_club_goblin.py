import sys,uuid
from PIL import Image
D=sys.argv[1]+'/Sprites/enemies/goblins/'
im=Image.open(D+'GoblinClub.png').convert('RGBA').crop((0,0,48,48))
def part(x,y):
    if y<=34 or y==35 and 26<=x<=30:return 2
    if x>=33 and y<=43:return 4
    if y<=41 and x<=(24 if y<=38 else 23) or y>=42 and x<=22:return 3
    if y<=40:return 0
    if y<=42 or y==43 and x in(27,28):return 1
    return 5 if x<=28 else 6
out=Image.new('RGBA',(224,32))
for y in range(16,48):
    for x in range(8,40):
        p=im.getpixel((x,y))
        if p[3]:out.putpixel((part(x,y)*32+x-8,y-16),p)
out.save(D+'GoblinClub_parts.png')
m=open(D+'GoblinKnife_parts.png.meta').read().replace('53f73f3a00d75714f89ec06992da1447','7d0c2b6f4e5a49a1b8c3d2e1f0a9b817')
open(D+'GoblinClub_parts.png.meta','w',newline='\n').write(m)
v=Image.new('RGBA',(224*6,192),(30,30,36,255));v.alpha_composite(out.resize((224*6,192),0));v.save('cparts.png')
