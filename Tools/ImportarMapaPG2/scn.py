import re,collections
HDR=re.compile(r'^--- !u!(\d+) &(-?\d+)( stripped)?[ \t]*$',re.M)
class Scene:
    def __init__(s,path):
        s.src=open(path,encoding='utf-8',newline='').read()
        ms=list(HDR.finditer(s.src))
        s.header=s.src[:ms[0].start()]
        s.docs=collections.OrderedDict()
        for i,m in enumerate(ms):
            end=ms[i+1].start() if i+1<len(ms) else len(s.src)
            s.docs[m.group(2)]=[int(m.group(1)),s.src[m.start():end]]
        s.go={};s.comp_of=collections.defaultdict(list);s.father={};s.go_tf={}
        for fid,(c,b) in s.docs.items():
            if c==1:
                n=re.search(r'\n  m_Name: (.*)',b); s.go[fid]=n.group(1).strip() if n else ''
            else:
                m=re.search(r'\n  m_GameObject: \{fileID: (-?\d+)\}',b)
                if m: s.comp_of[m.group(1)].append(fid)
            if c in (4,224):
                f=re.search(r'\n  m_Father: \{fileID: (-?\d+)\}',b)
                s.father[fid]=f.group(1) if f else '0'
                g=re.search(r'\n  m_GameObject: \{fileID: (-?\d+)\}',b)
                if g: s.go_tf[g.group(1)]=fid
        s.tf_go={v:k for k,v in s.go_tf.items()}
        s.children=collections.defaultdict(list)
        for t,f in s.father.items(): s.children[f].append(t)
    def roots(s): return s.children.get('0',[])
    def name_tf(s,t): return s.go.get(s.tf_go.get(t),'?')
    def subtree(s,t):
        out=[];st=[t]
        while st:
            x=st.pop(); out.append(x); st+=s.children.get(x,[])
        return out
    def path(s,t):
        p=[]
        while t and t!='0': p.append(s.name_tf(t)); t=s.father.get(t,'0')
        return '/'.join(reversed(p))
    def body(s,fid): return s.docs[fid][1]
    def ctype(s,fid): return s.docs[fid][0]
