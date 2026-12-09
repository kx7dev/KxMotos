"""Luminárias dos postes da favela (modelos poste*/zant_light*): posição da lâmpada (faces de material emissivo ou o
topo do poste) e rumo do braço, já no mapa (x;y;z;dx;dz, como Resources/Mapas/ProjetoGrau2_postes.txt).
Uso: blender -b <favela.blend> -P blender_postes.py -- <saida.txt> <desloc x> <desloc y> <desloc z>"""
import bpy, sys, re
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
saida, ox, oy, oz = a[0], float(a[1]), float(a[2]), float(a[3])
linhas = []
for o in bpy.data.collections['Favela'].objects:
    n = o.get('kx_nome', o.name)
    if not re.match(r'(poste|postebr|zant_light)', n): continue
    M = o.matrix_world; me = o.data
    em = [p for p in me.polygons if p.material_index < len(me.materials) and me.materials[p.material_index] and me.materials[p.material_index].get('kx_shader', '').startswith('emissive')]
    if em:
        c = sum((M @ p.center for p in em), Vector()) / len(em)
    else:
        vs = [M @ v.co for v in me.vertices]; zt = max(v.z for v in vs)
        topo = [v for v in vs if v.z > zt - .4]; c = sum(topo, Vector()) / len(topo)
    base = M.translation
    d = Vector((c.x - base.x, c.y - base.y)); d = d.normalized() if d.length > .2 else Vector((0, 0))
    # Blender (x, y, z) -> Unity (x, z, y)
    linhas.append(f"{c.x + ox:.3f};{c.z + oy:.3f};{c.y + oz:.3f};{d.x:.3f};{d.y:.3f}")
open(saida, 'w').write('\n'.join(linhas) + '\n')
print('POSTES', len(linhas))
