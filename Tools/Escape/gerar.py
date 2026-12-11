"""blender -b --factory-startup -P gerar.py -- <levantamento> <saida> [ids|todos] [--blend pasta]
Gera as peças, confere normais, mede folga contra a moto real (pneu, balança, motor, botas), exporta .bin para o Unity
(KxEscapeImportar) e fotos de conferência. <levantamento> = pasta do KxEscapeLevantar (Logs/Escape/levantamento)."""
import bpy, bmesh, sys, os, struct, math
D = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, D)
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
import modelos
from pecas import *
from comum import *

A = sys.argv[sys.argv.index('--') + 1:]; LEV, OUT = A[0], A[1]
IDS = A[2].split(',') if len(A) > 2 and not A[2].startswith('-') and A[2] != 'todos' else list(modelos.LISTA)
BLEND = A[A.index('--blend') + 1] if '--blend' in A else None
os.makedirs(OUT, exist_ok=True)


def ignorar(k, nome):
    n = nome.lower(); return any(x in n for x in ('/escape', 'original_escape', 'duto interno')) or k == 8 and 'object_104/' in n or k == 6 and 'object_200/' in n or k == 3 and any(x in n for x in ('muffler', 'silenciador', 'exhaust')) or k == 4 and any(x in n for x in ('394_16', 'cylinder002_207', 'plane069', 'object_400/', 'object_434/'))


PES = {0: ((.284, .341, -.275), (.296, .482, -.606)), 5: ((.251, .450, -.246), (.216, .699, -.370)), 7: ((.293, .366, -.180), (.346, .520, -.437)),
       6: ((.2876, .4007, -.3093), (.235, .600, -.525)), 8: ((.2883, .3920, -.2664), (.235, .610, -.485)), 3: ((.29, .35, -.20), (.30, .51, -.56)), 4: ((.27, .29, -.175), (.28, .43, -.50)), 9: ((.245, .297, -.096), (.205, .432, -.430))}
BAL = ('balan', 'swing', 'braco', 'braço'); RODA = ('eixo_wheel_lr', 'rear wheel', 'pneu', 'tyre')
cache = {}; rel = []; sc = bpy.context.scene
for ident in IDS:
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    tipo, var, fn = modelos.LISTA[ident]; objs = []; ps = []
    for lod in range(3): p = Peca(ident, lod); fn(p); ps.append(p); objs.append(objeto(p, f'LOD{lod}'))
    exportar(objs, ps[0], f'{OUT}/{ident}.bin'); tr = [sum(len(x) - 2 for x in p.f) for p in ps]
    if BLEND: os.makedirs(BLEND, exist_ok=True); bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(f'{BLEND}/{ident}.blend'), compress=True)
    # ---------- normais: um raio vindo de fora não pode bater no avesso de uma face
    me = objs[0][0].data; bv = BVHTree.FromPolygons([v.co for v in me.vertices], [tuple(f.vertices) for f in me.polygons]); furo = tot = 0; rng = np.random.default_rng(3)
    for _ in range(6000):
        d = Vector(rng.normal(size=3)).normalized(); q = me.vertices[int(rng.integers(len(me.vertices)))].co + Vector(rng.normal(size=3)) * .004; h = bv.ray_cast(q + d * 2, -d)
        if h[0] is not None: tot += 1; furo += h[1].dot(d) < -.05
    # ---------- folga
    if tipo not in cache:
        todos = [(n, BVHTree.FromPolygons([Vector(x) for x in v.tolist()], f.tolist()), v) for n, v, f in ler(f'{LEV}/m{tipo}.bin')]; cache[tipo] = [x for x in todos if not ignorar(tipo, x[0])]
        # linha de base: o que o escapamento antigo do modelo já encostava
        base = [x for x in todos if ignorar(tipo, x[0])]; d = {}
        for n, b, v in cache[tipo]:
            k = sum(len(b.overlap(y[1])) for y in base)
            if k: d[n.split('/')[1][:26]] = k
        pb = []
        for x, y, z in PES[tipo]: pb.append(round(1000 * (min(h[3] for t in range(25) for h in [w[1].find_nearest(Vector((x - .015, y + .045 + .035 * t / 24, z + .10 - .27 * t / 24))) for w in base] if h[3] is not None) - .045)))
        l = f'BASE moto {tipo}: pés {pb} mm | encostava em {sorted(d.items(), key=lambda q: -q[1])[:8]}'; print('REL', l); rel.append(l)
    batidas = []
    for n, b, v in cache[tipo]:
        ov = bv.overlap(b)
        if ov:
            c = np.mean([np.array(me.polygons[i].center) for i, _ in ov], axis=0); low = n.lower()
            batidas.append((len(ov), n.split('/')[1][:26] + '|' + n.split('|')[2][:22], '(%.2f,%.2f,%.2f)' % tuple(c), 'RODA' if any(x in low for x in RODA) else 'BALANCA' if any(x in low for x in BAL) else ''))
    batidas.sort(reverse=True); pes = []
    for nm, (x, y, z) in zip(('piloto', 'garupa'), PES[tipo]):
        dmin = 9.
        for k in range(25): t = k / 24; h = bv.find_nearest(Vector((x - .015, y + .045 + .035 * t, z + .10 - .27 * t))); dmin = min(dmin, h[3] - .045)
        pes.append('%s %.0f mm' % (nm, dmin * 1000))
    rod = [x for x in cache[tipo] if any(y in x[0].lower() for y in RODA)]; dr = 9.
    if rod:
        W = np.vstack([x[2] for x in rod]); W = W[W[:, 1] > .1]; pc = np.array([v.co for v in me.vertices]); pc = pc[pc[:, 2] < -.25]
        for sobe in (0, .05, .10):
            kd = KDTree(len(W))
            for i, a in enumerate(W): kd.insert((a[0], a[1] + sobe, a[2]), i)
            kd.balance()
            if len(pc): dr = min(dr, min(kd.find(x)[2] for x in pc[::3]))
    l = f'{ident}: tris {tr} saídas {len(ps[0].saidas)} avesso {furo}/{tot} | pés {", ".join(pes)} | roda (curso 100 mm) {dr * 1000:.0f} mm | toca: ' + '; '.join(f'{a}x {b} {c} {d}' for a, b, c, d in batidas[:9])
    print('REL', l); rel.append(l)
    # ---------- fotos
    for o, _ in objs[1:]: o.hide_render = True
    sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x, sc.render.resolution_y = 760, 540
    if not sc.world: sc.world = bpy.data.worlds.new('w')
    sc.world.use_nodes = True; bg = next((n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'), None)
    if bg: bg.inputs[0].default_value = (.55, .6, .68, 1); bg.inputs[1].default_value = .8
    mn = Vector([min(v.co[i] for v in me.vertices) for i in range(3)]); mx = Vector([max(v.co[i] for v in me.vertices) for i in range(3)]); c = (mn + mx) / 2; R = (mx - mn).length
    for pos, e in (((2, 2.5, -1.5), 120), ((-2, 1.5, 1.5), 70), ((.6, 1.2, -2.4), 60)):
        l = bpy.data.lights.new('l', 'AREA'); l.energy = e; l.size = 1.2; o = bpy.data.objects.new('l', l); bpy.context.collection.objects.link(o); o.location = pos; o.rotation_euler = (c - o.location).to_track_quat('-Z', 'Y').to_euler()
    cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); bpy.context.collection.objects.link(co); sc.camera = co; cam.clip_start = .01
    s0, d0, r0 = ps[0].saidas[0]
    for nm, (olho, alvo, f) in {'geral': (c + Vector((1, .25, -.35)).normalized() * R * 1.35, c, 45), 'boca': (s0 + d0 * .24 + Vector((.05, .05, 0)), s0 - d0 * .02, 60), 'perfil': (s0 + Vector((.42, .12, -.10)), s0 - d0 * .11, 50)}.items():
        z = (olho - alvo).normalized(); x = Vector((0, 1, 0)).cross(z).normalized(); y = z.cross(x)
        co.matrix_world = Matrix(((x.x, y.x, z.x, olho.x), (x.y, y.y, z.y, olho.y), (x.z, y.z, z.z, olho.z), (0, 0, 0, 1))); cam.lens = f; sc.render.filepath = f'{OUT}/{ident}_{nm}.png'; bpy.ops.render.render(write_still=True)
open(f'{OUT}/relatorio.txt', 'w', encoding='utf8').write('\n'.join(rel))
