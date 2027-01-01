# Prison-gate key door mockup from the 32 Rogues cell door (tiles.png, door row, 7th), set in the torch door's grey frame.
from PIL import Image, ImageDraw
from torchdoor33 import frame
T=Image.open('../../../Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
IT=Image.open('../../../Assets/Sprites/32_rogues/items.png').convert('RGBA')
g=T.crop((192,512,224,544))
metal=IT.crop((64,704,96,736)); cols=sorted(set(c for c in metal.getdata() if c[3]), key=lambda c:sum(c[:3]))
print('metal key colours',cols)
KEYLIGHT=cols[-2][:3]; KEYMID=cols[len(cols)//2][:3]
def leaf(see_through, lock_blue):
    im=Image.new('RGBA',(33,33)); p=im.load(); s=g.load()
    # the pack door is 26 wide (x3-28) by 30 tall (y1-30): widen by one column in the middle bar so it is 27, centred on 16
    for y in range(5,33):
        sy=min(30, 1+(y-5)*30//28)
        for x in range(3,30):
            sx=3+(x-3) if x-3<13 else 3+(x-3)-1
            c=s[sx,sy]
            if c[3]==0: continue
            if c[:3]==(12,19,23) and see_through: continue
            if lock_blue and 18<=sy<=22 and 22<=sx<=27 and c[:3]==(90,88,117): c=KEYMID+(255,)
            p[x,y]=c
    return im
bg=Image.open('hud_base.png').convert('RGBA').crop((330,150,630,450)).resize((264,264))
S=8; out=Image.new('RGBA',(4*(33*S+20)+20,33*S+60),(0,0,0,255)); d=ImageDraw.Draw(out)
for i,(label,see,blue) in enumerate([('A: see-through bars',True,False),('B: see-through, lock in key blue',True,True),('C: dark windows (as drawn)',False,False),('D: dark, lock in key blue',False,True)]):
    door=frame(); door.alpha_composite(leaf(see,blue)); big=door.resize((33*S,33*S),Image.NEAREST)
    cell=Image.new('RGBA',big.size,(0,0,0,255)); cell.alpha_composite(bg.resize(big.size)); cell.alpha_composite(big)
    x=20+i*(33*S+20); out.alpha_composite(cell,(x,40)); d.text((x,14),label,fill=(255,255,255))
out.save('gate.png')
