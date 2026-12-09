import json,sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[2];PASTA=Path(sys.argv[sys.argv.index('--')+1]) if '--' in sys.argv else ROOT/'Logs/realismo/matriz_pes'
v=lambda d:Vector((d['x'],d['y'],d['z']))
linhas=['arquivo;pe;distancia_minima;vertices_perto;vertices_dentro;resultado'];falhas=0
for path in sorted(PASTA.glob('*.json')):
 d=json.loads(path.read_text(encoding='utf-8-sig'));vs=[];fs=[]
 for obj in d['objetos']:
  inicio=len(vs);vs.extend(v(p) for p in obj['vertices']);ii=obj['indices'];fs.extend(tuple(inicio+ii[k+j] for j in range(3)) for k in range(0,len(ii),3))
 if not fs and '_nenhuma_' not in path.name:raise RuntimeError('Geometria de escape ausente: '+path.name)
 bvh=BVHTree.FromPolygons(vs,fs,all_triangles=True) if fs else None
 for pe in d['pes']:
  minimo=100;dentro=0;perto=0
  if bvh:
   for pt in pe['vertices']:
    p=v(pt);h=bvh.find_nearest(p)
    if h[0] is None:continue
    minimo=min(minimo,h[3]);perto+=h[3]<.003;dentro+=h[3]<.03 and (p-h[0]).dot(h[1])<-.002
  ok=minimo>=.003 and dentro==0;falhas+=not ok;linhas.append(f'{path.stem};{pe["nome"]};{minimo:.6f};{perto};{dentro};'+('PASSOU' if ok else 'FALHOU'))
  if not ok:print(linhas[-1])
(PASTA/'malha_blender.csv').write_text('\n'.join(linhas),encoding='utf-8');(PASTA/'malha_resumo.txt').write_text(f'{len(linhas)-1} pés/montagens/estados auditados no Blender; {falhas} falhas. Distância de superfície e lado da normal amostrados nos vértices do calçado real; não é detector universal de toda interseção entre triângulos.\n',encoding='utf-8');print('RESULTADO',len(linhas)-1,falhas)
sys.exit(1 if falhas else 0)
