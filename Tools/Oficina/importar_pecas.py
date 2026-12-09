"""Importa somente geometria/texturas selecionadas do dump fornecido, com proveniência.
Execute da raiz do projeto. A conversão de materiais e normalização ficam no editor Unity.
"""
import json, pathlib, re, shutil, uuid

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = pathlib.Path(r'C:\Users\kx\Desktop\ProjetoGrau2_APK\extraido\ExportedProject\Assets')
OUT = ROOT / 'Assets/KxMotos/Art/OficinaReferencias/Origem'
OUT.mkdir(parents=True, exist_ok=True)

def docs(path):
    s = path.read_text(encoding='utf-8-sig')
    return {int(i): (int(t), v) for t, i, v in re.findall(r'^--- !u!(\d+) &(-?\d+)\s*\n(.*?)(?=^--- !u!|\Z)', s, re.M | re.S)}

def scalar(s, name):
    m = re.search(r'^  ' + name + r': (.*)', s, re.M)
    return m[1] if m else ''

def vec(s, key, default):
    m = re.search(key + r': \{([^}]+)\}', s)
    return [float(x) for x in re.findall(r'[xyzw]: ([^,}]+)', m[1])] if m else default

refs = {}
for folder in ('Mesh', 'Material', 'Texture2D'):
    for p in (SOURCE/folder).glob('*.meta'):
        m = re.search(r'^guid: (\w+)', p.read_text(encoding='utf-8-sig'), re.M)
        if m: refs[m[1]] = p.with_suffix('')

copied = {}
def copy_asset(guid):
    if guid in copied: return copied[guid]
    p = refs.get(guid)
    if p is None: return ''
    name = guid + p.suffix
    shutil.copy2(p, OUT/name)
    # Preserve source GUID so material->texture links remain resolvable in the isolated folder.
    shutil.copy2(str(p)+'.meta', str(OUT/name)+'.meta')
    copied[guid] = str(p.relative_to(SOURCE))
    if p.suffix == '.mat':
        for dep in re.findall(r'guid: (\w+)', p.read_text(encoding='utf-8-sig')):
            if dep in refs: copy_asset(dep)
    return copied[guid]

def prefab(name):
    dd=docs(SOURCE/'GameObject'/f'{name}.prefab')
    go={i:scalar(v,'m_Name') for i,(t,v) in dd.items() if t==1}
    owners={}; trans={}
    for i,(t,v) in dd.items():
        m=re.search(r'm_GameObject: \{fileID: (-?\d+)\}',v)
        if m: owners.setdefault(int(m[1]),[]).append((i,t,v))
        if t==4: trans[i]=v
    return dd,go,owners,trans

def chain(tid, trans):
    result=[]
    while tid and tid in trans:
        v=trans[tid]
        result.insert(0,dict(pos=vec(v,'m_LocalPosition',[0,0,0]),rot=vec(v,'m_LocalRotation',[0,0,0,1]),scale=vec(v,'m_LocalScale',[1,1,1])))
        tid=int(re.search(r'm_Father: \{fileID: (-?\d+)\}',v)[1])
    return result

selections=[]
for style in ('2TP','4C','150','Cano','Lata','Racing','Start','Torpedo'):
    selections.append(('Titan',f'Escape_{style}_Ponteira','escape_'+style.lower(),'escape'))
for style in ('Bolinha','Hornet','Spedy','Titan160'):
    selections.append(('Titan',f'Frente_{style}','frente_'+style.lower(),'frente'))
selections += [('Titan','Bolha_Spedy','bolha_spedy','bolha'),('Titan','Eliminador_Rabeta','placa_curta','placa'),
               ('Titan','Suporte_Placa_Original','placa_longa','placa'),('Titan2025','Dore.001','escape_dore','escape')]
for style in ('01','02','06'):
    selections.append(('Titan','Retrovisores_'+style,'retrovisor_'+style,'retrovisores'))
for style in ('curto','custom'):
    selections.append(('Titan','Paralama_'+style,'paralama_'+style,'paralama'))
selections.append(('SA300','Rabeta','rabeta_sa300','rabeta'))

catalog=[]
for pf, name, ident, category in selections:
    dd,go,owners,trans=prefab(pf)
    nodes=[]
    for gid,n in go.items():
        if n!=name: continue
        cc=owners.get(gid,[])
        mesh=next((v for _,t,v in cc if t==33),None)
        renderer=next((v for _,t,v in cc if t==23),None)
        tid=next((i for i,t,v in cc if t==4),None)
        if not mesh or not renderer: continue
        mg=re.search(r'm_Mesh:.*guid: (\w+)',mesh)[1]
        mats=re.findall(r'guid: (\w+)',renderer.split('m_Materials:')[1].split('m_StaticBatchInfo:')[0])
        copy_asset(mg)
        for g in mats: copy_asset(g)
        nodes.append(dict(mesh=mg,materials=mats,transforms=chain(tid,trans)))
    if not nodes: raise RuntimeError(f'Geometria não encontrada: {pf}/{name}')
    catalog.append(dict(id=ident,category=category,source=f'GameObject/{pf}.prefab::{name}',nodes=nodes))

# Use our own deterministic GUIDs: a source texture can already exist in the imported map.
remap={g:uuid.uuid5(uuid.NAMESPACE_URL,'kx-oficina-pg2/'+g).hex for g in copied}
for p in OUT.iterdir():
    if p.suffix not in ('.mat','.meta'): continue
    txt=p.read_text(encoding='utf-8-sig')
    txt=re.sub(r'guid: (\w+)',lambda m:'guid: '+remap.get(m[1],m[1]),txt)
    p.write_text(txt,encoding='utf-8')

# Meshes are self-contained; source scripts/physics/prefabs are deliberately not imported.
manifest=ROOT/'Assets/KxMotos/Art/OficinaReferencias/origem.json'
manifest.write_text(json.dumps(dict(variants=catalog,assets=copied),ensure_ascii=False,indent=2),encoding='utf-8')
print(f'{len(catalog)} variantes, {len(copied)} arquivos, {sum(p.stat().st_size for p in OUT.iterdir())/1048576:.1f} MiB')
