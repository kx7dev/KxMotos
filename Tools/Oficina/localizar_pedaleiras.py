import json,math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2];P=Path('C:/Users/kx/AppData/Local/Temp/KxMotos-Grau-20261206/Logs/realismo/suportes')
for tipo in range(6):
 d=json.loads((P/f'{tipo}.json').read_text());ant=json.loads((ROOT/f'Logs/realismo/contato_antes/moto_{tipo}.json').read_text(encoding='utf-8-sig'))['garupaPeg'];a=(ant['x'],ant['y'],ant['z']);melhor=[]
 for o in d['objetos']:
  for v in o['vertices']:
   if v['x']<.08:continue
   dist=sum((v[k]-q)**2 for k,q in zip(('x','y','z'),a));melhor.append((dist,o['nome'],tuple(round(v[k],4) for k in ('x','y','z'))))
 melhor.sort();print(tipo,'alvo anterior',a,'vértices próximos',melhor[:3])
