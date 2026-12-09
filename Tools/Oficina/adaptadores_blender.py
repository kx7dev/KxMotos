"""Tubos de ligação por chassi, com percurso abaixo/atrás da área dos pés."""
import bpy,json,math,os
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[2];OUT=ROOT/'ArtSources/OficinaBR/Adaptadores';OUT.mkdir(parents=True,exist_ok=True)
entradas=[(.29,.24,-.57),(.245,.23,-.57),(.27,.24,-.60),(.30,.27,-.60),(.28,.25,-.57),(.31,.30,-.60),(.27,.24,-.48),(.26,.65,-.70),(.23,.21,-.48)]
coletores=[(.14,.28,-.03),(.11,.25,-.25),(.19,.25,-.28),(.17,.25,-.20),(.17,.25,-.23),(.19,.29,-.20),(.12,.23,-.20),(.16,.39,-.29),(.13,.18,-.24)]
eixos=[(.03,.30,-.954),(.04,.19,-.981),(.02,.19,-.981),(.03,.27,-.962),(.04,.24,-.970),(.04,.28,-.959),(.02,.32,-.95),(0,.4,-.916),(.02,.26,-.965)]
for tipo,(entrada,coletor,eixo) in enumerate(zip(entradas,coletores,eixos)):
 if os.environ.get('KX_TIPOS') and str(tipo) not in os.environ['KX_TIPOS'].split(','):continue
 e=Vector(entrada);c=Vector(coletor);direcao=Vector(eixo).normalized();pontos=[c,Vector((max(c.x,.20),min(c.y,e.y)-.035,c.z-.08)),e-direcao*.08,e+direcao*.025];vs=[];faces=[];n=24
 if tipo==7:pontos=[c,Vector((.18,.38,-.49)),Vector((.20,.54,-.71)),e-direcao*.08,e+direcao*.025]
 # Catmull-Rom com tangentes contínuas nas curvas, tubo fechado com espessura de 2 mm.
 pp=[pontos[0]*2-pontos[1]]+pontos+[pontos[-1]*2-pontos[-2]];centros=[]
 for k in range(1,len(pp)-2):
  a,b,c0,d=pp[k-1:k+3]
  for j in range(8):
   t=j/8;centros.append((2*b+(-a+c0)*t+(2*a-5*b+4*c0-d)*t*t+(-a+3*b-3*c0+d)*t*t*t)*.5)
 centros.append(pontos[-1])
 for interno in (False,True):
  for k,p in enumerate(centros):
   tangente=centros[min(k+1,len(centros)-1)]-centros[max(k-1,0)];q=tangente.to_track_quat('Z','Y');r=.016 if interno else .018
   for j in range(n):a=2*math.pi*j/n;vs.append(p+q@Vector((math.cos(a)*r,math.sin(a)*r,0)))
 an=len(centros)*n
 for k in range(len(centros)-1):
  for j in range(n):
   a=k*n+j;b=k*n+(j+1)%n;f=(a,b,b+n,a+n);faces.append(f);faces.append(tuple(reversed(tuple(x+an for x in f))))
 for j in range(n):
  nxt=(j+1)%n;faces.append((j,j+an,nxt+an,nxt));a=(len(centros)-1)*n;faces.append((a+j,a+nxt,a+nxt+an,a+j+an))
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);mesh=bpy.data.meshes.new('Coletor '+str(tipo));mesh.from_pydata([(p.x,p.z,p.y) for p in vs],[],[tuple(reversed(f)) for f in faces]);mesh.update();obj=bpy.data.objects.new(mesh.name,mesh);bpy.context.collection.objects.link(obj);bpy.ops.wm.save_as_mainfile(filepath=str(OUT/f'coletor_{tipo}.blend'));mesh.calc_loop_triangles();ii=[]
 for t in mesh.loop_triangles:ii.extend(reversed(t.vertices))
 (OUT/f'coletor_{tipo}.json').write_text(json.dumps({'vertices':[dict(x=p.co.x,y=p.co.z,z=p.co.y) for p in mesh.vertices],'indices':ii,'entrada':dict(zip(('x','y','z'),entrada)),'eixo':dict(zip(('x','y','z'),eixo))}),encoding='utf-8')
print('Coletores curvos individuais, com parede interna e lábios fechados. Tipos: '+os.environ.get('KX_TIPOS','todos'))
