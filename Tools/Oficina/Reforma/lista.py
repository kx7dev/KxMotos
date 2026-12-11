import sys; sys.stdout.reconfigure(encoding='utf8')
from geo import *
k=int(sys.argv[1]); c=[float(x) for x in sys.argv[2].split(',')]; ps,_=ler(k)
for p in ps:
    if any(x in p.nome.lower() for x in ('wheel_','roda_','dianteira_217','traseira_299')) : continue
    a,b=p.v.min(0),p.v.max(0)
    if a[0]>c[3] or a[1]>c[4] or a[2]>c[5] or b[0]<c[0] or b[1]<c[1] or b[2]<c[2]: continue
    n=p.nome.split('/'); print(p.i,p.dono[:6] or '-','D' if p.dir else '','S' if p.skin else '','/'.join(x[-24:] for x in n[-2:]),' '.join(f'{x:.2f}' for x in a),'|',' '.join(f'{x:.2f}' for x in b),len(p.t),ilhas(p).max()+1,'|'.join(m[:22] for m in p.mats))
