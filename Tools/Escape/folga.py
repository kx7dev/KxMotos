"""Folga de um tubo na moto real do jogo (levantamento .bin): distância até a peça mais próxima e caminho livre entre dois pontos.
Uso: python folga.py <levantamento> <moto> ver  x,y,z x,y,z ...            (folga do eixo em cada ponto, mm)
     python folga.py <levantamento> <moto> rota raio x,y,z x,y,z [x,y,z ..]  (A* passando pelos pontos)"""
import sys, struct, heapq, numpy as np
from scipy.spatial import cKDTree
sys.stdout.reconfigure(encoding='utf-8')
FORA = {0: ('/escape', 'duto interno'), 3: ('original_escape', 'muffler', 'duto interno', 'silenciador', 'exhaust'), 4: ('394_16', 'cylinder002_207', 'plane069', 'duto interno', 'object_400/', 'object_434/'), 5: ('/escape', 'duto interno'), 6: ('original_escape', 'duto interno', 'object_200/'), 7: ('/escape', 'duto interno'), 8: ('original_escape', 'duto interno', 'object_104/')}
PES = {0: ((.284, .341, -.275), (.296, .482, -.606)), 5: ((.251, .450, -.246), (.216, .699, -.370)), 7: ((.293, .366, -.180), (.346, .520, -.437)), 6: ((.2876, .4007, -.3093), (.235, .600, -.525)), 8: ((.2883, .3920, -.2664), (.235, .610, -.485)), 3: ((.29, .35, -.20), (.30, .51, -.56)), 4: ((.27, .29, -.175), (.28, .43, -.50))}


def ler(p):
    b = open(p, 'rb').read(); o = 0
    while o < len(b):
        n = s = 0
        while True:
            c = b[o]; o += 1; n |= (c & 127) << s; s += 7
            if c < 128: break
        nome = b[o:o + n].decode('utf8', 'replace'); o += n; k, = struct.unpack_from('<i', b, o); o += 4; v = np.frombuffer(b, '<f4', k * 3, o).reshape(-1, 3).astype(float); o += 12 * k
        k, = struct.unpack_from('<i', b, o); o += 4; f = np.frombuffer(b, '<i4', k, o).reshape(-1, 3); o += 4 * k; yield nome, v, f


def amostrar(v, f, passo=.006):
    a, b, c = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]; L = np.maximum(np.linalg.norm(b - a, axis=1), np.maximum(np.linalg.norm(c - a, axis=1), np.linalg.norm(c - b, axis=1))); r = [v]
    for n in range(1, 41):
        m = np.ceil(L / passo).clip(1, 40) == n
        if n == 1 or not m.any(): continue
        u = np.linspace(0, 1, n + 1); uu, vv = np.meshgrid(u, u); k = uu + vv <= 1.0001; uu, vv = uu[k], vv[k]
        r.append((a[m][:, None] * (1 - uu - vv)[None, :, None] + b[m][:, None] * uu[None, :, None] + c[m][:, None] * vv[None, :, None]).reshape(-1, 3))
    return np.vstack(r)


class Moto:
    def __init__(s, lev, k, fora=(), pes=True):
        P = []; N = []; s.nomes = []
        for n, v, f in ler(f'{lev}/m{k}.bin'):
            l = n.lower()
            if any(x in l for x in FORA[k] + tuple(fora)) or 'kxoled' in l: continue
            q = amostrar(v, f); q = q[(abs(q[:, 0]) < .40) & (q[:, 1] < .95) & (q[:, 2] > -1.1) & (q[:, 2] < .5)]
            if not len(q): continue
            roda = any(x in l for x in ('wheel', 'eixo_wheel', 'pneu', 'tyre', 'tire', 'roda')); bal = any(x in l for x in ('balan', 'swing'))
            for sobe in ((0, .05, .10) if roda else (0,)): P.append(q + (0, sobe, 0)); N.append(np.full(len(q), len(s.nomes)))
            s.nomes.append(('RODA ' if roda else 'BAL ' if bal else '') + '/'.join(n.split('/')[1:3])[:60] + '|' + (n.split('|') + [''] * 3)[2][:18])
        if pes:
            for nm, (x, y, z) in zip(('PÉ PILOTO', 'PÉ GARUPA'), PES[k]):
                t = np.linspace(0, 1, 60)[:, None]; e = np.hstack([np.full((60, 1), x - .015), y + .045 + .035 * t, z + .10 - .27 * t]); d = np.random.default_rng(1).normal(size=(60, 40, 3)); d /= np.linalg.norm(d, axis=2, keepdims=True); P.append((e[:, None] + d * .045).reshape(-1, 3)); N.append(np.full(2400, len(s.nomes))); s.nomes.append(nm)
        s.P = np.vstack(P); s.N = np.concatenate(N); s.T = cKDTree(s.P)
    def ver(s, p): d, i = s.T.query(p); return d, [s.nomes[s.N[j]] for j in np.atleast_1d(i)]
    def rota(s, r, pts, passo=.008, min_=.004, caixa=((-.27, .10, -.75), (.27, .95, .45)), livre=.035):
        lo, hi = map(np.array, caixa); n = np.round((hi - lo) / passo).astype(int) + 1; g = np.stack(np.meshgrid(*[lo[i] + passo * np.arange(n[i]) for i in range(3)], indexing='ij'), -1).reshape(-1, 3); D = s.T.query(g, workers=-1)[0].reshape(n); pen = np.where(D < r + min_, 60. + 4000 * (r + min_ - D), 3.0 * np.clip((r + .020 - D) / .016, 0, 1)) + 1
        idx = lambda p: tuple(np.clip(np.round((np.array(p) - lo) / passo).astype(int), 0, n - 1)); viz = [(a, b, c) for a in (-1, 0, 1) for b in (-1, 0, 1) for c in (-1, 0, 1) if a or b or c]; tot = [np.array(pts[0], float)]
        for A, B in zip(pts, pts[1:]):
            a, b = idx(A), idx(B); dist = {a: 0.}; pai = {}; q = [(0., a)]; fim = None
            while q:
                f, u = heapq.heappop(q)
                if u == b: break
                du = dist[u]
                for w in viz:
                    v = (u[0] + w[0], u[1] + w[1], u[2] + w[2])
                    if min(v) < 0 or v[0] >= n[0] or v[1] >= n[1] or v[2] >= n[2]: continue
                    L = (w[0] ** 2 + w[1] ** 2 + w[2] ** 2) ** .5; perto = min(np.linalg.norm(np.subtract(v, a)), np.linalg.norm(np.subtract(v, b))) * passo < livre; c = du + L * (1 if perto else pen[v])
                    if c < dist.get(v, 1e9): dist[v] = c; pai[v] = u; heapq.heappush(q, (c + np.linalg.norm(np.subtract(v, b)), v))
            u = b; cam = [u]
            while u != a: u = pai[u]; cam.append(u)
            tot += [lo + passo * np.array(x) for x in cam[::-1][1:]]
        P = np.array(tot)
        for _ in range(60): Q = P.copy(); Q[1:-1] = .5 * P[1:-1] + .25 * (P[:-2] + P[2:]); d0 = s.T.query(P)[0]; d1 = s.T.query(Q)[0]; ok = (d1 >= r + min_) | (d1 >= d0); ok[0] = ok[-1] = False; P[ok] = Q[ok]
        return P


if __name__ == '__main__':
    m = Moto(sys.argv[1], int(sys.argv[2])); lp = lambda l: [tuple(float(y) for y in x.split(',')) for x in l]
    if sys.argv[3] == 'ver':
        for p in lp(sys.argv[4:]): d, n = m.ver(p); print(p, f'{d * 1000:.0f} mm', n[0])
    else:
        r = float(sys.argv[4]); P = m.rota(r, lp(sys.argv[5:])); d, n = m.ver(P); print(f'menor folga da parede {1000 * (d.min() - r):.0f} mm em {P[d.argmin()].round(3)} com {n[d.argmin()]}')
        for i in range(0, len(P), max(1, len(P) // 14)): print('(%.3f, %.3f, %.3f)' % tuple(P[i]), f'{1000 * (d[i] - r):.0f} mm', n[i])
        print('(%.3f, %.3f, %.3f)' % tuple(P[-1]))
