import sys; 
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from skydata import figs, proj
def markers(name):
    a=np.asarray(Image.open(name+'.jpg').convert('L')).astype(float)
    dark=a<70
    core=nd.binary_opening(dark,structure=np.ones((5,5)))
    lab,n=nd.label(core)
    pts=[]
    for i,sl in enumerate(nd.find_objects(lab),1):
        h=sl[0].stop-sl[0].start; w=sl[1].stop-sl[1].start
        if 4<=h<=60 and 4<=w<=60 and 0.4<h/w<2.5:
            y,x=nd.center_of_mass(lab[sl]==i); pts.append((sl[1].start+x, sl[0].start+y, (lab[sl]==i).sum()))
    return np.array(pts)
def sim(src,dst):
    # least squares similarity z' = a z + b in complex numbers
    s=src[:,0]+1j*src[:,1]; d=dst[:,0]+1j*dst[:,1]
    A=np.stack([s,np.ones_like(s)],1); (a,b),*_=np.linalg.lstsq(A,d,rcond=None); return a,b
def fit(name,figname,guess):
    f=[x for x in figs if x[0]==figname][0]; st=f[1]
    P=np.array(proj(st)); P[:,1]*=-1   # image y down
    M=markers(name)
    idx=list(guess); a,b=sim(P[idx],np.array([guess[i] for i in idx]))
    for it in range(4):
        z=a*(P[:,0]+1j*P[:,1])+b
        pairs=[]
        for k,q in enumerate(z):
            d=np.hypot(M[:,0]-q.real,M[:,1]-q.imag); j=d.argmin()
            if d[j]<60: pairs.append((k,M[j,:2]))
        a,b=sim(P[[k for k,_ in pairs]],np.array([m for _,m in pairs]))
    z=a*(P[:,0]+1j*P[:,1])+b
    err=[np.hypot(M[:,0]-q.real,M[:,1]-q.imag).min() for q in z]
    print(name,len(M),'markers; matched',len(pairs),'of',len(st),'residual px',np.round(err,1))
    return a,b,P
if __name__=='__main__':
    print(fit('leo','Leo',{0:(1196,1736),6:(562,1378),7:(230,1526),2:(1080,1406)})[0])
    print(fit('scorpio','Scorpius',{0:(984,1410),1:(1394,1116),6:(780,1906)})[0])
