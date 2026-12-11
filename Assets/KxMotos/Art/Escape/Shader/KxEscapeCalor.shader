// KxMotos — metal quente por cima do material original da peça (mesma malha, desenhada de novo).
// Passe 1 multiplica: óxido colorido (inox/titânio, pela maior temperatura que o metal já viu) e fuligem perto da boca.
// Passe 2 soma: incandescência de corpo negro pela temperatura simulada de cada ponto e o clarão da chama no interior.
// A temperatura vem por região, interpolada ao longo do trajeto do gás (segmentos no espaço do LeanPivot): o gradiente
// não depende de como o modelo foi dividido em peças.
Shader "KxMotos/EscapeCalor"
{
    Properties
    {
        [HideInInspector] _KxTinta("cores do óxido", 2D) = "white" {}
        [HideInInspector] _KxRuido("ruído 3D", 3D) = "" {}
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #define KX_SEG 40
    TEXTURE2D(_KxTinta); SAMPLER(sampler_KxTinta);
    TEXTURE3D(_KxRuido); SAMPLER(sampler_KxRuido);
    CBUFFER_START(UnityPerMaterial)
        float _KxNada;
    CBUFFER_END
    float4 _KxT0, _KxT1, _KxT2;         // °C das 11 regiões (RegiaoEscape)
    float4 _KxO0, _KxO1, _KxO2;         // °C do óxido
    float4 _KxMet;                      // coloração coletor, coloração silencioso/ponteira, fuligem, ganho do brilho
    float4 _KxFlash;                    // clarão da chama (rgb) e profundidade (m)
    float4 _KxSegA[KX_SEG], _KxSegB[KX_SEG]; float _KxSegR[KX_SEG]; float _KxNSeg;
    float4x4 _KxPeca;                   // objeto -> LeanPivot
    float4 _KxZona;                     // x: 1 = proteção térmica; y: raio de captura extra

    struct Atr { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct Var { float4 positionCS : SV_POSITION; float3 lp : TEXCOORD0; float3 nlp : TEXCOORD1; float fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

    Var Vert(Atr i)
    {
        Var o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
        o.lp = mul(_KxPeca, float4(i.positionOS.xyz, 1)).xyz; o.nlp = mul((float3x3)_KxPeca, i.normalOS);
        o.fog = ComputeFogFactor(o.positionCS.z); return o;
    }
    float Reg(float4 a, float4 b, float4 c, float p)
    {
        float v[12] = { a.x, a.y, a.z, a.w, b.x, b.y, b.z, b.w, c.x, c.y, c.z, c.w };
        int k = clamp((int)floor(p), 0, 10); float f = saturate(p - k); f = f * f * (3 - 2 * f); return lerp(v[k], v[min(k + 1, 11)], f);
    }
    // coordenada no trajeto (0..7 por fora), distância relativa ao tubo e se a face olha para dentro
    void Trajeto(float3 p, float3 n, out float reg, out float fora, out bool dentro, out float prof)
    {
        float melhor = 1e6; reg = 0; float3 eixo = p; prof = 1;
        [loop] for (int i = 0; i < (int)_KxNSeg; i++)
        {
            float3 a = _KxSegA[i].xyz, ab = _KxSegB[i].xyz - a; float t = saturate(dot(p - a, ab) / max(1e-6, dot(ab, ab)));
            float3 c = a + ab * t; float d = length(p - c) / _KxSegR[i];
            if (d < melhor) { melhor = d; reg = lerp(_KxSegA[i].w, _KxSegB[i].w, t); eixo = c; }
        }
        fora = melhor; dentro = reg > 6.2 && dot(normalize(n), normalize(p - eixo + 1e-5)) < -.25;
        prof = saturate(7 - reg);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest LEqual
        Offset -1, -1
        Cull Back

        Pass
        {
            Name "Oxido"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend DstColor Zero, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Var i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float reg, fora, prof; bool dentro; Trajeto(i.lp, i.nlp, reg, fora, dentro, prof);
                float m = 1 - smoothstep(1.25 + _KxZona.y, 1.7 + _KxZona.y, fora);
                float n = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, i.lp * 7.3, 0).r, n2 = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, i.lp * 31.0, 0).r;
                float ox = _KxZona.x > .5 ? 0 : Reg(_KxO0, _KxO1, _KxO2, dentro ? 8 + saturate(reg - 6) : reg) + (n - .5) * 60 + (n2 - .5) * 16;
                float tipo = lerp(_KxMet.x, _KxMet.y, step(5.6, reg));
                half3 tinta = tipo < .5 ? half3(1, 1, 1) : SAMPLE_TEXTURE2D_LOD(_KxTinta, sampler_KxTinta, float2(saturate((ox - 200) / 600), tipo < 1.5 ? .25 : .75), 0).rgb;
                // fuligem: miolo quase preto, borda irregular, um véu leve por fora da boca
                float f = dentro ? lerp(.55, .93, saturate(prof * 2.2 + .25 * n)) : smoothstep(6.80, 7.02, reg + (n2 - .5) * .10) * .55;
                tinta *= 1 - f * saturate(_KxMet.z) * (.7 + .5 * n2);
                return half4(lerp(half3(1, 1, 1), lerp(half3(1, 1, 1), tinta, m), MixFogColor(half3(1,1,1), half3(0,0,0), i.fog).r), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Brilho"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            half4 Frag(Var i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float reg, fora, prof; bool dentro; Trajeto(i.lp, i.nlp, reg, fora, dentro, prof);
                float m = 1 - smoothstep(1.25 + _KxZona.y, 1.7 + _KxZona.y, fora);
                float n = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, i.lp * 9.1, 0).r;
                float t = _KxZona.x > .5 ? _KxT2.z : Reg(_KxT0, _KxT1, _KxT2, dentro ? 8 + saturate(reg - 6) : reg);
                float n3 = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, i.lp * 34.0, 0).r; float k = t + ((n - .5) * .15 + (n3 - .5) * .05 - .075 * saturate(normalize(i.nlp).z)) * max(0, t - 350) + 273.15;   // a face de frente para o vento fica mais fria
                // Planck em 610/545/465 nm relativo a 1000 K; a compressão imita a adaptação do olho e da câmera
                float3 e = 0;
                if (k > 740)
                {
                    float inv = 1 / k; float v = exp(23587 * (.001 - inv)); float3 c = float3(1, 1.757 * exp(-2813 * inv), 3.885 * exp(-7355 * inv));
                    e = c * pow(v, .80) * _KxMet.w * smoothstep(740, 860, k);
                }
                if (dentro) e += _KxFlash.rgb * exp(-prof / max(.05, _KxFlash.w)) * (.12 + .88 * smoothstep(.02, .45, prof)) * (.45 + .9 * n3);
                return half4(e * m * MixFogColor(half3(1,1,1), half3(0,0,0), i.fog).r, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
