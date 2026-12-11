// KxMotos — primitivas dos conjuntos ópticos. Tudo em MILÍMETROS no espaço da lâmpada: x = direita da moto (ou "para
// fora" nos pares), y = cima, z = para fora da lâmpada; a origem é o centro da lente na face mais externa.
#ifndef KX_OPTICA_LIB
#define KX_OPTICA_LIB

// materiais do interior
#define M_PRETO   1.   // plástico preto fosco (carcaça)
#define M_CINZA   2.   // acabamento acetinado (moldura interna)
#define M_CROMO   3.   // refletor metalizado
#define M_LEDB    4.   // LED branco do farol baixo (fósforo amarelo quando apagado)
#define M_LEDA    5.   // LED branco do farol alto
#define M_GUIA    6.   // guia de luz branco (posição / DRL)
#define M_AMBAR   7.   // LED âmbar (seta)
#define M_VERM    8.   // LED vermelho da lanterna (posição)
#define M_FREIO   9.   // LED vermelho do freio
#define M_BULBO   10.  // vidro da lâmpada (filamento dentro)
#define M_LENTEB  11.  // lente condensadora na frente do LED do farol baixo
#define M_LENTEA  12.  // idem farol alto
#define M_GVERM   13.  // guia de luz vermelho (lanterna; no freio acende mais)
#define M_GAMBAR  14.  // guia de luz âmbar (seta)
#define M_PRISMA  15.  // refletor passivo (catadióptrico)
#define M_PLACA   16.  // placa de circuito dos LEDs (branca)
#define M_METAL   17.  // base da lâmpada / dissipador

#define M_FRISO   18.  // friso colorido translúcido (X da MV Agusta)

#define M_LEDC    19.  // LED branco do módulo de curva
#define M_GAZUL   20.  // luz de posição em plástico azulado (abas da CB500X)
#define M_PFREIO  21.  // painel que só acende no freio
#define M_LENTED  22.  // projetor único de baixo e alto (kit da oficina)

static float3 kFoco;      // do ponto até o LED do copo refletor (espaço da lâmpada), preenchido pelo KxMapa
static float kReg;        // canal do copo refletor deste ponto: 0 = baixo, 1 = alto, 2 = curva
static float4 kL0, kL1;   // superfície da lente ajustada pela ferramenta: z(x,y)
float Lente(float2 p)
{
    float x = kL1.w > .5 ? abs(p.x) : p.x, y = p.y;
    return kL0.x + kL0.y * x + kL0.z * y + kL0.w * x * x + kL1.x * x * y + kL1.y * y * y + kL1.z * x * x * x;
}

void U(inout float2 r, float d, float m) { if (d < r.x) r = float2(d, m); }
float Caixa(float3 p, float3 b, float r) { float3 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, max(q.y, q.z)), 0) - r; }
float Caixa2(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0)) + min(max(q.x, q.y), 0) - r; }
float CilZ(float3 p, float r, float h) { float2 d = float2(length(p.xy) - r, abs(p.z) - h); return min(max(d.x, d.y), 0) + length(max(d, 0)); }
float Seg2(float2 p, float2 a, float2 b) { float2 pa = p - a, ba = b - a; return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba))); }
float Seg3(float3 p, float3 a, float3 b) { float3 pa = p - a, ba = b - a; return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba))); }
// faixa (guia de luz) que acompanha a lente: d2 = distância no plano até o eixo da faixa; topo a "prof" mm da lente
float Faixa(float3 p, float d2, float meia, float prof, float alt)
{
    float2 q = abs(float2(d2, p.z - (Lente(p.xy) - prof - alt))) - float2(meia, alt) + 1.2;
    return (length(max(q, 0)) + min(max(q.x, q.y), 0) - 1.2) * .72;
}
// fundo da carcaça a "prof" mm da lente
float Fundo(float3 p, float prof)
{
    float nerv = abs(frac(p.y / 4.6) - .5) * 4.6;                   // nervuras do molde
    return (p.z - (Lente(p.xy) - prof) - .5 * smoothstep(.5, 1.1, nerv)) * .66;
}
// estrias verticais do refletor (espalham o facho para os lados)
float Estria(float x, float passo, float alt) { float u = (frac(x / passo) - .5) * 2; return alt * u * u; }
// paraboloide metalizado: vértice em v, distância focal f (o LED/filamento fica no foco)
float Parab(float3 p, float3 v, float f)
{
    float2 q = p.xy - v.xy; float h = v.z + dot(q, q) / (4 * f);
    return (p.z - h) / sqrt(1 + dot(q, q) / (4 * f * f));
}
// LED: chip de fósforo quadrado sobre a placa, com a base branca em volta
void Led(inout float2 r, float3 p, float3 c, float meia, float mat)
{
    float3 q = p - c;
    U(r, Caixa(q - float3(0, 0, .9), float3(meia, meia, .6), .35), mat);
    U(r, Caixa(q, float3(meia * 1.7, meia * 1.7, .7), .3), M_PLACA);
}
// LED dentro de um copo refletor (lanternas e setas)
void Copo(inout float2 r, float3 p, float3 c, float raio, float prof, float chip, float mat)
{
    float3 q = p - c; float l = length(q.xy);
    float cone = (q.z + prof - max(0, l - chip * 1.6) * prof / max(.1, raio - chip * 1.6)) * .62;
    float borda = max(abs(l - raio) - .7, q.z) ;
    U(r, max(cone, l - raio), M_CROMO);
    U(r, max(borda, -q.z - prof), M_CROMO);
    U(r, Caixa(q + float3(0, 0, prof - .8), float3(chip, chip, .7), .3), mat);
}
#endif
