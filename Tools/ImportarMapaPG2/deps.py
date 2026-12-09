import os,re,sys,json,collections
root=sys.argv[1]; start=sys.argv[2]
A=os.path.join(root,'Assets')
g2p={}
for dp,dn,fn in os.walk(A):
    for f in fn:
        if f.endswith('.meta'):
            p=os.path.join(dp,f)
            with open(p,'r',errors='ignore') as fh:
                m=re.search(r'^guid: ([0-9a-f]{32})',fh.read(),re.M)
            if m: g2p[m.group(1)]=p[:-5]
rx=re.compile(rb'guid: ([0-9a-f]{32})')
seen={}; missing=collections.Counter(); q=[start]; done=set()
while q:
    p=q.pop()
    if p in done: continue
    done.add(p)
    try:
        with open(p,'rb') as fh: head=fh.read(64)
    except Exception: continue
    if not head.startswith(b'%YAML'): continue
    data=open(p,'rb').read()
    for g in set(rx.findall(data)):
        g=g.decode()
        if g in g2p:
            if g2p[g] not in done: q.append(g2p[g])
            seen[g]=g2p[g]
        else: missing[g]+=data.count(g.encode())
tot=collections.Counter(); cnt=collections.Counter()
for g,p in seen.items():
    rel=os.path.relpath(p,A); top=rel.split(os.sep)[0]
    s=os.path.getsize(p) if os.path.isfile(p) else 0
    tot[top]+=s; cnt[top]+=1
for k in sorted(tot,key=lambda k:-tot[k]): print(f"{k:28s} {cnt[k]:6d} {tot[k]/1e6:9.1f} MB")
print('TOTAL',sum(tot.values())/1e6,'MB', len(seen),'assets')
print('missing guids',len(missing)); 
for g,c in missing.most_common(30): print(g,c)
json.dump(seen,open(sys.argv[3],'w'),indent=0)
