using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Peças da oficina de uma moto: remap da injeção, turbo, props and bangs, módulo Athlon e pneus.
    /// Cabe em 1 byte para ir pela internet (o amigo ouve o turbo e os pipocos da sua moto).
    /// Fica salvo no aparelho, separado para cada moto (kx_mods_0, kx_mods_1...).
    /// </summary>
    public struct MotoMods
    {
        public byte remap;        // 0 original · 1 stage 1 · 2 stage 2 · 3 stage 3
        public byte turbo;        // 0 sem · 1 turbo 0,5 bar · 2 turbo 1,0 bar
        public bool propsBangs;   // mapa de pipoco na desaceleração (escapamento estourando ao soltar o acelerador)
        public bool athlon;       // módulo de ignição: pipoco no corte de giro + 2-step (corte de largada)
        public bool pneus;        // pneus esportivos (mais aderência)

        public static readonly string[] RemapNomes = { "ORIGINAL", "STAGE 1", "STAGE 2", "STAGE 3" };
        public static readonly string[] TurboNomes = { "SEM TURBO", "TURBO 0,5 BAR", "TURBO 1,0 BAR" };

        public byte Pack() => (byte)((remap & 3) | ((turbo & 3) << 2) | (propsBangs ? 16 : 0) | (athlon ? 32 : 0) | (pneus ? 64 : 0));

        public static MotoMods Unpack(byte b) => new MotoMods
        {
            remap = (byte)(b & 3),
            turbo = (byte)Mathf.Min((b >> 2) & 3, 2),
            propsBangs = (b & 16) != 0,
            athlon = (b & 32) != 0,
            pneus = (b & 64) != 0,
        };

        public static MotoMods Carregar(int moto) => Unpack((byte)PlayerPrefs.GetInt("kx_mods_" + moto, 0));

        public static void Salvar(int moto, MotoMods m)
        {
            PlayerPrefs.SetInt("kx_mods_" + moto, m.Pack());
            PlayerPrefs.Save();
        }
    }

    /// <summary>
    /// Ajuste fino do remap, feito no software do local de remap (HudRemap.cs): mapa de ignição, mistura,
    /// limitador, tipo de corte e intensidade dos pops and bangs. O estágio (Stage 1/2/3) continua no
    /// MotoMods.remap, que vai pela internet; este ajuste fica só no aparelho (kx_remapaj_0, kx_remapaj_1...).
    /// Tudo zerado = mapa original. Ganhos pensados para moto aspirada (poucos %), como na vida real.
    /// </summary>
    public partial struct RemapAjuste
    {
        public sbyte ignicao;      // -1 conservador · 0 padrão · +1 agressivo (avanço de ignição)
        public sbyte mistura;      // -1 rica · 0 ideal · +1 pobre (AFR)
        public byte limitador;     // 0 original · 1 +250 · 2 +500 · 3 +750 rpm no corte
        public byte pops;          // 0 desligado · 1 leve · 2 forte (props and bangs)
        public bool corteIgnicao;  // corte por ignição (seco, curtinho) em vez de injeção (sobe e desce)

        public static readonly string[] IgnicaoNomes = { "CONSERV.", "PADRÃO", "AGRESSIVO" };
        public static readonly string[] MisturaNomes = { "RICA", "IDEAL", "POBRE" };
        public static readonly float[] MisturaAfr = { 12.6f, 13.2f, 13.8f };
        public static readonly string[] LimitadorNomes = { "ORIGINAL", "+250", "+500", "+750" };
        public static readonly float[] LimitadorRpm = { 0f, 250f, 500f, 750f };
        public static readonly string[] PopsNomes = { "DESLIGADO", "LEVE", "FORTE" };
        public static readonly string[] CorteNomes = { "INJEÇÃO", "IGNIÇÃO" };

        // ganho médio de torque de cada estágio (sobe mais no giro alto) e quanto o corte sobe
        static readonly float[] GanhoStage = { 0f, 0.04f, 0.08f, 0.12f };
        static readonly float[] CorteStage = { 0f, 0.02f, 0.04f, 0.06f };   // fração do corte original a mais

        public int Pack() => (Mathf.Clamp(ignicao + 1, 0, 2)) | (Mathf.Clamp(mistura + 1, 0, 2) << 2)
                             | ((limitador & 3) << 4) | (Mathf.Min((int)pops, 2) << 6) | (corteIgnicao ? 256 : 0);

        public static RemapAjuste Unpack(int v) => new RemapAjuste
        {
            ignicao = (sbyte)(Mathf.Min(v & 3, 2) - 1),
            mistura = (sbyte)(Mathf.Min((v >> 2) & 3, 2) - 1),
            limitador = (byte)((v >> 4) & 3),
            pops = (byte)Mathf.Min((v >> 6) & 3, 2),
            corteIgnicao = (v & 256) != 0,
        };

        // padrão (nada salvo) = Pack() de tudo zerado: ignição e mistura no meio
        static readonly int PackPadrao = new RemapAjuste().Pack();

        public static RemapAjuste Carregar(int moto) => CarregarCompleto(moto, PackPadrao);

        public static void Salvar(int moto, RemapAjuste a)
        {
            SalvarCompleto(moto, a);
        }

        /// <summary>Pops que valem de verdade: o bit propsBangs do MotoMods manda (saves antigos sem ajuste = leve).</summary>
        public static int PopsEfetivo(MotoMods m, RemapAjuste a) => !m.propsBangs ? 0 : a.pops == 0 ? 1 : a.pops;

        /// <summary>
        /// Quanto o torque é multiplicado (sem turbo) no giro r. x = r / corte original da moto.
        /// Usado na física (MotoController) e no gráfico do dinamômetro (HudRemap), então os dois batem.
        /// </summary>
        public static float FatorTorque(MotoMods m, RemapAjuste a, float x, float carga = 1f)
        {
            int st = Mathf.Clamp(m.remap, 0, 3);
            x = Mathf.Clamp01(x);
            float k = 1f + GanhoStage[st] * Mathf.Lerp(0.6f, 1.2f, x);
            if (a.ignicao < 0) k *= 0.98f;                         // menos avanço: perde um pouco, mais seguro
            else if (a.ignicao > 0) k *= 1.015f + 0.005f * st;     // mais avanço: ganha mais com remap forte
            float afr = Afr(a, x, carga);
            k *= 1f - Mathf.Min(0.08f, Mathf.Abs(afr - 13.2f) * 0.025f);
            k *= 1f + Mathf.Clamp(Amostrar(a.mapaTorque, x, carga), -20f, 20f) / 100f;
            float avanco = Mathf.Clamp(Amostrar(a.mapaAvanco, x, carga), -6f, 6f);
            k *= avanco >= 0f ? 1f + Mathf.Min(0.025f, avanco * 0.004f) : 1f + avanco * 0.008f;
            return k;
        }

        /// <summary>Giro de corte com o estágio e o limitador.</summary>
        public static float Corte(float corteOriginal, MotoMods m, RemapAjuste a) =>
            corteOriginal * (1f + CorteStage[Mathf.Clamp(m.remap, 0, 3)]) + LimitadorRpm[Mathf.Clamp(a.limitador, 0, 3)];

        /// <summary>Pressão máxima do turbo instalado (bar).</summary>
        public static float TurboBar(MotoMods m) => m.turbo == 2 ? 1f : m.turbo == 1 ? 0.5f : 0f;

        /// <summary>Torque extra do turbo cheio (mesma conta do UpdateTurbo/ModTorqueK).</summary>
        public static float FatorTurboCheio(MotoMods m, RemapAjuste a = default) => 1f + TurboBar(m) * a.PressaoTurbo * 0.6f;
    }

    /// <summary>
    /// O que as peças da oficina fazem na física e no som, e a moto guardada na garagem.
    /// Valores pensados para ser realistas: remap de moto aspirada dá pouco (+4 a +12% de torque e
    /// um corte de giro um pouco mais alto); o turbo é o que muda de verdade (0,5 bar ≈ +30%,
    /// 1,0 bar ≈ +60% de torque), mas só depois de encher, com atraso (turbo lag) e o "tssss" da válvula.
    /// </summary>
    public partial class MotoController
    {
        /// <summary>Peças instaladas nesta moto (a do jogador vem do aparelho; a do amigo, da rede).</summary>
        [System.NonSerialized] public MotoMods mods;

        // valores da ficha da moto sem peça nenhuma (Configurar guarda; AplicarMods parte deles)
        float baseRedline = Redline, baseGrip = 1.1f, basePop = 0.45f;
        bool baseSet;
        /// <summary>Ajuste fino do remap desta moto (só a do jogador; a do amigo fica no padrão).</summary>
        [System.NonSerialized] public RemapAjuste ajusteRemap;
        float turboBar;         // pressão máxima do turbo instalado (0 = sem turbo)
        float boost;            // 0..1: quanto o turbo está cheio agora
        float twoStepRpm;       // giro do 2-step do Athlon (corte de largada)
        readonly EscapeCombustao combustaoEscape=new EscapeCombustao();int trocaEscape;bool embreagemTroca;

        /// <summary>0..1: pressão do turbo agora (0 sem turbo). O HUD e o som usam.</summary>
        public float Boost => boost;
        public float TurboBar => turboBar;

        /// <summary>Moto guardada na garagem: escondida, parada e sem som, até ser puxada de novo.</summary>
        [System.NonSerialized] public bool Guardada;

        /// <summary>Chamado no fim do Configurar: guarda os valores de fábrica e reaplica as peças.</summary>
        void GuardarBase()
        {
            baseRedline = redline;
            baseGrip = gripMu;
            basePop = popLevel;
            baseSet = true;
            AplicarMods(mods);
        }

        /// <summary>Instala as peças (troca a física e o som da moto na hora).</summary>
        public void AplicarMods(MotoMods m)
        {
            mods = m;
            if (!baseSet) { baseRedline = redline; baseGrip = gripMu; basePop = popLevel; baseSet = true; }
            var aj = ajusteRemap;
            redline = RemapAjuste.Corte(baseRedline, m, aj);
            // corte por ignição: seco, o giro quase não cai; por injeção (original): cai ~350 rpm e volta
            limiterResume = Mathf.Max(idleRpm + 200f, redline - (aj.corteIgnicao ? 150f : 350f));
            turboBar = RemapAjuste.TurboBar(m) * aj.PressaoTurbo;
            if (turboBar <= 0f) boost = 0f;
            gripMu = baseGrip * (m.pneus ? 1.08f : 1f);
            // pipocos: o escapamento original quase não estoura; props and bangs e o Athlon fazem estourar
            float pop = basePop;
            int pops = RemapAjuste.PopsEfetivo(m, aj);
            if (pops == 1) pop = Mathf.Max(pop, 0.35f);
            else if (pops == 2) pop = Mathf.Max(pop, 0.6f);   // forte (remap): estouro mais alto
            popLevel = Mathf.Clamp01(pop);
            combustaoEscape.Reset();
            EscapeSistema.Garantir(this)?.SincronizarMapa(m.propsBangs);
            twoStepRpm = Mathf.Max(idleRpm + 1500f, baseRedline * aj.LargadaRpm);
            if (engineAudio != null)
            {
                engineAudio.redline = redline;
                engineAudio.popLevel = popLevel;
                engineAudio.turboBar = turboBar;
            }
        }

        /// <summary>Torque extra das peças no giro r: remap (estágio, ignição, mistura) e turbo conforme a pressão do momento.</summary>
        float ModTorqueK(float r) => RemapAjuste.FatorTorque(mods, ajusteRemap, r / Mathf.Max(1000f, baseRedline), throttle) * (1f + boost * turboBar * 0.6f);

        /// <summary>2-step do Athlon: parado, embreagem puxada (ou ponto morto) e acelerador no fundo.</summary>
        bool TwoStep => mods.athlon && engineOn && !fallen && !Guardada && !cvt && grounded && Mathf.Abs(forwardSpeed) < 1.2f && throttle > 0.75f && (clutch > 0.6f || neutral) && !parked;

        /// <summary>Giro em que a injeção corta agora (no 2-step o Athlon corta bem mais cedo).</summary>
        float CorteAtual => TwoStep ? twoStepRpm : redline;

        /// <summary>
        /// Turbo enchendo e esvaziando (roda na moto do jogador e na do amigo, com o giro e o acelerador que
        /// vieram pela rede). Enche com giro e acelerador, com atraso; fechar a mão com pressão abre a válvula
        /// de alívio (o "tssss").
        /// </summary>
        void UpdateTurbo(float dt)
        {
            if (turboBar <= 0f || Guardada) { boost = 0f; if (engineAudio != null) engineAudio.turbo = 0f; return; }
            float rl = Mathf.Max(3000f, redline);
            float spool = Mathf.Clamp01((rpm - rl * 0.35f) / (rl * 0.35f));
            float target = engineOn && !fallen ? Mathf.Clamp01(throttle) * spool : 0f;
            if (target > boost) boost = Mathf.MoveTowards(boost, target, dt / (turboBar > 0.75f ? 1.0f : 0.7f));   // turbo lag
            else
            {
                // aliviou: a válvula (blow-off) solta a pressão de uma vez
                if (boost > 0.45f && target < boost - 0.35f && engineAudio != null) engineAudio.QueueBlowOff(boost * turboBar);
                boost = Mathf.MoveTowards(boost, target, dt * (target < boost - 0.35f ? 6f : 1.5f));
            }
            if (engineAudio != null) engineAudio.turbo = boost;
        }

        // ------------------------------------------------------------------ esconder o visual da moto
        readonly System.Collections.Generic.List<Renderer> escondidos = new System.Collections.Generic.List<Renderer>();
        bool escGarupa, escGaragem;

        /// <summary>
        /// Esconde/mostra só o visual da moto (o som e a posição continuam). Dois motivos independentes:
        /// garupa (o dono está na garupa de outro) e garagem (moto guardada). O piloto a pé nunca some, e
        /// as peças que o próprio modelo já deixava escondidas (duplicadas, malhas assadas) não voltam.
        /// </summary>
        public void EsconderVisual(bool porGarupa, bool esconder)
        {
            if (porGarupa) escGarupa = esconder; else escGaragem = esconder;
            bool hide = escGarupa || escGaragem;
            if (hide)
            {
                var rs = GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < rs.Length; i++)
                {
                    var r = rs[i];
                    if (r == null || !r.enabled) continue;
                    if (r.GetComponentInParent<Rider>(true) != null) continue;   // o piloto a pé continua aparecendo
                    r.enabled = false;
                    escondidos.Add(r);
                }
            }
            else
            {
                for (int i = 0; i < escondidos.Count; i++) if (escondidos[i] != null) escondidos[i].enabled = true;
                escondidos.Clear();
            }
        }

        /// <summary>Guarda (true) ou tira (false) a moto da garagem: esconde, para e silencia.</summary>
        public void SetGuardada(bool g)
        {
            Guardada = g;
            if (rb != null)
            {
                if (!remote && !g) rb.isKinematic = false;
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                if (!remote && g) rb.isKinematic = true;
            }
            foreach (var c in GetComponents<Collider>()) c.enabled = !g;
            EsconderVisual(false, g);
            if (g) { SetParked(true); boost = 0f; drift = 0f; }
            AtualizarEstadoAudio();
        }
    }
}
