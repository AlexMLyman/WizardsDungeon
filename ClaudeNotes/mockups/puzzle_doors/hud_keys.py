# HUD mockup: bigger health/mana bars, readiness bar under the weapon, and three ways to show several keys and a scroll.
from PIL import Image, ImageDraw, ImageFont
IT=Image.open('../../../Assets/Sprites/32_rogues/items.png').convert('RGBA')
FONT=ImageFont.truetype('../../../Assets/kenney/Fonts/alagard.ttf',16)
def item(row,col):
    t=IT.crop((col*32,row*32,col*32+32,row*32+32)); return t.crop(t.getbbox())
COIN=item(24,0); GOLD=item(22,0); METAL=item(22,2); SCROLL=item(21,0)
K=2   # screen pixels per HUD pixel in this mockup (960x540 = 480x270 HUD)
BLACK=(8,8,10,255)
def outline(ic):
    w,h=ic.size; o=Image.new('RGBA',(w+2,h+2)); p=ic.load(); q=o.load()
    for y in range(h):
        for x in range(w):
            if p[x,y][3]:
                for dx in (0,1,2):
                    for dy in (0,1,2): q[x+dx,y+dy]=BLACK
    o.alpha_composite(ic,(1,1)); return o
def put(hud,ic,x,y): hud.alpha_composite(outline(ic),(x,y)); return x+ic.width+3
def text(hud,s,x,y,col=(255,226,120,255)):
    d=ImageDraw.Draw(hud)
    for dx in (-1,0,1):
        for dy in (-1,0,1): d.text((x+dx,y+dy),s,font=FONT,fill=BLACK)
    d.text((x,y),s,font=FONT,fill=col); return x+int(d.textlength(s,font=FONT))
def bar(hud,x,y,w,h,frac,light,mid,dark,trough):
    d=ImageDraw.Draw(hud); d.rectangle((x-2,y-2,x+w+1,y+h+1),fill=BLACK); d.rectangle((x,y,x+w-1,y+h-1),fill=trough)
    n=int(w*frac); d.rectangle((x,y,x+n-1,y+h-1),fill=mid); d.line((x,y,x+n-1,y),fill=light); d.line((x,y+h-1,x+n-1,y+h-1),fill=dark)
def base(hud):
    W,H=hud.size
    bar(hud,20,H-6-11,124,11,0.7,(255,120,110),(204,36,44),(120,16,28),(92,26,34))
    d=ImageDraw.Draw(hud); d.polygon([(5,H-15),(10,H-17),(15,H-15),(15,H-11),(10,H-7),(5,H-11)],fill=(250,46,56),outline=BLACK)
    bar(hud,W-6-139,H-6-11,139,11,0.45,(150,190,255),(56,110,226),(28,56,150),(30,44,104))
    # readiness bar under the weapon
    x=W//2-20; y=H-5-2; d.rectangle((x-1,y-1,x+40,y+2),fill=BLACK); d.rectangle((x,y,x+39,y+1),fill=(44,44,52)); d.rectangle((x,y,x+25,y+1),fill=(168,170,182))
def top(hud,style):
    x=put(hud,COIN,6,7); x=text(hud,'125',x+1,3)+8
    if style=='A':     # one icon per key, kinds grouped, then the scroll
        for ic in (GOLD,GOLD,METAL): x=put(hud,ic,x,9)
        put(hud,SCROLL,x+5,4)
    elif style=='B':   # each kind once, with a count
        x=put(hud,GOLD,x,9); x=text(hud,'2',x,3,(255,255,255,255))+6
        x=put(hud,METAL,x,9); x=text(hud,'1',x,3,(255,255,255,255))+6
        put(hud,SCROLL,x+2,4)
    else:              # C: keys on a second row under the coins, the scroll alone in the top right
        x=6
        for ic in (GOLD,GOLD,METAL): x=put(hud,ic,x,26)
        put(hud,SCROLL,hud.width-6-SCROLL.width-2,5)
bg=Image.open('hud_base.png').convert('RGBA')
out=Image.new('RGBA',(bg.width*3+40,bg.height+40),(0,0,0,255)); d=ImageDraw.Draw(out)
for i,style in enumerate('ABC'):
    hud=Image.new('RGBA',(bg.width//K,bg.height//K)); base(hud); top(hud,style)
    shot=bg.copy(); shot.alpha_composite(hud.resize(bg.size,Image.NEAREST))
    out.alpha_composite(shot,(i*(bg.width+20),40))
    d.text((i*(bg.width+20)+8,8),{'A':'A: one icon per key, kinds grouped, then the scroll','B':'B: each kind once with a count','C':'C: keys on a second row, scroll top right'}[style],fill=(255,255,255))
out.save('hud_keys.png')
# zoomed top-left corners
z=Image.new('RGBA',(3*200*3+40,60*3),(0,0,0,255))
for i,style in enumerate('ABC'):
    hud=Image.new('RGBA',(bg.width//K,bg.height//K),(30,30,34,255)); top(hud,style)
    crop=hud.crop((0,0,200,60)) if style!='C' else hud.crop((0,0,200,60))
    z.alpha_composite(crop.resize((600,180),Image.NEAREST),(i*620,0))
z.save('hud_keys_zoom.png'); print(out.size)
