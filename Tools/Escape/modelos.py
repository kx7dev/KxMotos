"""Escapamentos de cada moto, no espaço do LeanPivot. Trajetos dos originais: linhas de centro medidas nas malhas do jogo.
O que nenhuma fonte confirma está marcado em docs/escape/ESCAPAMENTOS.md."""
import math
from pecas import *

Y4 = (.492, .410, .337, .288, .231, .184, .150, .147, .157, .184, .188)
Z4 = (.230, .305, .300, .262, .206, .165, .110, 0., -.05, -.10, -.137)


def cabeca(p, pts, r, mat, w):
    """Coletor com flange no cabeçote e duas soldas."""
    p.tubo(pts, r, mat, n=26, pontas=(False, False)); p.flange(V(pts[0]), V(pts[1]) - V(pts[0]), r)
    q = quadros(suave(pts, 30))
    for i in w: p.solda(q[i], r)


def luva(p, a, b, r, comp=.034, mat='inox_polido'):
    """Encaixe deslizante: luva maior que o tubo de baixo, com abraçadeira."""
    a, b = V(a), V(b); e = (b - a).normalized(); q = quadros([a - e * .010, a + e * .002, a + e * (comp - .006), a + e * comp])
    p.loft(q, [r, r, r, r - .0028], mat, 'round', 32); q0 = quadros([a - e * .010, a + e * .012]); n = p.seg(32); p.anel(_circ(q[0], r, n), _circ(q[0], r - .0016, n), mat, -e); p.loft(q0, [r - .0016] * 2, 'interior', 'round', 32, inv=True); p.abracadeira(quadros([a + e * .006, a + e * .010])[0], r, .012, orelha=-1.2)


def _circ(q, r, n=32): p, t, dx, dy = q; return [p + dx * math.cos(2 * math.pi * j / n) * r + dy * math.sin(2 * math.pi * j / n) * r for j in range(n)]


def boca(p, pts, r, mat='inox', fundo=.16, solda=True, lod_n=36):
    """Fim do cano: parede de verdade, corte reto escovado, miolo escuro de fuligem e a mancha de calor fica por conta do jogo."""
    q, _ = p.tubo(pts, r, mat, esp=.0015, n=lod_n, pontas=(False, True), dentro=fundo); d = (q[-1][0] - q[-3][0]).normalized()
    if solda: p.solda(q[max(1, int(len(q) * .18))], r(.18) if callable(r) else r)
    p.saidas.append((q[-1][0].copy(), d, (r(1) if callable(r) else r) - .0015)); return q


def liga(p, pts, r, mat, soldas=(), n=32, pontas=(False, False)):
    q, _ = p.tubo(pts, r, mat, n=n, pontas=pontas)
    for i in soldas:
        k = int(i * (len(q) - 1)); t = k / (len(q) - 1); p.solda(q[k], r(t) if callable(r) else r)
    return q


# ---------------------------------------------------------------- Yamaha XJ6F
def coletores_xj(p, mat='inox', ate=11):
    xs = [(-.110, -.112, -.104, -.095, -.085, -.069, -.061, -.057, -.055, -.055, -.055), (-.038, -.037, -.037, -.035, -.035, -.029, -.023, -.020, -.020, -.021, -.022),
          (.030, .032, .031, .031, .030, .022, .019, .017, .018, .018, .019), (.106, .108, .102, .094, .084, .065, .059, .055, .054, .054, .054)]
    for x in xs: cabeca(p, list(zip(x, Y4, Z4))[:ate], .0165, mat, (1, 13))
    for a, b in ((0, 1), (2, 3)): p.tubo([(xs[a][3] + .012, .283, .258), (xs[b][3] - .012, .283, .258)], .008, mat, n=14, pontas=(False, False))


def orig_0(p):
    """4x2x1, silencioso central de três estágios sob o motor, saída curta à direita."""
    coletores_xj(p); n = 40
    eixo = [(-.005, .183, -.118), (-.006, .200, -.128), (-.006, .236, -.150), (-.006, .243, -.200), (-.006, .243, -.300), (-.012, .243, -.340), (-.020, .243, -.372), (-.022, .243, -.388)]
    r = [(.085, .020), (.094, .046), (.099, .084), (.101, .092), (.100, .092), (.092, .087), (.076, .072), (.052, .050)]
    q = [(V(a), V(0, 0, -1), V(1, 0, 0), V(0, 1, 0)) for a in eixo]
    p.loft(q, r, 'preto', 'caixa', n); p.tampa(q[-1], r[-1], 'preto', 'caixa', n, False); p.tampa(q[0], r[0], 'preto', 'caixa', n, True)
    for i in (3, 4): p.solda(q[i], r[i], 'preto', tipo='caixa', n=90)
    sa = [(.050, .281, -.330), (.080, .283, -.372), (.112, .279, -.386), (.150, .268, -.4065)]
    f = lambda t: .0215 + .0035 * math.sin(math.pi * min(1, t * 1.3) / 2)
    q2, _ = p.tubo(sa, f, 'inox', n=32, dentro=.065, pontas=(False, True)); p.abracadeira(q2[int(len(q2) * .45)], .0250, .010); p.solda(q2[2], .0222)
    p.saidas.append((V(sa[-1]), (V(sa[-1]) - V(sa[-2])).normalized(), .0232))
    for x in (-.06, .05): p.suporte((x, .333, -.22), (0, 1, 0), (0, 0, 1), (x, .352, -.18))


def xj_4x1(p):
    """Sistema completo 4x1 com ponteira lateral."""
    for x in ((-.110, -.112, -.104, -.095, -.085, -.069, -.050, -.030), (-.038, -.037, -.037, -.035, -.035, -.029, -.020, -.010), (.030, .032, .031, .031, .030, .024, .022, .022), (.106, .108, .102, .094, .084, .068, .055, .044)):
        cabeca(p, list(zip(x, (.492, .410, .337, .288, .231, .184, .157, .162 if abs(x[0]) < .05 else .144), (.230, .305, .300, .262, .206, .165, .110, .020))), .0178, 'inox', (1, 13))
    q, _ = p.tubo([(.004, .156, .030), (.014, .158, -.015), (.030, .163, -.060)], lambda t: (.046 - .018 * t, .034 - .006 * t), 'inox', n=36, pontas=(False, False)); p.solda(q[0], (.046, .034)); p.solda(q[-1], .028)
    liga(p, [(.030, .163, -.060), (.060, .176, -.120), (.083, .212, -.215), (.104, .244, -.300), (.146, .280, -.378)], .0270, 'inox', (.5,))
    a = V(.146, .280, -.378); e = V(.34, .27, -.90).normalized()
    p.mola(a + V(0, .034, .022), a + e * .045 + V(0, .036, 0)); p.mola(a + V(.034, 0, .018), a + e * .045 + V(.036, 0, 0))
    p.silencioso(a, a + e * .27, 'hex', .049, .046, 'titanio', .0265, 'carbono', entrada=.0285, corpo=(.17, .84)); p.suporte(a + e * .16 + V(-.015, .046, 0), (0, 1, 0), e, (.165, .430, -.440))


def xj_curto(p):
    """Curto sob a pedaleira, em carbono, com redutor de ruído."""
    coletores_xj(p, 'titanio', 7)
    liga(p, [(-.002, .150, .112), (.004, .152, .050), (.020, .157, -.010)], lambda t: (.074 - .046 * t ** .8, .024 + .004 * t), 'titanio', (1.,), n=40)
    liga(p, [(.020, .157, -.010), (.048, .168, -.080), (.080, .184, -.150), (.108, .208, -.215)], .0270, 'titanio', (.5,))
    a = V(.108, .208, -.215); e = V(.20, .10, -.97).normalized(); p.mola(a + V(0, .033, .02), a + e * .045 + V(0, .036, 0))
    p.silencioso(a, a + e * .235, 'tri', .047, .043, 'carbono', .0260, 'titanio', entrada=.0285, corpo=(.20, .86), db=True, prof=.12); p.suporte(a + e * .12 + V(-.02, .045, 0), (0, 1, 0), e, (.098, .352, -.300))


# ---------------------------------------------------------------- BMW S 1000 RR
def coletores_bmw(p, mat='inox'):
    H = [[(-.133, .566, .279), (-.131, .521, .302), (-.120, .440, .310), (-.101, .361, .306), (-.090, .318, .302), (-.082, .262, .282), (-.080, .232, .240), (-.079, .222, .185)],
         [(-.036, .560, .274), (-.042, .516, .296), (-.040, .440, .308), (-.038, .350, .311), (-.042, .295, .314), (-.046, .240, .298), (-.056, .208, .258), (-.070, .202, .190)],
         [(.036, .560, .274), (.030, .516, .296), (.032, .440, .308), (.033, .350, .311), (.033, .295, .314), (.037, .240, .298), (.047, .208, .258), (.061, .202, .190)],
         [(.128, .566, .279), (.122, .521, .302), (.114, .440, .310), (.104, .361, .306), (.086, .318, .302), (.073, .262, .282), (.071, .232, .240), (.070, .222, .185)]]
    for h in H: cabeca(p, h, .0190, mat, (1, 10))
    for s in (-1, 1):
        liga(p, [(.0745 * s - .0045, .212, .196), (.0745 * s - .0045, .211, .130), (.076 * s - .003, .210, .060)], lambda t: (.0205 + .0065 * (1 - t), .030 - .004 * t), mat, (0., 1.))
        liga(p, [(.076 * s - .003, .210, .060), (.079 * s - .001, .206, -.020), (.079 * s, .205, -.105)], .0235, mat, (.5,))
    for a, b in ((0, 1), (2, 3)): p.tubo([(H[a][3][0] + .015, .366, .307), (H[b][3][0] - .015, .366, .309)], .0085, mat, n=14, pontas=(False, False))


BMW_L = [(.092, .252, -.205), (.108, .270, -.262), (.146, .322, -.320), (.176, .385, -.372), (.1845, .438, -.430)]


def orig_5(p):
    """Dois ramos até o silencioso dianteiro (dois catalisadores e válvula), ligação e silencioso traseiro curto à direita."""
    coletores_bmw(p)
    ex = [(-.002, .208, -.092), (-.002, .210, -.104), (0, .212, -.135), (.002, .212, -.240), (.004, .204, -.300), (.006, .192, -.350), (.006, .188, -.372)]
    r = [(.112, .040), (.122, .062), (.126, .072), (.126, .060), (.120, .052), (.104, .042), (.080, .034)]
    q = [(V(a), V(0, 0, -1), V(1, 0, 0), V(0, 1, 0)) for a in ex]
    p.loft(q, r, 'preto', 'caixa', 44); p.tampa(q[0], r[0], 'preto', 'caixa', 44, True); p.tampa(q[-1], r[-1], 'preto', 'caixa', 44, False)
    for i in (2, 3): p.solda(q[i], r[i], 'preto', tipo='caixa', n=90)
    q = quadros([V(.124, .222, -.170), V(.140, .222, -.170)]); p.loft(q, [.020, .020], 'aluminio', 'round', 24); p.tampa(q[-1], .020, 'aluminio', 'round', 24, False); p.parafuso(V(.141, .222, -.170), (1, 0, 0), .005)
    q = liga(p, BMW_L, .0255, 'inox', (.08, .5)); p.abracadeira(q[-3], .0262, .016, orelha=1.2)
    a = V(BMW_L[-1]); b = V(.2185, .605, -.664); e = (b - a).normalized()
    p.silencioso(a, b, 'trap', .050, .057, 'inox', .0290, 'preto', entrada=.0265, corpo=(.19, .84), cone=.26, prof=.18)
    p.suporte(a + e * .20 + V(-.02, .055, .01), (0, 1, 0), e, (.172, .625, -.470)); p.protetor([a + e * .075, a + e * .13, a + e * .20], .059, (-.75, .75), 'preto', .004)


def bmw_sem_caixa(p, mat='titanio'):
    for s, z in ((-1, -.205), (1, -.200)): liga(p, [(.079 * s, .205, -.105), (.061 * s, .204, -.160), (.010 + .020 * s, .2075, z)], .0250, mat, n=30)


def bmw_titanio(p):
    coletores_bmw(p, 'titanio'); bmw_sem_caixa(p)
    liga(p, [(.000, .207, -.185), (.045, .212, -.222), (.085, .238, -.250), (.112, .275, -.275)], lambda t: (.038 - .010 * t, .030 - .002 * t), 'titanio', (1.,), n=36, pontas=(True, False))
    liga(p, [(.112, .275, -.275), (.146, .322, -.320), (.176, .385, -.372), (.1845, .438, -.430)], .0278, 'titanio', (.5,))
    a = V(.1845, .438, -.430); b = V(.214, .628, -.695); e = (b - a).normalized()
    p.mola(a + V(.034, .006, .02), a + e * .045 + V(.036, 0, 0)); p.mola(a + V(-.030, .016, .02), a + e * .045 + V(-.034, .01, 0))
    p.silencioso(a, b, 'hex', .056, .050, 'titanio', .0290, 'carbono', entrada=.0290, corpo=(.15, .86)); p.suporte(a + e * .21 + V(-.02, .048, .01), (0, 1, 0), e, (.172, .625, -.470), 'carbono')


def bmw_curto(p):
    """Curto, saída baixa atrás da pedaleira."""
    coletores_bmw(p, 'titanio'); bmw_sem_caixa(p)
    liga(p, [(.000, .207, -.185), (.045, .212, -.222), (.092, .232, -.252), (.138, .258, -.285)], lambda t: (.038 - .009 * t, .030 - .001 * t), 'titanio', (1.,), n=36, pontas=(True, False))
    a = V(.138, .258, -.285); e = V(.42, .26, -.87).normalized(); p.mola(a + V(.0, .034, .02), a + e * .045 + V(0, .037, 0))
    p.silencioso(a, a + e * .235, 'tri', .050, .045, 'carbono', .0295, 'titanio', entrada=.030, corpo=(.20, .88), prof=.12, db=True); p.suporte(a + e * .10 + V(-.015, .046, 0), (0, 1, 0), e, (.176, .372, -.318), 'carbono')


# ---------------------------------------------------------------- Honda Africa Twin CRF1100L
AF1 = [(.052, .520, .262), (.085, .512, .312), (.128, .462, .338), (.146, .395, .300), (.158, .338, .215), (.160, .308, .130), (.152, .296, .060)]
AF2 = [(.120, .520, .255), (.150, .505, .300), (.172, .455, .312), (.186, .390, .268), (.188, .338, .190), (.180, .312, .120), (.168, .297, .060)]


def coletores_africa(p, mat='inox'):
    for h in (AF1, AF2): cabeca(p, h, .0205, mat, (12, 22))


def orig_7(p):
    """2x1, dois catalisadores junto aos coletores, silencioso com uma entrada e duas saídas."""
    coletores_africa(p)
    liga(p, [(.160, .2965, .068), (.158, .296, .020), (.156, .298, -.020)], lambda t: (.034 - .006 * t, .026 + .002 * t), 'inox', (0.,), n=36)
    liga(p, [(.156, .298, -.020), (.155, .301, -.085), (.155, .303, -.150)], lambda t: .028 + .012 * max(0., math.sin(math.pi * t)) ** .5, 'inox', (0., 1.), n=36)
    q = liga(p, [(.155, .303, -.150), (.156, .304, -.240), (.158, .307, -.320), (.188, .334, -.388), (.222, .378, -.446)], .0262, 'inox'); p.abracadeira(q[-3], .0268, .016, orelha=2.0)
    p.protetor([(.180, .395, .276), (.183, .350, .214), (.176, .318, .140)], .028, (-.8, .95), 'aluminio', .006); p.protetor([(.156, .301, -.180), (.157, .304, -.250), (.160, .310, -.320)], .0262, (-.6, 1.2), 'preto', .006)
    a = V(.222, .378, -.446); b = V(.2145, .7165, -.8165); e = (b - a).normalized()
    p.silencioso(a, b, 'oval', .056, .077, 'inox', .0200, 'preto', entrada=.0272, corpo=(.18, .90), bocas=[(0., .027, .0205), (.002, -.024, .0180)], prof=.20)
    p.protetor([a + e * .12, a + e * .22, a + e * .34], .062, (-.55, .95), 'preto', .005); p.suporte(a + e * .33 + V(-.02, .070, .03), (0, 1, 0), e, (.150, .700, -.590))


def africa_tronco(p, mat, mola=True):
    coletores_africa(p, mat)
    liga(p, [(.160, .2965, .068), (.158, .296, .020), (.156, .299, -.040)], lambda t: (.034 - .006 * t, .026 + .002 * t), mat, (0.,), n=36)
    liga(p, [(.156, .299, -.040), (.156, .304, -.200), (.158, .307, -.320), (.188, .334, -.388), (.222, .378, -.446)], .0275, mat, (0., .5))
    a = V(.222, .378, -.446); e = (V(.2145, .7165, -.8165) - a).normalized(); (p.mola(a + V(.034, .01, .02), a + e * .045 + V(.037, .0, 0)) if mola else None); return a, e


def africa_titanio(p):
    a, e = africa_tronco(p, 'titanio'); p.mola(a + V(-.030, .022, .015), a + e * .045 + V(-.034, .015, 0))
    p.silencioso(a, a + e * .485, 'hex', .055, .063, 'titanio', .0275, 'carbono', entrada=.0290, corpo=(.13, .89)); p.suporte(a + e * .31 + V(-.02, .060, .03), (0, 1, 0), e, (.150, .700, -.590), 'carbono')


def africa_curto(p):
    a, e = africa_tronco(p, 'inox')
    p.silencioso(a, a + e * .33, 'oval', .052, .066, 'inox_polido', .0265, 'preto', entrada=.0290, corpo=(.18, .86), db=True); p.suporte(a + e * .22 + V(-.02, .060, .03), (0, 1, 0), e, (.150, .700, -.590))


# ---------------------------------------------------------------- MV Agusta Brutale 1000 Serie Oro
# Junção real: o original termina em (.114, .458, -.278), raio 29,7 mm, atrás da chapa perfurada do lado direito.
MV_SOBE = [(.1125, .449, -.2755), (.111, .478, -.284), (.104, .525, -.297), (.094, .572, -.314)]
MV_BOCAS = (((.1540, .6800, -.4900), (.128, .352, -.927)), ((.1850, .6085, -.4585), (.105, .360, -.927)))   # alta e baixa do lado direito


def brutale_base(p, mat, lados=(1, -1), raio=.0215):
    """Do 4x1 original até as quatro bocas: sobe atrás da chapa, cruza na frente do pneu e abre duas saídas de cada lado."""
    luva(p, MV_SOBE[0], MV_SOBE[1], .0318); liga(p, MV_SOBE, .0285, mat, (.35,), pontas=(True, False))
    if -1 in lados: liga(p, [(.094, .570, -.313), (.068, .612, -.334), (.020, .640, -.348), (-.050, .645, -.350), (-.094, .642, -.351), (-.112, .640, -.357)], .0245, mat, (.55,), n=30)
    for k in lados:
        for (c, d), m in zip(MV_BOCAS, ((.112, .640, -.385), (.122, .597, -.392))):
            c = V(c[0] * k, c[1], c[2]); d = V(d[0] * k, d[1], d[2]).normalized(); ini = (.096, .580, -.318) if k > 0 else (-.098, .642, -.352)
            liga(p, [ini, (m[0] * k, m[1], m[2]), c - d * .042, c], raio, mat, (.12,), n=28)
        if k > 0: p.solda(quadros([V(.100, .592, -.335), V(.108, .605, -.36)])[0], (.031, .029))
    return [(V(c[0] * k, c[1], c[2]), V(d[0] * k, d[1], d[2]).normalized(), k, i) for k in lados for i, (c, d) in enumerate(MV_BOCAS)]


def mv_titanio(p):
    """Quatro saídas abertas."""
    for c, d, k, i in brutale_base(p, 'titanio'):
        p.silencioso(c - d * .006, c + d * (.168 if i else .165), 'round', .0335, .0335, 'titanio', .0240, 'titanio', entrada=.0230, corpo=(.20, .95), cone=.16, prof=.11, rebites=False, n=36)
    for k in (1, -1): p.suporte((.156 * k, .668, -.540), (k, 0, 0), (0, 0, 1), (.120 * k, .672, -.470), 'carbono')


def mv_carbono(p):
    """Duas saídas sobrepostas do lado direito."""
    for c, d, k, i in brutale_base(p, 'titanio', (1,), .0230):
        p.silencioso(c - d * .006, c + d * .215, 'tri', .038, .036, 'carbono', .0250, 'titanio', entrada=.0245, corpo=(.18, .90), cone=.2, prof=.11, n=36)
    p.suporte((.150, .672, -.540), (1, 0, 0), (0, 0, 1), (.120, .672, -.470), 'carbono')


# ---------------------------------------------------------------- Ducati Streetfighter V4 S
def dutos_8(p):
    """O modelo trazia um disco tampando cada saída original; aqui há tubo, lábio, perfurado e fundo."""
    for pos, d in (((.0990, .1964, -.2768), (.2410, -.4421, -.8640)), ((-.0951, .1957, -.2753), (-.2410, -.5463, -.8022))):
        c, d = V(pos), V(d).normalized(); _, t, dx, dy = quadros([c, c + d])[0]; r = .0172; em = lambda z: (c + d * z, t, dx, dy)
        p.loft([em(-.004), em(.004)], [r + .002] * 2, 'inox', 'round', 36)
        p.loft([em(.004), em(.0035), em(-.001), em(-.026)], [r + .002, r + .0004, r, r], 'interior', 'round', 36, inv=True)
        p.loft([em(-.026), em(-.085)], [r, r], 'perfurado', 'round', 36, inv=True); p.tampa(em(-.085), r, 'fundo', 'round', 36, False); p.saidas.append((c + d * .004, d, r))


# Pontas reais do coletor da V4, medidas na malha: banco dianteiro (-.054, .206, .082) r 31,7 mm, virado para trás, e banco
# traseiro (.084, .383, -.273) r 31 mm, virado para baixo. Todo sistema tem de sair das duas.
def ducati_bancos(p, mat, frente, tras, r=.0268):
    luva(p, (-.0545, .2060, .0860), (-.0520, .2053, .050), .0340); liga(p, [(-.0540, .2058, .0800), (-.0520, .2053, .050)] + frente, r, mat, (.16,), pontas=(True, False))
    luva(p, (.0842, .3880, -.2725), (.0835, .350, -.2760), .0333); liga(p, [(.0842, .3820, -.2730), (.0830, .352, -.2750)] + tras, r, mat, (.16,), pontas=(True, False))


def ducati_alto(p):
    """Saída dupla alta, 4-2-1-2: os dois bancos se juntam embaixo do motor e um tubo sobe entre a balança e o pneu até a rabeta."""
    ducati_bancos(p, 'titanio', [(-.041, .2045, -.010), (-.026, .2040, -.070), (-.005, .2042, -.130), (.018, .2050, -.185), (.030, .2055, -.212)],
                  [(.078, .325, -.270), (.071, .290, -.264), (.063, .255, -.257), (.052, .226, -.252), (.044, .210, -.262)])
    q, _ = p.tubo([(.022, .2050, -.196), (.034, .2058, -.228), (.047, .2072, -.262), (.058, .2100, -.292)], lambda t: (.0440 - .0150 * t, .0320 - .0030 * t), 'titanio', n=40, pontas=(False, False)); p.tampa(q[0], (.0440, .0320), 'titanio', 'round', 40, True); p.solda(q[0], (.0440, .0320)); p.solda(q[-1], .0290)
    liga(p, [(.056, .2094, -.286), (.063, .2110, -.308), (.074, .2200, -.330), (.087, .2390, -.347), (.100, .2660, -.357), (.117, .312, -.365), (.132, .365, -.374), (.138, .428, -.385), (.139, .486, -.410), (.139, .542, -.441), (.132, .596, -.469), (.121, .632, -.480)], .0290, 'titanio', (.18, .55))
    # Y alto: um braço curto do lado direito e outro que cruza por cima do pneu
    liga(p, [(.124, .624, -.478), (.114, .655, -.486), (.098, .695, -.503), (.080, .727, -.519), (.066, .748, -.535)], .0235, 'titanio', (.9,), n=30)
    liga(p, [(.124, .624, -.478), (.096, .652, -.474), (.050, .676, -.468), (-.004, .690, -.470), (-.044, .706, -.484), (-.062, .730, -.510), (-.066, .748, -.535)], .0235, 'titanio', (.9,), n=30); p.solda(quadros([V(.118, .636, -.480), V(.108, .655, -.482)])[0], (.034, .029))
    for s in (-1, 1):
        a = V(.066 * s, .748, -.535); e = V(.05 * s, .36, -.93).normalized(); p.mola(a + V(.03 * s, 0, .02), a + e * .045 + V(.033 * s, 0, 0))
        p.silencioso(a, a + e * .24, 'tri', .042, .040, 'titanio', .0250, 'carbono', entrada=.0245, corpo=(.19, .87), prof=.13, n=40)


def ducati_baixo(p, mat, r=.0268):
    """Os dois bancos por baixo do motor, com tubo de equalização entre eles. Devolve onde começa cada saída."""
    ducati_bancos(p, mat, [(-.058, .2045, -.010), (-.068, .2040, -.080), (-.088, .2040, -.155), (-.108, .2045, -.225), (-.122, .2050, -.285)], [(.0835, .325, -.2755), (.0845, .298, -.2755), (.0865, .2700, -.2765), (.0895, .2460, -.2825), (.0940, .2260, -.2945), (.1000, .2125, -.3115), (.1070, .2065, -.3320), (.1140, .2052, -.3530)], r)
    liga(p, [(-.098, .2042, -.190), (-.050, .2020, -.222), (.010, .2020, -.246), (.050, .2120, -.262), (.088, .2560, -.2800)], .0150, mat, (.04, .96), n=24); p.suporte((.0, .2175, -.240), (0, 1, 0), (1, 0, 0), (.0, .2600, -.232), larg=.010)
    return [(V(-.122, .2055, -.290), V(-.27, .055, -.96).normalized(), -1), (V(.1125, .2053, -.3490), V(.31, .045, -.95).normalized(), 1)]


def ducati_direto(p):
    """Curtos sob o motor, sem a caixa: um banco em cada lado."""
    for a, e, s in ducati_baixo(p, 'titanio'):
        if s > 0: e = V(.40, .045, -.91).normalized()      # abre mais: passa por fora do ombro do pneu
        p.mola(a + V(.030 * s, .012, .018), a + e * .045 + V(.036 * s, .012, 0)); p.silencioso(a, a + e * .195, 'trap', .042, .038, 'titanio', .0272, 'preto', entrada=.0275, corpo=(.2, .88), prof=.12)


# ---------------------------------------------------------------- "só o cano": sem ponteira, do jeito que se faz em cada moto
# Referência visual: vídeos brasileiros de cada modelo (docs/escape/ESCAPAMENTOS.md). Em todos o cano acaba curto, atrás da
# pedaleira do piloto e antes da roda, com corte reto.
def cano_0(p):
    """XJ6F: 4x1 direto. O abafador central sai e os quatro coletores viram um tubo só de 2 pol, curto, do lado direito."""
    for x in ((-.110, -.112, -.104, -.095, -.085, -.069, -.050, -.030), (-.038, -.037, -.037, -.035, -.035, -.029, -.020, -.010), (.030, .032, .031, .031, .030, .024, .022, .022), (.106, .108, .102, .094, .084, .068, .055, .044)):
        cabeca(p, list(zip(x, (.492, .410, .337, .288, .231, .184, .157, .162 if abs(x[0]) < .05 else .144), (.230, .305, .300, .262, .206, .165, .110, .020))), .0178, 'inox', (1, 13))
    q, _ = p.tubo([(.004, .156, .030), (.014, .158, -.015), (.030, .163, -.060)], lambda t: (.046 - .0205 * t, .034 - .0085 * t), 'inox', n=36, pontas=(False, False)); p.solda(q[0], (.046, .034)); p.solda(q[-1], .0254)
    liga(p, [(.030, .163, -.060), (.060, .176, -.120), (.083, .212, -.215), (.104, .238, -.290)], .0254, 'inox', (.5,)); boca(p, [(.104, .238, -.290), (.122, .255, -.330), (.142, .274, -.374), (.163, .294, -.421)], .0254)
    p.suporte((.134, .292, -.352), (0, 1, 0), (.4, .4, -.8), (.098, .352, -.300), larg=.009); p.abracadeira(quadros([V(.134, .266, -.356), V(.140, .272, -.370)])[0], .0254, .016, 'preto', orelha=1.6)


def cano_3(p):
    """CB500X: coletor 2x1 de fábrica e só um toco de tubo no lugar do silencioso, preso na mesma junção."""
    luva(p, (.1055, .2400, -.3010), (.1095, .2445, -.3165), .0262); boca(p, [(.1055, .2400, -.3010), (.1095, .2445, -.3165), (.1200, .2560, -.3550), (.1310, .2685, -.3930), (.1390, .2780, -.4200)], .0240, fundo=.092); p.suporte((.1225, .2855, -.3600), (0, 1, 0), (.3, .3, -.9), (.1455, .3265, -.3060), larg=.009); p.abracadeira(quadros([V(.1200, .2560, -.3550), V(.1240, .2605, -.3690)])[0], .0240, .015, 'preto', orelha=1.6)


def cano_4(p):
    """Twister 300: um cilindro, um cano fino. Sai a ponteira e fica o toco depois da câmara do catalisador."""
    luva(p, (.0648, .2110, -.1430), (.0655, .2180, -.1640), .0222); boca(p, [(.0648, .2110, -.1430), (.0658, .2195, -.1690), (.0700, .2280, -.2000), (.0790, .2370, -.2370), (.0900, .2450, -.2720)], .0205, fundo=.10)


def cano_5(p):
    """S1000RR: coletor de competição sem catalisador nem caixa; termina no encaixe de 60 mm da ponteira."""
    coletores_bmw(p, 'inox'); bmw_sem_caixa(p, 'inox')
    liga(p, [(.000, .207, -.185), (.045, .212, -.222), (.085, .238, -.250), (.112, .275, -.275)], lambda t: (.038 - .010 * t, .030 - .002 * t), 'inox', (1.,), n=36, pontas=(True, False))
    liga(p, [(.112, .275, -.275), (.146, .322, -.320), (.168, .366, -.357)], .0278, 'inox', (.5,)); boca(p, [(.168, .366, -.357), (.176, .390, -.377), (.1845, .432, -.423), (.1890, .462, -.463)], lambda t: .0278 + .0022 * min(1, max(0, (t - .55) / .2)), fundo=.17)
    p.suporte((.160, .374, -.336), (0, 1, 0), (.4, .6, -.7), (.1695, .4215, -.2710), larg=.009); p.abracadeira(quadros([V(.1550, .3365, -.3325), V(.160, .347, -.341)])[0], .0278, .015, 'preto', orelha=1.6)


def cano_6(p):
    """Brutale: as quatro bocas do 4x1x4 sem as capas. Cada tubo sai uns 4 cm da junção."""
    for c, d, k, i in brutale_base(p, 'inox'): luva(p, c - d * .020, c, .0238, .026); boca(p, [c - d * .012, c + d * .010, c + d * .042], .0215, fundo=.09, solda=False, lod_n=30)


def cano_7(p):
    """Africa Twin: coletor 2x1 sem catalisador, cortado na junção do silencioso, por dentro da mala lateral."""
    a, e = africa_tronco(p, 'inox', False); boca(p, [a - e * .004, a + e * .030, a + e * .078], .0262, fundo=.17); p.suporte((.2420, .4020, -.4560), (.6, .6, .4), e, (.2715, .4700, -.4455), larg=.010); p.abracadeira(quadros([a + e * .022, a + e * .032])[0], .0262, .016, 'preto', orelha=.7)


def cano_8(p):
    """Streetfighter V4: sem a caixa, cada banco tem o seu cano sob o motor, com o tubo de equalização entre os dois."""
    for a, e, s in ducati_baixo(p, 'inox'): L = .085 if s < 0 else .062; boca(p, [a - e * .004, a + e * L * .4, a + e * L], .0268, fundo=.16)


# id: (tipo da moto, variante, função)
# ---------------------------------------------------------------- Honda CG 160 Fan 2025
# Linha de centro do coletor medida no modelo (Tools/CG160/coletor.py), da porta do cabeçote ao silencioso. Os três esportivos seguem o tipo
# construtivo de produtos que o fabricante declara para a CG 160 EX 2025-2026 (docs/cg160/CG160.md); desenho autoral, sem marca.
CG_COLETOR = [(.0490, .5335, .1470), (.0503, .5303, .1640), (.0533, .5245, .1850), (.0596, .5126, .2053), (.0693, .4910, .2258), (.0798, .4637, .2363), (.0897, .4345, .2374), (.0974, .4067, .2285), (.1031, .3810, .2142),
              (.1079, .3554, .1993), (.1141, .3175, .1756), (.1204, .2798, .1512), (.1245, .2556, .1326), (.1293, .2390, .1083), (.1335, .2300, .0798), (.1365, .2275, .0349)]


def coletor_cg(p, fim, r=.0159, mat='inox'):
    """Tubo de 1 1/4" da porta do cabeçote até onde o sistema pedir; duas emendas soldadas."""
    pts = CG_COLETOR + fim; p.tubo(pts, r, mat, n=30, pontas=(False, False)); e = (V(pts[1]) - V(pts[0])).normalized(); p.flange(V(pts[0]), e, r, 'aluminio', lado=(1, .25, 0))
    q = quadros(suave(pts, 60)); p.solda(q[1], r + .0006); p.solda(q[22], r); return V(pts[-1]), (V(pts[-1]) - V(pts[-2])).normalized()


def cano_9(p):
    """CG 160 só o cano: coletor inteiro em um tubo fino, sem silencioso, com corte reto atrás da pedaleira do piloto e antes da roda."""
    a, e = coletor_cg(p, [(.1385, .2285, -.0200), (.1403, .2300, -.0800), (.1412, .2312, -.1150)])
    q = boca(p, [a - e * .004, (.1422, .2325, -.1500), (.1440, .2350, -.2100), (.1475, .2400, -.2700), (.1530, .2490, -.3200)], .0159, fundo=.22, solda=True)
    c = q[int(len(q) * .55)]; p.abracadeira(c, .0159, .014, 'preto', orelha=1.9); p.suporte(c[0] + V(-.004, .020, 0), (0, 1, 0), c[1], (.1290, .2960, -.2080), larg=.009)


def cg160_estralador(p):
    """Tubo reto longo cromado, com protetor vazado e ponta de aro; miolo perfurado até o fundo."""
    a, e = coletor_cg(p, [(.1385, .2285, -.0200), (.1403, .2300, -.0800), (.1425, .2325, -.1500), (.1445, .2350, -.2200), (.1480, .2420, -.2750)], mat='inox_polido')
    b = V(.1495, .2460, -.2900); d = V(.0300, .2050, -.5250).normalized(); L = .575; luva(p, b - d * .022, b, .0182, .036); fim = b + d * L
    p.silencioso(b, fim, 'round', .0410, .0410, 'inox_polido', .0190, 'inox_polido', entrada=.0182, corpo=(.17, .955), cone=.20, prof=.30, rebites=False, n=56)
    p.protetor([b + d * .13, b + d * .24, b + d * .36, b + d * .46], .0410, (-.55, 1.15), 'inox_polido', .005); p.suporte(b + d * .222 + V(-.016, .038, 0), (0, 1, 0), d, (.1310, .4120, -.4960), 'inox')


def cg160_mini(p):
    """Cone curto cromado, protetor com corte a 45 graus e ponta preta."""
    a, e = coletor_cg(p, [(.1385, .2285, -.0200), (.1403, .2300, -.0800), (.1425, .2325, -.1500), (.1445, .2350, -.2200), (.1480, .2420, -.2750)], mat='inox_polido')
    b = V(.1495, .2460, -.2900); d = V(.0360, .1900, -.5200).normalized(); L = .375; luva(p, b - d * .022, b, .0182, .034); fim = b + d * L
    p.silencioso(b, fim, 'round', .0470, .0470, 'inox_polido', .0205, 'preto', entrada=.0182, corpo=(.66, .90), cone=.24, prof=.22, rebites=False, n=56)
    p.protetor([b + d * .235, b + d * .265, b + d * .30, b + d * .33], .0470, (-.7, 1.2), 'inox_polido', .004)
    p.suporte(b + d * .222 + V(-.018, .040, 0), (0, 1, 0), d, (.1310, .4120, -.4960), 'inox')


def cg160_curto(p):
    """Curto por baixo: silencioso gordo preto logo depois da pedaleira, boca antes da roda traseira."""
    a, e = coletor_cg(p, [(.1385, .2280, -.0200), (.1410, .2270, -.0800), (.1450, .2255, -.1450), (.1500, .2245, -.1950)], mat='preto')
    b = V(.1525, .2240, -.2150); d = V(.0330, .0420, -.2500).normalized(); L = .250; luva(p, b - d * .018, b, .0182, .030, 'preto'); fim = b + d * L
    p.silencioso(b, fim, 'round', .0430, .0410, 'preto', .0215, 'inox_polido', entrada=.0182, corpo=(.28, .90), cone=.22, prof=.17, rebites=False, n=56)
    p.suporte(b + d * .095 + V(-.014, .036, 0), (0, 1, 0), d, (.1290, .3180, -.2900))


LISTA = {'orig_0': (0, 'original', orig_0), 'xj_4x1': (0, 'xj_4x1', xj_4x1), 'xj_curto': (0, 'xj_curto', xj_curto),
         'orig_5': (5, 'original', orig_5), 'bmw_titanio': (5, 'bmw_titanio', bmw_titanio), 'bmw_curto': (5, 'bmw_curto', bmw_curto),
         'orig_7': (7, 'original', orig_7), 'africa_titanio': (7, 'africa_titanio', africa_titanio), 'africa_curto': (7, 'africa_curto', africa_curto),
         'mv_titanio': (6, 'mv_titanio', mv_titanio), 'mv_carbono': (6, 'mv_carbono', mv_carbono),
         'dutos_8': (8, 'original', dutos_8), 'ducati_alto': (8, 'ducati_alto', ducati_alto), 'ducati_direto': (8, 'ducati_direto', ducati_direto),
         'cano_0': (0, 'nenhuma', cano_0), 'cano_3': (3, 'nenhuma', cano_3), 'cano_4': (4, 'nenhuma', cano_4), 'cano_5': (5, 'nenhuma', cano_5), 'cano_6': (6, 'nenhuma', cano_6), 'cano_7': (7, 'nenhuma', cano_7), 'cano_8': (8, 'nenhuma', cano_8),
         'cano_9': (9, 'nenhuma', cano_9), 'cg160_estralador': (9, 'cg160_estralador', cg160_estralador), 'cg160_mini': (9, 'cg160_mini', cg160_mini), 'cg160_curto': (9, 'cg160_curto', cg160_curto)}
