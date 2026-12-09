# KxMotos — texturas dos modelos da Poly Haven no formato do URP Lit / KxMotos/Vegetacao.
#   python -I texturas.py <pasta ArtSources/Natureza> <pasta de saída no projeto>
# - folhas: cor (diff) + transparência oficial (alpha) numa PNG RGBA; a cor é espalhada para fora das folhas
#   (sem contorno escuro nos mipmaps);
# - máscara: a "arm" da Poly Haven (R = oclusão, G = rugosidade, B = metal) vira R = metal, G = oclusão,
#   A = lisura (1 - rugosidade): serve de _MetallicGlossMap e de _OcclusionMap ao mesmo tempo;
# - cor e normal (nor_gl = convenção do Unity) são copiadas.
import os, sys, shutil
import numpy as np
from PIL import Image
from scipy import ndimage

fonte, saida = sys.argv[1], sys.argv[2]
os.makedirs(saida, exist_ok=True)

def mascara(arm, dst):
    a = np.asarray(Image.open(arm).convert('RGB')).astype(np.uint8)
    out = np.dstack([a[..., 2], a[..., 0], np.zeros_like(a[..., 0]), 255 - a[..., 1]])
    Image.fromarray(out, 'RGBA').save(dst)

def folhas(diff, alpha, dst):
    c = np.asarray(Image.open(diff).convert('RGB')).astype(np.float32)
    al = np.asarray(Image.open(alpha).convert('L').resize((c.shape[1], c.shape[0]), Image.BILINEAR)).astype(np.float32)
    dentro = al > 127
    _, (iy, ix) = ndimage.distance_transform_edt(~dentro, return_indices=True)
    c = c[iy, ix]
    Image.fromarray(np.dstack([c, al]).clip(0, 255).astype(np.uint8), 'RGBA').save(dst)

def copiar(src, dst):
    shutil.copyfile(src, dst)

J = os.path.join(fonte, 'jacaranda_tree', 'textures')
S = os.path.join(fonte, 'searsia_lucida', 'textures')
trabalhos = [
    # jacarandá
    (copiar, (os.path.join(J, 'jacaranda_tree_trunk_diff_2k.jpg'), 'kx_jacaranda_tronco_cor.jpg')),
    (copiar, (os.path.join(J, 'jacaranda_tree_trunk_nor_gl_2k.jpg'), 'kx_jacaranda_tronco_normal.jpg')),
    (mascara, (os.path.join(J, 'jacaranda_tree_trunk_arm_2k.jpg'), 'kx_jacaranda_tronco_mascara.png')),
    (copiar, (os.path.join(J, 'jacaranda_tree_branches_diff_2k.jpg'), 'kx_jacaranda_galhos_cor.jpg')),
    (copiar, (os.path.join(J, 'jacaranda_tree_branches_nor_gl_2k.jpg'), 'kx_jacaranda_galhos_normal.jpg')),
    (mascara, (os.path.join(J, 'jacaranda_tree_branches_arm_2k.jpg'), 'kx_jacaranda_galhos_mascara.png')),
    (folhas, (os.path.join(J, 'jacaranda_tree_leaves_diff_2k.jpg'), os.path.join(J, 'jacaranda_tree_leaves_alpha_2k.png'), 'kx_jacaranda_folhas_cor.png')),
    (copiar, (os.path.join(J, 'jacaranda_tree_leaves_nor_gl_2k.jpg'), 'kx_jacaranda_folhas_normal.jpg')),
    (mascara, (os.path.join(J, 'jacaranda_tree_leaves_arm_2k.jpg'), 'kx_jacaranda_folhas_mascara.png')),
    # arbusto (um atlas só para galhos e folhas)
    (folhas, (os.path.join(S, 'searsia_lucida_diff_2k.jpg'), os.path.join(S, 'searsia_lucida_alpha_2k.png'), 'kx_arbusto_cor.png')),
    (copiar, (os.path.join(S, 'searsia_lucida_nor_gl_2k.jpg'), 'kx_arbusto_normal.jpg')),
    (mascara, (os.path.join(S, 'searsia_lucida_arm_2k.jpg'), 'kx_arbusto_mascara.png')),
]
for pedra, nome in (('namaqualand_boulder_04', 'kx_rochedo_a'), ('boulder_01', 'kx_rochedo_b'), ('namaqualand_boulder_02', 'kx_rochedo_c')):
    P = os.path.join(fonte, pedra, 'textures')
    trabalhos += [(copiar, (os.path.join(P, f'{pedra}_diff_2k.jpg'), f'{nome}_cor.jpg')),
                  (copiar, (os.path.join(P, f'{pedra}_nor_gl_2k.jpg'), f'{nome}_normal.jpg')),
                  (mascara, (os.path.join(P, f'{pedra}_arm_2k.jpg'), f'{nome}_mascara.png'))]
for f, a in trabalhos:
    *ent, nome = a
    f(*ent, os.path.join(saida, nome))
    print('ok', nome)
