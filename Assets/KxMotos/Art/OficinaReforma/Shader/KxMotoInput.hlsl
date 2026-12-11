#ifndef KX_MOTO_INPUT
#define KX_MOTO_INPUT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor, _EmissionColor, _Perola, _RaspaSob, _PintarSo;
    float4 _RaspaPlano;      // plano do asfalto no espaço da moto (normal, distância)
    float4 _Raspa;           // x = avanço 0..1, y = faixa marcada (m), z = metal exposto, w = índice da moto
    half _Cutoff, _Metallic, _Smoothness, _BumpScale, _OcclusionStrength, _Cull, _Surface;
    half _MapaMistura;       // 1 = textura de cor inteira; 0 = só o sombreado dela, sob a tinta nova
    half _Verniz, _VernizLisura, _Flocos, _FlocoTam, _Candy, _UsaMascara, _PbrDoMapa;
CBUFFER_END
TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
float4x4 _KxMotosInv[16];    // mundo -> moto, uma por moto com rabeta raspada (RabetaDesgastavel)
#endif
