import io, math, os, glob, re
import cairosvg
from PIL import Image, ImageDraw, ImageFilter, ImageChops
SVG='/tmp/icons3/svg'; OUT='/tmp/hudgen/out'
# ---------- ícones SVG -> PNG 256 (brancos; pedais coloridos)
for f in sorted(glob.glob(SVG+'/*.svg')):
    name=os.path.basename(f)[:-4]
    s=open(f).read()
    if 'viewBox="0 -960' in s:   # Material Symbols: sem cor -> branco
        s=s.replace('<svg ','<svg fill="#ffffff" ',1)
    if name.startswith('pedal'):
        m=re.search(r'viewBox="0 0 ([\d.]+) ([\d.]+)"',s); w,h=float(m[1]),float(m[2])
        k=4; png=cairosvg.svg2png(bytestring=s.encode(),output_width=int(w*k),output_height=int(h*k))
    else:
        png=cairosvg.svg2png(bytestring=s.encode(),output_width=256,output_height=256)
    open(f'{OUT}/Icones/{name}.png','wb').write(png)

# ---------- helpers
def rounded(pts, r, steps=10):
    out=[]; n=len(pts)
    for i in range(n):
        p0,p1,p2=pts[i-1],pts[i],pts[(i+1)%n]
        def unit(a,b):
            dx,dy=b[0]-a[0],b[1]-a[1]; L=math.hypot(dx,dy); return dx/L,dy/L,L
        ux,uy,L1=unit(p1,p0); vx,vy,L2=unit(p1,p2)
        rr=min(r,L1/2.2,L2/2.2)
        a=(p1[0]+ux*rr,p1[1]+uy*rr); b=(p1[0]+vx*rr,p1[1]+vy*rr)
        for s in range(steps+1):
            t=s/steps
            x=(1-t)**2*a[0]+2*(1-t)*t*p1[0]+t*t*b[0]
            y=(1-t)**2*a[1]+2*(1-t)*t*p1[1]+t*t*b[1]
            out.append((x,y))
    return out

def layer(size): return Image.new('L',size,0)

def glow_shape(W,H,S,polys,fill_rgba,line_rgb,line_w,glow_r,strength_fn=None,ss=4):
    """polys em unidades de tela (y para cima, origem no canto inferior esquerdo da imagem)."""
    BW,BH=W*S*ss,H*S*ss
    fillm=layer((BW,BH)); linem=layer((BW,BH))
    df=ImageDraw.Draw(fillm); dl=ImageDraw.Draw(linem)
    for poly in polys:
        P=[(x*S*ss,(H-y)*S*ss) for x,y in poly]
        df.polygon(P,fill=255)
        dl.line(P+[P[0],P[1]],fill=255,width=int(line_w*S*ss),joint='curve')
    fillm=fillm.resize((W*S,H*S),Image.LANCZOS); linem=linem.resize((W*S,H*S),Image.LANCZOS)
    if strength_fn:
        g=Image.new('L',(W*S,H*S)); px=g.load()
        for yy in range(H*S):
            for xx in range(W*S):
                px[xx,yy]=int(255*strength_fn(xx/S,H-yy/S))
        linem=ImageChops.multiply(linem,g)
    glow=linem.filter(ImageFilter.GaussianBlur(glow_r*S))
    img=Image.new('RGBA',(W*S,H*S),(0,0,0,0))
    # preenchimento translúcido com degradê vertical
    fr,fg,fb,fa0,fa1=fill_rgba
    grad=Image.linear_gradient('L').resize((W*S,H*S))  # 0 em cima ->255 embaixo
    alpha=ImageChops.multiply(fillm,grad.point(lambda v:int(fa0+(fa1-fa0)*v/255)))
    img=Image.composite(Image.new('RGBA',img.size,(fr,fg,fb,255)),img,alpha)
    img.putalpha(ImageChops.lighter(img.getchannel('A'),alpha))
    def add(mask,rgb,k):
        m=mask.point(lambda v:min(255,int(v*k)))
        top=Image.new('RGBA',img.size,rgb+(0,)); top.putalpha(m)
        return Image.alpha_composite(img,top)
    img=add(glow,tuple(int(c*0.8) for c in line_rgb),1.6)
    img=add(linem,line_rgb,1.0)
    # núcleo mais claro da linha
    core=linem.filter(ImageFilter.MinFilter(3)) if line_w*S>3 else linem
    img=add(core,(190,225,255),0.35)
    return img

# ---------- painel do velocímetro (780 x 120 unidades, origem: x=-390, y=-10)
W,H,S=780,124,2
ox,oy=390,12
def toimg(pts): return [(x+ox,y+oy) for x,y in pts]
left=[(-358,2),(-290,76),(-164,76),(-206,2)]
right=[(-x,y) for x,y in reversed(left)]
polys=[rounded(toimg(left),11),rounded(toimg(right),11)]
def strength(x,y):
    X=abs(x-ox); Y=y-oy
    outer=max(0,min(1,(X-175)/170))
    bottom=1-max(0,min(1,Y/70))
    return min(1,0.30+0.55*outer+0.45*bottom)
panel=glow_shape(W,H,S,polys,(7,11,20,150,190),(45,150,255),2.4,5,strength)
# sombra suave atrás do número/arco, para leitura em fundo claro
sh=Image.new('L',panel.size,0); d=ImageDraw.Draw(sh)
cx,cy=(0+ox)*S,(H-(48+oy))*S
d.ellipse([cx-150*S,cy-62*S,cx+150*S,cy+62*S],fill=95)
sh=sh.filter(ImageFilter.GaussianBlur(26*S))
shadow=Image.new('RGBA',panel.size,(4,6,12,0)); shadow.putalpha(sh)
panel=Image.alpha_composite(shadow,panel)
panel.save(OUT+'/painel_velocimetro.png')

# ---------- caixa da marcha (56x56 dentro de 80x80)
box=[(12,12),(68,12),(68,68),(12,68)]
gear=glow_shape(80,80,3,[rounded(box,11)],(4,12,30,200,215),(45,150,255),2.6,4)
gear.save(OUT+'/caixa_marcha.png')

# ---------- segmento do arco (16x22, cantos levemente arredondados, um pouco em cunha)
w,h,k=16,22,8
m=Image.new('L',(w*k,h*k),0); d=ImageDraw.Draw(m)
seg=[(1,1),(15,1),(13.6,21),(2.4,21)]
d.polygon([(x*k,y*k) for x,y in rounded(seg,2.6)],fill=255)
m=m.resize((w*4,h*4),Image.LANCZOS)
s_img=Image.new('RGBA',m.size,(255,255,255,0)); s_img.putalpha(m)
# leve brilho no topo
s_img.save(OUT+'/segmento.png')

# ---------- botão redondo de vidro (512)
N=512; k=2
big=N*k
mask=Image.new('L',(big,big),0); ImageDraw.Draw(mask).ellipse([4*k,4*k,big-4*k,big-4*k],fill=255)
ring=Image.new('L',(big,big),0); dr=ImageDraw.Draw(ring)
dr.ellipse([4*k,4*k,big-4*k,big-4*k],fill=255); dr.ellipse([18*k,18*k,big-18*k,big-18*k],fill=0)
inner=Image.new('L',(big,big),0); di=ImageDraw.Draw(inner)
di.ellipse([20*k,20*k,big-20*k,big-20*k],fill=255); di.ellipse([24*k,24*k,big-24*k,big-24*k],fill=0)
mask,ring,inner=[x.resize((N,N),Image.LANCZOS) for x in (mask,ring,inner)]
grad=Image.linear_gradient('L').resize((N,N))
base=Image.new('RGBA',(N,N),(0,0,0,0))
fillA=ImageChops.multiply(mask,grad.point(lambda v:int(95+60*v/255)))
body=Image.new('RGBA',(N,N),(10,16,28,255)); body.putalpha(fillA)
img=Image.alpha_composite(base,body)
hl=Image.new('RGBA',(N,N),(255,255,255,0))
hla=ImageChops.multiply(mask,grad.point(lambda v:int(max(0,40-v*0.5))))
hl.putalpha(hla); img=Image.alpha_composite(img,hl)
rg=Image.new('RGBA',(N,N),(235,242,255,0)); rg.putalpha(ring.point(lambda v:int(v*0.78))); img=Image.alpha_composite(img,rg)
ig=Image.new('RGBA',(N,N),(255,255,255,0)); ig.putalpha(inner.point(lambda v:int(v*0.12))); img=Image.alpha_composite(img,ig)
img.save(OUT+'/botao_vidro.png')
print('ok')
