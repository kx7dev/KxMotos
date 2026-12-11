"""Confere a separação: python conf.py moto saida.jpg vistas [sem]  (sem = só a estrutura que fica)."""
import sys, os, tempfile, subprocess, numpy as np
from motos import *
from ver import BL
COR = dict(Escape=(.5, .5, .5), Bolha=(.3, .9, .9), Frente=(1, .25, .2), Rabeta=(.2, .45, 1), Placa=(1, .6, .1), Retrovisores=(.8, .2, .9), Paralama=(.2, .8, .3), Painel=(1, 1, .2), SetasFrente=(1, .5, .8), SetasTras=(.6, 1, .5), Bagagem=(.5, .3, .1), Carenagem=(.1, .7, .7))
def main():
    k, out, vis = int(sys.argv[1]), sys.argv[2], sys.argv[3]; sem = len(sys.argv) > 4; m = MOTOS[k](); V = []; T = []; C = []; n = 0; tot = {}
    for p in m.ps:
        r = m.rot[p.i]; fica = r == ''
        for q in np.unique(r): tot[q] = tot.get(q, 0) + (r == q).sum()
        c = np.array([COR[x.split(':')[0]] if x else (.75, .75, .75) for x in r]); 
        if sem: t = np.array([not x or x.split(':')[0] in ('Escape',) for x in r]); c[:] = (.75, .75, .75)
        else: t = np.ones(len(r), bool)
        V.append(p.v); T.append(p.t[t] + n); C.append(c[t]); n += len(p.v)
    print(k, tot); tmp = tempfile.mkdtemp(); np.savez(tmp + '/m.npz', v=np.concatenate(V), t=np.concatenate(T), c=np.concatenate(C))
    subprocess.run([BL, '-b', '--factory-startup', '--python', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'ver_bl.py'), '--', tmp, vis, '0,.68,0', '2.15'], stdout=subprocess.DEVNULL, check=True)
    from PIL import Image
    im = Image.new('RGB', (600 * len(vis), 420))
    for j, q in enumerate(vis): im.paste(Image.open(f'{tmp}/{q}.png').convert('RGB').crop((0, 135, 900, 765)).resize((600, 420)), (600 * j, 0))
    im.save(out, quality=88)
main()
