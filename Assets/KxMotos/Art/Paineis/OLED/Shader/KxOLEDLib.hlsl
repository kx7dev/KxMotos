// KxMotos — biblioteca do painel OLED: tudo é desenhado no fragmento, em milímetros reais da tela (UV da malha),
// com campos de distância (SDF) e anti-serrilhado pela derivada de tela. Não há textura de interface: os
// elementos ficam nítidos em qualquer distância, ângulo e resolução. Só o texto usa um atlas SDF (KxOLEDFonte).
#ifndef KX_OLED_LIB_INCLUDED
#define KX_OLED_LIB_INCLUDED

#include "KxOLEDFonte.hlsl"

TEXTURE2D(_KxFonte); SAMPLER(sampler_KxFonte);

// ------------------------------------------------------------------ dados da moto (KxPainelOLED.cs)
struct KxDados
{
    float vel, rpm, corte, marcha;          // km/h (mostrada), rpm (suave), corte de giro, marcha (0 N, -1 R, -2 D)
    float comb, temp, odo, trip;            // fração do tanque, °C do motor, km, km
    float hora, minuto, energia, tLiga;     // relógio do jogo, 0..1 ligado, s desde a ignição (-s = desligando)
    float piscaE, piscaD, alto, abs;        // lâmpadas (já piscando), farol alto, luz do ABS
    float tc, corteAtivo, modo, tcNivel;    // controle de tração atuando 0..1, injeção cortando, modo, nível
    float incl, grau, gas, freio;           // inclinação °, grau °, acelerador e freio 0..1
    float kmL, autonomia, shift, brilho;    // consumo médio, km restantes, shift light 0..1, brilho
    float inclMaxE, inclMaxD, tempo, alertas;
    float m1, m2, instantaneo, medio;       // computador de bordo (CG 160): mostradores escolhidos e km/L (-1 = sem dado)
    float tripA, tripB, ajuste, desdeZerar, hora12, minuto12;
    float lenta, bateria, rpmPico, neutro;  // marcha lenta, V, rpm máximo do instante, ponto morto
};

// ------------------------------------------------------------------ estado por pixel
static float kAA = .05;     // mm por pixel na tela (≈ largura do anti-serrilhado)

float3 Cor(uint hex)        // sRGB 0xRRGGBB → linear
{
    float3 c = float3((hex >> 16) & 255, (hex >> 8) & 255, hex & 255) / 255.0;
    return c * (c * (c * .305306011 + .682171111) + .012522878);
}
float Cob(float d) { return saturate(.5 - d / kAA); }                  // distância (mm, negativa dentro) → cobertura
float CobS(float d, float suave) { return saturate(.5 - d / max(kAA, suave)); }
void Pinta(inout float3 c, float3 cor, float a) { c = lerp(c, cor, saturate(a)); }
void Soma(inout float3 c, float3 cor, float a) { c += cor * saturate(a); }

// ------------------------------------------------------------------ formas
float2 Gira(float2 p, float graus) { float s, co; sincos(radians(graus), s, co); return float2(co * p.x + s * p.y, -s * p.x + co * p.y); }
float dCaixa(float2 p, float2 c, float2 meia, float r)
{
    float2 q = abs(p - c) - meia + r;
    return length(max(q, 0)) + min(max(q.x, q.y), 0) - r;
}
float dCirculo(float2 p, float2 c, float r) { return length(p - c) - r; }
float dAnel(float2 p, float2 c, float r, float esp) { return abs(length(p - c) - r) - esp * .5; }
float dSeg(float2 p, float2 a, float2 b, float esp)
{
    float2 pa = p - a, ba = b - a; float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - esp * .5;
}
float dTri(float2 p, float2 a, float2 b, float2 c)      // iq
{
    float2 e0 = b - a, e1 = c - b, e2 = a - c, v0 = p - a, v1 = p - b, v2 = p - c;
    float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
    float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
    float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
    float s = sign(e0.x * e2.y - e0.y * e2.x);
    float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                       float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                       float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
    return -sqrt(d.x) * sign(d.y);
}

// arco: a0 = ângulo inicial, a1 = final (graus, 0 = direita, anti-horário; a1 < a0 = sentido horário).
// Devolve a distância da faixa (raio r, espessura esp) e t = posição 0..1 ao longo do arco.
float dArco(float2 p, float2 c, float r, float esp, float a0, float a1, out float t)
{
    float2 q = p - c; float ang = degrees(atan2(q.y, q.x));
    float sentido = a1 >= a0 ? 1 : -1, varre = abs(a1 - a0);
    float rel = fmod((ang - a0) * sentido + 720.0, 360.0);
    t = rel / max(varre, 1e-3);
    float radial = abs(length(q) - r) - esp * .5;
    float fora = rel > varre ? min(rel - varre, 360.0 - rel) * .0174533 * r : 0;
    if (rel > varre) t = (rel - varre) < (360.0 - rel) ? 1 + (rel - varre) / varre : -(360.0 - rel) / varre;
    return max(radial, fora);
}
// recorta segmentos num trecho 0..1 (n segmentos, folga 0..1 do segmento, comprimento total em mm)
float dSegmentos(float t, float n, float folga, float comprimento)
{
    float f = frac(t * n);
    return (abs(f - .5) - .5 * (1 - folga)) * comprimento / n;
}
float2 NoArco(float2 c, float r, float ang) { float s, co; sincos(radians(ang), s, co); return c + r * float2(co, s); }

// ------------------------------------------------------------------ texto (atlas SDF)
uint Ch(uint4 s, uint i) { uint w = i < 4 ? s.x : i < 8 ? s.y : i < 12 ? s.z : s.w; return (w >> ((i & 3) * 8)) & 255; }
float Avanco(uint ch, uint fonte) { return kxfAvanco[min(max((int)ch - 32, 0), 94) + fonte * KXF_N_ASCII]; }

// distância (em "em", positiva fora) ao glifo da célula idx; q em em a partir da origem do glifo na linha de base
float Glifo(float2 q, int idx, float lod)
{
    float2 px = float2(KXF_PADX + q.x * KXF_EM, KXF_BASE - q.y * KXF_EM);
    if (any(px < 1.0) || any(px > KXF_CEL - 1.0)) return 1.0;
    uint ui = (uint)idx;
    float2 cel = float2(ui % (uint)KXF_COLS, ui / (uint)KXF_COLS) * KXF_CEL;
    float2 uv = (cel + px) / KXF_ATLAS; uv.y = 1 - uv.y;
    float s = SAMPLE_TEXTURE2D_LOD(_KxFonte, sampler_KxFonte, uv, lod).r;
    return (.5 - s) * 2.0 * KXF_SPREAD / KXF_EM;
}
float LodTexto(float em) { return max(0, log2(max(kAA / em * KXF_EM, 1e-3)) - .35); }

float TextoLargura(uint4 s, uint n, uint fonte) { float w = 0; for (uint i = 0; i < n; i++) w += Avanco(Ch(s, i), fonte); return w; }

// texto: pos = ponto de referência na linha de base; alinh 0 esquerda, .5 centro, 1 direita; em = tamanho em mm;
// peso > 0 engrossa (em "em"). Devolve a cobertura 0..1.
float Texto(float2 p, float2 pos, float em, uint4 s, uint n, uint fonte, float alinh, float peso)
{
    float w = TextoLargura(s, n, fonte);
    float2 q = (p - pos) / em; q.x += w * alinh;
    if (q.y < -.32 || q.y > .92 || q.x < -.25 || q.x > w + .25) return 0;
    float lod = LodTexto(em), x = 0, d = 1;
    for (uint i = 0; i < n; i++)
    {
        uint c = Ch(s, i); float a = Avanco(c, fonte);
        if (c != 32 && q.x > x - .3 && q.x < x + a + .3) d = min(d, Glifo(q - float2(x, 0), (int)fonte * KXF_N_ASCII + (int)c - 32, lod));
        x += a;
    }
    return Cob((d - peso) * em);
}
#define TXT(p, pos, em, S, fonte, alinh, peso) Texto(p, pos, em, S, fonte, alinh, peso)

float LarguraDigito(uint fonte) { return fonte == 0 ? KXF_DIGITO0 : KXF_DIGITO1; }

// número inteiro com algarismos de largura fixa (não "pula" enquanto conta); minDig = algarismos mínimos (zeros à esquerda)
float Numero(float2 p, float2 pos, float em, float valor, uint minDig, uint fonte, float alinh, float peso)
{
    uint v = (uint)max(0, round(valor));
    uint nd = 1, t = v; [loop] while (t >= 10 && nd < 7) { t /= 10; nd++; }
    nd = max(nd, minDig);
    float dw = LarguraDigito(fonte), w = nd * dw;
    float2 q = (p - pos) / em; q.x += w * alinh;
    if (q.y < -.32 || q.y > .92 || q.x < -.25 || q.x > w + .25) return 0;
    float lod = LodTexto(em), d = 1;
    int i0 = (int)floor(q.x / dw);
    [unroll] for (int k = -1; k <= 1; k++)
    {
        int i = i0 + k; if (i < 0 || i >= (int)nd) continue;
        uint pot = 1; for (uint j = 0; j < nd - 1 - (uint)i; j++) pot *= 10;
        uint dig = (v / pot) % 10;
        float a = Avanco(48 + dig, fonte);
        d = min(d, Glifo(q - float2(i * dw + (dw - a) * .5, 0), (int)fonte * KXF_N_ASCII + 16 + (int)dig, lod));
    }
    return Cob((d - peso) * em);
}
// número com casas decimais (ex.: 12.4): a vírgula vira ponto, como nos painéis
float NumeroDec(float2 p, float2 pos, float em, float valor, uint casas, uint fonte, float alinh, float peso)
{
    float m = casas == 1 ? 10 : 100;
    float vInt = floor(max(valor, 0) + .5 / m), vDec = floor(frac(max(valor, 0) + .5 / m) * m);
    float dw = LarguraDigito(fonte), ponto = Avanco(46, fonte);
    uint nd = 1; float t = vInt; [loop] while (t >= 10 && nd < 7) { t = floor(t / 10); nd++; }
    float w = (nd + casas) * dw + ponto;
    float2 o = pos - float2(w * alinh * em, 0);
    float a = Numero(p, o, em, vInt, 1, fonte, 0, peso);
    a = max(a, Texto(p, o + float2(nd * dw * em, 0), em, uint4(46, 0, 0, 0), 1, fonte, 0, peso));
    a = max(a, Numero(p, o + float2((nd * dw + ponto) * em, 0), em, vDec, casas, fonte, 0, peso));
    return a;
}
// hh:mm
float Relogio(float2 p, float2 pos, float em, float hora, float minuto, uint fonte, float alinh, float peso, float doisPontos)
{
    float dw = LarguraDigito(fonte), dp = Avanco(58, fonte);
    float w = 4 * dw + dp;
    float2 o = pos - float2(w * alinh * em, 0);
    float a = Numero(p, o, em, hora, 2, fonte, 0, peso);
    a = max(a, Texto(p, o + float2(2 * dw * em, 0), em, uint4(58, 0, 0, 0), 1, fonte, 0, peso) * doisPontos);
    a = max(a, Numero(p, o + float2((2 * dw + dp) * em, 0), em, minuto, 2, fonte, 0, peso));
    return a;
}

// ícone (Material Icons, IC_*): c = centro, tam = tamanho do quadrado em mm
float Icone(float2 p, float2 c, float tam, int id, float peso)
{
    float2 q = (p - c) / tam;
    if (any(abs(q) > .62)) return 0;
    float2 px = KXF_CEL * .5 + float2(q.x, -q.y) * KXF_ICONE_EM;
    uint idx = (uint)(KXF_ICONE_BASE + id);
    float2 cel = float2(idx % (uint)KXF_COLS, idx / (uint)KXF_COLS) * KXF_CEL;
    float2 uv = (cel + px) / KXF_ATLAS; uv.y = 1 - uv.y;
    float lod = max(0, log2(max(kAA / tam * KXF_ICONE_EM, 1e-3)) - .35);
    float s = SAMPLE_TEXTURE2D_LOD(_KxFonte, sampler_KxFonte, uv, lod).r;
    float d = (.5 - s) * 2.0 * KXF_SPREAD / KXF_ICONE_EM;
    return Cob((d - peso) * tam);
}

// ------------------------------------------------------------------ espias (símbolos ISO desenhados)
float dSeta(float2 p, float2 c, float tam, float lado)     // lado -1 esquerda, +1 direita
{
    float2 q = (p - c) / tam; q.x *= lado;
    float cabeca = dTri(q, float2(.5, 0), float2(.02, .42), float2(.02, -.42));
    float haste = dCaixa(q, float2(-.2, 0), float2(.26, .15), .02);
    return min(cabeca, haste) * tam;
}
float dFarolAlto(float2 p, float2 c, float tam)
{
    float2 q = (p - c) / tam;
    float d = max(dCirculo(q, float2(.12, 0), .34), -q.x + .1);
    d = min(d, dCaixa(q, float2(.12, 0), float2(.02, .34), 0));
    float raios = 1;
    [unroll] for (int i = 0; i < 4; i++) raios = min(raios, dCaixa(q, float2(-.3, -.26 + i * .175), float2(.17, .04), .02));
    return min(abs(d) - .055, raios) * tam;
}
float dMotorCheck(float2 p, float2 c, float tam)          // contorno de motor (injeção)
{
    float2 q = (p - c) / tam;
    float d = dCaixa(q, float2(0, -.04), float2(.3, .22), .03);
    d = min(d, dCaixa(q, float2(-.02, .26), float2(.12, .05), .01));
    d = min(d, dCaixa(q, float2(.4, -.04), float2(.09, .1), .01));
    d = min(d, dCaixa(q, float2(-.38, -.04), float2(.07, .07), .01));
    return (abs(d) - .045) * tam;
}
float EspiaABS(float2 p, float2 c, float tam, float peso)
{
    float2 q = p - c;
    float d = dAnel(q, 0, tam * .36, tam * .07);
    float t; d = min(d, dArco(q, 0, tam * .5, tam * .07, 140, 220, t)); d = min(d, dArco(q, 0, tam * .5, tam * .07, 40, -40, t));
    float a = Cob(d);
    return max(a, Texto(p, c - float2(0, tam * .13), tam * .34, uint4(0x534241, 0, 0, 0), 3, 0, .5, peso));
}

// ------------------------------------------------------------------ utilidades de animação
float Pisca(float tempo, float hz) { return step(.5, frac(tempo * hz)); }
float Suave(float a, float b, float x) { return smoothstep(a, b, x); }

#endif
