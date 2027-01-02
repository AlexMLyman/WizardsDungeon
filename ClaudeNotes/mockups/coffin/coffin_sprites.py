# Writes the coffin spawner's sprites into Assets/Sprites/props (Alex, 2027-01-01: option C, round 2): closed, ajar,
# then open with 0-3 hits of cracks and a dimming two-tone grey glow, two frames each (the dither shifted a pixel) so
# the glow shimmers.
from PIL import Image
exec(open('coffin2.py').read().split('\ndef cell')[0])
BAYER_SHIFT=[0]
def glow2(im, strength, shift):
    im=im.copy(); px=im.load()
    for y in range(32):
        for x in range(32):
            if px[x,y][3] and px[x,y][:3] in (K,D):
                v=(y-8)/16
                b=(BAYER[((y+shift)&3)*4+((x+shift)&3)]+0.5)/16
                h=strength*(0.25+0.9*v)
                if h-b>0.45: px[x,y]=G1+(255,)
                elif h>b: px[x,y]=G2+(255,)
    return im
out='../../../Assets/Sprites/props/'
closed.save(out+'coffin_closed.png'); ajar.save(out+'coffin_ajar.png')
for l,s in ((0,1),(1,0.75),(2,0.5),(3,0.25)):
    for f in (0,1):
        glow2(cracks(opened,l),s,f*2).save(out+f'coffin_open_{l}_{f}.png')
print('ok')
