"""Levanta uma favela do pacote: objetos (arquétipo, modelo, dicionário de texturas, posição, giro, escala) e as listas
de arquivos a converter. Uso: python levantar.py <stream> <meta xml> <pasta da favela> <saida>"""
import sys, os, glob, json, re
import xml.etree.ElementTree as ET
stream, meta, nome, saida = sys.argv[1:5]
os.makedirs(saida, exist_ok=True)
arquivos = {}
for f in glob.glob(os.path.join(glob.escape(stream), '**', '*'), recursive=True):
    if os.path.isfile(f): arquivos.setdefault(os.path.basename(f).lower(), f)
arq = {}
for f in glob.glob(os.path.join(meta, '*.ytyp.xml')):
    for it in ET.parse(f).getroot().iter('Item'):
        if it.get('type') in ('CBaseArchetypeDef', 'CTimeArchetypeDef'):
            n = (it.findtext('name') or '').lower()
            arq[n] = {'asset': (it.findtext('assetName') or '').lower(), 'txd': (it.findtext('textureDictionary') or '').lower(),
                      'lod': float(it.find('lodDist').get('value')) if it.find('lodDist') is not None else 100.0,
                      'tipo': (it.findtext('assetType') or '')}
ents = []; faltam = {}
pasta = os.path.join(stream, '[mapas]', nome)
for y in sorted(glob.glob(os.path.join(glob.escape(pasta), '**', '*.ymap'), recursive=True)):
    x = os.path.join(meta, os.path.basename(y) + '.xml')
    for it in ET.parse(x).getroot().iter('Item'):
        if it.get('type') != 'CEntityDef': continue
        n = (it.findtext('archetypeName') or '').lower()
        a = arq.get(n, {'asset': n, 'txd': '', 'lod': 100.0, 'tipo': ''})
        modelo = next((arquivos[a['asset'] + e] for e in ('.ydr', '.ydd', '.yft') if a['asset'] + e in arquivos), None)
        if modelo is None: faltam[n] = faltam.get(n, 0) + 1; continue
        p = it.find('position'); r = it.find('rotation')
        ents.append({'nome': n, 'modelo': os.path.basename(modelo).lower(), 'txd': a['txd'], 'lod': max(a['lod'], float(it.find('lodDist').get('value'))),
                     'ymap': os.path.basename(y), 'pos': [float(p.get(k)) for k in 'xyz'], 'rot': [float(r.get(k)) for k in 'xyzw'],
                     'sxy': float(it.find('scaleXY').get('value')), 'sz': float(it.find('scaleZ').get('value'))})
modelos = sorted({e['modelo'] for e in ents}); txds = sorted({e['txd'] + '.ytd' for e in ents if e['txd'] and e['txd'] + '.ytd' in arquivos})
json.dump(ents, open(os.path.join(saida, 'objetos.json'), 'w'), indent=0)
barra = chr(92)
open(os.path.join(saida, 'lista_modelos.txt'), 'w').write('\n'.join(arquivos[m].replace(barra, '/') for m in modelos) + '\n' + '\n'.join(arquivos[t].replace(barra, '/') for t in txds))
xs = [e['pos'][0] for e in ents]; ys = [e['pos'][1] for e in ents]; zs = [e['pos'][2] for e in ents]
print(f"{nome}: {len(ents)} objetos do pacote, {len(modelos)} modelos, {len(txds)} ytd; faltam (GTA) {sum(faltam.values())} objetos de {len(faltam)} tipos")
print(f"área x {min(xs):.1f}..{max(xs):.1f} y {min(ys):.1f}..{max(ys):.1f} z {min(zs):.1f}..{max(zs):.1f}")
print('txds:', txds)
