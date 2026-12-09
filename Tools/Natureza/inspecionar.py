# Blender (linha de comando): lista objetos, materiais, triângulos e dimensões de um glTF.
# blender -b --factory-startup -P inspecionar.py -- arquivo.gltf
import bpy, sys
arq = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=arq)
mats = {}
tot = 0
mn = [1e9]*3; mx = [-1e9]*3
for o in bpy.context.scene.objects:
    if o.type != 'MESH': continue
    me = o.data
    me.calc_loop_triangles()
    for t in me.loop_triangles:
        m = o.material_slots[t.material_index].material.name if o.material_slots else '-'
        mats[m] = mats.get(m, 0) + 1
    tot += len(me.loop_triangles)
    for v in o.bound_box:
        w = o.matrix_world @ __import__('mathutils').Vector(v)
        for i in range(3): mn[i] = min(mn[i], w[i]); mx[i] = max(mx[i], w[i])
print('ARQ', arq)
print('OBJ', [o.name for o in bpy.context.scene.objects if o.type == 'MESH'][:12], len([o for o in bpy.context.scene.objects if o.type=='MESH']))
print('TRIS', tot, 'DIM', [round(mx[i]-mn[i], 2) for i in range(3)], 'MIN', [round(x,2) for x in mn])
for m, n in sorted(mats.items(), key=lambda x: -x[1]):
    mat = bpy.data.materials.get(m)
    texs = []
    if mat and mat.use_nodes:
        texs = [n2.image.name for n2 in mat.node_tree.nodes if n2.type == 'TEX_IMAGE' and n2.image]
    print('MAT', m, n, 'blend=', getattr(mat, 'blend_method', '?'), texs)
