# KxMotos — texturas do céu noturno real (KxMotos/CeuCiclo).
#
# Entradas (ArtSources/CeuNoturno, fora do projeto):
#   bsc5.dat.gz        Yale Bright Star Catalogue, 5ª edição (Hoffleit & Warren, 1991): 9.110 estrelas até
#                      magnitude ~6,5 (tudo o que se vê a olho nu). Dados de catálogo, distribuição livre.
#   eso0932a.jpg       "The Milky Way panorama", ESO/S. Brunier (CC BY 4.0), em coordenadas galácticas.
#   lroc_color_poles_2k.tif  Mapa de cor da Lua, NASA/GSFC/Arizona State University (LRO/LROC, domínio público).
#
# Saídas (Assets/KxMotos/Art/Ciclo/Texturas):
#   kx_estrelas.png    2048x1024 RGBA, uma célula por texel em coordenadas equatoriais (u = AR/360°, v = (Dec+90)/180):
#                      R,G = posição da estrela dentro da célula; B = brilho ((7 - mag)/9); A = cor (B-V: (bv+0.4)/2.4),
#                      0 = célula vazia. Duas estrelas na mesma célula: fica a mais brilhante (contadas no relatório).
#   kx_via_lactea.png  4096x2048 RGB, o panorama do ESO sem as estrelas (filtro de mediana): só o brilho difuso da galáxia.
#   kx_lua.png         1024x512 RGB, mapa da Lua (longitude 0 no centro, lado visível).
#
# Uso: python -I Tools/CeuNoturno/gerar_ceu.py "<pasta ArtSources/CeuNoturno>" "<pasta de saída>"
import gzip, math, sys, os
import numpy as np
from PIL import Image, ImageFilter

Image.MAX_IMAGE_PIXELS = None
fonte, saida = sys.argv[1], sys.argv[2]
os.makedirs(saida, exist_ok=True)

# ---------------------------------------------------------------- estrelas
W, H = 2048, 1024
tex = np.zeros((H, W, 4), np.uint8)
melhor = np.full((H, W), 99.0)
n = colisoes = 0
for linha in gzip.open(os.path.join(fonte, 'bsc5.dat.gz')).read().decode('latin1').splitlines():
    try:
        rah, ram, ras = int(linha[75:77]), int(linha[77:79]), float(linha[79:83])
        sinal = -1 if linha[83] == '-' else 1
        dd, dm, dsec = int(linha[84:86]), int(linha[86:88]), int(linha[88:90])
        mag = float(linha[102:107])
    except ValueError:
        continue   # alguns registros (novas/objetos não estelares) não têm posição J2000 ou magnitude
    try:
        bv = float(linha[109:114])
    except ValueError:
        bv = 0.6
    ra = (rah + ram / 60 + ras / 3600) * 15.0           # graus
    dec = sinal * (dd + dm / 60 + dsec / 3600)
    u = ra / 360.0 * W
    v = (dec + 90.0) / 180.0 * H
    cx, cy = min(int(u), W - 1), min(int(v), H - 1)
    if melhor[cy, cx] < 99:
        colisoes += 1
        if mag >= melhor[cy, cx]:
            continue
    melhor[cy, cx] = mag
    tex[cy, cx, 0] = int(np.clip((u - cx) * 255, 0, 255))
    tex[cy, cx, 1] = int(np.clip((v - cy) * 255, 0, 255))
    tex[cy, cx, 2] = int(np.clip((7.0 - mag) / 9.0 * 255, 1, 255))
    tex[cy, cx, 3] = int(np.clip((bv + 0.4) / 2.4 * 254, 0, 254)) + 1
    n += 1
# linha 0 da imagem = Dec -90 (o Unity lê de baixo para cima: v = 0 embaixo)
Image.fromarray(tex[::-1], 'RGBA').save(os.path.join(saida, 'kx_estrelas.png'))
print(f'estrelas: {n} gravadas, {colisoes} na mesma célula de outra (fica a mais brilhante)')

# ---------------------------------------------------------------- Via Láctea sem estrelas
mw = Image.open(os.path.join(fonte, 'eso0932a.jpg')).convert('RGB')
mw = mw.resize((3000, 1500), Image.LANCZOS)
mw = mw.filter(ImageFilter.MedianFilter(7)).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(1.2))
mw = mw.resize((4096, 2048), Image.BICUBIC)
mw.save(os.path.join(saida, 'kx_via_lactea.png'))
print('via láctea:', mw.size)

# ---------------------------------------------------------------- Lua
lua = Image.open(os.path.join(fonte, 'lroc_color_poles_2k.tif')).convert('RGB')
lua = lua.resize((1024, 512), Image.LANCZOS)
lua.save(os.path.join(saida, 'kx_lua.png'))
print('lua:', lua.size)
