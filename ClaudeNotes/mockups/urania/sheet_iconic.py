# Contact sheet: the proposed constellation set in three groups. Mockup, 2026-12-28.
from PIL import Image, ImageDraw
rows=[("Familiar sky",[('out/Ursa_Major.png','Ursa Major'),('iconic/Orion.png','Orion'),('iconic/Cassiopeia.png','Cassiopeia'),
                       ('out/Leo.png','Leo'),('out/Scorpius.png','Scorpius'),('out/Canis_Major.png','Canis Major')]),
      ("Wizard's sky (made up, from old engravings)",[('wizard/%s.png'%n,n.replace('Dragon2','Dragon')) for n in ['Dragon2','Owl','Skull','Flask','Key','Moon','Ouroboros']]),
      ("Zodiac signs as constellations",[('iconic/%s.png'%n,n) for n in ['Aries','Taurus','Cancer','Leo','Scorpio','Pisces']])]
T=300; PAD=34
sheet=Image.new('RGB',(7*(T+10)+20,len(rows)*(T+PAD+30)+10)); d=ImageDraw.Draw(sheet)
y=10
for title,items in rows:
    d.text((14,y),title.upper(),fill=(150,230,210)); y+=20
    for k,(fn,lab) in enumerate(items):
        im=Image.open(fn)
        if fn.startswith('out/'): im=im.crop((0,22,im.width,im.height))   # drop the baked-in label
        s=T/max(im.size); im=im.resize((max(1,int(im.width*s)),max(1,int(im.height*s))),Image.NEAREST)
        x=14+k*(T+10); sheet.paste(im,(x+(T-im.width)//2,y+(T-im.height)//2)); d.text((x,y+T+4),lab,fill=(236,255,246))
    y+=T+PAD
sheet.save('../constellation_set.png'); print(sheet.size)
