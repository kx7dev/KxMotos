"""blender -b --factory-startup -P rua.py -- <saida>
Ponteiras do catálogo de rua (CB500X e Twister): mesmas medidas, entrada e saída do catalogo_rua.json, agora com parede, miolo
perfurado, soldas, cintas e suporte até o chassi. Espaço da peça: entrada em 0, saída em z = comprimento, y para cima.
Nomes do catálogo indicam só o estilo; nenhuma marca é reproduzida."""
import bpy, sys, os, json, math
D = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, D)
from mathutils import Vector
from comum import *
from pecas import *
OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True)
CAT = {p['id']: p for p in json.load(open(os.path.join(D, '../../Assets/KxMotos/Resources/Pecas/catalogo_rua.json'), encoding='utf-8'))['pecas']}
FORMA = {0: 'round', 3: 'tri', 6: 'hex'}
# ponta, cone da ponta, redutor de ruído, início da ponta
EST = {'br_fortuna': ('inox_polido', .34, False, .90), 'br_torbal': ('inox_polido', .42, False, .86), 'br_jeskap': ('preto', .34, False, .84), 'br_coyote': ('inox_polido', .38, False, .86), 'br_protork': ('aluminio', .30, False, .90),
       'br_dore': ('inox', .40, True, .87), 'br_gemoto': ('inox_polido', .28, True, .86), 'br_curto': ('carbono', .32, False, .82), 'br_artesanal': ('inox', .30, False, .84)}


def peca(p, c):
    L, r, mat = c['length'], c['r'], c['finish']; a, b = V(0, 0, 0), V(0, 0, L); zc = cinta(c)
    if c['id'] in EST:
        ponta, cone, db, fim = EST[c['id']]; forma = FORMA[c['shape']]; rx, ry = r, r * .92
        p.silencioso(a, b - V(0, 0, .004), forma, rx, ry, mat, c['tip'] - .001, ponta, entrada=.0205, corpo=(max(.12, c['body'] / L), fim), db=db, cone=cone, prof=min(.20, L * .55))
        p.saidas[0] = (b, V(0, 0, 1), p.saidas[0][2]); p.abracadeira(quadros([V(0, 0, .014), V(0, 0, .02)])[0], .0205, .013, orelha=-1.1)
        p.abracadeira(quadros([V(0, 0, zc), V(0, 0, zc + .01)])[0], (rx + .0004, ry + .0004), .020, 'preto', forma, orelha=math.pi / 2)
        if c['id'] == 'br_artesanal':     # emenda longitudinal da chapa calandrada, soldada à mão
            z0, z1 = L * max(.12, c['body'] / L) + .012, L * fim - .012; q = [(V(0, -ry + .0002, z0 + (z1 - z0) * i / 60), V(0, 0, 1), V(1, 0, 0), V(0, 1, 0)) for i in range(61)]
            if p.lod == 0: p.loft(q, [(.0030 + .0006 * (i % 2), .0012 + .0005 * (i % 2)) for i in range(61)], 'solda', 'round', 10)
        return
    # cano aberto: parede fina, corte chanfrado e solda na entrada
    R = r if c['id'] == 'br_direto' else c['tip'] + .0015; f = lambda t: .0205 + (R - .0205) * min(1, t / (.22 if c['id'] == 'br_direto' else .08)); n0 = len(p.v)
    p.tubo([a, V(0, 0, L * .5), b], f, mat, esp=.0015, n=40, passos=(26, 12, 6)[p.lod], dentro=L * .85, pontas=(False, True)); ate = len(p.v)
    for i in range(n0, ate):
        k = max(0, (p.v[i].z - L * .72) / (L * .28)); p.v[i].z += c['cut'] * p.v[i].y * k * k
    p.solda(quadros([V(0, 0, .012), V(0, 0, .02)])[0], .0205); p.abracadeira(quadros([V(0, 0, .026), V(0, 0, .03)])[0], f(.026 / L), .011, orelha=-1.1); p.abracadeira(quadros([V(0, 0, zc), V(0, 0, zc + .01)])[0], f(zc / L), .014, 'preto', orelha=math.pi / 2)
    p.saidas.append((b, V(0, 0, 1), R - .0015))


def cinta(c): return c['length'] * (.42 if c['id'] in EST else .38)


# encaixe de cada moto (perfil da oficina) e ponto do chassi medido no levantamento: alça da pedaleira da garupa
MOTO = {3: ((.30, .27, -.60), (.03, .27, -.962), (.207, .500, -.585)), 4: ((.28, .25, -.57), (.04, .24, -.970), (.172, .402, -.505))}
for i, c in CAT.items():
    objs = []; ps = []
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for l in range(3): p = Peca(i, l); peca(p, c); ps.append(p); objs.append(objeto(p, f'LOD{l}'))
    exportar(objs, ps[0], f'{OUT}/{i}.bin'); print('REL', i, [sum(len(x) - 2 for x in p.f) for p in ps], [round(x, 4) for x in ps[0].saidas[0][0]], round(ps[0].saidas[0][2], 4))
    for k, (e, d, alvo) in MOTO.items():
        if k not in c['compat']: continue
        ob = []; e = V(e); d = V(d).normalized(); z = cinta(c); r = c['r'] * .92 if i in EST else max(c['tip'], c['r'] if i == 'br_direto' else 0) + .002; cima = (V(0, 1, 0) - d * d.y).normalized()
        for l in range(3): p = Peca('sup', l); p.suporte(e + d * z + cima * (r + .011), cima, d, alvo, larg=.009); p.saidas = [(V(alvo), V(0, 1, 0), .01)]; ob.append(objeto(p, f'S{l}'))
        exportar(ob, p, f'{OUT}/sup_{k}_{i}.bin')
