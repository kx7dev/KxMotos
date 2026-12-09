"""Regras comuns da exportação da favela (blender_exportar.py e blender_terreno.py)."""
import re

# Peças que não entram na Unity. basevb9: lajes inclinadas de 25 x 57 m (44 faces) que faziam o papel de encosta no mapa
# original; fora do terreno de lá viram paredões cinza listrados atrás das casas e da quadra (prints 05 e 09).
EXCLUIR = re.compile(r'^basevb9$', re.I)

# Peças avulsas (nome do objeto no mineradora.blend): o guarda-corpo da praça alta (cota 70,9) onde chega a rua de cima
# (KxFavelaFerramentas.PontosRuaDeCima) — sem ele a rua entra na praça por um vão de ~10 m.
EXCLUIR_OBJETOS = {'0614_qs_escada6d', '0615_qs_escada6d', '0616_qs_escada6a'}


def excluido(o):
    nome = o.name[:-5] if o.name.endswith('_lod1') else o.name
    return bool(EXCLUIR.search(o.get('kx_nome', ''))) or nome in EXCLUIR_OBJETOS
