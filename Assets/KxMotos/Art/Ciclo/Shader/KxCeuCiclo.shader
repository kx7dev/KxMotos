// KxMotos — céu do ciclo de dia e noite (skybox). Controlado por KxCicloDia.cs.
// De dia usa o HDRI do jogo (nuvens reais), girado para o sol do HDRI ficar no rumo do sol de verdade; o disco
// do sol que vem "impresso" na foto é apagado e o sol é desenhado na posição real da luz. No nascer e no pôr do
// sol o céu escurece e esquenta perto do horizonte; à noite fica azul-escuro, com as nuvens quase apagadas e o céu
// REAL: as 9 mil estrelas do Yale Bright Star Catalogue nas posições, brilhos e cores verdadeiras, a Via Láctea
// (panorama ESO/S. Brunier, CC BY 4.0) e a Lua com o mapa da NASA (LRO/LROC) e fase pela direção do sol. O céu é
// girado pela latitude (_KxLatitude) e pela hora sideral (_KxLST): as estrelas andam durante a noite como de verdade.
// Cada estrela é desenhada como um ponto do tamanho de um pixel (nítida em qualquer resolução). Perto do horizonte a
// luz da cidade apaga as estrelas fracas e deixa um brilho alaranjado. Mesmo mapeamento do Skybox/Panoramic.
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
        [NoScaleOffset] _KxEstrelas ("Estrelas (células: posição, brilho, cor)", 2D) = "black" {}
        [NoScaleOffset] _KxViaLactea ("Via Láctea (coordenadas galácticas)", 2D) = "black" {}
        [NoScaleOffset] _KxLua ("Mapa da Lua", 2D) = "grey" {}
        _KxLatitude ("Latitude do lugar (graus)", Float) = -23.5
        _KxLST ("Hora sideral local (horas)", Float) = 18
        _KxViaLacteaForca ("Brilho da Via Láctea", Float) = 0.7
        _KxPoluicao ("Luz da cidade no horizonte", Float) = 1
        _KxPoluicaoCor ("Cor da luz da cidade", Color) = (0.06, 0.035, 0.015, 1)
        _KxLuaRaio ("Raio da Lua (graus)", Float) = 0.32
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
            TEXTURE2D(_KxEstrelas); SAMPLER(sampler_point_clamp_KxEstrelas);
            TEXTURE2D(_KxViaLactea); SAMPLER(sampler_KxViaLactea);
            TEXTURE2D(_KxLua); SAMPLER(sampler_KxLua);
            float _Rotation, _Exposure, _SolTam, _HorizonteForca, _Noite, _Estrelas;
            float4 _Tint, _HdriSolDir, _SolDir, _SolCor, _Horizonte, _NoiteCor, _NoiteHorizonte, _LuaDir, _LuaCor;
            float _KxLatitude, _KxLST, _KxViaLacteaForca, _KxPoluicao, _KxLuaRaio;
            float4 _KxPoluicaoCor;
            #define KX_EST_W 2048.0
            #define KX_EST_H 1024.0

            // direção no mundo (x leste, y para cima, z norte) -> vetor equatorial J2000 (x: AR 0h, y: AR 6h, z: polo norte)
            float3 KxEquatorial(float3 d)
            {
                float lat = radians(_KxLatitude);
                float3 polo = float3(0, sin(lat), cos(lat));        // polo norte celeste
                float3 meridiano = float3(0, cos(lat), -sin(lat));  // equador celeste no meridiano
                float sinDec = dot(d, polo);
                float ha = atan2(dot(d, float3(-1, 0, 0)), dot(d, meridiano));   // ângulo horário (para oeste)
                float ra = radians(_KxLST * 15.0) - ha;
                float cosDec = sqrt(saturate(1.0 - sinDec * sinDec));
                return float3(cosDec * cos(ra), cosDec * sin(ra), sinDec);
            }

            // cor da estrela pelo índice B-V (azul-esbranquiçada ... branca ... alaranjada ... avermelhada)
            float3 KxCorBV(float bv)
            {
                float3 c = lerp(float3(0.62, 0.74, 1.0), float3(1.0, 0.98, 0.95), saturate((bv + 0.3) / 0.9));
                c = lerp(c, float3(1.0, 0.78, 0.52), saturate((bv - 0.6) / 0.9));
                c = lerp(c, float3(1.0, 0.62, 0.38), saturate((bv - 1.5) / 0.5));
                return c;
            }

            // estrelas do catálogo: procura nas 3x3 células em volta e desenha cada uma como um ponto (≈ 1 pixel)
            float3 KxEstrelas(float3 eq, float pix, float altura)
            {
                float ra = atan2(eq.y, eq.x); ra += ra < 0 ? 2.0 * PI : 0.0;
                float dec = asin(clamp(eq.z, -1, 1));
                float2 cel = float2(ra / (2.0 * PI) * KX_EST_W, (dec / PI + 0.5) * KX_EST_H);
                float2 c0 = floor(cel);
                // limite de magnitude: céu de cidade (≈ 4,5 no horizonte, ≈ 6,2 no zênite)
                float limite = lerp(4.3, 6.2, saturate(altura * 2.2));
                float3 soma = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                [unroll] for (int i = -1; i <= 1; i++)
                {
                    float2 c = float2(fmod(c0.x + i + KX_EST_W, KX_EST_W), clamp(c0.y + j, 0, KX_EST_H - 1));
                    float4 s = SAMPLE_TEXTURE2D_LOD(_KxEstrelas, sampler_point_clamp_KxEstrelas, (c + 0.5) / float2(KX_EST_W, KX_EST_H), 0);
                    if (s.a <= 0.002) continue;
                    float sra = (c.x + s.r) / KX_EST_W * 2.0 * PI;
                    float sdec = ((c.y + s.g) / KX_EST_H - 0.5) * PI;
                    float3 sv = float3(cos(sdec) * cos(sra), cos(sdec) * sin(sra), sin(sdec));
                    float ang = length(sv - eq);                      // ≈ ângulo (rad) para ângulos pequenos
                    float mag = 7.0 - s.b * 9.0;
                    float bv = (s.a * 255.0 - 1.0) / 254.0 * 2.4 - 0.4;
                    float vis = pow(10.0, -0.4 * mag * 0.45);         // brilho percebido (mag 0 = 1)
                    vis *= saturate((limite - mag) * 0.8);            // luz da cidade apaga as mais fracas
                    // cintilação: mais forte perto do horizonte
                    float fase = frac(c.x * 0.1031 + c.y * 0.0973) * 40.0;
                    vis *= 1.0 + 0.35 * (1.0 - saturate(altura * 2.0)) * sin(_Time.y * (6.0 + frac(fase) * 7.0) + fase);
                    float t = ang / pix;
                    float psf = exp(-t * t * 1.4) + exp(-t * 0.8) * 0.03 * saturate(vis - 0.6);
                    soma += KxCorBV(bv) * vis * psf;
                }
                return soma;
            }

            // Via Láctea: equatorial J2000 -> galáctico (matriz padrão IAU)
            float3 KxViaLactea(float3 eq, float3 deq_dx, float3 deq_dy)
            {
                const float3x3 eqGal = float3x3(-0.0548755604, -0.8734370902, -0.4838350155,
                                                 0.4941094279, -0.4448296300,  0.7469822445,
                                                -0.8676661490, -0.1980763734,  0.4559837762);
                float3 g = mul(eqGal, eq);
                float l = atan2(g.y, g.x), b = asin(clamp(g.z, -1, 1));
                float2 uv = float2(0.5 - l / (2.0 * PI), 0.5 + b / PI);
                float2 dx = float2(length(deq_dx), length(deq_dx)) / PI * 0.5, dy = float2(length(deq_dy), length(deq_dy)) / PI * 0.5;
                return SAMPLE_TEXTURE2D_GRAD(_KxViaLactea, sampler_KxViaLactea, uv, dx, dy).rgb;
            }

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

                // noite: gradiente azul-escuro, nuvens apagadas, céu real (estrelas, Via Láctea, Lua)
                half3 noite = lerp(_NoiteHorizonte.rgb, _NoiteCor.rgb, saturate(d.y * 1.6));
                noite += hdri * 0.0025 * float3(0.6, 0.7, 1.0);                    // nuvens bem fracas
                float nuvem = saturate(dot(hdri, float3(0.3, 0.59, 0.11)) * 0.9);   // nuvens tapam estrelas
                float3 lua = normalize(_LuaDir.xyz);
                float dl = dot(d, lua);
                UNITY_BRANCH
                if (_Noite > 0.01)
                {
                    float alt = saturate(d.y);
                    float3 eq = KxEquatorial(d);
                    float pix = max(length(fwidth(d)), 1e-5);
                    // brilho da Lua no céu (some com as estrelas fracas e a Via Láctea perto dela)
                    float claraoLua = saturate(lua.y * 4.0) * (pow(saturate(dl), 8.0) * 0.6 + 0.25);
                    float3 est = KxEstrelas(eq, pix, alt) * acima;
                    float3 vl = KxViaLactea(eq, ddx(eq), ddy(eq)) * _KxViaLacteaForca * smoothstep(0.02, 0.35, d.y) * (1.0 - claraoLua * 0.8);
                    noite += (est * 4.5 * _Estrelas * (1.0 - claraoLua * 0.5) + vl) * (1.0 - nuvem);
                    // luz da cidade: brilho alaranjado baixo no horizonte
                    noite += _KxPoluicaoCor.rgb * _KxPoluicao * pow(1.0 - alt, 5.0) * acima;

                    // Lua: disco com o mapa real e a fase pela direção do sol
                    float raio = radians(_KxLuaRaio);
                    UNITY_BRANCH
                    if (dl > cos(raio * 1.2))
                    {
                        float3 dir0 = normalize(cross(float3(0, 1, 0), lua) + float3(1e-5, 0, 0));
                        float3 up0 = cross(lua, dir0);
                        float3 dd = d - lua * dl;
                        float2 p = float2(dot(dd, dir0), dot(dd, up0)) / sin(raio);
                        float r2 = dot(p, p);
                        float borda = saturate((1.0 - sqrt(r2)) * sin(raio) / pix * 1.5);   // borda sem serrilhado
                        if (r2 < 1.0)
                        {
                            float3 nl = float3(p.x, p.y, sqrt(1.0 - r2));      // normal na Lua (z para quem olha)
                            float3 nW = dir0 * nl.x + up0 * nl.y - lua * nl.z;
                            float luz = saturate(dot(nW, sol) * 1.15);
                            float2 uvL = float2(0.5 + atan2(nl.x, nl.z) / (2.0 * PI), 0.5 + asin(nl.y) / PI);
                            half3 mapa = SAMPLE_TEXTURE2D_LOD(_KxLua, sampler_KxLua, uvL, 0).rgb;
                            half3 corLua = mapa * (luz * _LuaCor.rgb * 3.2 + 0.012);   // + luz da Terra no lado escuro
                            noite = lerp(noite, corLua * acima, borda);
                        }
                    }
                    // halo da Lua (atmosfera)
                    noite += _LuaCor.rgb * pow(saturate(dl), 400.0) * 0.06 * acima;
                }
                cor = lerp(cor, noite, _Noite);
                return half4(cor, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
