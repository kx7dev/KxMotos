// KxMotos — KxSuperficieRealista: o que o shader faz além do URP Lit.
//
// Modos (palavra-chave do material, propriedade _KxModo):
//   _KXMODO_REALCAR    mantém a textura original (atlas de fachada, rua com faixa pintada) e soma por cima um
//                      material PBR de verdade projetado no MUNDO: relevo (normal), lisura, oclusão e a
//                      variação de cor do material real. Escala física: _KxEscala metros por repetição.
//   _KXMODO_SUBSTITUIR troca a superfície pelo material PBR (cor, normal, máscara) projetado no mundo
//                      (projeção cúbica pelo eixo dominante: chão usa XZ, parede usa XY/ZY).
//   _KXMODO_TERRENO    três camadas (1 grama, 2 terra, 3 pedra) misturadas por inclinação, ruído e altura.
// Em todos: quebra de repetição (segunda amostra girada e em outra escala, misturada por ruído),
// variação de tom, sujeira e escorrido de chuva nas paredes, tudo por um ruído em coordenadas do mundo.
// No celular (SHADER_API_MOBILE) a segunda amostra e o escorrido saem: metade das leituras de textura.
//
// Máscara (_KxMascara*): R = metal, G = oclusão, B = altura, A = lisura (1 - rugosidade). Linear.
// Normais: formato do Unity (OpenGL, Y para cima), importadas como Normal Map.

#ifndef KX_SUPERFICIE_INCLUDED
#define KX_SUPERFICIE_INCLUDED

#if defined(SHADER_API_MOBILE)
    #define KX_LEVE 1
#endif

// projeção no mundo por eixo dominante, com gradientes contínuos (sem costura nas trocas de eixo)
struct KxProj
{
    float2 uv;
    float2 dx;
    float2 dy;
    half3 T;    // direção de u no mundo
    half3 B;    // direção de v no mundo
    half3 N;    // normal do plano de projeção
};

KxProj KxProjetar(float3 p, float3 dpdx, float3 dpdy, half3 n, float porMetro)
{
    KxProj o;
    half3 a = abs(n);
    if (a.y >= a.x && a.y >= a.z)
    {
        float s = n.y >= 0 ? 1.0 : -1.0;
        o.uv = p.xz; o.dx = dpdx.xz; o.dy = dpdy.xz;
        o.T = half3(1, 0, 0); o.B = half3(0, 0, 1); o.N = half3(0, s, 0);
    }
    else if (a.x >= a.z)
    {
        float s = n.x >= 0 ? 1.0 : -1.0;
        o.uv = float2(-p.z * s, p.y); o.dx = float2(-dpdx.z * s, dpdx.y); o.dy = float2(-dpdy.z * s, dpdy.y);
        o.T = half3(0, 0, -s); o.B = half3(0, 1, 0); o.N = half3(s, 0, 0);
    }
    else
    {
        float s = n.z >= 0 ? 1.0 : -1.0;
        o.uv = float2(p.x * s, p.y); o.dx = float2(dpdx.x * s, dpdx.y); o.dy = float2(dpdy.x * s, dpdy.y);
        o.T = half3(s, 0, 0); o.B = half3(0, 1, 0); o.N = half3(0, 0, s);
    }
    o.uv *= porMetro; o.dx *= porMetro; o.dy *= porMetro;
    return o;
}

// segunda amostra: girada 37° e em escala 0,71 (quebra a repetição sem mudar o tamanho físico do material)
static const float2 KX_ROT = float2(0.7986355, 0.6018150);   // cos, sen de 37°
static const float KX_K2 = 0.71;

float2 KxGirar(float2 v) { return float2(KX_ROT.x * v.x - KX_ROT.y * v.y, KX_ROT.y * v.x + KX_ROT.x * v.y) * KX_K2; }
float2 KxDesgirar(float2 v) { return float2(KX_ROT.x * v.x + KX_ROT.y * v.y, -KX_ROT.y * v.x + KX_ROT.x * v.y); }

struct KxAmostraPBR
{
    half3 cor;
    half3 normalTS;   // espaço da projeção
    half4 mascara;
};

KxAmostraPBR KxLer(TEXTURE2D_PARAM(tc, s), TEXTURE2D_PARAM(tn, sn), TEXTURE2D_PARAM(tm, sm), KxProj pr, half mistura, half forcaNormal)
{
    KxAmostraPBR o;
    half4 c = SAMPLE_TEXTURE2D_GRAD(tc, s, pr.uv, pr.dx, pr.dy);
    half3 n = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tn, s, pr.uv, pr.dx, pr.dy), forcaNormal);
    half4 m = SAMPLE_TEXTURE2D_GRAD(tm, s, pr.uv, pr.dx, pr.dy);
#if !defined(KX_LEVE)
    UNITY_BRANCH
    if (mistura > 0.002)
    {
        float2 uv2 = KxGirar(pr.uv) + 0.37;
        float2 dx2 = KxGirar(pr.dx), dy2 = KxGirar(pr.dy);
        half4 c2 = SAMPLE_TEXTURE2D_GRAD(tc, s, uv2, dx2, dy2);
        half3 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(tn, s, uv2, dx2, dy2), forcaNormal);
        half4 m2 = SAMPLE_TEXTURE2D_GRAD(tm, s, uv2, dx2, dy2);
        n2.xy = KxDesgirar(n2.xy);
        // mistura pela altura: a amostra "mais alta" ganha na transição (borda natural, sem esfumado)
        half t = saturate((mistura - 0.5) * 3.0 + (m2.b - m.b) * 1.5 + 0.5);
        c = lerp(c, c2, t); n = normalize(lerp(n, n2, t)); m = lerp(m, m2, t);
    }
#endif
    o.cor = c.rgb; o.normalTS = n; o.mascara = m;
    return o;
}

// soma a inclinação do relevo (normal da projeção) à normal da superfície
half3 KxMisturarNormal(half3 normalWS, half3 nTS, KxProj pr)
{
    half3 inclinacao = pr.T * nTS.x + pr.B * nTS.y;
    return normalize(normalWS + inclinacao);
}

// cor média de uma textura (último nível de mipmap)
half3 KxCorMedia(TEXTURE2D_PARAM(t, s))
{
    return SAMPLE_TEXTURE2D_LOD(t, s, float2(0.5, 0.5), 12).rgb;
}

half KxLuma(half3 c) { return dot(c, half3(0.2126, 0.7152, 0.0722)); }

// ------------------------------------------------------------------ aplicação
static half4 kxDepuracao = 0;

// 0 = dia, 1 = noite (global, KxCicloDia): fora do CBUFFER do material, não atrapalha o SRP Batcher
float _KxNoite;

void KxAplicarSuperficie(Varyings input, inout SurfaceData sd, inout InputData id)
{
#if defined(_KXMODO_REALCAR) || defined(_KXMODO_SUBSTITUIR) || defined(_KXMODO_TERRENO)
    float3 p = input.positionWS;
    float3 dpdx = ddx(p), dpdy = ddy(p);
    half3 nGeo = normalize(input.normalWS);

    // ruído do mundo: R tom (baixa frequência), G sujeira (manchas), B detalhe fino, A escorrido
    KxProj prR = KxProjetar(p, dpdx, dpdy, nGeo, 1.0 / max(_KxRuidoEscala, 0.1));
    half4 ruido = SAMPLE_TEXTURE2D_GRAD(_KxRuido, sampler_KxCor, prR.uv, prR.dx, prR.dy);
    half mistura = smoothstep(0.3, 0.7, ruido.r) * _KxAntiRepeticao;
#endif

#if defined(_KXMODO_REALCAR)
    KxProj pr = KxProjetar(p, dpdx, dpdy, nGeo, 1.0 / max(_KxEscala, 0.01));
    KxAmostraPBR a = KxLer(TEXTURE2D_ARGS(_KxCor, sampler_KxCor), TEXTURE2D_ARGS(_KxNormal, sampler_KxCor), TEXTURE2D_ARGS(_KxMascara, sampler_KxCor), pr, mistura, _KxForcaNormal);
    // cor original (atlas). Opcional: desfocada, para usar só a "tinta" da fachada e o resto vir do material real
    UNITY_BRANCH
    if (_KxMipOriginal > 0.01)
    {
        half4 orig = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv, _KxMipOriginal) * _BaseColor;
        sd.albedo = lerp(sd.albedo, orig.rgb, saturate(_KxMipOriginal * 0.25));
    }
    // janelas pintadas no atlas (escuras e azuladas): ficam lisas, refletem o céu e não ganham reboco por cima
    half3 albedoOrig = sd.albedo;
    half vidro = saturate((0.2 - KxLuma(albedoOrig)) * 8.0) * saturate((albedoOrig.b - albedoOrig.r) * 8.0 + 0.4) * _KxVidroAtlas;
    half3 media = max(KxCorMedia(TEXTURE2D_ARGS(_KxCor, sampler_KxCor)), 0.03);
    half3 relativo = lerp(KxLuma(a.cor).xxx / KxLuma(media), a.cor / media, _KxDetalheMatiz);   // luz/sombra do material real (+ um pouco da cor)
    sd.albedo = saturate(sd.albedo * lerp(1.0, relativo, _KxDetalheCor * (1.0 - vidro)) * lerp(_KxCorTint.rgb, 1.0, vidro));
    sd.smoothness = lerp(lerp(sd.smoothness, a.mascara.a * _KxLisura, _KxDetalheLisura), 0.92, vidro);
    sd.occlusion *= lerp(1.0, a.mascara.g, _KxForcaAO * (1.0 - vidro));
    // à noite parte das janelas acende (casa com gente): células de parede de 1,6 × 2,8 m sorteadas pela posição
    UNITY_BRANCH
    if (_KxNoite > 0.01 && vidro > 0.3 && abs(nGeo.y) < 0.5)
    {
        float2 naParede = abs(nGeo.x) > abs(nGeo.z) ? p.zy : p.xy;
        float2 celula = floor(naParede / float2(1.6, 2.8));
        float sorteio = frac(sin(dot(celula, float2(12.9898, 78.233)) + floor(p.x * 0.05) * 3.7 + floor(p.z * 0.05) * 1.3) * 43758.5453);
        half acesa = step(0.7, sorteio);   // ~30 % das janelas
        half3 corLuz = sorteio > 0.9 ? half3(0.75, 0.85, 1.0) : half3(1.0, 0.72, 0.42);   // fluorescente ou lâmpada amarela
        sd.emission += corLuz * (0.35 + 0.45 * frac(sorteio * 7.3)) * saturate((vidro - 0.3) * 3.0) * acesa * _KxNoite;
    }
    half3 nOrig = id.normalWS;
    id.normalWS = normalize(lerp(KxMisturarNormal(id.normalWS, a.normalTS, pr), nOrig, vidro));
#elif defined(_KXMODO_SUBSTITUIR)
    KxProj pr = KxProjetar(p, dpdx, dpdy, nGeo, 1.0 / max(_KxEscala, 0.01));
    KxAmostraPBR a = KxLer(TEXTURE2D_ARGS(_KxCor, sampler_KxCor), TEXTURE2D_ARGS(_KxNormal, sampler_KxCor), TEXTURE2D_ARGS(_KxMascara, sampler_KxCor), pr, mistura, _KxForcaNormal);
    sd.albedo = a.cor * _KxCorTint.rgb;
    sd.metallic = a.mascara.r * _KxMetalico;
    sd.smoothness = a.mascara.a * _KxLisura;
    sd.occlusion = lerp(1.0, a.mascara.g, _KxForcaAO);
    id.normalWS = KxMisturarNormal(nGeo, a.normalTS, pr);
#elif defined(_KXMODO_TERRENO)
    // chão: projeção de cima (as encostas do mapa são suaves)
    KxProj pr1 = KxProjetar(p, dpdx, dpdy, half3(0, 1, 0), 1.0 / max(_KxEscala, 0.01));
    KxProj pr2 = KxProjetar(p, dpdx, dpdy, half3(0, 1, 0), 1.0 / max(_KxEscala2, 0.01));
    KxProj pr3 = KxProjetar(p, dpdx, dpdy, nGeo, 1.0 / max(_KxEscala3, 0.01));
    KxAmostraPBR g = KxLer(TEXTURE2D_ARGS(_KxCor, sampler_KxCor), TEXTURE2D_ARGS(_KxNormal, sampler_KxCor), TEXTURE2D_ARGS(_KxMascara, sampler_KxCor), pr1, mistura, _KxForcaNormal);
    KxAmostraPBR t = KxLer(TEXTURE2D_ARGS(_KxCor2, sampler_KxCor), TEXTURE2D_ARGS(_KxNormal2, sampler_KxCor), TEXTURE2D_ARGS(_KxMascara2, sampler_KxCor), pr2, mistura, _KxForcaNormal);
    KxAmostraPBR r = KxLer(TEXTURE2D_ARGS(_KxCor3, sampler_KxCor), TEXTURE2D_ARGS(_KxNormal3, sampler_KxCor), TEXTURE2D_ARGS(_KxMascara3, sampler_KxCor), pr3, 0, _KxForcaNormal);
    g.cor *= _KxCorTint.rgb; t.cor *= _KxCorTint2.rgb; r.cor *= _KxCorTint3.rgb;
    // grama com manchas secas (amarelada) e manchas mais escuras/viçosas, em escala de dezenas de metros
    half seco = smoothstep(0.35, 0.8, ruido.r * 0.7 + ruido.g * 0.3) * 0.8;
    half vico = smoothstep(0.4, 0.1, ruido.r) * 0.4;
    g.cor = lerp(g.cor, g.cor * half3(1.4, 1.15, 0.55), seco) * (1.0 - vico * 0.45);
    // macrotextura: a própria grama ~7x maior (só claro/escuro) - tufos e falhas que aparecem de longe
    half macro = KxLuma(SAMPLE_TEXTURE2D_GRAD(_KxCor, sampler_KxCor, pr1.uv * 0.14 + 0.31, pr1.dx * 0.14, pr1.dy * 0.14).rgb)
               / max(KxLuma(KxCorMedia(TEXTURE2D_ARGS(_KxCor, sampler_KxCor))), 0.03);
    g.cor *= lerp(1.0, macro, 0.65) * (0.85 + ruido.b * 0.3);
    // terra: manchas grandes do ruído (trilhas, falhas no gramado), com borda decidida pela altura das texturas
    half qTerra = saturate((ruido.r * 0.65 + ruido.g * 0.35 - (1.0 - _KxTerra)) * 3.0);
    half wT = saturate((qTerra - 0.5) * 2.5 + (t.mascara.b - g.mascara.b) * 1.2 + 0.5) * step(0.001, _KxTerra);
    // pedra: encostas íngremes
    half incl = 1.0 - nGeo.y;
    half qPedra = smoothstep(_KxInclinacao - 0.08, _KxInclinacao + 0.08, incl + (ruido.b - 0.5) * 0.12) * _KxPedra;
    half wR = saturate((qPedra - 0.5) * 2.5 + (r.mascara.b - lerp(g.mascara.b, t.mascara.b, wT)) * 1.2 + 0.5) * step(0.001, qPedra);
    half3 cor = lerp(lerp(g.cor, t.cor, wT), r.cor, wR);
    half4 msk = lerp(lerp(g.mascara, t.mascara, wT), r.mascara, wR);
    half3 nT = normalize(lerp(lerp(g.normalTS, t.normalTS, wT), r.normalTS, wR));
    kxDepuracao = half4(wT, wR, nGeo.y, 1);
    sd.albedo = cor;
    sd.metallic = 0;
    sd.smoothness = msk.a * _KxLisura;
    sd.occlusion = lerp(1.0, msk.g, _KxForcaAO);
    id.normalWS = KxMisturarNormal(nGeo, nT, pr1);
#endif

#if defined(_KXMODO_REALCAR) || defined(_KXMODO_SUBSTITUIR) || defined(_KXMODO_TERRENO)
    // variação de tom em manchas grandes (nada de duas paredes iguais)
    sd.albedo *= lerp(1.0, 0.82 + 0.36 * ruido.r, _KxVariacao);
    // sujeira: manchas que escurecem, tiram o brilho e puxam para a cor da poeira
    // (mistura do ruído médio com o fino: manchas com borda irregular, não "sombra de nuvem")
    half suj = saturate((ruido.g * 0.7 + ruido.b * 0.3 - (1.0 - _KxSujeira)) * 2.5) * step(0.001, _KxSujeira);
    sd.albedo = lerp(sd.albedo, sd.albedo * _KxSujeiraCor.rgb * 1.6, suj * 0.5);
    sd.smoothness *= 1.0 - suj * 0.4;
#if !defined(KX_LEVE)
    // escorrido de chuva: só em superfície vertical, riscos que descem
    UNITY_BRANCH
    if (_KxEscorrido > 0.001)
    {
        half vertical = saturate((0.35 - abs(nGeo.y)) * 3.0);
        // riscos largos (≈ 20–60 cm) e só em algumas manchas da parede, mais fortes perto do topo de cada mancha
        float2 uvE = float2(prR.uv.x * 1.6, prR.uv.y * 0.35);
        half risco = SAMPLE_TEXTURE2D_GRAD(_KxRuido, sampler_KxCor, uvE, float2(prR.dx.x * 1.6, prR.dx.y * 0.35), float2(prR.dy.x * 1.6, prR.dy.y * 0.35)).a;
        half mancha = saturate(ruido.g * 2.2 - 0.9);
        half e = saturate((risco - 0.55) * 2.2) * mancha * vertical * _KxEscorrido;
        sd.albedo *= 1.0 - e * 0.35;
        sd.smoothness *= 1.0 - e * 0.25;
    }
#endif
    sd.albedo = saturate(sd.albedo);
    if (_KxDepurar > 3.5) kxDepuracao = ruido;
#endif
    if (_KxDepurar > 0.5 && _KxDepurar < 1.5) kxDepuracao = half4(sd.albedo, 1);
    if (_KxDepurar > 1.5 && _KxDepurar < 2.5) kxDepuracao = half4(id.normalWS * 0.5 + 0.5, 1);
}

// ------------------------------------------------------------------ fragmento (o LitPassFragment do URP 17.6 + KxAplicarSuperficie)
void KxPassFragment(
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

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    KxAplicarSuperficie(input, surfaceData, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);
    inputData.bakedGI = max(inputData.bakedGI, half3(0, 0, 0));

    // brilho especular sem "faíscas": onde a normal (relevo da textura) varia mais que um pixel, a superfície fica
    // mais áspera para o cálculo do reflexo (antisserrilhado especular). De longe a terra/asfalto não pisca.
    {
        float3 dnx = ddx(inputData.normalWS), dny = ddy(inputData.normalWS);
        float variancia = 0.25 * (dot(dnx, dnx) + dot(dny, dny));
        float rugosidade = 1.0 - surfaceData.smoothness;
        float r2 = saturate(rugosidade * rugosidade + min(2.0 * variancia, 0.18));
        surfaceData.smoothness = 1.0 - sqrt(r2);
    }

    half4 color = UniversalFragmentPBR(inputData, surfaceData);
    if (_KxDepurar > 0.5) color = half4(kxDepuracao.rgb, 1);   // ferramenta de diagnóstico (material com _KxDepurar)
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.rgb = any(isnan(color.rgb)) ? half3(0, 0, 0) : clamp(color.rgb, 0.0, 64.0);   // nada negativo/inválido para o bloom
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());

    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
