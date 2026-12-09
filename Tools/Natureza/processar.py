# KxMotos — prepara os modelos reais da Poly Haven (CC0) para o jogo, no Blender por linha de comando.
#
#   blender -b --factory-startup -P processar.py -- <entrada.gltf> <saida.fbx> <tipo> [opções]
#     tipo = arvore | arbusto | pedra
#
# arvore / arbusto:
#   - folhas: os modelos da Poly Haven recortam cada folha/ramo na própria malha (milhões de triângulos). Cada ilha de UV
#     do material de folhas vira UM cartão de 2 triângulos: a posição dos cantos sai de um ajuste linear UV -> posição
#     (mínimos quadrados sobre os vértices da ilha), então o cartão cobre exatamente o retângulo da textura daquela folha,
#     no lugar, tamanho e inclinação médios dela. O recorte volta pela transparência (textura com alfa gerada à parte).
#     As normais dos cartões apontam para fora da copa (a copa é iluminada como um volume, não como cartões soltos).
#   - galhos e tronco: decimação (proporção por material), com as normais suavizadas.
# pedra: decimação até ~N triângulos (o relevo fino fica no mapa de normais escaneado).
# Os materiais saem com o nome original; o Unity monta os materiais (KxNaturezaFerramentas).
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
entrada, saida, tipo = args[0], args[1], args[2]
opc = dict(a.split('=') for a in args[3:])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=entrada)
objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
if len(objs) > 1: bpy.ops.object.join()
obj = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
me = obj.data
print('ENTRADA tris', sum(len(p.vertices) - 2 for p in me.polygons))

def separar_por_material():
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='MATERIAL'); bpy.ops.object.mode_set(mode='OBJECT')
    return [o for o in bpy.context.scene.objects if o.type == 'MESH']

def decimar(o, proporcao):
    m = o.modifiers.new('dec', 'DECIMATE'); m.ratio = proporcao; m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=m.name)

def cartoes(o, centro):
    """Troca cada ilha de UV por um cartão (2 triângulos) ajustado à ilha."""
    bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    uvl = bm.loops.layers.uv.active
    # ilhas: faces ligadas por vértices compartilhados
    visto = set(); ilhas = []
    for f in bm.faces:
        if f.index in visto: continue
        pilha = [f]; visto.add(f.index); ilha = []
        while pilha:
            g = pilha.pop(); ilha.append(g)
            for v in g.verts:
                for h in v.link_faces:
                    if h.index not in visto: visto.add(h.index); pilha.append(h)
        ilhas.append(ilha)
    mat_idx = bm.faces[0].material_index if bm.faces else 0
    novos = []
    # opção folhas=0.5: fica só uma parte das folhas (sorteio fixo), um pouco maiores (cobrem o mesmo volume)
    manter = float(opc.get('folhas', '1'))
    escala = 1.0 / math.sqrt(max(manter, 0.05))
    rng = np.random.default_rng(20261209)
    for ilha in ilhas:
        if manter < 1.0 and rng.random() > manter: continue
        pts, uvs = [], []
        for f in ilha:
            for l in f.loops:
                pts.append(tuple(l.vert.co)); uvs.append(tuple(l[uvl].uv))
        P = np.array(pts); U = np.array(uvs)
        if len(P) < 3 or np.ptp(U[:, 0]) < 1e-5 or np.ptp(U[:, 1]) < 1e-5: continue
        A = np.c_[U, np.ones(len(U))]
        M, *_ = np.linalg.lstsq(A, P, rcond=None)          # posição = [u v 1] @ M
        u0, v0 = U.min(0); u1, v1 = U.max(0)
        cantos_uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        cantos = [np.array([u, v, 1.0]) @ M for u, v in cantos_uv]
        if escala != 1.0:
            meio = sum(cantos) / 4.0
            cantos = [meio + (c - meio) * escala for c in cantos]
        novos.append((cantos, cantos_uv))
    bm.free()
    nb = bmesh.new(); uvn = nb.loops.layers.uv.new('UVMap')
    for cantos, cuv in novos:
        vs = [nb.verts.new(Vector(c)) for c in cantos]
        f = nb.faces.new(vs); f.material_index = mat_idx
        for l, uv in zip(f.loops, cuv): l[uvn].uv = uv
    bmesh.ops.triangulate(nb, faces=nb.faces[:])
    nb.to_mesh(o.data); nb.free()
    # normais para fora da copa (mistura com a normal do cartão): copa iluminada como volume
    me2 = o.data
    normais = []
    for lp in me2.loops:
        p = me2.vertices[lp.vertex_index].co
        fora = (p - centro); fora.z *= 0.6
        fora = fora.normalized() if fora.length > 1e-4 else Vector((0, 0, 1))
        normais.append(fora)
    me2.normals_split_custom_set(normais)
    print('CARTOES', len(novos), 'de', len(ilhas), 'ilhas')
    return len(novos)

if tipo in ('arvore', 'arbusto'):
    partes = separar_por_material()
    # centro da copa: média das folhas
    folhas = [p for p in partes if p.active_material and ('leaves' in p.active_material.name or 'leaf' in p.active_material.name or 'twig' in p.active_material.name)]
    centro = Vector((0, 0, 0)); n = 0
    for p in folhas:
        for v in p.data.vertices: centro += v.co; n += 1
    centro = centro / max(n, 1)
    for p in partes:
        nome = p.active_material.name if p.active_material else ''
        t0 = sum(len(f.vertices) - 2 for f in p.data.polygons)
        if p in folhas:
            cartoes(p, centro)
        elif 'branch' in nome:
            decimar(p, float(opc.get('galhos', '0.02')))
        else:
            decimar(p, float(opc.get('tronco', '0.05')))
        t1 = sum(len(f.vertices) - 2 for f in p.data.polygons)
        print('PARTE', nome, t0, '->', t1)
    bpy.ops.object.select_all(action='DESELECT')
    for p in partes: p.select_set(True)
    bpy.context.view_layer.objects.active = partes[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
else:
    alvo = int(opc.get('tris', '4000'))
    t0 = sum(len(f.vertices) - 2 for f in me.polygons)
    decimar(obj, min(1.0, alvo / max(t0, 1)))

# pé no chão (z = 0 no ponto mais baixo do tronco / da pedra) e centro em x, y
bb = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
mz = min(v.z for v in bb)
cx = sum(v.x for v in bb) / 8; cy = sum(v.y for v in bb) / 8
obj.location -= Vector((cx if tipo == 'pedra' else 0, cy if tipo == 'pedra' else 0, mz))
bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
obj.name = opc.get('nome', obj.name)
tris = sum(len(f.vertices) - 2 for f in obj.data.polygons)
dims = obj.dimensions
print('SAIDA tris', tris, 'dim', [round(d, 2) for d in dims])
bpy.ops.export_scene.fbx(filepath=saida, use_selection=False, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='FACE', use_mesh_modifiers=True, path_mode='STRIP', embed_textures=False,
                         use_custom_props=False, add_leaf_bones=False, bake_anim=False)
print('OK', saida)
