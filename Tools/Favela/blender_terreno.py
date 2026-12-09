"""
Pontos de controle do terreno sob a favela (para a Unity refazer o morro: KxFavelaFerramentas).
Na grade de 2 m (mesma origem do terreno.json do blender_exportar.py):
 - "controle": altura do chão onde há peça de chão da favela (ruas, escadarias, bases, rampas, lombadas, terrenos):
   o piso mais baixo virado para cima até 8 m abaixo do topo dessas peças (a rua, não o topo do muro ao lado; as lajes
   enterradas dos muros de arrimo ficam de fora); o terreno fica logo abaixo;
 - "teto": o piso mais baixo virado para cima das casas/barracos/prédios ali: o terreno nunca passa dele (as fundações
   e muros de arrimo das peças cobrem o resto, como no mapa original, em que o chão do GTA os enterrava).
Uso: blender -b <favela.blend> -P blender_terreno.py -- <terreno.json (lido e regravado)>
"""
import bpy, sys, json, re
from mathutils import Vector
from mathutils.bvhtree import BVHTree

caminho = sys.argv[sys.argv.index('--') + 1]
t = json.load(open(caminho))
CHAO = re.compile(r'rua|escada|basevb|_base|terreno|rampa|lombada|calcad|piso|chao|quadra|campo', re.I)
CASA = re.compile(r'casa|barraco|predinho|predio|quebradashop\d|qs\d|qsbar|comercio|igreja|bar$|loja', re.I)

def bvh(objs):
    v, p = [], []
    for o in objs:
        M = o.matrix_world; b = len(v)
        v += [M @ x.co for x in o.data.vertices]; p += [[b + i for i in f.vertices] for f in o.data.polygons]
    return BVHTree.FromPolygons(v, p) if p else None

objs = [o for o in bpy.data.collections['Favela'].objects if o.type == 'MESH']
nome = lambda o: o.get('kx_nome', o.name)
chao = bvh([o for o in objs if CHAO.search(nome(o))])
casas = bvh([o for o in objs if CASA.search(nome(o)) and not CHAO.search(nome(o))])
print('peças de chão', sum(1 for o in objs if CHAO.search(nome(o))), 'casas', sum(1 for o in objs if CASA.search(nome(o)) and not CHAO.search(nome(o))))

def hits(arvore, x, y, topo=400.0, fundo=-200.0):
    r = []; z = topo
    while arvore is not None:
        h = arvore.ray_cast(Vector((x, y, z)), Vector((0, 0, -1)), z - fundo)
        if h[0] is None: break
        r.append((h[0].z, h[1].z)); z = h[0].z - .02
        if len(r) > 80: break
    return r

nx, ny, x0, y0, P = t['nx'], t['ny'], t['x0'], t['y0'], t['passo']
ctrl = [[None] * nx for _ in range(ny)]; teto = [[None] * nx for _ in range(ny)]
for j in range(ny):
    for i in range(nx):
        x, y = x0 + i * P, y0 + j * P
        cs = [z for z, nz in hits(chao, x, y) if nz > .6]
        # o piso mais baixo perto do topo: rua ao lado de muro fica na rua (não no topo do muro); lajes enterradas
        # dos muros de arrimo (mais de 8 m abaixo) não contam
        if cs: zt = max(cs); ctrl[j][i] = min(z for z in cs if z >= zt - 8.0)
        hs = [z for z, nz in hits(casas, x, y) if nz > .6]
        if hs: teto[j][i] = min(hs)
t['controle'] = ctrl; t['teto'] = teto
json.dump(t, open(caminho, 'w'))
n1 = sum(1 for l in ctrl for v in l if v is not None); n2 = sum(1 for l in teto for v in l if v is not None)
print(f'TERRENO controle={n1} teto={n2}')
