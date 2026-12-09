"""Analisa o pacote de favelas (XML do CodeWalker gerado por cw_xml.ps1): por favela, quantos objetos usam
modelos do próprio pacote e quantos dependem de modelos do GTA V (não incluídos), além da área ocupada.
Uso: python analisar.py <pasta stream> <pasta meta xml>"""
import sys, os, glob, re, collections
import xml.etree.ElementTree as ET
stream, meta = sys.argv[1], sys.argv[2]
modelos = set()
for ext in ('ydr', 'ydd', 'yft'):
    for f in glob.glob(os.path.join(stream, '**', '*.' + ext), recursive=True):
        modelos.add(os.path.splitext(os.path.basename(f))[0].lower())
arq = {}
for f in glob.glob(os.path.join(meta, '*.ytyp.xml')):
    r = ET.parse(f).getroot()
    for it in r.iter('Item'):
        if it.get('type') in ('CBaseArchetypeDef', 'CTimeArchetypeDef', 'CMloArchetypeDef'):
            n = (it.findtext('name') or '').lower(); a = (it.findtext('assetName') or '').lower()
            arq[n] = (a, it.get('type'), (it.findtext('textureDictionary') or '').lower())
def resolve(n):
    n = n.lower()
    if n in arq: return 'pacote' if (arq[n][0] in modelos or arq[n][1] == 'CMloArchetypeDef') else 'arq_sem_modelo'
    if n in modelos: return 'pacote'
    return 'gta'
rel = []
for pasta in sorted(glob.glob(os.path.join(stream, '[[]mapas[]]', '*'))):
    nome = os.path.basename(pasta)
    c = collections.Counter(); faltam = collections.Counter(); pos = []
    for y in glob.glob(os.path.join(glob.escape(pasta), '**', '*.ymap'), recursive=True):
        x = os.path.join(meta, os.path.basename(y) + '.xml')
        if not os.path.exists(x): continue
        r = ET.parse(x).getroot()
        for it in r.iter('Item'):
            if it.get('type') not in ('CEntityDef', 'CMloInstanceDef'): continue
            n = it.findtext('archetypeName') or ''
            k = resolve(n); c[k] += 1
            if k != 'pacote': faltam[n] += 1
            p = it.find('position'); pos.append((float(p.get('x')), float(p.get('y')), float(p.get('z'))))
    tot = sum(c.values())
    if not pos: rel.append((nome, 0, 0, 0, '', [])); continue
    xs = [p[0] for p in pos]; ys = [p[1] for p in pos]
    ext = f"x {min(xs):.0f}..{max(xs):.0f} y {min(ys):.0f}..{max(ys):.0f}"
    rel.append((nome, tot, c['pacote'], c['gta'] + c['arq_sem_modelo'], ext, faltam.most_common(8)))
rel.sort(key=lambda r: -r[2])
for nome, tot, pac, gta, ext, falt in rel:
    pct = 100 * pac / tot if tot else 0
    print(f"{nome:26s} objetos={tot:5d} do_pacote={pac:5d} ({pct:3.0f}%) gta/faltando={gta:4d}  {ext}")
    if falt: print('      faltam:', ', '.join(f"{n}x{q}" for n, q in falt))
print('arquétipos nos ytyp:', len(arq), ' modelos no pacote:', len(modelos))
