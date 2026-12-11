"""Peças soltas por combinação, sem abrir o jogo: voxels de 6 mm, ilhas que não tocam o corpo."""
import sys, numpy as np, itertools
from scipy import ndimage
from motos import *
VOX = .006
def amostra(v, t, passo=VOX * .8):
    a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]; l = np.maximum.reduce([np.linalg.norm(a - b, axis=1), np.linalg.norm(b - c, axis=1), np.linalg.norm(c - a, axis=1)]); n = np.clip(np.ceil(l / passo).astype(int), 1, 300); out = []
    for k in np.unique(n):
        s = n == k; i, j = np.meshgrid(np.arange(k + 1), np.arange(k + 1), indexing='ij'); ok = i + j <= k; u = (i[ok] / k)[None, :, None]; w = (j[ok] / k)[None, :, None]
        out.append((a[s][:, None] + (b - a)[s][:, None] * u + (c - a)[s][:, None] * w).reshape(-1, 3))
    return np.concatenate(out)
class Cena:
    def __init__(s, m):
        s.m = m; s.cel = {}
        for p in m.ps:
            r = m.rot[p.i]
            for q in np.unique(r): s.cel.setdefault(q, []).append(np.unique(np.floor(amostra(p.v, p.t[r == q]) / VOX).astype(np.int32), axis=0))
        s.cel = {q: np.unique(np.concatenate(c), axis=0) for q, c in s.cel.items()}
    def soltas(s, fora=(), extra=None, mini=6):
        """fora: 'Slot' ou 'Slot:parte'."""
        cs = [(q, c) for q, c in s.cel.items() if not (q in fora or q.split(':')[0] in fora)]
        if extra is not None: cs.append(('EXTRA', np.unique(np.floor(extra / VOX).astype(np.int32), axis=0)))
        t = np.concatenate([c for _, c in cs]); o = t.min(0) - 1; g = np.zeros(t.max(0) - o + 2, bool); x = t - o; g[x[:, 0], x[:, 1], x[:, 2]] = True
        l, n = ndimage.label(g, np.ones((3, 3, 3))); ct = np.bincount(l.ravel()); ct[0] = 0; corpo = ct.argmax(); res = []
        for i in range(1, n + 1):
            if i == corpo or ct[i] < mini: continue
            quem = [(q, int((l[tuple((c - o).T)] == i).sum())) for q, c in cs]; quem = [a for a in quem if a[1]]; pos = [c[l[tuple((c - o).T)] == i] for q, c in cs]; pos = np.concatenate([a for a in pos if len(a)]); res.append((int(ct[i]), quem, (pos.min(0) * VOX).round(2).tolist(), (pos.max(0) * VOX).round(2).tolist()))
        return res
if __name__ == '__main__':
    for k in ([int(x) for x in sys.argv[1].split(',')] if len(sys.argv) > 1 else MOTOS):
        c = Cena(MOTOS[k]()); sl = sorted({q.split(':')[0] for q in c.cel if q} - {'Escape'}); base = c.soltas(); print('== moto', k, sl, 'de fábrica soltas', base); chave = {(tuple(b[2])) for b in base}
        for f in [(x,) for x in sl] + [('Frente', 'Bolha'), ('Frente', 'Painel'), ('Placa', 'SetasTras'), ('Rabeta', 'Placa', 'SetasTras', 'Bagagem'), tuple(sl)]:
            for r in c.soltas(f):
                if tuple(r[2]) not in chave: print('  sem', '+'.join(f), '->', r)
