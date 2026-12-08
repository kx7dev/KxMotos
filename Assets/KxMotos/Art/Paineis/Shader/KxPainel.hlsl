// KxMotos — painel das motos com dados reais, desenhado por cima da arte original do visor.
//
// O material continua sendo o URP Lit da peça (mesma textura, cor, emissão, sombra e reflexo); dentro das áreas
// do visor este código desenha, com antisserrilhado e em qualquer resolução:
//   - números em segmentos de LCD (velocidade, marcha com "N", relógio), com segmentos apagados opcionais;
//   - giro em arco (anel) ou em trilha (linha quebrada de até 8 pontos), com escala não linear por pontos
//     (rpm em milhares -> ângulo), faixa vermelha e modos "pinta", "mantém a arte" ou "acende os traços";
//   - ponteiro de conta-giros (e apagamento do ponteiro impresso na arte);
//   - barra de combustível em segmentos;
//   - até 4 "tampas" de cor lisa que escondem números fixos impressos na arte.
// Tudo é medido em pixels da textura (x para a direita, y para baixo). Um retângulo com x0 > x1 desenha
// espelhado (há atlas com o visor espelhado). Os valores chegam do KxPainelVivo.cs a cada quadro.
//
// _PvValores : x velocidade (km/h), y giro na escala do mostrador (milhares), z marcha (0 = N), w combustível 0..1
// _PvValores2: x hora, y minuto, z (livre), w 1 = painel aceso
// _PvGeral   : x emissão dos elementos, y segmentos apagados (0..1), z inclinação dos dígitos, w espessura
// _PvTexPx   : x,y tamanho da textura em pixels (ou da placa plana criada para peças sem textura)
#ifndef KX_PAINEL_INCLUDED
#define KX_PAINEL_INCLUDED

// ---------------------------------------------------------------- formas básicas
float KxCapsula(float2 p, float2 a, float2 b, float r)
{
    float2 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
    return length(pa - ba * h) - r;
}

float KxCobre(float d, float aa) { return saturate(0.5 - d / aa); }

bool KxTem(float4 r) { return any(r != 0); }

// posição local num retângulo (x0,y0,x1,y1); x0 > x1 espelha na horizontal, y0 > y1 na vertical
// (os dois juntos = visor girado 180° no atlas). Devolve o tamanho em t.
float2 KxLocal(float2 px, float4 r, out float2 t)
{
    t = abs(r.zw - r.xy);
    return float2((px.x - r.x) * (r.z >= r.x ? 1.0 : -1.0), (px.y - r.y) * (r.w >= r.y ? 1.0 : -1.0));
}

bool KxDentro(float2 l, float2 t, float folga) { return all(l >= -folga) && all(l <= t + folga); }

// ---------------------------------------------------------------- dígito de 7 segmentos
// bits: a=1 b=2 c=4 d=8 e=16 f=32 g=64. Códigos: 0..9, 10 = vazio, 11 = "-", 12 = "N" (marcha neutra)
uint KxMascaraDigito(int c)
{
    static const uint tab[12] = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F, 0x00, 0x40 };
    return c >= 0 && c < 12 ? tab[c] : 0x36;   // 12 = N: b c e f (+ diagonal)
}

// q: posição dentro da célula (px, y para baixo); t: tamanho da célula. Devolve (aceso, todos os segmentos).
float2 KxDigito(float2 q, float2 t, int codigo, float esp, float incl, float aa)
{
    q.x -= (t.y - q.y) * incl;                 // itálico: o topo vai para a direita
    float r = max(esp * t.x * 0.5, aa * 0.6);  // meia espessura
    float m = r + t.x * 0.08;
    float L = m, R = t.x - m - incl * t.y * 0.5, T = r + t.y * 0.04, B = t.y - r - t.y * 0.04, M = t.y * 0.5;
    float g = r * 0.7;
    float d[7];
    d[0] = KxCapsula(q, float2(L + g, T), float2(R - g, T), r);
    d[1] = KxCapsula(q, float2(R, T + g), float2(R, M - g), r);
    d[2] = KxCapsula(q, float2(R, M + g), float2(R, B - g), r);
    d[3] = KxCapsula(q, float2(L + g, B), float2(R - g, B), r);
    d[4] = KxCapsula(q, float2(L, M + g), float2(L, B - g), r);
    d[5] = KxCapsula(q, float2(L, T + g), float2(L, M - g), r);
    d[6] = KxCapsula(q, float2(L + g, M), float2(R - g, M), r);
    uint mask = KxMascaraDigito(codigo);
    float on = 0, todos = 0;
    [unroll] for (int i = 0; i < 7; i++)
    {
        float c = KxCobre(d[i], aa);
        todos = max(todos, c);
        if (mask & (1u << i)) on = max(on, c);
    }
    if (codigo == 12) on = max(on, KxCobre(KxCapsula(q, float2(L + g, T + g), float2(R - g, B - g), r), aa));
    return float2(on, todos);
}

// número inteiro alinhado à direita em n células; zeros à esquerda apagados (vazio = -1 mostra só "-")
float2 KxNumero(float2 px, float4 rect, float valor, int n, float esp, float incl, float aa)
{
    float2 t; float2 l = KxLocal(px, rect, t);
    if (!KxDentro(l, t, 2 * aa)) return 0;
    float cw = t.x / n;
    int i = clamp((int)floor(l.x / cw), 0, n - 1);
    float v = max(floor(valor + 0.5), 0);
    float pot = pow(10.0, n - 1 - i);
    int dig = (int)fmod(floor(v / pot), 10.0);
    bool apagado = (i < n - 1) && (v < pot);
    return KxDigito(float2(l.x - i * cw, l.y), float2(cw, t.y), apagado ? 10 : dig, esp, incl, aa);
}

// marcha: 0 = N
float2 KxMarcha(float2 px, float4 rect, float marcha, float esp, float incl, float aa)
{
    float2 t; float2 l = KxLocal(px, rect, t);
    if (!KxDentro(l, t, 2 * aa)) return 0;
    int g = (int)floor(marcha + 0.5);
    return KxDigito(l, t, g <= 0 ? 12 : clamp(g, 1, 9), esp, incl, aa);
}

// relógio HH:MM (hora sem zero à esquerda), dois pontos piscando a cada segundo
float2 KxRelogio(float2 px, float4 rect, float hora, float minuto, float esp, float incl, float aa)
{
    float2 t; float2 l = KxLocal(px, rect, t);
    if (!KxDentro(l, t, 2 * aa)) return 0;
    float cw = t.x / 4.4;
    float x = l.x;
    if (x >= 2 * cw && x < 2.4 * cw)
    {
        float2 c1 = float2(2.2 * cw - (t.y * 0.3) * incl, t.y * 0.32), c2 = float2(2.2 * cw - (t.y * 0.7) * incl, t.y * 0.68);
        float r = max(esp * cw * 0.55, aa);
        float pisca = step(0.5, frac(_Time.y));
        float c = max(KxCobre(length(l - c1) - r, aa), KxCobre(length(l - c2) - r, aa));
        return float2(c * pisca, c);
    }
    int i; float xs;
    if (x < 2 * cw) { i = (int)floor(x / cw); xs = x - i * cw; }
    else { i = 2 + (int)floor((x - 2.4 * cw) / cw); xs = x - 2.4 * cw - (i - 2) * cw; }
    i = clamp(i, 0, 3);
    uint h = (uint)max(hora, 0), m = (uint)max(minuto, 0);
    int dig = i == 0 ? (h >= 10u ? (int)(h / 10u) : 10) : i == 1 ? (int)(h % 10u) : i == 2 ? (int)(m / 10u) : (int)(m % 10u);
    return KxDigito(float2(xs, l.y), float2(cw, t.y), dig, esp, incl, aa);
}

// ---------------------------------------------------------------- escala do giro (pontos k -> ângulo)
// _PvEscA..C guardam até 6 pares (k em milhares, ângulo em graus, 0 = direita, anti-horário); k < 0 = sem ponto
float KxAnguloDeK(float k)
{
    float2 p[6] = { _PvEscA.xy, _PvEscA.zw, _PvEscB.xy, _PvEscB.zw, _PvEscC.xy, _PvEscC.zw };
    float a = p[0].y;
    if (k <= p[0].x) return p[0].y;
    [unroll] for (int i = 1; i < 6; i++)
    {
        if (p[i].x < 0) break;
        if (k <= p[i].x) return lerp(p[i - 1].y, p[i].y, saturate((k - p[i - 1].x) / max(p[i].x - p[i - 1].x, 1e-4)));
        a = p[i].y;
    }
    return a;
}

// ângulo do pixel -> k (devolve -1 fora da escala)
float KxKDeAngulo(float ang)
{
    float2 p[6] = { _PvEscA.xy, _PvEscA.zw, _PvEscB.xy, _PvEscB.zw, _PvEscC.xy, _PvEscC.zw };
    float aMin = 1e5, aMax = -1e5; int n = 1;
    [unroll] for (int i = 0; i < 6; i++) if (i == 0 || p[i].x >= 0) { aMin = min(aMin, p[i].y); aMax = max(aMax, p[i].y); n = i + 1; }
    float a = aMin + fmod(fmod(ang - aMin, 360.0) + 360.0, 360.0);
    if (a > aMax + 0.01) return -1;
    [unroll] for (int j = 1; j < 6; j++)
    {
        if (j >= n) break;
        float a0 = p[j - 1].y, a1 = p[j].y;
        if ((a - a0) * (a - a1) <= 0) return lerp(p[j - 1].x, p[j].x, saturate((a - a0) / (a1 - a0 + (a1 == a0 ? 1e-4 : 0))));
    }
    return -1;
}

// cor do giro num ponto da escala: modo aceso x (0 pinta, 1 mantém a arte, 2 acende só os traços escuros),
// modo apagado y (0 mantém, 1 pinta, 2 escurece o que é vermelho), z passo dos segmentos (0 = contínuo), w início do vermelho
void KxPintarGiro(float kPix, float cobertura, half3 arte, float kVal, inout half3 cor, inout half alfa)
{
    if (kPix < 0 || cobertura <= 0) return;
    float passo = _PvArcoModo.z;
    if (passo > 0 && frac(kPix / passo) > 0.72) cobertura *= 0;   // vão entre os segmentos de LED
    bool aceso = kPix <= kVal;
    if (aceso)
    {
        half3 c = kPix >= _PvArcoModo.w ? _PvArcoCorRed.rgb : _PvArcoCor.rgb;
        if (_PvArcoModo.x < 0.5) { cor = lerp(cor, c, cobertura); alfa = max(alfa, cobertura); }
        else if (_PvArcoModo.x > 1.5)
        {
            half escuro = saturate((0.45 - dot(arte, half3(0.3, 0.59, 0.11))) * 6);
            half a = cobertura * escuro;
            cor = lerp(cor, c, a); alfa = max(alfa, a);
        }
    }
    else
    {
        if (_PvArcoModo.y > 0.5 && _PvArcoModo.y < 1.5) { cor = lerp(cor, _PvArcoOff.rgb, cobertura); alfa = max(alfa, cobertura); }
        else if (_PvArcoModo.y > 1.5)
        {
            // "vermelho" pela proporção do canal (a cor chega em espaço linear: valores pequenos)
            half vermelho = saturate(((arte.r - max(arte.g, arte.b)) / max(arte.r, 0.02) - 0.45) * 3) * saturate(arte.r * 25);
            half a = cobertura * vermelho;
            cor = lerp(cor, arte * 0.12, a); alfa = max(alfa, a);
        }
    }
}

// ---------------------------------------------------------------- composição de todos os elementos
// px: posição em pixels da textura; arte: cor original (albedo); devolve cor e cobertura dos elementos
void KxPainel(float2 px, half3 arte, out half3 cor, out half alfa, out half emite)
{
    cor = arte; alfa = 0; emite = 0;
    float aa = max(max(fwidth(px.x), fwidth(px.y)) * 0.8, 1e-3);
    float esp = _PvGeral.w, incl = _PvGeral.z, fantasma = _PvGeral.y;

    // tampas (escondem números fixos da arte)
    float4 tampas[4] = { _PvTampa1, _PvTampa2, _PvTampa3, _PvTampa4 };
    float4 coresT[4] = { _PvTampaCor1, _PvTampaCor2, _PvTampaCor3, _PvTampaCor4 };
    [unroll] for (int i = 0; i < 4; i++)
    {
        if (!KxTem(tampas[i])) continue;
        float2 t; float2 l = KxLocal(px, tampas[i], t);
        float c = KxCobre(max(max(-l.x, l.x - t.x), max(-l.y, l.y - t.y)), aa);
        cor = lerp(cor, coresT[i].rgb, c); alfa = max(alfa, c);
        emite = max(emite, c * coresT[i].a);
    }

    float kVal = _PvValores.y;

    // giro em arco (anel)
    if (KxTem(_PvArco))
    {
        float2 d = px - _PvArco.xy;
        float r = length(d);
        if (r > _PvArco.z - 2 * aa && r < _PvArco.w + 2 * aa)
        {
            float cob = KxCobre(max(_PvArco.z - r, r - _PvArco.w), aa);
            float ang = degrees(atan2(-d.y, d.x));
            float kPix = KxKDeAngulo(ang);
            half3 antes = cor;
            KxPintarGiro(kPix, cob, arte, kVal, cor, alfa);
            if (any(cor != antes)) emite = max(emite, cob);
        }
    }

    // giro em trilha (linha quebrada)
    if (_PvLinhaP.y > 1.5)
    {
        float2 pts[8] = { _PvLinhaA.xy, _PvLinhaA.zw, _PvLinhaB.xy, _PvLinhaB.zw, _PvLinhaC.xy, _PvLinhaC.zw, _PvLinhaD.xy, _PvLinhaD.zw };
        float ks[8] = { _PvLinhaK0.x, _PvLinhaK0.y, _PvLinhaK0.z, _PvLinhaK0.w, _PvLinhaK1.x, _PvLinhaK1.y, _PvLinhaK1.z, _PvLinhaK1.w };
        int n = (int)_PvLinhaP.y;
        float melhor = 1e5, kPix = -1;
        [unroll] for (int j = 1; j < 8; j++)
        {
            if (j >= n) break;
            float2 pa = px - pts[j - 1], ba = pts[j] - pts[j - 1];
            float h = saturate(dot(pa, ba) / max(dot(ba, ba), 1e-6));
            float dist = length(pa - ba * h);
            if (dist < melhor) { melhor = dist; kPix = lerp(ks[j - 1], ks[j], h); }
        }
        float cob = KxCobre(melhor - _PvLinhaP.x, aa);
        half3 antes = cor;
        KxPintarGiro(kPix, cob, arte, kVal, cor, alfa);
        if (any(cor != antes)) emite = max(emite, cob);
    }

    // ponteiro (e o ponteiro impresso na arte, apagado)
    if (KxTem(_PvPont))
    {
        float2 c = _PvPont.xy;
        if (_PvPontResto.w > 0.5)
        {
            float a0 = radians(_PvPontResto.x);
            float dr = KxCapsula(px, c, c + float2(cos(a0), -sin(a0)) * _PvPontResto.y, _PvPontResto.z);
            float cr = KxCobre(dr, aa);
            cor = lerp(cor, _PvPontRestoCor.rgb, cr); alfa = max(alfa, cr);
        }
        float a = radians(KxAnguloDeK(kVal));
        float2 dir = float2(cos(a), -sin(a));
        float dp = KxCapsula(px, c - dir * _PvPont.z * 0.18, c + dir * _PvPont.z, _PvPont.w);
        float cp = KxCobre(dp, aa);
        cor = lerp(cor, _PvPontCor.rgb, cp); alfa = max(alfa, cp); emite = max(emite, cp);
    }

    // combustível em segmentos: x n segmentos, y vão (fração), z 1 = vertical (enche de baixo para cima)
    if (KxTem(_PvComb))
    {
        float2 t; float2 l = KxLocal(px, _PvComb, t);
        if (KxDentro(l, t, aa))
        {
            float n = max(_PvCombP.x, 1);
            float pos = _PvCombP.z > 0.5 ? 1 - l.y / t.y : l.x / t.x;
            float comp = _PvCombP.z > 0.5 ? t.y : t.x;
            float seg = floor(pos * n), f = frac(pos * n);
            float borda = min(f, 1 - f) * comp / n - _PvCombP.y * comp / n * 0.5;
            float c = KxCobre(-borda, aa) * KxCobre(max(max(-l.x, l.x - t.x), max(-l.y, l.y - t.y)), aa);
            bool aceso = seg < ceil(_PvValores.w * n - 0.001);
            half4 cc = aceso ? _PvCombCor : _PvCombOff;
            if (cc.a > 0) { cor = lerp(cor, cc.rgb, c * cc.a); alfa = max(alfa, c * cc.a); emite = max(emite, c * cc.a); }
        }
    }

    // números
    float2 v;
    if (KxTem(_PvVel)) { v = KxNumero(px, _PvVel, _PvValores.x, 3, esp, incl, aa); float c = max(v.x, v.y * fantasma); cor = lerp(cor, _PvVelCor.rgb, c); alfa = max(alfa, c); emite = max(emite, v.x); }
    if (KxTem(_PvVel2)) { v = KxNumero(px, _PvVel2, _PvValores.x, 3, esp, incl, aa); float c = max(v.x, v.y * fantasma); cor = lerp(cor, _PvVelCor2.rgb, c); alfa = max(alfa, c); emite = max(emite, v.x); }
    if (KxTem(_PvMar)) { v = KxMarcha(px, _PvMar, _PvValores.z, esp, incl, aa); float c = max(v.x, v.y * fantasma); cor = lerp(cor, _PvMarCor.rgb, c); alfa = max(alfa, c); emite = max(emite, v.x); }
    if (KxTem(_PvMar2)) { v = KxMarcha(px, _PvMar2, _PvValores.z, esp, incl, aa); float c = max(v.x, v.y * fantasma); cor = lerp(cor, _PvMarCor2.rgb, c); alfa = max(alfa, c); emite = max(emite, v.x); }
    if (KxTem(_PvRel)) { v = KxRelogio(px, _PvRel, _PvValores2.x, _PvValores2.y, esp, incl, aa); float c = max(v.x, v.y * fantasma); cor = lerp(cor, _PvRelCor.rgb, c); alfa = max(alfa, c); emite = max(emite, v.x); }
}

// posição em pixels do painel pela UV usada para ler a textura
float2 KxPainelPx(float2 uv)
{
    uv = frac(uv);   // há malhas com UV fora de 0..1 (a textura se repete)
    return float2(uv.x, 1 - uv.y) * _PvTexPx.xy;
}

// ---------------------------------------------------------------- passe ForwardLit
#if defined(UNIVERSAL_FORWARD_LIT_PASS_INCLUDED)

void KxPainelFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    SurfaceData surfaceData;
    InitializeStandardLitSurfaceData(input.uv, surfaceData);
    // emissão sempre pela textura/cor (sem depender da palavra-chave _EMISSION, que o build poderia retirar)
    surfaceData.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb * _EmissionColor.rgb;

    if (_PvValores2.w > 0.5)
    {
        // a UV usada para ler a textura (já com escala/deslocamento do material: os .glb invertem o V assim)
        float2 px = KxPainelPx(input.uv);
        half3 cor; half alfa, emite;
        KxPainel(px, surfaceData.albedo, cor, alfa, emite);
        if (alfa > 0)
        {
            surfaceData.albedo = lerp(surfaceData.albedo, cor, alfa);
            surfaceData.emission = lerp(surfaceData.emission, cor * _PvGeral.x, saturate(emite));
            surfaceData.smoothness = lerp(surfaceData.smoothness, 0.85, saturate(emite));   // tela atrás de vidro
            surfaceData.metallic = lerp(surfaceData.metallic, 0, alfa);
        }
    }

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
#endif
