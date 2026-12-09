# KxMotos — árvore da Poly Haven montada por Geometry Nodes (ex.: jacaranda_tree) -> árvore de jogo, no Blender.
#
#   blender -b <arvore.blend> -P arvore_gn.py -- <saida.fbx> objeto_gn=<nome> tronco=<objeto tronco LOD1> galhos=0.1 nome=kx_x
#
# Como a árvore é feita na Poly Haven: o objeto de Geometry Nodes tem os galhos e espalha cópias ("Instance on Points")
# de 5 modelos de folha composta (o ramo inteiro com os folíolos, recortado na malha) e depois junta tudo ("Realize
# Instances"). Aqui:
#   1. o "Realize Instances" é silenciado: cada cópia de folha sai com a sua matriz (posição, giro, tamanho);
#   2. cada modelo de folha vira um CARTÃO (tira de 1 a 3 quadriláteros ao longo do ramo, que acompanha a curva dele)
#      ajustado pela UV: o recorte das folhas volta pela textura de transparência oficial (leaves_alpha);
#   3. os cartões são copiados para as mesmas 6 mil posições, com as normais apontando para fora da copa;
#   4. galhos: decimados; tronco: o LOD1 da própria Poly Haven, na posição da cópia do tronco.
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector, Matrix

args = dict(a.split('=', 1) for a in sys.argv[sys.argv.index('--') + 2:])
saida = sys.argv[sys.argv.index('--') + 1]
gn = bpy.data.objects[args.get('objeto_gn')]
nome = args.get('nome', 'kx_arvore')
prop_galhos = float(args.get('galhos', '0.1'))

# densidade=2.2: mais folhas que a avaliação do viewport (o LOD0 da Poly Haven tem ~2,6x mais cópias)
densidade = float(args.get('densidade', '1'))
escala_folha = float(args.get('escala_folha', '1'))
for m in gn.modifiers:
    for n in m.node_group.nodes:
        if n.type == 'REALIZE_INSTANCES': n.mute = True
        if n.type == 'DISTRIBUTE_POINTS_ON_FACES' and densidade != 1 and not n.get('kx_mult'):
            # multiplica a densidade que chega à distribuição (modo aleatório: o "Density Factor" não vale)
            ent = next(i for i in n.inputs if i.name == 'Density')
            ng = m.node_group
            mult = ng.nodes.new('ShaderNodeMath'); mult.operation = 'MULTIPLY'; mult.inputs[1].default_value = densidade
            if ent.is_linked:
                ng.links.new(ent.links[0].from_socket, mult.inputs[0])
            else:
                mult.inputs[0].default_value = ent.default_value
            ng.links.new(mult.outputs[0], ent)
            n['kx_mult'] = True
for c in bpy.data.collections: c.hide_viewport = False
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()

# ------------------------------------------------------------------ cartões dos modelos de folha
def cartao_de(obj_folha):
    """Tira de quadriláteros (espaço local do modelo) que cobre o retângulo UV da folha: lista de (vertices, uvs, faces)."""
    me = obj_folha.data
    uvl = me.uv_layers.active.data
    nomes = [m.name for m in me.materials]
    pts, uvs = [], []
    for p in me.polygons:
        if 'leaves' not in nomes[p.material_index]: continue
        for li in p.loop_indices:
            pts.append(tuple(me.vertices[me.loops[li].vertex_index].co)); uvs.append(tuple(uvl[li].uv))
    P = np.array(pts); U = np.array(uvs)
    u0, v0 = U.min(0); u1, v1 = U.max(0)
    eixo = 0 if (u1 - u0) >= (v1 - v0) else 1          # ao longo do ramo
    comp = max(np.ptp(P[:, 0]), np.ptp(P[:, 1]), np.ptp(P[:, 2]))
    k = 3 if comp > 1.2 else 2 if comp > 0.6 else 1
    cortes = np.linspace(U[:, eixo].min(), U[:, eixo].max(), k + 1)
    fits = []
    for s in range(k):
        a, b = cortes[s], cortes[s + 1]; folga = (b - a) * 0.35
        sel = (U[:, eixo] >= a - folga) & (U[:, eixo] <= b + folga)
        if sel.sum() < 6: sel = np.ones(len(U), bool)
        A = np.c_[U[sel], np.ones(sel.sum())]
        M, *_ = np.linalg.lstsq(A, P[sel], rcond=None)
        fits.append(M)
    def pos(u, v, s):
        return np.array([u, v, 1.0]) @ fits[s]
    vs, uv, faces = [], [], []
    lado0, lado1 = (v0, v1) if eixo == 0 else (u0, u1)
    for i, c in enumerate(cortes):
        # na emenda entre dois trechos: média dos dois ajustes (sem fresta)
        ss = [s for s in (i - 1, i) if 0 <= s < k]
        for lado in (lado0, lado1):
            uu, vv = (c, lado) if eixo == 0 else (lado, c)
            vs.append(sum(pos(uu, vv, s) for s in ss) / len(ss)); uv.append((uu, vv))
    for i in range(k):
        a, b, c2, d = 2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2
        faces.append((a, b, c2, d))
    return np.array(vs), uv, faces

modelos = {}
copias = []          # (nome do modelo, matriz)
tronco_mat = None
for inst in dg.object_instances:
    if inst.is_instance and inst.parent and inst.parent.original == gn:
        o = inst.object.original
        if 'leaves' in o.name:
            if o.name not in modelos: modelos[o.name] = cartao_de(o)
            copias.append((o.name, inst.matrix_world.copy()))
        elif 'trunk' in o.name and tronco_mat is None:
            tronco_mat = inst.matrix_world.copy()
print('MODELOS', {k: len(v[2]) for k, v in modelos.items()}, 'COPIAS', len(copias))

# centro da copa (para as normais "para fora")
centro = Vector((0, 0, 0))
for _, M in copias: centro += M.translation
centro /= max(len(copias), 1)
centro.z += 1.5

bm = bmesh.new(); uvn = bm.loops.layers.uv.new('UVMap')
normais = []
for nm, M in copias:
    vs, uv, faces = modelos[nm]
    meio = Vector(np.mean(vs, axis=0)) if escala_folha != 1 else None
    bv = [bm.verts.new(M @ (Vector(v) if meio is None else meio + (Vector(v) - meio) * escala_folha)) for v in vs]
    for f in faces:
        face = bm.faces.new([bv[i] for i in f]); face.material_index = 2
        for l, i in zip(face.loops, f): l[uvn].uv = uv[i]
folhas = bpy.data.meshes.new(nome + '_folhas'); bm.to_mesh(folhas); bm.free()
ob_f = bpy.data.objects.new(nome + '_folhas', folhas); bpy.context.scene.collection.objects.link(ob_f)
# normais: mistura da direção "para fora da copa" com a normal do cartão (copa iluminada como volume)
folhas.calc_loop_triangles() if hasattr(folhas, 'calc_loop_triangles') else None
ns = []
for lp in folhas.loops:
    p = folhas.vertices[lp.vertex_index].co
    fora = p - centro; fora.z *= 0.7
    fora = fora.normalized() if fora.length > 1e-4 else Vector((0, 0, 1))
    ns.append(fora)
folhas.normals_split_custom_set(ns)

# galhos: a malha realizada do Geometry Nodes (sem as folhas), decimada
ev = gn.evaluated_get(dg)
gal = bpy.data.meshes.new_from_object(ev)
ob_g = bpy.data.objects.new(nome + '_galhos', gal); ob_g.matrix_world = gn.matrix_world.copy()
bpy.context.scene.collection.objects.link(ob_g)
dec = ob_g.modifiers.new('dec', 'DECIMATE'); dec.ratio = prop_galhos; dec.use_collapse_triangulate = True

# tronco: LOD1 da Poly Haven na posição da cópia do tronco
tr_src = bpy.data.objects[args['tronco']]
tr = bpy.data.objects.new(nome + '_tronco', tr_src.data.copy()); bpy.context.scene.collection.objects.link(tr)
tr.matrix_world = tronco_mat if tronco_mat is not None else tr_src.matrix_world.copy()

# materiais na ordem: 0 tronco, 1 galhos, 2 folhas
mt = bpy.data.materials.get(args.get('mat_tronco')); mg = bpy.data.materials.get(args.get('mat_galhos')); mf = bpy.data.materials.get(args.get('mat_folhas'))
for ob in (ob_f, ob_g, tr):
    ob.data.materials.clear()
    for m in (mt, mg, mf): ob.data.materials.append(m)
for p in folhas.polygons: p.material_index = 2
for p in gal.polygons: p.material_index = 1
for p in tr.data.polygons: p.material_index = 0

# só os três na cena, aplicados e juntos
for o in list(bpy.context.scene.objects):
    if o not in (ob_f, ob_g, tr): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in (ob_g, tr, ob_f): o.select_set(True)
bpy.context.view_layer.objects.active = ob_g
bpy.ops.object.convert(target='MESH')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active; ob.name = nome
bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
ob.location.z -= min(v.z for v in bb)
bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
me = ob.data; me.calc_loop_triangles()
por = {}
for t in me.loop_triangles: por[t.material_index] = por.get(t.material_index, 0) + 1
print('SAIDA tris', len(me.loop_triangles), 'por material', por, 'dim', [round(d, 2) for d in ob.dimensions])
bpy.ops.export_scene.fbx(filepath=saida, use_selection=False, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
                         mesh_smooth_type='OFF', path_mode='STRIP', embed_textures=False, add_leaf_bones=False, bake_anim=False)
print('OK', saida)
