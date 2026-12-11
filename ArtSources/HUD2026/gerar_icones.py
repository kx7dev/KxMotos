"""Ícones novos do HUD 2026 (brancos, 256x256, fundo transparente) -> Assets/KxMotos/Resources/HUD/Icones.
Desenho em 4x e redução com LANCZOS (bordas suaves). Rodar: python -I ArtSources/HUD2026/gerar_icones.py"""
import math, os
from PIL import Image, ImageDraw
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'KxMotos', 'Resources', 'HUD', 'Icones')
N, K = 256, 4
S = N * K

def novo():
    im = Image.new('L', (S, S), 0); return im, ImageDraw.Draw(im)

def P(x, y): return (x * K, y * K)

def linha(d, a, b, w):
    d.line([P(*a), P(*b)], fill=255, width=int(w * K))
    for p in (a, b):
        r = w * K / 2; c = P(*p); d.ellipse([c[0] - r, c[1] - r, c[0] + r, c[1] + r], fill=255)

def salvar(im, nome):
    a = im.resize((N, N), Image.LANCZOS)
    rgba = Image.new('RGBA', (N, N), (255, 255, 255, 0)); rgba.putalpha(a)
    rgba.save(os.path.join(OUT, nome + '.png'))

def farol(nome, inclinado):
    im, d = novo()
    w = 17
    # corpo em "D" (lado plano à esquerda), contorno
    cx, cy, rx, ry = 138, 128, 78, 70
    pts = [(cx + rx * math.cos(t), cy + ry * math.sin(t)) for t in [math.radians(a) for a in range(-90, 91, 3)]]
    pts = [(cx, cy - ry)] + pts + [(cx, cy + ry)]
    for i in range(len(pts) - 1): linha(d, pts[i], pts[i + 1], w)
    linha(d, (cx, cy - ry), (cx, cy + ry), w)
    # raios: alto = horizontais; baixo = inclinados para baixo
    for k, y in enumerate((70, 107, 144, 181)):
        dy = 22 if inclinado else 0
        linha(d, (26, y), (98, y + dy), w)
    salvar(im, nome)

def pisca(nome, esquerda):
    im, d = novo()
    # seta cheia (cabeça triangular + haste), símbolo ISO de indicador de direção
    pts = [(28, 128), (120, 46), (120, 92), (228, 92), (228, 164), (120, 164), (120, 210)]
    if not esquerda: pts = [(N - x, y) for x, y in pts]
    d.polygon([P(*p) for p in pts], fill=255)
    salvar(im, nome)

def pular(nome):
    im, d = novo()
    w = 24
    for y in (70, 140):
        linha(d, (56, y + 56), (128, y - 8), w); linha(d, (128, y - 8), (200, y + 56), w)
    linha(d, (60, 228), (196, 228), 16)
    salvar(im, nome)

farol('farol_alto', False)
farol('farol_baixo', True)
pisca('pisca_esq', True)
pisca('pisca_dir', False)
pular('pular')
print('ok')
