// KxMotos — display OLED dos painéis (URP 17, Forward/Forward+).
// A malha é a face frontal inteira da carcaça (Resources/PainelOLED, gerada por KxPainelOLEDMedir) e o UV está em
// milímetros. A interface de cada moto é desenhada no fragmento (KxOLEDTelas.hlsl) e entra como emissão sobre um
// preto absoluto; por cima, o vidro com tratamento antirreflexo recebe a luz da cena (sol, postes, farol, sondas de
// reflexo) pelo PBR da URP — reflexos reais e controlados, sem halo: o brilho segue a luz ambiente (KxPainelOLED.cs).
Shader "KxMotos/PainelOLED"
{
    Properties
    {
        [NoScaleOffset] _KxFonte("Atlas SDF", 2D) = "black" {}
        _KxTam("Tamanho da tela (mm)", Vector) = (150, 90, 0, 0)
        _KxVidro("Vidro: suavidade, F0, difuso, ângulo", Vector) = (.94, .018, .0035, .18)
        [HideInInspector] _Kx0("_Kx0", Vector) = (0,0,0,0)
        [HideInInspector] _Kx1("_Kx1", Vector) = (0,0,0,0)
        [HideInInspector] _Kx2("_Kx2", Vector) = (0,0,0,0)
        [HideInInspector] _Kx3("_Kx3", Vector) = (0,0,0,0)
        [HideInInspector] _Kx4("_Kx4", Vector) = (0,0,0,0)
        [HideInInspector] _Kx5("_Kx5", Vector) = (0,0,0,0)
        [HideInInspector] _Kx6("_Kx6", Vector) = (0,0,0,0)
        [HideInInspector] _Kx7("_Kx7", Vector) = (0,0,0,0)
        [HideInInspector] _Kx8("_Kx8", Vector) = (0,0,0,0)
        [HideInInspector] _Kx9("_Kx9", Vector) = (0,0,0,0)
        [HideInInspector] _Kx10("_Kx10", Vector) = (0,0,5,99)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _KxTam, _KxVidro;
        float4 _Kx0, _Kx1, _Kx2, _Kx3, _Kx4, _Kx5, _Kx6, _Kx7, _Kx8, _Kx9, _Kx10;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" "IgnoreProjector" = "True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment KXO_XJ6_LCD KXO_XJ6_TACO KXO_CB500X KXO_TWISTER KXO_S1000RR KXO_BRUTALE KXO_AFRICA_TFT KXO_AFRICA_LCD KXO_DUCATI KXO_CG160
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "KxOLEDLib.hlsl"
            #include "KxOLEDTelas.hlsl"

            struct Atr { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Var
            {
                float4 positionCS : SV_POSITION;
                float2 mm : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Var Vert(Atr i)
            {
                Var o = (Var)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = vp.positionCS; o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.mm = i.uv;
                o.fog = ComputeFogFactor(vp.positionCS.z);
                return o;
            }

            KxDados Ler()
            {
                KxDados d;
                d.vel = _Kx0.x; d.rpm = _Kx0.y; d.corte = _Kx0.z; d.marcha = _Kx0.w;
                d.comb = _Kx1.x; d.temp = _Kx1.y; d.odo = _Kx1.z; d.trip = _Kx1.w;
                d.hora = _Kx2.x; d.minuto = _Kx2.y; d.energia = _Kx2.z; d.tLiga = _Kx2.w;
                d.piscaE = _Kx3.x; d.piscaD = _Kx3.y; d.alto = _Kx3.z; d.abs = _Kx3.w;
                d.tc = _Kx4.x; d.corteAtivo = _Kx4.y; d.modo = _Kx4.z; d.tcNivel = _Kx4.w;
                d.incl = _Kx5.x; d.grau = _Kx5.y; d.gas = _Kx5.z; d.freio = _Kx5.w;
                d.kmL = _Kx6.x; d.autonomia = _Kx6.y; d.shift = _Kx6.z; d.brilho = _Kx6.w;
                d.inclMaxE = _Kx7.x; d.inclMaxD = _Kx7.y; d.tempo = _Kx7.z; d.alertas = _Kx7.w;
                d.lenta = _Kx8.x; d.bateria = _Kx8.y; d.rpmPico = _Kx8.z; d.neutro = _Kx8.w;
                d.m1 = _Kx9.x; d.m2 = _Kx9.y; d.instantaneo = _Kx9.z; d.medio = _Kx9.w;
                d.tripA = _Kx10.x; d.tripB = _Kx10.y; d.ajuste = _Kx10.z; d.desdeZerar = _Kx10.w; d.hora12 = _Kx2.x; d.minuto12 = _Kx2.y;
                return d;
            }

            half4 Frag(Var i, bool frente : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.mm;
                // anti-serrilhado: tamanho do pixel na tela em mm (derivadas antes de qualquer desvio de fluxo)
                float2 fw = fwidth(p);
                kAA = max(length(fw) * .75, .012);
                KxDados d = Ler();
                float3 ui = d.energia > .001 ? KxTela(p, d) * d.energia : 0;

                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                // OLED: ângulo de visão amplo, com leve queda e desvio frio só bem de lado
                float nv = saturate(dot(n, v));
                float angulo = lerp(1 - _KxVidro.w, 1, pow(nv, .35));
                ui *= angulo * float3(lerp(.97, 1, nv), 1, lerp(1.04, 1, nv));

                InputData id = (InputData)0;
                id.positionWS = i.positionWS; id.positionCS = i.positionCS; id.normalWS = n; id.viewDirectionWS = v;
                id.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                id.fogCoord = i.fog;
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                id.shadowMask = 1; id.bakedGI = 0;

                SurfaceData s = (SurfaceData)0;
                s.albedo = _KxVidro.zzz;                 // pixel apagado: preto profundo (só o espalhamento do vidro)
                s.specular = _KxVidro.yyy;               // vidro com antirreflexo (F0 menor que o vidro comum)
                s.metallic = 0; s.smoothness = _KxVidro.x; s.occlusion = 1; s.alpha = 1;
                s.normalTS = float3(0, 0, 1);
                s.emission = ui * d.brilho;
            #if defined(KXO_CG160)
                float liso; s.albedo = CgMostrador(p, liso); s.smoothness = liso; s.specular = .02;   // a frente não é vidro: é o plástico do mostrador, com a lente por cima
            #endif
                half4 c = UniversalFragmentPBR(id, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            O V(A i) { O o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
            half F(O i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back Offset -1, -1
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            O V(A i) { O o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 F(O i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
