"""Prepara a Honda CG 160 Fan 2025 para o KxMotos a partir de uma CÓPIA do CG160_UNITY.blend (nunca do MASTER).

  blender -b <copia.blend> -P preparar.py -- <pasta de saida>

O que faz: passa tudo para metros reais no espaço do LeanPivot (chão em 0, moto centrada), separa as peças por ilha de
geometria, põe cada pivô no lugar real, troca os materiais do FiveM por nomes de função (as texturas do modelo são cor
chapada e não vão para o jogo), tira o painel estático, a placa de San Andreas e a marca em relevo dela, e exporta o FBX.
Nenhum triângulo é simplificado; o relatório soma o que entrou, o que saiu e o motivo.
Eixos: no Blender x = direita, y = frente, z = cima. No relatório e no jogo: X direita, Y cima, Z frente."""
import bpy, sys, os, json, math
import numpy as np
from mathutils import Vector, Matrix, Quaternion

OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True)
if bpy.context.object and bpy.context.object.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')   # o arquivo foi salvo em modo de edição
S = .8934            # 1.311 mm de entre-eixos e pneus 80/100-18 e 100/80-18 (manual D2203-MAN-1332, p. 108 e 110)


def coords(o):
    m = o.data; n = len(m.vertices); c = np.empty(n * 3); m.vertices.foreach_get('co', c); c = c.reshape(-1, 3)
    M = np.array(o.matrix_world); return c @ M[:3, :3].T + M[:3, 3]


# ------------------------------------------------------------------ nivelamento: os dois pneus no chão, moto centrada
pf, pr = [coords(bpy.data.objects[n]) * S for n in ('wheel_lf.child', 'wheel_lr.child')]
def disco(c): a, b = c.min(0), c.max(0); return (a + b) / 2, max(b[1] - a[1], b[2] - a[2]) / 2
cf, rf = disco(pf); cr, rr = disco(pr)
ang = math.atan2((cf[2] - rf) - (cr[2] - rr), cf[1] - cr[1]); R = np.array(Matrix.Rotation(-ang, 3, 'X'))
cf2, cr2 = R @ cf, R @ cr
DES = np.array([-(cf2[0] + cr2[0]) / 2, -((cf2[1] + rf) + (cr2[1] - rr)) / 2, -(cf2[2] - rf)])
def final(c): return (c * S) @ R.T + DES
EF, ER = R @ cf + DES, R @ cr + DES
uni = lambda v: [round(float(v[0]), 5), round(float(v[2]), 5), round(float(v[1]), 5)]
print('REL eixo dianteiro', uni(EF), 'raio', round(rf, 4), '| traseiro', uni(ER), 'raio', round(rr, 4), '| entre-eixos', round(EF[1] - ER[1], 4), '| giro', round(math.degrees(ang), 3))

# ------------------------------------------------------------------ materiais (nome = função; Editor/KxCG160Importar cria os .mat)
NOMES = ['Pintura_cg', 'cg_plastico_fosco', 'cg_plastico_texturizado', 'cg_quadro', 'cg_aluminio_fundido', 'cg_aluminio_acetinado', 'cg_motor_escuro', 'cg_cromado', 'cg_tubo_preto', 'cg_mola_escura', 'cg_parafuso',
         'cg_disco_usinado', 'cg_borracha_pneu', 'cg_borracha', 'cg_aro_liga', 'cg_banco_courino', 'cg_corrente', 'cg_selo_prata', 'cg_selo_vermelho', 'cg_selo_branco', 'cg_espelho', 'cg_vidro_painel', 'cg_vidro_farol', 'cg_vidro_pisca',
         'cg_refletor', 'cg_placa_br', 'cg_tela', 'cg_farol_interno', 'cg_pisca_interno', 'cg_lanterna_lente', 'cg_lanterna_fundo', 'cg_aviso_laranja', 'cg_tubo_interno']
for n in NOMES: bpy.data.materials.new(n)

# ------------------------------------------------------------------ ilhas
class Ilha: pass
def ilhas(o):
    m = o.data; co = final(coords(o)); key = np.round(co * 25000).astype(np.int64); _, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel()
    pai = np.arange(inv.max() + 1)
    def r(i):
        while pai[i] != i: pai[i] = pai[pai[i]]; i = pai[i]
        return i
    pols = [tuple(p.vertices) for p in m.polygons]
    for f in pols:
        a = r(inv[f[0]])
        for v in f[1:]:
            b = r(inv[v])
            if a != b: pai[b] = a
    d = {}
    for k, f in enumerate(pols): d.setdefault(r(inv[f[0]]), []).append(k)
    L = []
    for fs in d.values():
        x = Ilha(); x.f = fs; vs = np.array(sorted({v for k in fs for v in pols[k]})); c = co[vs] * 1000; x.n = len(vs); x.a = np.array([c[:, 0].min(), c[:, 2].min(), c[:, 1].min()]); x.b = np.array([c[:, 0].max(), c[:, 2].max(), c[:, 1].max()]); x.c = (x.a + x.b) / 2
        x.mats = {m.materials[m.polygons[k].material_index].name for k in fs}; L.append(x)
    return L, co


destino = {}; fora = {}; tri_in = 0
def tris(m, fs): return sum(len(m.polygons[k].vertices) - 2 for k in fs)
def por(nome, o, fs, mat): destino.setdefault(nome, []).append((o, fs, mat))
def tira(motivo, o, fs): fora.setdefault(motivo, [0, 0]); fora[motivo][0] += 1; fora[motivo][1] += tris(o.data, fs)

PLAST = {'vehicle_generic_black_plastic', 'CG160_Plastic_Front_Black'}
def base(mat, padrao):
    """Material de função a partir do material do modelo, quando a peça não pede outro."""
    if mat == 'vehicle_generic_smallspecmap [PRIMARY]': return 'Pintura_cg'
    if mat in PLAST: return 'cg_plastico_texturizado'
    if mat == 'orange': return 'cg_aviso_laranja'
    if mat.startswith('cinza'): return padrao[1]
    return padrao[0]

def lado(x): return 'dir' if x.c[0] > 0 else 'esq'

def regra(nome, x):
    """(objeto de destino, função material->nome) ou (None, motivo)."""
    a, b, c = x.a, x.b, x.c; P = lambda *p: (lambda m: base(m, p))
    if nome == 'Adesivo': return 'Tanque_abas', lambda m: 'cg_selo_prata'
    if nome.startswith('Al'): return 'Alcas', lambda m: 'cg_plastico_texturizado'
    if nome == 'Bananinha': return 'Frente_abas', lambda m: 'Pintura_cg'
    if nome == 'Banco': return 'Banco', lambda m: 'cg_banco_courino'
    if nome.startswith('Carca') and 'Farol' in nome:
        if x.n > 1500: return 'Painel', P('cg_plastico_fosco', 'cg_plastico_fosco')
        if a[1] > 975 and b[0] < -50 and x.n > 100: return 'Painel', lambda m: 'cg_borracha'       # botões SEL e SET
        if c[1] > 940 and x.n < 110: return None, 'painel estático do modelo (algarismos e ícones em relevo)'
        if x.n > 1000: return 'Farol_carcaca', lambda m: 'cg_plastico_fosco'
        if x.n == 322: return 'Frente', lambda m: 'cg_borracha'                                     # coxins das setas
        return 'Frente', lambda m: 'cg_plastico_texturizado'
    if nome.startswith('Carca') and 'Pisca' in nome: return 'Seta_frente_' + lado(x), P('cg_plastico_fosco', 'cg_pisca_interno')
    if nome == 'Fundo lanterna': return 'Lanterna_fundo', lambda m: 'cg_lanterna_fundo'
    if nome == 'Lateral': return 'Laterais', lambda m: 'cg_selo_vermelho' if m == 'vermelho' else 'cg_selo_branco' if m == 'vehicle_generic_smallspecmap' else 'cg_plastico_texturizado'
    if nome == 'Traseira': return 'Rabeta_lateral', lambda m: 'Pintura_cg'
    if nome == 'Vidro Farol':
        if c[1] > 950 and abs(c[0]) < 60: return 'Painel_vidro', lambda m: 'cg_vidro_painel'
        if abs(c[0]) > 100: return 'Seta_vidro_frente_' + lado(x), lambda m: 'cg_vidro_pisca'
        return 'Farol_vidro', lambda m: 'cg_vidro_farol'
    if nome == 'headlight_l': return 'Farol_refletor', lambda m: 'cg_farol_interno'
    if nome.startswith('indicator_'): return 'Seta_lampada_' + ('frente_' if nome[-1] == 'f' else 'tras_') + lado(x), lambda m: 'cg_pisca_interno'
    if nome == 'taillight_l': return 'Lanterna_lente', lambda m: 'cg_lanterna_lente'
    if nome == 'amortecedor': return 'Amortecedor_' + lado(x), (lambda m: 'cg_mola_escura' if x.n in (1636, 291) or m == 'preto moto' else 'cg_aluminio_acetinado' if x.n > 250 else 'cg_parafuso')
    if nome == 'bacalhau':
        if x.n > 1800: return 'Pedaleira_garupa_' + lado(x), lambda m: 'cg_aluminio_acetinado'
        if x.n < 56 and 428 < c[1] < 520 and abs(c[0]) > 128 and -520 < c[2] < -380: return 'Pedaleira_garupa_' + lado(x), lambda m: 'cg_aluminio_acetinado'   # dentes da borracha
        if c[0] > 60 and b[0] > 170 and c[1] < 320 and c[2] > -90: return 'Pedal_freio', lambda m: 'cg_quadro'
        return 'Bacalhau', P('cg_quadro', 'cg_aluminio_acetinado')
    if nome == 'bodyshell':
        if 'vehicle_generic_smallspecmap [PRIMARY]' in x.mats: return ('Tanque_abas' if a[2] > 0 else 'Tanque'), lambda m: 'Pintura_cg'
        if 'preto moto' in x.mats: return 'Tanque_miolo', lambda m: 'cg_plastico_texturizado'
        return 'Tanque_tampa', lambda m: 'cg_parafuso' if m == 'cinza' else 'cg_aluminio_acetinado'
    if nome == 'chassis':
        if abs(c[0]) > 100 and 230 < c[1] < 300 and c[2] < 0 and x.n in (186, 180): return 'Pedaleira_piloto_' + lado(x), lambda m: 'cg_borracha' if x.n == 186 else 'cg_quadro'
        return 'Quadro', P('cg_quadro', 'cg_parafuso')
    if nome == 'engineblock':
        if b[2] > 400 and a[1] > 190 and x.n < 260 and b[1] > 800: return 'Cabos_direcao', lambda m: 'cg_plastico_fosco'
        if x.n > 1600: return 'Escape', lambda m: 'cg_tubo_preto'
        if c[0] > 125 and c[2] < -150: return 'Escape', P('cg_plastico_fosco', 'cg_parafuso')
        return 'Motor', P('cg_motor_escuro', 'cg_aluminio_fundido')
    if nome == 'extra_1': return ('Cavalete_suporte' if x.n in (98, 35) else 'Cavalete'), lambda m: 'cg_mola_escura' if x.n == 540 else 'cg_quadro'
    if nome == 'filtro': return 'Filtro', P('cg_plastico_fosco', 'cg_aluminio_acetinado')
    if nome == 'forks_l':
        if x.n == 1240: return 'Paralama_diant', lambda m: 'cg_plastico_texturizado'
        if 535 < c[1] < 590 and x.n in (314, 240, 190, 102): return 'Paralama_diant', lambda m: 'cg_parafuso'
        if c[1] > 440 and c[0] > 60 and x.n not in (780,): return 'Cabo_freio', lambda m: 'cg_borracha'
        if x.n == 230 or x.n == 152: return 'Cabo_freio', lambda m: 'cg_borracha'
        return 'Garfo_inferior', lambda m: 'cg_mola_escura' if m in ('azulfoda', '_brakedisk_diff') else 'cg_motor_escuro' if m == 'preto moto' else 'cg_parafuso' if m.startswith('cinza') else base(m, ('cg_motor_escuro', 'cg_parafuso'))
    if nome == 'forks_u': return ('Garfo_tubos', lambda m: 'cg_cromado') if 'cinza' in x.mats or (x.n == 30 and c[1] < 520) else ('Mesa', P('cg_quadro', 'cg_parafuso'))
    if nome == 'handlebars':
        if x.n == 522: return 'Manete_freio', lambda m: 'cg_quadro'
        if x.n == 238: return 'Manete_embreagem', lambda m: 'cg_quadro'
        if x.n == 570: return 'Punho_direito', lambda m: 'cg_borracha'
        if x.n == 483: return 'Punho_esquerdo', lambda m: 'cg_borracha'
        if a[1] < 925 and x.n < 260: return 'Cabos_direcao', lambda m: 'cg_plastico_fosco'
        if x.n == 702: return 'Guidao', lambda m: 'cg_cromado'
        return 'Guidao_comandos', lambda m: 'cg_selo_vermelho' if m == 'vermelho' else 'cg_selo_branco' if m == 'vehicle_generic_smallspecmap' else 'cg_parafuso' if m.startswith('cinza') else 'cg_plastico_fosco'
    if nome == 'misc_a': return 'Retrovisor_' + lado(x), lambda m: 'cg_espelho' if m == 'black.003' else 'cg_plastico_fosco' if x.n > 200 or x.n < 10 else 'cg_quadro'
    if nome == 'misc_b':
        if x.n == 2910: return 'Gancho_' + lado(x), lambda m: 'cg_quadro'
        if x.n in (180,) : return 'Rabeta', lambda m: 'cg_parafuso'
        if x.n in (432, 408): return 'Rabeta', lambda m: 'cg_plastico_texturizado'
        return 'Quadro_tras', P('cg_plastico_fosco', 'cg_parafuso') if x.n != 1016 else (lambda m: 'cg_plastico_texturizado')
    if nome == 'misc_c':
        if 'dinghyblack' in x.mats: return None, 'marca do autor do modelo em relevo na placa'
        if 'vehicle_licenseplate' in x.mats or 'vehicle_generic_detail2' in x.mats: return None, 'placa de San Andreas (entra a brasileira)'
        if 'vehicle_generic_glasswindows2' in x.mats or (abs(c[0]) > 90 and c[1] > 700): return 'Seta_tras_' + lado(x), lambda m: 'cg_vidro_pisca' if m == 'vehicle_generic_glasswindows2' else 'cg_pisca_interno' if m.startswith('cinza') else 'cg_plastico_fosco'
        if 'uni_stopreflector_diff' in x.mats: return 'Suporte_placa', lambda m: 'cg_refletor' if m == 'uni_stopreflector_diff' else 'cg_plastico_fosco'
        if x.n == 162: return 'Suporte_placa', lambda m: 'cg_borracha'
        return 'Suporte_placa', lambda m: 'cg_plastico_texturizado'
    if nome == 'swingarm':
        if x.n in (1706, 566, 560, 91, 74, 70, 67, 66, 60, 50, 45) and c[0] > 45: return 'Balanca_freio', P('cg_aluminio_acetinado', 'cg_parafuso')
        if x.n < 50 and c[0] < -60: return 'Corrente', lambda m: 'cg_corrente'
        return 'Balanca_braco', (lambda m: 'cg_plastico_fosco' if x.n in (1019, 99) else 'cg_quadro' if m in PLAST or m == 'preto moto' else 'cg_parafuso')
    if nome == 'wheel_front':
        if '_brakedisk_diff' in x.mats: return 'Roda_diant_disco', lambda m: 'cg_disco_usinado'
        return 'Roda_diant_aro', lambda m: 'cg_parafuso' if m.startswith('cinza') else 'cg_borracha' if m == 'black.001' and x.n < 100 else 'cg_aro_liga'
    if nome == 'wheel_rear':
        if c[0] < -75 and x.n != 480: return 'Roda_tras_coroa', lambda m: 'cg_corrente' if m.startswith('cinza') else 'cg_parafuso'
        return 'Roda_tras_aro', lambda m: 'cg_parafuso' if m.startswith('cinza') else 'cg_borracha' if m == 'black.001' else 'cg_aro_liga'
    if nome == 'wheel_lf.child': return 'Roda_diant_borracha', lambda m: 'cg_borracha_pneu'
    if nome == 'wheel_lr.child': return 'Roda_tras_borracha', lambda m: 'cg_borracha_pneu'
    raise Exception(nome)


CO = {}
for o in [o for o in bpy.data.objects if o.type == 'MESH' and '.col' not in o.name]:
    L, CO[o.name] = ilhas(o); tri_in += tris(o.data, range(len(o.data.polygons)))
    for x in L:
        d, f = regra(o.name, x)
        if d is None: tira(f, o, x.f)
        elif d == 'Painel' and x.n > 1500:
            # o mostrador antigo e os algarismos colados nele saem; carcaça e moldura ficam
            m = o.data; est = {'vehicle_generic_smallspecmap.001', 'vehicle_generic_black_plastic.001'}; k1 = [k for k in x.f if m.materials[m.polygons[k].material_index].name not in est]; k2 = [k for k in x.f if k not in set(k1)]
            por(d, o, k1, f); tira('painel estático do modelo (algarismos e ícones em relevo)', o, k2)
        else: por(d, o, x.f, f)

# ------------------------------------------------------------------ pivôs reais (espaço do jogo, metros)
def caixa(nome):
    c = np.vstack([CO[o.name][sorted({v for k in fs for v in o.data.polygons[k].vertices})] for o, fs, _ in destino[nome]]); return c.min(0), c.max(0), c
CASTER = math.radians(27 + 35 / 60); TRAIL = .107
eixo = np.array([0, -math.sin(CASTER), math.cos(CASTER)]); tras = np.array([0, -math.cos(CASTER), -math.sin(CASTER)])
OFF = rf * math.sin(CASTER) - TRAIL * math.cos(CASTER); P0 = EF + tras * OFF
col = P0 + eixo * ((.80 - P0[2]) / eixo[2]); col[0] = 0
# conferência: tubos do garfo do modelo contra o cáster do manual
_, _, t = caixa('Garfo_tubos'); t = t[t[:, 0] > 0]; u = np.linalg.svd(t - t.mean(0))[2][0]; u = u * np.sign(u[2])
print('REL coluna em', uni(col), 'eixo', uni(eixo), 'recuo da mesa', round(OFF * 1000, 1), 'mm | tubo do garfo no modelo:', round(math.degrees(math.atan2(-u[1], u[2])), 2), 'graus (manual 27,58)')
a, b, _ = caixa('Balanca_braco'); piv = np.array([0, -.1235, .359]);
for o, fs, _ in destino['Balanca_braco']:
    c = CO[o.name][sorted({v for k in fs for v in o.data.polygons[k].vertices})]
    if len(c) == 585: piv = (c.min(0) + c.max(0)) / 2
piv[0] = 0; print('REL pivô da balança', uni(piv))
PIV = {'Balanca_braco': piv, 'Balanca_freio': piv, 'Corrente': piv}
for n in destino:
    if n.startswith('Roda_diant'): PIV[n] = np.array([0, EF[1], EF[2]])
    elif n.startswith('Roda_tras'): PIV[n] = np.array([0, ER[1], ER[2]])
    elif n in ('Guidao', 'Guidao_comandos', 'Mesa', 'Garfo_tubos', 'Garfo_inferior', 'Frente', 'Frente_abas', 'Painel', 'Cabos_direcao', 'Cabo_freio', 'Paralama_diant', 'Painel_vidro', 'Farol_carcaca', 'Farol_refletor', 'Farol_vidro'): PIV[n] = col
dobra = {}
for s, l in ((1, 'dir'), (-1, 'esq')):
    o_, f_, _ = max(destino['Pedaleira_garupa_' + l], key=lambda q: len(q[1])); c = CO[o_.name][sorted({v for k in f_ for v in o_.data.polygons[k].vertices})]; a, b = c.min(0), c.max(0); dobra['Pedaleira_garupa_' + l] = np.array([(a[0] + b[0]) / 2, (a[1] + b[1]) / 2 + .0, a[2] + .020]); PIV['Pedaleira_garupa_' + l] = dobra['Pedaleira_garupa_' + l]

# ------------------------------------------------------------------ boca do escape de fábrica: o fundo do tubo estava a 2 cm da saída.
# Sai o fundo raso (e a parede interna dele) e entra um duto de 90 mm com parede e fundo, no eixo medido pela borda.
BOCA = np.array([.1765, -.8506, .4830]); FORA = np.array([0., -.906, .423]); FORA /= np.linalg.norm(FORA); RI = .0079
def duto(nome, c, fora_, r, comp, n=32):
    global tri_duto
    lista = destino[nome]; tira_n = 0
    for k, (o, fs, fm) in enumerate(lista):
        m = o.data; co = CO[o.name]; fica = []
        for f in fs:
            q = co[list(m.polygons[f].vertices)] - c; t = -(q @ fora_); d = np.linalg.norm(q + np.outer(t, fora_), axis=1)
            if d.max() < .0091 and t.min() > -.001 and t.max() < .045 and t.max() > .003 and abs((R @ np.array(m.polygons[f].normal)) @ fora_) > .7: tira_n += len(m.polygons[f].vertices) - 2; continue
            fica.append(f)
        lista[k] = (o, fica, fm)
    fora['fundo raso da boca do escape (entra o duto de 90 mm)'] = [1, tira_n]
    u = np.array([1., 0, 0]); w = np.cross(fora_, u); w /= np.linalg.norm(w); prof = [(0, r), (.004, r), (.03, r), (.06, r), (comp, r), (comp, 0)]; V, F, N, UV = [], [], [], []
    for t, rr in prof:
        for a in range(n): x = 2 * math.pi * a / n; V.append(c - fora_ * t + (u * math.cos(x) + w * math.sin(x)) * rr)
    for i in range(len(prof) - 1):
        for a in range(n):
            b = (a + 1) % n; f = (i * n + a, i * n + b, (i + 1) * n + b, (i + 1) * n + a); p = [V[k] for k in f]; nn = np.cross(p[1] - p[0], p[2] - p[0] if i < len(prof) - 2 else p[3] - p[0]); x = 2 * math.pi * (a + .5) / n
            alvo = -(u * math.cos(x) + w * math.sin(x)) if i < len(prof) - 2 else fora_
            if nn @ alvo < 0: f = f[::-1]
            F.append(f)
            for k in f: x = 2 * math.pi * (k % n) / n; N.append(-(u * math.cos(x) + w * math.sin(x)) if i < len(prof) - 2 else fora_); UV.append([((k % n) / n, prof[k // n][0] * 10)])
    return np.array(V), F, UV, np.array(N)
DUTO = duto('Escape', BOCA, FORA, RI, .09); print('REL boca de fábrica: centro', uni(BOCA), 'para fora', uni(FORA), 'raio interno', RI, 'faces retiradas', fora['fundo raso da boca do escape (entra o duto de 90 mm)'])

# ------------------------------------------------------------------ objetos novos
def arrays(nome):
    V, F, UV, N, MI, ms, CV = [], [], [], [], [], [], []; base_v = 0
    for o, fs, fm in destino[nome]:
        m = o.data; co = CO[o.name]; mapa = {}; cn = m.corner_normals; uvs = [l.data for l in m.uv_layers][:2]; nm = R @ np.array(o.matrix_world.to_3x3().normalized()); cor = m.color_attributes[0] if len(m.color_attributes) else None
        for k in fs:
            p = m.polygons[k]; f = []
            for li in p.loop_indices:
                vi = m.loops[li].vertex_index
                if vi not in mapa: mapa[vi] = base_v + len(mapa); V.append(co[vi])
                f.append(mapa[vi]); N.append(nm @ np.array(cn[li].vector)); UV.append([tuple(u[li].uv) for u in uvs])
                CV.append(tuple(cor.data[li if cor.domain == 'CORNER' else vi].color) if cor else (1, 1, 1, 1))
            F.append(f); q = fm(m.materials[p.material_index].name)
            if q not in ms: ms.append(q)
            MI.append(ms.index(q))
        base_v += len(mapa)
    return np.array(V), F, UV, np.array(N), MI, ms, CV

for o in list(bpy.data.objects): o.name = 'fonte ' + o.name      # libera os nomes para as peças novas
CO = {'fonte ' + k: v for k, v in CO.items()}
novos = []
def criar(nome, V, F, UV, N, MI, ms, CV=None, piv=None):
    p = PIV.get(nome, np.zeros(3)) if piv is None else piv; me = bpy.data.meshes.new(nome); me.from_pydata([tuple(v - p) for v in V], [], F)
    for q in ms: me.materials.append(bpy.data.materials[q])
    me.polygons.foreach_set('material_index', MI)
    for k in range(len(UV[0]) if UV else 0):
        l = me.uv_layers.new(name='UVMap' if k == 0 else 'UV%d' % k); l.data.foreach_set('uv', [x for u in UV for x in u[k]])
    if CV: ca = me.color_attributes.new('Cor', 'BYTE_COLOR', 'CORNER'); ca.data.foreach_set('color_srgb' if False else 'color', [x for c in CV for x in c])
    me.polygons.foreach_set('use_smooth', [True] * len(F)); me.update()
    if N is not None: me.normals_split_custom_set([tuple(n / max(1e-9, np.linalg.norm(n))) for n in N])
    o = bpy.data.objects.new(nome, me); o.location = tuple(p); novos.append(o); return o

for nome in sorted(destino):
    V, F, UV, N, MI, ms, CV = arrays(nome)
    if nome in dobra:     # a pedaleira da garupa vem recolhida: abre 90 graus para fora, no próprio eixo
        s = 1 if nome.endswith('dir') else -1; h = dobra[nome]; G = np.array(Matrix.Rotation(math.radians(18) * s, 3, 'Z') @ Matrix.Rotation(math.radians(86) * s, 3, 'Y')); V = (V - h) @ G.T + h; N = N @ G.T
    criar(nome, V, F, UV, N, MI, ms, CV)

criar('Escape_duto', *DUTO, [0] * len(DUTO[1]), ['cg_tubo_interno'])

# ------------------------------------------------------------------ peças novas: tela do painel e placa brasileira
from mathutils.geometry import convex_hull_2d
n = Vector((0, -.7517, .6595)).normalized(); n = Vector(R @ np.array(n)); ux = Vector((1, 0, 0)); uy = n.cross(ux).normalized()
if uy.z < 0: uy = -uy
o = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('fonte Carca') and 'Farol' in o.name and o.name in CO][0]; m = o.data; co = CO[o.name]
vid = [x for x in novos if x.name == 'Painel_vidro'][0]; pv = np.array([v.co for v in vid.data.vertices]) + np.array(vid.location)
face = np.array([co[v] for p in m.polygons if m.materials[p.material_index].name in ('vehicle_generic_black_plastic.001', 'vehicle_generic_smallspecmap.001') for v in p.vertices])
alt = float((face @ np.array(n)).max()); cen = (pv.min(0) + pv.max(0)) / 2; cen = cen + np.array(n) * (alt + .0006 - float(cen @ np.array(n)))
q = np.stack([(pv - cen) @ np.array(ux), (pv - cen) @ np.array(uy)], 1); hull = [q[i] for i in convex_hull_2d([Vector(x) for x in q])]
if sum(a[0] * b[1] - a[1] * b[0] for a, b in zip(hull, hull[1:] + hull[:1])) < 0: hull = hull[::-1]
hull = [np.array(h) * .999 for h in hull]; V = [cen + np.array(ux) * h[0] + np.array(uy) * h[1] for h in hull] + [cen]; K = len(hull); F = [(K, i, (i + 1) % K) for i in range(K)]
mm = [(h[0] * 1000, h[1] * 1000) for h in hull] + [(0, 0)]; UV = [[mm[i]] for f in F for i in f]
criar('cg_tela', np.array(V), F, UV, np.array([np.array(n)] * (3 * K)), [0] * K, ['cg_tela'], piv=col)
# SEL e SET: gravados nos botões, como no manual (p. 29)
bot = np.concatenate([CO[o_.name][sorted({v for k in f_ for v in o_.data.polygons[k].vertices})] for o_, f_, g_ in destino['Painel'] if g_('') == 'cg_borracha'])
bq = np.stack([(bot - cen) @ np.array(ux), (bot - cen) @ np.array(uy), (bot - cen) @ np.array(n)], 1); b0, b1 = bq.min(0), bq.max(0); print('REL botões: mm', (b0 * 1000).round(1), (b1 * 1000).round(1))
VT, FT = [], []
for txt, sy in (('SEL', .25), ('SET', -.25)):
    cu = bpy.data.curves.new('t' + txt, 'FONT'); cu.body = txt; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.size = .0042; cu.resolution_u = 3; ob = bpy.data.objects.new('fonte t' + txt, cu); bpy.context.scene.collection.objects.link(ob)
    mt = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get())); cx, cy = (b0[0] + b1[0]) / 2, (b0[1] + b1[1]) / 2 + (b1[1] - b0[1]) * sy; perto = bq[(np.abs(bq[:, 1] - cy) < .006)]; h = perto[:, 2].max() + .00015; k0 = len(VT)
    for v in mt.vertices: VT.append(cen + np.array(ux) * (cx + v.co.x) + np.array(uy) * (cy + v.co.y) + np.array(n) * h)
    for p in mt.polygons:
        f = [k0 + i for i in p.vertices]; w = np.cross(VT[f[1]] - VT[f[0]], VT[f[2]] - VT[f[0]]); FT.append(f if w @ np.array(n) > 0 else f[::-1])
criar('Painel_gravura', np.array(VT), FT, [[(.5, .5)] for f in FT for i in f], np.array([np.array(n)] * sum(len(f) for f in FT)), [0] * len(FT), ['cg_selo_prata'], piv=col)
lcd = face[np.abs(face[:, 0]) < .06]; ql = np.stack([(lcd - cen) @ np.array(ux), (lcd - cen) @ np.array(uy)], 1) * 1000
print('REL tela: normal', uni(n), 'centro', uni(cen), 'contorno mm', [(round(a, 1), round(b, 1)) for a, b in mm[:-1]], '| LCD antigo', ql.min(0).round(1), ql.max(0).round(1))
pl = [x for x in ilhas(bpy.data.objects['fonte misc_c'])[0] if 'vehicle_generic_detail2' in x.mats][0]; print('REL placa antiga', pl.a.round(), pl.b.round())
# placa Mercosul de moto: 200 x 170 mm, chapa de 1 mm, cantos arredondados, sobre o suporte original
mc = bpy.data.objects['fonte misc_c']; cpl = CO['fonte misc_c'][sorted({v for k in pl.f for v in mc.data.polygons[k].vertices})]; u, s_, vt = np.linalg.svd(cpl - cpl.mean(0), full_matrices=False); nn = vt[2]; nn = nn * (-1 if nn[1] > 0 else 1); cima = np.cross(np.array([1, 0, 0]), nn); cima = cima / np.linalg.norm(cima); cima = cima * (1 if cima[2] > 0 else -1)
cp = (cpl.min(0) + cpl.max(0)) / 2; cp[0] = (cpl[:, 0].min() + cpl[:, 0].max()) / 2; cp = cp + nn * (float((cpl @ nn).max()) - float(cp @ nn) + .0012); W, H, r = .100, .085, .010; cont = []
for cx, cy, a0 in ((W - r, H - r, 0), (-W + r, H - r, 90), (-W + r, -H + r, 180), (W - r, -H + r, 270)):
    for k in range(7): t = math.radians(a0 + 15 * k); cont.append((cx + r * math.cos(t), cy + r * math.sin(t)))
dx = np.cross(cima, nn); dx = dx * (1 if True else -1); K = len(cont); V = []; V += [cp + dx * x + cima * y for x, y in cont]; V += [cp - nn * .001 + dx * x + cima * y for x, y in cont]; F = [tuple(range(K)), tuple(range(2 * K - 1, K - 1, -1))] + [(i, i + K, (i + 1) % K + K, (i + 1) % K) for i in range(K)]
fn = np.cross(V[1] - V[0], V[2] - V[0]); virar = float(fn @ nn) < 0
if virar: F = [f[::-1] for f in F]
def uvp(i): x, y = cont[i % K]; return (.5 + x / (2 * W), .5 + y / (2 * H))
# olhando a placa de trás (de frente para ela) o lado direito de quem lê é -x do mundo quando nn aponta para trás
sx = float(np.cross(nn, cima)[0]); dirl = np.cross(cima, nn) if True else dx
UV = [[((uvp(i)[0]), uvp(i)[1]) if j == 0 else (.02, .5)] for j, f in enumerate(F) for i in f]; NN = []
for j, f in enumerate(F):
    k = nn if j == 0 else -nn if j == 1 else None
    for i in f: NN.append(k if k is not None else (dx * cont[i % K][0] / W + cima * cont[i % K][1] / H))
criar('Placa', np.array(V), F, UV, np.array(NN), [0] * len(F), ['cg_placa_br']); print('REL placa: centro', uni(cp), 'normal', uni(nn), 'x da leitura', uni(dx))

# ------------------------------------------------------------------ medidas para as fichas
med = {}
for nome in sorted(destino):
    a, b, _ = caixa(nome); med[nome] = [uni(a), uni(b)]
def pca(nome):
    _, _, c = caixa(nome); m_ = c.mean(0); e = np.linalg.svd(c - m_)[2][0]; return m_, e
for l, s in (('direito', 1), ('esquerdo', -1)):
    m_, e = pca('Punho_' + l); e = e * np.sign(e[0]) * s; _, _, c = caixa('Punho_' + l); t = (c - m_) @ e; rad = np.linalg.norm((c - m_) - np.outer(t, e), axis=1); med['punho_' + l] = {'centro': uni(m_ + e * (t.min() + t.max()) / 2), 'eixo': uni(e), 'comp': round(float(t.max() - t.min()), 4), 'raio': round(float(np.median(rad[(t > t.min() + .02) & (t < t.max() - .02)])), 4)}
for nome in ('Manete_freio', 'Manete_embreagem'):
    _, _, c = caixa(nome); s = 1 if c[:, 0].mean() > 0 else -1; x = np.abs(c[:, 0]); q = np.linspace(x.min(), x.max(), 9); med[nome + '_linha'] = [uni(c[(x > a - .004) & (x < b + .004)].mean(0)) for a, b in zip(q, q[1:])]; med[nome + '_tris'] = sum(tris(o.data, fs) for o, fs, _ in destino[nome])
med['coluna'] = [uni(col), uni(eixo)]; med['eixos'] = [uni(EF), uni(ER), rf, rr]; med['pivo_balanca'] = uni(piv); med['raios_pivo'] = [0, round((piv[2] - ER[2]) / rr, 4), round((piv[1] - ER[1]) / rr, 4)]
json.dump(med, open(OUT + '/medidas.json', 'w'), indent=1)

# ------------------------------------------------------------------ conferência e exportação
tri_out = sum(tris(o.data, fs) for L in destino.values() for o, fs, _ in L); print('REL triângulos: modelo', tri_in, '| no jogo', tri_out, '| fora', {k: v for k, v in fora.items()}, '| diferença', tri_in - tri_out - sum(v[1] for v in fora.values()))
for o in list(bpy.data.objects):
    if o not in novos: bpy.data.objects.remove(o, do_unlink=True)
raiz = bpy.data.objects.new('CG160_Fan_2025', None); bpy.context.scene.collection.objects.link(raiz)
for o in novos: bpy.context.scene.collection.objects.link(o); o.parent = raiz
for o in novos: print('OBJ %-28s v%6d t%6d %s' % (o.name, len(o.data.vertices), sum(len(p.vertices) - 2 for p in o.data.polygons), [x.name for x in o.data.materials]))
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(OUT + '/CG160_KxMotos.blend'), compress=True)
bpy.ops.object.select_all(action='DESELECT')
for o in novos + [raiz]: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.abspath(OUT + '/Honda_CG160_Fan_2025.fbx'), use_selection=True, object_types={'EMPTY', 'MESH'}, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         mesh_smooth_type='OFF', use_mesh_modifiers=False, use_tspace=False, use_custom_props=False, add_leaf_bones=False, bake_anim=False, colors_type='SRGB', path_mode='STRIP')
