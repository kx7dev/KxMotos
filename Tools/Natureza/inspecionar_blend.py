import bpy
for o in sorted(bpy.data.objects, key=lambda o: o.name):
    if o.type != 'MESH': continue
    dg = bpy.context.evaluated_depsgraph_get(); oe = o.evaluated_get(dg); me = oe.to_mesh(); me.calc_loop_triangles()
    print('OBJ', o.name, len(me.loop_triangles), [round(d, 2) for d in o.dimensions], [m.name for m in o.data.materials], 'colecoes', [c.name for c in o.users_collection])
    oe.to_mesh_clear()
