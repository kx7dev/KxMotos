"""Folga das peças novas: farol e suporte do painel de batente a batente; eliminador, subchassi e lanterna contra o pneu com a
suspensão no fim do curso (100 mm) e contra o que fica montado."""
import sys; sys.stdout.reconfigure(encoding='utf8')
from motos import *; from opcoes import *; from flutua import amostra
from scipy.spatial import cKDTree
BAT = {0: 30, 3: 34, 4: 34, 5: 28, 6: 32, 7: 38, 8: 30}
def gira(v, o, e, g):
    e = e / np.linalg.norm(e); a = np.radians(g); p = v - o; return o + p * np.cos(a) + np.cross(e, p) * np.sin(a) + np.outer(p @ e, e) * (1 - np.cos(a))
for k in MOTOS:
    m = MOTOS[k](); fix = []; din = []; pneu = []
    for p in m.ps:
        r = m.rot[p.i]; n = p.nome.lower(); s = (r == '') | np.array([x.startswith('Fixo') for x in r]); t = p.t[s]
        if not len(t): continue
        a = amostra(p.v, t, .006); c = (p.v.min(0) + p.v.max(0)) / 2; h = p.v.max(0) - p.v.min(0)
        if h[1] > .5 and h[2] > .5 and h[1] < .8 and h[0] < .4 and abs(c[2]) > .5: (pneu if c[2] < 0 else din).append(a); continue
        (din if p.dir else fix).append(a)
    fixa = np.concatenate(fix); tr = np.concatenate(pneu); kf = cKDTree(fixa[fixa[:, 2] > 0]); o, e = m.pts['steer'], m.pts['steerAxis']; tem = {x.split(':')[0] for q in m.rot.values() for x in np.unique(q) if x} - {'Escape', 'Fixo'}; op, dep, ap, _, _ = opcoes(k, tem, np.unique(np.floor(fixa / .006).astype(np.int32), axis=0))
    for x in [(a['nome'], a['modelo']) for a in ap if a['direcao']] + [(y['id'], y['modelo']) for y in op if y['direcao'] and y['modelo']]:
        q = amostra(*malha(x[1]), .005); d0 = kf.query(q)[0].min(); w = min((kf.query(gira(q, o, e, g))[0].min(), g) for g in np.linspace(-BAT[k], BAT[k], 17)); print(k, x[0], 'folga reto %.0f mm, pior %.0f mm a %.0f graus' % (d0 * 1000, w[0] * 1000, w[1]))
    # pneu traseiro sobe num arco em volta do pivô da balança
    ez = m.pts['contatos'][1]; R = m.pts['contatos'][2]; piv = np.array([0, R + .06, ez + .55]); c = []
    for s in (0, .05, .10): g = -np.degrees(np.arcsin(s / .55)); c.append(gira(tr, piv, np.array([1., 0, 0]), -g if gira(np.array([[0, R, ez]]), piv, np.array([1., 0, 0]), -g)[0][1] > R - 1e-6 else g))
    kp = cKDTree(np.concatenate(c))
    for y in op:
        if y['modelo'] and not y['direcao']: print(k, y['slot'], y['id'], 'ao pneu com 100 mm de curso: %.0f mm' % (kp.query(amostra(*malha(y['modelo']), .005))[0].min() * 1000))
