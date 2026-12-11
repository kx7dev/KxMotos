// GERADO por ArtSources/PainelOLED/gerar_telas.py a partir de ArtSources/PainelOLED/telas — não editar aqui.
#ifndef KX_OLED_TELAS_INCLUDED
#define KX_OLED_TELAS_INCLUDED

// ---------------------------------------------------------------- comum.hlsl
// Partes comuns a todas as telas: marcha, autoteste da partida, escalas de giro, espias e barras.

// Marcha como no painel: N verde, R, D (câmbio automático) ou o número
float Marcha(float2 p, float2 pos, float em, KxDados d, uint fonte, float alinh, float peso)
{
    // um único retorno (o compilador do Metal recusa vários caminhos de retorno aqui)
    float a = 0;
    if (d.marcha >= .5) a = Numero(p, pos, em, d.marcha, 1, fonte, alinh, peso);
    else if (d.marcha < -1.5) a = Texto(p, pos, em, uint4(0x00000044u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, fonte, alinh, peso);
    else if (d.marcha < -.5) a = Texto(p, pos, em, uint4(0x00000052u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, fonte, alinh, peso);
    else a = Texto(p, pos, em, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, fonte, alinh, peso);
    return a;
}

// Autoteste da partida (como nas motos de verdade): o giro varre até o fim da escala e volta, todas as espias
// acendem e os elementos entram em sequência. tLiga < 0 = desligando.
float Autoteste(KxDados d) { return d.tLiga >= 0 && d.tLiga < 2.2 ? 1 : 0; }
float GiroMostrado(KxDados d, float rpmFim)
{
    float t = d.tLiga;
    if (t < .45 || t >= 2.05) return d.rpm;
    float u = (t - .45) / 1.6;
    float s = u < .5 ? smoothstep(0, 1, u * 2) : 1 - smoothstep(0, 1, (u - .5) * 2);
    return max(d.rpm, rpmFim * s);
}
// entrada de um elemento: 0 → 1 a partir de "atraso" segundos depois de ligar
float Entra(KxDados d, float atraso) { return d.tLiga < 0 ? 1 : smoothstep(atraso, atraso + .35, d.tLiga); }
// nome da moto na abertura (antes do painel aparecer)
float Abertura(KxDados d) { return d.tLiga < 0 ? 0 : smoothstep(0, .2, d.tLiga) * (1 - smoothstep(.75, 1.1, d.tLiga)); }

// espias: acesas de verdade ou no autoteste
float Lamp(float estado, KxDados d) { return max(saturate(estado), Autoteste(d) * step(.3, d.tLiga)); }

// início da faixa vermelha (rpm): um pouco antes do corte da moto
float FaixaVermelha(KxDados d) { return max(d.corte - 900, d.corte * .9); }
// shift light: 0 apagado, 1..3 = ritmo (como o REV indicator da Honda) — d.shift vem do C# já com o pisca
float3 CorGiro(float k, float3 normal, float3 aviso, float3 vermelho, float kAviso, float kVerm)
{
    return k >= kVerm ? vermelho : k >= kAviso ? aviso : normal;
}

// barras de nível (combustível, temperatura): n barras de x0 a x1, a "valor" (0..1) acende; estilo crescente opcional
float Barras(float2 p, float x0, float x1, float y, float alt, float n, float valor, float cresce, out float acesa)
{
    float larg = (x1 - x0) / n;
    float i = floor((p.x - x0) / larg);
    acesa = 0;
    if (i < 0 || i >= n) return 0;
    float h = alt * lerp(1, .45 + .55 * (i + 1) / n, cresce);
    float cx = x0 + (i + .5) * larg;
    acesa = step(i + .5, valor * n + .001);
    return Cob(dCaixa(p, float2(cx, y + h * .5), float2(larg * .5 - larg * .16, h * .5), min(larg * .12, .5)));
}

// linha fina
float Linha(float2 p, float2 a, float2 b, float esp) { return Cob(dSeg(p, a, b, esp)); }

// grau (°) e inclinação como inteiros sem sinal
float AbsInt(float v) { return floor(abs(v) + .5); }

// números de uma escala circular (sentido horário de a0 até a1): testa o número do setor do pixel e os vizinhos,
// para o algarismo nunca ser cortado na divisa entre setores. Devolve a cobertura e o valor desenhado (kOut).
float NumerosEscala(float2 p, float2 o, float rNum, float a0, float a1, float kMin, float kMax, float passo, float em, uint fonte, out float kOut)
{
    kOut = -1;
    float2 q = p - o;
    float varre = a0 - a1;
    float t = fmod((a0 - degrees(atan2(q.y, q.x))) + 720.0, 360.0) / varre;
    if (t > 1 + (360.0 / varre - 1) * .5) t -= 360.0 / varre;           // antes do início: negativo
    float kc = kMin + round(t * (kMax - kMin) / passo) * passo;
    float melhor = 0;
    [unroll] for (int j = -1; j <= 1; j++)
    {
        float k = kc + j * passo;
        if (k < kMin - .001 || k > kMax + .001) continue;
        float2 c = NoArco(o, rNum, a0 - varre * (k - kMin) / (kMax - kMin));
        if (any(abs(p - c) > em * 1.3)) continue;
        float a = Numero(p, c - float2(0, em * .36), em, k, 1, fonte, .5, 0);
        if (a > melhor) { melhor = a; kOut = k; }
    }
    return melhor;
}

// ---------------------------------------------------------------- africa.hlsl
// Honda Africa Twin CRF1100L — TFT de 6,5" + LCD monocromático embaixo, os dois em OLED de borda a borda.
// TFT (182,5 × 99,5 mm): modo TOUR/URBAN/GRAVEL/OFF-ROAD/USER no alto à esquerda, relógio no centro, giro em barra
// curva subindo da esquerda para a direita (layout "Silver"), velocidade grande, marcha em caixa verde, combustível,
// temperatura em 6 segmentos (layout "Gold") e os níveis P (potência), T (HSTC), W (wheelie) e EB (freio-motor).
// LCD (175,8 × 43 mm): velocidade, marcha, combustível e as espias, como o display secundário da moto.

#if defined(KXO_AFRICA_TFT)
float3 TelaAfricaTft(float2 p, KxDados d)
{
    float3 c = 0;
    float3 branco = Cor(0xF5F7FA), cinza = Cor(0x7A8694), escuro = Cor(0x161B21), verde = Cor(0x7BD44A), verm = Cor(0xE4002B);
    float3 ambar = Cor(0xFFAE1C), azul = Cor(0x3C8DFF);
    float ab = Abertura(d);
    if (ab > 0)
    {
        Soma(c, branco * ab, Texto(p, float2(0, 0), 14, uint4(0x49524641u, 0x54204143u, 0x004E4957u, 0x00000000u), 11u, 0, .5, .02));
        Soma(c, verm * ab, Cob(dCaixa(p, float2(0, -8), float2(30 * smoothstep(0, .5, d.tLiga), .55), .55)));
    }
    float e = Entra(d, .8);
    if (e <= 0) return c;
    uint modo = (uint)round(d.modo);

    // ---------- barra de alto: modo, relógio, temperatura
    float et = Entra(d, .9);
    float2 pm = float2(-80, 37);
    float aM = modo == 0 ? Texto(p, pm, 8.4, uint4(0x52554F54u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01) : modo == 1 ? Texto(p, pm, 8.4, uint4(0x41425255u, 0x0000004Eu, 0x00000000u, 0x00000000u), 5u, 0, 0, .01)
             : modo == 2 ? Texto(p, pm, 8.4, uint4(0x56415247u, 0x00004C45u, 0x00000000u, 0x00000000u), 6u, 0, 0, .01) : modo == 3 ? Texto(p, pm, 8.4, uint4(0x2D46464Fu, 0x44414F52u, 0x00000000u, 0x00000000u), 8u, 0, 0, .01)
             : Texto(p, pm, 8.4, uint4(0x52455355u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01);
    Pinta(c, branco, aM * et);
    Pinta(c, cinza, Texto(p, float2(-80, 31.5), 3.2, uint4(0x49444952u, 0x4D20474Eu, 0x0045444Fu, 0x00000000u), 11u, 1, 0, 0) * et);
    Pinta(c, branco, Relogio(p, float2(0, 38), 8, d.hora, d.minuto, 0, .5, 0, 1) * et);
    // temperatura (6 segmentos)
    float nT = saturate((d.temp - 50) / 70);
    float at; float bt = Barras(p, 56, 80, 37, 5.5, 6, nT, 1, at);
    float i6 = floor((p.x - 56) / 4);
    Pinta(c, lerp(escuro, i6 >= 5 ? verm : branco, at), bt * et);
    Pinta(c, cinza, Icone(p, float2(51, 39.5), 5.4, IC_TEMPERATURA, 0) * et);
    Pinta(c, escuro * 1.8, Linha(p, float2(-82, 28), float2(82, 28), .35) * et);

    // ---------- giro: barra curva da esquerda para a direita
    float2 o = float2(-6, -62);
    float escala = ceil((d.corte + 600) / 1000) * 1000, vIni = FaixaVermelha(d);
    float rpm = GiroMostrado(d, escala);
    const float a0 = 155, a1 = 52;
    float t; float da = dArco(p, o, 80, 8, a0, a1, t);
    if (da < 2 && t >= 0 && t <= 1)
    {
        float k = t * escala;
        float3 on = k >= vIni ? verm : branco, off = k >= vIni ? Cor(0x320A0E) : escuro;
        float seg = dSegmentos(t, 50, .16, 80 * radians(a0 - a1));
        if (d.shift > 0) on = lerp(on, ambar, d.shift);
        Pinta(c, lerp(off, on, step(k, rpm)), Cob(max(da, seg)) * e);
    }
    {
        float2 q = p - o; float r = length(q);
        if (r > 63 && r < 77)
        {
            float kN; float aN = NumerosEscala(p, o, 70.3, a0, a1, 0, escala / 1000, 1, 4.8, 1, kN);
            Pinta(c, kN * 1000 >= vIni ? verm : cinza, aN * e);
        }
    }
    Pinta(c, cinza, Texto(p, float2(-6, 2.6), 3, uint4(0x30303178u, 0x2F722030u, 0x006E696Du, 0x00000000u), 11u, 1, .5, 0) * e);

    // ---------- velocidade
    float ev = Entra(d, 1);
    Pinta(c, branco, Numero(p, float2(16, -24), 34, d.vel, 1, 0, 1, .005) * ev);
    Pinta(c, cinza, Texto(p, float2(17.5, -24), 5.4, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * ev);

    // ---------- marcha (caixa verde)
    float2 pg = float2(66, 3);
    float dg = dCaixa(p, pg, float2(13, 17), 2.5);
    float3 fundo = d.neutro > .5 ? Cor(0x0E3A12) : Cor(0x203A10);
    Pinta(c, fundo, Cob(dg) * e);
    Pinta(c, verde, Cob(abs(dg) - .5) * e);
    Pinta(c, d.neutro > .5 ? verde : branco, Marcha(p, pg + float2(0, -11), 28, d, 0, .5, .01) * Entra(d, 1.05));
    // combustível embaixo da marcha
    float ac; float b = Barras(p, 52, 80, -24, 5, 8, d.comb, 0, ac);
    Pinta(c, lerp(escuro, d.comb < .15 ? ambar : branco, ac), b * e);
    Pinta(c, d.comb < .15 ? ambar : cinza, Icone(p, float2(47.5, -21.5), 5, IC_COMBUSTIVEL, 0) * e);
    Pinta(c, cinza, Texto(p, float2(52, -30), 3, uint4(0x00000045u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);
    Pinta(c, cinza, Texto(p, float2(80, -30), 3, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);

    // ---------- trip / consumo à esquerda embaixo
    float er = Entra(d, 1.2);
    Pinta(c, cinza, Texto(p, float2(-80, -37.5), 3.2, uint4(0x50495254u, 0x00004120u, 0x00000000u, 0x00000000u), 6u, 1, 0, 0) * er);
    Pinta(c, branco, NumeroDec(p, float2(-46, -37.5), 6, d.trip, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(-80, -45.5), 3.2, uint4(0x20475641u, 0x534E4F43u, 0x00000000u, 0x00000000u), 8u, 1, 0, 0) * er);
    if (d.kmL < 0) Pinta(c, branco, Texto(p, float2(-46, -45.5), 6, uint4(0x2D2E2D2Du, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 1, 0) * er);
    else Pinta(c, branco, NumeroDec(p, float2(-46, -45.5), 6, d.kmL, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(-45, -45.5), 3, uint4(0x4C2F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * er);

    // ---------- níveis eletrônicos: P / T / W / EB (dependem do modo)
    uint pP = modo == 0 ? 1 : modo == 1 ? 2 : modo == 2 ? 3 : modo == 3 ? 4 : 2;
    uint pW = modo == 3 ? 0 : modo == 2 ? 3 : modo == 1 ? 2 : 1;
    uint pEB = modo == 0 ? 2 : modo == 1 ? 2 : 3;
    float yN = -42.5;
    float2 cs[4] = { float2(-16, yN), float2(4, yN), float2(24, yN), float2(44, yN) };
    [unroll] for (int k = 0; k < 4; k++)
    {
        float dc = dCaixa(p, cs[k], float2(8.5, 3.6), 3.6);
        bool tcAtua = k == 1 && d.tc > .05;
        float3 corC = tcAtua ? ambar : azul;
        Pinta(c, Cor(0x0C1828), Cob(dc) * er);
        Pinta(c, corC, Cob(abs(dc) - .35) * er * (tcAtua ? Pisca(d.tempo, 4) * .5 + .5 : 1));
        float2 pl = cs[k] + float2(-4.5, -1.6);
        float aL = k == 0 ? Texto(p, pl, 4.4, uint4(0x00000050u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, 0) : k == 1 ? Texto(p, pl, 4.4, uint4(0x00000054u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, 0)
                 : k == 2 ? Texto(p, pl, 4.4, uint4(0x00000057u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, 0) : Texto(p, pl, 4.4, uint4(0x00004245u, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 0, .5, 0);
        Pinta(c, cinza, aL * er);
        float v = k == 0 ? pP : k == 1 ? d.tcNivel : k == 2 ? pW : pEB;
        if (k == 2 && pW == 0) Pinta(c, branco, Texto(p, cs[k] + float2(3.5, -1.6), 4.4, uint4(0x0046464Fu, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 0, .5, 0) * er);
        else Pinta(c, branco, Numero(p, cs[k] + float2(3.5, -1.6), 4.4, v, 1, 0, .5, 0) * er);
    }
    // espias do TFT: setas e farol alto no alto, ao lado do relógio
    Pinta(c, verde, Cob(dSeta(p, float2(-22, 40.5), 6.4, -1)) * Lamp(d.piscaE, d));
    Pinta(c, verde, Cob(dSeta(p, float2(22, 40.5), 6.4, 1)) * Lamp(d.piscaD, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(33, 40.5), 6)) * Lamp(d.alto, d));
    if (d.grau > 3) Pinta(c, ambar, Texto(p, float2(66, -38.5), 4, uint4(0x45454857u, 0x0045494Cu, 0x00000000u, 0x00000000u), 7u, 0, .5, .01) * Pisca(d.tempo, 3) * e);
    return c;
}
#endif

#if defined(KXO_AFRICA_LCD)
float3 TelaAfricaLcd(float2 p, KxDados d)
{
    float3 c = 0;
    float3 lcd = Cor(0xDCE8FF), cinza = Cor(0x6E7C8E), escuro = Cor(0x141A22), verde = Cor(0x3CD86C), ambar = Cor(0xFFAE1C), verm = Cor(0xE4002B);
    float e = Entra(d, .6);
    // espias da esquerda e da direita (como no display de baixo da moto)
    Pinta(c, verde, Texto(p, float2(-77, 3), 9, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .02) * Lamp(d.neutro, d));
    Pinta(c, verm, Icone(p, float2(-77, -11), 7, IC_ALERTA, .01) * Lamp(d.temp > 115 ? 1 : 0, d));
    Pinta(c, ambar, Cob(dMotorCheck(p, float2(-65, -11), 7)) * Lamp(0, d));
    Pinta(c, ambar, Icone(p, float2(-65, 7), 6.4, IC_COMBUSTIVEL, .02) * Lamp(d.comb < .12 ? 1 : 0, d));
    Pinta(c, ambar, EspiaABS(p, float2(75, -10), 8, .02) * Lamp(d.abs, d));
    float tcL = max(Lamp(0, d), saturate(d.tc * 3) * Pisca(d.tempo, 4));
    Pinta(c, ambar, Texto(p, float2(75, 3), 7.4, uint4(0x00004354u, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 0, .5, .02) * tcL);
    Pinta(c, ambar, Icone(p, float2(61, -10), 6.4, IC_TEMPERATURA, .02) * Lamp(d.temp > 110 ? 1 : 0, d));
    if (e <= 0) return c;
    // velocidade e marcha
    Pinta(c, lcd, Numero(p, float2(24, -12), 27, d.vel, 1, 0, 1, .005) * e);
    Pinta(c, cinza, Texto(p, float2(25.5, -12), 4.6, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * e);
    Pinta(c, d.neutro > .5 ? verde : lcd, Marcha(p, float2(46, -12), 24, d, 0, .5, .01) * e);
    // combustível e ODO
    float ac; float b = Barras(p, -54, -34, 2, 7, 6, d.comb, 1, ac);
    Pinta(c, lerp(escuro, lcd, ac), b * e);
    Pinta(c, cinza, Texto(p, float2(-54, -5.5), 3, uint4(0x00000045u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);
    Pinta(c, cinza, Texto(p, float2(-34, -5.5), 3, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);
    Pinta(c, cinza, Texto(p, float2(-55, -15), 3, uint4(0x004F444Fu, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * e);
    Pinta(c, lcd, Numero(p, float2(-30, -15.5), 5, d.odo, 1, 0, 1, 0) * e);
    return c;
}
#endif

// ---------------------------------------------------------------- brutale.hlsl
// MV Agusta Brutale 1000 Serie Oro — TFT colorido em OLED no octógono inteiro (166 × 104 mm).
// Identidade: mostrador circular com o giro em volta (azul → vermelho), velocidade no miolo, marcha no recorte de
// cima, modo RACE/SPORT/RAIN/CUSTOM, controle de tração 1–8, coluna da direita TOTAL / TRIP / tempo de pilotagem
// e combustível em barras verdes. Serie Oro: detalhes dourados finos.
#if defined(KXO_BRUTALE)
float3 TelaBrutale(float2 p, KxDados d)
{
    float3 c = 0;
    float3 branco = Cor(0xF4F4F2), cinza = Cor(0x7D8590), escuro = Cor(0x13171C), ouro = Cor(0xD6B25E), azul = Cor(0x2C7CFF);
    float3 verm = Cor(0xE0142E), verde = Cor(0x3CD46A), ambar = Cor(0xFFAE1C), marinho = Cor(0x061426);
    float ab = Abertura(d);
    if (ab > 0)
    {
        Soma(c, branco * ab, Texto(p, float2(0, 2), 13, uint4(0x54555242u, 0x20454C41u, 0x30303031u, 0x00000000u), 12u, 0, .5, .02));
        Soma(c, ouro * ab, Texto(p, float2(0, -9), 6, uint4(0x49524553u, 0x524F2045u, 0x0000004Fu, 0x00000000u), 9u, 1, .5, 0));
    }
    float e = Entra(d, .8);
    if (e <= 0) return c;

    // ---------- mostrador
    float2 o = float2(-22, -3);
    const float a0 = 222, a1 = -42;
    float escala = 15000, vIni = FaixaVermelha(d);
    float rpm = GiroMostrado(d, escala);
    float2 q = p - o; float r = length(q);
    // miolo: vidro azul-marinho que some no preto (profundidade), aro dourado fino
    Pinta(c, marinho * (1 - smoothstep(14, 31, r)) * 1.4, Cob(r - 31) * e);
    Pinta(c, ouro * .8, Cob(dAnel(p, o, 31.5, .45)) * e);
    // anel do giro
    float t; float da = dArco(p, o, 40, 7, a0, a1, t);
    if (da < 2 && t >= 0 && t <= 1)
    {
        float k = t * escala;
        float aceso = step(k, rpm);
        float3 on = k >= vIni ? verm : lerp(azul, Cor(0x8FC2FF), saturate(t * 1.3));
        float3 off = k >= vIni ? Cor(0x2E0910) : escuro;
        float seg = dSegmentos(t, 60, .18, 40 * radians(264));
        if (d.corteAtivo > .5) on = lerp(on, verm, Pisca(d.tempo, 10));
        Pinta(c, lerp(off, on, aceso), Cob(max(da, seg)) * e);
    }
    // números ímpares por fora do aro dourado, como no original (3, 5, 7…)
    if (r > 42 && r < 54)
    {
        // escala 1…15 em passos de 2 (só os ímpares)
        float kN; float aN = NumerosEscala(p, o, 48.4, lerp(a0, a1, 1.0 / 15), a1, 1, 15, 2, 4.4, 1, kN);
        Pinta(c, kN * 1000 >= vIni ? verm : branco * .8, aN * e);
    }
    // marca do corte: traço dourado no anel
    Pinta(c, ouro, Cob(dSeg(p, NoArco(o, 35.6, lerp(a0, a1, d.corte / escala)), NoArco(o, 44.4, lerp(a0, a1, d.corte / escala)), .5)) * e);
    // velocidade no miolo
    float ev = Entra(d, 1);
    Pinta(c, branco, Numero(p, o + float2(0, -8.5), 26, d.vel, 1, 0, .5, .005) * ev);
    Pinta(c, cinza, Texto(p, o + float2(0, -15.5), 3.6, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, 0) * ev);
    // marcha no recorte de cima, numa cápsula dourada
    float2 pg = o + float2(0, 20);
    float dg = dCaixa(p, pg, float2(6.5, 7.5), 2.5);
    Pinta(c, Cor(0x0A0C10), Cob(dg) * e);
    Pinta(c, ouro, Cob(abs(dg) - .3) * e);
    Pinta(c, d.neutro > .5 ? verde : branco, Marcha(p, pg + float2(0, -5), 13, d, 0, .5, .01) * Entra(d, 1.05));
    // modo embaixo do miolo
    uint modo = (uint)round(d.modo);
    float2 pm = o + float2(0, -24.5);
    float aM = modo == 0 ? Texto(p, pm, 5.2, uint4(0x45434152u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, .5, .01) : modo == 1 ? Texto(p, pm, 5.2, uint4(0x524F5053u, 0x00000054u, 0x00000000u, 0x00000000u), 5u, 0, .5, .01)
             : modo == 2 ? Texto(p, pm, 5.2, uint4(0x4E494152u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, .5, .01) : Texto(p, pm, 5.2, uint4(0x54535543u, 0x00004D4Fu, 0x00000000u, 0x00000000u), 6u, 0, .5, .01);
    Pinta(c, modo == 0 ? verm : modo == 2 ? azul : ouro, aM * e);

    // ---------- alto: relógio, temperatura, setas
    float es = Entra(d, 1.15);
    Pinta(c, branco, Relogio(p, float2(-70, 38), 6.4, d.hora, d.minuto, 0, 0, 0, 1) * es);
    Pinta(c, cinza, Icone(p, float2(54, 40.2), 5.2, IC_TEMPERATURA, 0) * es);
    Pinta(c, d.temp > 112 ? verm : branco, Numero(p, float2(72, 38), 6.4, d.temp, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(73, 38), 3.4, uint4(0x00000043u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * es);
    Pinta(c, verde, Cob(dSeta(p, float2(-44, 45), 6.4, -1)) * Lamp(d.piscaE, d));
    Pinta(c, verde, Cob(dSeta(p, float2(44, 45), 6.4, 1)) * Lamp(d.piscaD, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(30, 45), 6)) * Lamp(d.alto, d));
    Pinta(c, ambar, EspiaABS(p, float2(-75, 20), 7, .02) * Lamp(d.abs, d));

    // ---------- coluna da direita
    float x0 = 30, x1 = 79;
    Pinta(c, ouro * .55, Linha(p, float2(x0, 28), float2(x1, 28), .3) * es);
    Pinta(c, branco, Numero(p, float2(x1 - 6, 17), 8.4, d.odo, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(x1, 17), 3.2, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(x1, 12), 3.2, uint4(0x41544F54u, 0x0000004Cu, 0x00000000u, 0x00000000u), 5u, 1, 1, 0) * es);
    Pinta(c, ouro * .35, Linha(p, float2(x0, 8.5), float2(x1, 8.5), .25) * es);
    Pinta(c, branco, NumeroDec(p, float2(x1 - 6, -2), 8.4, d.trip, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(x1, -2), 3.2, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(x1, -7), 3.2, uint4(0x50495254u, 0x00003120u, 0x00000000u, 0x00000000u), 6u, 1, 1, 0) * es);
    Pinta(c, ouro * .35, Linha(p, float2(x0, -10.5), float2(x1, -10.5), .25) * es);
    // controle de tração: nível e intervenção
    Pinta(c, cinza, Texto(p, float2(x0, -20), 3.6, uint4(0x00004354u, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 0, 0) * es);
    Pinta(c, branco, Numero(p, float2(x0 + 9, -20.5), 7, d.tcNivel, 1, 0, 0, 0) * es);
    float ai; float bi = Barras(p, x0 + 17, x1, -22, 4.5, 8, d.tcNivel / 8, 0, ai);
    Pinta(c, lerp(escuro, ouro, ai), bi * es);
    Pinta(c, ambar, Cob(dCaixa(p, float2((x0 + 17 + x1) * .5, -25), float2((x1 - x0 - 17) * .5 * saturate(d.tc), .5), .5)) * es);
    // combustível (verde, como no original) e autonomia — a borda chanfrada encurta a coluna embaixo
    Pinta(c, cinza, Texto(p, float2(x0, -34), 3.6, uint4(0x6C657546u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * es);
    float ac; float b = Barras(p, x0 + 10, 70, -35, 3, 6, d.comb, 0, ac);
    Pinta(c, lerp(escuro, d.comb < .15 ? ambar : verde, ac), b * es);
    Pinta(c, cinza, Texto(p, float2(x0, -43.5), 3.2, uint4(0x474E4152u, 0x00000045u, 0x00000000u, 0x00000000u), 5u, 1, 0, 0) * es);
    if (d.autonomia < 0) Pinta(c, branco, Texto(p, float2(58, -43.5), 5, uint4(0x002D2D2Du, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 0, 1, 0) * es);
    else Pinta(c, branco, Numero(p, float2(58, -43.5), 5, d.autonomia, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(59, -43.5), 3.2, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 0, 0) * es);
    // linha dourada da base com o "N" e o grau
    if (d.grau > 3) Pinta(c, ambar, Numero(p, float2(-66, -30), 7, AbsInt(d.grau), 1, 0, .5, 0) * es);
    if (d.grau > 3) Pinta(c, ambar, Texto(p, float2(-66, -35), 3, uint4(0x45454857u, 0x0045494Cu, 0x00000000u, 0x00000000u), 7u, 1, .5, 0) * es);
    return c;
}
#endif

// ---------------------------------------------------------------- cb500x.hlsl
// Honda CB500X — LCD negativo azulado reinterpretado em OLED, janela inteira (162,8 × 78,8 mm, recorte embaixo).
// Identidade: arco de segmentos do giro à esquerda com a marcha no meio (família CB650R/CB500), velocidade grande,
// relógio no alto, combustível e temperatura em barras (o segmento H pisca), REV indicator que pisca → pisca
// rápido → muito rápido perto do corte. Branco-gelo com acento azul, vermelho Honda na faixa vermelha.
#if defined(KXO_CB500X)
float3 TelaCb500x(float2 p, KxDados d)
{
    float3 c = 0;
    float3 gelo = Cor(0xEAF3FF), cinza = Cor(0x74849A), escuro = Cor(0x141A22), azul = Cor(0x3C8DFF);
    float3 verm = Cor(0xE4002B), verde = Cor(0x34D86C), ambar = Cor(0xFFAD1F);
    float ab = Abertura(d);
    if (ab > 0) Soma(c, gelo * ab, Texto(p, float2(0, -4), 14, uint4(0x30354243u, 0x00005830u, 0x00000000u, 0x00000000u), 6u, 0, .5, .02));
    float e = Entra(d, .8);
    if (e <= 0) return c;

    // ---------- arco do giro (40 segmentos)
    float2 o = float2(-48, -4.5);
    float escala = ceil((d.corte + 600) / 1000) * 1000;
    float vIni = FaixaVermelha(d);
    float rpm = GiroMostrado(d, escala);
    float t; float da = dArco(p, o, 28, 6, 225, -35, t);
    if (da < 2 && t >= 0 && t <= 1)
    {
        float k = t * escala;
        float seg = dSegmentos(t, 40, .3, 28 * radians(260));
        float aceso = step(k, rpm);
        float3 on = k >= vIni ? verm : lerp(azul, gelo, saturate(t * 1.6));
        float3 off = k >= vIni ? Cor(0x32090E) : escuro;
        Pinta(c, lerp(off, on, aceso), Cob(max(da, seg)) * e);
    }
    // números 0,2,4… por dentro
    {
        float kN; float aN = NumerosEscala(p, o, 18.2, 225, -35, 0, escala / 1000, 2, 4.8, 1, kN);
        Pinta(c, kN * 1000 >= vIni ? verm : cinza, aN * e);
    }
    // marcha no centro do arco
    float3 corM = d.neutro > .5 ? verde : gelo;
    Pinta(c, corM, Marcha(p, o + float2(0, -7.5), 21, d, 0, .5, .01) * Entra(d, 1.1));
    Pinta(c, cinza, Texto(p, o + float2(0, -13.2), 3.2, uint4(0x52414547u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, 0) * e);
    Pinta(c, cinza, Texto(p, o + float2(14, -22.6), 2.6, uint4(0x30303178u, 0x6D2F7230u, 0x00006E69u, 0x00000000u), 10u, 1, 0, 0) * e);

    // ---------- velocidade
    float ev = Entra(d, 1);
    Pinta(c, gelo, Numero(p, float2(40, -15), 34, d.vel, 1, 0, 1, .005) * ev);
    Pinta(c, cinza, Texto(p, float2(40, -23), 4.8, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 1, 0) * ev);

    // ---------- relógio e REV indicator (no alto, ao centro)
    Pinta(c, gelo, Relogio(p, float2(0, 27), 7.6, d.hora, d.minuto, 0, .5, 0, 1) * e);
    float dRev = dCaixa(p, float2(0, 36), float2(16, 1.1), 1.1);
    Pinta(c, escuro, Cob(dRev) * e);
    Pinta(c, gelo, Cob(dRev) * d.shift * e);

    // ---------- coluna da direita: combustível e temperatura
    float er = Entra(d, 1.2);
    float ac; float b = Barras(p, 57, 79, 13.5, 6, 6, d.comb, 0, ac);
    Pinta(c, lerp(escuro, d.comb < .15 ? ambar : gelo, ac), b * er);
    Pinta(c, d.comb < .15 ? ambar : cinza, Icone(p, float2(52.5, 16.5), 5.6, IC_COMBUSTIVEL, 0) * er);
    Pinta(c, cinza, Texto(p, float2(57.5, 8.5), 3.2, uint4(0x00000045u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * er);
    Pinta(c, cinza, Texto(p, float2(78.5, 8.5), 3.2, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * er);
    float nT = saturate((d.temp - 50) / 70);       // 50 °C → 120 °C
    float at; float bt = Barras(p, 57, 79, -2, 6, 6, nT, 0, at);
    float i6 = floor((p.x - 57) / (22.0 / 6));
    float quente = d.temp > 115 ? Pisca(d.tempo, 2) : 1;
    Pinta(c, lerp(escuro, i6 >= 5 ? verm : gelo, at * (i6 >= 5 ? quente : 1)), bt * er);
    Pinta(c, cinza, Icone(p, float2(52.5, 1), 5.4, IC_TEMPERATURA, 0) * er);
    Pinta(c, cinza, Texto(p, float2(57.5, -7), 3.2, uint4(0x00000043u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * er);
    Pinta(c, cinza, Texto(p, float2(78.5, -7), 3.2, uint4(0x00000048u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * er);
    // trip / odômetro (embaixo à direita)
    Pinta(c, cinza, Texto(p, float2(47, -15), 3.2, uint4(0x50495254u, 0x00004120u, 0x00000000u, 0x00000000u), 6u, 1, 0, 0) * er);
    Pinta(c, gelo, NumeroDec(p, float2(78.5, -15.5), 5.6, d.trip, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(47, -24), 3.2, uint4(0x004F444Fu, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * er);
    Pinta(c, gelo, Numero(p, float2(76, -24.5), 5.6, d.odo, 1, 0, 1, 0) * er);
    // consumo médio (embaixo, na parte mais funda da janela)
    Pinta(c, cinza, Texto(p, float2(34, -34), 3.2, uint4(0x00475641u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * er);
    if (d.kmL < 0) Pinta(c, gelo, Texto(p, float2(60, -34.5), 5.6, uint4(0x2D2E2D2Du, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 1, 0) * er);
    else Pinta(c, gelo, NumeroDec(p, float2(60, -34.5), 5.6, d.kmL, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(61, -34), 3.2, uint4(0x4C2F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * er);

    // ---------- espias no alto
    float y = 33.2;
    Pinta(c, verde, Cob(dSeta(p, float2(-73, y), 7, -1)) * Lamp(d.piscaE, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(-60, y), 6.6)) * Lamp(d.alto, d));
    Pinta(c, ambar, EspiaABS(p, float2(-47.5, y), 7.4, .02) * Lamp(d.abs, d));
    Pinta(c, ambar, Cob(dMotorCheck(p, float2(46, y), 7)) * Lamp(0, d));
    Pinta(c, verde, Texto(p, float2(59, y - 2.6), 7.4, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .02) * Lamp(d.neutro, d));
    Pinta(c, verde, Cob(dSeta(p, float2(73, y), 7, 1)) * Lamp(d.piscaD, d));
    return c;
}
#endif

// ---------------------------------------------------------------- cg160.hlsl
// Honda CG 160 Fan 2025 — painel digital Blackout. Face da carcaça inteira (138,6 x 61,6 mm): moldura com trama fina, fileira de espias
// no alto e o LCD negativo de 84 x 32 mm. Posições tiradas do desenho do manual (D2203-MAN-1332, p. 29 e 35); cores, das fotos.
// O símbolo do ABS existe no desenho do manual, mas é só da Titan: na Fan ele não aparece.
#if defined(KXO_CG160)

// segmento hexagonal horizontal (L = comprimento, e = espessura) centrado em 0
float dSeg7(float2 q, float L, float e) { q = abs(q); return max(q.y - e * .5, (q.x + q.y - L * .5) * .7071); }
// algarismo de sete segmentos em itálico: pos = canto de baixo à esquerda; m = máscara (bit 0 a, 1 b, 2 c, 3 d, 4 e, 5 f, 6 g, 7 diagonal do N)
float Algarismo(float2 p, float2 pos, float w, float h, float e, uint m)
{
    float2 q = p - pos; q.x -= q.y * .165;
    float a = 0;
    if (q.x > -1 && q.x < w + 1 && q.y > -1 && q.y < h + 1)
    {
        float g = e * .16, hw = w - e, hv = (h - e) * .5, d = 9;
        if (m & 1u) d = min(d, dSeg7(q - float2(w * .5, h - e * .5), hw + e * .9 - g, e));
        if (m & 8u) d = min(d, dSeg7(q - float2(w * .5, e * .5), hw + e * .9 - g, e));
        if (m & 64u) d = min(d, dSeg7(q - float2(w * .5, h * .5), hw + e * .9 - g, e * .86));
        if (m & 2u) d = min(d, dSeg7((q - float2(w - e * .5, h * .5 + hv * .5)).yx, hv + e * .9 - g, e));
        if (m & 4u) d = min(d, dSeg7((q - float2(w - e * .5, h * .5 - hv * .5)).yx, hv + e * .9 - g, e));
        if (m & 16u) d = min(d, dSeg7((q - float2(e * .5, h * .5 - hv * .5)).yx, hv + e * .9 - g, e));
        if (m & 32u) d = min(d, dSeg7((q - float2(e * .5, h * .5 + hv * .5)).yx, hv + e * .9 - g, e));
        if (m & 128u) d = min(d, dSeg(q, float2(e * 1.25, h - e * 1.5), float2(w - e * 1.25, e * 1.5), e * .8));
        a = Cob(d);
    }
    return a;
}
uint Mascara(uint n)
{
    static const uint t[10] = { 63u, 6u, 91u, 79u, 102u, 109u, 125u, 7u, 127u, 111u };
    return t[min(n, 9u)];
}
// número alinhado à direita em até nd casas; zeros à esquerda só até minDig; valor < 0 = traços
float Segmentos(float2 p, float2 dir, float w, float h, float e, float passo, float valor, int nd, int minDig)
{
    float a = 0; int i = (int)floor((dir.x - p.x + (p.y - dir.y) * .165) / passo);
    if (i >= 0 && i < nd && p.y > dir.y - 1 && p.y < dir.y + h + 1)
    {
        uint m = 64u;
        if (valor >= 0)
        {
            uint v = (uint)round(valor), pot = 1u; [loop] for (int k = 0; k < i; k++) pot *= 10u;
            m = (v >= pot || i < minDig) ? Mascara((v / pot) % 10u) : 0u;
        }
        a = Algarismo(p, float2(dir.x - (i + 1) * passo + (passo - w) * .5, dir.y), w, h, e, m);
    }
    return a;
}

// conta-giros: coluna inclinada, curva e trecho reto. Devolve a distância da faixa e k = milhares de rpm naquele ponto
float FaixaGiro(float2 p, out float k)
{
    const float2 a = float2(-23.1, -18.4), c = float2(-14.9, -3.0); const float R = 5.5, esp = 2.3;
    float2 q = p - c; float ang = degrees(atan2(q.y, q.x)), d;
    if (p.x >= c.x) { float x = p.x - (p.y - (c.y + R)) * .165; k = 4.05 + (x - c.x) / 6.76; d = max(abs(p.y - (c.y + R)) - esp * .5, x - 33.4); }
    else if (ang > 0 && ang < 170.8) { k = lerp(2.6, 4.05, saturate((170.8 - ang) / 80.8)); d = abs(length(q) - R) - esp * .5; }
    else { float2 fim = c + R * float2(-.987, .159), v = fim - a; float L = length(v); v /= L; float2 r = p - a; float s = dot(r, v); k = s / L * 2.6; d = max(abs(dot(r, float2(-v.y, v.x))) - esp * .5, -s); }
    return d;
}

// o LCD ocupa 61% da largura do mostrador no desenho do manual: 84 x 32 mm
float2 CgLcd(float2 p) { return (p - float2(0, -7.1)) / 1.08 + float2(0, -7.1); }

float3 TelaCg160(float2 p, KxDados d)
{
    float3 c = 0, branco = Cor(0xF2F4F0), verde = Cor(0x22E06A), azul = Cor(0x2F62FF), ambar = Cor(0xFF9A14), verm = Cor(0xFF2A1C);
    float teste = d.tLiga >= 0 && d.tLiga < 2.3 ? 1 : 0;              // ignição ligada: todos os modos e segmentos aparecem (manual, p. 30)
    float nivel = fmod(d.ajuste, 10.), ajuste = floor(d.ajuste / 10.), pisca = step(.5, frac(d.tempo * 1.25));
    float luz = lerp(.30, 1, (nivel - 1) / 4);                        // cinco níveis de brilho (p. 34)

    // ---------- espias (LED atrás da moldura: somem quando apagadas)
    float y = 17.0;
    Pinta(c, verde, Cob(dSeta(p, float2(-43.1, y), 6.2, -1)) * max(d.piscaE, teste));
    {   // farol alto: cúpula cheia à direita e quatro raios horizontais
        float2 q = p - float2(-14.4, y); float r = max(length(q * float2(.86, 1)) - 2.15, -q.x - .15);
        [unroll] for (int i = 0; i < 4; i++) r = min(r, dCaixa(q, float2(-2.0, -1.65 + i * 1.1), float2(1.35, .28), .1));
        Pinta(c, azul * 1.5, Cob(r) * max(d.alto, teste));
    }
    Pinta(c, verde, Texto(p, float2(14.3, y - 2.35), 6.6, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .035) * max(d.neutro, teste));
    Pinta(c, ambar, Cob(dMotorCheck(p, float2(28.4, y), 6.0)) * teste);      // PGM-FI: acende brevemente ao ligar
    Pinta(c, verde, Cob(dSeta(p, float2(42.9, y), 6.2, 1)) * max(d.piscaD, teste));

    // ---------- LCD negativo
    p = CgLcd(p);
    float lcd = Cob(dCaixa(p, float2(0, -7.1), float2(39, 14.8), .5));
    float3 t = Cor(0x05070E) * 1.1;                                   // o preto do negativo deixa passar um fio de luz azulada
    float a = 0, av = 0, tt;
    // molduras
    a = max(a, max(Linha(p, float2(-24.6, 7.7), float2(-26.6, -3.2), .22), Linha(p, float2(-28.2, -5.8), float2(-39, -5.85), .22)));
    a = max(a, Cob(dArco(p, float2(-28.3, -4.0), 1.8, .22, 10, -88, tt)));
    a = max(a, Cob(dArco(p, float2(-29.7, -7.75), 1.9, .22, 0, 88, tt)));
    a = max(a, Linha(p, float2(-27.8, -7.9), float2(-30.2, -21.9), .22));
    a = max(a, max(Linha(p, float2(12.9, -21.9), float2(15.45, -5.2), .22), Linha(p, float2(17.9, -2.65), float2(39, -2.65), .22)));
    a = max(a, Cob(dArco(p, float2(18.0, -5.2), 2.55, .22, 180, 92, tt)));
    // combustível: seis segmentos do E ao F; o primeiro pisca na reserva (2,5 L)
    {
        float f = (p.y + 3.2) / 8.4, x0 = -34.6 + f * 1.35, x1 = -31.3 + f * 3.4;
        a = max(a, Cob(max(abs(p.x - x0 + .55) - .13, max(-3.7 - p.y, p.y - 5.4))));
        float i = floor(f * 6), reserva = d.comb * 14.0 <= 2.5 ? 1 : 0, acesos = max(1, ceil(d.comb * 6 - .02));
        float on = teste > .5 ? 1 : reserva > .5 ? (i < .5 ? pisca : 0) : step(i + .5, acesos);
        if (f >= 0 && f < 1) a = max(a, on * Cob(max(max(x0 - p.x, p.x - x1), abs(frac(f * 6) - .5) * 1.4 - .57)));
        a = max(a, Texto(p, float2(-33.4, -5.35), 2.5, uint4(0x00000045u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .03));
        a = max(a, Texto(p, float2(-30.2, 5.55), 2.5, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .03));
        a = max(a, Icone(p, float2(-37.0, 1.4), 3.1, IC_COMBUSTIVEL, .03));
    }
    // marcha: N no neutro, "-" quando a marcha não está engatada (p. 30)
    a = max(a, Texto(p, float2(-33.3, -9.0), 2.5, uint4(0x52414547u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, .5, .02));
    {
        uint m = teste > .5 ? 255u : d.modo > .5 || d.marcha < -.5 ? 64u : d.neutro > .5 || d.marcha < .5 ? 182u : Mascara((uint)round(d.marcha));
        a = max(a, Algarismo(p, float2(-37.6, -20.0), 5.1, 9.6, 1.05, m));
    }
    // conta-giros: um traço a cada 200 rpm
    {
        float k; float df = FaixaGiro(p, k); float seg = (abs(frac(k * 5) - .5) - .40) * 1.30;
        float kt = floor(k * 5) / 5; float aceso = teste > .5 || kt * 1000 < d.rpm - 60 ? 1 : .012;
        if (k >= 0 && k < 11.2) a = max(a, Cob(max(df, seg)) * aceso);
        [unroll] for (int i = 0; i < 12; i++)
        {
            float2 o = i == 0 ? float2(-27.0, -19.5) : i == 1 ? float2(-25.9, -13.0) : i == 2 ? float2(-24.6, -6.7) : i == 3 ? float2(-22.7, .4) : float2(-15.7 + (i - 4) * 6.83, 4.55);
            if (abs(p.x - o.x) < 3 && abs(p.y - o.y - .9) < 3)
            {
                float n = Numero(float2(p.x - (p.y - o.y) * .165, p.y), o, 2.75, i, 1, 0, .5, .04);
                if (i >= 10) av = max(av, n); else a = max(a, n);
            }
        }
        av = max(av, Linha(p, float2(20.8, 4.15), float2(33.8, 4.15), .14));
        a = max(a, Texto(p, float2(33.2, -1.75), 2.15, uint4(0x30303178u, 0x6D2F7230u, 0x00006E69u, 0x00000000u), 10u, 1, 1, .02));
    }
    // velocidade
    a = max(a, Segmentos(p, float2(11.0, -17.6), 11.2, 15.4, 2.15, 13.4, teste > .5 ? 188 : min(d.vel, 199), 3, 1));
    a = max(a, Texto(p, float2(7.4, -20.6), 2.7, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, .02));
    // indicador de partida a frio: acende brevemente ao ligar; depois só com o motor a 15 graus ou menos (p. 36)
    a = max(a, (teste > .5 || d.temp <= 15 && d.temp > -50 ? 1 : 0) * Icone(p, float2(36.3, 1.8), 4.6, IC_COMBUSTIVEL, .02));

    // ---------- mostrador 1: relógio (12 h), consumo atual, AVG
    const float w = 2.75, h = 4.2, e = .60; float rel = teste < .5 && (d.m1 < .5 || ajuste > .5) ? 1 : 0;
    {
        float2 o = float2(37.2, -7.9); const float ps = 3.55; float val = d.m1 > 1.5 ? d.medio : d.instantaneo, ponto = 0;
        if (ajuste > 2.5)
        {
            float i = floor((o.x - p.x) / 2.5);
            if (i >= 0 && i < nivel) a = max(a, Cob(abs(dCaixa(p, float2(o.x - (i + .5) * 2.5, o.y + 1.5), float2(.75, 1.3), .5)) - .25));
        }
        else if (rel > .5)
        {
            float vm = ajuste > 1.5 ? pisca : 1, vh = ajuste > .5 && ajuste < 1.5 ? pisca : 1;
            a = max(a, vm * Segmentos(p, o, w, h, e, ps, d.minuto12, 2, 2));
            a = max(a, vh * Segmentos(p, o - float2(ps * 2 + .7, 0), w, h, e, ps, d.hora12, 2, 1));
            float2 q = p - o - float2(-ps * 2 - .10, 0);
            a = max(a, Cob(min(dCirculo(q, float2(.22, 1.3), .30), dCirculo(q, float2(.48, 2.9), .30))));
        }
        else
        {
            a = max(a, Segmentos(p, o, w, h, e, ps, teste > .5 ? 1888 : val < 0 ? -1 : floor(val * 10 + .5), teste > .5 ? 4 : 3, 2));
            a = max(a, Cob(dCirculo(p, o + float2(-ps + .05, .25), .3)));
            a = max(a, Texto(p, float2(37.6, -10.6), 2.1, uint4(0x4C2F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 1, .02));
            if (d.m1 > 1.5 || teste > .5) a = max(a, Texto(p, float2(19.4, -5.7), 2.35, uint4(0x00475641u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 0, 0, .02));
        }
    }
    // ---------- mostrador 2: TOTAL, TRIP A, TRIP B
    {
        float2 o = float2(37.2, -18.6); const float ps = 3.62; float trip = d.m2 > .5 ? 1 : 0, km = d.m2 > 1.5 ? d.tripB : d.tripA, zera = d.desdeZerar < 1.2 ? pisca : 1;
        if (teste > .5 || trip < .5) a = max(a, Texto(p, float2(17.0, -13.7), 2.35, uint4(0x41544F54u, 0x0000004Cu, 0x00000000u, 0x00000000u), 5u, 0, 0, .02));
        if (teste > .5 || trip > .5) a = max(a, Texto(p, float2(25.8, -13.7), 2.35, uint4(0x50495254u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .02));
        if (teste > .5 || trip > .5 && d.m2 < 1.5) { float2 b = float2(32.9, -12.9); a = max(a, Cob(dCaixa(p, b, float2(1.25, 1.05), .25)) * (1 - Texto(p, b - float2(0, .72), 2.0, uint4(0x00000041u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .03))); }
        if (teste > .5 || d.m2 > 1.5) { float2 b = float2(36.0, -12.9); a = max(a, Cob(dCaixa(p, b, float2(1.25, 1.05), .25)) * (1 - Texto(p, b - float2(0, .72), 2.0, uint4(0x00000042u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .03))); }
        float valor = teste > .5 ? 888888 : trip > .5 ? floor(km * 10 + .05) : min(floor(d.odo), 999999);
        a = max(a, (trip > .5 && teste < .5 ? zera : 1) * Segmentos(p, o, w, h, e, ps, valor, 6, trip > .5 ? 2 : 1));
        if (teste > .5 || trip > .5) a = max(a, Cob(dCirculo(p, o + float2(-ps + .05, .25), .3)) * zera);
        a = max(a, Texto(p, float2(37.6, -21.2), 2.1, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 1, .02));
    }
    Pinta(t, branco * .92, a); Pinta(t, verm * .85, av);
    return lerp(c, t * luz, lcd);
}

// plástico do mostrador: trama fina em volta, LCD liso e escuro
float3 CgMostrador(float2 p, out float liso)
{
    float lcd = Cob(dCaixa(CgLcd(p), float2(0, -7.1), float2(39, 14.8), .5)), faixa = Cob(dCaixa(p, float2(0, 17.0), float2(47, 3.4), .6));
    float2 q = p / .86; q.x += .5 * fmod(abs(floor(q.y)), 2); float2 f = abs(frac(q) - .5);
    float trama = lerp(.5, smoothstep(.50, .22, max(f.x, f.y)), saturate(1.4 - kAA * 2.2));     // de longe a trama vira cinza liso, sem serrilhar
    float3 alb = lerp(Cor(0x0B0B0D), Cor(0x1A1B1D), trama); alb = lerp(alb, Cor(0x060607), faixa); alb = lerp(alb, Cor(0x06070B), lcd);
    liso = lerp(lerp(.46, .62, faixa), .86, lcd);
    return alb;
}
#endif

// ---------------------------------------------------------------- ducati.hlsl
// Ducati Streetfighter V4 S — TFT 5" em OLED na face inteira (158,8 × 99,5 mm, "sobrancelha" no alto ao centro).
// Identidade (info mode "Road"): conta-giros redondo à direita com ponteiro e o rastro branco que fica laranja e
// depois vermelho perto do corte (o shift light da Ducati), marcha no centro do mostrador, velocidade grande no
// alto à esquerda, modo RACE/SPORT/STREET/WET em vermelho Ducati e os níveis DTC / EBC / ABS.
#if defined(KXO_DUCATI)
// escala não linear do original: 1 mil embaixo (270°), 6 mil a 220°, 12 mil no alto (100°), 17 mil à direita (4,5°)
float AnguloDucati(float k)
{
    if (k <= 1) return 270 + (1 - k) * 12;
    if (k <= 6) return lerp(270, 220, (k - 1) / 5);
    if (k <= 12) return lerp(220, 100, (k - 6) / 6);
    return lerp(100, 4.5, (k - 12) / 5);
}
float KDucati(float ang)   // inverso (graus no intervalo 4.5..282)
{
    if (ang >= 270) return 1 - (ang - 270) / 12;
    if (ang >= 220) return lerp(1, 6, (270 - ang) / 50);
    if (ang >= 100) return lerp(6, 12, (220 - ang) / 120);
    return lerp(12, 17, (100 - ang) / 95.5);
}

float3 TelaDucati(float2 p, KxDados d)
{
    float3 c = 0;
    float3 branco = Cor(0xF5F5F5), cinza = Cor(0x7F858C), escuro = Cor(0x15181C), vermD = Cor(0xD2001A), laranja = Cor(0xFF7A00);
    float3 verde = Cor(0x36D86A), ambar = Cor(0xFFAE1C), azul = Cor(0x3C8DFF);
    float ab = Abertura(d);
    if (ab > 0)
    {
        Soma(c, branco * ab, Texto(p, float2(0, 0), 12, uint4(0x45525453u, 0x49465445u, 0x45544847u, 0x00000052u), 13u, 0, .5, .02));
        Soma(c, vermD * ab, Texto(p, float2(0, -10), 7, uint4(0x53203456u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, .5, .02));
    }
    float e = Entra(d, .8);
    if (e <= 0) return c;

    // ---------- conta-giros
    float2 o = float2(34, -3);
    float2 q = p - o; float r = length(q);
    float ang = degrees(atan2(q.y, q.x)); if (ang < 0) ang += 360;    // 0..360
    if (ang < 4.5 && ang > 0) ang += 360;
    float kPix = (ang >= 4.5 && ang <= 282) ? KDucati(ang) : -1;
    float rpm = GiroMostrado(d, 17000) / 1000, corteK = d.corte / 1000, vIni = FaixaVermelha(d) / 1000;
    // fundo do mostrador: aro fino e escala
    Pinta(c, Cor(0x2A2E33), Cob(dAnel(p, o, 39, .5)) * e * step(0, kPix));
    if (r > 30 && r < 38.6 && kPix >= 0)
    {
        float i4 = round(kPix * 4);
        float a = AnguloDucati(i4 / 4);
        bool maior = fmod(i4, 4) == 0;
        float dm = dSeg(p, NoArco(o, maior ? 32.2 : 34.6, a), NoArco(o, 38, a), maior ? 1 : .5);
        Pinta(c, i4 / 4 >= vIni ? vermD : branco * .9, Cob(dm) * e);
    }
    if (r > 18 && r < 32)
    {
        // número do setor e vizinhos (nunca corta o algarismo); de 1 a 6 mil a escala é comprimida: só 1 e 6
        float kc = round(kPix >= 0 ? kPix : (ang < 323 ? 1 : 17));
        [unroll] for (int j = -1; j <= 1; j++)
        {
            float k = kc + j;
            if (k < 1 || k > 17 || (k < 6 && k != 1)) continue;
            float2 cn = NoArco(o, 25.4, AnguloDucati(k));
            if (any(abs(p - cn) > 7)) continue;
            Pinta(c, k >= vIni ? vermD : branco, Numero(p, cn - float2(0, 1.8), 5, k, 1, 0, .5, 0) * e);
        }
    }
    // rastro do giro: branco → laranja (perto da troca) → vermelho (corte)
    if (kPix >= 0 && kPix <= rpm && r > 39.6 && r < 44.5)
    {
        float3 corR = rpm >= corteK - .15 ? vermD : rpm >= corteK - 1.2 ? laranja : branco;
        float fade = .35 + .65 * saturate((kPix - (rpm - 4)) / 4);
        if (d.corteAtivo > .5) corR = lerp(corR, branco, Pisca(d.tempo, 12));
        Pinta(c, corR * fade, Cob(dAnel(p, o, 42, 4.2)) * e);
    }
    // ponteiro
    float aP = AnguloDucati(clamp(rpm, 0, 17.4));
    float2 ponta = NoArco(o, 44, aP);
    float dp = dSeg(p, NoArco(o, 15, aP), ponta, 1.1);
    Pinta(c, branco, Cob(dp) * e);
    Pinta(c, vermD, Cob(dSeg(p, NoArco(o, 36, aP), ponta, 1.3)) * e);
    // marcha no centro
    Pinta(c, cinza, Texto(p, o + float2(0, 9), 3.6, uint4(0x72616547u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, 0) * e);
    Pinta(c, d.neutro > .5 ? verde : branco, Marcha(p, o + float2(0, -9), 24, d, 0, .5, .01) * Entra(d, 1.05));
    Pinta(c, cinza, Texto(p, o + float2(0, -20.5), 3, uint4(0x204D5052u, 0x30312078u, 0x00003030u, 0x00000000u), 10u, 1, .5, 0) * e);

    // ---------- velocidade (alto à esquerda)
    float ev = Entra(d, 1);
    Pinta(c, branco, Numero(p, float2(-17, 17), 30, d.vel, 1, 0, 1, .005) * ev);
    Pinta(c, cinza, Texto(p, float2(-15.5, 17), 4.6, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * ev);

    // ---------- modo e níveis
    float el = Entra(d, 1.15);
    uint modo = (uint)round(d.modo);
    float2 pm = float2(-74, 4);
    float aM = modo == 0 ? Texto(p, pm, 8.4, uint4(0x45434152u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01) : modo == 1 ? Texto(p, pm, 8.4, uint4(0x524F5053u, 0x00000054u, 0x00000000u, 0x00000000u), 5u, 0, 0, .01)
             : modo == 2 ? Texto(p, pm, 8.4, uint4(0x45525453u, 0x00005445u, 0x00000000u, 0x00000000u), 6u, 0, 0, .01) : Texto(p, pm, 8.4, uint4(0x00544557u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 0, 0, .01);
    Pinta(c, vermD, aM * el);
    uint ebc = modo == 0 ? 1 : modo == 1 ? 2 : 3, absN = modo == 0 ? 1 : modo == 1 ? 2 : 3;
    float yN = -7;
    [unroll] for (int k = 0; k < 3; k++)
    {
        float x = -74 + k * 17;
        float aL = k == 0 ? Texto(p, float2(x, yN), 3.4, uint4(0x00435444u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) : k == 1 ? Texto(p, float2(x, yN), 3.4, uint4(0x00434245u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) : Texto(p, float2(x, yN), 3.4, uint4(0x00534241u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0);
        bool atua = (k == 0 && d.tc > .05) || (k == 2 && d.abs > .5 && d.vel > 5);
        Pinta(c, atua ? ambar : cinza, aL * el);
        float v = k == 0 ? d.tcNivel : k == 1 ? ebc : absN;
        Pinta(c, atua ? ambar : branco, Numero(p, float2(x, yN - 7), 6.4, v, 1, 0, 0, 0) * el);
    }
    // combustível e temperatura
    float ac; float b = Barras(p, -66, -30, -27.5, 3.4, 8, d.comb, 0, ac);
    Pinta(c, lerp(escuro, d.comb < .15 ? ambar : branco, ac), b * el);
    Pinta(c, d.comb < .15 ? ambar : cinza, Icone(p, float2(-71, -26), 4.8, IC_COMBUSTIVEL, 0) * el);
    Pinta(c, cinza, Icone(p, float2(-71, -34), 4.6, IC_TEMPERATURA, 0) * el);
    Pinta(c, d.temp > 112 ? vermD : branco, Numero(p, float2(-66.5, -36), 5.4, d.temp, 1, 0, 0, 0) * el);
    Pinta(c, cinza, Texto(p, float2(-55, -36), 3, uint4(0x00000043u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * el);
    // trip e relógio
    Pinta(c, cinza, Texto(p, float2(-44, -36), 3, uint4(0x50495254u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * el);
    Pinta(c, branco, NumeroDec(p, float2(-8, -36), 5.4, d.trip, 1, 0, 1, 0) * el);
    Pinta(c, branco, Relogio(p, float2(-27, -44.5), 5.6, d.hora, d.minuto, 0, .5, 0, 1) * el);

    // ---------- espias no alto
    float y = 40;
    Pinta(c, verde, Cob(dSeta(p, float2(-60, y), 6.6, -1)) * Lamp(d.piscaE, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(-47, y), 6.2)) * Lamp(d.alto, d));
    Pinta(c, verde, Texto(p, float2(-35, y - 2.4), 6.6, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .02) * Lamp(d.neutro, d));
    Pinta(c, ambar, EspiaABS(p, float2(26, y), 7, .02) * Lamp(d.abs, d));
    Pinta(c, ambar, Cob(dMotorCheck(p, float2(40, y), 6.6)) * Lamp(0, d));
    Pinta(c, verde, Cob(dSeta(p, float2(56, y), 6.6, 1)) * Lamp(d.piscaD, d));
    if (d.grau > 3) Pinta(c, ambar, Texto(p, float2(-34, 4), 5, uint4(0x00435744u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 0, 0, .02) * Pisca(d.tempo, 3) * el);
    return c;
}
#endif

// ---------------------------------------------------------------- s1000rr.hlsl
// BMW S 1000 RR — TFT 6,5" reinterpretado em OLED, octógono inteiro da carcaça (196,5 × 115,5 mm).
// Identidade: barra de giro curva no alto (Pure Ride), faixa vermelha que sobe com a temperatura do motor (o manual
// da BMW: começa mais baixa com o motor frio), velocidade grande, marcha em caixa à direita, modo RAIN/ROAD/
// DYNAMIC/RACE, DTC e inclinação atual/máxima (tela Core 1), linha de status embaixo. Azul BMW como acento.
#if defined(KXO_S1000RR)
float3 TelaS1000rr(float2 p, KxDados d)
{
    float3 c = 0;
    const float3 branco = Cor(0xF2F6FA), cinza = Cor(0x7C8A99), escuro = Cor(0x161C24), azul = Cor(0x2A8CFF), azulEsc = Cor(0x0B2A52);
    const float3 verde = Cor(0x32E06E), ambar = Cor(0xFFB21E), verm = Cor(0xFF2B22);

    // ---------- abertura: nome da moto
    float ab = Abertura(d);
    if (ab > 0)
    {
        Soma(c, branco * ab, Texto(p, float2(0, 2), 15, uint4(0x30312053u, 0x52203030u, 0x00000052u, 0x00000000u), 9u, 0, .5, .02));
        Soma(c, azul * ab, Cob(dCaixa(p, float2(0, -8), float2(40 * smoothstep(0, .5, d.tLiga), .5), .5)));
    }
    float e = Entra(d, .75);
    if (e <= 0) return c;

    // ---------- barra de giro (arco largo no alto)
    const float2 cg = float2(0, -150); const float rg = 200, larg = 9;
    const float a0 = 115.4, a1 = 64.6, escala = 15000;
    float rpm = GiroMostrado(d, escala);
    float vermIni = lerp(10000, max(FaixaVermelha(d), 11000), saturate((d.temp - 40) / 40));   // frio: vermelho mais cedo
    float t; float dg = dArco(p, cg, rg, larg, a0, a1, t);
    if (dg < 3 && t > -.02 && t < 1.02)
    {
        float k = t * escala;
        float aceso = step(k, rpm);
        float zonaV = step(vermIni, k);
        float3 corOn = lerp(lerp(azul, branco, saturate(t * 3)), verm, zonaV);
        if (d.corteAtivo > .5) corOn = lerp(corOn, verm, Pisca(d.tempo, 10));
        float3 corOff = lerp(escuro, Cor(0x3A0E0E), zonaV);
        // segmentos finos (100 rpm cada 4 mm) — leitura rápida sem parecer "barra de LED"
        float seg = dSegmentos(saturate(t), 75, .14, rg * radians(a0 - a1));
        float a = Cob(max(dg, seg));
        Pinta(c, lerp(corOff, corOn, aceso), a * e);
        // borda luminosa na ponta (onde o giro está)
        float tPonta = rpm / escala;
        Soma(c, branco * .5 * e, Cob(max(dg, abs(t - tPonta) * rg * radians(a0 - a1) - .5)) * step(.01, tPonta));
    }
    // marcas e números da escala (abaixo da barra)
    {
        float2 q = p - cg; float ang = degrees(atan2(q.y, q.x));
        float tt = (a0 - ang) / (a0 - a1);
        if (tt > -.02 && tt < 1.02 && length(q) > rg - 19 && length(q) < rg - larg * .5)
        {
            float k = tt * 15; float i = round(k);
            float2 pm = NoArco(cg, rg - larg * .5 - 2.4, lerp(a0, a1, i / 15));
            float dm = dSeg(p, pm, NoArco(cg, rg - larg * .5 - .4, lerp(a0, a1, i / 15)), .6);
            float3 cm = i * 1000 >= vermIni ? verm : cinza;
            Pinta(c, cm, Cob(dm) * e);
            float meio = round(k - .5) + .5;   // meias marcas
            float dm2 = dSeg(p, NoArco(cg, rg - larg * .5 - 1.4, lerp(a0, a1, meio / 15)), NoArco(cg, rg - larg * .5 - .4, lerp(a0, a1, meio / 15)), .4);
            Pinta(c, escuro * 2, Cob(dm2) * e);
        }
        if (length(q) > rg - 24 && length(q) < rg - 7)
        {
            float kN; float aN = NumerosEscala(p, cg, rg - 14.5, a0, a1, 0, 15, 1, 5.2, 1, kN);
            Pinta(c, kN * 1000 >= vermIni ? verm : branco * .85, aN * e);
        }
    }
    // shift light: a barra inteira acende em branco/âmbar piscando
    if (d.shift > 0) Soma(c, ambar * .55 * d.shift * e, Cob(dg - .8));

    // ---------- espias do alto (setas nos cantos, como no painel da BMW)
    Pinta(c, verde, Cob(dSeta(p, float2(-66, 49.5), 8, -1)) * Lamp(d.piscaE, d));
    Pinta(c, verde, Cob(dSeta(p, float2(66, 49.5), 8, 1)) * Lamp(d.piscaD, d));

    // ---------- velocidade
    float ev = Entra(d, .95);
    Pinta(c, branco, Numero(p, float2(-6, -20), 46, d.vel, 1, 0, .5, .005) * ev);
    Pinta(c, cinza, Texto(p, float2(-6, -27.5), 6.2, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, 0) * ev);

    // ---------- marcha (caixa à direita)
    float em = Entra(d, 1.05);
    float2 cx = float2(72, -9);
    float dcx = dCaixa(p, cx, float2(17, 20.5), 3.2);
    Pinta(c, Cor(0x0A1420), Cob(dcx) * em);
    Pinta(c, d.neutro > .5 ? verde : azul, Cob(abs(dcx) - .45) * em);
    float3 corMarcha = d.neutro > .5 ? verde : branco;
    if (d.shift > 0) corMarcha = lerp(corMarcha, ambar, d.shift);
    Pinta(c, corMarcha, Marcha(p, cx + float2(0, -14.5), 40, d, 0, .5, .01) * em);

    // ---------- coluna da esquerda: modo, DTC, inclinação
    float el = Entra(d, 1.15);
    uint modo = (uint)round(d.modo);
    float3 corModo = modo == 0 ? Cor(0x4FA8FF) : modo == 1 ? branco : modo == 2 ? ambar : verm;
    float2 pm = float2(-92, 14);
    float aModo = modo == 0 ? Texto(p, pm, 10, uint4(0x4E494152u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01) : modo == 1 ? Texto(p, pm, 10, uint4(0x44414F52u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01)
                : modo == 2 ? Texto(p, pm, 10, uint4(0x414E5944u, 0x0043494Du, 0x00000000u, 0x00000000u), 7u, 0, 0, .01) : Texto(p, pm, 10, uint4(0x45434152u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 0, 0, .01);
    Pinta(c, corModo, aModo * el);
    Pinta(c, corModo, Cob(dCaixa(p, float2(-80, 10.6), float2(12, .45), .45)) * el);
    // DTC: nível ajustado e intervenção agora (barra)
    Pinta(c, cinza, Texto(p, float2(-92, 1), 4.6, uint4(0x00435444u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * el);
    float nivel = d.tcNivel;
    if (nivel < -.5) Pinta(c, branco, Texto(p, float2(-78.5, 1), 5.6, uint4(0x0000002Du, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, 0) * el);
    if (nivel > .5) Pinta(c, branco, Texto(p, float2(-78.5, 1), 5.6, uint4(0x0000002Bu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, 0) * el);
    Pinta(c, branco, Numero(p, float2(-71, 1), 5.6, abs(nivel), 1, 0, 1, 0) * el);
    float dBarra = dCaixa(p, float2(-79, -3.6), float2(13, 1.3), 1.3);
    Pinta(c, escuro, Cob(dBarra) * el);
    Pinta(c, ambar, Cob(max(dBarra, p.x - (-92 + 26 * saturate(d.tc)))) * el);
    // inclinação (atual e máximas esquerda/direita)
    Pinta(c, cinza, Texto(p, float2(-92, -13), 4.6, uint4(0x4E41454Cu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * el);
    Pinta(c, branco, Numero(p, float2(-60, -14), 9, AbsInt(d.incl), 1, 0, 1, 0) * el);
    Pinta(c, branco, Cob(dAnel(p, float2(-58.2, -8.4), .9, .45)) * el);
    Pinta(c, cinza, Texto(p, float2(-92, -22), 4.4, uint4(0x2058414Du, 0x0000004Cu, 0x00000000u, 0x00000000u), 5u, 1, 0, 0) * el);
    Pinta(c, branco, Numero(p, float2(-70, -22), 5.6, d.inclMaxE, 1, 0, 1, 0) * el);
    Pinta(c, cinza, Texto(p, float2(-92, -29), 4.4, uint4(0x2058414Du, 0x00000052u, 0x00000000u, 0x00000000u), 5u, 1, 0, 0) * el);
    Pinta(c, branco, Numero(p, float2(-70, -29), 5.6, d.inclMaxD, 1, 0, 1, 0) * el);
    // grau (wheelie) — aparece quando a frente sai do chão
    if (d.grau > 3)
    {
        Pinta(c, ambar, Texto(p, float2(-2, 15), 5, uint4(0x45454857u, 0x0045494Cu, 0x00000000u, 0x00000000u), 7u, 0, 1, .02) * el);
        Pinta(c, ambar, Numero(p, float2(1, 15), 5, AbsInt(d.grau), 1, 0, 0, 0) * el);
        Pinta(c, ambar, Cob(dAnel(p, float2(10.8, 18.6), .7, .35)) * el);
    }

    // ---------- linha de status (embaixo)
    float es = Entra(d, 1.3);
    Pinta(c, azulEsc, Linha(p, float2(-60, -37.5), float2(60, -37.5), .45) * es);
    Pinta(c, branco, Relogio(p, float2(-60, -48), 7.2, d.hora, d.minuto, 0, 0, 0, 1) * es);
    Pinta(c, cinza, Texto(p, float2(-28, -48), 4.2, uint4(0x50495254u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * es);
    Pinta(c, branco, NumeroDec(p, float2(5, -48), 6.6, d.trip, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(6, -48), 4.2, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 0, 0) * es);
    // combustível
    float ac; float b = Barras(p, 23, 40, -50.5, 5.5, 6, d.comb, 0, ac);
    float3 corComb = d.comb < .15 ? ambar : branco;
    Pinta(c, lerp(escuro, corComb, ac), b * es);
    Pinta(c, d.comb < .15 ? ambar : cinza, Icone(p, float2(18.5, -47.8), 5.6, IC_COMBUSTIVEL, 0) * es);
    // ODO pequeno embaixo da trip
    Pinta(c, cinza, Texto(p, float2(-28, -55), 3.6, uint4(0x004F444Fu, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * es);
    Pinta(c, cinza, Numero(p, float2(5, -55), 4.4, d.odo, 1, 1, 1, 0) * es);

    // ---------- espias no alto, entre a barra de giro e os cantos: farol alto (esq.) e ABS (dir.)
    Pinta(c, azul, Cob(dFarolAlto(p, float2(-51, 51.5), 6.4)) * Lamp(d.alto, d));
    Pinta(c, ambar, EspiaABS(p, float2(51, 51.5), 7.2, .02) * Lamp(d.abs, d));
    // DTC atuando: o rótulo do DTC acende em âmbar e pisca
    float tcLamp = max(Lamp(0, d), saturate(d.tc * 3) * Pisca(d.tempo, 4));
    Pinta(c, ambar, Texto(p, float2(-92, 1), 4.6, uint4(0x00435444u, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, .03) * tcLamp);
    // temperatura: azul frio, branca normal, vermelha quente (código de cores do manual)
    float3 corT = d.temp < 50 ? azul : d.temp > 112 ? verm : branco;
    Pinta(c, corT, Icone(p, float2(46, -47.8), 5.4, IC_TEMPERATURA, 0) * es);
    Pinta(c, corT, Numero(p, float2(60, -50.5), 5.8, d.temp, 1, 0, 1, 0) * es);
    Pinta(c, cinza, Texto(p, float2(61, -50.5), 3.6, uint4(0x00000043u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * es);
    return c;
}
#endif

// ---------------------------------------------------------------- twister.hlsl
// Honda CB 300F Twister — LCD "blackout" largo vira OLED na face inteira (111,8 × 66 mm): a faixa de espias do
// alto (setas nos cantos, ABS âmbar à esquerda, farol alto, N verde no centro) passa a ser parte da tela.
// Identidade: arco de segmentos 0–12 da esquerda por cima, marcha "GEAR" dentro do arco, combustível em barras
// embaixo dele, velocidade grande, TOTAL/TRIP, consumo médio km/L e tensão da bateria. Tons creme sobre preto.
#if defined(KXO_TWISTER)
float3 TelaTwister(float2 p, KxDados d)
{
    float3 c = 0;
    float3 creme = Cor(0xFFEBCF), cinza = Cor(0x8A7E70), escuro = Cor(0x1C1814), verm = Cor(0xE4002B);
    float3 verde = Cor(0x34D86C), ambar = Cor(0xFFAA1A), azul = Cor(0x3C8DFF);
    float ab = Abertura(d);
    if (ab > 0) Soma(c, creme * ab, Texto(p, float2(0, -6), 11, uint4(0x53495754u, 0x00524554u, 0x00000000u, 0x00000000u), 7u, 0, .5, .02));
    float e = Entra(d, .8);

    // ---------- espias (faixa do alto)
    float y = 26.4;
    Pinta(c, verde, Cob(dSeta(p, float2(-47, y), 6, -1)) * Lamp(d.piscaE, d));
    Pinta(c, ambar, EspiaABS(p, float2(-34, y), 6.4, .02) * Lamp(d.abs, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(-21, y), 5.6)) * Lamp(d.alto, d));
    Pinta(c, ambar, Icone(p, float2(-9, y), 5.6, IC_COMBUSTIVEL, .02) * Lamp(d.comb < .12 ? Pisca(d.tempo, 1) : 0, d));
    Pinta(c, verde, Texto(p, float2(4, y - 2.3), 6.4, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .02) * Lamp(d.neutro, d));
    Pinta(c, ambar, Cob(dMotorCheck(p, float2(19, y), 5.8)) * Lamp(0, d));
    Pinta(c, verm, Icone(p, float2(32, y), 5.6, IC_BATERIA, .02) * Lamp(d.bateria < 11.8 && d.bateria > 1 ? 1 : 0, d));
    Pinta(c, verde, Cob(dSeta(p, float2(47, y), 6, 1)) * Lamp(d.piscaD, d));
    if (e <= 0) return c;
    Pinta(c, escuro * 1.6, Linha(p, float2(-52, 21.2), float2(52, 21.2), .35) * e);

    // ---------- arco do giro: da esquerda, por cima, até a direita
    float2 o = float2(-29, -8);
    float escala = 12000, vIni = 10000;
    float rpm = GiroMostrado(d, escala);
    float t; float da = dArco(p, o, 21, 4.4, 205, -25, t);
    if (da < 2 && t >= 0 && t <= 1)
    {
        float k = t * escala;
        float seg = dSegmentos(t, 36, .28, 21 * radians(230));
        float3 on = k >= vIni ? verm : creme, off = k >= vIni ? Cor(0x2C0A0C) : escuro;
        Pinta(c, lerp(off, on, step(k, rpm)), Cob(max(da, seg)) * e);
    }
    {
        float kN; float aN = NumerosEscala(p, o, 14.2, 205, -25, 0, 12, 2, 3.6, 1, kN);
        Pinta(c, kN >= 10 ? verm : cinza, aN * e);
    }
    float3 corM = d.neutro > .5 ? verde : creme;
    Pinta(c, corM, Marcha(p, o + float2(0, -6.5), 15, d, 0, .5, .01) * Entra(d, 1.05));
    Pinta(c, cinza, Texto(p, o + float2(0, -11.6), 2.9, uint4(0x52414547u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, .5, 0) * e);
    // combustível embaixo do arco
    float ac; float b = Barras(p, -45, -13, -28.5, 3.2, 7, d.comb, 0, ac);
    Pinta(c, lerp(escuro, d.comb < .15 ? ambar : creme, ac), b * e);
    Pinta(c, cinza, Icone(p, float2(-49.5, -27), 4.4, IC_COMBUSTIVEL, 0) * e);
    Pinta(c, cinza, Texto(p, float2(-11.5, -28.6), 3, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * e);

    // ---------- velocidade
    float ev = Entra(d, 1);
    Pinta(c, creme, Numero(p, float2(39, -6.5), 26, d.vel, 1, 0, 1, .005) * ev);
    Pinta(c, cinza, Texto(p, float2(40.5, -6.5), 4.6, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * ev);
    // relógio
    Pinta(c, creme, Relogio(p, float2(51, 14), 5.6, d.hora, d.minuto, 0, 1, 0, 1) * e);
    // TOTAL / TRIP / consumo / tensão
    float er = Entra(d, 1.2);
    Pinta(c, cinza, Texto(p, float2(-3, -17.5), 2.9, uint4(0x41544F54u, 0x0000004Cu, 0x00000000u, 0x00000000u), 5u, 1, 0, 0) * er);
    Pinta(c, creme, Numero(p, float2(30, -18), 5.6, d.odo, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(-3, -27), 2.9, uint4(0x50495254u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * er);
    Pinta(c, creme, NumeroDec(p, float2(30, -27.5), 5.6, d.trip, 1, 0, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(31.5, -17.5), 2.9, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 0, 0) * er);
    if (d.kmL < 0) Pinta(c, creme, Texto(p, float2(51, -18), 4.4, uint4(0x2D2E2D2Du, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 1, 0) * er);
    else Pinta(c, creme, NumeroDec(p, float2(51, -18), 4.4, d.kmL, 1, 1, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(51, -22.4), 2.4, uint4(0x20475641u, 0x4C2F6D6Bu, 0x00000000u, 0x00000000u), 8u, 1, 1, 0) * er);
    Pinta(c, creme, NumeroDec(p, float2(49, -28), 4.4, d.bateria, 1, 1, 1, 0) * er);
    Pinta(c, cinza, Texto(p, float2(49.5, -28), 2.8, uint4(0x00000056u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * er);
    return c;
}
#endif

// ---------------------------------------------------------------- xj6.hlsl
// Yamaha XJ6F (Diversion F) — o conjunto analógico + LCD original vira duas telas OLED que ocupam as duas janelas
// inteiras da carcaça. Identidade: conta-giros redondo com ponteiro laranja e faixa vermelha em 11.666 rpm
// (varredura do ponteiro ao ligar, como no manual), LCD da esquerda com velocidade, combustível em segmentos,
// temperatura numérica ("Lo" abaixo de 40 °C, pisca acima de 116 °C), relógio e TRIP. Acento azul Yamaha.

#if defined(KXO_XJ6_TACO)
// janela redonda (85 × 75 mm, corte reto embaixo)
float3 TelaXj6Taco(float2 p, KxDados d)
{
    float3 c = 0;
    float3 branco = Cor(0xF3F5F8), cinza = Cor(0x6E7884), escuro = Cor(0x15191E), laranja = Cor(0xFF5A14), verm = Cor(0xFF2A22);
    float3 azul = Cor(0x2F7DFF), verde = Cor(0x30E06A), ambar = Cor(0xFFAE1C);
    float e = Entra(d, .1);
    if (e <= 0) return c;
    float2 o = float2(0, -1);
    const float a0 = 222, a1 = -42, kMax = 13;          // 0 → 13 mil rpm, sentido horário
    float rpmF = 11666;
    float2 q = p - o; float r = length(q);
    float ang = degrees(atan2(q.y, q.x));
    float tt = fmod((a0 - ang) + 720, 360) / (a0 - a1);
    // fundo: leve vinheta circular (OLED quase preto, dá profundidade ao mostrador)
    Pinta(c, Cor(0x07090C), (1 - smoothstep(10, 36, r)) * e);
    // faixa vermelha
    float t; float dv = dArco(p, o, 33.2, 2.2, lerp(a0, a1, rpmF / 13000), a1, t);
    Pinta(c, Cor(0xB0140F), Cob(dv) * e);
    // marcas: 250 rpm finas, 1000 rpm grossas
    if (tt >= -.01 && tt <= 1.01 && r > 27 && r < 35.5)
    {
        float k = tt * kMax;
        float i4 = round(k * 4);
        float angM = lerp(a0, a1, i4 / (kMax * 4));
        bool maior = fmod(i4, 4) == 0;
        float r0 = maior ? 28.6 : 31.4;
        float dm = dSeg(p, NoArco(o, r0, angM), NoArco(o, 34.6, angM), maior ? 1.1 : .55);
        Pinta(c, i4 / 4 >= rpmF / 1000 ? verm : branco, Cob(dm) * e);
    }
    // números
    if (r > 13 && r < 29)
    {
        float kN; float aN = NumerosEscala(p, o, 22.2, a0, a1, 0, kMax, 1, 6.6, 0, kN);
        Pinta(c, kN * 1000 >= rpmF ? verm : branco, aN * e);
    }
    Pinta(c, cinza, Texto(p, o + float2(0, 9.5), 3.2, uint4(0x30303178u, 0x2F722030u, 0x006E696Du, 0x00000000u), 11u, 1, .5, 0) * e);
    // marcha (modernização: o original não tinha indicador)
    float3 corM = d.neutro > .5 ? verde : branco;
    Pinta(c, corM, Marcha(p, o + float2(0, -19.5), 11, d, 0, .5, .01) * Entra(d, 1.9));
    // ponteiro laranja com núcleo branco, varre na partida
    float rpm = GiroMostrado(d, 13000);
    float angP = lerp(a0, a1, saturate(rpm / 13000));
    float2 ponta = NoArco(o, 33, angP), cauda = NoArco(o, -6, angP);
    float dp = dSeg(p, cauda, ponta, 1.6 - .9 * saturate(dot(q, ponta - o) / 1089));
    Soma(c, laranja * .1, CobS(dp - .9, 1.6) * e);          // brilho suave em volta (sem exagero)
    Pinta(c, laranja, Cob(dp) * e);
    Pinta(c, Cor(0xFFD2B0), Cob(dSeg(p, NoArco(o, 6, angP), ponta, .35)) * e);
    // cubo
    Pinta(c, escuro, Cob(dCirculo(p, o, 4.2)) * e);
    Pinta(c, Cor(0x3A424C), Cob(dAnel(p, o, 4.2, .5)) * e);
    // espias no corte de baixo
    float yE = -31.5;
    Pinta(c, verde, Cob(dSeta(p, float2(-11, yE), 5.4, -1)) * Lamp(d.piscaE, d));
    Pinta(c, verde, Texto(p, float2(-2.6, yE - 2), 5.6, uint4(0x0000004Eu, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 0, .5, .02) * Lamp(d.neutro, d));
    Pinta(c, azul, Cob(dFarolAlto(p, float2(5.5, yE), 5.4)) * Lamp(d.alto, d));
    Pinta(c, ambar, EspiaABS(p, float2(14.5, yE), 6, .02) * Lamp(d.abs, d));
    Pinta(c, verde, Cob(dSeta(p, float2(24, yE + 1.5), 5.4, 1)) * Lamp(d.piscaD, d));
    return c;
}
#endif

#if defined(KXO_XJ6_LCD)
// janela trapezoidal da esquerda (110 × 48,5 mm, borda de cima inclinada)
float3 TelaXj6Lcd(float2 p, KxDados d)
{
    float3 c = 0;
    float3 branco = Cor(0xF3F5F8), cinza = Cor(0x6E7884), escuro = Cor(0x161B22), azul = Cor(0x2F7DFF), ambar = Cor(0xFFAE1C), verm = Cor(0xFF2A22);
    float ab = Abertura(d);
    if (ab > 0) Soma(c, branco * ab, Texto(p, float2(0, -4), 10, uint4(0x20364A58u, 0x45564944u, 0x4F495352u, 0x0046204Eu), 15u, 0, .5, .02));
    float e = Entra(d, .9);
    if (e <= 0) return c;
    // velocidade
    Pinta(c, branco, Numero(p, float2(34, -12), 23, d.vel, 1, 0, 1, .005) * e);
    Pinta(c, cinza, Texto(p, float2(35.5, -12), 4.6, uint4(0x682F6D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * e);
    // combustível: 6 segmentos crescentes; o da esquerda pisca na reserva (3,2 L no original)
    float ac; float b = Barras(p, -40, -13, 5.5, 6.5, 6, d.comb, 1, ac);
    bool reserva = d.comb < .18;
    float3 corC = reserva ? ambar : azul;
    float pis = reserva ? Pisca(d.tempo, 1.6) : 1;
    Pinta(c, lerp(escuro, corC, ac * pis), b * e);
    Pinta(c, reserva ? ambar : cinza, Icone(p, float2(-45.5, 8.5), 5.4, IC_COMBUSTIVEL, 0) * e);
    Pinta(c, cinza, Texto(p, float2(-40, 1), 3.2, uint4(0x00000045u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);
    Pinta(c, cinza, Texto(p, float2(-13, 1), 3.2, uint4(0x00000046u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, .5, 0) * e);
    // temperatura do líquido de arrefecimento
    float quente = d.temp > 116 ? Pisca(d.tempo, 2) : 1;
    float3 corT = d.temp > 116 ? verm : branco;
    Pinta(c, cinza, Icone(p, float2(-45.5, -6), 5.2, IC_TEMPERATURA, 0) * e);
    if (d.temp < 40) Pinta(c, branco, Texto(p, float2(-41.5, -8.2), 7, uint4(0x00006F4Cu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 0, 0, 0) * e);
    else Pinta(c, corT, Numero(p, float2(-41.5, -8.2), 7, d.temp, 1, 0, 0, 0) * e * quente);
    Pinta(c, cinza, Texto(p, float2(-27.5, -8.2), 3.6, uint4(0x00000043u, 0x00000000u, 0x00000000u, 0x00000000u), 1u, 1, 0, 0) * e);
    Pinta(c, cinza, Cob(dAnel(p, float2(-28.6, -4.6), .55, .3)) * e);
    // relógio e trip (linha de baixo)
    Pinta(c, branco, Relogio(p, float2(-44, -19.5), 6.4, d.hora, d.minuto, 0, 0, 0, Pisca(d.tempo, 1) * .6 + .4) * e);
    Pinta(c, cinza, Texto(p, float2(-17.5, -19.5), 3.4, uint4(0x50495254u, 0x00000000u, 0x00000000u, 0x00000000u), 4u, 1, 0, 0) * e);
    Pinta(c, branco, NumeroDec(p, float2(14, -19.5), 6.4, d.trip, 1, 0, 1, 0) * e);
    Pinta(c, cinza, Texto(p, float2(15.5, -19.5), 3.4, uint4(0x00006D6Bu, 0x00000000u, 0x00000000u, 0x00000000u), 2u, 1, 0, 0) * e);
    Pinta(c, cinza, Texto(p, float2(25, -19.5), 3.2, uint4(0x004F444Fu, 0x00000000u, 0x00000000u, 0x00000000u), 3u, 1, 0, 0) * e);
    Pinta(c, cinza, Numero(p, float2(45, -19.5), 4.4, d.odo, 1, 1, 1, 0) * e);
    return c;
}
#endif

// ---------------------------------------------------------------- zz_despacho.hlsl
// Escolhe o layout pela palavra-chave do material (uma variante por tela)
float3 KxTela(float2 p, KxDados d)
{
#if defined(KXO_XJ6_LCD)
    return TelaXj6Lcd(p, d);
#elif defined(KXO_XJ6_TACO)
    return TelaXj6Taco(p, d);
#elif defined(KXO_CB500X)
    return TelaCb500x(p, d);
#elif defined(KXO_TWISTER)
    return TelaTwister(p, d);
#elif defined(KXO_S1000RR)
    return TelaS1000rr(p, d);
#elif defined(KXO_BRUTALE)
    return TelaBrutale(p, d);
#elif defined(KXO_AFRICA_TFT)
    return TelaAfricaTft(p, d);
#elif defined(KXO_AFRICA_LCD)
    return TelaAfricaLcd(p, d);
#elif defined(KXO_DUCATI)
    return TelaDucati(p, d);
#elif defined(KXO_CG160)
    return TelaCg160(p, d);
#else
    return 0;
#endif
}

#endif
