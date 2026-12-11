// KxMotos — ar quente perto do escapamento. Com _KX_TELA refrata o cenário (cópia opaca da URP); sem ela (celular), desenha
// as ondas claras e escuras que a refração produz, sem copiar a tela.
Shader "KxMotos/EscapeArQuente"
{
    Properties
    {
        [HideInInspector] _KxRuido("ruído 3D", 3D) = "" {}
        [HideInInspector] _SrcB("origem", Float) = 5
        [HideInInspector] _DstB("destino", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ArQuente"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcB] [_DstB], Zero One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _KX_TELA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE3D(_KxRuido); SAMPLER(sampler_KxRuido);
            CBUFFER_START(UnityPerMaterial)
                float _SrcB, _DstB;
            CBUFFER_END
            float4 _KxOnda;     // força (0..1), tempo, semente, aspecto
            float4 _KxSubida;   // deslocamento do padrão no plano da folha (m/s)
            struct Atr { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Var { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float z : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            Var Vert(Atr i)
            {
                Var o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.uv = i.uv; o.z = o.positionCS.w; return o;
            }
            half4 Frag(Var i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 c = i.uv * 2 - 1; float t = _KxOnda.y;
                // borda desfeita por ruído: nunca se vê um círculo
                float b = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, float3(i.uv * 1.1 - _KxSubida.xy * t * .35, t * .23 + _KxOnda.z), 0).r;
                float mask = saturate(1.10 - dot(c, c) * (1.05 + .8 * b)); mask = mask * mask * (3 - 2 * mask) * _KxOnda.x;
                float2 p = i.uv * float2(2.6, 2.6 * _KxOnda.w) - _KxSubida.xy * t;
                float n1 = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, float3(p, t * .55 + _KxOnda.z), 0).r - .5;
                float n2 = SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, float3(p.yx * 1.7 + 4.1, t * .83 - _KxOnda.z), 0).r - .5;
                #if defined(_KX_TELA)
                    float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                    float2 d = float2(n1 + .5 * n2, n2 - .4 * n1) * mask * .016 / max(.7, i.z) * float2(_ScreenParams.y / _ScreenParams.x, 1);
                    return half4(SampleSceneColor(uv + d), saturate(mask * 3));
                #else
                    float o = (n1 * 1.2 + n2 * .8) * mask; return half4((.5 + o * .075).xxx, 1);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
