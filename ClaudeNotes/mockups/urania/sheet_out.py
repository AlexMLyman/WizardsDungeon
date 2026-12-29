from PIL import Image, ImageDraw
import glob, sys
fs=sorted(glob.glob('out/*.png')); ims=[]
for f in fs:
    i=Image.open(f); s=300/max(i.size); ims.append(i.resize((int(i.width*s),int(i.height*s)),Image.NEAREST))
cols=8; C=310; rows=(len(ims)+cols-1)//cols
sh=Image.new('RGB',(cols*C,rows*C),(30,30,30))
for k,i in enumerate(ims): sh.paste(i,((k%cols)*C,(k//cols)*C))
sh.save(sys.argv[1] if len(sys.argv)>1 else 'out_sheet.png'); print(len(ims))
