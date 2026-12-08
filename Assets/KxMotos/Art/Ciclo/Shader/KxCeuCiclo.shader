// KxMotos — céu do ciclo de dia e noite (skybox). Controlado por KxCicloDia.cs.
// De dia usa o HDRI do jogo (nuvens reais), girado para o sol do HDRI ficar no rumo do sol de verdade; o disco
// do sol que vem "impresso" na foto é apagado e o sol é desenhado na posição real da luz. No nascer e no pôr do
// sol o céu escurece e esquenta perto do horizonte; à noite fica azul-escuro, com as nuvens quase apagadas,
// estrelas e lua. Mesmo mapeamento do Skybox/Panoramic (latitude/longitude).
Shader "KxMotos/CeuCiclo"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("HDRI (lat/long)", 2D) = "grey" {}
        _Rotation ("Rotação do HDRI (graus)", Float) = 0
        _Exposure ("Exposição do HDRI", Float) = 1
        _Tint ("Tom do HDRI", Color) = (1,1,1,1)
        _HdriSolDir ("Sol impresso no HDRI (direção no HDRI)", Vector) = (0.56, 0.74, -0.38, 0)
        _SolDir ("Sol (direção, mundo)", Vector) = (0, 1, 0, 0)
        _SolCor ("Cor e brilho do sol", Color) = (60, 55, 48, 1)
        _SolTam ("Tamanho do disco do sol (cosseno)", Float) = 0.99996
        _Horizonte ("Cor do horizonte (nascer/pôr)", Color) = (1, 0.45, 0.15, 1)
        _HorizonteForca ("Força do horizonte quente", Float) = 0
        _Noite ("Noite (0..1)", Float) = 0
        _NoiteCor ("Céu da noite (zênite)", Color) = (0.004, 0.008, 0.02, 1)
        _NoiteHorizonte ("Céu da noite (horizonte)", Color) = (0.02, 0.03, 0.05, 1)
        _LuaDir ("Lua (direção, mundo)", Vector) = (0, 1, 0, 0)
        _LuaCor ("Cor e brilho da lua", Color) = (1.2, 1.25, 1.35, 1)
        _Estrelas ("Brilho das estrelas", Float) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Rotation, _Exposure, _SolTam, _HorizonteForca, _Noite, _Estrelas;
            float4 _Tint, _HdriSolDir, _SolDir, _SolCor, _Horizonte, _NoiteCor, _NoiteHorizonte, _LuaDir, _LuaCor;

            struct Atributos { float4 posicao : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varia { float4 posicaoCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            float3 GirarY(float3 v, float graus)
            {
                float a = radians(graus), s = sin(a), c = cos(a);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            Varia vert(Atributos e)
            {
                Varia o;
                UNITY_SETUP_INSTANCE_ID(e);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posicaoCS = TransformObjectToHClip(e.posicao.xyz);
                o.dir = e.posicao.xyz;
                return o;
            }

            float2 LatLong(float3 n)
            {
                float lat = acos(clamp(n.y, -1, 1));
                float lon = atan2(n.z, n.x);
                return float2(0.5, 1.0) - float2(lon, lat) * float2(0.5 / PI, 1.0 / PI);
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varia i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 dh = GirarY(d, _Rotation);                 // direção no espaço do HDRI
                float2 uv = LatLong(dh);
                // sem costura no meio do panorama: gradiente contínuo
                float2 duvx = ddx(uv), duvy = ddy(uv);
                if (abs(duvx.x) > 0.5) duvx.x = 0; if (abs(duvy.x) > 0.5) duvy.x = 0;
                half3 hdri = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, uv, duvx, duvy).rgb;
                // apaga o sol impresso na foto (até ~2,5° dele): limita o brilho ao do céu em volta
                float perto = smoothstep(0.9988, 0.99995, dot(dh, normalize(_HdriSolDir.xyz)));
                hdri = lerp(hdri, min(hdri, 3.0), perto);
                half3 cor = hdri * _Exposure * _Tint.rgb;

                // nascer/pôr do sol: horizonte quente, mais forte para o lado do sol
                float3 sol = normalize(_SolDir.xyz);
                float altura = saturate(1.0 - abs(d.y) * 3.0);
                float ladoSol = pow(saturate(dot(normalize(float3(d.x, 0, d.z) + 1e-4), normalize(float3(sol.x, 0, sol.z) + 1e-4)) * 0.5 + 0.5), 3.0);
                cor = lerp(cor, cor * _Horizonte.rgb * 2.2, saturate(_HorizonteForca * altura * (0.35 + 0.65 * ladoSol)));

                // sol de verdade (disco + halo), só acima do horizonte
                float ds = dot(d, sol);
                float disco = smoothstep(_SolTam, _SolTam + 0.00002, ds);
                float halo = pow(saturate(ds), 600.0) * 0.6 + pow(saturate(ds), 40.0) * 0.08;
                float acima = smoothstep(-0.02, 0.02, d.y);
                cor += _SolCor.rgb * (disco + halo * 0.02) * acima * (1.0 - _Noite);

                // noite: gradiente azul-escuro, nuvens apagadas, estrelas e lua
                half3 noite = lerp(_NoiteHorizonte.rgb, _NoiteCor.rgb, saturate(d.y * 1.6));
                noite += hdri * 0.0025 * float3(0.6, 0.7, 1.0);                    // nuvens bem fracas
                float3 celula = floor(d * 380.0);
                float h = Hash(celula);
                float estrela = step(0.9985, h) * saturate(d.y * 4.0) * (0.4 + 0.6 * frac(h * 91.7));
                float nuvem = saturate(dot(hdri, float3(0.3, 0.59, 0.11)) * 0.9);   // nuvens tapam estrelas
                noite += estrela * _Estrelas * (1.0 - nuvem) * float3(0.9, 0.95, 1.0) * 1.6;
                float3 lua = normalize(_LuaDir.xyz);
                float dl = dot(d, lua);
                noite += _LuaCor.rgb * (smoothstep(0.99975, 0.99985, dl) * 6.0 + pow(saturate(dl), 200.0) * 0.08) * acima;
                cor = lerp(cor, noite, _Noite);
                return half4(cor, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
