"""blender -b CG160_KxMotos.blend -P medir.py -- <saida.txt> : mapa do banco (BancosMedidos), boca do escape, manetes e apoios."""
import bpy, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def malha(*ns):
    V=[];F=[]
    for n in ns:
        o=bpy.data.objects[n];b=len(V);V+=[o.matrix_world@v.co for v in o.data.vertices];F+=[tuple(i+b for i in p.vertices) for p in o.data.polygons]
    return V,F,BVHTree.FromPolygons(V,F)
V,F,b=malha('Banco');X0=-.192;P=.012;NX=33;z0=-.612;nz=57;L=[]
for iz in range(nz):
    r=[]
    for ix in range(NX):
        z=z0+iz*P;h=b.ray_cast(Vector((X0+ix*P,z,1.3)),Vector((0,0,-1)));r.append(int(round(h[0].z*1000)) if h[0] and h[1].z>.35 and z>-.60 else -32768)
    L.append(r)
print('BANCO',z0,nz)
for iz in range(0,nz,3):print('B %.3f'%(z0+iz*P),[x if x>0 else 0 for x in L[iz]][8:25])
for z in (-.62,-.66,-.70,-.74,-.78,-.82):print('garupa z',z,[int(1000*(b.ray_cast(Vector((x,z,1.3)),Vector((0,0,-1)))[0] or Vector((0,0,0))).z) for x in (-.09,-.05,0,.05,.09)])
with open(sys.argv[-1],'w') as f:
    f.write('            9 => new Mapa { z0 = %.3ff, nz = %d, mm = new short[]\n            {   // CG 160 Fan (Tools/CG160/medir.py)\n'%(z0,nz))
    for r in L:f.write('                '+', '.join(map(str,r))+',\n')
    f.write('            } },\n')
# boca do escape
V,F,b=malha('Escape');v=np.array(V);zmin=v[:,1].min();c=v[v[:,1]<zmin+.012];print('ESC fim z',zmin,'centro',c.mean(0),'min',c.min(0),'max',c.max(0))
for z in np.arange(-.86,.27,.05):
    c=v[np.abs(v[:,1]-z)<.02]
    if len(c):print('  corte z %.2f n%d x %.3f..%.3f y %.3f..%.3f'%(z,len(c),c[:,0].min(),c[:,0].max(),c[:,2].min(),c[:,2].max()))
# vizinhança da boca: raio para dentro
for dx in np.arange(-.04,.041,.01):
    h=b.ray_cast(Vector((.1885+dx,-1.2,.49)),Vector((0,1,0)));print('   raio x%.3f'%(.1885+dx),h[0] and round(h[0].y,4),end='')
print()
for dz in np.arange(-.06,.061,.01):
    h=b.ray_cast(Vector((.1885,-1.2,.49+dz)),Vector((0,1,0)));print('   raio y%.3f'%(.49+dz),h[0] and round(h[0].y,4),end='')
print()
# cabeçote: início do coletor
c=v[v[:,2]>.50];c=c[c[:,1]>0];print('coletor alto',c.min(0),c.max(0))
def qd(pun,man,s):
    p=np.array([bpy.data.objects[pun].matrix_world@x.co for x in bpy.data.objects[pun].data.vertices]);m=np.array([bpy.data.objects[man].matrix_world@x.co for x in bpy.data.objects[man].data.vertices])
    e=np.linalg.svd(p-p.mean(0))[2][0];e=e*np.sign(e[0])*s;t=(p-p.mean(0))@e;c=p.mean(0)+e*(t.min()+t.max())/2;up=np.array([0,0,1.]);up=up-e*(up@e);up/=np.linalg.norm(up);fr=np.cross(up,e)*s;fr=fr if fr[1]>0 else -fr
    q=np.stack([(m-c)@e,(m-c)@fr,(m-c)@up],1);print(man,'t',q[:,0].min().round(3),q[:,0].max().round(3))
    for t0 in (-.095,-.075,-.055,-.035,-.015,.005,.025,.045):
        k=q[np.abs(q[:,0]-t0)<.009];print('   t%.3f'%t0,len(k),k.mean(0).round(4) if len(k) else '',(k.max(0)-k.min(0)).round(4) if len(k) else '')
qd('Punho_direito','Manete_freio',1);qd('Punho_esquerdo','Manete_embreagem',-1)
for n in ('Pedaleira_piloto_dir','Pedaleira_piloto_esq','Pedaleira_garupa_dir','Pedaleira_garupa_esq','Alcas','Suporte_placa','Placa','Manete_freio','Manete_embreagem'):
    o=bpy.data.objects[n];p=np.array([o.matrix_world@x.co for x in o.data.vertices]);print(n,p.min(0).round(4),p.max(0).round(4))
