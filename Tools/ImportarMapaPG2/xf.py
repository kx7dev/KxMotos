import re,math
def qmul(a,b):
    ax,ay,az,aw=a;bx,by,bz,bw=b
    return (aw*bx+ax*bw+ay*bz-az*by, aw*by-ax*bz+ay*bw+az*bx, aw*bz+ax*by-ay*bx+az*bw, aw*bw-ax*bx-ay*by-az*bz)
def qrot(q,v):
    x,y,z,w=q; vx,vy,vz=v
    # v' = q*v*q^-1
    ix= w*vx + y*vz - z*vy; iy= w*vy + z*vx - x*vz; iz= w*vz + x*vy - y*vx; iw=-x*vx - y*vy - z*vz
    return (ix*w + iw*-x + iy*-z - iz*-y, iy*w + iw*-y + iz*-x - ix*-z, iz*w + iw*-z + ix*-y - iy*-x)
def vec(b,key):
    m=re.search(r'\n  '+key+r': \{x: ([-\deE.+]+), y: ([-\deE.+]+), z: ([-\deE.+]+)(?:, w: ([-\deE.+]+))?\}',b)
    if not m: return None
    return tuple(float(g) for g in m.groups() if g is not None)
class World:
    def __init__(s,S): s.S=S; s.c={}
    def get(s,t):
        if t in s.c: return s.c[t]
        b=s.S.body(t)
        lp=vec(b,'m_LocalPosition') or (0,0,0); lr=vec(b,'m_LocalRotation') or (0,0,0,1); ls=vec(b,'m_LocalScale') or (1,1,1)
        f=s.S.father.get(t,'0')
        if f=='0' or f not in s.S.docs: r=(lp,lr,ls)
        else:
            pp,pr,ps=s.get(f)
            sp=(lp[0]*ps[0],lp[1]*ps[1],lp[2]*ps[2]); rp=qrot(pr,sp)
            r=((pp[0]+rp[0],pp[1]+rp[1],pp[2]+rp[2]),qmul(pr,lr),(ps[0]*ls[0],ps[1]*ls[1],ps[2]*ls[2]))
        s.c[t]=r; return r
def fwd(q): return qrot(q,(0,0,1))
def yaw(q):
    f=fwd(q); return math.degrees(math.atan2(f[0],f[2]))
