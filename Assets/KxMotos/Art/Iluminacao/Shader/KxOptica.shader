// KxMotos — conjuntos ópticos das motos (faróis, setas, lanternas). URP 17, Forward/Forward+.
// A malha é a própria lente da moto (Resources/Optica, gerada por KxOpticaMedir), com a posição em milímetros da lâmpada
// no UV0. Cada pixel lança um raio para DENTRO da lâmpada e percorre o interior modelado em 3D por campos de distância
// (KxOpticaLayouts.hlsl): refletores metalizados, LEDs, lâmpadas com filamento, guias de luz. O refletor reflete de
// verdade (segundo raio): mostra os LEDs acesos, a carcaça e o ambiente. Por cima, a lente reflete o céu, o sol e as ruas.
Shader "KxMotos/Optica"
{
    Properties
    {
        [HideInInspector] _KxA("baixo, alto, posição, seta", Vector) = (0,0,0,0)
        [HideInInspector] _KxB("lanterna, freio, brilho, passos", Vector) = (0,0,1,40)
        [HideInInspector] _KxTom("temperatura de cor (rgb), assinatura", Vector) = (1,1,1,0)
        [HideInInspector] _KxC("curva esq, curva dir, sequência esq, sequência dir", Vector) = (0,0,1,1)
        [HideInInspector] _KxD("varredura da guia, branco nas setas, transmissão da lente, lâmpada de LED", Vector) = (1,0,1,0)
        [HideInInspector] _KxE("medidas do kit", Vector) = (0,0,6,0)
        [HideInInspector] _KxL0("lente 0", Vector) = (0,0,0,0)
        [HideInInspector] _KxL1("lente 1", Vector) = (0,0,0,0)
        [HideInInspector] _KxM0("objeto->lâmpada x", Vector) = (1000,0,0,0)
        [HideInInspector] _KxM1("objeto->lâmpada y", Vector) = (0,1000,0,0)
        [HideInInspector] _KxM2("objeto->lâmpada z", Vector) = (0,0,1000,0)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _KxA, _KxB, _KxTom, _KxC, _KxD, _KxE, _KxL0, _KxL1, _KxM0, _KxM1, _KxM2;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+6" "IgnoreProjector" = "True" }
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
            #pragma multi_compile_local_fragment KXL_XJ6_FAROL KXL_CB500X_FAROL KXL_TWISTER_FAROL KXL_BMW_FAROL KXL_MV_FAROL KXL_AFRICA_FAROL KXL_DUCATI_FAROL KXL_XJ6_LANT KXL_CB500X_LANT KXL_TWISTER_LANT KXL_AFRICA_LANT KXL_REFL KXL_BMW_TRAS KXL_MV_TRAS KXL_DUCATI_TRAS KXL_SETA_LAMPADA KXL_SETA_LED KXL_SETA_HONDA KXL_SETA_DUCATI KXL_H4 KXL_SETA_FITA KXL_CURVA KXL_KIT_PROJ KXL_LANT_LED KXL_LANT_INT KXL_CG160_FAROL KXL_CG160_LANT KXL_CG160_SETA
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "KxOpticaLayouts.hlsl"

            struct Atr { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 mm : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Var
            {
                float4 positionCS : SV_POSITION;
                float3 mm : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 camFog : TEXCOORD3;          // câmera no espaço da lâmpada (mm) e névoa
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
                o.mm = i.mm;
                float4 camOS = float4(TransformWorldToObject(GetCurrentViewPosition()), 1);
                o.camFog = float4(dot(_KxM0, camOS), dot(_KxM1, camOS), dot(_KxM2, camOS), ComputeFogFactor(vp.positionCS.z));
                return o;
            }

            // direção da lâmpada -> mundo (a matriz objeto->lâmpada é rotação + escala uniforme)
            float3 ParaMundo(float3 d)
            {
                float3 o = d.x * _KxM0.xyz + d.y * _KxM1.xyz + d.z * _KxM2.xyz;
                return normalize(TransformObjectToWorldDir(o, false));
            }
            float3 ParaLampada(float3 dWS)
            {
                float3 o = TransformWorldToObjectDir(dWS, false);
                return normalize(float3(dot(_KxM0.xyz, o), dot(_KxM1.xyz, o), dot(_KxM2.xyz, o)));
            }

            static const float3 AMBAR = float3(1., .15, .003), VERMELHO = float3(1., .020, .012), FOSFORO = float3(.80, .62, .10);

            static float kSeta;   // seta deste ponto (nas traseiras únicas a esquerda e a direita vêm em _KxA.x e _KxA.y)
            static float kSeq;    // quanto da sequência da seta já correu (1 = todos os segmentos)
            static float4 kA; static float2 kB;   // faróis (baixo, alto, posição) e traseira (lanterna, freio)

            float CurvaEm(float3 p)
            {
            #if defined(KXL_CURVA)
                return saturate(_KxC.x * 3 - clamp(round((15.5 - p.x) / 15.5), 0, 2));   // três estágios, o LED de fora primeiro
            #else
                return p.x < 0 ? _KxC.x : _KxC.y;
            #endif
            }
            float Sequencia(float3 p) { float2 g = Segmento(p); return saturate(kSeq * g.y - g.x); }

            // luz própria de cada material (linear, 1 = branco da tela) conforme os canais acesos; mu = cosseno com o eixo
            float3 Emite(float m, float mu, float3 p)
            {
                float lobo = .35 + .65 * mu * mu;
                float3 e = 0;
                if (m == M_LEDB || m == M_LENTEB) e = _KxTom.rgb * kA.x * 17 * lobo;
                else if (m == M_LEDA || m == M_LENTEA) e = _KxTom.rgb * kA.y * 22 * lobo;
                else if (m == M_LENTED) e = _KxTom.rgb * max(kA.x * 15, kA.y * 22) * lobo;
                else if (m == M_LEDC) e = _KxTom.rgb * CurvaEm(p) * 15 * lobo;
                else if (m == M_GUIA || m == M_GAZUL)
                {
                    float acesa = saturate((_KxD.x * 1.1 - NaGuia(p)) * 10);
                    e = _KxTom.rgb * kA.z * 3.4 * acesa;
                #if defined(KXL_AFRICA_FAROL)
                    e *= .82 + .30 * cos(atan2(p.y - 8, abs(p.x) - 80) * 40);          // os LEDs aparecem de leve no difusor
                #endif
                    if (m == M_GAZUL) e *= float3(.50, .80, 1.05) * .8;
                }
                else if (m == M_AMBAR) e = AMBAR * kSeta * Sequencia(p) * 9 * lobo + _KxTom.rgb * _KxD.y * 3.2 * lobo;
                else if (m == M_GAMBAR) e = AMBAR * kSeta * Sequencia(p) * 3.0;
                else if (m == M_VERM) e = VERMELHO * (kB.x * 3 + kB.y * 9);
                else if (m == M_FREIO) e = VERMELHO * (kB.x * .9 + kB.y * 11) * lobo;
                else if (m == M_PFREIO) e = VERMELHO * kB.y * 1.9;
                else if (m == M_GVERM) e = VERMELHO * (kB.x * .85 * saturate((_KxD.x * 1.1 - NaGuia(p)) * 10) + kB.y * 2.1);
                return e;
            }

            // filamento visto através do bulbo: distância entre o raio e cada filamento
            float3 Filamento(float3 o, float3 d)
            {
                float3 e = 0;
            #if FILAMENTOS > 0
                #if defined(KXL_XJ6_FAROL) || defined(KXL_H4)
                    float3 canal = float3(kA.x, kA.y, kA.z * .45);
                #elif defined(KXL_XJ6_LANT)
                    float3 canal = float3(kB.x * .3, kB.y, 0);
                #else
                    float3 canal = float3(kSeta, 0, 0);
                #endif
                [unroll] for (int i = 0; i < FILAMENTOS; i++)
                {
                    float t = max(0, dot((kFa[i] + kFb[i]) * .5 - o, d));
                    float k = Seg3(o + d * t, kFa[i], kFb[i]);
                    // o filamento é incandescente; o bulbo em volta brilha junto
                    // lâmpada de LED da oficina: no lugar do filamento, o chip branco
                    float3 nucleo = lerp(float3(1, .70, .38), _KxTom.rgb, _KxD.w), halo = lerp(float3(1, .60, .26), _KxTom.rgb, _KxD.w);
                #if defined(KXL_CG160_SETA)
                    nucleo *= float3(1, .36, .04); halo *= float3(1, .30, .02);      // lâmpada âmbar de 10 W atrás da lente cristal
                #endif
                    e += canal[i] * (nucleo * 34 * smoothstep(1.5, .2, k) + halo * (2.6 / (1 + k * k * .18) + .9 / (1 + k * k * .012)));
                }
            #endif
                return e;
            }

            // percorre o interior a partir de o na direção d; devolve (distância, material)
            float2 Percorrer(float3 o, float3 d, float t, int passos, float tMax)
            {
                float m = 0; float2 r = float2(1, M_PRETO);
                [loop] for (int i = 0; i < passos; i++)
                {
                    r = KxMapa(o + d * t);
                    m = r.y;
                    if (r.x < .10 + t * .0006 || t > tMax) break;
                    t += max(r.x, .12);
                }
                return float2(t, t > tMax ? 0 : m);
            }

            float3 NormalDe(float3 p)
            {
                const float2 e = float2(.28, -.28);
                return normalize(e.xyy * KxMapa(p + e.xyy).x + e.yyx * KxMapa(p + e.yyx).x + e.yxy * KxMapa(p + e.yxy).x + e.xxx * KxMapa(p + e.xxx).x + 1e-6);
            }

            void Base(float m, out float3 alb, out float f0, out float rug)
            {
                alb = float3(.018, .018, .020); f0 = .04; rug = .55;
                if (m == M_CINZA) { alb = .085; f0 = .10; rug = .42; }
                else if (m == M_CROMO) { alb = .02; f0 = .86; rug = .10; }
                else if (m == M_LEDB || m == M_LEDA) { alb = FOSFORO; rug = .4; }
                else if (m == M_GUIA) { alb = float3(.27, .28, .30); f0 = .06; rug = .18; }
                else if (m == M_GAZUL) { alb = float3(.03, .16, .36); f0 = .06; rug = .16; }
                else if (m == M_PFREIO) { alb = float3(.30, .010, .009); f0 = .05; rug = .25; }
                else if (m == M_LEDC) { alb = FOSFORO; rug = .4; }
                else if (m == M_FRISO) { alb = float3(.55, .03, .025); f0 = .05; rug = .2; }
                else if (m == M_AMBAR) { alb = float3(.42, .20, .03); rug = .4; }
                else if (m == M_VERM || m == M_FREIO) { alb = float3(.55, .20, .14); rug = .4; }
                else if (m == M_GVERM) { alb = float3(.42, .012, .010); f0 = .05; rug = .22; }
                else if (m == M_GAMBAR) { alb = float3(.60, .24, .025); f0 = .05; rug = .22; }
                else if (m == M_LENTEB || m == M_LENTEA || m == M_LENTED || m == M_BULBO) { alb = float3(.03, .032, .036); f0 = .09; rug = .06; }
            #if defined(KXL_CG160_SETA)
                if (m == M_BULBO) { alb = float3(.62, .22, .015); f0 = .06; rug = .12; }
            #endif
                if (m == M_PRISMA) { alb = float3(.40, .32, .30); f0 = .35; rug = .16; }
                else if (m == M_PLACA) { alb = .62; rug = .6; }
                else if (m == M_METAL) { alb = .10; f0 = .5; rug = .34; }
            }

            half4 Frag(Var i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                kL0 = _KxL0; kL1 = _KxL1; kA = _KxA; kSeta = _KxA.w; kSeq = _KxC.w;
            #if defined(KXL_MV_TRAS) || defined(KXL_DUCATI_TRAS) || defined(KXL_LANT_INT)
                kSeta = i.mm.x < 0 ? _KxA.x : _KxA.y; kSeq = i.mm.x < 0 ? _KxC.z : _KxC.w; kA = 0;
            #elif defined(KXL_XJ6_LANT) || defined(KXL_CB500X_LANT) || defined(KXL_TWISTER_LANT) || defined(KXL_AFRICA_LANT) || defined(KXL_LANT_LED) || defined(KXL_REFL) || defined(KXL_CG160_LANT)
                kSeta = 0; kA = 0;
            #elif defined(KXL_BMW_TRAS) || defined(KXL_SETA_LED) || defined(KXL_SETA_LAMPADA) || defined(KXL_SETA_DUCATI) || defined(KXL_SETA_FITA) || defined(KXL_SETA_HONDA) || defined(KXL_CG160_SETA)
                kA = 0;
            #endif
            #if !defined(KXL_CG160_LANT) && !defined(KXL_XJ6_LANT) && !defined(KXL_CB500X_LANT) && !defined(KXL_TWISTER_LANT) && !defined(KXL_AFRICA_LANT) && !defined(KXL_BMW_TRAS) && !defined(KXL_MV_TRAS) && !defined(KXL_DUCATI_TRAS) && !defined(KXL_LANT_INT) && !defined(KXL_LANT_LED)
                kB = 0;
            #else
                kB = _KxB.xy;
            #endif
                float3 nWS = normalize(i.normalWS), vWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float nv = saturate(dot(nWS, vWS));
                float2 uvTela = GetNormalizedScreenSpaceUV(i.positionCS);
                float3 o = i.mm, d = normalize(i.mm - i.camFog.xyz);
                float3 nL = ParaLampada(nWS);

                // relevo óptico da lente: canelado/almofadado nas lanternas vermelhas e na seta de lâmpada
                float3 dl = d;
            #if defined(KXL_XJ6_LANT)
                dl = normalize(d + float3(sin(o.x * 1.05) * .20, sin(o.y * .52) * .10, 0));
            #elif defined(KXL_SETA_LAMPADA)
                dl = normalize(d + float3(sin(o.x * 1.6) * .20, sin(o.y * 1.1) * .10, 0));
            #elif defined(KXL_CG160_LANT)
                dl = normalize(d + float3(sin(o.x * 1.75) * .085, sin(o.y * 1.75) * .085, 0));
            #elif defined(KXL_CB500X_LANT) || defined(KXL_TWISTER_LANT) || defined(KXL_AFRICA_LANT)
                dl = normalize(d + float3(sin(o.x * 2.1), sin(o.y * 2.1), 0) * .035);
            #endif
                dl = normalize(lerp(dl, refract(dl, nL, .94), .5));   // a lente desvia um pouco o raio (policarbonato fino)
                dl.z = min(dl.z, -.04);
                dl = normalize(dl);

                // luz que chega na lâmpada
                Light sol = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 amb = SampleSH(nWS);
                float3 adic = 0, adicDir = 0;
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS; inputData.normalizedScreenSpaceUV = uvTela;
                uint nl = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nl)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    float a = saturate(dot(nWS, l.direction)) * l.distanceAttenuation;
                    // a luz que sai desta própria lâmpada (a centímetros da lente) não conta como luz de fora
                    float3 c = l.color * a * step(l.distanceAttenuation, 16);
                    adic += c * min(1, 4 / max(max(c.r, max(c.g, c.b)), 1e-4));
                LIGHT_LOOP_END
            #endif

                // raio principal
                int passos = (int)_KxB.w;
                float2 r = Percorrer(o, dl, .4, passos, 420);
                float3 p = o + dl * r.x;
                float m = r.y;
                float3 n = NormalDe(p);
                if (dot(n, dl) > 0) n = normalize(n - dl * dot(n, dl) * 1.02);
                float3 alb; float f0, rug;
                Base(m, alb, f0, rug);
                if (m == M_PRISMA) alb *= .2 + 1.7 * saturate(dot(n, normalize(float3(.55, .7, .45))));
                float mu = saturate(-dl.z);
                float3 nMundo = ParaMundo(n);
                // quanto mais fundo, menos luz ambiente entra
                float fundo = saturate(1 - (Lente(p.xy) - p.z) / 190.);
                float entrada = .35 + .65 * fundo;
                float3 solCor = sol.color * sol.shadowAttenuation * sol.distanceAttenuation;
                float3 difusa = solCor * saturate(dot(nMundo, sol.direction)) * saturate(dot(nWS, sol.direction) * 2 + .1) + amb * entrada + adic * .5;
                float3 cor = alb * difusa;

                // reflexo do interior: no cromado e nos vidros, um segundo raio acha o que está na frente da superfície
                float3 rl = reflect(dl, n);
                float fr = f0 + (1 - f0) * pow(1 - saturate(dot(n, -dl)), 5) * (1 - rug * .8);
                float3 refl = 0; bool sai = true;
                if (m == M_CROMO && passos > 14)
                {
                    float2 r2 = Percorrer(p + n * .5, rl, .6, passos / 2, 130);
                    float3 p2 = p + rl * r2.x;
                    if (r2.y > 0 && p2.z < Lente(p2.xy))
                    {
                        float3 alb2; float f2, rg2; Base(r2.y, alb2, f2, rg2);
                        refl = Emite(r2.y, .8, p2) + (alb2 + f2 * .35) * (amb * .8 + solCor * .16 + adic * .4);
                        sai = false;
                    }
                    refl += Filamento(p, rl) * .75;
                #if defined(KXL_SETA_LED) || defined(KXL_SETA_HONDA) || defined(KXL_SETA_DUCATI) || defined(KXL_BMW_TRAS) || defined(KXL_LANT_INT)
                    // o copo em volta do LED da seta acende junto (nas pontas, onde ficam as setas dos conjuntos integrados)
                    #if defined(KXL_BMW_TRAS)
                        float ponta = step(6, p.x);
                    #elif defined(KXL_LANT_INT)
                        float ponta = step(24, abs(p.x));
                    #elif defined(KXL_SETA_HONDA)
                        float ponta = .30 + .70 * step(abs(p.x), 28) * step(abs(p.y), 7.5);
                    #elif defined(KXL_SETA_LED)
                        float ponta = .30 + .70 * step(abs(p.y), 6);
                    #else
                        float ponta = 1;
                    #endif
                    refl += (AMBAR * kSeta * Sequencia(p) * 3.2 + _KxTom.rgb * _KxD.y * 1.1) * ponta;
                #endif
                #if defined(KXL_CG160_LANT) || defined(KXL_CB500X_LANT) || defined(KXL_TWISTER_LANT) || defined(KXL_AFRICA_LANT) || defined(KXL_LANT_LED) || defined(KXL_BMW_TRAS) || defined(KXL_LANT_INT)
                    #if defined(KXL_BMW_TRAS)
                        float miolo = step(p.x, 5);
                    #elif defined(KXL_LANT_INT)
                        float miolo = step(abs(p.x), 24);
                    #else
                        float miolo = 1;
                    #endif
                    refl += VERMELHO * (kB.x * .30 + kB.y * 2.6) * miolo;
                #endif
                #if defined(KXL_CG160_FAROL) || defined(KXL_CB500X_FAROL) || defined(KXL_TWISTER_FAROL) || defined(KXL_AFRICA_FAROL) || defined(KXL_MV_FAROL) || defined(KXL_CURVA)
                    // o metalizado real espalha um pouco: o copo inteiro brilha em volta do reflexo nítido do LED
                    float alinha = saturate(dot(rl, normalize(kFoco)));
                    float canal = kReg < .5 ? kA.x : kReg < 1.5 ? kA.y : CurvaEm(p);
                #if defined(KXL_MV_FAROL) || defined(KXL_AFRICA_FAROL) || defined(KXL_CURVA)
                    canal *= 1.9;                       // refletores fundos: pouca área voltada para quem olha
                #endif
                    refl += _KxTom.rgb * canal * (3.6 * pow(alinha, 7) + .85 * alinha);
                #endif
                }
                if (sai)
                {
                    // sai pela lente: reflete o mundo; para dentro, o escuro da carcaça
                    float livre = smoothstep(-.25, .25, rl.z);
                    float3 rWS = ParaMundo(rl);
                    refl += GlossyEnvironmentReflection(rWS, i.positionWS, rug, 1, uvTela) * lerp(.10, 1, livre) * entrada;
                    float3 hs = normalize(sol.direction + ParaMundo(-dl));
                    refl += solCor * livre * pow(saturate(dot(nMundo, hs)), 2 / max(.02, rug * rug)) * .35 / max(.1, rug);
                }
                cor += refl * fr;

                float3 em = Emite(m, mu, p) + (m == M_BULBO ? Filamento(p, dl) : 0);
            #if FILAMENTOS > 0
                if (m != M_BULBO) em += Filamento(o, dl) * .05;           // halo da lâmpada na frente do refletor
            #endif
                if (m == M_LENTEB || m == M_LENTEA || m == M_LENTED)
                {
                    // lente condensadora: apagada, amplia o LED (quadrado amarelo); acesa, o miolo concentra a luz
                    float c = saturate(dot(n, -dl));
                    cor += FOSFORO * .40 * smoothstep(.955, .985, c) * (amb + solCor * .4 + adic * .4);
                    em *= .16 + 1.25 * smoothstep(.55, .98, c);
                }
                // luz que os emissores espalham dentro da carcaça
                float3 canalB = _KxTom.rgb * (kA.x * .55 + kA.y * .75 + kA.z * .10);
                canalB += _KxTom.rgb * (CurvaEm(i.mm) * .5 + _KxD.y * .25);
                float3 interna = (canalB + AMBAR * kSeta * kSeq * .65 + VERMELHO * (kB.x * .22 + kB.y * .9)) * (.25 + .75 * saturate(n.z * .6 + .5));
                cor += (alb + .03) * interna * .42;
            #if defined(KXL_REFL)
                // catadióptrico: devolve a luz para quem ilumina (faróis atrás da moto)
                cor += float3(.8, .75, .7) * (adic * 1.6 + solCor * .10);
            #endif

                // atravessa a lente de volta
                cor = cor * LENTE_COR * LENTE_COR * _KxD.z * _KxD.z + em * _KxB.z * LENTE_COR * _KxD.z;   // _KxD.z: lente fumê da oficina
                // miolo do LED/filamento colorido satura para o claro, como no olho e na câmera
                float quente = max(0, max(cor.r, max(cor.g, cor.b)) - 2.2);
                cor += quente * saturate(1 - 8 * cor.g / max(cor.r, 1e-3)) * float3(.02, .055, .035);
                // névoa leve do policarbonato aceso
                cor += LENTE_COR * (interna * .022 + AMBAR * kSeta * kSeq * .10) * _KxB.z;
                // lente vermelha/âmbar também espalha a luz de fora no próprio plástico
                float3 massa = LENTE_COR.g < .5 ? LENTE_COR * .10 : 0;
                cor += massa * .8 * (solCor * saturate(dot(nWS, sol.direction)) + amb + adic);

                // superfície externa da lente
                float f = min(.04 + .96 * pow(1 - nv, 5), .6);
                float3 rv = reflect(-vWS, nWS);
                float3 ext = min(GlossyEnvironmentReflection(rv, i.positionWS, .03, 1, uvTela), 6);
                float3 hv = normalize(vWS + sol.direction);
                float esp = pow(saturate(dot(nWS, hv)), 2600) * 42 * step(0, dot(nWS, sol.direction));
                cor = cor * (1 - f) + ext * f + solCor * esp * (.04 + .96 * pow(1 - saturate(dot(vWS, hv)), 5));
                cor = MixFog(cor, i.camFog.w);
                return half4(clamp(cor, 0, 60), 1);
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
