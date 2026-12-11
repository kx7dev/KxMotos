"""Gera ArtSources/Oficina/Reforma/moto_N.bin para o importador da Unity (Editor/KxReformaImportar.cs) e a placa do eliminador."""
import os, struct, json, sys, numpy as np
from motos import *; from opcoes import *
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../../ArtSources/Oficina/Reforma')); os.makedirs(R, exist_ok=True)
def s_(x): b = x.encode('utf8'); return struct.pack('<H', len(b)) + b
def suave(v, t, uv, ang=38):
    """Normais suaves com quina viva acima do ângulo."""
    v = np.asarray(v, float); t = t[np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1) > 1e-11]; fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); fa = np.linalg.norm(fn, axis=1, keepdims=True); fu = fn / fa; _, pos = np.unique(np.round(v / 2e-6).astype(np.int64), axis=0, return_inverse=True); pos = pos.ravel(); viz = {}
    for f, tri in enumerate(t):
        for i in tri: viz.setdefault(pos[i], []).append(f)
    ct = np.cos(np.radians(ang)); V = []; N = []; U = []; T = []; ja = {}
    for f, tri in enumerate(t):
        q = []
        for i in tri:
            fs = np.array(viz[pos[i]]); fs = fs[fu[fs] @ fu[f] > ct]; n = fn[fs].sum(0); n /= np.linalg.norm(n) + 1e-15; u = uv[i] if uv is not None else (v[i][0] * 4 + v[i][2] * 4, v[i][1] * 4); ch = (pos[i], *np.round(n, 3), *np.round(u, 4)); 
            if ch not in ja: ja[ch] = len(V); V.append(v[i]); N.append(n); U.append(u)
            q.append(ja[ch])
        T.append(q)
    return np.array(V, np.float32), np.array(N, np.float32), np.array(U, np.float32), np.array(T, np.int32)
def modelo(pecas):
    if not pecas: return struct.pack('<B', 0)
    g = {}
    for p in pecas: g.setdefault(p[0], []).append(p)
    o = struct.pack('<B', 1); V = []; N = []; U = []; subs = []; n = 0
    for mat, ps in g.items():
        tt = []
        for p in ps: v, nn, u, t = suave(p[1], p[2], p[3] if len(p) > 3 else None); V.append(v); N.append(nn); U.append(u); tt.append(t + n); n += len(v)
        subs.append((mat, np.concatenate(tt)))
    o += struct.pack('<i', n) + np.concatenate(V).astype('<f4').tobytes() + np.concatenate(N).astype('<f4').tobytes() + np.concatenate(U).astype('<f4').tobytes() + struct.pack('<B', len(subs))
    for mat, t in subs: o += s_(mat) + struct.pack('<i', t.size) + t.astype('<i4').tobytes()
    return o
def slot(x): return -2 if x == 'Fixo' else SLOTS.index(x)
for k in ([int(x) for x in sys.argv[1].split(',')] if len(sys.argv) > 1 else MOTOS):
    m = MOTOS[k](); tem = {r.split(':')[0] for p in m.ps for r in np.unique(m.rot[p.i]) if r} - {'Escape', 'Fixo'}; from flutua import Cena; cena = Cena(m); op, dep, ap, nomes, tr = opcoes(k, tem, np.concatenate([v for q, v in cena.cel.items() if not q or q.startswith('Fixo')])); pecas = b''; n = 0
    for p in m.ps:
        r = m.rot[p.i]; ori = p.dono + ':' if p.dono else ''
        if (r == ori).all(): continue     # igual ao perfil antigo
        us = list(np.unique(r)); n += 1; pecas += s_(p.caminho) + struct.pack('<iB', len(p.t), len(us))
        for u in us: s, pt = u.split(':') if u else ('', ''); pecas += struct.pack('<b', slot(s) if s else -1) + s_(pt)
        pecas += np.array([us.index(x) for x in r], np.uint8).tobytes()
    o = struct.pack('<ii', k, n) + pecas + struct.pack('<i', len(op))
    for x in op: o += struct.pack('<b', slot(x['slot'])) + s_(x['id']) + s_(x['nome']) + s_(x['descricao']) + s_('|'.join(a if a else '*' for a in x['mantem'])) + struct.pack('<B', x['direcao']) + modelo(x['modelo'])
    o += struct.pack('<i', len(dep))
    for d in dep: o += struct.pack('<b', slot(d['slot'])) + s_('|'.join(d['variantes'])) + struct.pack('<b', slot(d['requer'])) + s_('|'.join(d['aceita']))
    o += struct.pack('<i', len(ap))
    for a in ap: o += s_(a['nome']) + struct.pack('<B', a['direcao']) + struct.pack('<b', slot(a['mover']) if a['mover'] else -1) + s_(';'.join(f'{slot(s)}={"|".join(v)}' for s, v in a['quando'])) + modelo(a['modelo'])
    o += struct.pack('<i', len(nomes)) + b''.join(struct.pack('<b', slot(a)) + s_(b) for a, b in nomes.items()) + struct.pack('<i', len(tr)) + b''.join(s_(x) for x in tr)
    open(f'{R}/moto_{k}.bin', 'wb').write(o); print(k, n, 'peças repartidas,', len(op), 'variantes,', len(dep), 'dependências', len(o) // 1024, 'kB')
# placa Mercosul fictícia
from PIL import Image, ImageDraw, ImageFont
im = Image.new('RGB', (1024, 784), (236, 237, 238)); d = ImageDraw.Draw(im); d.rectangle((0, 0, 1024, 150), fill=(0, 51, 153)); f = lambda t: ImageFont.truetype('arialbd.ttf', t); d.text((512, 76), 'BRASIL', font=f(84), fill='white', anchor='mm'); d.ellipse((60, 36, 138, 114), outline=(255, 204, 0), width=5); d.rounded_rectangle((860, 40, 968, 112), 10, fill=(0, 146, 70)); d.polygon([(914, 48), (958, 76), (914, 104), (870, 76)], fill=(255, 223, 0)); d.ellipse((898, 60, 930, 92), fill=(0, 39, 118))
d.text((512, 320), 'KXM', font=ImageFont.truetype('bahnschrift.ttf', 300), fill=(18, 18, 20), anchor='mm'); d.text((512, 590), '0T26', font=ImageFont.truetype('bahnschrift.ttf', 300), fill=(18, 18, 20), anchor='mm'); d.rounded_rectangle((8, 8, 1015, 775), 46, outline=(18, 18, 20), width=9); im.save(R + '/kx_ref_placa.png')
