from pathlib import Path
import sys
d=Path('evidence/T-127')
a=sys.argv[1]
log=(d/(a+'.log')).read_text().splitlines()
if a.startswith("lab"):
    frames=[(float(x[1]),int(x[3])) for x in (l.split() for l in (d/a/'obs.log').read_text().splitlines()) if x[0]=='frame']
    for l in log:
        if l.startswith('variant'): v=l.split()[1]
        if l.startswith('open'):
            t=float(l.split()[2])
            f=[('sample-%d'%i,round(u-t,2)) for u,n in frames if 0<u-t<850 for i in [n]]
            print(v+l.split()[1],f[-1][0],*('%s:%.2f'%x for x in f))
else:
    f=[]
    for l in log:
        if l.startswith('sample '): f.append(l.split()[1:3])
        if 'frames ' in l:
            n=l.split()[0]
            print(n,n+'-final',*(n+'-sample-'+i+':'+t for i,t in f))
            f=[]
