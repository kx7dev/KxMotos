// KxMotos — grama 3D perto da câmera (KxGramaPerto.cs). Tufos desenhados por instância (Graphics.RenderMeshPrimitives):
// a posição de cada tufo vem de _KxGramaInst (xyz = pé do tufo no chão, w = sorteio); a malha é um tufo de folhas
// (uv.y = altura na folha 0..1, uv2 = deslocamento da folha dentro do tufo).
// A cor sai da MESMA textura e da mesma projeção do chão (KxSuperficieRealista, modo Terreno), com as mesmas manchas
// secas e viçosas: a grama 3D emenda com o gramado de longe. Onde o chão vira terra (manchas do ruído) ou encosta,
// a grama encolhe. Vento igual ao das árvores.
// Níveis de distância (_KxGramaRaios = perto, meio, máximo): cada tufo traz o seu nível no w (0 = fica até o máximo,
// 1 = até o meio, 2 = só perto). Os de nível mais fino afundam devagar no chão e os que ficam se alargam para cobrir
// o mesmo chão: sem troca brusca e sem borda (no máximo tudo afunda devagar no gramado).
// Recebe sombra do sol, luz dos postes/farol e a luz do céu (APV com oclusão no PC). Não projeta sombra.
Shader "KxMotos/GramaPerto"
{
    Properties
    {
        [NoScaleOffset] _KxCor("Grama: cor (a do chão)", 2D) = "white" {}
        _KxCorTint("Grama: tom", Color) = (1,1,1,1)
        _KxEscala("Grama: metros por repetição", Float) = 2
        [NoScaleOffset] _KxRuido("Ruído de variação (RGBA)", 2D) = "gray" {}
        _KxRuidoEscala("Ruído: metros por repetição", Float) = 24
        _KxTerra("Quantidade de terra", Range(0, 1)) = 0.35
        _KxAltura("Altura das folhas (m)", Float) = 0.2
        _KxVentoForca("Vento", Range(0, 2)) = 1
        _KxBaseEscura("Escuro no pé", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _KxCorTint;
        float _KxEscala;
        float _KxRuidoEscala;
        half _KxTerra;
        float _KxAltura;
        half _KxVentoForca;
        half _KxBaseEscura;
        CBUFFER_END

        TEXTURE2D(_KxCor); SAMPLER(sampler_KxCor);
        TEXTURE2D(_KxRuido); SAMPLER(sampler_KxRuido);
        StructuredBuffer<float4> _KxGramaInst;
        float4 _KxVento;          // global: xy direção, z força
        float3 _KxGramaCamera;    // posição da câmera usada para o raio (a mesma da escolha dos tufos)
        float4 _KxGramaRaios;     // global: x = perto (todos os tufos), y = meio, z = máximo

        struct AttributesG
        {
            float4 positionOS : POSITION;   // folha no espaço do tufo (y = altura relativa 0..1)
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;          // x = lado da folha (-1..1), y = altura 0..1
            float2 uv2 : TEXCOORD1;         // x = curvatura própria, y = fase
            uint instanceID : SV_InstanceID;
        };

        struct DadosTufo
        {
            float3 posWS;
            float3 normalWS;
            float altura01;
            float2 uvChao;
            half grama;     // 0..1 (0 = terra / sem grama)
        };

        DadosTufo KxTufo(AttributesG v)
        {
            DadosTufo o;
            float4 inst = _KxGramaInst[v.instanceID];
            float3 pe = inst.xyz;
            float nivel = floor(inst.w);
            float sorteio = frac(inst.w);

            // quanto de grama tem ali (as mesmas manchas de terra do chão)
            float2 uvR = pe.xz / max(_KxRuidoEscala, 0.1);
            half4 ruido = SAMPLE_TEXTURE2D_LOD(_KxRuido, sampler_KxRuido, uvR, 0);
            half qTerra = saturate((ruido.r * 0.65 + ruido.g * 0.35 - (1.0 - _KxTerra)) * 3.0);
            half grama = 1.0 - smoothstep(0.25, 0.6, qTerra);
            // nível de distância: os tufos que não são do nível afundam devagar; os que ficam se alargam
            float dist = distance(pe.xz, _KxGramaCamera.xz);
            float r0 = max(_KxGramaRaios.x, 1.0), r1 = max(_KxGramaRaios.y, r0 + 1.0), r2 = max(_KxGramaRaios.z, r1 + 1.0);
            half fica = nivel >= 1.5 ? saturate((r0 - dist) / (r0 * 0.35))
                      : nivel >= 0.5 ? saturate((r1 - dist) / (r1 * 0.3))
                      :                saturate((r2 - dist) / (r2 * 0.25));
            float largura = 1.0 + 0.8 * saturate((dist - r0 * 0.65) / (r0 * 0.35)) + 1.2 * saturate((dist - r1 * 0.7) / (r1 * 0.3));
            half alturaTufo = _KxAltura * (0.6 + 0.8 * frac(sorteio * 13.7)) * (0.35 + 0.65 * ruido.b) * grama * fica * fica;

            // onde não há grama (terra, encosta, fim do alcance) o tufo some inteiro: encolhe na altura E na largura.
            // (só achatar deixava folhas deitadas no barranco, metade acima do chão e iluminadas por sondas de dentro da terra)
            float vivo = saturate(alturaTufo / 0.03);
            largura *= vivo;

            // giro do tufo
            float ang = sorteio * 6.2831853;
            float s, c; sincos(ang, s, c);
            float3 lp = v.positionOS.xyz * float3(largura, 1, largura);
            float3 p = float3(lp.x * c - lp.z * s, lp.y * alturaTufo, lp.x * s + lp.z * c);
            float3 n = float3(v.normalOS.x * c - v.normalOS.z * s, v.normalOS.y, v.normalOS.x * s + v.normalOS.z * c);

            // curvatura própria da folha (para fora do tufo) e vento
            float h = v.uv.y;
            float2 fora = normalize(p.xz + 1e-4);
            p.xz += fora * (h * h * v.uv2.x * alturaTufo * 0.55);
            float t = _Time.y;
            float fase = dot(pe.xz, float2(0.37, 0.53)) + v.uv2.y * 3.0;
            float rajada = 0.6 + 0.4 * sin(t * 0.31 + dot(pe.xz, float2(0.071, 0.113)) * 0.5);
            float vento = (0.35 + 0.65 * sin(t * 2.1 + fase)) * rajada * _KxVento.z * _KxVentoForca;
            float2 dir = normalize(_KxVento.xy + 1e-4);
            p.xz += dir * (h * h * vento * alturaTufo * 0.45);
            p.y -= h * h * abs(vento) * alturaTufo * 0.12;

            o.posWS = pe + p;
            // normal: metade a da folha, metade "para cima" (a grama fica iluminada como o gramado)
            o.normalWS = normalize(lerp(n, float3(0, 1, 0), 0.55));
            o.altura01 = h;
            o.uvChao = pe.xz;
            o.grama = grama;
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct VaryingsG
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 dados : TEXCOORD2;   // xy = uv do chão, z = altura 0..1, w = grama
                half fogFactor : TEXCOORD3;
            };

            VaryingsG Vert(AttributesG v)
            {
                DadosTufo t = KxTufo(v);
                VaryingsG o;
                o.positionWS = t.posWS;
                o.positionCS = TransformWorldToHClip(t.posWS);
                o.normalWS = t.normalWS;
                o.dados = float4(t.uvChao, t.altura01, t.grama);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 KxLuzDoCeu(float3 posWS, half3 n, float3 viewDir, float2 positionSS)
            {
                half3 gi = half3(0, 0, 0);
            #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
                UNITY_BRANCH
                if (_EnableProbeVolumes)
                {
                    float4 oclusao = float4(1, 1, 1, 1);
                    EvaluateAdaptiveProbeVolume(GetAbsolutePositionWS(posWS), n, viewDir, positionSS, 0xFFFFFFFF, gi, oclusao);
                }
                else
            #endif
                {
                    gi = EvaluateAmbientProbe(n);
                }
                return max(gi, half3(0, 0, 0));   // luz do céu nunca negativa (SH L1 pode dar negativo de lado)
            }

            half4 Frag(VaryingsG i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
                n = normalize(lerp(n, half3(0, 1, 0), 0.4));
                n = normalize(half3(n.x, max(n.y, 0.25), n.z));   // a grama nunca "olha" para dentro do chão
                float2 uvChao = i.dados.xy;
                half h = i.dados.z;

                // cor do gramado embaixo (mipmap mais alto: a média do lugar, sem o desenho da textura)
                half3 cor = SAMPLE_TEXTURE2D_LOD(_KxCor, sampler_KxCor, uvChao / max(_KxEscala, 0.01), 3).rgb * _KxCorTint.rgb;
                half4 ruido = SAMPLE_TEXTURE2D_LOD(_KxRuido, sampler_KxRuido, uvChao / max(_KxRuidoEscala, 0.1), 0);
                half seco = smoothstep(0.35, 0.8, ruido.r * 0.7 + ruido.g * 0.3) * 0.8;
                half vico = smoothstep(0.4, 0.1, ruido.r) * 0.4;
                cor = lerp(cor, cor * half3(1.4, 1.15, 0.55), seco) * (1.0 - vico * 0.45);
                // pé escuro (sombra das outras folhas), ponta mais clara e um pouco amarelada
                cor *= lerp(1.0 - _KxBaseEscura, 1.15, h);
                cor = lerp(cor, cor * half3(1.12, 1.08, 0.8), h * h * 0.5);

                InputData id = (InputData)0;
                id.positionWS = i.positionWS;
                id.positionCS = i.positionCS;
                id.normalWS = n;
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                id.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                id.fogCoord = i.fogFactor;
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);
                id.bakedGI = KxLuzDoCeu(i.positionWS, n, id.viewDirectionWS, i.positionCS.xy) * lerp(0.75, 1.05, h);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = saturate(cor);
                sd.metallic = 0;
                sd.specular = 0;
                sd.smoothness = 0.18 + 0.1 * h;
                sd.occlusion = lerp(0.75, 1.0, h);
                sd.alpha = 1;
                half4 c = UniversalFragmentPBR(id, sd);

                // contraluz: o sol atravessando a folha
                Light sol = GetMainLight(id.shadowCoord, id.positionWS, id.shadowMask);
                half olhando = pow(saturate(dot(-id.viewDirectionWS, sol.direction)), 3.0);
                c.rgb += sd.albedo * sol.color * sol.shadowAttenuation * olhando * h * 0.45;

                c.rgb = MixFog(c.rgb, i.fogFactor);
                c.rgb = any(isnan(c.rgb)) ? half3(0, 0, 0) : clamp(c.rgb, 0.0, 64.0);   // nada negativo/inválido para o bloom
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
    }
}
