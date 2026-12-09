"""
Pontos de controle do terreno sob a favela (para a Unity refazer o chão: KxFavelaFerramentas).
Na grade de 2 m (mesma origem do terreno.json do blender_exportar.py):
 - "controle": altura do chão onde há peça de chão da favela (ruas, escadarias, bases, rampas, lombadas, quadra):
   o piso mais baixo virado para cima até 8 m abaixo do topo dessas peças (a rua, não o topo do muro ao lado; as lajes
   enterradas dos muros de arrimo ficam de fora). Coberturas (telhado da quadra: *detail) não são chão;
 - "teto": o piso mais baixo virado para cima das casas/barracos/prédios ali;
 - "piso_min": o menor desses pisos num quadrado de ±2 m em volta do ponto (amostrado a cada 0,5 m);
 - "area", "chao", "muros": chão da área construída e muros de arrimo (terreno_favela.py).
Peças excluídas da exportação (blender_exportar_regras.excluido) também ficam fora daqui.
Uso: blender -b <favela.blend> -P blender_terreno.py -- <terreno.json (lido e regravado)>
"""
import bpy, sys, os, json, re
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import terreno_favela
from blender_exportar_regras import excluido

caminho = sys.argv[sys.argv.index('--') + 1]
t = json.load(open(caminho))
CHAO = re.compile(r'rua|escada|basevb|_base|terreno|rampa|lombada|calcad|piso|chao|quadra|campo', re.I)
NAO_CHAO = re.compile(r'detail', re.I)   # quebradashop_quadra4detail = cobertura e traves da quadra
CASA = re.compile(r'casa|barraco|predinho|predio|quebradashop\d|qs\d|qsbar|comercio|igreja|bar$|loja', re.I)


def bvh(objs):
    v, p = [], []
    for o in objs:
        M = o.matrix_world; b = len(v)
        v += [M @ x.co for x in o.data.vertices]; p += [[b + i for i in f.vertices] for f in o.data.polygons]
    return BVHTree.FromPolygons(v, p) if p else None


nome = lambda o: o.get('kx_nome', o.name)
objs = [o for o in bpy.data.collections['Favela'].objects if o.type == 'MESH' and not excluido(o)]
eh_chao = lambda o: CHAO.search(nome(o)) and not NAO_CHAO.search(nome(o))
chao = bvh([o for o in objs if eh_chao(o)])
casas = bvh([o for o in objs if CASA.search(nome(o)) and not CHAO.search(nome(o))])
print('peças de chão', sum(1 for o in objs if eh_chao(o)), 'casas', sum(1 for o in objs if CASA.search(nome(o)) and not CHAO.search(nome(o))))


def hits(arvore, x, y, topo=400.0, fundo=-200.0):
    r = []; z = topo
    while arvore is not None:
        h = arvore.ray_cast(Vector((x, y, z)), Vector((0, 0, -1)), z - fundo)
        if h[0] is None: break
        r.append((h[0].z, h[1].z)); z = h[0].z - .02
        if len(r) > 80: break
    return r


def piso_chao(x, y):
    cs = [z for z, nz in hits(chao, x, y) if nz > .6]
    if not cs: return None
    # o piso mais baixo perto do topo: rua ao lado de muro fica na rua (não no topo do muro); lajes enterradas
    # dos muros de arrimo (mais de 8 m abaixo) não contam
    zt = max(cs)
    return min(z for z in cs if z >= zt - 8.0)


def piso_casa(x, y):
    hs = [z for z, nz in hits(casas, x, y) if nz > .6]
    return min(hs) if hs else None


nx, ny, x0, y0, P = t['nx'], t['ny'], t['x0'], t['y0'], t['passo']
ctrl = [[None] * nx for _ in range(ny)]; teto = [[None] * nx for _ in range(ny)]
for j in range(ny):
    for i in range(nx):
        x, y = x0 + i * P, y0 + j * P
        ctrl[j][i] = piso_chao(x, y)
        teto[j][i] = piso_casa(x, y)

# piso mínimo em ±2 m: sub-grade de 0,5 m só perto das peças
S = 4                      # sub-amostras por passo de 2 m
A = lambda m: np.array([[np.nan if v is None else v for v in r] for r in m], dtype=float)
C, T = A(ctrl), A(teto)
preso = np.array(t['preso'], dtype=bool)
preso[0, :] = preso[-1, :] = preso[:, 0] = preso[:, -1] = False   # o "preso" do blender_exportar inclui a borda da grade
perto = terreno_favela.dilatar(np.isfinite(C) | np.isfinite(T) | preso, 2)
sub = np.full(((ny - 1) * S + 1, (nx - 1) * S + 1), np.nan)
amostras = 0
for j in range(sub.shape[0]):
    for i in range(sub.shape[1]):
        if not perto[min(ny - 1, round(j / S)), min(nx - 1, round(i / S))]: continue
        x, y = x0 + i * P / S, y0 + j * P / S
        a, b = piso_chao(x, y), piso_casa(x, y)
        v = [z for z in (a, b) if z is not None]
        if v: sub[j, i] = min(v)
        amostras += 1
pm = np.full((ny, nx), np.nan)
for j in range(ny):
    for i in range(nx):
        if not perto[j, i]: continue
        bloco = sub[max(0, (j - 1) * S):(j + 1) * S + 1, max(0, (i - 1) * S):(i + 1) * S + 1]
        if np.isfinite(bloco).any(): pm[j, i] = np.nanmin(bloco)

t['controle'] = ctrl; t['teto'] = teto
t['piso_min'] = [[None if not np.isfinite(v) else round(float(v), 3) for v in r] for r in pm]
info = terreno_favela.calcular(t)
json.dump(t, open(caminho, 'w'))
n1 = sum(1 for l in ctrl for v in l if v is not None); n2 = sum(1 for l in teto for v in l if v is not None)
print(f'TERRENO controle={n1} teto={n2} sub-amostras={amostras} {info}')
