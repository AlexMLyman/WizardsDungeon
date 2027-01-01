# Prison gate leaf, 33x33 (Alex chose B, 2026-12-31): the 32 Rogues cell door's bars with the windows cut out so you see
# through, the bars in the torch door's greys, and its lock plate in the metal key's blue. Pack rows 3-30 become 5-32;
# the 26 pack columns become 27 (the middle window doubled a column) laid over x 3-29, the outer column under the frame.
from PIL import Image
T=Image.open('../../../Assets/Sprites/32_rogues/tiles.png').convert('RGBA')
g=T.crop((192,512,224,544)).load()
BAR=(110,112,120,255); SHADE=(62,62,70,255); HOLE=(12,19,23,255)
LOCK=(165,181,212,255); LOCKDARK=(76,99,224,255)
def leaf():
    im=Image.new('RGBA',(33,33)); p=im.load()
    for y in range(5,33):
        sy=y-2
        for x in range(3,30):
            i=x-3; sx=3+(i if i<=12 else i-1)
            c=g[sx,sy][:3]
            lock = 18<=sy<=22 and 22<=sx<=27
            if c==(12,19,23):
                if lock: p[x,y]=HOLE      # the keyhole stays dark
                continue
            if lock: p[x,y]=LOCK if c==(90,88,117) else LOCKDARK
            else: p[x,y]=BAR if c==(90,88,117) else SHADE
    # the lock plate gets a dark rim on its open side so it reads as a plate, not more bar
    return im
if __name__=='__main__':
    leaf().save('../../../Assets/Sprites/doors/gate_leaf.png')
    from torchdoor33 import frame
    d=frame(); d.alpha_composite(leaf()); d.resize((264,264),Image.NEAREST).save('gate33.png'); print('ok')
