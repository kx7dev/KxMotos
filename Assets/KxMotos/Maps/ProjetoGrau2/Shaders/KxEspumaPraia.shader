// Espuma da praia do mapa Projeto Grau 2 (URP). Recriada para o KxMotos: o shader original
// ("Atlas/Mar/Espuma na Areia Mobile") não veio no projeto extraído. Faixa transparente que vai e volta na areia.
Shader "KxMotos/Mapa/EspumaPraia"
{
    Properties
    {
        _WaterDetail ("Ondulacao e espuma", 2D) = "gray" {}
        _FoamColor ("Espuma", Color) = (0.87,0.94,0.9,1)
        _Speed ("Velocidade", Float) = 1
        _FoamStrength ("Espuma", Float) = 0.85
        _Runup ("Avanco na areia", Float) = 3.4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_WaterDetail); SAMPLER(sampler_WaterDetail);
            CBUFFER_START(UnityPerMaterial)
                float4 _WaterDetail_ST;
                half4 _FoamColor;
                float _Speed, _FoamStrength, _Runup;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = i.positionWS.xz * 0.06;
                half4 d1 = SAMPLE_TEXTURE2D(_WaterDetail, sampler_WaterDetail, uv + float2(t * 0.02, 0));
                half4 d2 = SAMPLE_TEXTURE2D(_WaterDetail, sampler_WaterDetail, uv * 1.9 - float2(0, t * 0.017));
                float wave = 0.5 + 0.5 * sin(t * 0.8 + i.positionWS.x * 0.02);
                // a faixa (v de 0 a 1 na malha) avança e recua com a onda
                float v = i.uv.y;
                float reach = 0.35 + 0.45 * wave * saturate(_Runup / 4.0);
                float strip = smoothstep(0.0, 0.12, v) * (1.0 - smoothstep(reach - 0.15, reach, v));
                float a = saturate(strip * (0.35 + (d1.b + d2.b) * 0.7) * _FoamStrength);
                Light l = GetMainLight();
                half3 c = _FoamColor.rgb * (SampleSH(half3(0, 1, 0)) + l.color * 0.85);
                c = MixFog(c, i.fog);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
