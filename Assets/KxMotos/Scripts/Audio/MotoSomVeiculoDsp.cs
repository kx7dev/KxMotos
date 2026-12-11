using System.Collections.Concurrent;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Voz procedural única com tudo que não é combustão: pneus (por roda e superfície),
    /// corrente/coroa, ventoinha, raspagem de queda e eventos curtos (câmbio, suspensão, impactos,
    /// partida, descanso, dilatação do metal). Uma AudioSource por moto em vez de dezenas.
    ///
    /// Os parâmetros contínuos vêm do MotoSomVeiculo (thread principal) em campos volatile; os eventos
    /// entram numa fila limitada e são sintetizados no callback de áudio, sem alocação.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class MotoSomVeiculoDsp : MonoBehaviour
    {
        // ---- contínuos (0..1 salvo indicação) ----
        [System.NonSerialized] public volatile float velocidade;      // m/s no chão
        [System.NonSerialized] public volatile float rodaFrente, rodaTras; // contato da roda (0 = no ar)
        [System.NonSerialized] public volatile int superficie;          // SomSuperficie
        [System.NonSerialized] public volatile float freioFrente, freioTras;
        [System.NonSerialized] public volatile float abs;               // ABS modulando agora
        [System.NonSerialized] public volatile float deslizeFrente;     // travando / perdendo aderência
        [System.NonSerialized] public volatile float correnteHz;        // engrenamento corrente/coroa
        [System.NonSerialized] public volatile float correnteCarga;     // torque passando pela corrente
        [System.NonSerialized] public volatile float cravos;            // pneu de cravo
        [System.NonSerialized] public volatile float ventoinha;         // ventoinha ligada
        [System.NonSerialized] public volatile float arrasto;           // moto deitada deslizando
        [System.NonSerialized] public volatile float ganhoPneus = 1f, ganhoMec = 1f, ganhoColisao = 1f, ganhoGeral = 1f;

        public enum Tipo : byte { Engate, PontoMorto, Suspensao, Aterrissagem, ImpactoMetal, ImpactoPlastico, ImpactoBorracha, ImpactoParede, Descanso, Partida, Chave, Estalido, Folga }
        readonly struct Evento { public readonly Tipo tipo; public readonly float forca, param; public Evento(Tipo t, float f, float p) { tipo = t; forca = f; param = p; } }
        readonly ConcurrentQueue<Evento> fila = new ConcurrentQueue<Evento>();
        int pendentes; const int MaxPendentes = 8;
        int eventosTocados;
        public int EventosTocados => System.Threading.Volatile.Read(ref eventosTocados);

        public void Disparar(Tipo t, float forca, float param = 0f)
        {
            if (!float.IsFinite(forca) || forca <= 0.002f) return;
            if (System.Threading.Interlocked.Increment(ref pendentes) > MaxPendentes) { System.Threading.Interlocked.Decrement(ref pendentes); return; }
            fila.Enqueue(new Evento(t, Mathf.Clamp01(forca), param));
        }

        // ---- vozes de eventos ----
        const int Vozes = 6;
        readonly Tipo[] vTipo = new Tipo[Vozes];
        readonly float[] vT = { -1, -1, -1, -1, -1, -1 }, vA = new float[Vozes], vP = new float[Vozes], vDur = new float[Vozes];
        readonly float[] vF1 = new float[Vozes], vF2 = new float[Vozes], vF3 = new float[Vozes], vFase = new float[Vozes];

        int sr; uint rng = 0x6C8E9CF5u;
        float pnLp1, pnLp2, pnHp;          // pneus
        float pnFase, pnGrao, pnGraoEnv, juntaFase;
        float coFase;
        float ve1, veFase;
        float arLp, arHp, arMod;
        float dcX, dcY;
        float smVel, smFr, smTr, smCorr, smVentoinha, smArr, smFrente, smTras, smDesl, smAbs;

        AudioClip clip;
        bool espacial;

        void Awake()
        {
            sr = Mathf.Max(8000, AudioSettings.outputSampleRate);
            var src = GetComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.priority = 90;
            clip = AudioClip.Create("kx_veiculo", sr, 1, sr, false);
            src.clip = clip;
            src.Play();
        }

        /// <summary>Moto de outro jogador: o Unity posiciona e atenua; o DSP multiplica o sinal constante.</summary>
        public void TornarEspacial(float min, float max)
        {
            var src = GetComponent<AudioSource>();
            int n = Mathf.Max(256, sr);
            var c = AudioClip.Create("kx_veiculo_3d", n, 1, sr, false);
            var um = new float[n]; for (int i = 0; i < n; i++) um[i] = 1f; c.SetData(um, 0);
            src.Stop(); if (clip != null) Destroy(clip); clip = c;
            src.clip = c; src.loop = true; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = min; src.maxDistance = max; src.dopplerLevel = 0f; src.spread = 40f; src.priority = 160;
            espacial = true; src.Play();
        }

        float Ruido() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 8388608f - 1f; }
        static float Coef(float hz, float inv) => 1f - Mathf.Exp(-2f * Mathf.PI * hz * inv);

        void OnAudioFilterRead(float[] data, int canais)
        {
            if (sr <= 0 || canais <= 0) return;
            float inv = 1f / sr; int quadros = data.Length / canais;

            // eventos novos → vozes (a mais antiga é reaproveitada)
            for (int k = 0; k < MaxPendentes && fila.TryDequeue(out Evento e); k++)
            {
                System.Threading.Interlocked.Decrement(ref pendentes);
                int v = 0; for (int i = 0; i < Vozes; i++) { if (vT[i] < 0f) { v = i; break; } if (vT[i] > vT[v]) v = i; }
                vTipo[v] = e.tipo; vA[v] = e.forca; vP[v] = e.param; vT[v] = 0f; vF1[v] = vF2[v] = vF3[v] = vFase[v] = 0f;
                vDur[v] = Duracao(e.tipo, e.forca);
                eventosTocados++;
            }

            int sup = superficie; var ps = SomSuperficie.Para(sup);
            float alvoVel = Finito(velocidade, 0f, 120f), alvoFr = Finito(rodaFrente, 0, 1), alvoTr = Finito(rodaTras, 0, 1);
            float alvoFreioF = Finito(freioFrente, 0, 1), alvoFreioT = Finito(freioTras, 0, 1);
            float alvoCorr = Finito(correnteCarga, 0, 1), hzCorr = Finito(correnteHz, 0, 4000), crv = Finito(cravos, 0, 1);
            float alvoVentoinha = Finito(ventoinha, 0, 1), alvoArr = Finito(arrasto, 0, 1), alvoDesl = Finito(deslizeFrente, 0, 1), alvoAbs = Finito(abs, 0, 1);
            float gP = Finito(ganhoPneus, 0, 1), gM = Finito(ganhoMec, 0, 1), gC = Finito(ganhoColisao, 0, 1), gG = Finito(ganhoGeral, 0, 1);
            float suave = Coef(12f, inv), lento = Coef(2.5f, inv);
            float dcF = Mathf.Exp(-2f * Mathf.PI * 20f * inv);
            // Pneu: só o ronco grave de rolagem. O chiado de banda larga (textura) foi retirado: em síntese ele
            // soa como vento/água subindo com a velocidade (relato do kx em 2026-12-10).
            float cPn1 = Coef(ps.grave * (0.6f + 0.012f * alvoVel), inv);

            for (int i = 0; i < quadros; i++)
            {
                smVel += (alvoVel - smVel) * suave; smFrente += (alvoFr - smFrente) * suave; smTras += (alvoTr - smTras) * suave;
                smFr += (alvoFreioF - smFr) * suave; smTr += (alvoFreioT - smTr) * suave;
                smCorr += (alvoCorr - smCorr) * suave; smVentoinha += (alvoVentoinha - smVentoinha) * lento; smArr += (alvoArr - smArr) * suave;
                smDesl += (alvoDesl - smDesl) * suave; smAbs += (alvoAbs - smAbs) * suave;
                float s = 0f, n = Ruido();

                // ---------- pneus ----------
                float contato = smFrente * .45f + smTras * .55f;
                if (contato > .001f && smVel > .15f)
                {
                    float vk = Mathf.Clamp01(smVel / 35f);
                    pnLp1 += (n - pnLp1) * cPn1; pnLp2 += (pnLp1 - pnLp2) * cPn1;
                    // desenho da banda de rodagem / blocos de cravo: modulação periódica pela volta da roda
                    pnFase += smVel / (2f * Mathf.PI * .31f) * (14f + 30f * crv) * inv; if (pnFase > 1f) pnFase -= 1f;
                    float bloco = 1f + (crv * .9f + .12f) * Mathf.Sin(pnFase * 6.2831853f);
                    float rolagem = pnLp2 * ps.ganhoGrave * bloco;
                    // grãos (cascalho, brita, areia, terra): estalos esparsos proporcionais à velocidade
                    if (ps.graos > 0f && Ruido() * .5f + .5f < ps.graos * smVel * inv) pnGraoEnv = .6f + .4f * (Ruido() * .5f + .5f);
                    pnGraoEnv *= .9965f; pnGrao = (n - pnHp) * pnGraoEnv; pnHp = n;
                    // juntas: paralelepípedo e placas de concreto dão batidas regulares
                    float junta = 0f;
                    if (ps.juntaM > 0f) { juntaFase += smVel / ps.juntaM * inv; if (juntaFase > 1f) { juntaFase -= 1f; } junta = Mathf.Exp(-juntaFase * ps.juntaM / Mathf.Max(.5f, smVel) / .012f) * pnLp2 * 3f; }
                    s += (rolagem * .35f * vk + pnGrao * .15f * Mathf.Sqrt(vk) + junta * .4f) * contato * gP;
                }

                // (som de freio removido a pedido do kx em 2026-12-10: atrito, ABS e chiado de travamento)

                // ---------- corrente / coroa / câmbio ----------
                if (hzCorr > 20f && smVel > .5f && smTras > .01f)
                {
                    coFase += hzCorr * inv; if (coFase > 1f) coFase -= 1f;
                    float dente = Mathf.Sin(coFase * 6.2831853f) * .5f + Mathf.Sin(coFase * 12.566371f) * .2f;
                    s += dente * .003f * (.35f + .65f * smCorr) * Mathf.Clamp01(smVel / 20f) * gM;
                }

                // ---------- ventoinha do radiador ----------
                if (smVentoinha > .001f)
                {
                    veFase += 63f * inv; if (veFase > 1f) veFase -= 1f;   // 7 pás x ~540 rpm
                    ve1 += (n - ve1) * .02f;
                    s += (ve1 * 1.4f + Mathf.Sin(veFase * 6.2831853f) * .006f) * smVentoinha * .07f * gM;
                }

                // ---------- moto deitada arrastando (plástico + metal) ----------
                if (smArr > .001f)
                {
                    arLp += (n - arLp) * .12f; arHp = n - arLp;
                    arMod += ((Ruido() * .5f + .5f) - arMod) * .002f;
                    s += (arLp * .35f + arHp * .22f) * smArr * (.5f + arMod) * gC;
                }

                // ---------- eventos ----------
                for (int v = 0; v < Vozes; v++)
                {
                    float t = vT[v]; if (t < 0f) continue;
                    s += Voz(v, t, n, inv, gM, gC, gP);
                    vT[v] = t + inv; if (vT[v] > vDur[v]) vT[v] = -1f;
                }

                float dc = s - dcX + dcF * dcY; dcX = s; dcY = dc; s = dc;
                s = s / (1f + Mathf.Abs(s)) * gG;
                if (espacial) for (int c = 0; c < canais; c++) data[i * canais + c] *= s;
                else for (int c = 0; c < canais; c++) data[i * canais + c] = s;
            }
        }

        static float Duracao(Tipo t, float f) => t switch
        {
            Tipo.Partida => .9f, Tipo.Chave => .06f, Tipo.Estalido => .03f, Tipo.Descanso => .25f,
            Tipo.ImpactoParede => .7f, Tipo.ImpactoMetal => .55f + .3f * f, Tipo.ImpactoPlastico => .3f, Tipo.ImpactoBorracha => .25f,
            Tipo.Aterrissagem => .35f, Tipo.Suspensao => .2f, _ => .14f
        };

        float Voz(int v, float t, float n, float inv, float gM, float gC, float gP)
        {
            float A = vA[v];
            switch (vTipo[v])
            {
                case Tipo.Engate:      // dentes do câmbio engatando: "clunk" grave + clique metálico curto
                case Tipo.PontoMorto:
                {
                    bool pm = vTipo[v] == Tipo.PontoMorto;
                    float hz = (pm ? 95f : 72f) + vP[v] * 8f;
                    vFase[v] += hz * inv;
                    float thump = Mathf.Sin(vFase[v] * 6.2831853f) * Mathf.Exp(-t / .028f);
                    vF1[v] += (n - vF1[v]) * .45f; float clique = (n - vF1[v]) * Mathf.Exp(-t / .004f);
                    return (thump * .22f + clique * .10f) * A * (pm ? .6f : 1f) * gM;
                }
                case Tipo.Folga:       // folga da transmissão na troca de carga (corrente estica)
                {
                    vFase[v] += 55f * inv; return Mathf.Sin(vFase[v] * 6.2831853f) * Mathf.Exp(-t / .02f) * .1f * A * gM;
                }
                case Tipo.Suspensao:   // amortecedor no batente / buraco
                case Tipo.Aterrissagem:
                {
                    bool roda = vTipo[v] == Tipo.Aterrissagem;
                    vFase[v] += (roda ? 48f : 62f) * (1f - .3f * Mathf.Clamp01(t / .15f)) * inv;
                    float grave = Mathf.Sin(vFase[v] * 6.2831853f) * Mathf.Exp(-t / (roda ? .07f : .045f));
                    vF1[v] += (n - vF1[v]) * .08f;
                    float corpo = vF1[v] * Mathf.Exp(-t / .03f) * 2f;
                    // batente metálico só em impacto forte
                    vF2[v] += (n - vF2[v]) * .5f; float metal = A > .7f ? (n - vF2[v]) * Mathf.Exp(-t / .012f) * (A - .7f) * 1.2f : 0f;
                    return (grave * .55f + corpo * .25f + metal) * A * gP;
                }
                case Tipo.ImpactoMetal: case Tipo.ImpactoParede: case Tipo.ImpactoPlastico: case Tipo.ImpactoBorracha:
                {
                    var tp = vTipo[v];
                    float decai = tp == Tipo.ImpactoMetal ? .09f : tp == Tipo.ImpactoParede ? .12f : tp == Tipo.ImpactoPlastico ? .035f : .05f;
                    vF1[v] += (n - vF1[v]) * (tp == Tipo.ImpactoBorracha ? .05f : tp == Tipo.ImpactoPlastico ? .3f : .15f);
                    float corpo = vF1[v] * Mathf.Exp(-t / decai) * 2.4f;
                    // modos metálicos (só metal): parciais inarmônicos fixos, sem tom contínuo
                    float modos = 0f;
                    if (tp == Tipo.ImpactoMetal || tp == Tipo.ImpactoParede)
                    {
                        float f0 = 420f + vP[v] * 260f; vFase[v] += f0 * inv; vF3[v] += f0 * 2.76f * inv;
                        modos = (Mathf.Sin(vFase[v] * 6.2831853f) + .6f * Mathf.Sin(vF3[v] * 6.2831853f)) * Mathf.Exp(-t / (.08f + .1f * A)) * .18f;
                    }
                    vF2[v] += 38f * inv;
                    float grave = Mathf.Sin(vF2[v] * 6.2831853f) * Mathf.Exp(-t / .06f) * (tp == Tipo.ImpactoParede ? .7f : .35f);
                    float ataque = (n) * Mathf.Exp(-t / .002f) * .5f;
                    return (corpo * .4f + modos + grave + ataque) * A * gC;
                }
                case Tipo.Descanso:    // cavalete lateral batendo no batente
                {
                    vFase[v] += 610f * inv; vF1[v] += (n - vF1[v]) * .3f;
                    return (Mathf.Sin(vFase[v] * 6.2831853f) * .08f * Mathf.Exp(-t / .05f) + (n - vF1[v]) * .1f * Mathf.Exp(-t / .006f)) * A * gM;
                }
                case Tipo.Chave:
                case Tipo.Estalido:    // relé / chave / dilatação do metal após desligar
                {
                    vF1[v] += (n - vF1[v]) * .6f; return (n - vF1[v]) * Mathf.Exp(-t / .0025f) * .12f * A * gM;
                }
                case Tipo.Partida:     // relé + motor de arranque (pinhão no volante), compressões a ~280 rpm
                {
                    float rel = t < .01f ? (n - vF1[v]) * .2f : 0f; vF1[v] += (n - vF1[v]) * .6f;
                    vFase[v] += 520f * inv;          // pinhão do motor de partida
                    float cil = Mathf.Max(1f, vP[v]);
                    vF2[v] += 280f / 60f * cil * .5f * inv; if (vF2[v] > 1f) vF2[v] -= 1f;
                    float compressao = .6f + .4f * Mathf.Sin(vF2[v] * 6.2831853f);
                    float env = Mathf.Clamp01(t / .03f) * Mathf.Clamp01((vDur[v] - t) / .12f);
                    float zumbido = (Mathf.Sin(vFase[v] * 6.2831853f) * .5f + Mathf.Sin(vFase[v] * 2f * 6.2831853f) * .25f) * .045f;
                    vF3[v] += (n - vF3[v]) * .3f;
                    return (zumbido * compressao + (n - vF3[v]) * .012f * compressao) * env * A * gM + rel;
                }
            }
            return 0f;
        }

        static float Finito(float v, float min, float max) => float.IsFinite(v) ? Mathf.Clamp(v, min, max) : min;

        void OnDestroy() { if (clip != null) Destroy(clip); }

#if UNITY_EDITOR
        public void PrepararRenderOffline(int taxa) { GetComponent<AudioSource>().Stop(); sr = Mathf.Clamp(taxa, 8000, 96000); espacial = false; }
        public void RenderOffline(float[] dados, int canais) => OnAudioFilterRead(dados, canais);
#endif
    }

    /// <summary>Acústica de contato pneu × superfície. Valores de síntese (bandas e densidade de grãos), não medições.</summary>
    public readonly struct SomSuperficie
    {
        public const int Asfalto = 0, AsfaltoMolhado = 1, Concreto = 2, Terra = 3, Areia = 4, Cascalho = 5, Lama = 6, Grama = 7, Paralelepipedo = 8, Calcada = 9, Metal = 10, Agua = 11;
        public static readonly string[] Nomes = { "Asfalto", "Asfalto molhado", "Concreto", "Terra", "Areia", "Cascalho/brita", "Lama", "Grama", "Paralelepípedo", "Calçada", "Metal", "Poça d'água" };
        public readonly float grave, brilho, ganhoGrave, ganhoBrilho, graos, juntaM; public readonly bool chia;
        SomSuperficie(float g, float b, float gg, float gb, float gr, float j, bool c) { grave = g; brilho = b; ganhoGrave = gg; ganhoBrilho = gb; graos = gr; juntaM = j; chia = c; }
        static readonly SomSuperficie[] tabela =
        {
            new SomSuperficie(220f, 2400f, 1.00f, .55f, 0f,   0f,   true),   // asfalto
            new SomSuperficie(260f, 4200f, .90f,  1.6f, 0f,   0f,   false),  // molhado: spray de água
            new SomSuperficie(240f, 3000f, .95f,  .75f, 0f,   3.5f, true),   // concreto em placas
            new SomSuperficie(140f, 1200f, 1.20f, .45f, 18f,  0f,   false),  // terra
            new SomSuperficie(110f, 1800f, 1.10f, .80f, 40f,  0f,   false),  // areia: chiado granulado
            new SomSuperficie(170f, 2600f, 1.10f, .70f, 85f,  0f,   false),  // cascalho / brita
            new SomSuperficie(90f,  900f,  1.30f, .35f, 6f,   0f,   false),  // lama
            new SomSuperficie(130f, 1500f, .70f,  .50f, 10f,  0f,   false),  // grama
            new SomSuperficie(180f, 2200f, 1.25f, .60f, 4f,   .16f, true),   // paralelepípedo
            new SomSuperficie(230f, 2800f, .95f,  .70f, 0f,   1.0f, true),   // calçada (lajotas)
            new SomSuperficie(320f, 3800f, .80f,  1.0f, 0f,   1.2f, true),   // chapa metálica
            new SomSuperficie(200f, 5200f, .80f,  2.0f, 0f,   0f,   false),  // poça
        };
        public static SomSuperficie Para(int i) => tabela[Mathf.Clamp(i, 0, tabela.Length - 1)];

        /// <summary>Classifica pelo nome do material físico, do material de render e do objeto (o projeto não tem tags de superfície).</summary>
        public static int Classificar(Collider c)
        {
            if (c == null) return Asfalto;
            if (c is TerrainCollider) return Terra;
            string n = ((c.sharedMaterial != null ? c.sharedMaterial.name : "") + " " + c.gameObject.name).ToLowerInvariant();
            var r = c.GetComponent<Renderer>(); if (r != null && r.sharedMaterial != null) n += " " + r.sharedMaterial.name.ToLowerInvariant();
            if (n.Contains("agua") || n.Contains("water") || n.Contains("poca")) return Agua;
            if (n.Contains("lama") || n.Contains("mud")) return Lama;
            if (n.Contains("areia") || n.Contains("sand")) return Areia;
            if (n.Contains("cascalho") || n.Contains("brita") || n.Contains("gravel")) return Cascalho;
            if (n.Contains("grama") || n.Contains("grass") || n.Contains("gramado")) return Grama;
            if (n.Contains("terra") || n.Contains("dirt") || n.Contains("chao_batido") || n.Contains("barro")) return Terra;
            if (n.Contains("paralelep") || n.Contains("cobble") || n.Contains("bloquete")) return Paralelepipedo;
            if (n.Contains("calcada") || n.Contains("sidewalk") || n.Contains("passeio")) return Calcada;
            if (n.Contains("metal") || n.Contains("chapa") || n.Contains("grade") || n.Contains("rampa_ferro")) return Metal;
            if (n.Contains("concreto") || n.Contains("concrete") || n.Contains("cimento") || n.Contains("laje")) return Concreto;
            return Asfalto;
        }
    }
}
