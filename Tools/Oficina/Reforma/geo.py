"""Lê a geometria exportada pela bancada (KxTesteReforma -kxModo exportar) e separa em ilhas."""
import struct, numpy as np, urllib.parse, sys, os
QA = os.environ.get('KXQA', r'C:/Users/kx/AppData/Local/Temp/KxMotos-Oficina-QA')

class R:
    def __init__(s, b): s.b = b; s.i = 0
    def u(s, f): v = struct.unpack_from('<' + f, s.b, s.i)[0]; s.i += struct.calcsize(f); return v
    def st(s):
        n = sh = 0
        while True:
            c = s.b[s.i]; s.i += 1; n |= (c & 127) << sh; sh += 7
            if c < 128: break
        v = s.b[s.i:s.i + n].decode('utf8'); s.i += n; return v
    def arr(s, t, n): a = np.frombuffer(s.b, t, n, s.i).copy(); s.i += a.nbytes; return a

class Peca: pass

def ler(k, nome=''):
    r = R(open(f'{QA}/Logs/Reforma/geo_{k}{nome}.bin', 'rb').read()); ps = []
    for idx in range(r.u('i')):
        p = Peca(); p.i = idx; p.caminho = r.st(); p.dono = r.st(); p.dir = r.u('?'); p.skin = r.u('?')
        p.v = r.arr('<f4', 3 * r.u('i')).reshape(-1, 3); p.uv = r.arr('<f4', 2 * len(p.v)).reshape(-1, 2) if r.u('?') else None
        p.mats = []; tr = []; sb = []
        for s in range(r.u('i')):
            p.mats.append(r.st()); t = r.arr('<i4', r.u('i')).reshape(-1, 3); tr.append(t); sb.append(np.full(len(t), s))
        p.t = np.concatenate(tr); p.sub = np.concatenate(sb)
        p.nome = '/'.join(urllib.parse.unquote(x.rsplit('[', 1)[0]) for x in p.caminho.split('/')); 
        if len(p.t): ps.append(p)
    pts = {}
    for _ in range(r.u('i')): n = r.st(); pts[n] = r.arr('<f4', 3)
    return ps, pts

def ilhas(p, solda=1e-4):
    """Rótulo de ilha por triângulo (vértices soldados por posição)."""
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    q = np.round(p.v / solda).astype(np.int64); _, inv = np.unique(q, axis=0, return_inverse=True); inv = inv.ravel()
    t = inv[p.t]; n = inv.max() + 1 if len(inv) else 0
    g = coo_matrix((np.ones(len(t) * 2), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (n, n))
    _, c = connected_components(g, False); _, l = np.unique(c[t[:, 0]], return_inverse=True); return l.ravel()

def caixa(p, sel): q = p.v[np.unique(p.t[sel])]; return q.min(0), q.max(0)

if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf8'); k = int(sys.argv[1]); filtro = sys.argv[2] if len(sys.argv) > 2 else ''
    ps, pts = ler(k)
    if not filtro: print({a: b.round(3).tolist() for a, b in pts.items()})
    for p in ps:
        if filtro and filtro.lower() not in p.nome.lower(): continue
        l = ilhas(p); a, b = p.v.min(0), p.v.max(0); n = p.nome.split('/')
        print(p.i, p.dono or '-', 'DIR' if p.dir else '', 'SK' if p.skin else '', '/'.join(n[-3:])[-70:], a.round(2), b.round(2), 'tri', len(p.t), 'ilhas', l.max() + 1, '|'.join(p.mats)[:90])
        if filtro:
            ord_ = sorted(range(l.max() + 1), key=lambda i: -(l == i).sum())
            for i in ord_[:int(sys.argv[3]) if len(sys.argv) > 3 else 60]:
                s = l == i; a, b = caixa(p, s); print('    ilha', i, 'tri', s.sum(), a.round(3), b.round(3), {p.mats[x] for x in np.unique(p.sub[s])})
