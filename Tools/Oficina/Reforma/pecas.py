"""Peças novas da oficina, modeladas sobre os pontos medidos de cada moto (espaço do LeanPivot, metros).
Cada função devolve uma lista de (material, vértices, triângulos, uv|None)."""
import numpy as np
A = np.asarray
def nrm(v): v = A(v, float); return v / max(1e-12, np.linalg.norm(v))
def base(d, cima=(0, 1, 0)):
    """Base ortonormal com z = d."""
    d = nrm(d); u = A(cima, float)
    if abs(d @ u) > .95: u = A((0, 0, 1.))
    x = nrm(np.cross(u, d)); return np.stack([x, np.cross(d, x), d], 1)
def tubo(pts, r, n=20, tampa=True, interno=None):
    pts = A(pts, float); k = len(pts); V = []; T = []; tg = [nrm(pts[min(i + 1, k - 1)] - pts[max(i - 1, 0)]) for i in range(k)]; B = base(tg[0]); x = B[:, 0]
    for i in range(k):
        x = nrm(x - tg[i] * (x @ tg[i])); y = np.cross(tg[i], x); esc = 1.
        if 0 < i < k - 1: esc = 1 / max(.5, nrm(pts[i] - pts[i - 1]) @ tg[i])
        a = np.arange(n) * 2 * np.pi / n; V.append(pts[i] + r * esc ** .5 * (np.cos(a)[:, None] * x + np.sin(a)[:, None] * y))
    V = np.concatenate(V)
    for i in range(k - 1):
        for j in range(n): q = (j + 1) % n; a, b, c, d = i * n + j, i * n + q, (i + 1) * n + q, (i + 1) * n + j; T += [(a, b, c), (a, c, d)]
    if tampa:
        m = len(V); V = np.concatenate([V, pts[:1], pts[-1:]]); T += [(m, (j + 1) % n, j) for j in range(n)] + [(m + 1, (k - 1) * n + j, (k - 1) * n + (j + 1) % n) for j in range(n)]
    return V, A(T)
def curva(pts, passos=7):
    """Suaviza uma poligonal (Catmull-Rom)."""
    p = A(pts, float); p = np.concatenate([[2 * p[0] - p[1]], p, [2 * p[-1] - p[-2]]]); o = []
    for i in range(1, len(p) - 2):
        for t in np.arange(passos) / passos: o.append(.5 * (2 * p[i] + (p[i + 1] - p[i - 1]) * t + (2 * p[i - 1] - 5 * p[i] + 4 * p[i + 1] - p[i + 2]) * t ** 2 + (3 * p[i] - p[i - 1] - 3 * p[i + 1] + p[i + 2]) * t ** 3))
    return A(o + [p[-2]])
def torno(perfil, c, d, n=40, cima=(0, 1, 0)):
    """Superfície de revolução; perfil (raio, altura ao longo de d)."""
    B = base(d, cima); V = []; T = []; a = np.arange(n) * 2 * np.pi / n; k = len(perfil)
    for r, h in perfil: V.append(A(c) + (np.cos(a)[:, None] * B[:, 0] + np.sin(a)[:, None] * B[:, 1]) * max(r, 1e-5) + B[:, 2] * h)
    for i in range(k - 1):
        for j in range(n): q = (j + 1) % n; a0, b, c0, d0 = i * n + j, i * n + q, (i + 1) * n + q, (i + 1) * n + j; T += [(a0, b, c0), (a0, c0, d0)]
    return np.concatenate(V), A(T)
def bloco(c, tam, R=None, ch=.0015):
    """Caixa com chanfro."""
    R = np.eye(3) if R is None else R; h = A(tam, float) / 2; ch = min(ch, h.min() * .6); V = []; 
    for s in np.ndindex(2, 2, 2):
        g = A(s) * 2 - 1
        for e in range(3): q = g * (h - ch); q[e] = g[e] * h[e]; V.append(q)
    V = A(V)
    from scipy.spatial import ConvexHull
    H = ConvexHull(V); T = H.simplices.copy()
    for i, t in enumerate(T):
        if np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]]) @ H.equations[i][:3] < 0: T[i] = t[::-1]
    return V @ R.T + A(c), T
def chapa(poli, e, c, R, furos=()):
    """Chapa de contorno 2D (x,y da base R) com espessura e."""
    p = A(poli, float); n = len(p); ar = sum(p[i][0] * p[(i + 1) % n][1] - p[(i + 1) % n][0] * p[i][1] for i in range(n))
    if ar < 0: p = p[::-1]
    V = np.concatenate([np.c_[p, np.full(n, e / 2)], np.c_[p, np.full(n, -e / 2)]]); T = []; idx = list(range(n))
    def dentro(a, b, c, q): 
        f = lambda u, v, w: (v[0] - u[0]) * (w[1] - u[1]) - (v[1] - u[1]) * (w[0] - u[0]); return f(a, b, q) > 1e-12 and f(b, c, q) > 1e-12 and f(c, a, q) > 1e-12
    while len(idx) > 3:
        for i in range(len(idx)):
            a, b, d = idx[i - 1], idx[i], idx[(i + 1) % len(idx)]; pa, pb, pd = p[a], p[b], p[d]
            if (pb[0] - pa[0]) * (pd[1] - pa[1]) - (pb[1] - pa[1]) * (pd[0] - pa[0]) <= 1e-12 or any(dentro(pa, pb, pd, p[q]) for q in idx if q not in (a, b, d)): continue
            T.append((a, b, d)); idx.pop(i); break
        else: break
    T.append(tuple(idx)); T += [(a + n, c + n, b + n) for a, b, c in list(T)]
    for i in range(n): j = (i + 1) % n; T += [(i, i + n, j + n), (i, j + n, j)]
    return V @ R.T + A(c), A(T)
def parafuso(c, d, r=.0055, h=.005):
    v, t = torno([(0, h), (r * .55, h), (r * .55, h * .45), (r * .62, h * .45), (r * .9, h * .95), (r, h * .7), (r, 0), (r * 1.5, 0), (r * 1.5, -.0015), (0, -.0015)], c, d, 18); return v, t[:, ::-1]
P, M, C, V_, RF, LF, LT, PL = 'kx_ref_preto', 'kx_ref_metal', 'kx_ref_cromo', 'kx_ref_vidro', 'kx_ref_refletor', 'kx_ref_luz_frente', 'kx_ref_luz_tras', 'kx_ref_placa'

def eliminador(anc, bar, meia, placa=True):
    """anc = fixação sob a rabeta, bar = altura das setas (y, z), meia = meia-largura até o toco das setas."""
    o = []; ya, za = anc; yb, zb = bar; a = A((0, ya, za)); b = A((0, yb, zb)); d = nrm(b - a); R = base(d, (0, 1, 0))
    # braço em chapa dobrada: duas abas e uma nervura
    L = np.linalg.norm(b - a); w0, w1 = .030, .022; o.append((P, *chapa([(-w0, 0), (w0, 0), (w1, L), (-w1, L)], .004, a, np.stack([R[:, 0], d, -R[:, 1]], 1))))
    for s in (-1, 1): o.append((P, *chapa([(0, -.002), (L, -.002), (L, -.012), (L * .5, -.020), (0, -.024)], .0035, a + A((s * .026, 0, 0)) + 0 * d, np.stack([d, R[:, 1], A((1., 0, 0))], 1))))
    o.append((P, *bloco(b, (meia * 2 + .008, .016, .018), None, .003)))
    for s in (-1, 1): o.append((M, *parafuso(a + d * L * .18 + R[:, 1] * .002 + A((s * .015, 0, 0)), R[:, 1])))
    # dobradiça e chapa da placa, 25 graus da vertical
    ang = np.radians(25); cima = A((0, np.cos(ang), np.sin(ang))); fora = A((0, np.sin(ang), -np.cos(ang))); Rp = np.stack([A((-1., 0, 0)), cima, fora], 1); c = b - cima * .070 + fora * .012
    o.append((P, *bloco(b - cima * .012 + fora * .006, (.06, .030, .012), Rp, .002))); larg, alt = .170, .130; rr = .012; q = []
    for sx, sy, a0 in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        for t in range(0, 91, 18): q.append((sx * (larg / 2 - rr) + rr * np.cos(np.radians(a0 + t)), sy * (alt / 2 - rr) + rr * np.sin(np.radians(a0 + t))))
    o.append((P, *chapa([(x * 1.03, y * 1.04) for x, y in q], .003, c, Rp)))
    v, t = chapa(q, .0016, c + fora * .0023, Rp); loc = (v - c) @ Rp; o.append((PL, v, t, np.c_[.5 - loc[:, 0] / larg, .5 + loc[:, 1] / alt]))
    for sx in (-1, 1): o.append((M, *parafuso(c + Rp @ A((sx * .055, alt * .36, .0034)), fora, .0045, .003)))
    # luz da placa: pingo de LED na dobradiça
    o.append((P, *bloco(b + fora * .015 - cima * .002, (.040, .010, .014), Rp, .002)))
    return o

def meia_lua(c, eixo, r0, r1, h, meio=78, n=18):
    e = nrm(eixo); x = A((1., 0, 0)); x = nrm(x - e * (x @ e)); f = np.cross(x, e); a = np.radians(np.linspace(-meio, meio, n)); V = []; T = []
    for g in a:
        d = f * np.cos(g) + x * np.sin(g)
        for r, z in ((r0, -h / 2), (r1, -h / 2), (r1, h / 2), (r0, h / 2)): V.append(A(c) + d * r + e * z)
    for i in range(n - 1):
        for j in range(4): k, q = i * 4 + j, i * 4 + (j + 1) % 4; T += [(k, k + 4, q + 4), (k, q + 4, q)]
    m = (n - 1) * 4; T += [(0, 1, 2), (0, 2, 3), (m, m + 2, m + 1), (m, m + 3, m + 2)]; V = A(V); T = A(T); ct = V.mean(0); cen = V[T].mean(1); no = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    # orientação para fora da seção
    sec = A(c) + np.stack([f * np.cos(g) + x * np.sin(g) for g in np.arctan2((cen - A(c)) @ x, (cen - A(c)) @ f)]) * (r0 + r1) / 2; inv = ((cen - sec) * no).sum(1) < 0; T[inv] = T[inv][:, ::-1]; return V, T
def farol(garfo, y0, frente=.118, R0=.080, abre=.030, prof=1., sobe=0.):
    """Farol redondo entre as bengalas. garfo(y) -> (x, z, r)."""
    o = []; x0, z0, r0 = garfo(y0); c = A((0, y0, z0 + frente)); d = nrm((0, -.05, 1)); B = base(d)
    casca = [(0, -.098), (R0 * .30, -.096), (R0 * .58, -.086), (R0 * .80, -.066), (R0 * .93, -.040), (R0, -.012), (R0, .004)]; casca = [(r, h if h > -.013 else -.012 + (h + .012) * prof) for r, h in casca]; v, t = torno(casca, c, d, 48); o.append((P, v, t))
    aro = [(R0 - .001, -.002), (R0 + .005, 0), (R0 + .0065, .006), (R0 + .005, .013), (R0 - .001, .016), (R0 - .006, .014), (R0 - .007, .008)]; v, t = torno(aro, c, d, 48); o.append((C, v, t))
    Rf = R0 - .006; par = [(Rf, .008)] + [(Rf * np.sqrt(1 - u), .008 - .050 * u) for u in (.12, .25, .4, .55, .7, .82)]; v, t = torno(par, c, d, 48); o.append((RF, v, t))
    # projetor central com anel de LED
    v, t = torno([(0, -.0405 * prof), (.036 * R0 / .08, -.0405 * prof), (.034, -.006), (.030, -.003)], c, d, 32); o.append((P, v, t[:, ::-1] if False else t)); v, t = torno([(.030, -.003), (.024, .003), (.014, .0065), (0, .0075)], c, d, 32); o.append((LF, v, t))
    v, t = torno([(Rf * .80, -.010), (Rf * .84, -.0035), (Rf * .90, -.0035), (Rf * .93, -.0075)], c, d, 48); o.append((LF, v, t[:, ::-1])); o[-1] = (LF, v, np.concatenate([t, t[:, ::-1]]))
    v, t = torno([(Rf, .009), (Rf * .85, .0145), (Rf * .6, .0195), (Rf * .3, .0225), (0, .0235)], c, d, 48); o.append((V_, v, t))
    # suporte: abraçadeira em cada bengala e braço até o eixo do farol
    ya = y0 - sobe   # altura dos apoios na bengala, quando a do farol não tem folga
    for s in (-1, 1):
        for dy in (-abre, abre):
            x1, z1, r1 = garfo(ya + dy); tub = nrm(A((0, 1, 0)) + A((0, 0, (garfo(ya + .1)[1] - garfo(ya - .1)[1]) / .2))); k = A((s * x1, ya + dy, z1)); re = r1 + .0035
            # meia-lua só na face da frente da bengala: atrás dela não há folga para o quadro em batente total
            o.append((P, *meia_lua(k, tub, r1 - .0015, re, .020))); fr = np.cross(A((1., 0, 0)), tub); fr = fr / np.linalg.norm(fr)
            o.append((P, *bloco(k + fr * (re + .003), (.022, .018, .008), np.stack([A((1., 0, 0)), np.cross(fr, (1., 0, 0)), fr], 1), .002)))
            for lx in (-1, 1): o.append((M, *parafuso(k + fr * (re + .007) + A((lx * .0065, 0, 0)), fr, .0034, .003)))
        xi = s * (R0 + .010); a1 = A((s * garfo(ya)[0], ya + abre, garfo(ya + abre)[1] + r0 + .008)); a2 = A((s * garfo(ya)[0], ya - abre, garfo(ya - abre)[1] + r0 + .008)); e = c + d * -.018 + A((xi, 0, 0))
        for p_ in (a1, a2): o.append((P, *tubo(curva([p_, (p_ + e) / 2 + A((s * .004, 0, .006)), e], 5), .0062, 14)))
        o.append((P, *torno([(0, -.013), (.013, -.012), (.0145, -.008), (.0145, .006), (.012, .008), (0, .008)], e, (s, 0, 0), 24))); o.append((M, *parafuso(e + A((s * .008, 0, 0)), (s, 0, 0), .007, .005)))
    return o

def suporte_painel(pts, pouso, larg=.05, incl=0.):
    """Haste curva da mesa/coluna até o verso do painel, com chapa de pouso."""
    o = [(P, *tubo(curva(pts, 8), .0075, 16))]; p = A(pouso); R = np.stack([A((1., 0, 0)), A((0, np.cos(incl), np.sin(incl))), A((0, -np.sin(incl), np.cos(incl)))], 1)
    o.append((P, *bloco(p, (larg, .040, .006), R, .0015))); o.append((P, *bloco(A(pts[0], float), (.044, .022, .022), None, .003)))
    for s in (-1, 1): o.append((M, *parafuso(p + R @ A((s * larg * .36, 0, -.003)), -R[:, 2], .0045, .004))); o.append((M, *parafuso(A(pts[0]) + A((s * .014, .011, 0)), (0, 1, 0), .005, .004)))
    return o

def led(y, z, larg=.13, incl=.35):
    """Lanterna de LED estreita encostada no fim do chassi."""
    n = A((0, np.sin(incl) * -1, -np.cos(incl))); R = np.stack([A((1., 0, 0)), np.cross(-n, (1., 0, 0)) * -1, -n], 1); R[:, 1] = np.cross(R[:, 2], R[:, 0]); c = A((0, y, z)); o = [(P, *bloco(c - n * -.000, (larg, .020, .020), R, .003))]
    o.append((LT, *bloco(c + n * .0095, (larg - .012, .011, .005), R, .002)))
    for s in (-1, 1): o.append((P, *bloco(c - n * .014 + A((s * .03, 0, 0)), (.012, .016, .026), R, .002)))
    return o
def subchassi_bmw():
    o = []
    for s in (-1, 1):
        o.append((P, *tubo(curva([(s * .100, .942, -.625), (s * .096, .968, -.68), (s * .084, .998, -.77), (s * .060, 1.026, -.862)], 6), .0105, 16))); o.append((P, *tubo([(s * .100, .942, -.625), (s * .100, .925, -.600)], .0125, 16)))
    for (x, y, z) in ((.083, .999, -.772), (.095, .968, -.682)): o.append((P, *tubo([(-x, y, z), (x, y, z)], .0085, 16)))
    o.append((P, *tubo(curva([(-.060, 1.026, -.862), (-.03, 1.031, -.878), (.03, 1.031, -.878), (.060, 1.026, -.862)], 5), .0105, 16)))
    # bandeja sob o banco do garupa, na inclinação do fundo dele
    i = np.arctan2(.058, .20); fr = np.stack([A((1., 0, 0)), A((0, np.sin(i), -np.cos(i))), A((0, np.cos(i), np.sin(i)))], 1)
    o.append((P, *chapa([(-.086, -.10), (.086, -.10), (.066, .098), (-.066, .098)], .004, (0, 1.0155, -.758), fr)))
    for s in (-1, 1):
        for q in (-.06, .06): o.append((M, *parafuso(A((0, 1.0155, -.758)) + fr @ A((s * .060, q, -.002)), -fr[:, 2], .006, .005)))
    return o + led(1.014, -.892)
def apoio_ducati():
    o = []
    for s in (-1, 1):
        o.append((P, *bloco((s * .055, 1.030, -.60), (.030, .026, .060), None, .004))); o.append((P, *tubo(curva([(s * .055, 1.034, -.60), (s * .058, 1.037, -.68), (s * .045, 1.040, -.76)], 6), .0065, 14)))
    o.append((P, *tubo([(-.047, 1.0395, -.75), (.047, 1.0395, -.75)], .0065, 14))); return o

def fecho(cel, vox, z0, ym, meia=.085, e=.003):
    """Chapa que fecha o vão entre a bandeja e o fundo do banco no plano z0; ym = altura dentro do vão."""
    q = cel[(np.abs((cel[:, 2] + .5) * vox - z0) < .010)]; xs = np.linspace(-meia, meia, 23); lo = []; hi = []; xx = []
    for x in xs:
        c = np.sort((q[np.abs((q[:, 0] + .5) * vox - x) < .006][:, 1] + .5) * vox); a = c[c < ym]; b = c[c > ym]
        if len(a) and len(b) and b[0] - a[-1] > .004 and b[0] - a[-1] < .25: xx.append(x); lo.append(a[-1]); hi.append(b[0])
    if len(xx) < 4: raise ValueError('sem vão em z=%.3f y=%.3f' % (z0, ym))
    v = []; t = []; n = len(xx)
    for z in (z0 + e / 2, z0 - e / 2):
        for x, a, b in zip(xx, lo, hi): v += [(x, a - .002, z), (x, b + .002, z)]
    for i in range(n - 1):
        a, b, c, d = 2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2; t += [(a, d, c), (a, c, b)]; k = 2 * n; t += [(a + k, c + k, d + k), (a + k, b + k, c + k), (b, c, c + k), (b, c + k, b + k), (a, d + k, d), (a, a + k, d + k)]
    k = 2 * n; t += [(0, 1, 1 + k), (0, 1 + k, k), (k - 2, 2 * k - 1, k - 1), (k - 2, 2 * k - 2, 2 * k - 1)]
    return [(P, A(v, float), A(t))]
def escora_twister():
    o = []
    for s in (-1, 1): o.append((P, *tubo(curva([(s * .078, .700, -.500), (s * .080, .735, -.570), (s * .074, .800, -.665), (s * .060, .838, -.735)], 6), .0085, 16)))
    o.append((P, *tubo([(-.060, .838, -.735), (.060, .838, -.735)], .0085, 16))); o.append((P, *tubo([(-.078, .765, -.615), (.078, .765, -.615)], .007, 16))); return o
def almofada_brutale():
    """Assento do garupa sobre a estrutura quando a capa da rabeta sai."""
    B_ = 'kx_ref_assento'; pol = [(-.078, -.105), (.078, -.105), (.062, .085), (.040, .105), (-.040, .105), (-.062, .085)]; i = np.arctan2(.02, .2); fr = np.stack([A((1., 0, 0)), A((0, np.sin(i), -np.cos(i))), A((0, np.cos(i), np.sin(i)))], 1); o = [(P, *chapa(pol, .006, (0, .918, -.690), fr))]
    for j, (e, f) in enumerate(((.012, .98), (.010, .95), (.006, .88))): o.append((B_, *chapa([(x * f, y * f) for x, y in pol], e, A((0, .918, -.690)) + fr[:, 2] * (.009 + [0, .011, .019][j]), fr)))
    return o
