import numpy as np
from PIL import Image, ImageDraw
import hand as h
def now(k,tall):
    hh=3; a=h.wall(h.old_courses(hh),hh)
    layers=[(1,k+1)] if not tall else [(1,k+1),(2,k+2)]
    for L,r in layers:
        y0=16*(hh-1-L); a[y0:y0+16,16:32]=h.tile(r)
    return a
def make(name,kind,courses_fn,mode,k,tall):
    hh=3; c=courses_fn(hh); ev=courses_fn is h.even_courses
    # rows: layer2 = canvas 0-15, layer1 = 16-31, layer0 = 32-47
    sh=0 if (kind=='small' or not ev) else 1
    m=np.zeros((48,48),bool)
    if kind=='small': m[19:29,18:30]=True
    elif kind=='barred': m[9:27,17:31]=True
    else:
        m[10:27,17:31]=True; m[9,18:30]=True; m[8,20:28]=True
    m=np.roll(m,sh,axis=0); h.WIN=np.zeros_like(m)
    from scipy import ndimage as ndi
    cur=now(k,tall); inner=ndi.binary_erosion(m)
    src=np.roll(cur,sh,axis=0)
    h.WIN[inner]=src[inner]
    return h.fit(c,hh,m,quoin=('frame' if mode=='quoin' else False),halo=1 if mode=='halo' else 0)
cols=[('small barred','small',2,False),('barred','barred',34,True),('arched','arch',38,True)]
rows=[('now (today)',None,None),('A  whole bricks: bricks cut back to a joint, plain surround',h.old_courses,'snap'),
      ('B  stone frame: kept outline, and the courses run through the gap as stone blocks',h.old_courses,'quoin'),
      ('C  even bricks (3 px tall, 8 wide), windows drawn on that grid',h.even_courses,'snap'),
      ('D  plaster halo: bricks kept 1 px clear of the frame',h.old_courses,'halo')]
S=h.S; cw=48*S; g=16; top=26
img=Image.new('RGB',(g+len(cols)*(cw+g), top+len(rows)*(cw+top)),(38,38,38)); d=ImageDraw.Draw(img)
for j,(rn,cf,mode) in enumerate(rows):
    y=top+j*(cw+top); d.text((g,y-16),rn,fill=(255,215,120))
    for i,(cn,kind,k,tall) in enumerate(cols):
        a=now(k,tall) if cf is None else make(cn,kind,cf,mode,k,tall)
        img.paste(h.show(a),(g+i*(cw+g),y))
        if j==0: d.text((g+i*(cw+g)+cw-90,4),cn,fill=(255,255,255))
img.save('options.png'); print(img.size)
# close-ups of the barred window, 10x
z=[]
for rn,cf,mode in rows:
    a=now(34,True) if cf is None else make('barred','barred',cf,mode,34,True)
    z.append(a[4:32,8:40])
Z=10; zi=Image.new('RGB',(len(z)*(32*Z+12)+12,28*Z+30),(38,38,38)); dz=ImageDraw.Draw(zi)
for i,a in enumerate(z):
    t=Image.fromarray(np.where(a,0,235).astype(np.uint8)).resize((32*Z,28*Z),Image.NEAREST)
    zi.paste(t,(12+i*(32*Z+12),24)); dz.text((12+i*(32*Z+12),6),['now','A whole bricks','B stone frame','C even bricks','D plaster halo'][i],fill=(255,215,120))
zi.save('closeup_barred.png')
