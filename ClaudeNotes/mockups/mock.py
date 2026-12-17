from PIL import Image,ImageDraw,ImageFont
import math,random
P='../../Assets/Sprites/'
F='../../Assets/kenney/Fonts/'
items=Image.open(P+'32_rogues/items.png').convert('RGBA');rog=Image.open(P+'32_rogues/rogues.png').convert('RGBA')
ken=Image.open(P+'1-bit/colored-transparent_packed.png').convert('RGBA')
it=lambda c,r:items.crop((c*32,r*32,c*32+32,r*32+32))
K=lambda c,r:ken.crop((c*16,r*16,c*16+16,r*16+16))
staff=Image.open(P+'weapons/staff.png').convert('RGBA')
def tint(im,col):
    o=Image.new('RGBA',im.size)
    for y in range(im.height):
        for x in range(im.width):
            if im.getpixel((x,y))[3]>0:o.putpixel((x,y),col+(255,))
    return o
D,R,B,L,W=(104,16,34),(172,38,44),(236,72,62),(255,158,130),(255,240,220)
def up(im,s):return im.resize((int(im.width*s),int(im.height*s)),0)
def font(n,s):return ImageFont.truetype(F+n,s)
