import sys, os, glob, re, collections
import xml.etree.ElementTree as ET
stream, meta = sys.argv[1], sys.argv[2]
for nome in sys.argv[3:]:
    pasta = os.path.join(stream, '[mapas]', nome)
    c = collections.Counter(); grandes = []
    for y in glob.glob(os.path.join(glob.escape(pasta), '**', '*.ymap'), recursive=True):
        x = os.path.join(meta, os.path.basename(y) + '.xml')
        if not os.path.exists(x): continue
        for it in ET.parse(x).getroot().iter('Item'):
            if it.get('type') not in ('CEntityDef', 'CMloInstanceDef'): continue
            n = (it.findtext('archetypeName') or '').lower()
            if n.startswith('hash_'): continue
            k = re.sub(r'[\d_]+$', '', n)
            c[k] += 1
    print('==', nome, len(c), 'tipos;', sum(c.values()), 'objetos')
    print('   ', ', '.join(f'{k}x{v}' for k, v in c.most_common(45)))
    chao = [k for k in c if re.search(r'rua|chao|terreno|piso|asfalt|calcad|viela|beco|escad|ground|road|morro|base|terra', k)]
    print('    chão/ruas/escadas:', ', '.join(f'{k}x{c[k]}' for k in chao))
