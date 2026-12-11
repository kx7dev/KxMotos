#ifndef KX_MOTO_PASSE
#define KX_MOTO_PASSE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct Atr { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
struct Var
{
    float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; half3 normalWS : TEXCOORD2; half4 tangentWS : TEXCOORD3;
    float4 posM : TEXCOORD4;         // posição na própria peça em metros (flocos) e névoa
    half3 sh : TEXCOORD5;
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    half3 luzVertice : TEXCOORD6;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO
};

Var Vert(Atr i)
{
    Var o = (Var)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexPositionInputs vp = GetVertexPositionInputs(i.positionOS.xyz); VertexNormalInputs vn = GetVertexNormalInputs(i.normalOS, i.tangentOS);
    o.positionCS = vp.positionCS; o.positionWS = vp.positionWS; o.normalWS = vn.normalWS; o.tangentWS = half4(vn.tangentWS, i.tangentOS.w * GetOddNegativeScale()); o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
    float4x4 m = GetObjectToWorldMatrix(); float3 esc = float3(length(m._m00_m10_m20), length(m._m01_m11_m21), length(m._m02_m12_m22)); o.posM = float4(i.positionOS.xyz * esc, ComputeFogFactor(vp.positionCS.z));
    o.sh = SampleSHVertex(o.normalWS);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    o.luzVertice = VertexLighting(vp.positionWS, vn.normalWS);
#endif
    return o;
}

float Hash1(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
float3 Hash3(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
float Ruido(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash1(i), Hash1(i + float2(1, 0)), f.x), lerp(Hash1(i + float2(0, 1)), Hash1(i + float2(1, 1)), f.x), f.y); }

// flocos metálicos: cada célula de ~0,4 mm é uma plaquinha com inclinação própria; some com a distância (sem cintilar)
half Floco(float3 posM, half3 N, out half3 nf)
{
    float tam = max(_FlocoTam, .0002); float3 q = posM / tam; float px = max(length(ddx(q)), length(ddy(q))); half perto = saturate(1.35 - px * .75);
    float3 h = Hash3(floor(q) + 17); nf = normalize(N + (half3(h) - .5) * .85); return perto * step(.45, h.z);
}

struct Raspado { half marca, tinta, fundo, risco; half3 nrm; };
// Riscos onde a peça encostou: só na faixa junto ao plano do asfalto, virada para ele, correndo no sentido do movimento
Raspado Raspar(float3 positionWS, half3 N)
{
    Raspado r = (Raspado)0; r.nrm = N; if (_Raspa.x <= .0005) return r;
    float4x4 M = _KxMotosInv[(int)(_Raspa.w + .5)]; float3 p = mul(M, float4(positionWS, 1)).xyz; float3 n = mul((float3x3)M, N); float3 np = _RaspaPlano.xyz; float d = dot(np, p) + _RaspaPlano.w; float faixa = max(_Raspa.y, .002);
    if (d > faixa * 1.8) return r;
    float3 ao = normalize(cross(np, float3(1, 0, 0))); float u = p.x, v = dot(p, ao); float largo = Ruido(float2(u * 95, v * 9)), medio = Ruido(float2(u * 420 + 7, v * 22)), fino = Ruido(float2(u * 1500 + 31, v * 46));
    half virada = smoothstep(-.35, .45, -dot(normalize(n), np)); half perto = 1 - saturate((d + (largo - .5) * faixa * 1.1) / faixa); r.marca = saturate(perto * virada * 1.35);
    half traco = saturate(medio * .55 + fino * .6 - .12); r.risco = smoothstep(1.02 - r.marca * .95, 1.10 - r.marca * .55, traco + .18 * largo) * step(.01, r.marca);
    r.tinta = smoothstep(.42, .78, r.marca * (.62 + .6 * _Raspa.x) + (traco - .5) * .5) * smoothstep(.02, .22, _Raspa.x); r.fundo = smoothstep(.66, .95, r.marca * (.5 + .75 * _Raspa.x) + (largo - .5) * .4) * smoothstep(.25, .6, _Raspa.x);
    half inc = (Ruido(float2((u + .0006) * 420 + 7, v * 22)) - medio) * 1.6 + (Ruido(float2((u + .0002) * 1500 + 31, v * 46)) - fino) * .8; float3 ladoWS = normalize(mul(float3(1, 0, 0), (float3x3)M)); r.nrm = normalize(N - ladoWS * inc * saturate(r.marca * 1.4) * .55); return r;
}

half4 Frag(Var i, bool face : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i); UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); half alfa = tex.a * _BaseColor.a;
#ifdef _ALPHATEST_ON
    clip(alfa - _Cutoff);
#endif
    half3 N = normalize(i.normalWS) * (face ? 1 : -1); half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
#ifdef _NORMALMAP
    half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); half3 T = normalize(i.tangentWS.xyz + 1e-5), B = cross(N, T) * i.tangentWS.w; N = normalize(nt.x * T + nt.y * B + nt.z * N);
#endif
    half lum = dot(tex.rgb, half3(.3, .59, .11)); half3 cor = _BaseColor.rgb * lerp((half3)saturate(.72 + .42 * lum), tex.rgb, _MapaMistura);
    // lataria com emblema e faixa na própria textura: a tinta nova só entra onde estava a cor de fábrica
    if (_PintarSo.a > .5) { half alvo = smoothstep(.80, .93, dot(normalize(tex.rgb + .0005), normalize(_PintarSo.rgb))) * smoothstep(.012, .05, lum); cor = lerp(tex.rgb, cor, alvo); }
    half metal = _Metallic, liso = _Smoothness; if (_UsaMascara > .5) { half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv); metal = mg.r; liso *= mg.a; }
    // atlas sem mapas físicos (motos importadas): cinza claro é metal, cinza escuro é plástico, cor viva é borracha ou etiqueta
    if (_PbrDoMapa > .5) { half sat = max(tex.r, max(tex.g, tex.b)) - min(tex.r, min(tex.g, tex.b)); half claro = smoothstep(.30, .55, lum) * (1 - smoothstep(.12, .3, sat)); metal = max(metal, claro * .92); liso = max(liso, lerp(.40 + .25 * lum, .66, claro)); cor *= lerp(1, .88, claro); }
    half ndv = saturate(dot(N, V)); half rasante = 1 - ndv;
    // perolado: a cor desliza para a do pigmento conforme o ângulo; candy: a tinta translúcida escurece e satura na borda
    cor = lerp(cor, _Perola.rgb * (.35 + .65 * dot(cor, half3(.33, .34, .33)) + .25), _Perola.a * rasante * rasante * .85);
    cor = lerp(cor, pow(max(cor, .0015), 1 + rasante * 1.4), _Candy);
    half verniz = _Verniz; half flocos = _Flocos; Raspado r = Raspar(i.positionWS, N);
    if (r.marca > 0)
    {
        N = r.nrm; half3 claro = lerp(cor, dot(cor, (half3).333) + .10, .65); cor = lerp(cor, claro, r.risco * .85); half3 nua = _RaspaSob.rgb * (.80 + .35 * r.risco); cor = lerp(cor, nua, r.tinta);
        half3 aco = half3(.60, .585, .57) * (.75 + .35 * r.risco); half expoe = r.fundo * _Raspa.z; cor = lerp(cor, aco, expoe); metal = lerp(lerp(metal, 0, r.tinta), 1, expoe); liso = lerp(liso, lerp(.14, .46, expoe), saturate(r.marca * .9 + r.risco)); verniz *= 1 - saturate(r.marca * 1.25 + r.risco); flocos *= 1 - r.tinta;
    }
    SurfaceData s = (SurfaceData)0; s.albedo = cor; s.metallic = metal; s.smoothness = liso; s.alpha = alfa; s.normalTS = half3(0, 0, 1); s.occlusion = LerpWhiteTo(SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, i.uv).g, _OcclusionStrength);
#ifdef _CLEARCOAT
    s.clearCoatMask = verniz; s.clearCoatSmoothness = _VernizLisura;
#else
    // celular: o verniz entra na própria lisura (uma camada só)
    s.smoothness = lerp(s.smoothness, max(s.smoothness, _VernizLisura * .93), verniz * .8);
#endif
#ifdef _EMISSION
    s.emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
#endif
    InputData d = (InputData)0; d.positionWS = i.positionWS; d.normalWS = N; d.viewDirectionWS = V; d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    d.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
#endif
    d.fogCoord = InitializeInputDataFog(float4(i.positionWS, 1), i.posM.w); d.bakedGI = SampleSHPixel(i.sh, N); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); d.shadowMask = half4(1, 1, 1, 1);
#ifdef _ADDITIONAL_LIGHTS_VERTEX
    d.vertexLighting = i.luzVertice;
#endif
    { float3 dnx = ddx(N), dny = ddy(N); half r1 = 1 - s.smoothness; s.smoothness = 1 - sqrt(saturate(r1 * r1 + min(.5 * (dot(dnx, dnx) + dot(dny, dny)), .16))); }   // brilho sem cintilar nas quinas
    half4 c = UniversalFragmentPBR(d, s);
    if (flocos > .003)
    {
        half3 nf; half f = Floco(i.posM.xyz, N, nf) * flocos; Light sol = GetMainLight(d.shadowCoord); half3 H = normalize(sol.direction + V); half b = pow(saturate(dot(nf, H)), 220) * saturate(dot(N, sol.direction)) * sol.shadowAttenuation;
        half3 amb = GlossyEnvironmentReflection(reflect(-V, nf), .22, s.occlusion); half3 tom = lerp(cor, (half3)max(cor.r, max(cor.g, cor.b)), .35) + .04; c.rgb += tom * (b * sol.color * 2.2 + amb * .30) * f;
    }
    c.rgb = any(isnan(c.rgb)) ? 0 : min(c.rgb, 64); c.rgb = MixFog(c.rgb, d.fogCoord); c.a = _Surface > .5 ? alfa : 1; return c;
}
#endif
