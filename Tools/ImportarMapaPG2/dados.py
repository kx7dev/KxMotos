# Gera Resources/Mapas/ProjetoGrau2_ruas.json: pontos de rua (das faixas de tráfego RTC), spawn e sol original.
import sys,os,re,json,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from scn import Scene
from xf import World,fwd
S=Scene(sys.argv[1]); W=World(S); out=sys.argv[2]
roots={S.name_tf(r):r for r in S.roots()}
def num(n):
    m=re.search(r'(\d+)\s*$',n); return int(m.group(1)) if m else -1
lanes=[]
for grp in ['RTC Lanes']:
    for lane in S.children[roots['--- TRAFEGO ---']]:
        if S.name_tf(lane)!=grp: continue
        for ln in S.children[lane]:
            wps=sorted(S.children.get(ln,[]),key=lambda t:num(S.name_tf(t)))
            pts=[W.get(t)[0] for t in wps]
            if len(pts)>=2: lanes.append((S.name_tf(ln),pts))
STEP=6.0
pts=[]
for name,L in lanes:
    for a,b in zip(L,L[1:]):
        d=math.dist(a,b)
        if d<0.01 or d>80: continue   # salto grande = fim/começo de trecho: não liga
        dx,dz=(b[0]-a[0])/d,(b[2]-a[2])/d
        n=max(1,int(d//STEP))
        for k in range(n):
            t=k/n; pts.append([round(a[0]+(b[0]-a[0])*t,2),round(a[1]+(b[1]-a[1])*t,2),round(a[2]+(b[2]-a[2])*t,2),round(dx,3),round(dz,3)])
# spawn: ponto de rua mais perto da moto estacionada do centro (perto da delegacia/pátio)
alvo=(204.9,12.7,374.1)
best=min(range(len(pts)),key=lambda i:(pts[i][0]-alvo[0])**2+(pts[i][2]-alvo[2])**2)
pts.insert(0,pts.pop(best))
sun=None
il=roots['--- ILUMINACAO ---']
for t in S.subtree(il):
    if S.name_tf(t)=='Directional Light':
        p,q,s=W.get(t); g=S.tf_go[t]
        for c in S.comp_of[g]:
            if S.ctype(c)==108:
                b=S.body(c)
                col=re.search(r'm_Color: \{r: ([\d.]+), g: ([\d.]+), b: ([\d.]+)',b).groups()
                inten=re.search(r'm_Intensity: ([\d.]+)',b).group(1)
                sun={'rot':[round(x,5) for x in q],'cor':[float(x) for x in col],'intensidade':float(inten)}
data={'versao':1,'nome':'Projeto Grau 2','cena':'KxMapa_ProjetoGrau2','sol':sun,
      'ruas':[v for p in pts for v in p],'faixas':len(lanes)}
os.makedirs(os.path.dirname(out),exist_ok=True)
json.dump(data,open(out,'w',encoding='utf-8'),separators=(',',':'))
print('faixas',len(lanes),'pontos',len(pts),'spawn',pts[0],'sol',sun,'KB',os.path.getsize(out)//1024)
