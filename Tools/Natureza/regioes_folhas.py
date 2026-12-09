# KxMotos — regiões das folhas numa textura de folhas da Poly Haven (fundo preto) e a textura com transparência.
#   python -I regioes_folhas.py <difusa.jpg> <saida_regioes.json> <saida_rgba.png> [dilatacao_px=10]
# Regiões: componentes conexos da máscara (cor acima do fundo), dilatada para juntar os folíolos de um mesmo ramo.
# Saída JSON: {"tam": N, "rotulos": [[...N x N...]], "caixas": {id: [u0, v0, u1, v1]}} com v de baixo para cima (UV).
# Textura RGBA: alfa pelo brilho (fundo preto -> transparente) e a cor espalhada para fora da folha (sem borda escura
# nos mipmaps).
import json, sys
import numpy as np
from PIL import Image
from scipy import ndimage

dif, saida_json, saida_png = sys.argv[1], sys.argv[2], sys.argv[3]
dil = int(sys.argv[4]) if len(sys.argv) > 4 else 10
im = np.asarray(Image.open(dif).convert('RGB')).astype(np.float32) / 255.0
lum = im.max(axis=2)
alfa = np.clip((lum - 0.035) / 0.05, 0, 1)
mask = alfa > 0.5

# regiões em 512 px
N = 512
peq = np.asarray(Image.fromarray((mask * 255).astype(np.uint8)).resize((N, N), Image.BILINEAR)) > 40
junta = ndimage.binary_dilation(peq, iterations=dil)
rot, n = ndimage.label(junta)
rot = np.where(peq | junta, rot, 0)
caixas = {}
for i in range(1, n + 1):
    ys, xs = np.nonzero(rot == i)
    if len(xs) < 30: continue
    # imagem: linha 0 em cima; UV: v = 0 embaixo
    caixas[i] = [xs.min() / N, 1 - (ys.max() + 1) / N, (xs.max() + 1) / N, 1 - ys.min() / N]
rot_uv = rot[::-1]   # linha 0 = v 0
json.dump({'tam': N, 'rotulos': rot_uv.astype(int).tolist(), 'caixas': caixas}, open(saida_json, 'w'))
print('regiões:', len(caixas), {k: [round(x, 3) for x in v] for k, v in caixas.items()})

# textura com alfa e cor espalhada (preenche o fundo com a cor da folha mais próxima)
rgb = im.copy()
dist, (iy, ix) = ndimage.distance_transform_edt(~mask, return_indices=True)
rgb = rgb[iy, ix]
out = np.dstack([rgb, alfa])
Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8), 'RGBA').save(saida_png)
print('textura:', saida_png)
