// Mar do mapa Projeto Grau 2 (URP). Recriado para o KxMotos: o shader original ("Atlas/Mar/Mar Realista Mobile")
// não veio no projeto extraído (só a "casca" sem código). Usa as mesmas propriedades do material original:
// máscara da costa e da praia em coordenadas do mundo, cor rasa/funda, espuma na beira, ondulação e reflexo do céu.
Shader "KxMotos/Mapa/Mar"
{
    Properties
    {
        _WaterDetail ("Ondulacao e espuma", 2D) = "gray" {}
        _CoastMask ("Costa e pedras", 2D) = "white" {}
        _BeachMask ("Praia detalhada", 2D) = "white" {}
        _CoastRect ("Area da costa", Vector) = (0,0,1,1)
        _BeachRect ("Area da praia", Vector) = (0,0,1,1)
        _DeepColor ("Agua profunda", Color) = (0.025,0.16,0.22,1)
        _ShallowColor ("Agua rasa", Color) = (0.08,0.5,0.43,1)
        _FoamColor ("Espuma", Color) = (0.87,0.94,0.9,1)
        _WaveHeight ("Altura", Float) = 0.18
        _Speed ("Velocidade", Float) = 1
        _FoamWidth ("Largura da espuma", Float) = 2.4
        _FoamStrength ("Espuma", Float) = 0.85
        _NormalStrength ("Relevo", Float) = 0.7
        _Runup ("Avanco na areia", Float) = 3.4
        _ReflectionStrength ("Reflexo do ceu", Range(0, 1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+450" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_WaterDetail); SAMPLER(sampler_WaterDetail);
            TEXTURE2D(_CoastMask);   SAMPLER(sampler_CoastMask);
            TEXTURE2D(_BeachMask);   SAMPLER(sampler_BeachMask);

            CBUFFER_START(UnityPerMaterial)
                float4 _WaterDetail_ST;
                float4 _CoastRect, _BeachRect;
                half4 _DeepColor, _ShallowColor, _FoamColor;
                float _WaveHeight, _Speed, _FoamWidth, _FoamStrength, _NormalStrength, _Runup, _ReflectionStrength;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // 1 = mar aberto, 0 = terra (vermelho = água nas máscaras)
            float WaterAmount(float2 xz)
            {
                float2 uc = (xz - _CoastRect.xy) * _CoastRect.zw;
                float coast = SAMPLE_TEXTURE2D_LOD(_CoastMask, sampler_CoastMask, uc, 0).r;
                float2 ub = (xz - _BeachRect.xy) * _BeachRect.zw;
                if (all(ub > 0.0) && all(ub < 1.0))
                    coast = min(coast, SAMPLE_TEXTURE2D_LOD(_BeachMask, sampler_BeachMask, ub, 0).r);
                return saturate(coast);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y * _Speed;
                float open = WaterAmount(ws.xz);
                ws.y += (sin(t * 0.9 + ws.x * 0.045 + ws.z * 0.031) + 0.6 * sin(t * 1.4 - ws.z * 0.07)) * _WaveHeight * (0.35 + 0.65 * open);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = i.positionWS.xz * 0.035;
                half4 d1 = SAMPLE_TEXTURE2D(_WaterDetail, sampler_WaterDetail, uv + float2(t * 0.012, t * 0.007));
                half4 d2 = SAMPLE_TEXTURE2D(_WaterDetail, sampler_WaterDetail, uv * 1.7 + float2(-t * 0.009, t * 0.013));
                half2 nxy = ((d1.rg + d2.rg) - 1.0) * _NormalStrength;
                half3 n = normalize(half3(nxy.x, 1.0, nxy.y));

                float open = WaterAmount(i.positionWS.xz);
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.15, 0.85, open));

                // espuma na beira: faixa perto de onde a máscara chega a zero, avançando e recuando na areia
                float run = 0.5 + 0.5 * sin(t * 0.8 + i.positionWS.x * 0.02);
                float band = saturate(_FoamWidth * 0.05 * (1.0 + _Runup * 0.08 * run));
                float edge = 1.0 - smoothstep(0.0, band, open);
                float foam = saturate(edge * (0.55 + (d1.b + d2.b) * 0.6)) * _FoamStrength;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndl = saturate(dot(n, mainLight.direction));
                half3 ambient = SampleSH(n);
                half3 lit = col * (ambient + mainLight.color * (0.35 + 0.65 * ndl) * mainLight.shadowAttenuation);
                half3 H = normalize(mainLight.direction + V);
                half spec = pow(saturate(dot(n, H)), 160.0) * 1.4;
                half fres = pow(1.0 - saturate(dot(n, V)), 4.0);
                half3 refl = GlossyEnvironmentReflection(reflect(-V, n), 0.15, 1.0);
                lit += refl * fres * _ReflectionStrength * 2.0 + mainLight.color * spec * mainLight.shadowAttenuation;
                lit = lerp(lit, _FoamColor.rgb * (ambient + mainLight.color * 0.8), foam);
                lit = MixFog(lit, i.fog);
                return half4(lit, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
