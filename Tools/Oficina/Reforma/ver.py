"""Desenha ilhas numeradas (peça.ilha). Uso: python ver.py moto saida.jpg "filtro1|filtro2" "x0,y0,z0,x1,y1,z1" vistas [min_tri]
vistas: d e f t c b (direita, esquerda, frente, trás, cima, baixo)."""
import sys, subprocess, os, tempfile, numpy as np, colorsys
from geo import *
BL = r'C:/Program Files/Blender Foundation/Blender 5.3/blender.exe'
DIRS = {'d': ((1, 0, 0), (0, 1, 0)), 'e': ((-1, 0, 0), (0, 1, 0)), 'f': ((0, 0, 1), (0, 1, 0)), 't': ((0, 0, -1), (0, 1, 0)), 'c': ((0, 1, 0), (0, 0, 1)), 'b': ((0, -1, 0), (0, 0, 1)), 'D': ((.75, .35, .56), (0, 1, 0)), 'T': ((.6, .35, -.72), (0, 1, 0)), 'U': ((.5, -.5, -.7), (0, 1, 0)), 'F': ((-.5, -.4, .75), (0, 1, 0))}
def main():
    k, out, filtro, cx, vis = sys.argv[1:6]; mint = int(sys.argv[6]) if len(sys.argv) > 6 else 1; esc = float(os.environ.get('ESC', '1'))
    c0, c1 = np.array([float(x) for x in cx.split(',')]).reshape(2, 3); ps, _ = ler(int(k), os.environ.get('GEO', '')); V = []; T = []; C = []; lab = []; n = 0; fs = [f for f in filtro.lower().split('|') if f and f[0] != '!']; nf = [f[1:] for f in filtro.lower().split('|') if f and f[0] == '!']
    for p in ps:
        nm = p.nome.lower() + ':' + p.dono.lower()
        if fs and not any(f in nm for f in fs) or any(f in nm for f in nf): continue
        l = ilhas(p)
        for i in range(l.max() + 1):
            s = l == i; a, b = caixa(p, s)
            if (b < c0).any() or (a > c1).any(): continue
            h = (p.i * 37 + i * 61) % 360 / 360; C.append(np.tile(colorsys.hsv_to_rgb(h, .55, .95), (s.sum(), 1))); T.append(p.t[s] + n); V_ = p.v
            if s.sum() >= mint: q = p.v[np.unique(p.t[s])]; lab.append((f'{p.i}.{i}', q[np.argmin(((q - q.mean(0)) ** 2).sum(1))], s.sum()))
        V.append(p.v); n += len(p.v)
    tmp = tempfile.mkdtemp(); np.savez(tmp + '/m.npz', v=np.concatenate(V), t=np.concatenate(T), c=np.concatenate(C)); ctr = (c0 + c1) / 2; tam = float(np.linalg.norm((c1 - c0)[[1, 2]]) if set(vis) <= set('de') else max(c1 - c0)) * 1.08 / esc
    subprocess.run([BL, '-b', '--factory-startup', '--python', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'ver_bl.py'), '--', tmp, vis, ','.join(map(str, ctr)), str(tam)], stdout=subprocess.DEVNULL, check=True)
    from PIL import Image, ImageDraw, ImageFont
    S = 900; im = Image.new('RGB', (S * len(vis), S)); ft = ImageFont.truetype('arial.ttf', 15)
    for j, q in enumerate(vis):
        d = np.array(DIRS[q][0], float); d /= np.linalg.norm(d); up = np.array(DIRS[q][1], float); r = np.cross(up, d); r /= np.linalg.norm(r); r = -r if False else r; u = np.cross(d, r)
        a = Image.open(f'{tmp}/{q}.png').convert('RGB'); g = ImageDraw.Draw(a)
        for s, p, nt in sorted(lab, key=lambda x: x[2]):
            x = np.dot(p - ctr, -r) / tam * S + S / 2; y = S / 2 - np.dot(p - ctr, u) / tam * S
            if 0 < x < S and 0 < y < S: g.text((x - 12, y - 8), s, font=ft, fill=(0, 0, 0), stroke_width=2, stroke_fill=(255, 255, 255))
        im.paste(a, (S * j, 0))
    im.save(out, quality=88)
if __name__ == '__main__': main()
