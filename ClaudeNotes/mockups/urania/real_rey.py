# Re-renders the familiar constellations from Urania's Mirror with lines redrawn so the stick figure itself reads
# (in the spirit of H. A. Rey; our own lines, not his drawings). Mockup, 2026-12-28.
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import skydata, allfigs
def F(name, names, lines):
    st=[skydata.cat[n.replace(' ','')] for n in names]
    skydata.figs.insert(0,(name,st,[(names.index(a),names.index(b)) for a,b in lines],'rey'))
U=lambda s:[x+' UMa' for x in s.split()]
F('Ursa Major',U('Alp Bet Gam Del Eps Zet Eta 23 Omi Ups The Iot Kap Chi Nu Psi Mu Lam'),
  [(a+' UMa',b+' UMa') for a,b in [('Eta','Zet'),('Zet','Eps'),('Eps','Del'),('Del','Alp'),('Alp','Bet'),('Bet','Gam'),('Gam','Del'),
   ('Alp','23'),('23','Omi'),('23','Ups'),('Ups','The'),('The','Iot'),('The','Kap'),('Gam','Chi'),('Chi','Nu'),('Bet','Psi'),('Psi','Mu'),('Mu','Lam')]])
O=lambda s:[x+' Ori' for x in s.split()]
F('Orion',O('Alp Gam Lam Del Eps Zet Kap Bet Mu Xi Nu Pi3 Pi2 Pi1 Pi4 Pi5'),
  [(a+' Ori',b+' Ori') for a,b in [('Lam','Alp'),('Lam','Gam'),('Alp','Zet'),('Gam','Del'),('Del','Eps'),('Eps','Zet'),('Zet','Kap'),('Del','Bet'),
   ('Alp','Mu'),('Mu','Xi'),('Xi','Nu'),('Gam','Pi3'),('Pi3','Pi2'),('Pi2','Pi1'),('Pi3','Pi4'),('Pi4','Pi5')]])
C=lambda s:[x+' Cas' for x in s.split()]
F('Cassiopeia',C('Eps Del Gam Alp Bet'),[(a+' Cas',b+' Cas') for a,b in [('Eps','Del'),('Del','Gam'),('Gam','Alp'),('Alp','Bet')]])
rep=[]
for fn in ['Ursa_Major','Orion','Cassiopeia']: allfigs.do_plate(fn,allfigs.PLATES[fn],rep)
print(rep)
