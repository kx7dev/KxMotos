// KxMotos — vento e folhagem do shader KxMotos/Vegetacao.
//
// Vento (vértice, igual em TODOS os passes — cor, sombra, profundidade e normais — para a sombra e o SSAO
// acompanharem a planta e não haver buraco entre a pré-passada de profundidade e a cor):
//  - balanço do corpo: a planta inteira se inclina para o lado do vento, mais no alto (curva h²) e com rajadas;
//    a altura é medida na caixa do próprio objeto (unity_RendererBounds), então vale para qualquer pivô;
//  - tremor: deslocamento pequeno e rápido que depende da posição do vértice (folhas e pontas de galho).
//  Tudo no espaço do mundo: tronco e copa (submalhas diferentes do mesmo objeto) se movem juntos.
// Folhagem (fragmento, só na passada de cor): variação de tom entre plantas e luz do sol atravessando a folha.
#ifndef KX_VEGETACAO_INCLUDED
#define KX_VEGETACAO_INCLUDED

// global (KxVegetacaoRuntime): xy = direção do vento (xz do mundo), z = força (0..1.5), w = livre
float4 _KxVento;

float3 KxPosicaoComVento(float3 posOS)
{
    float3 p = TransformObjectToWorld(posOS);
    float forca = _KxVento.z * _KxVentoForca;
    float3 desl = float3(0, 0, 0);
    UNITY_BRANCH
    if (forca > 0.0001)
    {
        float3 bMin = unity_RendererBounds_Min.xyz, bMax = unity_RendererBounds_Max.xyz;
        float altura = bMax.y - bMin.y;
        // caixa inválida (alguns caminhos de desenho não a preenchem): usa a origem do objeto como pé da planta
        if (altura < 0.3 || altura > 200.0)
        {
            bMin = TransformObjectToWorld(float3(0, 0, 0));
            bMax = bMin + float3(0, 6, 0);
            altura = 6;
        }
        float3 centro = (bMin + bMax) * 0.5;
        float h = saturate((p.y - bMin.y) / altura);
        float curva = h * h;
        float fase = dot(centro.xz, float2(0.071, 0.113));
        float t = _Time.y;
        float2 dir = normalize(_KxVento.xy + 1e-4);

        // rajadas lentas que passam pelo mapa (fase pela posição): nem todas as árvores no mesmo ritmo
        float rajada = 0.6 + 0.4 * sin(t * 0.31 + fase * 0.5) * sin(t * 0.17 + fase * 0.9);
        // inclinação constante + balanço; árvores altas balançam mais devagar
        float freq = lerp(1.35, 0.75, saturate(altura / 25.0));
        float balanco = 0.45 + sin(t * freq + fase) * 0.4 + sin(t * freq * 2.13 + fase * 1.7) * 0.15;
        float amp = min(altura, 26.0) * 0.012 * forca * rajada;
        desl = float3(dir.x, 0, dir.y) * (balanco * amp * curva);
        // balanço lateral menor (a copa desenha uma elipse, não uma linha)
        desl += float3(-dir.y, 0, dir.x) * (sin(t * freq * 0.83 + fase * 2.1) * amp * 0.3 * curva);

        // tremor das folhas: depende do ponto (cada folha num tempo), mais forte nas pontas
        float tremor = sin(t * 6.3 + dot(p, float3(1.71, 2.37, 1.33))) * sin(t * 2.9 + p.y * 0.83 + fase);
        float tf = _KxVentoFolhas * forca * (0.35 + 0.65 * h) * (0.7 + 0.3 * rajada);
        desl += float3(dir.x, 0.55, dir.y) * (tremor * 0.045 * tf);

        // o alto da planta desce um pouco ao inclinar (arco, não cisalhamento)
        desl.y -= dot(desl.xz, desl.xz) / max(altura, 1.0) * 0.5;
    }
    return TransformWorldToObject(p + desl);
}

// ------------------------------------------------------------------ vértices de cada passe (envolvem os do URP)
#if defined(KX_VEG_FORWARD)
Varyings KxVegVertex(Attributes input) { input.positionOS.xyz = KxPosicaoComVento(input.positionOS.xyz); return LitPassVertex(input); }
#elif defined(KX_VEG_SHADOW)
Varyings KxVegVertex(Attributes input) { input.positionOS.xyz = KxPosicaoComVento(input.positionOS.xyz); return ShadowPassVertex(input); }
#elif defined(KX_VEG_DEPTH)
// o DepthOnlyPass do URP chama a posição de "position" (os outros passes usam "positionOS")
Varyings KxVegVertex(Attributes input) { input.position.xyz = KxPosicaoComVento(input.position.xyz); return DepthOnlyVertex(input); }
#elif defined(KX_VEG_DEPTHNORMALS)
Varyings KxVegVertex(Attributes input) { input.positionOS.xyz = KxPosicaoComVento(input.positionOS.xyz); return DepthNormalsVertex(input); }
#endif

// ------------------------------------------------------------------ fragmento de cor (LitPassFragment do URP 17.6 + folhagem)
#if defined(KX_VEG_FORWARD)
void KxVegFragment(
    Varyings input
    , FRONT_FACE_TYPE faceFrente : FRONT_FACE_SEMANTIC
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

    // folha de dupla face: o verso usa a normal virada (desligado nos cartões com normais "para fora da copa")
    input.normalWS *= (_KxVersoNormal > 0.5) ? IS_FRONT_VFACE(faceFrente, 1.0, -1.0) : 1.0;

    InputData inputData;
    InitializeInputData(input, surfaceData.normalTS, inputData);
    SETUP_DEBUG_TEXTURE_DATA(inputData, UNDO_TRANSFORM_TEX(input.uv, _BaseMap));

    // variação de tom por planta (posição do objeto) e ajuste de saturação
    float3 orig = (unity_RendererBounds_Min.xyz + unity_RendererBounds_Max.xyz) * 0.5;
    float sorteio = frac(sin(dot(floor(orig.xz * 0.5), float2(12.9898, 78.233))) * 43758.5453);
    half3 alb = surfaceData.albedo;
    half luma = dot(alb, half3(0.2126, 0.7152, 0.0722));
    alb = lerp(luma.xxx, alb, _KxSaturacao);
    half3 tom = lerp(half3(1.08, 1.02, 0.78), half3(0.86, 1.0, 0.92), sorteio);   // amarelado ↔ verde-azulado
    alb *= lerp(1.0, tom * (0.88 + 0.24 * frac(sorteio * 7.31)), _KxVariacaoCor);
    surfaceData.albedo = saturate(alb);

#if defined(_DBUFFER)
    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
#endif

    InitializeBakedGIData(input, inputData);

    half4 color = UniversalFragmentPBR(inputData, surfaceData);

    // luz do sol atravessando a folha (contraluz): só do lado oposto ao sol, atenuada pela sombra
    UNITY_BRANCH
    if (_KxTranslucidez > 0.001)
    {
        half4 shadowMask = CalculateShadowMask(inputData);
        Light sol = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
        half atras = saturate(dot(-inputData.normalWS, sol.direction));
        half olhando = pow(saturate(dot(-inputData.viewDirectionWS, sol.direction)), 4.0);
        // a copa faz sombra em si mesma: a contraluz não some de todo na sombra (a luz atravessa várias folhas)
        half3 trans = surfaceData.albedo * sol.color * (lerp(0.3, 1.0, sol.shadowAttenuation) * sol.distanceAttenuation)
                    * (atras * 0.35 + olhando * 0.65) * _KxTranslucidez;
        color.rgb += trans;
    }

    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.rgb = any(isnan(color.rgb)) ? half3(0, 0, 0) : clamp(color.rgb, 0.0, 64.0);   // nada negativo/inválido para o bloom
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif

#endif
