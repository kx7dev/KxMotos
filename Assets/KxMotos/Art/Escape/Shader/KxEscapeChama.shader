// KxMotos — chama de afterfire. Volume de verdade: cada pixel percorre o gás que saiu da boca, parcela por parcela.
// A posição de cada parcela vem da cinemática (jato que freia no ar + vento relativo da moto), então a chama nasce presa na
// ponteira, descola quando a queima acaba e é levada para trás com a velocidade. Sem textura de fogo e sem planos cruzados.
Shader "KxMotos/EscapeChama"
{
    Properties
    {
        [HideInInspector] _KxRuido("ruído 3D", 3D) = "" {}
        [HideInInspector] _KxPassos("passos", Float) = 18
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Chama"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _KX_PROF
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_KxRuido); SAMPLER(sampler_KxRuido);
            CBUFFER_START(UnityPerMaterial)
                float _KxPassos;
            CBUFFER_END
            float4x4 _KxMundoBoca;      // mundo -> boca (z sai do cano, metros, sem escala)
            float4 _KxTempo;            // idade, injeção, duração, semente
            float4 _KxForma;            // raio da boca, alcance do jato (v0*tau), tau do arrasto, energia
            float4 _KxAr;               // velocidade do ar vista pela boca (m/s, espaço da boca), riqueza
            float4 _KxCorA, _KxCorB;    // rgb; A.w = 1 quando personalizada; B.w = intensidade
            float4 _KxMin, _KxMax;      // caixa do volume no espaço da boca

            struct Atr { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Var { float4 positionCS : SV_POSITION; float3 boca : TEXCOORD0; float3 olho : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Var Vert(Atr i)
            {
                Var o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                o.boca = mul(_KxMundoBoca, float4(ws, 1)).xyz;
                o.olho = mul(_KxMundoBoca, float4(GetCurrentViewPosition(), 1)).xyz;
                return o;
            }

            float Ruido(float3 p) { return SAMPLE_TEXTURE3D_LOD(_KxRuido, sampler_KxRuido, p, 0).r; }

            // idade da parcela que está em z: inverte z(a) = L(1-e) + Wz(a - tau(1-e))
            float Idade(float z, out float lev)
            {
                float L = _KxForma.y, tau = _KxForma.z, w = _KxAr.z;
                float a = -tau * log(max(.015, 1 - z / (L * 1.02)));
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float e = exp(-a / tau); float f = L * (1 - e) + w * (a - tau * (1 - e)) - z; float d = L * e / tau + w * (1 - e);
                    a = clamp(a - f / max(d, .4), 0, .6);
                }
                lev = a - tau * (1 - exp(-a / tau)); return a;
            }

            // emissão (rgb) e densidade óptica (a) num ponto do espaço da boca
            float4 Gas(float3 p)
            {
                float t = _KxTempo.x, inj = _KxTempo.y, dur = _KxTempo.z, sem = _KxTempo.w, rb = _KxForma.x, en = _KxForma.w, riq = _KxAr.w;
                // a frente do gás não é um plano: o meio vai na frente e a borda rasga
                float2 ql = p.xy / (rb + .17 * max(p.z, 0)); float fr = Ruido(float3(p.xy, p.z * .6) * (.16 / rb) + float3(sem * .37, sem * .61, t * 1.9));
                float lev; float a = Idade(max(p.z, 0) * (1 + .13 * min(dot(ql, ql), 2.2) + (fr - .45) * .34), lev);
                float te = t - a;                                                        // quando esta parcela saiu da boca
                float jan = smoothstep(-.004, .004, te) * (1 - smoothstep(inj * .45, inj, te));
                if (jan <= .002) return 0;
                float2 q = p.xy - _KxAr.xy * lev;
                float r = length(q);
                float R = rb * (.86 + .25 * en) + p.z * (.135 + .05 * en) + .030 * sqrt(max(a, 0)) * en;
                float n1 = Ruido(float3(q * (.34 / R), te * 9.0 + a * 2.2) * .9 + sem * float3(.37, .71, .13));
                float n2 = Ruido(float3(q * (.95 / R) + n1 * .25, te * 25.0 - a * 5.5) + sem * float3(.91, .17, .53));
                float vel = saturate(a / (dur * .55));                                   // 0 recém-saído, 1 dissipando
                float d = 1 - pow(saturate(r / (R * (.80 + .55 * n1))), 1.6);
                d = saturate(d + (n1 - .52) * lerp(.55, 1.9, vel) + (n2 - .5) * lerp(.30, 1.15, vel) - vel * .34);
                d *= jan * (1 - smoothstep(.75, 1.0, a / dur)) * saturate((1.7 - r / R) * 1.8);
                if (d <= .001) return 0;
                float calor = exp(-a / (dur * .42));
                float nucleo = saturate(1 - r / (R * .52)) * calor;
                // fuligem quente: corpo negro de ~1400 K nas pontas a ~2100 K no miolo; a frente pobre é azul e fraca
                float tk = lerp(1330, 2120, saturate(d * .65 + nucleo * .55) * (.45 + .55 * calor));
                float3 fulig = float3(1, 1.757 * exp(-2813.0 / tk), 3.885 * exp(-7355.0 / tk)) * pow(saturate((tk - 1150) / 950), 2.4);
                float azul = (exp(-p.z / (rb * (1.1 + 3.4 * (1 - riq)))) * .9 + (1 - riq) * .45) * lerp(1, .42, riq);
                float3 frente = lerp(float3(.07, .20, .95), float3(.30, .55, 1.0), nucleo) * azul * (.16 + .30 * calor);
                float3 cor = fulig * riq * (4.2 + 8.5 * nucleo) + frente * (1 - .55 * riq * saturate(p.z / (rb * 5)));
                cor += lerp(float3(.75, .86, 1.0), float3(1.0, .80, .48), smoothstep(.25, .5, riq)) * nucleo * nucleo * en * 2.2 * exp(-p.z / (rb * 7));
                if (_KxCorA.w > .5)
                {
                    // cosmética: mesma estrutura, turbulência e luz; só a cor muda. O miolo segue quase branco.
                    float lum = dot(cor, float3(.30, .55, .15)) + .10 * calor;
                    float3 c = lerp(_KxCorB.rgb, _KxCorA.rgb, saturate(calor * .75 + nucleo * .6 - vel * .25));
                    cor = lerp(lerp(c * c, c, .65) * lum * 2.0, (c * .35 + .65) * lum * 1.6, saturate(nucleo * nucleo * 1.25));
                }
                return float4(cor * d, d * .10 * riq * vel);
            }

            float4 Frag(Var i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 dir = i.boca - i.olho; float dist = length(dir); dir /= dist;
                float3 inv = 1 / (abs(dir) < 1e-5 ? 1e-5 : dir), s0 = (_KxMin.xyz - i.olho) * inv, s1 = (_KxMax.xyz - i.olho) * inv, sx = max(s0, s1);
                float tmax = min(sx.x, min(sx.y, sx.z));                // saída do raio pela caixa que envolve a chama
                #if defined(_KX_PROF)
                    float2 uv = GetNormalizedScreenSpaceUV(i.positionCS); float raw = SampleSceneDepth(uv);
                    float3 ws = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                    tmax = min(tmax, length(mul(_KxMundoBoca, float4(ws, 1)).xyz - i.olho));
                #endif
                // não passa do plano da boca (atrás dele é metal); dentro do disco continua para o interior do cano
                float tz = dir.z < -1e-4 ? -i.olho.z / dir.z : 1e6; bool dentro = false;
                if (tz <= tmax + .002 && tz > 0) { float2 e = (i.olho + dir * tz).xy; dentro = length(e) < _KxForma.x * .95; tmax = tz; }
                float passos = _KxPassos, ds = max(0, tmax - dist) / passos;
                float jit = InterleavedGradientNoise(i.positionCS.xy, 0);
                float3 soma = 0; float trans = 1, escala = 1 / (_KxForma.x * 2.0 + .012);
                [loop] for (int k = 0; k < (int)passos; k++)
                {
                    float3 p = i.olho + dir * (dist + ds * (k + jit)); if (p.z < 0) break;
                    float4 g = Gas(p); soma += g.rgb * trans * ds * escala; trans *= exp(-g.a * ds * escala * 6);
                }
                if (dentro)
                {
                    // garganta: o gás queimando dentro da ponteira, visto pela boca
                    float3 b = i.olho + dir * tmax; float4 g = Gas(float3(b.xy * .8, .001));
                    float luz = exp(-max(0, _KxTempo.x - _KxTempo.y) / (_KxTempo.z * .12)) * smoothstep(0, .006, _KxTempo.x);
                    soma += (g.rgb * .9 + (_KxCorA.w > .5 ? _KxCorA.rgb * .4 : lerp(float3(.10, .22, .8), float3(1, .40, .09), smoothstep(.28, .48, _KxAr.w))) * .22 * luz * _KxForma.w) * trans;
                }
                return float4(soma * _KxCorB.w, saturate(1 - trans));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
