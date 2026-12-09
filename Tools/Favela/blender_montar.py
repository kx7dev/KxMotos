"""
Monta uma favela do pacote (Quebrada SHOP) no Blender a partir do XML do CodeWalker (cw_xml.ps1) e do levantamento
(levantar.py): cada modelo (ydr/yft) vira malha com os níveis de detalhe Alto e Baixo, materiais Principled com as
texturas do próprio pacote; texturas de terceiros (Rockstar/GTA, KitBash3D, banco de imagens, murais de terceiros)
ou ausentes são trocadas por texturas CC0 (Tools/Favela/cc0). Cada objeto é posto na posição/giro/escala do YMAP.

Uso: blender -b -P blender_montar.py -- <pasta xml> <objetos.json> <pasta cc0> <saida .blend> [render.png] [conv=inv|dir]
"""
import bpy, bmesh, sys, os, re, json, glob, math
import xml.etree.ElementTree as ET
from mathutils import Quaternion, Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from joaat import NOMES as SHADER_NOMES, joaat

args = sys.argv[sys.argv.index('--') + 1:]
XML, OBJ, CC0, SAIDA = args[:4]
RENDER = args[4] if len(args) > 4 and args[4].endswith('.png') else None
CONV = next((a.split('=')[1] for a in args if a.startswith('conv=')), 'inv')
STREAM = next((a.split('=', 1)[1] for a in args if a.startswith('stream=')), None)

# ------------------------------------------------------------------ texturas
TEX = {}
for f in glob.glob(os.path.join(glob.escape(XML), '**', '*.dds'), recursive=True):
    TEX.setdefault(os.path.splitext(os.path.basename(f))[0].lower(), f)
if STREAM:
    for f in glob.glob(os.path.join(glob.escape(STREAM), '**', '*.dds'), recursive=True):
        TEX.setdefault(os.path.splitext(os.path.basename(f))[0].lower(), f)

# terceiros: GTA V (nomes de texturas da Rockstar), KitBash3D, banco de imagens, murais de pessoas/marcas
TERCEIROS = re.compile(r'^(cs_|im_|dc_|bd_|env_|ah_|ch\d|hw\d|id\d|ss\d|sm_|bh\d|dt\d|vb_|po\d|kt\d|lr_|hei_|apa_|prop_|v_|chainlink|ap\d|'
                       r'kb3d_|dreamstime|.*neymar|.*hexa|.*laeeb|.*mascote|.*copa)', re.I)
# CC0 por palavra-chave do nome original (pasta cc0: <tipo>_diff.jpg / _nor.jpg / _rough.jpg)
SUBST = [
    (r'wiremesh|chainlink|railing|ladder|fnc_|fence', 'alambrado'),
    (r'road|tarmac|asphalt|asfalto|tunnel|crossing|parking|roadmarking', 'asfalto'),
    (r'block|brick|tijolo', 'tijolo'),
    (r'stucco|plaster|reboco|sidewalk', 'reboco'),
    (r'plank|wood|madeira|ply', 'madeira'),
    (r'kerb|curb|pavement|calcada|calçada|concrete|concreto|foundation|noise', 'concreto'),
    (r'dirt|ground|terra|soil|grass|grama|rock', 'terra'),
    (r'metal|rust|grade|tarp', 'metal'),
]
COR_KB3D = {'red': (.55, .1, .08), 'blue': (.1, .25, .55), 'yellow': (.8, .65, .1), 'white': (.85, .85, .82), 'green': (.15, .4, .15), 'rubber': (.05, .05, .05)}

MATS = {}
_imgs = {}

def imagem(caminho, nao_cor=False):
    if caminho in _imgs: return _imgs[caminho]
    try:
        im = bpy.data.images.load(caminho, check_existing=True)
        if nao_cor: im.colorspace_settings.name = 'Non-Color'
    except Exception:
        im = None
    _imgs[caminho] = im
    return im

def cc0(tipo):
    for ext in ('.jpg', '.png'):
        d = os.path.join(CC0, tipo + '_diff' + ext)
        if os.path.exists(d): return d
    return None

def material(shader, textura, normal_tex, alfa, emissivo):
    chave = (shader, textura, normal_tex, alfa, emissivo)
    if chave in MATS: return MATS[chave]
    nome_t = (textura or 'sem_textura').lower()
    m = bpy.data.materials.new('fv_' + nome_t[:50])
    m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = .85
    origem = 'pacote'
    caminho = TEX.get(nome_t)
    if caminho is None or TERCEIROS.match(nome_t):
        origem = 'cc0'
        chave_t = nome_t.replace('_basecolor', '').replace('basecolor', '')
        tipo = next((t for padrao, t in SUBST if re.search(padrao, chave_t)), 'reboco')
        if tipo == 'alambrado': alfa = True
        caminho = cc0(tipo)
        cor = next((c for k, c in COR_KB3D.items() if k in nome_t), None)
        if nome_t.startswith('kb3d_') and ('metalpainted' in nome_t or 'tarp' in nome_t or 'rubber' in nome_t):
            cor = cor or (.1, .25, .55)
            caminho = None; b.inputs['Base Color'].default_value = (*cor, 1); b.inputs['Metallic'].default_value = .2 if 'metal' in nome_t else 0; b.inputs['Roughness'].default_value = .55
        elif nome_t.startswith('kb3d_') and 'stucco' in nome_t:
            tinta = {'mint': (.62, .82, .7), 'ochre': (.85, .66, .35), 'white': (.92, .9, .86)}
            m['kx_tinta'] = next((v for k, v in tinta.items() if k in nome_t), (.9, .88, .84))
        elif re.match(r'gz_v_cl_', nome_t):
            # roupas no varal (texturas do GTA): tecido liso com cor sorteada pelo nome
            h = (joaat(nome_t) % 1000) / 1000.0
            import colorsys
            caminho = None; b.inputs['Base Color'].default_value = (*colorsys.hsv_to_rgb(h, .55, .7), 1); b.inputs['Roughness'].default_value = .9
        m['kx_cc0'] = tipo
    m['kx_origem'] = origem; m['kx_textura'] = nome_t; m['kx_shader'] = shader
    if caminho:
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = imagem(caminho)
        if m.get('kx_tinta'):
            mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1
            mix.inputs['B'].default_value = (*m['kx_tinta'], 1)
            nt.links.new(tx.outputs['Color'], mix.inputs['A']); nt.links.new(mix.outputs['Result'], b.inputs['Base Color'])
        else:
            nt.links.new(tx.outputs['Color'], b.inputs['Base Color'])
        if alfa:
            nt.links.new(tx.outputs['Alpha'], b.inputs['Alpha'])
            m.blend_method = 'CLIP' if hasattr(m, 'blend_method') else None
        if origem == 'cc0':
            # textura CC0 em metros: projeção pela UV original escalada não serve -> usa coordenadas do objeto (caixa)
            tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping')
            mp.inputs['Scale'].default_value = (.5, .5, .5)
            nt.links.new(tc.outputs['UV'], mp.inputs['Vector']); nt.links.new(mp.outputs['Vector'], tx.inputs['Vector'])
            nr = os.path.join(CC0, m['kx_cc0'] + '_nor.jpg')
            if os.path.exists(nr):
                tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = imagem(nr, True)
                nt.links.new(mp.outputs['Vector'], tn.inputs['Vector'])
                nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tn.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
        if emissivo:
            nt.links.new(tx.outputs['Color'], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.5
    if normal_tex and origem == 'pacote' and TEX.get(normal_tex.lower()):
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = imagem(TEX[normal_tex.lower()], True)
        nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(tn.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    if shader.startswith('glass'):
        b.inputs['Alpha'].default_value = .35; b.inputs['Roughness'].default_value = .05
    MATS[chave] = m
    return m

# ------------------------------------------------------------------ malhas do CWXML
def num(e, attr='value', pad=0.0):
    return float(e.get(attr)) if e is not None and e.get(attr) is not None else pad

def ler_drawable(d, nome):
    shaders = []
    for it in d.findall('./ShaderGroup/Shaders/Item'):
        fn = (it.findtext('FileName') or '').lower()
        sh = SHADER_NOMES.get(int(fn[5:], 16), fn) if fn.startswith('hash_') else fn.replace('.sps', '')
        tex = {p.get('name'): p.findtext('Name') for p in it.findall('./Parameters/Item') if p.get('type') == 'Texture'}
        shaders.append((sh, tex))
    lods = {}
    for nivel, tag in (('alto', 'DrawableModelsHigh'), ('medio', 'DrawableModelsMedium'), ('baixo', 'DrawableModelsLow')):
        geoms = []
        for mod in d.findall(f'./{tag}/Item'):
            for g in mod.findall('./Geometries/Item'):
                si = int(num(g.find('ShaderIndex')))
                vb = g.find('VertexBuffer'); lay = [c.tag for c in vb.find('Layout')]
                dados = (vb.findtext('Data') or vb.findtext('Data2') or '').strip().splitlines()
                pos, uv, nor = [], [], []
                for linha in dados:
                    partes = linha.strip().split('   ')
                    for comp, val in zip(lay, partes):
                        v = val.split()
                        if comp == 'Position': pos.append((float(v[0]), float(v[1]), float(v[2])))
                        elif comp == 'Normal': nor.append((float(v[0]), float(v[1]), float(v[2])))
                        elif comp == 'TexCoord0': uv.append((float(v[0]), 1.0 - float(v[1])))
                idx = [int(x) for x in (g.find('IndexBuffer').findtext('Data') or '').split()]
                geoms.append((si, pos, uv, nor, idx))
        if geoms: lods[nivel] = geoms
    return shaders, lods

def malha(nome, shaders, geoms):
    me = bpy.data.meshes.new(nome)
    verts, faces, uvs, mats_idx, nors = [], [], [], [], []
    slots = []
    for si, pos, uv, nor, idx in geoms:
        sh, tex = shaders[si] if si < len(shaders) else ('default', {})
        dif = tex.get('DiffuseSampler') or tex.get('TextureSampler_layer0')
        alfa = sh.startswith(('decal', 'cutout', 'alpha', 'normal_alpha')) or 'alpha' in sh
        m = material(sh, dif, tex.get('BumpSampler'), alfa, sh.startswith('emissive'))
        if m not in slots: slots.append(m)
        mi = slots.index(m); base = len(verts)
        verts += pos; nors += nor if len(nor) == len(pos) else [(0, 0, 1)] * len(pos)
        for t in range(0, len(idx) - 2, 3):
            faces.append((base + idx[t], base + idx[t + 1], base + idx[t + 2]))
            uvs.append([uv[idx[t + k]] if idx[t + k] < len(uv) else (0, 0) for k in range(3)]); mats_idx.append(mi)
    me.from_pydata(verts, [], faces)
    for m in slots: me.materials.append(m)
    ul = me.uv_layers.new(name='UVMap')
    for p, f_uv, mi in zip(me.polygons, uvs, mats_idx):
        p.material_index = mi
        for k, li in enumerate(p.loop_indices): ul.data[li].uv = f_uv[k]
    try: me.normals_split_custom_set_from_vertices(nors)
    except Exception: pass
    me.validate(clean_customdata=False)
    return me

MODELOS = {}
def modelo(arquivo):
    if arquivo in MODELOS: return MODELOS[arquivo]
    x = os.path.join(XML, arquivo + '.xml')
    res = None
    if os.path.exists(x):
        r = ET.parse(x).getroot()
        d = r if r.tag == 'Drawable' else r.find('Drawable') if r.find('Drawable') is not None else r.find('./Item')
        if d is not None:
            shaders, lods = ler_drawable(d, arquivo)
            if 'alto' in lods:
                nome = os.path.splitext(arquivo)[0]
                alto = malha(nome + '_LOD0', shaders, lods['alto'])
                baixo_g = lods.get('medio') or lods.get('baixo')
                baixo = malha(nome + '_LOD1', shaders, baixo_g) if baixo_g else None
                res = (alto, baixo)
    MODELOS[arquivo] = res
    return res

# ------------------------------------------------------------------ montagem
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
ents = json.load(open(OBJ))
cx = sum(e['pos'][0] for e in ents) / len(ents); cy = sum(e['pos'][1] for e in ents) / len(ents)
cz = min(e['pos'][2] for e in ents)
col = bpy.data.collections.new('Favela'); bpy.context.scene.collection.children.link(col)
col1 = bpy.data.collections.new('Favela_LOD1'); bpy.context.scene.collection.children.link(col1)
sem = 0
for i, e in enumerate(ents):
    md = modelo(e['modelo'])
    if md is None: sem += 1; continue
    x, y, z, w = e['rot']
    q = Quaternion((w, x, y, z))
    if CONV == 'inv': q = q.inverted()
    loc = Vector((e['pos'][0] - cx, e['pos'][1] - cy, e['pos'][2] - cz))
    for me, c, suf in ((md[0], col, ''), (md[1], col1, '_lod1')):
        if me is None: continue
        o = bpy.data.objects.new(f"{i:04d}_{e['nome']}{suf}", me)
        o.location = loc; o.rotation_mode = 'QUATERNION'; o.rotation_quaternion = q
        o.scale = (e['sxy'], e['sxy'], e['sz'])
        o['kx_lod'] = e['lod']; o['kx_nome'] = e['nome']
        c.objects.link(o)
col1.hide_render = True
print(f"MONTADO objetos={len(col.objects)} sem_modelo={sem} malhas={len([m for m in MODELOS.values() if m])} materiais={len(MATS)} centro=({cx:.2f},{cy:.2f},{cz:.2f})")
orig = {}
for m in MATS.values(): orig[m.get('kx_origem')] = orig.get(m.get('kx_origem'), 0) + 1
print('MATERIAIS por origem', orig)
open(os.path.splitext(SAIDA)[0] + '_cc0.txt', 'w').write('\n'.join(sorted({f"{m['kx_textura']} -> {m.get('kx_cc0', '')}" for m in MATS.values() if m.get('kx_origem') == 'cc0'})))
json.dump({'centro': [cx, cy, cz]}, open(os.path.splitext(SAIDA)[0] + '_centro.json', 'w'))
bpy.ops.wm.save_as_mainfile(filepath=SAIDA)

if RENDER:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE_NEXT'
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs['Strength'].default_value = 1.2
    sol = bpy.data.lights.new('sol', 'SUN'); sol.energy = 4; so = bpy.data.objects.new('sol', sol); so.rotation_euler = (math.radians(40), 0, math.radians(30)); sc.collection.objects.link(so)
    for nome, loc, alvo in (('cima', (0, -60, 260), (0, 0, 0)), ('rua', (-60, -140, 60), (0, 0, 20))):
        cam = bpy.data.cameras.new(nome); cam.clip_end = 3000; co = bpy.data.objects.new(nome, cam); sc.collection.objects.link(co)
        co.location = loc; d = Vector(alvo) - Vector(loc); co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.camera = co; sc.render.filepath = RENDER.replace('.png', f'_{nome}.png')
        bpy.ops.render.render(write_still=True)
