# 32 Rogues pieces that could become set dressing, doors, traps and spawners (Alex, 2026-12-30).
from PIL import Image, ImageDraw
R='../../../Assets/Sprites/32_rogues/'
T=Image.open(R+'tiles.png').convert('RGBA'); I=Image.open(R+'items.png').convert('RGBA')
def t(r,c,src=T): return src.crop((c*32,r*32,c*32+32,r*32+32))
S=3
groups=[
 ('Doors (17.a-g)',[t(16,c) for c in range(7)],'wood, green wood, arched shut/open, framed shut/open, grate'),
 ('Floor (17.h-q)',[t(16,c) for c in range(7,17)],'stairs down/up, plate up/down, chute, pit, trap door, pentagram, spikes'),
 ('Keys (items 23)',[t(22,c,I) for c in range(4)],'gold, ornate, metal, primitive'),
 ('Coffins (24)',[t(23,c) for c in range(6)],'coffin shut/ajar/open, sarcophagus shut/ajar/open: spawner stages?'),
 ('Remains (22-23)',[t(21,0),t(21,1),t(22,0),t(22,1),t(22,2),t(22,3)],'bones, blood, slime'),
 ('Props (18-19, 21)',[t(17,c) for c in range(7)]+[t(18,0),t(18,1),t(20,0),t(20,1)],'chest, jar, barrel, ore sack, logs, rocks, mushrooms'),
]
W=32*S*11+40; H=sum(32*S+40 for _ in groups)+10
img=Image.new('RGBA',(W,H),(30,30,30,255)); d=ImageDraw.Draw(img); y=10
for name,tiles,note in groups:
    d.text((20,y),name+':  '+note,fill=(255,220,120)); y+=16
    for i,tl in enumerate(tiles):
        bg=Image.new('RGBA',(32*S,32*S),(0,0,0,255)); bg.alpha_composite(tl.resize((32*S,32*S),Image.NEAREST))
        img.alpha_composite(bg,(20+i*(32*S+2),y))
    y+=32*S+24
img.save('dressing.png'); print(img.size)
