import json,sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
PASTA=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else Path(__file__).resolve().parents[2]/'Logs/realismo/suportes'
v=lambda d:Vector((d['x'],d['y'],d['z']))
falhas=0;linhas=['moto;pe;distancia;desnivel;superficie;resultado']
for path in sorted(PASTA.glob('*.json')):
 d=json.loads(path.read_text());vs=[];fs=[];nomes=[]
 for o in d['objetos']:
  inicio=len(vs);vs.extend(v(p) for p in o['vertices']);ii=o['indices'];fs.extend(tuple(inicio+ii[k+j] for j in range(3)) for k in range(0,len(ii),3));nomes.extend([o['nome']]*(len(ii)//3))
 bvh=BVHTree.FromPolygons(vs,fs,all_triangles=True)
 contatos=d.get('contatos') or [dict(d['piloto'],x=-d['piloto']['x']),d['piloto'],dict(d['garupa'],x=-d['garupa']['x']),d['garupa']]
 for i,c in enumerate(contatos):
  p=v(c);h=bvh.find_nearest(p);ray=bvh.ray_cast(p+Vector((0,.025,0)),Vector((0,-1,0)),.06);dy=p.y-ray[0].y if ray[0] is not None else 1
  ok=h[3]<.008 and abs(dy)<.008;falhas+=not ok
  linhas.append(f'{path.stem};{i};{h[3]:.6f};{dy:.6f};{nomes[h[2]]};'+('PASSOU' if ok else 'FALHOU'))
(PASTA/'apoios.csv').write_text('\n'.join(linhas),encoding='utf-8');print('\n'.join(linhas));print('RESULTADO',len(linhas)-1,falhas)
sys.exit(1 if falhas else 0)
