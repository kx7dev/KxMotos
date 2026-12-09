"""Baixa as texturas CC0 (Poly Haven) que substituem as de terceiros na favela: <tipo>_diff/_nor/_rough.jpg (1K)."""
import json, os, sys, urllib.request
SAIDA = sys.argv[1]
TIPOS = {'asfalto': ['asphalt_02', 'asphalt_track', 'asphalt_01'], 'concreto': ['concrete_floor_worn_001', 'concrete_floor_02', 'concrete_wall_008'],
         'terra': ['brown_mud_leaves_01', 'dirt_floor', 'rocky_trail'], 'tijolo': ['red_brick_03', 'red_brick_wall', 'brick_wall_001'],
         'reboco': ['plastered_wall_02', 'painted_plaster_wall', 'plastered_wall'], 'metal': ['rusty_metal_02', 'rusty_metal', 'metal_plate'],
         'madeira': ['weathered_planks', 'wood_planks_grey', 'old_planks_02']}
UA = {'User-Agent': 'KxMotos-asset-fetch/1.0'}
def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60).read()
creditos = []
for tipo, ids in TIPOS.items():
    for i in ids:
        try:
            f = json.loads(get(f'https://api.polyhaven.com/files/{i}'))
        except Exception as e:
            print('sem', i, e); continue
        mapas = {'diff': f.get('Diffuse'), 'nor': f.get('nor_gl'), 'rough': f.get('Rough')}
        ok = True
        for k, m in mapas.items():
            try:
                url = m['1k']['jpg']['url']
                open(os.path.join(SAIDA, f'{tipo}_{k}.jpg'), 'wb').write(get(url))
            except Exception as e:
                if k == 'diff': ok = False
                print('falta', i, k, e)
        if ok:
            creditos.append(f'{tipo}: Poly Haven "{i}" (CC0) https://polyhaven.com/a/{i}'); print('OK', tipo, i); break
open(os.path.join(SAIDA, 'CREDITOS_CC0.txt'), 'w', encoding='utf-8').write('\n'.join(creditos) + '\n')
