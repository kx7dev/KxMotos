import bpy, sys, numpy as np, mathutils
tmp, vis, ctr, tam = sys.argv[sys.argv.index('--') + 1:]; ctr = [float(x) for x in ctr.split(',')]; tam = float(tam)
sys.path.insert(0, __file__.rsplit('\\', 1)[0].rsplit('/', 1)[0])
DIRS = {'d': ((1, 0, 0), (0, 1, 0)), 'e': ((-1, 0, 0), (0, 1, 0)), 'f': ((0, 0, 1), (0, 1, 0)), 't': ((0, 0, -1), (0, 1, 0)), 'c': ((0, 1, 0), (0, 0, 1)), 'b': ((0, -1, 0), (0, 0, 1)), 'D': ((.75, .35, .56), (0, 1, 0)), 'T': ((.6, .35, -.72), (0, 1, 0)), 'U': ((.5, -.5, -.7), (0, 1, 0)), 'F': ((-.5, -.4, .75), (0, 1, 0))}
bpy.ops.wm.read_factory_settings(use_empty=True); z = np.load(tmp + '/m.npz'); v = z['v'].copy(); v[:, 0] *= -1; t = z['t'][:, ::-1]; c = z['c'][:, :]
m = bpy.data.meshes.new('m'); m.from_pydata(v.tolist(), [], t.tolist()); ca = m.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER'); cc = np.ones((len(m.loops), 4), np.float32); cc[:, :3] = np.repeat(c, 3, 0)[:len(m.loops)]; ca.data.foreach_set('color', cc.ravel()); m.color_attributes.active_color = ca
o = bpy.data.objects.new('m', m); sc = bpy.context.scene; sc.collection.objects.link(o); sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'VERTEX'; sh.show_cavity = True; sh.cavity_type = 'BOTH'; sh.show_backface_culling = False
w = bpy.data.worlds.new('w'); sc.world = w; w.color = (.25, .25, .28); sc.render.resolution_x = sc.render.resolution_y = 900; cd = bpy.data.cameras.new('c'); cd.type = 'ORTHO'; cd.ortho_scale = tam; co = bpy.data.objects.new('c', cd); sc.collection.objects.link(co); sc.camera = co; sc.view_settings.view_transform = 'Standard'; cd.clip_end = 100
C = mathutils.Vector((-ctr[0], ctr[1], ctr[2]))
for q in vis:
    d = mathutils.Vector(DIRS[q][0]).normalized(); d.x *= -1; up = mathutils.Vector(DIRS[q][1]); up.x *= -1; r = up.cross(d).normalized(); u = d.cross(r); M = mathutils.Matrix((r, u, d)).transposed().to_4x4(); M.translation = C + d * 6; co.matrix_world = M; sc.render.filepath = f'{tmp}/{q}.png'; bpy.ops.render.render(write_still=True)
