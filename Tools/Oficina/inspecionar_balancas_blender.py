import bpy,json,math,sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];SRC=Path('C:/Users/kx/AppData/Local/Temp/KxMotos-Grau-20261206/Builds/AutoriaBalancas/entrada');OUT=ROOT/'Builds/AutoriaBalancas/inspecao';OUT.mkdir(parents=True,exist_ok=True)
for tipo in range(6):
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);d=json.loads((SRC/f'moto_{tipo}.json').read_text());rows=[]
 for pi,p in enumerate(d['pecas']):
  vs=[Vector((v['x'],v['z'],v['y'])) for v in p['vertices']];faces=[]
  for sub in p['submalhas']:
   ii=sub['indices'];faces.extend(tuple(reversed(ii[k:k+3])) for k in range(0,len(ii),3))
  me=bpy.data.meshes.new(str(pi));me.from_pydata(vs,[],faces);me.update();obj=bpy.data.objects.new(f'{pi:03d} {p["nome"]}',me);bpy.context.collection.objects.link(obj);obj['caminho_unity']=p['caminho'];obj['gira']=p['gira'];obj.color=(.14,.42,.85,1) if p['gira'] else (.65,.65,.65,1)
  # Componentes por posição soldada: mantém o índice da face original para autoria e recorte exato.
  pai=list(range(len(faces)));first={}
  def find(i):
   while pai[i]!=i:pai[i]=pai[pai[i]];i=pai[i]
   return i
  for fi,face in enumerate(faces):
   for vi in face:
    q=vs[vi];key=tuple(round(v*10000) for v in q)
    if key in first:
     a,b=find(fi),find(first[key]);pai[a]=b
    else:first[key]=fi
  groups={}
  for fi in range(len(faces)):groups.setdefault(find(fi),[]).append(fi)
  comps=[]
  for fs in groups.values():
   ids=set(v for f in fs for v in faces[f]);lo=Vector((1e9,1e9,1e9));hi=-lo
   for vi in ids:
    v=vs[vi]
    for ax in range(3):lo[ax]=min(lo[ax],v[ax]);hi[ax]=max(hi[ax],v[ax])
   centro=(lo+hi)*.5;size=hi-lo
   if len(fs)>=20 and centro.y<.05 and centro.z<.85:rows.append(dict(peca=pi,componente=len(comps),faces=len(fs),centro=[round(centro.x,4),round(centro.z,4),round(centro.y,4)],tamanho=[round(size.x,4),round(size.z,4),round(size.y,4)]))
   comps.append(fs)
  (OUT/f'{tipo}_{pi}_componentes.json').write_text(json.dumps(comps),encoding='utf-8')
 (OUT/f'moto_{tipo}_componentes.json').write_text(json.dumps(rows),encoding='utf-8')
 scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.display.shading.light='STUDIO';scene.display.shading.color_type='OBJECT';scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True;scene.world.color=(.06,.06,.06);scene.render.resolution_x=1400;scene.render.resolution_y=900;scene.render.resolution_percentage=100
 camdata=bpy.data.cameras.new('Lateral');cam=bpy.data.objects.new('Lateral',camdata);scene.collection.objects.link(cam);scene.camera=cam;cam.location=(4,-.5,.6);alvo=Vector((0,-.45,.5));cam.rotation_euler=(alvo-cam.location).to_track_quat('-Z','Y').to_euler();camdata.type='ORTHO';camdata.ortho_scale=1.5;scene.render.filepath=str(OUT/f'moto_{tipo}.png');bpy.ops.render.render(write_still=True)
 bpy.ops.wm.save_as_mainfile(filepath=str(OUT/f'base_{tipo}.blend'),compress=True)
 print('INSPECAO',tipo,'pecas',len(d['pecas']),'componentes',len(rows))
