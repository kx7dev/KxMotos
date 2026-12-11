using System;

namespace KxMotos
{
    /// <summary>Tipos de evento no escapamento. Todos são afterfire (queima DEPOIS da válvula de escape); backfire é na admissão
    /// e não existe neste sistema.</summary>
    public enum TipoEstouro : byte { Estalinho, EstaloSeco, Estouro, EstouroForte }

    public struct EventoEscape
    {
        public TipoEstouro tipo; public float energia;   // 0..1
        public float chama;                              // 0 = sem chama · 0..1 tamanho · a luz interna aparece a partir de ~0,05
        public float riqueza;                            // 0 = pobre (azul, curta) · 1 = rica (amarela/laranja, fuliginosa)
        public float duracao;                            // s
        public byte pulsos; public ushort semente; public bool athlon;
        /// <summary>Compacta em 4 bytes para a rede.</summary>
        public uint Empacotar() => (uint)tipo & 3u | (athlon ? 4u : 0u) | ((uint)Math.Max(0, Math.Min(3, pulsos - 1)) << 3) | (uint)Q(chama, 63) << 5 | (uint)Q(riqueza, 15) << 11 | (uint)Q(duracao / .25f, 31) << 15 | ((uint)semente & 4095u) << 20;
        public static EventoEscape Ler(uint u, float energia) => new EventoEscape
        {
            tipo = (TipoEstouro)(u & 3), athlon = (u & 4) != 0, pulsos = (byte)(1 + ((u >> 3) & 3)), chama = ((u >> 5) & 63) / 63f, riqueza = ((u >> 11) & 15) / 15f,
            duracao = Math.Max(.03f, ((u >> 15) & 31) / 31f * .25f), semente = (ushort)((u >> 20) & 4095), energia = energia >= 0f && energia <= 1f ? energia : 0f
        };
        static int Q(float x, int n) => (int)Math.Round(Math.Max(0f, Math.Min(1f, x)) * n);
    }

    /// <summary>Caráter de combustão do conjunto instalado (EscapeFichas).</summary>
    public struct CaraterCombustao
    {
        public float combustivelFechar;   // mistura que sobra ao fechar a mão (película no duto de admissão)
        public float ignicaoTroca;        // quickshifter de fábrica que corta ignição na subida
        public float reducao;             // mistura das reduções
        public float corte;               // mistura crua no limitador de fábrica
        public float abertura;            // 0..1: silencioso/catalisador seguram a chama; cano direto = 1
        public float catalisador;         // consome mistura quando quente
        public float volume;              // litros do conjunto: quanto acumula antes de sair
    }

    public struct EntradaCombustao
    {
        public bool valido, cortando, corteIgnicao, athlon, doisPassos; public float rpm, corte, acelerador, carga;
        public int troca;                 // +1 subiu, -1 reduziu neste passo
        public bool embreagem;            // embreagem puxada na troca
        public int perfil;                // 0 fábrica · 1 esportivo · 2 pops & bangs
        public float pops;                // multiplicador do mapa (remap leve/forte) ou do personalizado
        public float mistura;             // -1 pobre · +1 rica
        public float original;            // força de pipoco da ficha da moto (só o som do módulo Athlon usa)
        public float tColetor, tMiolo, tCatalisador;   // °C da simulação térmica
    }

    /// <summary>
    /// Afterfire por estado: a mistura crua entra no escape (limitador, mão fechando, troca), o catalisador consome uma parte, o
    /// fluxo leva o resto e o que ficou acende quando há calor. O instante sai de um processo de Poisson não homogêneo: nunca
    /// cai em padrão fixo e não depende da taxa de quadros. Frio, sem mistura ou desligado = nada.
    /// </summary>
    public sealed class EscapeCombustao
    {
        uint rng = 0x2545F491u; float mistura, ar, risco, limiar = 1f, espera, pressao, desdeFechou = 9f, acelAntes, timerAthlon;
        public float Mistura => mistura; public float TempoDesdeUltimo { get; private set; } = 99f; public float ChancePorSegundo { get; private set; }
        public void Semear(uint s) { rng = s == 0 ? 0x2545F491u : s; limiar = NovoLimiar(); }
        float Sorte() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
        float Normal() { float a = 0f; for (int i = 0; i < 4; i++) a += Sorte(); return (a - 2f) * 1.73f; }
        float NovoLimiar() => -(float)Math.Log(1f - .999f * Sorte());
        static float C01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
        static float Suave(float a, float b, float x) { x = C01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

        public void Reset() { mistura = ar = risco = espera = pressao = timerAthlon = 0f; desdeFechou = 9f; acelAntes = 0f; limiar = NovoLimiar(); TempoDesdeUltimo = 99f; ChancePorSegundo = 0f; }

        /// <summary>Um passo da física. Devolve true quando um evento aconteceu.</summary>
        public bool Passo(float dt, in EntradaCombustao e, in CaraterCombustao c, out EventoEscape ev)
        {
            ev = default; if (!(dt > 0f)) return false;
            TempoDesdeUltimo += dt;
            if (!e.valido) { Reset(); return false; }
            float rn = C01(e.rpm / Math.Max(2000f, e.corte));
            // mapa: fábrica corta a injeção ao fechar a mão; esportivo atrasa o corte; pops & bangs mantém injeção e atrasa a ignição
            float mapa = (e.perfil == 2 ? 2.6f : e.perfil == 1 ? 1.45f : 1f) * Math.Max(0f, e.pops), rica = 1f + .25f * e.mistura;
            // ---------- carga recente: sem ter puxado motor não há o que estalar
            pressao += ((e.acelerador > .30f && rn > .22f ? .35f + .65f * e.acelerador : 0f) - pressao) * (1f - (float)Math.Exp(-dt / (e.acelerador > .3f ? .28f : 1.1f)));
            float fechando = Math.Max(0f, (acelAntes - e.acelerador) / dt); acelAntes = e.acelerador;
            if (e.acelerador < .12f) desdeFechou += dt; else desdeFechou = 0f;

            float entra = 0f;                                       // "cargas" de mistura por segundo (1 = deixa o escape pronto para um estouro forte)
            if (e.cortando && e.acelerador > .1f)
                entra += (e.corteIgnicao ? 5.5f : 5.5f * c.corte) * (.55f + .45f * e.acelerador) * (e.perfil == 0 ? 1f : mapa);
            // película de combustível que evapora enquanto a borboleta fecha
            if (fechando > .4f && rn > .34f) entra += Math.Min(6f, fechando) * 1.15f * c.combustivelFechar * pressao * mapa * Suave(.34f, .75f, rn);
            // desaceleração: de fábrica quase nada; com o mapa, uma janela de injeção que morre com o tempo
            if (e.acelerador < .12f && rn > .30f)
            {
                float janela = (float)Math.Exp(-desdeFechou / (e.perfil == 2 ? 1.5f : .55f));
                entra += (e.perfil == 2 ? 2.9f * Math.Max(.35f, c.combustivelFechar) : e.perfil == 1 ? 1.1f * c.combustivelFechar : .35f * c.combustivelFechar) * Math.Max(0f, e.pops) * janela * Suave(.30f, .70f, rn) * Math.Min(1f, pressao * 2.2f);
                ar += (1f - ar) * (1f - (float)Math.Exp(-dt / .12f));   // mão fechada: o motor bombeia ar fresco
            }
            else ar += ((e.cortando ? .95f : e.acelerador < .25f ? .55f : .25f) - ar) * (1f - (float)Math.Exp(-dt / .10f));
            float pulso = 0f;
            if (e.troca > 0 && e.acelerador > .55f && !e.embreagem && rn > .35f) { pulso = .42f * c.ignicaoTroca * e.acelerador * (e.perfil == 2 ? 1.6f : e.perfil == 1 ? 1.25f : 1f); ar = Math.Max(ar, .8f); }
            if (e.troca < 0 && rn > .40f) pulso = .40f * c.reducao * Suave(.40f, .85f, rn) * mapa * Math.Min(1f, .35f + pressao * 1.6f);
            // ---------- catalisador quente queima por dentro, sem estouro; o fluxo leva o resto
            float cat = 1f - .72f * c.catalisador * Suave(250f, 380f, e.tCatalisador);
            mistura += (entra * dt + pulso) * rica * cat;
            float vaza = .35f + 2.6f * rn * (.25f + .75f * e.acelerador) / Math.Max(1.2f, c.volume) * 3f;
            mistura = Math.Min(1.6f, mistura * (float)Math.Exp(-dt * vaza));

            espera -= dt;
            // ---------- módulo Athlon: corta a ignição com a injeção aberta; a cadência da fila de som anterior é mantida
            if (e.athlon && (e.cortando && e.acelerador > .1f || !e.cortando && e.acelerador < .1f && rn > .3f))
            {
                timerAthlon -= dt; if (timerAthlon > 0f) return false;
                float nivel = C01(e.perfil == 2 ? Math.Max(e.original + .55f, .95f) : Math.Max(e.original + .20f, .60f)), k;   // mesma força de sempre
                if (e.cortando) { timerAthlon = .06f + .06f * Sorte(); k = (.6f + .4f * Sorte()) * nivel; }
                else { float rk = C01((rn - .3f) / .6f); timerAthlon = (.2f + (.07f - .2f) * rk) * (.7f + .6f * Sorte()); k = (.45f + .50f * rk) * nivel * (.8f + .25f * Sorte()); }
                ev = Criar(C01(k), e, c); ev.athlon = true; mistura *= .6f; TempoDesdeUltimo = 0f; return true;
            }

            // ---------- ignição: precisa de mistura, ar e parede quente
            float quente = Suave(210f, 430f, .55f * e.tColetor + .45f * e.tMiolo);
            float taxa = mistura < .05f ? 0f : 15f * (float)Math.Pow(mistura, 1.35) * quente * ar * Suave(.16f, .32f, rn);   // perto da lenta o resto de mistura só se dilui
            ChancePorSegundo = taxa; if (espera > 0f) return false;
            risco += taxa * dt; if (risco < limiar) return false;
            risco = 0f; limiar = NovoLimiar();
            float parte = .45f + .45f * Sorte(), queimou = mistura * parte; mistura -= queimou;
            float energia = C01(queimou * (float)Math.Exp(.38f * Normal()) * (.75f + .45f * c.abertura));
            if (energia < .035f) return false;                      // queima silenciosa
            ev = Criar(energia, e, c);
            espera = .038f + .05f * Sorte() + .07f * energia; TempoDesdeUltimo = 0f;
            return true;
        }

        /// <summary>Evento de teste da oficina: mesmo caráter do escapamento, com o conjunto já quente.</summary>
        public EventoEscape Testar(float energia, in CaraterCombustao c, int perfil)
        {
            Sorte(); var e = new EntradaCombustao { valido = true, perfil = perfil, tColetor = 480f, tMiolo = 420f, tCatalisador = 400f, pops = 1f }; return Criar(C01(energia), e, c);
        }

        EventoEscape Criar(float energia, in EntradaCombustao e, in CaraterCombustao c)
        {
            var ev = new EventoEscape { energia = energia, semente = (ushort)(rng >> 7 & 4095) };
            ev.tipo = energia < .16f ? TipoEstouro.Estalinho : energia < .36f ? TipoEstouro.EstaloSeco : energia < .66f ? TipoEstouro.Estouro : TipoEstouro.EstouroForte;
            ev.pulsos = (byte)(energia > .5f && Sorte() < .35f ? 3 : energia > .2f && Sorte() < .40f ? 2 : 1);
            ev.riqueza = C01(.12f + .80f * energia + .18f * e.mistura + .12f * (Sorte() - .5f));
            // a chama só aparece se a frente chega à boca: energia, boca quente e pouca coisa no caminho
            float alcance = energia * (.35f + .95f * c.abertura) * (.45f + .55f * Suave(120f, 380f, e.tMiolo)) * (1f - .45f * c.catalisador);
            float corteChama = .20f + .16f * Sorte(); ev.chama = alcance > corteChama ? C01((alcance - corteChama) / .62f * 1.05f + .10f) : 0f;
            ev.duracao = .045f + .10f * energia * (.6f + .8f * Sorte());
            return ev;
        }
    }
}
