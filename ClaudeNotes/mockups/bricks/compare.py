import sys
from PIL import Image, ImageDraw
def load(p):
    w=Image.open(p).convert('RGBA'); H=w.height
    return lambda k: w.crop((0,H-16*(k+1),16,H-16*k))
def piece(row,k,two,par):
    n=4
    im=Image.new('RGBA',(48,16*n))
    for L in range(n):
        v=(L+par)%2
        for c in range(3):
            t=row(v)
            if c==1:
                if two and L in (1,2): t=row(k+v) if L==1 else row(k+2+v)
                if not two and L==1: t=row(k+v)
            im.alpha_composite(t,(16*c,16*n-16*(L+1)))
    return im.crop((4,8,44,56))
a=load(sys.argv[1]); b=load(sys.argv[2])
items=[(int(x[1:]),x[0]=='d') for x in sys.argv[4].split(',')]
cells=[]
for k,two in items:
    for par in (0,1): cells.append((k,two,par))
cols=6
rows=(len(cells)+cols-1)//cols
CW=40*2+6+10; CH=48+10
out=Image.new('RGBA',(cols*CW,rows*CH),(70,0,70,255))
for i,(k,two,par) in enumerate(cells):
    x=(i%cols)*CW; y=(i//cols)*CH
    out.alpha_composite(piece(a,k,two,par),(x,y)); out.alpha_composite(piece(b,k,two,par),(x+46,y))
out=out.resize((out.width*4,out.height*4),Image.NEAREST); d=ImageDraw.Draw(out)
for i,(k,two,par) in enumerate(cells):
    d.text(((i%cols)*CW*4+2,(i//cols)*CH*4+192),f'{k} v{par}  before | after',fill=(255,200,80))
out.save(sys.argv[3])
