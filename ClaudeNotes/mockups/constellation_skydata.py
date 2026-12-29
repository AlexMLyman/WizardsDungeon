import gzip, re, math, sys
from PIL import Image, ImageDraw, ImageFont
S='C:/Users/alexm/AppData/Local/Temp/claude/s/895663783623/scratchpad'
cat={}
for l in gzip.open(S+'/bsc/bsc5.dat.gz','rt',encoding='latin1'):
    if len(l)<107 or not l[75:77].strip() or not l[102:107].strip(): continue
    ra=int(l[75:77])+int(l[77:79])/60+float(l[79:83])/3600
    d=int(l[84:86])+int(l[86:88])/60+int(l[88:90])/3600
    if l[83]=='-': d=-d
    v=(ra,d,float(l[102:107]))
    fl,bay,sup,con=l[4:7].strip(),l[7:10].strip(),l[10].strip(),l[11:14].strip()
    if bay: cat.setdefault(bay+sup+con,v); cat.setdefault(bay+con,v)
    if fl: cat[fl+con]=v
src=open('C:/Users/alexm/Documents/Unity/WizardsDungeon/Assets/Scripts/Constellation.cs').read()
figs=[]
for name,body,lines in re.findall(r'name = "([^"]+)", stars = new\[\] \{(.*?)\},\s*lines = new\[\] \{(.*?)\}', src, re.S):
    st=[]
    for ra,dec,m in re.findall(r'new Vector3\(([-\d.]+)f, ([-\d.]+)f, (\d)', body):
        r,d=float(ra),float(dec)
        st.append(min(cat.values(),key=lambda c:((c[0]-r)*15)**2+(c[1]-d)**2))
    ln=[int(x) for x in lines.split(',')]
    figs.append((name,st,list(zip(ln[0::2],ln[1::2])),'in game'))
def F(name,names,lines):
    st=[cat[n.replace(' ','')] for n in names]
    figs.append((name,st,[(names.index(a),names.index(b)) for a,b in lines],'candidate'))
F("Ursa Minor",["Alp UMi","Del UMi","Eps UMi","Zet UMi","Bet UMi","Gam UMi","Eta UMi"],[("Alp UMi","Del UMi"),("Del UMi","Eps UMi"),("Eps UMi","Zet UMi"),("Zet UMi","Bet UMi"),("Bet UMi","Gam UMi"),("Gam UMi","Eta UMi"),("Eta UMi","Zet UMi")])
F("Delphinus",["Eps Del","Bet Del","Alp Del","Gam2Del","Del Del"],[("Eps Del","Bet Del"),("Bet Del","Alp Del"),("Alp Del","Gam2Del"),("Gam2Del","Del Del"),("Del Del","Bet Del")])
F("Canis Major",["Alp CMa","Bet CMa","Omi2CMa","Del CMa","Eps CMa","Eta CMa","Zet CMa"],[("Alp CMa","Bet CMa"),("Alp CMa","Omi2CMa"),("Omi2CMa","Del CMa"),("Del CMa","Eps CMa"),("Del CMa","Eta CMa"),("Eps CMa","Zet CMa")])
F("Hercules",["Eps Her","Zet Her","Eta Her","Pi Her","Bet Her","Del Her","Sig Her","Rho Her"],[("Eps Her","Zet Her"),("Zet Her","Eta Her"),("Eta Her","Pi Her"),("Pi Her","Eps Her"),("Zet Her","Bet Her"),("Eps Her","Del Her"),("Eta Her","Sig Her"),("Pi Her","Rho Her")])
F("Perseus",["Eta Per","Gam Per","Alp Per","Del Per","Eps Per","Zet Per","Bet Per"],[("Eta Per","Gam Per"),("Gam Per","Alp Per"),("Alp Per","Del Per"),("Del Per","Eps Per"),("Eps Per","Zet Per"),("Alp Per","Bet Per")])
F("Andromeda",["Alp And","Del And","Bet And","Gam1And","Mu And","Nu And"],[("Alp And","Del And"),("Del And","Bet And"),("Bet And","Gam1And"),("Bet And","Mu And"),("Mu And","Nu And")])
F("Auriga",["Alp Aur","Bet Aur","The Aur","Bet Tau","Iot Aur"],[("Alp Aur","Bet Aur"),("Bet Aur","The Aur"),("The Aur","Bet Tau"),("Bet Tau","Iot Aur"),("Iot Aur","Alp Aur")])
F("Pleiades",["17 Tau","19 Tau","20 Tau","23 Tau","25 Tau","27 Tau","28 Tau"],[])
F("Corvus",["Gam Crv","Del Crv","Bet Crv","Eps Crv","Alp Crv"],[("Gam Crv","Del Crv"),("Del Crv","Bet Crv"),("Bet Crv","Eps Crv"),("Eps Crv","Gam Crv"),("Eps Crv","Alp Crv")])
F("Triangulum",["Alp Tri","Bet Tri","Gam Tri"],[("Alp Tri","Bet Tri"),("Bet Tri","Gam Tri"),("Gam Tri","Alp Tri")])
F("Draco",["Gam Dra","Bet Dra","Nu2Dra","Xi Dra","Del Dra","Eps Dra","Chi Dra","Zet Dra","Eta Dra","The Dra","Iot Dra","Alp Dra","Kap Dra","Lam Dra"],
  [("Gam Dra","Bet Dra"),("Bet Dra","Nu2Dra"),("Nu2Dra","Xi Dra"),("Xi Dra","Gam Dra"),("Xi Dra","Del Dra"),("Del Dra","Eps Dra"),("Del Dra","Chi Dra"),("Chi Dra","Zet Dra"),("Zet Dra","Eta Dra"),("Eta Dra","The Dra"),("The Dra","Iot Dra"),("Iot Dra","Alp Dra"),("Alp Dra","Kap Dra"),("Kap Dra","Lam Dra")])
F("Lepus",["Alp Lep","Bet Lep","Eps Lep","Mu Lep","Gam Lep","Del Lep","Eta Lep","Zet Lep"],[("Mu Lep","Alp Lep"),("Alp Lep","Bet Lep"),("Bet Lep","Eps Lep"),("Alp Lep","Zet Lep"),("Zet Lep","Eta Lep"),("Bet Lep","Gam Lep"),("Gam Lep","Del Lep"),("Del Lep","Eta Lep")])
def proj(st):
    v=[(math.cos(math.radians(d))*math.cos(math.radians(r*15)),math.cos(math.radians(d))*math.sin(math.radians(r*15)),math.sin(math.radians(d))) for r,d,_ in st]
    c=[sum(x[i] for x in v) for i in range(3)];n=math.sqrt(sum(x*x for x in c));c=[x/n for x in c]
    up=(0,0,1); e=(up[1]*c[2]-up[2]*c[1],up[2]*c[0]-up[0]*c[2],up[0]*c[1]-up[1]*c[0]); en=math.sqrt(sum(x*x for x in e)); e=[x/en for x in e]
    nn=(c[1]*e[2]-c[2]*e[1],c[2]*e[0]-c[0]*e[2],c[0]*e[1]-c[1]*e[0])
    out=[]
    for p in v:
        k=sum(a*b for a,b in zip(p,c))
        out.append((-sum(a*b for a,b in zip(p,e))/k, sum(a*b for a,b in zip(p,nn))/k))   # east to the left
    return out
