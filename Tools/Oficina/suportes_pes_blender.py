"""Completa apoios ausentes/dobrados e o piso da PCX, com fixações individuais no chassi."""
import bpy,json,math,os
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'ArtSources/OficinaBR/Apoios';OUT.mkdir(parents=True,exist_ok=True)
contatos=[(.21,.443,-.645),(.255,.40,-.52),(.25,.345,-.29),(.275,.54,-.50),(.27,.55,-.40),(.27,.56,-.40)]
montagens=[(.2198,.439,-.645),(.1306,.2507,-.4315),(.173,.334,-.291),(.224,.525,-.535),(.201,.526,-.436),(.161,.517,-.372)]
for tipo in range(9):
 if os.environ.get('KX_TIPOS') and str(tipo) not in os.environ['KX_TIPOS'].split(','):continue
 novo=None
 if tipo>=6:novo=json.loads((ROOT/'ArtSources/KxBlender/Novas'/('brutale','africa','ducati')[tipo-6]/'apoios_montagem.json').read_text(encoding='utf8'))
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);niveis=[]
 for lod,n in enumerate((24,12,8)):
  vertices=[];faces=[];materiais=[]
  def caixa(nome,centro,escala,mat):
   c=Vector(centro);e=Vector(escala)*.5;inicio=len(vertices)
   for x,y,z in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]:vertices.append(c+Vector((e.x*x,e.y*y,e.z*z)))
   for f in [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]:faces.append(tuple(inicio+i for i in f));materiais.append(mat)
  def tubo(a,b,r,mat):
   a,b=Vector(a),Vector(b);q=(b-a).to_track_quat('Z','Y');inicio=len(vertices)
   for p in (a,b):
    for j in range(n):t=j*2*math.pi/n;vertices.append(p+q@Vector((math.cos(t)*r,math.sin(t)*r,0)))
   faces.append(tuple(inicio+j for j in reversed(range(n))));materiais.append(mat);faces.append(tuple(inicio+n+j for j in range(n)));materiais.append(mat)
   for j in range(n):k=(j+1)%n;faces.append((inicio+j,inicio+k,inicio+n+k,inicio+n+j));materiais.append(mat)
  # XJ6 conserva as pedaleiras traseiras nativas, medidas na malha; os demais modelos
  # recebem o conjunto aberto que faltava na posição de uso. Nenhum pé apoia num ponto vazio.
  if tipo!=0:
   for lado in (-1,1):
    if novo:
     ladoDados=novo['lados'][0 if lado<0 else 1];c=Vector(ladoDados['contato']);m=Vector(ladoDados['montagemA']);m2=Vector(ladoDados['montagemB'])
    else:c=Vector(contatos[tipo]);c.x*=lado;m=Vector(montagens[tipo]);m.x*=lado;m2=m+Vector((0,.045,.035))
    centro=c-Vector((0,.013,0));base=Vector((c.x-lado*.045,centro.y,c.z));fim=Vector((c.x+lado*.045,centro.y,c.z))
    tubo(m,base,.009,0);tubo(m2,base,.0065,0);tubo(base,fim,.013,1)
    if lod==0:
     for j in range(7):x=base.x+(fim.x-base.x)*(j+.5)/7;tubo((x-.001,centro.y,c.z),(x+.001,centro.y,c.z),.014,1)
    tubo(m-Vector((lado*.006,0,0)),m+Vector((lado*.006,0,0)),.014,0)
  if tipo==2:
   # Piso antes aberto: face de borracha de 6 mm, alinhada às bordas originais do assoalho.
   for lado in (-1,1):caixa('Piso',(lado*.148,.163,.15),(.112,.006,.40),1)
  mesh=bpy.data.meshes.new(f'Apoios {tipo} LOD{lod}');mesh.from_pydata([(p.x,p.z,p.y) for p in vertices],[],[tuple(reversed(f)) for f in faces]);mesh.update();obj=bpy.data.objects.new(mesh.name,mesh);bpy.context.collection.objects.link(obj)
  for name,cor,metal in [('Fixações em aço',(.09,.10,.11,1),.8),('Borracha antiderrapante',(.025,.026,.028,1),.05)]:
   mat=bpy.data.materials.new(name);mat.diffuse_color=cor;mat.use_nodes=True;bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=cor;bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=.65;obj.data.materials.append(mat)
  for f,mat in zip(mesh.polygons,materiais):f.material_index=mat
  mesh.calc_loop_triangles();subs=[[],[]]
  for t in mesh.loop_triangles:subs[t.material_index].extend(reversed(t.vertices))
  niveis.append({'vertices':[dict(x=p.co.x,y=p.co.z,z=p.co.y) for p in mesh.vertices],'metal':subs[0],'borracha':subs[1]})
 payload={'niveis':niveis}
 if novo:payload['contatos']=[novo['pilotoL'],novo['pilotoR'],novo['lados'][0]['contato'],novo['lados'][1]['contato']];payload['contatos']=[dict(zip(('x','y','z'),v)) for v in payload['contatos']]
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/f'apoios_{tipo}.blend'));(OUT/f'apoios_{tipo}.json').write_text(json.dumps(payload),encoding='utf-8')
print('Apoios individuais, fixações e três LODs por chassi; assoalho da PCX preenchido.')
