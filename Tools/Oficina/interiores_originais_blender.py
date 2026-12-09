"""Dutos internos de reposição, dimensionados pelas bocas medidas nas seis motos do projeto."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'ArtSources/OficinaBR/Interiores';OUT.mkdir(parents=True,exist_ok=True)
def v(d):return Vector((d['x'],d['y'],d['z']))
for tipo in range(6):
 d=json.loads((ROOT/f'Logs/realismo/contato_antes/moto_{tipo}.json').read_text(encoding='utf-8-sig'))
 boca=v(d['boca']);eixo=v(d['eixo']).normalized();r=d['raio'];q=eixo.to_track_quat('Z','Y');vs=[];fs=[];n=36
 bocas=[boca]
 if tipo==3:bocas.append(Vector((.2443,.5219,-.7613)))
 for origem in bocas:
  inicio=len(vs)
  # Parede interna com espessura no lábio; fundo é um defletor metálico com passagem central.
  for z,raio in [(0,r*1.06),(-.001,r),(-.045,r),(-.08,r*.85),(-.08,r*.14)]:
   for j in range(n):a=j*2*math.pi/n;vs.append(origem+q@Vector((math.cos(a)*raio,math.sin(a)*raio,z)))
  for k in range(4):
   for j in range(n):a=inicio+k*n+j;b=inicio+k*n+(j+1)%n;fs.append((a,b,b+n,a+n))
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 # Troca de eixos/reflexão + winding, como no gerador de ponteiras.
 mesh=bpy.data.meshes.new(f'Duto original {tipo}');mesh.from_pydata([(p.x,p.z,p.y) for p in vs],[],[tuple(reversed(f)) for f in fs]);mesh.validate();mesh.update()
 obj=bpy.data.objects.new(mesh.name,mesh);bpy.context.collection.objects.link(obj)
 mat=bpy.data.materials.new('Aço interno carbonizado');mat.diffuse_color=(.018,.02,.024,1);mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.018,.02,.024,1);bs.inputs['Metallic'].default_value=.25;bs.inputs['Roughness'].default_value=.8;obj.data.materials.append(mat)
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/f'original_{tipo}.blend'))
 # Exporta a malha calculada pelo Blender, preservando a orientação ao voltar ao Unity.
 mesh.calc_loop_triangles();vertices=[{'x':p.co.x,'y':p.co.z,'z':p.co.y} for p in mesh.vertices];tri=[]
 for t in mesh.loop_triangles:tri.extend(reversed(t.vertices))
 (OUT/f'original_{tipo}.json').write_text(json.dumps({'vertices':vertices,'indices':tri}),encoding='utf-8')
print('Seis interiores originais com espessura, paredes e defletor, incluindo saída dupla da CB500X.')
