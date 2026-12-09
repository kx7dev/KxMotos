"""Preserva as junções inferiores das frentes compactas e adiciona espessura real no Blender."""
import bpy,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];PASTA=ROOT/'ArtSources/OficinaBR/Frentes';PASTA.mkdir(parents=True,exist_ok=True)
a=json.loads((PASTA/'entrada.json').read_text(encoding='utf-8-sig'))
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for item in a['malhas']:
 vs=[];faces=[];mats=[]
 for p in item['vertices']:
  z=item['ancora']+(p['z']-item['ancora'])/.88 if a.get('versao',1)==1 else p['z']
  u=max(0,min(1,(p['y']-(item['minY']+(item['maxY']-item['minY'])*.55))/max(.001,(item['maxY']-item['minY'])*.45)));u=u*u*(3-2*u)
  if a.get('versao',1)==1:z=item['ancora']+(z-item['ancora'])*(1-.08*u)
  vs.append((p['x'],z,p['y']))
 for s,sub in enumerate(item['submalhas']):
  ii=sub['indices']
  for k in range(0,len(ii),3):faces.append(tuple(reversed(ii[k:k+3])));mats.append(s)
 mesh=bpy.data.meshes.new(item['nome']);mesh.from_pydata(vs,[],faces);mesh.update();obj=bpy.data.objects.new(item['nome'],mesh);bpy.context.collection.objects.link(obj)
 for i in range(len(item['submalhas'])):obj.data.materials.append(bpy.data.materials.new(item['nome']+'_'+str(i)))
 for poly,mat in zip(mesh.polygons,mats):poly.material_index=mat;poly.use_smooth=True
 if len(item['normais'])==len(vs):mesh.normals_split_custom_set_from_vertices([(n['x'],n['z'],n['y']) for n in item['normais']])
 if len(item['uv'])==len(vs):
  layer=mesh.uv_layers.new(name='UVMap')
  for poly in mesh.polygons:
   for loop in poly.loop_indices:
    u=item['uv'][mesh.loops[loop].vertex_index];layer.data[loop].uv=(u['x'],u['y'])
 if not item.get('comEspessura',False):
  bpy.context.view_layer.objects.active=obj;obj.select_set(True);mod=obj.modifiers.new('Revestimento interno 2 mm','SOLIDIFY');mod.thickness=.002;mod.offset=-1;mod.use_even_offset=True;mod.use_rim=True;bpy.ops.object.modifier_apply(modifier=mod.name);obj.select_set(False)
 mesh=obj.data;mesh.calc_loop_triangles();nv=[];nn=[];uv=[];subs=[{'indices':[]} for _ in item['submalhas']];mapa={}
 # Desindexa cantos para conservar normais/UVs das faces externas e internas.
 for tri in mesh.loop_triangles:
  ids=[]
  for li in reversed(tri.loops):
   vertex=mesh.vertices[mesh.loops[li].vertex_index];n=mesh.corner_normals[li].vector;coord=vertex.co;v=mesh.uv_layers.active.data[li].uv if mesh.uv_layers.active else (0,0);chave=tuple(round(x,6) for x in (*coord,*n,*v))
   if chave not in mapa:mapa[chave]=len(nv);nv.append(dict(x=coord.x,y=coord.z,z=coord.y));nn.append(dict(x=n.x,y=n.z,z=n.y));uv.append(dict(x=v[0],y=v[1]))
   ids.append(mapa[chave])
  subs[tri.material_index]['indices'].extend(ids)
 item['vertices']=nv;item['normais']=nn;item['uv']=uv;item['submalhas']=subs;item['comEspessura']=True
a['versao']=2
(PASTA/'tratadas.json').write_text(json.dumps({'malhas':[dict(asset=i['asset'],vertices=len(i['vertices']),indices=sum(len(s['indices']) for s in i['submalhas'])) for i in a['malhas']]},indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(PASTA/'frentes_compactas.blend'));gerados=ROOT/'Builds/OficinaAutorias/Frentes';gerados.mkdir(parents=True,exist_ok=True);(gerados/'saida.json').write_text(json.dumps(a),encoding='utf-8');print(len(a['malhas']),'malhas com base preservada e espessura interna.')
