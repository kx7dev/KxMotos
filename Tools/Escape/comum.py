"""Leitura do levantamento, materiais, malha do Blender e exportação .bin, usados pelos geradores de escapamento."""
import bpy, bmesh, struct, math
import numpy as np
from mathutils import Vector
from pecas import *


def ler(p):
    b = open(p, 'rb').read(); o = 0; r = []
    while o < len(b):
        n = 0; s = 0
        while True:
            c = b[o]; o += 1; n |= (c & 127) << s; s += 7
            if c < 128: break
        nome = b[o:o + n].decode('utf8'); o += n
        k = struct.unpack_from('<i', b, o)[0]; o += 4; v = np.frombuffer(b, '<f4', k * 3, o).reshape(-1, 3); o += k * 12
        k = struct.unpack_from('<i', b, o)[0]; o += 4; f = np.frombuffer(b, '<i4', k, o).reshape(-1, 3); o += k * 4; r.append((nome, v, f))
    return r


COR = {'inox': (.62, .62, .64), 'inox_polido': (.80, .80, .82), 'titanio': (.55, .50, .47), 'carbono': (.06, .06, .07), 'preto': (.035, .035, .04), 'interior': (.05, .045, .04),
       'perfurado': (.10, .09, .08), 'solda': (.50, .47, .50), 'parafuso': (.45, .45, .48), 'borracha': (.02, .02, .02), 'aluminio': (.70, .71, .73), 'fundo': (.004, .004, .004)}
MAT = {}
for k, c in COR.items():
    m = bpy.data.materials.new(k); m.diffuse_color = (*c, 1); m.use_nodes = True; bs = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Base Color'].default_value = (*c, 1); bs.inputs['Metallic'].default_value = 0 if k in ('carbono', 'borracha', 'interior', 'preto', 'fundo') else 1
    bs.inputs['Roughness'].default_value = {'inox_polido': .14, 'inox': .30, 'titanio': .34, 'carbono': .18, 'interior': .9, 'preto': .5}.get(k, .4); m.use_backface_culling = True; MAT[k] = m


def objeto(p, nome):
    me = bpy.data.meshes.new(nome); me.from_pydata([tuple(v) for v in p.v], [], p.f); us = sorted(set(p.m), key=MATS.index)
    for u in us: me.materials.append(MAT[u])
    uvl = me.uv_layers.new(name='UV')
    for pl, u, m in zip(me.polygons, p.uv, p.m):
        pl.material_index = us.index(m); pl.use_smooth = True
        for li, w in zip(pl.loop_indices, u): uvl.data[li].uv = w
    me.update(); o = bpy.data.objects.new(nome, me); bpy.context.collection.objects.link(o)
    b = bmesh.new(); b.from_mesh(me); bmesh.ops.remove_doubles(b, verts=b.verts, dist=2e-6)
    for e in b.edges:
        if len(e.link_faces) != 2 or e.calc_face_angle(3.14) > math.radians(38): e.smooth = False
    bmesh.ops.triangulate(b, faces=[f for f in b.faces if len(f.verts) > 3]); b.to_mesh(me); b.free(); me.update(); return o, us


def exportar(objs, p0, caminho):
    with open(caminho, 'wb') as w:
        def S(s): b = s.encode(); w.write(struct.pack('<B', len(b)) + b)
        w.write(struct.pack('<iB', 3, len(objs)))
        for o, us in objs:
            me = o.data; me.calc_loop_triangles(); cn = me.corner_normals; uv = me.uv_layers[0].data; mapa = {}; vs = []; tris = [[] for _ in us]
            for t in me.loop_triangles:
                for li in t.loops:
                    vi = me.loops[li].vertex_index; n = cn[li].vector; u = uv[li].uv; k = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(u[0], 4), round(u[1], 4)); i = mapa.get(k)
                    if i is None: i = mapa[k] = len(vs); co = me.vertices[vi].co; vs.append((co.x, co.y, co.z, n.x, n.y, n.z, u[0], u[1]))
                    tris[t.material_index].append(i)
            w.write(struct.pack('<i', len(vs))); w.write(np.array(vs, '<f4').tobytes()); w.write(struct.pack('<B', len(us)))
            for u, t in zip(us, tris): S(u); w.write(struct.pack('<i', len(t))); w.write(np.array(t, '<i4').tobytes())
        w.write(struct.pack('<B', len(p0.saidas)))
        for c, d, r in p0.saidas: w.write(struct.pack('<7f', *c, *d, r))
