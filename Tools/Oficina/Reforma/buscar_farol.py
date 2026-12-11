"""Procura altura e avanço do farol redondo com mais folga de batente a batente, contra a parte que não vira (exportada do jogo)."""
import sys, numpy as np; sys.stdout.reconfigure(encoding='utf8')
from scipy.spatial import cKDTree
from geo import QA, ler
from opcoes import garfo, GARFO, malha
from pecas import farol
from flutua import amostra
from folgas_base import gira, BAT
CUR = {0: .081, 3: .105, 5: .084, 6: .084, 7: .161, 8: .084}   # curso visual máximo (ficha, já sem o sag)
for k in [int(x) for x in sys.argv[1].split(',')] if len(sys.argv) > 1 else GARFO:
    b = open(f'{QA}/Logs/Reforma/fixos_{k}.bin', 'rb').read(); n = np.frombuffer(b, '<i4', 1)[0]; f = np.frombuffer(b, '<f4', n * 3, 4).reshape(-1, 3); f = np.unique((f / .004).round().astype(np.int32), axis=0) * .004; t = cKDTree(f); ps, pts = ler(k); o, e = pts['steer'], pts['steerAxis']; res = []
    # pneu dianteiro subindo 110 mm ao longo do garfo
    zf, R = pts['contatos'][0], pts['contatos'][2]; d = np.array([0, 1, (garfo(k)(.9)[1] - garfo(k)(.7)[1]) / .2]); d /= np.linalg.norm(d); th = np.linspace(0, 2 * np.pi, 120); roda = np.concatenate([np.stack([np.full(120, x), R + R * np.sin(th), zf + R * np.cos(th)], 1) + d * s for x in (-.05, 0, .05) for s in np.linspace(0, CUR[k], 4)]); tp = cKDTree(roda)
    for y, fr in [(y, fr) for y in np.arange(.77, .96, .015) for fr in ((.118, .135, .155) if k not in (5, 7, 8) else (.115, .135, .155, .172))]:
        for ab in (.022, .042):
            q = amostra(*malha(farol(garfo(k), y, fr, *((.068, ab, .6) if k in (5, 7, 8) else (.080, ab)))), .010); w = min((t.query(gira(q, o, e, g), distance_upper_bound=.05)[0].min(), g) for g in np.linspace(-BAT[k], BAT[k], 5)); res.append((min(w[0], tp.query(q)[0].min() - .004), y, (ab, fr), w[0], tp.query(q)[0].min()))
    res.sort(reverse=True); print(k, [f'{a * 1000:.0f}mm y{y:.3f} abre{ab} (moto {u * 1000:.0f} pneu {v * 1000:.0f})' for a, y, ab, u, v in res[:4]], flush=True)
