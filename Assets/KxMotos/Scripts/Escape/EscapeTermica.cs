using System;

namespace KxMotos
{
    /// <summary>
    /// Regiões térmicas do escapamento. A parte externa segue o fluxo (0 a 7), sem saltos, para o gradiente ser contínuo;
    /// depois vêm o miolo (câmara e interior da ponteira) e a proteção térmica.
    /// </summary>
    public enum RegiaoEscape { SaidaMotor, CurvaInicial, Coletor, Juncao, Catalisador, Intermediario, Carcaca, Ponteira, Camara, InteriorPonteira, Protecao }

    /// <summary>Propriedades físicas usadas no balanço de calor (valores de tabela, arredondados).</summary>
    public sealed class MetalEscape
    {
        public readonly string nome; public readonly float densidade, calorEspecifico, condutividade, emissividade;
        /// <summary>0 = não muda de cor · 1 = tabela do inox · 2 = tabela do titânio.</summary>
        public readonly int coloracao;
        MetalEscape(string n, float rho, float cp, float k, float eps, int cor) { nome = n; densidade = rho; calorEspecifico = cp; condutividade = k; emissividade = eps; coloracao = cor; }
        public static readonly MetalEscape
            Inox = new MetalEscape("Aço inoxidável", 7900f, 540f, 21f, .60f, 1),
            Titanio = new MetalEscape("Titânio", 4480f, 560f, 18f, .45f, 2),
            Aluminio = new MetalEscape("Alumínio", 2700f, 920f, 190f, .30f, 0),
            Carbono = new MetalEscape("Fibra de carbono", 1600f, 950f, 4f, .85f, 0),
            AcoPintado = new MetalEscape("Aço com pintura térmica", 7850f, 500f, 45f, .88f, 0),
            AcoCromado = new MetalEscape("Aço cromado", 7850f, 500f, 45f, .25f, 0);
    }

    /// <summary>Medidas do conjunto usadas na simulação. Uma por moto e por escapamento instalado (EscapeFichas).</summary>
    public struct ConjuntoTermico
    {
        public float cilindrada;            // litros
        public int cilindros;
        public float primarioDiametro, primarioComprimento, primarioParede;         // m (interno, comprimento de um, parede)
        public float tuboDiametro, tuboComprimento, tuboParede;                     // m
        public float silencioso, silenciosoDiametro, silenciosoParede;              // m
        public float ponteira, ponteiraDiametro, ponteiraParede; public int saidas; // m
        public MetalEscape metalColetor, metalSilencioso, metalPonteira;
        public float catalisador;           // 0 = sem · 1 = catalisador cheio (massa, perda e reação)
        public float isolamento;            // 0 = cano direto · 1 = silencioso com lã (quanto o miolo fica isolado da carcaça)
        public float exposicao;             // 0..1: quanto o vento da moto alcança os coletores
        public float protecao;              // m² de proteção térmica (0 = não tem)
    }

    /// <summary>O que o motor e o ambiente fazem agora.</summary>
    public struct EntradaTermica
    {
        public bool ligado; public float rpm, corte, acelerador;      // acelerador 0..1
        public float corteIgnicao;                                    // fração dos ciclos com mistura que não queima no cilindro
        public float atraso;                                          // 0..1: mapa com ignição atrasada (mais calor no escape)
        public float velocidade, vento;                               // m/s: ar da moto e vento do ambiente
        public float ambiente, motor;                                 // °C
        public float chuva;                                           // 0..1
    }

    /// <summary>
    /// Balanço de energia por região (nós concentrados): gás → parede por convecção interna (Dittus-Boelter com ganho de
    /// pulsação), parede → ar por convecção e radiação (Stefan-Boltzmann), condução entre vizinhos, reação no catalisador e
    /// queima da mistura que passou sem queimar. Nada aqui é animação: a incandescência sai destas temperaturas.
    /// Sem dependência da Unity: a bancada e os testes usam a mesma classe.
    /// </summary>
    public sealed class EscapeTermica
    {
        public const int N = 11;
        const float Sigma = 5.67e-8f, CpGas = 1150f, MuGas = 3.9e-5f, KGas = .062f, Passo = .05f;
        public readonly float[] T = new float[N];
        /// <summary>Maior temperatura que formou óxido em cada região (°C); cresce devagar e não volta ao esfriar.</summary>
        public readonly float[] Oxido = new float[N];
        readonly float[] C = new float[N], areaFora = new float[N], areaDentro = new float[N], diam = new float[N], eps = new float[N];
        readonly int[] paralelos = new int[N];
        readonly float[] cond = new float[N - 1];
        readonly float[] fluxo = new float[N];
        ConjuntoTermico g; float resto, gCamaraCarcaca, gPonteira, gProtecao;
        public float GasSaida { get; private set; }      // °C na boca
        public float GasMotor { get; private set; }      // °C na válvula
        public float Vazao { get; private set; }         // kg/s
        public float TaxaMaxima { get; private set; }    // °C/s, para a bancada
        public ConjuntoTermico Conjunto => g;
        public float this[RegiaoEscape r] => T[(int)r];

        public static float[] Iniciais(float ambiente) { var t = new float[N]; for (int i = 0; i < N; i++) t[i] = ambiente; return t; }
        public void Zerar(float ambiente) { for (int i = 0; i < N; i++) T[i] = ambiente; resto = 0f; GasSaida = GasMotor = ambiente; }

        /// <summary>Troca o conjunto sem reiniciar: o que ficou na moto (coletores) mantém o calor; as peças novas entram frias.</summary>
        public void Configurar(ConjuntoTermico c, bool soPonteiraNova = false, float ambiente = 25f)
        {
            g = c;
            void No(RegiaoEscape r, float d, float comp, int n, float parede, MetalEscape m)
            {
                int i = (int)r; diam[i] = d; paralelos[i] = Math.Max(1, n);
                areaDentro[i] = (float)Math.PI * d * comp * paralelos[i]; areaFora[i] = (float)Math.PI * (d + 2f * parede) * comp * paralelos[i];
                C[i] = Math.Max(20f, areaFora[i] * parede * m.densidade * m.calorEspecifico); eps[i] = m.emissividade;
            }
            float p = c.primarioComprimento;
            No(RegiaoEscape.SaidaMotor, c.primarioDiametro, .05f, c.cilindros, c.primarioParede * 2.6f, c.metalColetor);   // flange grossa
            No(RegiaoEscape.CurvaInicial, c.primarioDiametro, p * .35f, c.cilindros, c.primarioParede, c.metalColetor);
            No(RegiaoEscape.Coletor, c.primarioDiametro, p * .65f, c.cilindros, c.primarioParede, c.metalColetor);
            No(RegiaoEscape.Juncao, c.tuboDiametro, .10f + .04f * c.cilindros, 1, c.tuboParede * 1.25f, c.metalColetor);
            No(RegiaoEscape.Catalisador, c.tuboDiametro * (1f + .75f * c.catalisador), .10f, 1, c.tuboParede, c.metalColetor);
            C[(int)RegiaoEscape.Catalisador] += 520f * c.catalisador;                                                        // colmeia
            No(RegiaoEscape.Intermediario, c.tuboDiametro, Math.Max(.05f, c.tuboComprimento), 1, c.tuboParede, c.metalColetor);
            No(RegiaoEscape.Carcaca, c.silenciosoDiametro, c.silencioso, 1, c.silenciosoParede, c.metalSilencioso);
            No(RegiaoEscape.Camara, c.ponteiraDiametro * 1.25f, c.silencioso, 1, .0010f, MetalEscape.Inox);                 // tubo perfurado
            No(RegiaoEscape.Ponteira, c.ponteiraDiametro, c.ponteira, c.saidas, c.ponteiraParede, c.metalPonteira);
            No(RegiaoEscape.InteriorPonteira, c.ponteiraDiametro * .94f, c.ponteira, c.saidas, .0008f, MetalEscape.Inox);
            int pr = (int)RegiaoEscape.Protecao; areaFora[pr] = Math.Max(.005f, c.protecao); C[pr] = areaFora[pr] * .0010f * 7850f * 500f; eps[pr] = .8f; diam[pr] = .05f; paralelos[pr] = 1;
            // condução pelo metal entre vizinhos (parede fina: pequena, mas evita degrau)
            for (int i = 0; i < 7; i++)
            {
                float sec = (float)Math.PI * diam[i] * c.primarioParede * paralelos[i]; float l = Math.Max(.03f, .5f * (areaFora[i] / ((float)Math.PI * diam[i] * paralelos[i]) + areaFora[i + 1] / ((float)Math.PI * diam[i + 1] * paralelos[i + 1])));
                cond[i] = c.metalColetor.condutividade * sec / l;
            }
            // miolo → carcaça: lã de vidro e ar; cano direto é a mesma parede
            gCamaraCarcaca = areaFora[(int)RegiaoEscape.Camara] * Lerp(260f, 5.5f, c.isolamento);
            gPonteira = areaFora[(int)RegiaoEscape.Ponteira] * 120f;
            gProtecao = areaFora[pr] * 5f;                                                                                   // folga de ar + radiação (linearizada)
            if (soPonteiraNova) foreach (var r in new[] { RegiaoEscape.Carcaca, RegiaoEscape.Ponteira, RegiaoEscape.Camara, RegiaoEscape.InteriorPonteira }) { T[(int)r] = ambiente; Oxido[(int)r] = 0f; }
        }

        static float Lerp(float a, float b, float k) => a + (b - a) * (k < 0f ? 0f : k > 1f ? 1f : k);
        static float C01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>Enchimento do cilindro (0..1) pela borboleta: em marcha lenta o motor respira ~28 % do cheio.</summary>
        public static float Enchimento(float acelerador) => .28f + .72f * (float)Math.Pow(C01(acelerador), .65);

        public void Simular(float dt, in EntradaTermica e)
        {
            if (!(dt > 0f)) return; resto = Math.Min(resto + dt, 2f);       // travada longa não vira explosão numérica
            while (resto >= Passo) { resto -= Passo; Um(Passo, e); }
        }

        /// <summary>Energia de uma combustão dentro do escape (J): esquenta o miolo e a ponta, só onde aconteceu.</summary>
        public void Combustao(float joules)
        {
            if (!(joules > 0f)) return; joules = Math.Min(joules, 900f);
            T[(int)RegiaoEscape.InteriorPonteira] += .10f * joules / C[(int)RegiaoEscape.InteriorPonteira];
            T[(int)RegiaoEscape.Camara] += .16f * joules / C[(int)RegiaoEscape.Camara];
            T[(int)RegiaoEscape.Juncao] += .08f * joules / C[(int)RegiaoEscape.Juncao];
        }

        void Um(float dt, in EntradaTermica e)
        {
            float amb = e.ambiente, rn = C01(e.rpm / Math.Max(2000f, e.corte));
            float ench = Enchimento(e.acelerador);
            // vazão: 4 tempos respiram a cilindrada a cada duas voltas; ar a 1,17 kg/m³ + combustível
            float vaz = e.ligado ? g.cilindrada * .001f * e.rpm / 120f * 1.17f * (1.07f) * ench * .92f : 0f;
            // gás na saída da válvula (°C): sobe com giro e carga; com a mão fechada em giro alto é quase ar
            bool soAr = e.acelerador < .03f && rn > .22f;
            float tg = !e.ligado ? amb : soAr ? 260f + 90f * rn : 300f + 250f * rn + 330f * ench * (.5f + .5f * rn) + 85f * C01(e.atraso) * rn;
            tg = Math.Min(tg, 930f); GasMotor = tg; Vazao = vaz;
            Array.Clear(fluxo, 0, N);
            float crua = e.ligado ? C01(e.corteIgnicao) * vaz * .064f : 0f;   // kg/s de combustível que passou sem queimar
            float max = 0f;
            // ---------- gás percorre o conjunto, entregando calor
            for (int k = 0; k < 8; k++)
            {
                int i = k < 6 ? k : k == 6 ? (int)RegiaoEscape.Camara : (int)RegiaoEscape.InteriorPonteira;
                // parte da mistura crua queima dentro do coletor quente e, quando existe, no catalisador
                if (crua > 0f)
                {
                    float q = k == (int)RegiaoEscape.Catalisador ? .55f * g.catalisador * C01((T[i] - 220f) / 120f) : .012f * C01((T[i] - 260f) / 250f);
                    q = Math.Min(q, 1f); float w = crua * q * 43e6f; crua *= 1f - q;
                    if (k == (int)RegiaoEscape.Catalisador) { w = Math.Min(w, 9000f * g.cilindrada); fluxo[i] += w * .45f; tg += w * .55f / Math.Max(.0008f, vaz * CpGas); }
                    else tg += w / Math.Max(.0008f, vaz * CpGas);
                    tg = Math.Min(tg, 1050f);
                }
                if (vaz > 1e-6f)
                {
                    // catalisador aceso: oxida CO e HC normais da queima (~40 a 70 °C no gás)
                    if (k == (int)RegiaoEscape.Catalisador && g.catalisador > 0f) tg += 60f * g.catalisador * C01((T[i] - 250f) / 100f) * (soAr ? .2f : 1f);
                    float m1 = vaz / paralelos[i], re = 4f * m1 / ((float)Math.PI * diam[i] * MuGas);
                    float nu = re > 2300f ? .023f * (float)Math.Pow(re, .8) * .9f * 2.4f : 11f + re * .005f;      // 2,4: escoamento pulsado; em baixa os pulsos não deixam virar laminar
                    float h = nu * KGas / diam[i]; float ntu = h * areaDentro[i] / (vaz * CpGas);
                    if (k == (int)RegiaoEscape.Catalisador) ntu += 2.2f * g.catalisador;
                    float q = vaz * CpGas * (tg - T[i]) * (1f - (float)Math.Exp(-ntu));
                    fluxo[i] += q; tg -= q / (vaz * CpGas);
                }
                else tg = Lerp(tg, T[i], .5f);
            }
            GasSaida = tg;
            // ---------- condução
            for (int i = 0; i < 7; i++) { float q = cond[i] * (T[i] - T[i + 1]); fluxo[i] -= q; fluxo[i + 1] += q; }
            { int c = (int)RegiaoEscape.Camara, s = (int)RegiaoEscape.Carcaca; float q = gCamaraCarcaca * (T[c] - T[s]); fluxo[c] -= q; fluxo[s] += q; }
            { int c = (int)RegiaoEscape.InteriorPonteira, s = (int)RegiaoEscape.Ponteira; float q = gPonteira * (T[c] - T[s]); fluxo[c] -= q; fluxo[s] += q; }
            { int c = (int)RegiaoEscape.Intermediario, s = (int)RegiaoEscape.Protecao; float q = gProtecao * (T[c] - T[s]); fluxo[c] -= q; fluxo[s] += q; }
            // flange presa ao cabeçote refrigerado
            { int s = (int)RegiaoEscape.SaidaMotor; fluxo[s] -= 2.2f * g.cilindros * (T[s] - e.motor); }
            // ---------- perdas para o ar
            float v = Math.Abs(e.velocidade) + .6f * e.vento;
            for (int i = 0; i < N; i++)
            {
                if (i == (int)RegiaoEscape.Camara || i == (int)RegiaoEscape.InteriorPonteira) continue;                  // não veem o ar de fora
                float exp = i < 3 ? g.exposicao : i == (int)RegiaoEscape.Juncao || i == (int)RegiaoEscape.Catalisador ? g.exposicao * .7f : .75f;
                float vl = v * exp, d = Math.Max(.03f, diam[i]);
                float h = 7f + .020f * (float)Math.Pow(Math.Max(0f, vl) * d / 2.6e-5f, .72) * .032f / d * 3.2f;             // cilindro em escoamento cruzado
                float tk = T[i] + 273.15f, ta = amb + 273.15f;
                float rad = eps[i] * Sigma * (tk * tk * tk * tk - ta * ta * ta * ta);
                float q = areaFora[i] * (h * (T[i] - amb) + rad);
                // chuva: água que bate e evapora (limitada pelo calor latente)
                if (e.chuva > 0f && T[i] > amb) q += areaFora[i] * exp * e.chuva * Math.Min(9000f, 60f * (T[i] - amb)) * (T[i] > 100f ? 1f : .35f);
                fluxo[i] -= q;
            }
            for (int i = 0; i < N; i++)
            {
                float d = fluxo[i] * dt / C[i]; d = Math.Max(-60f, Math.Min(60f, d)); T[i] = Math.Max(amb - 1f, Math.Min(1150f, T[i] + d));
                max = Math.Max(max, Math.Abs(d / dt));
                // o óxido engrossa com tempo e temperatura: um pico rápido não pinta o metal
                if (T[i] > 250f && T[i] > Oxido[i]) Oxido[i] += (T[i] - Oxido[i]) * (1f - (float)Math.Exp(-dt * (float)Math.Exp((T[i] - 420f) / 85f) / 90f));
            }
            TaxaMaxima = max;
        }

        // ------------------------------------------------------------------ aparência
        /// <summary>Radiância visível de corpo negro (Planck em 610/545/465 nm), relativa ao vermelho a 1000 K.</summary>
        public static void CorpoNegro(float celsius, out float r, out float gr, out float b)
        {
            float t = celsius + 273.15f; if (t < 700f) { r = gr = b = 0f; return; }
            r = (float)Math.Exp(23587.0 * (1.0 / 1000.0 - 1.0 / t));
            gr = 1.757f * (float)Math.Exp(23587.0 / 1000.0 - 26400.0 / t);
            b = 3.885f * (float)Math.Exp(23587.0 / 1000.0 - 30942.0 / t);
        }
    }
}
