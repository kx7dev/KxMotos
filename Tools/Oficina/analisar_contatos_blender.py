"""Auditoria de proximidade no Blender usando as malhas efetivamente posadas no Unity."""
import bpy,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[2]
QA=Path('C:/Users/kx/AppData/Local/Temp/KxMotos-Grau-20261206')
def vec(d):return Vector((d['x'],d['y'],d['z']))
lines=['etapa;moto;pe;vertices;distancia_minima;vertices_superficie_4mm;vertices_lado_interno_3cm']
for etapa,pasta in [('antes',ROOT/'Logs/realismo/contato_antes'),('depois',QA/'Logs/realismo/contato')]:
 for path in sorted(pasta.glob('moto_*.json')):
  d=json.loads(path.read_text(encoding='utf-8-sig'));vs=[];fs=[]
  for obj in d['objetos']:
   inicio=len(vs);vs.extend(vec(v) for v in obj['vertices']);ii=obj['indices'];fs.extend(tuple(inicio+ii[k+j] for j in range(3)) for k in range(0,len(ii),3))
  bvh=BVHTree.FromPolygons(vs,fs,all_triangles=True)
  for p in d['pes']:
   minimo=100;contato=0;dentro=0;perto=[]
   for item in p['vertices']:
    v=vec(item);hit=bvh.find_nearest(v)
    if hit[0] is None:continue
    minimo=min(minimo,hit[3]);contato+=hit[3]<.004;dentro+=hit[3]<.03 and (v-hit[0]).dot(hit[1])<-.002
    if hit[3]<.015:perto.append(v)
   lines.append(f"{etapa};{path.stem};{p['nome']};{len(p['vertices'])};{minimo:.6f};{contato};{dentro}")
   if etapa=='depois' and perto:print('CONTATO',path.stem,p['nome'],[(round(min(a[k] for a in perto),3),round(max(a[k] for a in perto),3)) for k in range(3)])
out=ROOT/'Logs/realismo/contato_medidas.csv';out.write_text('\n'.join(lines),encoding='utf-8');print('\n'.join(lines))
