# blender -b --factory-startup -P inspecionar_fbx.py -- arquivo.fbx : objetos, triângulos por objeto e material
import bpy, sys
arq = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=arq)
for o in sorted(bpy.context.scene.objects, key=lambda o: o.name):
    if o.type != 'MESH': continue
    me = o.data; me.calc_loop_triangles()
    por = {}
    for t in me.loop_triangles:
        m = o.material_slots[t.material_index].material.name if o.material_slots else '-'
        por[m] = por.get(m, 0) + 1
    print('OBJ', o.name, len(me.loop_triangles), [round(d, 2) for d in o.dimensions], por)
