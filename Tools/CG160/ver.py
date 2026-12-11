"""blender -b CG160_KxMotos.blend -P ver.py -- <saida.png> <dir;dir> [largura] [alvo x,y,z] [esconder a,b]  (conferência rápida, cores por função)"""
import bpy, sys
from mathutils import Vector
A=sys.argv[sys.argv.index('--')+1:];sc=bpy.context.scene
COR={'Pintura_cg':((.012,.03,.30),.35,.25),'cg_plastico_fosco':((.02,.02,.021),0,.6),'cg_plastico_texturizado':((.016,.016,.017),0,.7),'cg_quadro':((.015,.015,.016),.3,.35),'cg_aluminio_fundido':((.55,.55,.56),.9,.45),'cg_aluminio_acetinado':((.62,.62,.63),1,.3),'cg_motor_escuro':((.03,.03,.032),.4,.45),'cg_cromado':((.85,.85,.87),1,.08),'cg_tubo_preto':((.02,.02,.021),.2,.5),'cg_mola_escura':((.02,.02,.02),.3,.35),'cg_parafuso':((.6,.6,.62),1,.3),'cg_disco_usinado':((.6,.6,.62),1,.35),'cg_borracha_pneu':((.02,.02,.02),0,.85),'cg_borracha':((.02,.02,.02),0,.8),'cg_aro_liga':((.018,.018,.019),.3,.4),'cg_banco_courino':((.02,.02,.021),0,.65),'cg_corrente':((.35,.34,.32),1,.4),'cg_selo_prata':((.8,.8,.8),.6,.3),'cg_selo_vermelho':((.7,.01,.01),0,.4),'cg_selo_branco':((.8,.8,.8),0,.4),'cg_espelho':((.9,.9,.9),1,.02),'cg_refletor':((.5,.01,.01),0,.3),'cg_placa_br':((.8,.8,.82),0,.5),'cg_tela':((.0,.15,.5),0,.2),'cg_farol_interno':((.8,.8,.8),1,.1),'cg_pisca_interno':((.8,.5,.2),.6,.2),'cg_lanterna_lente':((.5,.005,.005),0,.1),'cg_lanterna_fundo':((.6,.6,.6),1,.2),'cg_tubo_interno':((.006,.006,.006),0,.9),'cg_aviso_laranja':((.8,.25,0),0,.5)}
for m in bpy.data.materials:
    m.use_nodes=True;b=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
    if not b: continue
    if 'vidro' in m.name:b.inputs['Alpha'].default_value=.15;b.inputs['Roughness'].default_value=.03;m.surface_render_method='BLENDED';continue
    if m.name in COR:c,me,r=COR[m.name];b.inputs['Base Color'].default_value=(*c,1);b.inputs['Metallic'].default_value=me;b.inputs['Roughness'].default_value=r
esc=A[4].split(',') if len(A)>4 else []
for o in bpy.data.objects:
    if o.type=='MESH' and any(o.name.startswith(e) for e in esc if e):o.hide_render=True
w=bpy.data.worlds.new('w');sc.world=w;w.use_nodes=True;bg=next(n for n in w.node_tree.nodes if n.type=='BACKGROUND');bg.inputs[0].default_value=(.75,.8,.88,1);bg.inputs[1].default_value=.8
for p,e,s in (((2,3,3),180,2),((-3,1,2),120,2),((0,-3,2.5),140,2)):
    l=bpy.data.lights.new('l','AREA');l.energy=e;l.size=s;o=bpy.data.objects.new('l',l);sc.collection.objects.link(o);o.location=p;o.rotation_euler=(Vector((0,0,.6))-Vector(p)).to_track_quat('-Z','Y').to_euler()
sc.render.engine='BLENDER_EEVEE';sc.view_settings.view_transform='AgX';sc.render.resolution_x=1200;sc.render.resolution_y=820
cam=bpy.data.cameras.new('c');co=bpy.data.objects.new('c',cam);sc.collection.objects.link(co);sc.camera=co;cam.type='ORTHO';cam.ortho_scale=float(A[2]) if len(A)>2 else 2.2;al=Vector([float(x) for x in A[3].split(',')]) if len(A)>3 and A[3] else Vector((0,0,.62));cam.clip_start=.001
for i,d in enumerate(A[1].split(';')):
    d=Vector([float(x) for x in d.split(',')]).normalized();co.location=al+d*4;co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler();sc.render.filepath=A[0].replace('.png','_%d.png'%i);bpy.ops.render.render(write_still=True)
