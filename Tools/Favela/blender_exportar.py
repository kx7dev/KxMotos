"""
Prepara a favela montada (blender_montar.py) para a Unity:
 1. terreno do morro: grade de 2 m sob a favela; onde há construção, o chão fica logo abaixo da superfície mais baixa;
    onde não há (o GTA tinha o terreno dele), o morro é preenchido suavemente até a borda (altura 0 = chão do mapa);
 2. células de 32 m: as peças de cada célula são juntadas numa malha por nível (LOD0 alto, LOD1 baixo) e numa malha
    de colisão (peças maiores que 1,2 m + chão/rua + terreno);
 3. texturas usadas convertidas para PNG (Unity lê os DDS de cabeça para baixo) e um manifesto dos materiais;
 4. FBX (Y para cima, metros) + planta de cima com as cotas.
Uso: blender -b <favela.blend> -P blender_exportar.py -- <pasta saida> [margem=60] [celula=32]
"""
import bpy, bmesh, sys, os, json, math, re
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

args = sys.argv[sys.argv.index('--') + 1:]
SAIDA = args[0]
MARGEM = float(next((a.split('=')[1] for a in args if a.startswith('margem=')), 60))
CEL = float(next((a.split('=')[1] for a in args if a.startswith('celula=')), 32))
os.makedirs(os.path.join(SAIDA, 'Texturas'), exist_ok=True)

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blender_exportar_regras import excluido

for o in list(bpy.data.collections['Favela'].objects) + list(bpy.data.collections['Favela_LOD1'].objects):
    if o.type == 'MESH' and excluido(o):
        bpy.data.objects.remove(o)
lod0 = [o for o in bpy.data.collections['Favela'].objects if o.type == 'MESH']
lod1 = {o.name[:-5]: o for o in bpy.data.collections['Favela_LOD1'].objects if o.type == 'MESH'}

# ------------------------------------------------------------------ BVH da favela (mundo)
verts, polys = [], []
for o in lod0:
    M = o.matrix_world; base = len(verts)
    verts += [M @ v.co for v in o.data.vertices]
    polys += [[base + i for i in p.vertices] for p in o.data.polygons]
bvh = BVHTree.FromPolygons(verts, polys)
xs = [v.x for v in verts]; ys = [v.y for v in verts]; zs = [v.z for v in verts]
x0, x1, y0, y1 = min(xs) - MARGEM, max(xs) + MARGEM, min(ys) - MARGEM, max(ys) + MARGEM
zbase = min(zs)
print(f"FAVELA bbox x {min(xs):.1f}..{max(xs):.1f} y {min(ys):.1f}..{max(ys):.1f} z {min(zs):.1f}..{max(zs):.1f}")

# ------------------------------------------------------------------ terreno
P = 2.0
nx, ny = int((x1 - x0) / P) + 1, int((y1 - y0) / P) + 1
alt = [[None] * nx for _ in range(ny)]
for j in range(ny):
    for i in range(nx):
        x, y = x0 + i * P, y0 + j * P
        hit = bvh.ray_cast(Vector((x, y, zbase - 50)), Vector((0, 0, 1)), 500)
        if hit[0] is not None: alt[j][i] = hit[0].z - .35
# borda = 0 (chão do mapa, na cota mais baixa da favela); preenche o resto por relaxação (Laplace) e suaviza
fixo = [[alt[j][i] is not None for i in range(nx)] for j in range(ny)]
for j in range(ny):
    for i in range(nx):
        if i in (0, nx - 1) or j in (0, ny - 1): alt[j][i] = zbase - .35; fixo[j][i] = True
import numpy as np
H = np.array([[(alt[j][i] if alt[j][i] is not None else zbase) for i in range(nx)] for j in range(ny)], dtype=np.float64)
F = np.array(fixo)
for it in range(4000):
    viz = .25 * (np.roll(H, 1, 0) + np.roll(H, -1, 0) + np.roll(H, 1, 1) + np.roll(H, -1, 1))
    H = np.where(F, H, viz)
h = H.tolist()
import random
random.seed(7)
me = bpy.data.meshes.new('Terreno')
tv = [(x0 + i * P, y0 + j * P, h[j][i] + (0 if fixo[j][i] else math.sin(i * .37) * math.cos(j * .29) * .4)) for j in range(ny) for i in range(nx)]
tf = [(j * nx + i, j * nx + i + 1, (j + 1) * nx + i + 1, (j + 1) * nx + i) for j in range(ny - 1) for i in range(nx - 1)]
me.from_pydata(tv, [], tf)
ul = me.uv_layers.new(name='UVMap')
for p in me.polygons:
    for li in p.loop_indices:
        v = me.vertices[me.loops[li].vertex_index].co; ul.data[li].uv = (v.x / 4.0, v.y / 4.0)
mt = bpy.data.materials.new('fv_terreno_mapa'); mt['kx_origem'] = 'mapa'; mt['kx_textura'] = 'terreno'
me.materials.append(mt)
terreno = bpy.data.objects.new('Terreno', me); bpy.context.scene.collection.objects.link(terreno)
print(f"TERRENO {nx}x{ny} pontos, {sum(map(sum, fixo))} presos (favela/borda)")

# ------------------------------------------------------------------ células
def celula(o):
    c = o.matrix_world.translation
    return (int(math.floor(c.x / CEL)), int(math.floor(c.y / CEL)))

def juntar(objs, nome):
    objs = [o for o in objs if o is not None]
    if not objs: return None
    bm = bmesh.new(); mats = []
    for o in objs:
        tmp = o.data.copy(); tmp.transform(o.matrix_world)
        # índices de material locais -> globais
        mapa = []
        for m in tmp.materials:
            if m not in mats: mats.append(m)
            mapa.append(mats.index(m))
        for p in tmp.polygons: p.material_index = mapa[p.material_index] if p.material_index < len(mapa) else 0
        bm.from_mesh(tmp); bpy.data.meshes.remove(tmp)
    me = bpy.data.meshes.new(nome); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    ob = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(ob)
    return ob

grupos = {}
for o in lod0: grupos.setdefault(celula(o), []).append(o)
saida_objs = []; info = {'celulas': [], 'celula': CEL}
for (cx, cy), objs in sorted(grupos.items()):
    nome = f'Fav_{cx}_{cy}'
    a = juntar(objs, nome + '_LOD0')
    b = juntar([lod1.get(o.name, o) for o in objs], nome + '_LOD1')
    grandes = [o for o in objs if (o.dimensions.length * max(o.scale)) > 1.2]
    c = juntar(grandes, nome + '_COL')
    for ob in (a, b, c):
        if ob: saida_objs.append(ob)
    dist = max(o.get('kx_lod', 100) for o in objs)
    info['celulas'].append({'nome': nome, 'lod': dist, 'tris0': sum(len(p.vertices) - 2 for p in a.data.polygons), 'tris1': sum(len(p.vertices) - 2 for p in b.data.polygons) if b else 0})
terreno.name = 'Fav_Terreno'; saida_objs.append(terreno)
# colisão do terreno = ele mesmo (Unity usa o próprio)
for o in lod0 + list(lod1.values()): bpy.data.objects.remove(o)

# ------------------------------------------------------------------ texturas e manifesto de materiais
manifesto = {}
for m in bpy.data.materials:
    if not m.name.startswith('fv_') or m.users == 0: continue
    e = {'origem': m.get('kx_origem', ''), 'textura': m.get('kx_textura', ''), 'cc0': m.get('kx_cc0', ''), 'shader': m.get('kx_shader', '')}
    if m.node_tree:
        b = m.node_tree.nodes.get('Principled BSDF')
        if b:
            e['cor'] = list(b.inputs['Base Color'].default_value)[:3]; e['metal'] = b.inputs['Metallic'].default_value
            e['rugosidade'] = b.inputs['Roughness'].default_value; e['alfa'] = b.inputs['Alpha'].is_linked; e['alfa_valor'] = b.inputs['Alpha'].default_value
            e['emissivo'] = b.inputs['Emission Color'].is_linked
        if m.get('kx_tinta'): e['tinta'] = list(m['kx_tinta'])
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                papel = 'normal' if n.image.colorspace_settings.name == 'Non-Color' else 'base'
                arq = re.sub(r'[^\w\-]+', '_', os.path.splitext(os.path.basename(n.image.filepath))[0])[:60] + '.png'
                destino = os.path.join(SAIDA, 'Texturas', arq)
                if not os.path.exists(destino):
                    im = n.image
                    try:
                        im.scale(min(im.size[0], 1024), min(im.size[1], 1024)) if max(im.size) > 1024 else None
                        im.filepath_raw = destino; im.file_format = 'PNG'; im.save()
                    except Exception as ex:
                        print('TEXTURA falhou', im.name, ex); continue
                e[papel] = 'Texturas/' + arq
    manifesto[m.name] = e
json.dump(manifesto, open(os.path.join(SAIDA, 'materiais.json'), 'w'), indent=1)
json.dump(info, open(os.path.join(SAIDA, 'celulas.json'), 'w'), indent=1)

# ------------------------------------------------------------------ planta de cima (cotas) para escolher entradas
try:
    from PIL import Image
except Exception:
    Image = None
img = bpy.data.images.new('planta', nx, ny)
px = []
zmax = max(zs)
for j in range(ny):
    for i in range(nx):
        v = h[j][i]; t = max(0, min(1, (v - zbase) / max(1, zmax - zbase)))
        r, g, b = (t, .3 + .5 * (1 - t), 1 - t) if fixo[j][i] else (t * .5, t * .5, t * .5)
        if (i * P + x0) % 20 < P or (j * P + y0) % 20 < P: r, g, b = 1, 1, 1
        px += [r, g, b, 1]
img.pixels = px; img.filepath_raw = os.path.join(SAIDA, 'planta_cotas.png'); img.file_format = 'PNG'; img.save()
json.dump({'x0': x0, 'y0': y0, 'passo': P, 'nx': nx, 'ny': ny, 'zbase': zbase, 'alturas': h, 'preso': fixo}, open(os.path.join(SAIDA, 'terreno.json'), 'w'))

# ------------------------------------------------------------------ FBX
bpy.ops.object.select_all(action='DESELECT')
for o in saida_objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(SAIDA, 'kx_favela_mineradora.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=False,
                         path_mode='STRIP', embed_textures=False, object_types={'MESH'})
tot0 = sum(c['tris0'] for c in info['celulas']); tot1 = sum(c['tris1'] for c in info['celulas'])
print(f"EXPORTADO celulas={len(info['celulas'])} tris LOD0={tot0} LOD1={tot1} materiais={len(manifesto)} terreno={len(tf)*2} tris")
