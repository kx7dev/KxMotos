"""Percorre cada variante de cada moto (com dependências) e acusa peça solta ou peça nova atravessando a moto."""
import sys; sys.stdout.reconfigure(encoding='utf8')
from motos import *; from flutua import *; from opcoes import *
def estado(dep, esc):
    fora = set(); mais = True
    while mais:
        mais = False
        for d in dep:
            s, q = d['slot'], d['requer']
            if s in fora or esc.get(s, 'original') == 'nenhuma' or d['variantes'] and esc.get(s, 'original') not in d['variantes']: continue
            if q in fora or esc.get(q, 'original') not in d['aceita']: fora.add(s); mais = True
    return fora
tot = 0
for k in ([int(x) for x in sys.argv[1].split(',')] if len(sys.argv) > 1 else MOTOS):
    c = Cena(MOTOS[k]()); tem = {q.split(':')[0] for q in c.cel if q} - {'Escape', 'Fixo'}; op, dep, ap, nomes, tr = opcoes(k, tem, np.concatenate([v for q, v in c.cel.items() if not q or q.startswith('Fixo')])); base = {tuple(b[2]) for b in c.soltas()}; vistas = [{x['slot']: x['id']} for x in op]
    vistas += [{x['slot']: 'nenhuma' for x in op if x['id'] == 'nenhuma'}, {'Frente': 'farol_redondo', 'Painel': 'nenhuma'}, {'Frente': 'farol_redondo', 'Rabeta': 'nenhuma'}, {'Placa': 'nenhuma', 'Rabeta': 'nenhuma'}, {'Placa': 'eliminador', 'SetasTras': 'nenhuma'}]
    for esc in vistas:
        fora = estado(dep, esc); some = set(); ex = []; novos = []
        for q in c.cel:
            if not q or q.startswith('Fixo'): continue
            s, pt = q.split(':'); v = esc.get(s, 'original'); o = next((x for x in op if x['slot'] == s and x['id'] == v), None)
            if s in fora or v != 'original' and not (o and (pt in o['mantem'])): some.add(q)
        for s, v in esc.items():
            o = next((x for x in op if x['slot'] == s and x['id'] == v), None)
            if o and o['modelo'] and s not in fora: novos.append((v, o['modelo']))
        for a in ap:
            if all(s not in fora and esc.get(s, 'original') in vs for s, vs in a['quando']): novos.append((a['nome'], a['modelo']))
        ex = [amostra(*malha(m)) for _, m in novos]; r = [x for x in c.soltas(some, np.concatenate(ex) if ex else None) if tuple(x[2]) not in base]
        for x in r: tot += 1; print('SOLTA', k, esc, '->', x)
        for (n, m), pts in zip(novos, ex):
            g = np.unique(np.floor(pts / VOX).astype(np.int32), axis=0); K = lambda a: a[:, 0].astype(np.int64) * 4000000 + a[:, 1] * 2000 + a[:, 2]; kk = K(g)
            for q, cel in c.cel.items():
                if q in some: continue
                n_ = np.isin(kk, K(cel)).sum()
                if n_ > 25: i = g[np.isin(kk, K(cel))] * VOX; print('  toque', k, n, 'x', q or 'estrutura', int(n_), i.min(0).round(2).tolist(), i.max(0).round(2).tolist())
print('soltas', tot)
