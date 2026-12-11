"""Peças paramétricas de escapamento (Blender 5.x). Espaço do LeanPivot da moto: x direita, y cima, z frente, metros.
Toda superfície tem espessura: o lado de dentro existe e tem normal para dentro. Nada de logotipo de fabricante."""
import math
from mathutils import Vector, Quaternion

MATS = ['inox', 'inox_polido', 'titanio', 'carbono', 'preto', 'interior', 'perfurado', 'solda', 'parafuso', 'borracha', 'aluminio', 'fundo']

def V(*a): return Vector(a[0] if len(a) == 1 else a)

def suave(pts, n):
    """Catmull-Rom centrípeta reamostrada por comprimento: curva de tubo dobrado, sem quina."""
    pts = [V(p) for p in pts]
    if len(pts) == 2: return [pts[0].lerp(pts[1], i / (n - 1)) for i in range(n)]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]; dens = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1:i + 3]; t = [0]
        for a, b in ((p0, p1), (p1, p2), (p2, p3)): t.append(t[-1] + max(1e-5, (b - a).length) ** .5)
        for k in range(24):
            u = t[1] + (t[2] - t[1]) * k / 24
            a1 = p0.lerp(p1, (u - t[0]) / (t[1] - t[0])); a2 = p1.lerp(p2, (u - t[1]) / (t[2] - t[1])); a3 = p2.lerp(p3, (u - t[2]) / (t[3] - t[2]))
            b1 = a1.lerp(a2, (u - t[0]) / (t[2] - t[0])); b2 = a2.lerp(a3, (u - t[1]) / (t[3] - t[1])); dens.append(b1.lerp(b2, (u - t[1]) / (t[2] - t[1])))
    dens.append(pts[-1]); ac = [0]
    for a, b in zip(dens, dens[1:]): ac.append(ac[-1] + (b - a).length)
    r = []; j = 0
    for i in range(n):
        d = ac[-1] * i / (n - 1)
        while j < len(ac) - 2 and ac[j + 1] < d: j += 1
        r.append(dens[j].lerp(dens[j + 1], (d - ac[j]) / max(1e-9, ac[j + 1] - ac[j])))
    return r

def quadros(pts, cima=None):
    """Transporte paralelo: seção não torce ao longo do tubo."""
    tg = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
    u = V(cima or (0, 1, 0)); u = (u - tg[0] * u.dot(tg[0])); u = u.normalized() if u.length > 1e-3 else tg[0].orthogonal().normalized(); r = []
    for i, t in enumerate(tg):
        if i: u = tg[i - 1].rotation_difference(t) @ u
        u = (u - t * u.dot(t)).normalized(); r.append((pts[i], t, u.cross(t).normalized() * -1, u))   # ponto, eixo, direita, cima
    return r

def secao(tipo, a, rx, ry):
    c, s = math.cos(a), math.sin(a)
    if tipo == 'oval': return c * rx, s * ry
    if tipo == 'caixa': k = (abs(c) ** 4 + abs(s) ** 4) ** -.25; return c * rx * k, s * ry * k
    if tipo == 'hex':
        h = (a + math.pi / 6) % (math.pi / 3) - math.pi / 6; k = .62 * math.cos(math.pi / 6) / math.cos(h) * 1.09 + .38; return c * rx * k, s * ry * k
    if tipo == 'tri': k = 1 + .13 * math.cos(3 * (a - math.pi / 2)); return c * rx * k, s * ry * k
    if tipo == 'trap':   # mais largo embaixo, cantos macios
        k = (abs(c) ** 3.2 + abs(s) ** 3.2) ** (-1 / 3.2); return c * rx * k * (1 - .16 * s * k), s * ry * k
    return c * rx, s * ry

class Peca:
    def __init__(s, nome, lod=0): s.nome = nome; s.lod = lod; s.v = []; s.f = []; s.uv = []; s.m = []; s.saidas = []; s.trajeto = []
    def _orienta(s, ini, ref):
        """Vira o trecho inteiro se a maioria das faces olha para o lado errado: peça vazada por normal invertida não passa."""
        soma = 0.
        for f in s.f[ini:]:
            c = sum((s.v[i] for i in f), Vector()) / len(f); n = Vector()
            for k in range(1, len(f) - 1): n += (s.v[f[k]] - s.v[f[0]]).cross(s.v[f[k + 1]] - s.v[f[0]])
            soma += n.dot(ref(c))
        if soma < 0: s.f[ini:] = [f[::-1] for f in s.f[ini:]]; s.uv[ini:] = [u[::-1] for u in s.uv[ini:]]
    def seg(s, n): return max(8, int(n * (1, .55, .3)[s.lod]))
    def _grade(s, aneis, mat, fechado=True, inv=False, uvs=None, ref=None):
        f0 = len(s.f); b = len(s.v); n = len(aneis[0])
        for r in aneis: s.v += r
        for i in range(len(aneis) - 1):
            for j in range(n if fechado else n - 1):
                k = (j + 1) % n; q = (b + i * n + j, b + i * n + k, b + (i + 1) * n + k, b + (i + 1) * n + j)
                u = ((i, j / n), (i, (j + 1) / n), (i + 1, (j + 1) / n), (i + 1, j / n)); U = [(uvs[x[0]] if uvs else x[0] * .1, x[1]) for x in u]
                s.f.append(q); s.uv.append(U); s.m.append(mat)
        if ref is None:
            cs = [sum(x, Vector()) / len(x) for x in aneis]; sg = -1 if inv else 1
            def ref(c): m = min(cs, key=lambda a: (a - c).length_squared); return (c - m) * sg
        s._orienta(f0, ref)
    def loft(s, q, raios, mat, tipo='round', n=32, inv=False, giro=0.):
        """q = quadros; raios = [(rx, ry)]; inv = superfície vista por dentro."""
        n = s.seg(n); an = []; uv = []; ac = 0
        for i, (p, t, dx, dy) in enumerate(q):
            if i: ac += (p - q[i - 1][0]).length
            uv.append(ac * 10); rx, ry = raios[i] if isinstance(raios[i], tuple) else (raios[i],) * 2; r = []
            for j in range(n): x, y = secao(tipo, 2 * math.pi * j / n + giro, rx, ry); r.append(p + dx * x + dy * y)
            an.append(r)
        cs = [x[0] for x in q]; sg = -1 if inv else 1
        def ref(c): m = min(cs, key=lambda a: (a - c).length_squared); return (c - m).normalized() * sg
        s._grade(an, mat, True, inv, uv, ref); return an
    def anel(s, a, b, mat, d): d = V(d); s._grade([a, b], mat, True, ref=lambda c: d)
    def tubo(s, pts, r, mat, esp=.0012, n=24, passos=None, dentro=.0, mat_in='interior', pontas=(True, True), tipo='round'):
        """Tubo com parede. dentro = profundidade modelada do lado interno em cada ponta aberta."""
        comp = sum((V(b) - V(a)).length for a, b in zip(pts, pts[1:])); k = passos or max(2, int(comp / .011 * (1, .5, .28)[s.lod]))
        c = suave(pts, max(3, k)); q = quadros(c); rr = [r if not callable(r) else r(i / (len(c) - 1)) for i in range(len(c))]
        ext = s.loft(q, [(x, x) if not isinstance(x, tuple) else x for x in rr], mat, tipo, n)
        for lado, ab in ((0, pontas[0]), (-1, pontas[1])):
            if not ab: continue
            x = rr[lado]; x = x if isinstance(x, tuple) else (x, x); ri = (x[0] - esp, x[1] - esp)
            seq = q if lado == 0 else q[::-1]; prof = [seq[0]]; ac = 0
            for a, b in zip(seq, seq[1:]):
                ac += (b[0] - a[0]).length; prof.append(b)
                if ac >= dentro: break
            p0, t, dx, dy = seq[0]; borda = [p0 + dx * secao(tipo, 2 * math.pi * j / len(ext[0]), *ri)[0] + dy * secao(tipo, 2 * math.pi * j / len(ext[0]), *ri)[1] for j in range(len(ext[0]))]
            s.anel(ext[lado], borda, mat, -t if lado == 0 else t)
            s.loft(prof, [ri] * len(prof), mat_in, tipo, n, inv=True); s.tampa(prof[-1], ri, 'fundo', tipo, n, lado == 0)
        return q, rr
    def tampa(s, q, r, mat, tipo='round', n=24, frente=True):
        f0 = len(s.f); n = s.seg(n); p, t, dx, dy = q; b = len(s.v); r = r if isinstance(r, tuple) else (r, r); s.v.append(p)
        for j in range(n): x, y = secao(tipo, 2 * math.pi * j / n, *r); s.v.append(p + dx * x + dy * y)
        for j in range(n):
            s.f.append((b, b + 1 + j, b + 1 + (j + 1) % n)); s.uv.append([(0, 0), (.1, 0), (.1, .1)]); s.m.append(mat)
        d = -t if frente else t; s._orienta(f0, lambda c: d)
    def solda(s, q, r, mat='solda', larg=.0026, tipo='round', n=64):
        """Cordão TIG: escamas regulares em volta da junção."""
        if s.lod: return
        p, t, dx, dy = q; r = r if isinstance(r, tuple) else (r, r); an = []
        for k, (dz, h) in enumerate(((-1, 0), (-.55, .75), (0, 1), (.55, .75), (1, 0))):
            an.append([p + t * (dz * larg) + dx * secao(tipo, a, r[0] + h * .0013 * (1 + .30 * math.cos(a * n / 3 + dz * 1.2)), 0)[0] + dy * secao(tipo, a, 0, r[1] + h * .0013 * (1 + .30 * math.cos(a * n / 3 + dz * 1.2)))[1] for a in [2 * math.pi * j / n for j in range(n)]])
        s._grade(an, mat)
    def abracadeira(s, q, r, larg=.014, mat='inox_polido', tipo='round', orelha=0.):
        if s.lod == 2: return
        p, t, dx, dy = q; r = r if isinstance(r, tuple) else (r, r); prof = [(-larg / 2, 0.), (-larg / 2, .0016), (-larg / 2 + .0015, .0024), (larg / 2 - .0015, .0024), (larg / 2, .0016), (larg / 2, 0.)]
        n = s.seg(36); s._grade([[p + t * z + dx * secao(tipo, 2 * math.pi * j / n, r[0] + h, r[1] + h)[0] + dy * secao(tipo, 2 * math.pi * j / n, r[0] + h, r[1] + h)[1] for j in range(n)] for z, h in prof], mat)
        if s.lod == 0:
            d = (dx * math.cos(orelha) + dy * math.sin(orelha)); e = d.cross(t).normalized(); c = p + d * (max(r) + .007)
            for sg in (-1, 1): s.bloco(c + e * .0045 * sg, d, t, e, (.0065, larg * .45, .0011), mat)
            s.parafuso(c + e * .010, e, .0032, .020)
    def bloco(s, c, ax, ay, az, m, mat):
        b = len(s.v)
        for i in range(8): s.v.append(c + ax * m[0] * (1 if i & 1 else -1) + ay * m[1] * (1 if i & 2 else -1) + az * m[2] * (1 if i & 4 else -1))
        for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            s.f.append(tuple(b + i for i in f)); s.uv.append([(0, 0), (.1, 0), (.1, .1), (0, .1)]); s.m.append(mat); cf = sum((s.v[i] for i in s.f[-1]), Vector()) / 4; s._orienta(len(s.f) - 1, lambda _c, d=cf - c: d)
    def parafuso(s, p, eixo, r=.004, comp=.012, mat='parafuso'):
        if s.lod == 2: return
        eixo = V(eixo).normalized(); u = eixo.orthogonal().normalized(); q0 = quadros([p - eixo * comp, p], u); s.loft([q0[0], q0[1]], [r * .55] * 2, mat, 'round', 12)
        h = quadros([p, p + eixo * r * .9], u); n = 6; a = [[c + dx * math.cos(k * math.pi / 3) * r + dy * math.sin(k * math.pi / 3) * r for k in range(6)] for c, t, dx, dy in h]
        s._grade(a, mat); b = len(s.v); s.v += a[1]; s.f.append(tuple(range(b, b + 6))); s.uv.append([(0, 0)] * 6); s.m.append(mat); s._orienta(len(s.f) - 1, lambda c: eixo)
    def mola(s, a, b, r=.0042, fio=.0009, voltas=11, mat='inox_polido'):
        if s.lod: return
        a, b = V(a), V(b); e = (b - a); L = e.length; e.normalize(); u = e.orthogonal().normalized(); w = e.cross(u); pts = [a, a + e * L * .14]
        N = voltas * 9
        for i in range(N + 1): t = i / N; g = t * voltas * 2 * math.pi; pts.append(a + e * L * (.18 + .64 * t) + (u * math.cos(g) + w * math.sin(g)) * r)
        pts += [b - e * L * .14, b]; s.loft(quadros(pts), [fio] * len(pts), mat, 'round', 8)
        for p in (a, b): s.bloco(p, e, u, w, (.004, .0012, .0035), mat)
    def flange(s, p, eixo, r, mat='inox', lado=(1, 0, 0)):
        """Flange do cabeçote com dois prisioneiros."""
        eixo = V(eixo).normalized(); lx = V(lado); lx = (lx - eixo * lx.dot(eixo)).normalized(); ly = eixo.cross(lx); n = s.seg(28); an = []
        for z, k in ((0, 1.), (0.006, 1.)):
            an.append([p + eixo * z + lx * (math.cos(a) * r * (1.28 + .50 * abs(math.cos(a)) ** 3)) + ly * (math.sin(a) * r * 1.22) for a in [2 * math.pi * j / n for j in range(n)]])
        s._grade(an, mat)
        for i, f in ((0, True), (1, False)):
            b = len(s.v); s.v += an[i]; s.f.append(tuple(range(b, b + n))); s.uv.append([(0, 0)] * n); s.m.append(mat); s._orienta(len(s.f) - 1, lambda c, d=(-eixo if f else eixo): d)
        for sg in (-1, 1): s.parafuso(p + lx * r * 1.50 * sg - eixo * .001, -eixo, .0042, .006)
    def suporte(s, c, d, t, alvo, mat='preto', larg=.011):
        """Alça do silencioso: chapa dobrada até o ponto do chassi, com bucha de borracha e parafuso."""
        c, alvo, d, t = V(c), V(alvo), V(d).normalized(), V(t).normalized(); m = (c + alvo) / 2 + d * .006; pts = suave([c, m, alvo], 6)
        e = (alvo - c).normalized(); w = e.cross(d).normalized()
        n2 = w.cross(e).normalized(); an = []
        for p in pts: an.append([p + w * larg + n2 * .0015, p - w * larg + n2 * .0015, p - w * larg - n2 * .0015, p + w * larg - n2 * .0015])
        s._grade(an, mat, True)
        if s.lod < 2:
            q = quadros([alvo - n2 * .005, alvo + n2 * .005], w); s.loft(q, [.0085] * 2, 'borracha', 'round', 16); s.tampa(q[1], .0085, 'borracha', 'round', 16, False); s.tampa(q[0], .0085, 'borracha', 'round', 16, True); s.parafuso(alvo + n2 * .0055, n2, .0055, .012)
    def silencioso(s, a, b, tipo, rx, ry, mat, boca, mat_ponta='preto', cima=(0, 1, 0), corpo=(.14, .86), bocas=None, corte=0., db=False, entrada=.022, prof=.16, rebites=True, n=48, anel_mat='inox_polido', cone=.30):
        """Silencioso completo: cone de entrada, corpo, cintas com rebite, ponta, lábio virado e miolo perfurado com fundo.
        bocas = [(dx, dy, raio)] no plano da saída; padrão = uma central."""
        a, b = V(a), V(b); L = (b - a).length; e = (b - a) / L; q = quadros([a, b], cima)[0]; dx, dy = q[2], q[3]; pl = lambda z, ox=0, oy=0: (a + e * z + dx * ox + dy * oy, e, dx, dy)
        z0, z1 = L * corpo[0], L * corpo[1]
        s.loft([pl(0), pl(z0 * .25), pl(z0 * .6), pl(z0 * .9), pl(z0)], [(entrada, entrada), (entrada * 1.05, entrada * 1.05), (rx * .62 + entrada * .3, ry * .62 + entrada * .3), (rx * .93, ry * .93), (rx * .965, ry * .965)], mat if mat != 'carbono' else 'titanio', tipo, n)
        s.solda(pl(.001), entrada, tipo='round')
        m = 7 if s.lod == 0 else 3; s.loft([pl(z0 + (z1 - z0) * i / (m - 1)) for i in range(m)], [(rx, ry)] * m, mat, tipo, n)
        for z in (z0, z1):
            w = .011; s.loft([pl(z - w), pl(z - w), pl(z + w), pl(z + w)], [(rx * .86, ry * .86), (rx + .0016, ry + .0016), (rx + .0016, ry + .0016), (rx * .86, ry * .86)], anel_mat, tipo, n)   # as abas entram até dentro da ponta e do cone: sem fresta
            if rebites and s.lod == 0:
                for k in range(10):
                    an = 2 * math.pi * (k + .5) / 10; x, y = secao(tipo, an, rx + .0016, ry + .0016); d = (dx * x + dy * y).normalized(); s.esfera(a + e * z + dx * x + dy * y, d, .0030, 'aluminio')
        bocas = bocas or [(0., 0., boca)]; tz = lambda x: corte * x
        # ponta: do corpo até a face, com as bocas furadas de verdade (a face é costurada em volta de cada tubo)
        zf = L - .006; face = (rx * (1 - cone), ry * (1 - cone)) if len(bocas) == 1 else (rx * .90, ry * .90)
        nn = s.seg(n); an = s.loft([pl(z1), pl(z1 + (L - z1) * .45), pl(zf - .004)], [(rx * .985, ry * .985), (rx * (1 - cone * .35), ry * (1 - cone * .35)), face], mat_ponta, tipo, n)
        if len(bocas) == 1:
            r = bocas[0][2] + .0022; ox, oy = bocas[0][:2]; lab = [a + e * zf + dx * (ox + math.cos(2 * math.pi * j / nn) * r) + dy * (oy + math.sin(2 * math.pi * j / nn) * r) for j in range(nn)]; s.anel(an[-1], lab, mat_ponta, e)
        else:
            # face rebaixada com fundo; os tubos atravessam
            rec = .012; inn = [(face[0] - .004, face[1] - .004)] * 2; s.loft([pl(zf - .004), pl(zf - .003)], [face, inn[0]], mat_ponta, tipo, n); s.loft([pl(zf - .003), pl(zf - rec)], inn, mat_ponta, tipo, n, inv=True); s.tampa(pl(zf - rec), inn[0], 'preto', tipo, n, False)
        for ox, oy, r in bocas:
            t0, t1 = zf - (.016 if len(bocas) > 1 else .001), L + .004
            s.loft([pl(t0, ox, oy), pl(t1 - .003, ox, oy), pl(t1 - .0008, ox, oy), pl(t1, ox, oy)], [r + .0022, r + .0022, r + .0030, r + .0020], anel_mat, 'round', 36)
            s.loft([pl(t1, ox, oy), pl(t1 - .001, ox, oy), pl(t1 - .006, ox, oy), pl(L - .030, ox, oy)], [r + .0020, r + .0004, r, r], 'interior', 'round', 36, inv=True)
            pr = min(prof, L * .72); rr = r * .985; k = 5 if s.lod == 0 else 2
            s.loft([pl(L - .030 - (pr - .03) * i / (k - 1), ox, oy) for i in range(k)], [rr] * k, 'perfurado', 'round', 36, inv=True)
            s.loft([pl(L - pr, ox, oy), pl(L - pr - .012, ox, oy)], [rr, rr * .55], 'interior', 'round', 36, inv=True); s.tampa(pl(L - pr - .012, ox, oy), rr * .55, 'fundo', 'round', 36, False)
            if db:   # redutor de ruído removível: tubo menor, aba e parafuso
                rd = r * .58; cir = lambda R, z: [a + e * z + dx * (ox + math.cos(2 * math.pi * j / nn) * R) + dy * (oy + math.sin(2 * math.pi * j / nn) * R) for j in range(nn)]; s.anel(cir(r * .99, L - .004), cir(rd, L - .0035), 'inox_polido', e); s.loft([pl(L - .0035, ox, oy), pl(L - .075, ox, oy)], [rd, rd], 'interior', 'round', 36, inv=True); s.tampa(pl(L - .075, ox, oy), rd, 'fundo', 'round', 36, False); s.parafuso(a + e * (L - .012) + dy * (oy + r + .003), dy, .0026, .006)
            s.saidas.append((a + e * t1 + dx * ox + dy * oy, e.copy(), r if not db else r * .58))
        return q
    def esfera(s, p, d, r, mat):
        d = V(d).normalized(); u = d.orthogonal().normalized(); q = quadros([p, p + d * .01], u)[0]; _, t, x, y = q
        s._grade([[p + x * math.cos(a) * r + y * math.sin(a) * r for a in [k * math.pi / 4 for k in range(8)]], [p + t * r * .45 + (x * math.cos(a) + y * math.sin(a)) * r * .7 for a in [k * math.pi / 4 for k in range(8)]], [p + t * r * .6 + (x * math.cos(a) + y * math.sin(a)) * r * .1 for a in [k * math.pi / 4 for k in range(8)]]], mat, ref=lambda c: c - p + d * .0001)
    def protetor(s, pts, r, ab=(-.9, .9), mat='preto', folga=.006, esp=.0012, furos=True):
        """Proteção térmica: chapa curva afastada do tubo, com parafusos."""
        c = suave(pts, 16 if s.lod == 0 else 8); q = quadros(c); n = 10 if s.lod == 0 else 5; N = len(q)
        for h, inv in ((r + folga + esp, False), (r + folga, True)):
            an = []
            for i, (p, t, dx, dy) in enumerate(q):
                k = math.sin(math.pi * min(1, (i + .6) / 3 if i < N / 2 else (N - i - .4) / 3) / 2); m0 = (ab[0] + ab[1]) / 2; w = (ab[1] - ab[0]) / 2 * k; an.append([p + (dx * math.cos(m0 + w * (2 * j / (n - 1) - 1)) + dy * math.sin(m0 + w * (2 * j / (n - 1) - 1))) * h for j in range(n)])
            sg = -1 if inv else 1; s._grade(an, mat, False, ref=lambda c: (c - min(q, key=lambda a: (a[0] - c).length_squared)[0]) * sg)
        for i in (2, N - 3): p, t, dx, dy = q[i]; m0 = (ab[0] + ab[1]) / 2; d = dx * math.cos(m0) + dy * math.sin(m0); s.parafuso(p + d * (r + folga + esp), d, .0038, .008)
