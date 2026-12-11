// KxMotos — interior de cada conjunto óptico, um por moto (ver ArtSources/Iluminacao/referencias.md).
#ifndef KX_OPTICA_LAYOUTS
#define KX_OPTICA_LAYOUTS
#include "KxOpticaLib.hlsl"

// cor da lente (transmissão), relevo óptico da lente (frequência, força) e meia-largura útil por conjunto
#if defined(KXL_XJ6_LANT) || defined(KXL_CB500X_LANT) || defined(KXL_TWISTER_LANT) || defined(KXL_AFRICA_LANT) || defined(KXL_CG160_LANT)
    #define LENTE_COR float3(.80, .030, .022)
#elif defined(KXL_REFL)
    #define LENTE_COR float3(.78, .022, .018)
#elif defined(KXL_SETA_LAMPADA)
    #define LENTE_COR float3(.95, .36, .03)
#elif defined(KXL_MV_TRAS) || defined(KXL_DUCATI_TRAS) || defined(KXL_LANT_INT) || defined(KXL_LANT_LED)
    #define LENTE_COR float3(.80, .74, .72)
#else
    #define LENTE_COR float3(.93, .95, .95)
#endif

// meia-largura do friso do "X" da MV Agusta na altura y (separa o refletor de baixo, o de cima e os laterais)
float FrisoMV(float y)
{
    return y > 19 ? lerp(26, 63, saturate((y - 19) / 20)) : y > -4 ? lerp(21, 26, (y + 4) / 23) : y > -24 ? lerp(43, 21, (y + 24) / 20) : lerp(49, 43, saturate((y + 46) / 22));
}

float2 KxMapa(float3 p)
{
    float2 r = float2(1e3, M_PRETO);
    float3 s = float3(abs(p.x), p.yz);

#if defined(KXL_XJ6_FAROL)
    // Yamaha XJ6: cuba redonda de vidro liso com lâmpada H4 60/55 W, coroa de facetas em volta e o nicho da posição (W5W)
    float2 c = p.xy - float2(0, -22);
    float l = length(c);
    float h = -152 + l * l / 61 + Estria(c.x, 15, 1.5) * step(17, l) + .9 * smoothstep(1.6, .4, abs(c.y)) * step(17, l);
    float coroa = Lente(p.xy) - 24 - 9 * abs(frac(atan2(c.x, c.y) * 2.55 + .5) - .5);   // facetas em leque fora da cuba
    h = min(l < 80 ? h : coroa, Lente(p.xy) - 7);
    U(r, max((p.z - h) * .55, p.y - 56), M_CROMO);
    U(r, max(Faixa(p, abs(l - 81), 1.5, 15, 40), p.y - 54), M_CINZA);
    float2 cn = p.xy - float2(0, 88);
    U(r, max((p.z - min(-98 + dot(cn, cn) / 70, Lente(p.xy) - 5)) * .6, 56 - p.y), M_CROMO);
    U(r, Faixa(p, abs(p.y - 55), 2.2, 3, 60), M_CINZA);
    // lâmpada H4: base metálica, bulbo e tampa escura da ponta
    float3 b = p - float3(0, -22, -152);
    U(r, CilZ(b - float3(0, 0, 4), 19, 5), M_METAL);
    U(r, CilZ(b - float3(0, 0, 11), 11, 6), M_METAL);
    U(r, Seg3(b, float3(0, 0, 14), float3(0, 0, 50)) - 8.4, M_BULBO);
    U(r, Seg3(b, float3(0, 0, 52), float3(0, 0, 54)) - 8.7, M_PRETO);
    U(r, Seg3(p - float3(0, 88, -96), float3(0, 0, 4), float3(0, 0, 18)) - 4.6, M_BULBO);
    U(r, Fundo(p, 190), M_PRETO);

#elif defined(KXL_KIT_PROJ)
    // peça da oficina (não é de fábrica): projetor único de LED com aro de DRL, na carcaça do farol da XJ6
    float2 c = p.xy - float2(0, -22);
    float l = length(c); float z0 = Lente(float2(0, -22)) - 26;
    U(r, max(length(float3(c, p.z - (z0 - 30))) - 44, l - 34), M_LENTED);
    U(r, max(abs(l - 37) - 2.6, abs(p.z - z0 + 8) - 14), M_CROMO);
    U(r, Faixa(p, abs(l - 55), 4.4, 12, 6), M_GUIA);
    U(r, Faixa(p, abs(l - 46.5), 2.4, 18, 40), M_PRETO);
    U(r, Faixa(p, abs(l - 64), 2.4, 14, 40), M_CINZA);
    U(r, Faixa(p, min(Seg2(s.xy, float2(22, 82), float2(0, 106)), Seg2(s.xy, float2(22, 82), float2(14, 66))), 2.6, 6, 6), M_GUIA);
    float al = abs(frac((s.x * .55 - p.y) / 12) - .5) * 12;
    U(r, (p.z - (Lente(p.xy) - 34 - 4 * smoothstep(1.5, 3.2, al))) * .5, M_PRETO);
#elif defined(KXL_H4)
    // frentes alternativas da oficina: refletor facetado com lâmpada H4 e a lâmpada de posição embaixo
    float col = abs(frac(p.x / 19 + .5) - .5) * 19, lin = abs(frac(p.y / 26 + .5) - .5) * 26;
    float h = -112 + p.x * p.x / 105 + p.y * p.y / 105 + (.020 * col * col + .005 * lin * lin) * step(15, length(p.xy));
    U(r, (p.z - min(h, Lente(p.xy) - 7)) * .62, M_CROMO);
    float3 b = p - float3(0, 0, -112);
    U(r, CilZ(b - float3(0, 0, 4), 18, 5), M_METAL);
    U(r, Seg3(b, float3(0, 0, 12), float3(0, 0, 44)) - 8, M_BULBO);
    U(r, Seg3(b, float3(0, 0, 46), float3(0, 0, 48)) - 8.3, M_PRETO);
    U(r, Seg3(p - float3(0, -34, -98), float3(0, 0, 0), float3(0, 0, 14)) - 4.2, M_BULBO);
#elif defined(KXL_CB500X_FAROL)
    // Honda CB500X 2019: faixa de refletores do farol baixo em cima, painel acetinado no centro, prismas nos lados e a cuba
    // em "U" do alto embaixo; nas abas, a luz de posição em plástico azulado
    float y0 = 20 + .2 * min(s.x, 60);
    float fora = step(23, s.x);
    float cx = fora > .5 ? abs(s.x - 50) - 10 : s.x - 9;
    float3 q = float3(fora > .5 ? s.x - 50 : s.x, p.y - y0, p.z - Lente(float2(fora > .5 ? 50 : 0, 8)) + 4);
    U(r, max((Parab(q, float3(0, 0, -44), fora > .5 ? 15 : 12) - Estria(q.x, 6.2, .7)) * .9, max(fora > .5 ? abs(s.x - 50) - 27 : s.x - 22, max(p.y - y0, -5 - p.y))), M_CROMO);
    Led(r, float3(cx, q.z, y0 - p.y), float3(0, -33, 1.5), 2.4, M_LEDB);
    float zb = Lente(float2(16, -50));
    float3 qa = float3(s.x - 16, p.y + 42, p.z - zb + 3);
    U(r, max((Parab(qa, float3(0, 0, -42), 14) - Estria(s.x, 7.4, .7)) * .9, max(s.x - 48, p.y + 42)), M_CROMO);
    Led(r, float3(qa.x, qa.z, -42 - p.y), float3(0, -30, 1.5), 2.8, M_LEDA);
    // prismas verticais ao lado do painel
    U(r, max((p.z - (Lente(p.xy) - 13 - .5 * (64 - s.x) + 1.5 * abs(frac(s.x / 4.2) - .5) * 4.2)) * .6, max(abs(s.x - 50) - 17, max(p.y + 9, -39 - p.y))), M_CROMO);
    // painel central
    U(r, max((p.z - (Lente(float2(0, -25)) - 12 + (p.y + 25) * .30)) * .8, max(s.x - 30 - (p.y + 25) * .2, max(p.y + 9, -39 - p.y))), M_CINZA);
    if (p.y > -8) { kReg = 0; kFoco = float3((fora > .5 ? (50 + 10 * sign(s.x - 50) - s.x) : 9 - s.x) * sign(p.x), y0 - p.y, -33 - q.z); }
    else { kReg = 1; kFoco = float3((16 - s.x) * sign(p.x), -42 - p.y, -30 - qa.z); }
    U(r, Faixa(p, abs(p.y + 7), 1.8, 5, 40), M_CINZA);
    U(r, Faixa(p, abs(p.y + 40.5), 1.6, 5, 40), M_CINZA);
    U(r, Faixa(p, abs(p.y - y0 - 3), 2.6, 5, 40), M_PRETO);
    U(r, max(Faixa(p, abs(s.x - 23), .9, 12, 40), max(p.y - y0, -5 - p.y)), M_CINZA);
    U(r, Faixa(p, Seg2(s.xy, float2(66, 38), float2(94, 69)), 7.5 + .5 * smoothstep(.2, .5, abs(frac((s.x + p.y) / 7) - .5)), 4, 6), M_GAZUL);
    U(r, Fundo(p, s.x < 78 && p.y < 38 ? 66 : 26), M_PRETO);
#elif defined(KXL_TWISTER_FAROL)
    // Honda CB 300F Twister 2023: em cima dois refletores largos (baixo) e a coluna clara do meio; embaixo duas cubas (alto)
    // com o trapézio canelado entre elas
    float inc = 36 + s.x * .42;                                        // teto inclinado acompanhando o V da lente
    float3 q = float3(s.x - 44, p.y - inc, p.z - Lente(float2(44, 28)) + 3);
    U(r, max((Parab(q, float3(0, 0, -52), 18) - Estria(q.x, 7.2, .9)) * .9, max(abs(s.x - 46) - 31, max(p.y - inc, -6 - p.y))), M_CROMO);
    Led(r, float3(abs(q.x) - 10, q.z, inc - p.y), float3(0, -37, 1.5), 2.5, M_LEDB);
    U(r, max((p.z - (Lente(p.xy) - 12 - 1.1 * abs(abs(p.x) - 6))) * .6, max(s.x - 13.5, max(p.y - inc, -6 - p.y))), M_CROMO);
    float3 qa = float3(s.x - 40, p.y + 12, p.z - Lente(float2(40, -35)) + 3);
    U(r, max((Parab(qa, float3(0, 0, -44), 13) - Estria(qa.x, 5.2, .7)) * .9, max(abs(s.x - 41) - 20, p.y + 12)), M_CROMO);
    Led(r, float3(abs(qa.x) - 7, qa.z, -12 - p.y), float3(0, -31, 1.5), 2.5, M_LEDA);
    float tr = s.x - 19 - (p.y + 12) * .12;                            // trapézio do centro
    U(r, max((p.z - (Lente(p.xy) - 17 + 1.6 * abs(frac(p.x / 6.4) - .5) * 6.4)) * .5, max(tr, p.y + 12)), M_CINZA);
    U(r, max(Faixa(p, abs(tr), 1.1, 8, 30), p.y + 12), M_CROMO);
    if (p.y > -9) { kReg = 0; kFoco = float3((44 + 10 * sign(q.x) - s.x) * sign(p.x), inc - p.y, -37 - q.z); }
    else { kReg = 1; kFoco = float3((40 + 7 * sign(qa.x) - s.x) * sign(p.x), -12 - p.y, -31 - qa.z); }
    U(r, Faixa(p, abs(p.y + 9), 2.6, 5, 40), M_CINZA);
    U(r, Faixa(p, abs(p.y - inc - 3) * .92, 2.6, 4, 40), M_PRETO);
    U(r, Fundo(p, 24 + 44 * step(s.x, 80)), M_PRETO);
#elif defined(KXL_BMW_FAROL)
    // BMW S 1000 RR (2019): elemento redondo de LED (alto + baixo, sem refletor) e a guia de posição em "L", que desce pelo
    // lado de fora e segue por baixo até a ponta de dentro
    float2 c = p.xy - float2(-10, -6);
    float l = length(c), z0 = Lente(float2(-10, -6)) - 20;
    U(r, max(length(float3(c, p.z - (z0 - 26))) - 31, l - 19), M_LENTEB);
    U(r, max(abs(l - 21.4) - 1.8, abs(p.z - z0 + 6) - 10), M_CROMO);
    U(r, max(abs(l - 25.6) - 1.7, abs(p.z - z0 + 13) - 9), M_PRETO);
    float g = min(Seg2(p.xy, float2(51, 42), float2(21, -29)), min(Seg2(p.xy, float2(21, -29), float2(-18, -46)), Seg2(p.xy, float2(-18, -46), float2(-57, -26))));
    U(r, Faixa(p, g, 3.9, 3.5, 7), M_GUIA);
    U(r, Faixa(p, abs(g - 6.6), 1.2, 3, 40), M_PRETO);
    // aletas escuras do fundo
    float al = abs(frac((p.x * .5 + p.y) / 9) - .5) * 9;
    U(r, (p.z - (Lente(p.xy) - 30 - 2.2 * smoothstep(1.2, 2.6, al))) * .5, M_PRETO);
#elif defined(KXL_MV_FAROL)
    // MV Agusta Brutale 1000 Serie Oro: anel de DRL com dois cortes embaixo e, dentro, refletores canelados separados pelo
    // "X" de frisos pintados de vermelho (não acendem): baixo embaixo, alto em cima, módulos de curva nos lados
    float l = length(p.xy);
    float2 t = s.xy;
    float anel = abs(l - 87) - 8.5;
    anel = max(anel, -(Seg2(t, float2(0, 92), float2(26, 92)) - 14));                 // emblema em cima
    anel = max(anel, 3.2 - abs(dot(t - float2(44, -76), normalize(float2(1, .34)))) * 1. - 100 * step(-40, p.y));
    U(r, Faixa(p, max(anel, 0), 1.0, 7, 7), M_GUIA);
    U(r, Faixa(p, abs(l - 75), 2.0, 5, 40), M_PRETO);
    U(r, Faixa(p, abs(l - 99), 3.0, 4, 40), M_CINZA);
    float x1 = min(Seg2(t, float2(63, 39), float2(26, 19)), Seg2(t, float2(26, 19), float2(21, -4)));
    x1 = min(x1, min(Seg2(t, float2(21, -4), float2(43, -24)), Seg2(t, float2(43, -24), float2(49, -46))));
    U(r, Faixa(p, x1, 1.5, 11, 5), M_FRISO);
    U(r, Faixa(p, x1, 3.6, 15, 16), M_PRETO);
    float fx = FrisoMV(p.y), miolo = l - 73;
    bool lateral = s.x > fx && p.y < 41 && p.y > -50;
    if (lateral)
    {
        float3 q = float3(s.x - 52, p.y - 24, p.z - Lente(float2(52, 0)) + 8);
        U(r, max((Parab(q, float3(0, 0, -44), 15) - Estria(q.x, 7.0, 1.)) * .9, max(miolo, max(fx + 3 - s.x, p.y - 26))), M_CROMO);
        Led(r, float3(q.x, q.z, 24 - p.y), float3(0, -31, 1.5), 2.4, M_LEDC);
        kReg = 2; kFoco = float3((52 - s.x) * sign(p.x), 24 - p.y, -31 - q.z);
    }
    else if (p.y < -12)
    {
        float3 q = float3(p.x, p.y + 22, p.z - Lente(float2(0, -45)) + 8);
        U(r, max((Parab(q, float3(0, 0, -50), 17) - Estria(p.x, 9.5, 1.)) * .9, max(miolo, max(s.x - fx + 3 - 60 * step(p.y, -46), p.y + 20))), M_CROMO);
        Led(r, float3(abs(p.x) - 9, q.z, -22 - p.y), float3(0, -35, 1.5), 2.6, M_LEDB);
        kReg = 0; kFoco = float3(9 * sign(p.x) - p.x, -22 - p.y, -35 - q.z);
    }
    else if (p.y > 20)
    {
        float3 q = float3(p.x, p.y - 68, p.z - Lente(float2(0, 45)) + 8);
        U(r, max((Parab(q, float3(0, 0, -50), 17) - Estria(p.y, 12, 1.) - Estria(p.x, 24, .8)) * .85, max(miolo, max(s.x - fx + 3 - 60 * step(39, p.y), 24 - p.y))), M_CROMO);
        Led(r, float3(abs(p.x) - 9, q.z, 66 - p.y), float3(0, -35, 1.5), 2.6, M_LEDA);
        kReg = 1; kFoco = float3(9 * sign(p.x) - p.x, 66 - p.y, -35 - q.z);
    }
    U(r, Caixa(p - float3(0, 3, Lente(0) - 24), float3(17, 16, 10), 3), M_PRETO);
    U(r, Caixa(p - float3(0, 9, Lente(0) - 14), float3(11, 1.2, 2), .5), M_CINZA);
    U(r, Caixa(p - float3(0, -9, Lente(0) - 14), float3(8, 1.2, 2), .5), M_CINZA);
    U(r, (p.z - (Lente(p.xy) - 62)) * .6, M_PRETO);
#elif defined(KXL_AFRICA_FAROL)
    // Honda Africa Twin: duplo LED com refletor cortado pela "sobrancelha" e DRL em arco segmentado
    float2 e = s.xy - float2(80, 8);
    float l = length(e);
    float teto = dot(s.xy - float2(23, 4), normalize(float2(-.43, .9)));              // linha inclinada de cima
    float z0 = Lente(float2(80, 8));
    float3 q = float3(abs(e.x) - 19, p.y - 27, p.z - z0 + 4);
    float canal = abs(frac(e.x / 5.2) - .5) * 5.2;
    float cup = Parab(q, float3(0, 0, -50), 13) + .35 * canal * step(0, e.x);
    U(r, max(cup * .85, max(l - 39, teto + 2)), M_CROMO);
    float yl = 23 + e.x * .42;
    kReg = e.x > 0 ? 0 : 1;
    kFoco = float3((19 - abs(e.x)) * sign(e.x) * sign(p.x), yl - p.y, -35 - q.z);
    Led(r, float3(abs(e.x) - 19, p.z - z0 + 4, yl - p.y), float3(0, -35, 1), 2.6, e.x > 0 ? M_LEDB : M_LEDA);
    U(r, Caixa(float3(abs(e.x) - 19, p.y - yl - 2.4, p.z - z0 + 38), float3(8, 2.2, 10), 1), M_METAL);
    U(r, max(Faixa(p, abs(e.x), 1.3, 18, 40), max(l - 39, teto)), M_CINZA);
    U(r, max(Faixa(p, abs(l - 41), 2.2, 5, 40), teto), M_CINZA);
    U(r, max(Faixa(p, abs(teto), 3.2, 5, 40), l - 62), M_CINZA);
    float ang = atan2(e.y, e.x);
    float corte = min(min(abs(l * sin(ang - .02)) + 100 * step(e.x, 0), abs(l * sin(ang + 1.42)) + 100 * step(0, e.y)), 100);
    float guia = max(abs(l - 52.5) - 4.2, max(teto + 5, 2.2 - corte));
    U(r, Faixa(p, max(guia, 0), 1, 6, 6), M_GUIA);
    U(r, Fundo(p, 24 + 30 * step(l, 41)), M_PRETO);
#elif defined(KXL_DUCATI_FAROL)
    // Ducati Streetfighter V4 S: DRL em "V" por cima e, em cada lado, um LED do baixo (fora) e um do alto (dentro)
    float v = min(Seg2(s.xy, float2(126, 41), float2(62, 13)), min(Seg2(s.xy, float2(62, 13), float2(17, -12)), Seg2(s.xy, float2(17, -12), float2(0, -17))));
    U(r, Faixa(p, v, 4.6, 4, 7), M_GUIA);
    U(r, Faixa(p, abs(v - 7.2), 1.4, 3, 40), M_PRETO);
    float z0 = Lente(float2(74, -14));
    float3 q = float3(abs(s.x - 73) - 14.5, p.y + 17, p.z - z0 + 14);
    float mat = s.x > 73 ? M_LENTEB : M_LENTEA;
    U(r, max(length(q + float3(0, 0, 10)) - 16.5, -q.z - 8), mat);
    U(r, max(abs(length(q.xy) - 13.8) - 1.5, abs(q.z + 3) - 8), M_CROMO);
    U(r, max(Caixa2(float2(s.x - 73, p.y + 17), float2(33, 19), 9), abs(q.z + 9) - 3), M_CINZA);
    U(r, Faixa(p, abs(Caixa2(float2(s.x - 73, p.y + 18), float2(36, 22), 12)), 1.3, 8, 40), M_PRETO);
    float lm = abs(frac((s.x + p.y) / 8) - .5) * 8;
    U(r, (p.z - (Lente(p.xy) - 40 + 1.6 * smoothstep(1., 2.2, lm))) * .6, M_PRETO);

#elif defined(KXL_CG160_FAROL)
    // Honda CG 160 Fan 2025: lente única em "ampulheta". Em cima, refletor largo em degraus com quatro LEDs no teto (baixo); no meio, a
    // sobrancelha acetinada; embaixo, o trapézio com dois LEDs (alto). Sem assinatura de DRL separada.
    float lado = 50 + (p.y - 6) * .40, xb = s.x > 31 ? 46 : 16;
    float3 q = float3(s.x - xb, p.y - 46, p.z - Lente(float2(30, 26)) + 5);
    U(r, max((Parab(q, float3(0, 0, -50), 16) - Estria(q.x, 7.6, 1.1) - .9 * Estria(p.y, 13.4, 1.)) * .8, max(s.x - lado, max(p.y - 46, 5 - p.y))), M_CROMO);
    Led(r, float3(q.x, q.z, 46 - p.y), float3(0, -34, 1.5), 2.6, M_LEDB);
    float lb = 44 + (p.y + 14) * .56;
    float3 qa = float3(s.x - 15, p.y + 14, p.z - Lente(float2(15, -38)) + 5);
    U(r, max((Parab(qa, float3(0, 0, -46), 15) - Estria(qa.x, 7.6, 1.1) - .9 * Estria(p.y, 12, 1.)) * .8, max(s.x - lb, max(p.y + 14, -62 - p.y))), M_CROMO);
    Led(r, float3(qa.x, qa.z, -14 - p.y), float3(0, -31, 1.5), 2.6, M_LEDA);
    if (p.y > -4) { kReg = 0; kFoco = float3((xb - s.x) * sign(p.x), 46 - p.y, -34 - q.z); }
    else { kReg = 1; kFoco = float3((15 - s.x) * sign(p.x), -14 - p.y, -31 - qa.z); }
    // sobrancelha e molduras
    U(r, max((p.z - (Lente(p.xy) - 13 - .10 * (p.y + 4) * (p.y + 4) - 3 * smoothstep(14, 30, s.x))) * .7, max(abs(p.y + 4) - 8.2, s.x - 52)), M_CINZA);
    U(r, max(Faixa(p, abs(p.y + 12.6), .8, 9, 26), s.x - 46), M_CROMO);
    U(r, max(Faixa(p, abs(s.x - lado) * .92, 1.5, 6, 40), 4 - p.y), M_CINZA);
    U(r, max(Faixa(p, abs(s.x - lb) * .87, 1.5, 6, 40), p.y + 12), M_CINZA);
    U(r, max(Faixa(p, abs(p.y - 47.6), 1.8, 6, 40), s.x - 68), M_PRETO);
    float dentro = p.y > 4 && p.y < 47 && s.x < lado || p.y < -12 && p.y > -63 && s.x < lb ? 1 : 0;
    U(r, Fundo(p, dentro > .5 ? 80 : 12), M_PRETO);
#elif defined(KXL_CG160_LANT)
    // Honda CG 160 2025: lanterna de LED hexagonal, lente vermelha prismada. Filete de posição embaixo e duas fileiras de LEDs que sobem no freio
    U(r, Faixa(p, abs(p.y + 14.5) + 200 * step(52, s.x), 2.0, 5, 6), M_GVERM);
    float linha = step(2, p.y); float2 id = float2((floor(p.x / 12.6) + .5) * 12.6, linha > .5 ? 9.5 : -3.2);
    if (abs(id.x) < (linha > .5 ? 52 : 58)) Copo(r, float3(p.xy - id, p.z - Lente(id) + 7), 0, 5.2, 8, 1.4, M_FREIO);
    U(r, Fundo(p, 17), M_CINZA);
#elif defined(KXL_CG160_SETA)
    // Honda CG 160 2025: lâmpada âmbar de 10 W num refletor facetado, lente cristal
    float fac = abs(frac(atan2(p.y, p.x) * 2.2 + .5) - .5) * 2.2;
    U(r, (p.z - min(-24 + p.x * p.x / 62 + p.y * p.y / 24 + fac * .8, Lente(p.xy) - 2.5)) * .58, M_CROMO);
    U(r, CilZ(p - float3(-4, 0, -22), 6, 3), M_METAL);
    U(r, Seg3(p, float3(-4, 0, -19), float3(-4, 0, -11)) - 5.2, M_BULBO);
#elif defined(KXL_XJ6_LANT)
    // Yamaha XJ6F: uma lâmpada P21/5W num refletor metalizado atrás da lente vermelha canelada
    float2 c = p.xy - float2(0, 8);
    U(r, (p.z - min(-58 + c.x * c.x / 95 + c.y * c.y / 60, Lente(p.xy) - 5)) * .62, M_CROMO);
    U(r, CilZ(p - float3(0, 8, -56), 9, 5), M_METAL);
    U(r, min(Seg3(p, float3(0, 8, -50), float3(0, 8, -40)) - 7.5, length(p - float3(0, 8, -36)) - 11.5), M_BULBO);
#elif defined(KXL_CB500X_LANT)
    // Honda CB500X: guia de posição no contorno em "V" e LEDs do freio em copos no meio
    float v = abs(p.y - (-9 + s.x * .30)) ;
    float g = max(min(Seg2(s.xy, float2(0, -19), float2(52, 2)), Seg2(s.xy, float2(52, 2), float2(56, 12))), 0);
    U(r, Faixa(p, g, 2.6, 5, 6), M_GVERM);
    [unroll] for (int i = 0; i < 4; i++)
    {
        float x = 7 + i * 12.5;
        Copo(r, float3(s.x, p.y, p.z - Lente(float2(x, -4 + x * .33))), float3(x, -4 + x * .33, -9), 5.8, 9, 1.5, M_FREIO);
    }
    U(r, Fundo(p, 17), M_CINZA);
#elif defined(KXL_TWISTER_LANT)
    // Honda CB 300F Twister: lanterna oval, faixa difusora de posição no contorno e LEDs do freio em fileiras de 4, 5 e 4
    float ov = Caixa2(p.xy - float2(0, -1), float2(47, 17.5), 16);
    U(r, Faixa(p, abs(ov), 2.3, 5, 6), M_GVERM);
    float li = clamp(round((p.y + 1) / 9.8), -1, 1), des = li == 0 ? 0 : 7.2;
    float x = round((p.x - des) / 14.4) * 14.4 + des; float2 id = float2(x, li * 9.8 - 1);
    if (abs(x) < 30) Copo(r, float3(p.xy - id, p.z - Lente(id) + 8), 0, 4.6, 8, 1.4, M_FREIO);
    U(r, Fundo(p, 17), M_CINZA);
#elif defined(KXL_AFRICA_LANT)
    // Honda Africa Twin: "T" invertido da luz de posição e, dos dois lados da haste, os blocos de LED do freio
    float tt = min(Caixa2(p.xy - float2(0, -15), float2(50, 5.5), 2.5), Caixa2(p.xy - float2(0, 2), float2(6, 16), 2.5));
    U(r, Faixa(p, max(tt, 0), 1.2, 3.5, 6), M_GVERM);
    float2 g0 = float2(s.x - 14.5, p.y - 1); float2 id = clamp(round(g0 / float2(9.4, 8.6)), float2(0, 0), float2(4, 2)) * float2(9.4, 8.6);
    float2 cel = g0 - id; float2 em = id + float2(14.5, 1);
    if (em.x + em.y * .55 < 62) Copo(r, float3(cel, p.z - Lente(em) + 7), 0, 3.7, 7, 1.2, M_FREIO);
    U(r, Faixa(p, abs(tt - 2.6), .7, 3, 10), M_CINZA);
    U(r, Fundo(p, 16), M_CINZA);
#elif defined(KXL_REFL)
    // refletor passivo (olho de gato): prismas de canto de cubo
    float2 a = p.xy / 4.2; float3 tri = abs(frac(float3(a.x, a.x * .5 + a.y * .866, a.x * .5 - a.y * .866)) - .5);
    U(r, (p.z - (Lente(p.xy) - 3.2 - 3.4 * (tri.x + tri.y + tri.z - .5))) * .4, M_PRISMA);
#elif defined(KXL_BMW_TRAS)
    // BMW S 1000 RR: cápsula única — lanterna/freio na parte de dentro (assinatura em "C") e seta na parte de fora
    float g = min(Seg2(p.xy, float2(-30, 2.6), float2(2, 5.2)), min(Seg2(p.xy, float2(-30, -2.6), float2(2, -5.2)), Seg2(p.xy, float2(-30, 2.6), float2(-30, -2.6))));
    U(r, Faixa(p, g, 1.3, 2.5, 3), M_GVERM);
    [unroll] for (int i = 0; i < 4; i++) Copo(r, float3(p.x, p.y, p.z - Lente(float2(-22 + i * 7, 0))), float3(-22 + i * 7, 0, -4), 2.7, 5, .8, M_FREIO);
    [unroll] for (int k = 0; k < 4; k++) Copo(r, float3(p.x, p.y, p.z - Lente(float2(11 + k * 8, 0))), float3(11 + k * 8, 0, -4), 3.7, 6, 1.0, M_AMBAR);
    U(r, Faixa(p, abs(p.x - 5.6), .8, 2, 10), M_CINZA);
    U(r, Fundo(p, 11), M_PRETO);
#elif defined(KXL_MV_TRAS)
    // MV Agusta Brutale: contorno vermelho contínuo (assinatura), painéis que acendem no freio e, por baixo, o filete âmbar
    float g = min(min(Seg2(s.xy, float2(99, 35), float2(124, 37)), Seg2(s.xy, float2(124, 37), float2(152, 23))), min(Seg2(s.xy, float2(152, 23), float2(168, 4)), Seg2(s.xy, float2(168, 4), float2(167, -14))));
    g = min(g, min(Seg2(s.xy, float2(167, -14), float2(148, -20)), min(Seg2(s.xy, float2(148, -20), float2(60, -18)), Seg2(s.xy, float2(60, -18), float2(0, -14.5)))));
    float a = min(min(Seg2(s.xy, float2(10, -27), float2(54, -28.5)), Seg2(s.xy, float2(54, -28.5), float2(74, -39))), min(Seg2(s.xy, float2(74, -39), float2(150, -39.5)), Seg2(s.xy, float2(150, -39.5), float2(172, -33))));
    U(r, Faixa(p, g, 2.7, 3.5, 6), M_GVERM);
    U(r, Faixa(p, a, 2.3, 3.5, 5), M_GAMBAR);
    float gom = abs(frac((s.x + max(0, p.y) * .9) / 12) - .5) * 12;
    float longe = min(g - 5.2, a - 5.0);
    U(r, max((p.z - (Lente(p.xy) - 9 - 4 * smoothstep(4.6, 5.5, gom))) * .55, max(-longe, 44 - s.x)), M_PFREIO);
    U(r, Fundo(p, 15), M_PRETO);
#elif defined(KXL_DUCATI_TRAS)
    // Ducati Streetfighter V4 S: 18 LEDs por função no arco vermelho de fora e a seta âmbar na borda de dentro
    float g = min(min(Seg2(s.xy, float2(20, 56), float2(82, 56)), Seg2(s.xy, float2(82, 56), float2(108, 42))), min(Seg2(s.xy, float2(108, 42), float2(119, 18)), Seg2(s.xy, float2(119, 18), float2(114, -58))));
    U(r, Faixa(p, g, 3.4, 5, 6), M_GVERM);
    float gi = min(Seg2(s.xy, float2(50, 45), float2(86, 27)), min(Seg2(s.xy, float2(86, 27), float2(99, 10)), Seg2(s.xy, float2(99, 10), float2(101, -50))));
    U(r, Faixa(p, gi, 2.4, 6, 5), M_GAMBAR);
    float passo = (s.x > 92 ? p.y : s.x) / 9; float led = length(float2((frac(passo) - .5) * 9, g));
    U(r, Faixa(p, led, 1.5, 4, 3), M_FREIO);
    U(r, Fundo(p, 14), M_PRETO);

#elif defined(KXL_LANT_LED)
    // peça da oficina: lanterna de LED no lugar da lâmpada (fileiras em copos, lente cristal)
    float2 c = p.xy - float2(0, _KxE.x + _KxE.y * s.x);
    float li = clamp(round(c.y / 13), -1, 1), des = li == 0 ? 0 : 7.5, x = round((c.x - des) / 15) * 15 + des;
    float2 id = float2(x, li * 13);
    if (abs(x) < 38) Copo(r, float3(c - id, p.z - Lente(id + float2(0, _KxE.x)) + 8), 0, 5.4, 9, 1.5, M_FREIO);
    U(r, Fundo(p, 18), M_CINZA);
#elif defined(KXL_LANT_INT)
    // peça da oficina: lanterna integrada, com freio no meio, filete de posição e setas de LED nas pontas
    float2 c = float2(s.x, p.y - _KxE.x - _KxE.y * s.x);
    float li = c.y > 0 ? 1 : -1; float2 id = float2(round(c.x / 9.6) * 9.6, li * _KxE.z);
    U(r, Faixa(p, abs(c.y) + 200 * step(59, s.x), 1.3, 3, 4), M_GVERM);
    if (id.x < 59) { float2 em = float2(id.x, id.y + _KxE.x + _KxE.y * id.x); Copo(r, float3(c - id, p.z - Lente(em) + 6), 0, 4.1, 7, 1.3, id.x > 24 ? M_AMBAR : M_FREIO); }
    U(r, Faixa(p, abs(s.x - 24), .8, 3, 12), M_PRETO);
    U(r, Fundo(p, 15), M_PRETO);
#elif defined(KXL_SETA_FITA)
    // BMW S 1000 RR: seta dianteira na capa do retrovisor, uma fita difusora com a fileira de LEDs atrás
    U(r, Faixa(p, Seg2(p.xy, float2(-_KxE.x, 0), float2(_KxE.x, 0)), _KxE.y, 1.6, 2.5), M_GAMBAR);
    U(r, Fundo(p, 5), M_PRETO);
#elif defined(KXL_CURVA)
    // módulo de luz de curva: três LEDs em copos; o de fora acende primeiro
    float x = clamp(round(p.x / 15.5), -1, 1) * 15.5;
    float3 q = float3(p.x - x, p.y - 7, p.z - Lente(0) + 2);
    U(r, max((Parab(q, float3(0, 0, -26), 8) - Estria(q.x, 4, .4)) * .9, max(abs(q.x) - 6.9, max(p.y - 9, -11 - p.y))), M_CROMO);
    Led(r, float3(q.x, q.z, 9 - p.y), float3(0, -18, 1.2), 1.8, M_LEDC);
    kReg = 2; kFoco = float3(-q.x, 9 - p.y, -18 - q.z);
    U(r, Faixa(p, abs(abs(p.x) - 7.75), .7, 3, 20), M_CINZA);
    U(r, Fundo(p, 44), M_PRETO);
#elif defined(KXL_SETA_LAMPADA)
    // Yamaha XJ6F: lâmpada de 10 W num refletor, lente âmbar canelada
    U(r, (p.z - min(-27 + p.x * p.x / 70 + p.y * p.y / 26, Lente(p.xy) - 3)) * .6, M_CROMO);
    U(r, CilZ(p - float3(0, 0, -27), 6, 3), M_METAL);
    U(r, Seg3(p, float3(0, 0, -23), float3(0, 0, -13)) - 4.6, M_BULBO);
#elif defined(KXL_SETA_DUCATI)
    // Ducati (seta dianteira europeia): 15 LEDs em três fileiras de cinco
    float2 cel = float2(frac(p.x / 9.6 + .5) - .5, frac(p.y / 7.2 + .5) - .5) * float2(9.6, 7.2); float2 id = p.xy - cel;
    if (abs(id.x) < 22 && abs(id.y) < 9) Copo(r, float3(cel, p.z - Lente(id) + 5), 0, 3.3, 5, 1.0, M_AMBAR);
    U(r, Fundo(p, 11), M_CINZA);
#elif defined(KXL_SETA_HONDA)
    // seta de LED da Honda (CB500X, Twister, Africa Twin): calha canelada com cinco LEDs no meio, moldura escura e a lente
    // cristal com nervuras nas pontas
    float janela = Caixa2(p.xy, float2(28.5, 7.6), 2.5);
    U(r, max((p.z - (Lente(p.xy) - 13 + p.y * p.y / 7.5 - Estria(p.x, 10.8, .8))) * .62, janela), M_CROMO);
    float xl = clamp(round(p.x / 10.8), -2, 2) * 10.8;
    U(r, Caixa(float3(p.x - xl, p.y, p.z - Lente(float2(xl, 0)) + 12), float3(2.1, 1.9, .9), .4), M_AMBAR);
    U(r, Faixa(p, abs(janela - .9), .9, 2.2, 14), M_PRETO);
    U(r, max((p.z - (Lente(p.xy) - 6 + 1.2 * abs(frac(p.x / 3.4) - .5) * 3.4)) * .55, -janela), M_CROMO);
#elif defined(KXL_SETA_LED)
    // setas de LED (MV e conjuntos da oficina): fileira de seis LEDs em copos, com a faixa de difusão embaixo
    float2 cel = float2(frac(p.x / 10) - .5, 0) * 10; cel.y = p.y; float idx = p.x - cel.x;
    if (abs(idx) < 28) Copo(r, float3(cel, p.z - Lente(float2(idx, 0)) + 4), 0, 4.7, 5.5, 1.15, M_AMBAR);
    U(r, Faixa(p, abs(abs(p.y) - 8.4), .7, 3, 12), M_CINZA);
    U(r, Fundo(p, 10), M_CROMO);
#else
    U(r, Fundo(p, 12), M_CINZA);
#endif
    return r;
}

// segmento da seta neste ponto: x = índice a partir de dentro da moto, y = quantidade (a sequência sempre corre para fora)
float2 Segmento(float3 p)
{
#if defined(KXL_SETA_HONDA)
    return float2(clamp(floor((p.x + 27) / 10.8), 0, 4), 5);
#elif defined(KXL_SETA_LED)
    return float2(clamp(floor((p.x + 30) / 10), 0, 5), 6);
#elif defined(KXL_SETA_DUCATI)
    return float2(clamp(floor((p.x + 24) / 9.6), 0, 4), 5);
#elif defined(KXL_SETA_FITA)
    return float2(clamp(floor((p.x + _KxE.x) / (2 * _KxE.x) * 9), 0, 8), 9);
#elif defined(KXL_BMW_TRAS)
    return float2(clamp(floor((p.x - 7) / 8), 0, 3), 4);
#elif defined(KXL_MV_TRAS)
    return float2(clamp(floor(abs(p.x) / 172 * 14), 0, 13), 14);
#elif defined(KXL_DUCATI_TRAS)
    float u = p.y > 8 && abs(p.x) < 100 ? .45 * saturate((abs(p.x) - 48) / 50) : .45 + .55 * saturate((10 - p.y) / 60);
    return float2(clamp(floor(u * 14), 0, 13), 14);
#elif defined(KXL_LANT_INT)
    return float2(clamp(round(abs(p.x) / 9.6) - 3, 0, 3), 4);
#else
    return float2(0, 1);
#endif
}

// posição ao longo da guia de luz, 0..1, na ordem em que a animação de partida (oficina) acende
float NaGuia(float3 p)
{
#if defined(KXL_BMW_FAROL)
    return saturate((p.x * .8 + p.y * .6 + 62) / 130);
#elif defined(KXL_MV_FAROL)
    return saturate((p.y + 97) / 180);
#elif defined(KXL_AFRICA_FAROL)
    return saturate((abs(p.x) - 28) / 108);
#elif defined(KXL_DUCATI_FAROL)
    return saturate(abs(p.x) / 128);
#elif defined(KXL_CB500X_FAROL)
    return saturate((abs(p.x) - 58) / 46);
#elif defined(KXL_KIT_PROJ)
    return saturate((p.y + 80) / 186);
#elif defined(KXL_MV_TRAS)
    return saturate(abs(p.x) / 170);
#elif defined(KXL_DUCATI_TRAS)
    return p.y > 40 ? saturate(abs(p.x) / 110) * .6 : .6 + .4 * saturate((40 - p.y) / 100);
#else
    return saturate(abs(p.x) / 62);
#endif
}

// filamentos das lâmpadas: segmento (a→b) e canal que o acende (1 = baixo/lanterna/seta, 2 = alto/freio, 3 = posição)
#if defined(KXL_XJ6_FAROL)
    #define FILAMENTOS 3
    static const float3 kFa[3] = { float3(0, -19, -118), float3(0, -22, -132), float3(0, 88, -86) };
    static const float3 kFb[3] = { float3(0, -19, -112), float3(0, -22, -126), float3(0, 88, -81) };
#elif defined(KXL_H4)
    #define FILAMENTOS 3
    static const float3 kFa[3] = { float3(0, 3, -80), float3(0, 0, -94), float3(0, -34, -88) };
    static const float3 kFb[3] = { float3(0, 3, -74), float3(0, 0, -88), float3(0, -34, -84) };
#elif defined(KXL_XJ6_LANT)
    #define FILAMENTOS 2
    static const float3 kFa[2] = { float3(-3, 5, -37), float3(-3.5, 10, -37) };
    static const float3 kFb[2] = { float3(3, 5, -37), float3(3.5, 10, -37) };
#elif defined(KXL_CG160_SETA)
    #define FILAMENTOS 1
    static const float3 kFa[1] = { float3(-5.8, 0, -13) };
    static const float3 kFb[1] = { float3(-2.2, 0, -13) };
#elif defined(KXL_SETA_LAMPADA)
    #define FILAMENTOS 1
    static const float3 kFa[1] = { float3(-1.8, 0, -15) };
    static const float3 kFb[1] = { float3(1.8, 0, -15) };
#else
    #define FILAMENTOS 0
#endif
#endif
