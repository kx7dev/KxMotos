"""Separação das peças por moto. Cada regra manda ilhas de malha para um slot (e uma parte dele).
Caixas no espaço do LeanPivot (m): x0,y0,z0,x1,y1,z1; a ilha entra se o centro dela estiver na caixa."""
import re, numpy as np
from geo import *
# 'Fixo' = peça própria que nunca sai (slot -2 no jogo): pedaleiras articuladas
SLOTS = ['Escape', 'Bolha', 'Frente', 'Rabeta', 'Placa', 'Retrovisores', 'Paralama', 'Painel', 'SetasFrente', 'SetasTras', 'Bagagem', 'Carenagem']
TUDO = (-2, -2, -2, 2, 3, 2)

class Moto:
    def __init__(s, k, zerar=()):
        s.k = k; s.ps, s.pts = ler(k); s.il = {}; s.rot = {}
        for p in s.ps:
            s.il[p.i] = None; s.rot[p.i] = np.full(len(p.t), '' if not p.dono or p.dono in zerar else p.dono + ':', dtype=object)
    def ilhas(s, p):
        if s.il[p.i] is None:
            l = ilhas(p); n = l.max() + 1; lo = np.full((n, 3), 1e9, np.float32); hi = -lo; q = p.v[p.t]
            np.minimum.at(lo, l, q.min(1)); np.maximum.at(hi, l, q.max(1)); s.il[p.i] = (l, lo, hi)
        return s.il[p.i]
    def por(s, slot, parte='', nome='', cx=TUDO, ids=None, maxd=9, fora=None, dono=None, lados=False, mat=None, so=None):
        """slot '' devolve a peça para a estrutura fixa. lados=True separa em esq/dir pelo centro."""
        n = 0; a, b = np.array(cx[:3]), np.array(cx[3:])
        for p in s.ps:
            if nome and not re.search(nome, p.nome, re.I): continue
            if fora and re.search(fora, p.nome, re.I): continue
            if dono is not None and p.dono != dono: continue
            if so is not None and p.i not in so: continue
            if p.dono in ('Escape',) and slot != 'Escape': continue
            l, lo, hi = s.ilhas(p); c = (lo + hi) / 2; ok = ((c >= a) & (c <= b)).all(1) & ((hi - lo).max(1) <= maxd)
            if ids is not None: m = np.zeros(len(lo), bool); m[[i for i in ids if i < len(lo)]] = True; ok &= m
            if mat: ok &= np.array([any(re.search(mat, p.mats[x], re.I) for x in np.unique(p.sub[l == i])) if ok[i] else False for i in range(len(lo))])
            for lado in ((-1, 1) if lados else (0,)):
                sel = ok if lado == 0 else ok & (np.sign(c[:, 0]) == lado)
                pt = parte if lado == 0 else ('esq' if lado < 0 else 'dir')
                t = sel[l]; n += t.sum(); s.rot[p.i][t] = f'{slot}:{pt}' if slot else ''
        if n == 0: print(f'  AVISO moto {s.k}: regra vazia {slot}:{parte} {nome} {cx}')
        return s

def xj6():
    m = Moto(0); F = 'Guidao/Frente$'; P = 'Chassis/ParaBarro$'
    m.por('Frente', 'mascara', F).por('Frente', 'farol', F, ids=[3, 4, 5]).por('Painel', '', F, ids=[6]).por('SetasFrente', nome=F, ids=[0, 8], lados=True)
    m.por('Placa', 'suporte', P).por('SetasTras', nome=P, ids=[0, 5], lados=True)
    m.por('Rabeta', '', 'Mesh/Chassis$', ids=[21, 73, 55, 57]).por('Rabeta', 'alcas', 'AlcaTraseira').por('Carenagem', '', 'AsasLaterais')
    m.por('Fixo', 'banco', 'Mesh/Chassis$', ids=[36]).por('Fixo', 'quadro', 'Mesh/Chassis$', ids=[6, 67]).por('Fixo', 'aro', 'RodaTraseira$', ids=[2]).por('Fixo', 'aro', 'RodaDianteira$', ids=[2])   # regiões de pintura: o modelo tem uma textura só
    return m

def cb500():
    m = Moto(3, ('Frente', 'Rabeta', 'Placa'))
    m.por('Frente', '', r'Headlight_|vidro_farol|Icosphere_138|Object_247|Object_243$|CowlingDecals4_84|CowlingDecals4_1_85|Object_255')
    m.por('Frente', '', r'Object_237/Original_Frente').por('Carenagem', '', r'Object_237/Original_Frente', ids=[0, 18, 5, 11, 20, 21]).por('Carenagem', '', r'Object_241|CowlingDecals4_1_85')
    m.por('Painel', '', r'Dash001_48|Dash007_46|Object_255').por('SetasFrente', nome=r'piscas_dianteiros_36|BlinkersFront_(\d_)*3\d', lados=True)
    m.por('SetasTras', nome=r'BlinkersFront001|piscas_traseiros_105', lados=True)
    m.por('Placa', 'suporte', r'STD_CB500X_LPH|STD_CB500X_LP_78').por('Placa', 'placa', r'logo002007_110|Placa-Mercosul|STD_CB500X_LP_78')
    m.por('Rabeta', '', r'Object_130$', ids=[1, 27, 16]).por('Rabeta', '', r'Stoplight|vidro_lanterna').por('Rabeta', 'alcas', r'GrabBars|RearCarrierCover')
    m.por('Bagagem', 'bolsa', r'SeatBag').por('Retrovisores', nome=r'Handlebar_2_50|Handlebar_4_52', lados=True).por('Retrovisores', 'dir', r'Object_98$', cx=(.2, 1.175, .1, .6, 1.4, .4)).por('Frente', '', r'Object_98$', cx=(-.2, .8, .45, .2, 1.2, .75))
    m.por('Carenagem', '', r'Object_237/Original_Frente', cx=(-.3, .58, .25, .3, .7, .4), maxd=.1).por('Rabeta', '', r'Object_130$', cx=(-.2, .7, -.6, .2, .77, -.53), maxd=.06)
    m.por('Frente', '', r'tomada_12v|Object_(98|237|239)$|quadro', cx=(-.18, 1.0, .28, .18, 1.06, .45), maxd=.06, fora='bengala|Handlebar_[2-9]').por('Frente', '', 'tomada_12v').por('Paralama', '', 'Garfo_inferior_Object_16')
    return m

def twister():
    m = Moto(4, ('Frente', 'Rabeta', 'Placa'))
    # frente: tudo o que o antigo perfil chamava de frente e vira com o guidão, mais o interior do farol
    m.por('Frente', '', r'/Original_Frente', cx=(-.2, .6, .4, .2, 1.0, .8)).por('Frente', '', r'painel003_231|Plane046_256|gta535_1_225|Object_(81|83)/')
    m.por('', '', r'Object_334/Original_Frente').por('Frente', '', r'Object_437$', cx=(-.2, .6, .5, .2, .94, .8), maxd=.5)
    m.por('Frente', 'farol', r'painel003_231|Plane046_256|gta535_1_225')
    m.por('Carenagem', nome=r'Object_48[46]/Original_Frente|gta001_[12]_|gta526_')
    m.por('SetasFrente', nome=r'gta535_[2345]_', lados=True)
    m.por('Painel', '', r'cb2_gta011').por('Painel', '', r'Object_437$', cx=(-.12, .93, .39, .12, 1.05, .5))
    m.por('Placa', 'suporte', r'gta537_2|Object_391/|gta537_\d*_23\d|gta537_232').por('Placa', 'placa', r'Placa-Mercosul|logo002001')
    m.por('SetasTras', nome=r'gta537_[134]_').por('SetasTras', nome=r'gta537_[134]_', lados=True).por('SetasTras', nome=r'gta537_2_', cx=(-.2, .7, -1, -.07, .78, -.85), lados=True, maxd=.12).por('SetasTras', nome=r'gta537_2_', cx=(.07, .7, -1, .2, .78, -.85), lados=True, maxd=.12)
    m.por('Rabeta', '', r'Object_477/Original_Rabeta|Object_48[89]/Original_Rabeta|gta325_124|gta326_125|gta321_121|gta322_122|Plane067_258|gta361_186|gta362_187|gta546|gta364_191|gta218_20').por('Rabeta', 'alcas', r'gta214_15')
    m.por('Rabeta', '', cx=(-.14, .78, -.9, .14, .92, -.715), fora='Original_Retro|Object_363|Traseira_299', maxd=.35)
    m.por('Escape', '', r'Object_317$', cx=(.14, .22, -.26, .16, .255, -.22), maxd=.05)   # parafuso do silencioso
    m.por('Retrovisores', nome=r'/Original_Retrovisores', lados=True)
    return m

def bmw():
    m = Moto(5); C = 'Mesh/Chassi$'
    m.por('Frente', '', C, ids=[3, 46, 30, 40, 45, 35, 22, 47, 18, 15, 39]).por('Frente', '', C, cx=(-.4, .6, .55, .4, 1.15, 1)).por('Painel', '', C, ids=[36]).por('Carenagem', '', C, cx=(-.25, .69, .8, .25, .75, .9), maxd=.12).por('Carenagem', '', 'Carenagem lateral').por('Carenagem', 'asas', 'Asinhas')
    m.por('Placa', 'suporte', 'Chassi/parabarro$').por('Placa', 'placa', 'Chassi/parabarro$', ids=[1]).por('SetasTras', nome='Chassi/parabarro$', ids=[0, 10], lados=True)
    m.por('Rabeta', '', C, ids=[20]).por('Retrovisores', nome='Retrovisores.001', lados=True)
    return m

def brutale():
    m = Moto(6, ('Frente', 'Rabeta'))
    m.por('Frente', '', cx=(-.2, .74, .44, .2, 1.0, .75), maxd=.42, fora=r'Object_(100|118|120|144|146|148|150|152|154|156|158|160|162|164|166|168|76|78|14|28|16|40|42|46|8|10|12)$|Retrov|Object_76/|Object_78/').por('Frente', '', r'Object_(106|108|112|114|116|122|126|128|130)$')
    m.por('SetasFrente', nome=r'Object_(174|176)/|Object_242$|Object_244$', cx=(-.4, .68, .3, .4, .76, .5), lados=True).por('SetasFrente', nome=r'Object_38$', ids=[0, 4, 1, 5], lados=True)
    m.por('Painel', '', r'Object_(8|10|12|42|80|208)$')
    m.por('Rabeta', '', r'Object_(54|56|234|236)/|Object_242/Original_Rabeta|Object_34$|Object_44$').por('Rabeta', '', r'Object_244$', ids=[1]).por('Rabeta', '', r'Object_46$', ids=[5, 2, 13, 3, 7]).por('Rabeta', '', r'Object_20$', ids=[1])
    m.por('Retrovisores', nome=r'/Original_Retrovisores', lados=True)
    return m

def africa():
    m = Moto(7); F = 'Mesh/frente$'
    m.por('', '', 'Dirt_Guard/paralamas$').por('Paralama', '', 'Dirt_Guard/paralamas$', cx=(-.2, .39, .68, .2, .44, .81), maxd=.12)
    m.por('Frente', '', F).por('Painel', '', F, ids=[5, 6, 3]).por('Frente', '', 'VIDRO FAROL').por('SetasFrente', nome='Plano.003', lados=True).por('Carenagem', 'protetor', 'ferro f')
    m.por('Placa', 'suporte', 'Mesh/ParaBarro$').por('SetasTras', nome='Mesh/ParaBarro$', ids=[0, 5, 2, 4], lados=True)
    m.por('Rabeta', '', 'Mesh/Chassis$', ids=[12, 20, 25, 7, 33]).por('Rabeta', 'alcas', 'Mesh/al.a$')
    m.por('Bagagem', 'topo', 'Mesh/bau$').por('Bagagem', nome='Mesh/baus$', lados=True).por('Bagagem', 'suportes', 'suportes dos baus|ferro t$')
    m.por('Retrovisores', nome='Handle/retro$', lados=True)
    return m

def ducati():
    m = Moto(8, ('Frente', 'Rabeta'))
    m.por('Frente', '', r'Object_(72|84|90|92|94|96|98|64)(/|$)', cx=(-.2, .68, .5, .2, 1.05, .8)).por('', '', r'Object_64$')
    m.por('Painel', '', r'Object_(72|86|88|92|70)(/|$)', cx=(-.12, .885, .48, .12, 1.05, .70), maxd=.2).por('Painel', '', cx=(-.09, .9, .53, .09, 1.03, .62), maxd=.17, fora='Retrov|Frente')
    m.por('SetasFrente', nome=r'Object_(70|72)$', cx=(-.3, .88, .44, -.16, .94, .53), lados=True).por('SetasFrente', nome=r'Object_(70|72)$', cx=(.16, .88, .44, .3, .94, .53), lados=True)
    m.por('Carenagem', 'asas', r'Object_32$|Object_22/Original_Frente')
    m.por('Rabeta', '', r'Object_(16|34|36|38|130|132)/').por('Rabeta', '', r'Object_22$', ids=[3]).por('Rabeta', '', r'Object_20$', ids=[3] + list(range(4, 9)) + list(range(12, 17)))
    for c in ((.14, .28, -.042), (.0945, .343, -.336), (-.105, .238, -.0105)): m.por('Escape', '', r'Object_108$', cx=(c[0] - .012, c[1] - .012, c[2] - .012, c[0] + .012, c[1] + .012, c[2] + .012), maxd=.04)
    m.por('Retrovisores', nome=r'/Original_Retrovisores', lados=True).por('Retrovisores', nome=r'Object_114$', lados=True)
    return m

def com_pedaleira(f):
    def g():
        m = f(); p = m.pts['peg']
        for lado, nome in ((-1, 'pedaleira_esq'), (1, 'pedaleira_dir')):
            a, b = sorted((lado * (.19 if m.k == 4 else .215), lado * .40)); m.por('Fixo', nome, cx=(a, p[1] - .06, p[2] - .055, b, p[1] + .045, p[2] + .055), maxd=.19, fora='Pedal|Brake|Shift|Escape')
        return m
    return g
MOTOS = {0: xj6, 3: cb500, 4: twister, 5: bmw, 6: brutale, 7: africa, 8: ducati}
MOTOS = {k: com_pedaleira(f) for k, f in MOTOS.items()}
