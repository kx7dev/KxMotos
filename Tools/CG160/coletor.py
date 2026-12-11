"""blender -b CG160_KxMotos.blend -P coletor.py : linha de centro e raio do coletor de fábrica (espaço do jogo: X dir, Y cima, Z frente)."""
import bpy, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
def bvh(n):
    o=bpy.data.objects[n];return BVHTree.FromPolygons([o.matrix_world@v.co for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
B=bvh('Escape')
def secao(c,d,rmax=.07):
    u=d.orthogonal().normalized();w=d.cross(u);P=[]
    for k in range(24):
        a=2*math.pi*k/24;q=u*math.cos(a)+w*math.sin(a);h=B.ray_cast(c,q,rmax)
        if h[0]:P.append(h[0])
    return P
def anda(c,d,n,passo,fim=None):
    L=[]
    for i in range(n):
        for _ in range(4):
            P=secao(c,d)
            if len(P)<10:return L
            m=sum(P,Vector())/len(P);c=m
        r=sum((p-c).length for p in P)/len(P);L.append((c.copy(),r));c2=c+d*passo;P=secao(c2,d)
        if len(P)<10:return L
        m=sum(P,Vector())/len(P);nd=(m-c).normalized();d=(d*.35+nd*.65).normalized();c=c+d*passo
    return L
# começa no trecho reto de baixo e anda para os dois lados (Blender: y = frente)
ini=Vector((.1445,-.10,.222))
tr=anda(ini,Vector((0,1,0)),60,.015);te=anda(ini,Vector((0,-1,0)),16,.015)
for nome,L in (('para a frente e para cima',tr),('para trás',te)):
    print('LC',nome)
    for c,r in L:print('LC  (%.4f, %.4f, %.4f) r %.4f'%(c.x,c.z,c.y,r))
# porta do cabeçote: superfície do motor na direção do tubo
M=bvh('Motor')
for dx in (-.01,0,.01):
    for dz in (-.01,0,.01):
        h=M.ray_cast(Vector((.054+dx,.30,.535+dz)),Vector((0,-1,0)));print('LC porta',h[0] and [round(h[0].x,3),round(h[0].z,3),round(h[0].y,4)],end=' ')
print()
