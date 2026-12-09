# Monta a cena filtrada do mapa + copia dependências (com .meta, mesmos GUIDs) para a pasta de staging.
import sys,os,re,json,shutil,uuid,collections,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from scn import Scene
SRC=sys.argv[1]            # ExportedProject
OUT=sys.argv[2]            # .../Assets/KxMotos/Maps/ProjetoGrau2
URPDIR=sys.argv[3]         # pasta do pacote URP (para GUIDs reais)
A=os.path.join(SRC,'Assets')
S=Scene(os.path.join(A,'Scenes','level2.unity'))
KEEP=['--- MUNDO ---','--- ILUMINACAO ---','--- TAMPAS DO CHAO (limbo) ---','GALPAO DO TIO (mova esta raiz)','Galpao da rua do futebol (missao do Natal)','Patio do Leilao (cena)']
DROP_NAMES={'Global Volume Ensolarado'}
roots={S.name_tf(r):r for r in S.roots()}
keep_tf=set()
for k in KEEP:
    for t in S.subtree(roots[k]):
        keep_tf.add(t)
for t in list(keep_tf):
    if S.name_tf(t) in DROP_NAMES and t in keep_tf:
        for x in S.subtree(t): keep_tf.discard(x)
keep=set(); dropped_mb=0
for t in keep_tf:
    g=S.tf_go[t]; keep.add(g)
    for c in S.comp_of[g]:
        if S.ctype(c)==114: dropped_mb+=1; continue
        keep.add(c)
GLOBAL={29,104,157,196}
out=[S.header]
for fid,(ct,b) in S.docs.items():
    if ct in GLOBAL:
        if ct==29: b=re.sub(r'm_OcclusionCullingData: \{[^}]*\}','m_OcclusionCullingData: {fileID: 0}',b); b=re.sub(r'm_SceneGUID: \w+','m_SceneGUID: 00000000000000000000000000000000',b)
        if ct==104: b=re.sub(r'm_SkyboxMaterial: \{[^}]*\}','m_SkyboxMaterial: {fileID: 0}',b); b=re.sub(r'm_Sun: \{[^}]*\}','m_Sun: {fileID: 0}',b)
        if ct==157: b=re.sub(r'm_LightingDataAsset: \{[^}]*\}','m_LightingDataAsset: {fileID: 0}',b)
        if ct==196: b=re.sub(r'm_NavMeshData: \{[^}]*\}','m_NavMeshData: {fileID: 0}',b)
        out.append(b); continue
    if fid not in keep: continue
    if ct==1:
        # remove entradas de MonoBehaviour da lista de componentes
        def fix(m):
            return '' if (m.group(1) in S.docs and S.ctype(m.group(1))==114) else m.group(0)
        b=re.sub(r'  - component: \{fileID: (-?\d+)\}\n',fix,b)
    if ct==54 or ct==64:
        pass
    out.append(b)
scene_txt=''.join(out)
# corpos rígidos dinâmicos com MeshCollider côncavo: tratados no Editor (KxMapaPreparar)
os.makedirs(os.path.join(OUT,'Cena'),exist_ok=True)
scene_path=os.path.join(OUT,'Cena','KxMapa_ProjetoGrau2.unity')
open(scene_path,'w',encoding='utf-8',newline='').write(scene_txt)
def meta_guid(p):
    m=re.search(r'^guid: (\w+)',open(p+'.meta',encoding='utf-8',errors='ignore').read(),re.M); return m.group(1)
SCENE_GUID='6b1f0d2a9c4e4f7a8e3d5c2b1a0f9e8d'
open(scene_path+'.meta','w',newline='\n').write(f"fileFormatVersion: 2\nguid: {SCENE_GUID}\nDefaultImporter:\n  externalObjects: {{}}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
# índice guid -> caminho
g2p={}
for dp,dn,fn in os.walk(A):
    for f in fn:
        if f.endswith('.meta'):
            p=os.path.join(dp,f)
            m=re.search(r'^guid: ([0-9a-f]{32})',open(p,encoding='utf-8',errors='ignore').read(),re.M)
            if m: g2p[m.group(1)]=p[:-5]
# shaders: stub -> real
def urp(rel): return meta_guid(os.path.join(URPDIR,'Shaders',rel))
REAL={'Universal Render Pipeline/Lit':urp('Lit.shader'),'Universal Render Pipeline/Simple Lit':urp('SimpleLit.shader'),
      'Universal Render Pipeline/Unlit':urp('Unlit.shader'),'Universal Render Pipeline/Particles/Unlit':urp('Particles/ParticlesUnlit.shader')}
stub={}
for g,p in g2p.items():
    if p.endswith('.shader'):
        m=re.search(r'^Shader "([^"]+)"',open(p,encoding='utf-8',errors='ignore').read(),re.M)
        if m: stub[g]=m.group(1)
rx=re.compile(r'guid: ([0-9a-f]{32})')
done=set(); q=[scene_path]; copied={}; used_stub=collections.Counter(); missing=collections.Counter()
while q:
    p=q.pop()
    if p in done: continue
    done.add(p)
    with open(p,'rb') as fh:
        if not fh.read(5)==b'%YAML': continue
    txt=open(p,encoding='utf-8',errors='ignore').read()
    for g in set(rx.findall(txt)):
        if g in stub: used_stub[stub[g]]+=1; continue
        if g not in g2p: missing[g]+=1; continue
        src=g2p[g]
        if src.endswith('.unity'): continue
        rel=os.path.relpath(src,A)
        dst=os.path.join(OUT,rel)
        if g not in copied:
            os.makedirs(os.path.dirname(dst),exist_ok=True)
            shutil.copy2(src,dst); shutil.copy2(src+'.meta',dst+'.meta'); copied[g]=dst
            q.append(dst)
# remapeia shaders nos materiais copiados
other_stub=collections.Counter()
for g,dst in copied.items():
    if not dst.endswith('.mat'): continue
    t=open(dst,encoding='utf-8',newline='').read()
    m=re.search(r'm_Shader: \{fileID: (-?\d+), guid: (\w+), type: (\d)\}',t)
    if not m: continue
    sg=m.group(2)
    if sg in stub:
        name=stub[sg]
        if name in REAL:
            t=t.replace(m.group(0),'m_Shader: {fileID: 4800000, guid: %s, type: 3}'%REAL[name])
        else:
            other_stub[name]+=1
            own={'Atlas/Mar/Mar Realista Mobile':'3c7e1a5b9d2f4e6a8b0c1d2e3f4a5b6c','Atlas/Mar/Espuma na Areia Mobile':'4d8f2b6c0e3a5f7b9c1d2e3f4a5b6c7d'}
            t=t.replace(m.group(0),'m_Shader: {fileID: 4800000, guid: %s, type: 3}'%own.get(name,REAL['Universal Render Pipeline/Lit']))
        open(dst,'w',encoding='utf-8',newline='').write(t)
tot=collections.Counter(); cnt=collections.Counter()
for g,d in copied.items():
    top=os.path.relpath(d,OUT).split(os.sep)[0]; tot[top]+=os.path.getsize(d); cnt[top]+=1
for k in sorted(tot,key=lambda k:-tot[k]): print(f"{k:22s}{cnt[k]:6d}{tot[k]/1e6:9.1f} MB")
print('TOTAL MB',sum(tot.values())/1e6,'files',len(copied),'MB removed',dropped_mb)
print('stubs used',dict(used_stub)); print('non-URP stubs replaced by Lit',dict(other_stub)); print('missing',missing.most_common(5))
