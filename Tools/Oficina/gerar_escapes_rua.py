"""Geometria autoral de ponteiras para o KxMotos; executar com Blender em background.
Formatos de rua inspirados em referências documentadas, sem logos ou assets de fabricantes.
Cada peça tem entrada/saída reais, parede interna, fixação e três LODs. Unidades: metros.
"""
import bpy, math, json
from pathlib import Path

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'Assets/KxMotos/Art/OficinaRua'
OUT.mkdir(parents=True,exist_ok=True)
BLENDS=ROOT/'ArtSources/OficinaBR';BLENDS.mkdir(parents=True,exist_ok=True)
STYLES=[
 dict(id='br_fortuna',nome='Estilo Fortuna',length=.53,r=.048,shape=0,finish='preto',tip=.025,cut=.25,body=.12,compat=[1,2,4]),
 dict(id='br_torbal',nome='Estilo Torbal',length=.47,r=.058,shape=0,finish='inox',tip=.028,cut=.4,body=.10,compat=[0,1,3,4]),
 dict(id='br_jeskap',nome='Estilo Jeskap',length=.32,r=.072,shape=6,finish='titanio',tip=.030,cut=.16,body=.09,compat=[0,3,4,5]),
 dict(id='br_coyote',nome='Estilo Coyote',length=.40,r=.066,shape=3,finish='carbono',tip=.027,cut=.20,body=.09,compat=[0,1,2,3,4,5]),
 dict(id='br_protork',nome='Estilo Pro Tork',length=.46,r=.054,shape=0,finish='preto',tip=.029,cut=.65,body=.07,compat=[1,4]),
 dict(id='br_dore',nome='Estilo Dore',length=.43,r=.058,shape=0,finish='inox',tip=.026,cut=.05,body=.15,compat=[1,2,4]),
 dict(id='br_gemoto',nome='Estilo Gemoto',length=.35,r=.050,shape=0,finish='preto',tip=.027,cut=.3,body=.08,compat=[1,2,4]),
 dict(id='br_curto',nome='Esportivo curto',length=.27,r=.068,shape=6,finish='carbono',tip=.031,cut=.3,body=.065,compat=[0,1,2,3,4,5]),
 dict(id='br_artesanal',nome='Artesanal em inox',length=.38,r=.062,shape=0,finish='inox',tip=.035,cut=.1,body=.15,compat=[0,1,2,3,4,5]),
 dict(id='br_direto',nome='Saída direta',length=.31,r=.032,shape=0,finish='titanio',tip=.030,cut=.35,body=.03,compat=[0,1,2,3,4,5]),
 dict(id='br_cano',nome='Somente cano',length=.25,r=.023,shape=0,finish='inox',tip=.021,cut=.4,body=.02,compat=[0,1,2,3,4,5]),
]

def pbr(name,color,metal,rough):
 m=bpy.data.materials.new(name);m.use_nodes=True
 bs=m.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(*color,1)
 bs.inputs['Metallic'].default_value=metal;bs.inputs['Roughness'].default_value=rough
 return m

def coord(x,y,z):return (x,z,y)
def mesh(name,verts,faces,mat):
 # A troca Y/Z inverte a orientação. Corrige o winding uma única vez, incluindo paredes internas.
 data=bpy.data.meshes.new(name);data.from_pydata([coord(*v) for v in verts],[],[tuple(reversed(f)) for f in faces]);data.validate();data.update()
 obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj);obj.data.materials.append(mat)
 for p in obj.data.polygons:p.use_smooth=True
 return obj

def ring_shape(a,r,shape):
 if shape==3:
  k=1+.11*math.cos(3*a);return math.cos(a)*r*k,math.sin(a)*r*k*.85
 if shape==6:
  sector=(a+math.pi/6)%(math.pi/3)-math.pi/6;k=math.cos(math.pi/6)/math.cos(sector)
  return math.cos(a)*r*k,math.sin(a)*r*k*.88
 return math.cos(a)*r,math.sin(a)*r*.91

def surface(name,sections,segments,shape,mat,cut=0,cut_z=None):
 vs=[];ff=[]
 for z,r in sections:
  for j in range(segments):
   a=j*2*math.pi/segments;x,y=ring_shape(a,r,shape)
   vs.append((x,y,z+(x*cut if cut_z is not None and abs(z-cut_z)<1e-7 else 0)))
 for k in range(len(sections)-1):
  for j in range(segments):a=k*segments+j;b=k*segments+(j+1)%segments;ff.append((a,b,b+segments,a+segments))
 return mesh(name,vs,ff,mat)

def annulus(name,z,r1,r2,n,mat,shape=0,cut=0):
 vs=[]
 for r,sh in [(r1,shape),(r2,0)]:
  for j in range(n):
   x,y=ring_shape(j*2*math.pi/n,r,sh);vs.append((x,y,z+x*cut))
 faces=[(j,(j+1)%n,(j+1)%n+n,j+n) for j in range(n)]
 return mesh(name,vs,faces,mat)

def build(style,lod,materials):
 n=(48,24,12)[lod];length=style['length'];r=style['r'];start=style['body'];end=length-.045
 inox,black,inside,body=materials
 pieces=[]
 if style['id'] in ('br_direto','br_cano'):
  sections=[(0,.020),(length*.18,r),(length,r)]
 else:
  mid_r=r*.75 if style['id']=='br_dore' else r
  sections=[(0,.020),(.018,.020),(.027,.022),(start*.80,.026),(start,r*.89),(start+.008,r),(end-.015,mid_r),(end,mid_r*.98)]
 pieces.append(surface('Corpo',sections,n,style['shape'],body,style['cut'] if style['id'] in ('br_direto','br_cano') else 0,length))
 rout=sections[-1][1]
 direto=style['id'] in ('br_direto','br_cano')
 fator=1.35 if style['shape']==6 else 1.24 if style['shape']==3 else 1.15
 if not direto:pieces.append(surface('Tampa da ponteira',[(end,rout),(end+.008,rout),(length-.012,style['tip']*fator),(length,style['tip']*fator)],n,style['shape'],black if style['finish']!='inox' else inox,style['cut'],length))
 pieces.append(annulus('Lábio da saída',length,r if direto else style['tip']*fator,style['tip'],n,inox,style['shape'],style['cut']))
 pieces.append(surface('Duto interno completo',[(length,style['tip']),(length-.065,style['tip']),(min(start,length*.25),.017),(0,.017)],n,0,inside,style['cut'],length))
 if not direto:pieces.append(annulus('Defletor interno',length-.075,style['tip'],.004,n,inside))
 pieces.append(annulus('Entrada oca',0,.020,.017,n,inox))
 if lod<2 and style['id'] not in ('br_direto','br_cano'):
  z=start+(end-start)*.57
  pieces.append(surface('Abraçadeira',[(z-.010,r+.001),(z-.009,r+.0025),(z+.009,r+.0025),(z+.010,r+.001)],n,style['shape'],inox))
  if lod==0:
   for z0 in [start+.015,end-.015]:
    pieces.append(surface('Solda de união',[(z0-.0013,r*1.002),(z0,r*1.013),(z0+.0013,r*1.002)],n,style['shape'],inox))
   # Suporte fechado de fixação com parafusos; não há adesivos/logos copiados.
   vs=[(-r*.70,-.012,z-.014),(-r*1.40,-.012,z-.014),(-r*1.40,-.012,z+.018),(-r*.70,-.012,z+.018),(-r*.70,-.006,z-.014),(-r*1.40,-.006,z-.014),(-r*1.40,-.006,z+.018),(-r*.70,-.006,z+.018)]
   pieces.append(mesh('Orelha de fixação',vs,[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],black))
 # Join by material: at most 3 draw calls in the near LOD, 2 in the far LOD.
 bpy.ops.object.select_all(action='DESELECT')
 for obj in pieces:obj.select_set(True)
 bpy.context.view_layer.objects.active=pieces[0];bpy.ops.object.join();joined=pieces[0];joined.name='LOD'+str(lod)
 # O winding explícito conserva normais voltadas para dentro no duto. Recalcular cada ilha
 # aberta como "exterior" invertia justamente essas paredes e as tornava invisíveis na boca.
 joined.data.validate();joined.data.update()
 return joined

for style in STYLES:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 colors={'preto':(.045,.05,.055),'inox':(.60,.62,.64),'titanio':(.39,.41,.44),'carbono':(.065,.07,.075)}
 mats=[pbr('Inox escovado',(.60,.62,.65),.85,.28),pbr('Acabamento térmico',(.025,.029,.034),.32,.38),pbr('Interior do cano',(.008,.009,.011),.05,.85),pbr('Corpo '+style['finish'],colors[style['finish']],.7 if style['finish']!='carbono' else .25,.34)]
 for lod in range(3):build(style,lod,mats)
 for name,point in [('Entrada',(0,0,0)),('Saida',(0,0,style['length'])),('Cima',(0,.1,0))]:
  obj=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(obj);obj.location=coord(*point)
 bpy.ops.export_scene.gltf(filepath=str(OUT/(style['id']+'.glb')),export_format='GLB',export_yup=True,export_animations=False,export_cameras=False,export_lights=False)
 bpy.ops.wm.save_as_mainfile(filepath=str(BLENDS/(style['id']+'.blend')))

(ROOT/'Assets/KxMotos/Resources/Pecas/catalogo_rua.json').write_text(json.dumps({'versao':1,'pecas':STYLES},ensure_ascii=False,indent=2),encoding='utf-8')
print('KXMOTOS: '+str(len(STYLES))+' escapes autorais, três LODs por peça')
