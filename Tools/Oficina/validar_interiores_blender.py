import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=Path(__file__).resolve().parents[2];catalogo=json.loads((ROOT/'Assets/KxMotos/Resources/Pecas/catalogo_rua.json').read_text(encoding='utf-8'))['pecas'];linhas=['escape;lod;raios;falhas_normais_ou_parede'];falhas=0
for item in catalogo:
 bpy.ops.wm.open_mainfile(filepath=str(ROOT/'ArtSources/OficinaBR'/(item['id']+'.blend')))
 for lod in range(3):
  obj=bpy.data.objects.get('LOD'+str(lod));m=obj.data;m.calc_loop_triangles();bvh=BVHTree.FromPolygons([v.co for v in m.vertices],[t.vertices for t in m.loop_triangles],all_triangles=True);erros=0
  for j in range(16):
   a=j*2*math.pi/16;origem=Vector((0,item['length']-.02,0));direcao=Vector((math.cos(a),0,math.sin(a)));p,n,_,d=bvh.ray_cast(origem,direcao,.3)
   if p is None or n.dot(direcao)>-.1:erros+=1
  falhas+=erros;linhas.append(f'{item["id"]};{lod};16;{erros}')
out=ROOT/'Logs/realismo';out.mkdir(parents=True,exist_ok=True);(out/'interiores_blender.csv').write_text('\n'.join(linhas),encoding='utf-8');print('RESULTADO:',len(linhas)-1,'LODs / 528 raios;',falhas,'falhas');sys.exit(1 if falhas else 0)
