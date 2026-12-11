using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Ponte física → som de tudo que não é combustão. Fica na raiz da moto (onde estão o Rigidbody e os
    /// colisores, para receber OnCollisionEnter) e alimenta a voz procedural <see cref="MotoSomVeiculoDsp"/>.
    ///
    /// Origem de cada parâmetro (nada é inventado a partir da velocidade quando existe dado real):
    ///  - contato das rodas: MotoController.Grounded + Wheelie (roda da frente no ar no grau não soa);
    ///  - freios: FrontBrake / RearBrakeLever reais; ABS = alavanca acima do limite de aderência estimado;
    ///  - corrente: rotação da roda × dentes da coroa (MotoFisica.CoroaDentes), carga = acelerador × embreagem;
    ///  - câmbio: mudança de MotoController.Gear/Neutral; aterrissagem: Wheelie cruzando 0 com velocidade;
    ///  - suspensão: aceleração vertical do Rigidbody; impactos: impulso de OnCollisionEnter (energia);
    ///  - superfície: raycast sob a moto, classificada por nome do material/objeto (o mapa não tem tags).
    /// Moto remota: os mesmos sinais chegam pela rede (MotoNet), sem colisões (física é do dono).
    /// Também calcula o Doppler e a oclusão das motos dos outros, e o nível de detalhe (LOD).
    /// </summary>
    public sealed class MotoSomVeiculo : MonoBehaviour
    {
        public MotoController moto;
        public MotoSomVeiculoDsp dsp;
        MotoFisica fisica;
        Rigidbody rb;
        AudioLowPassFilter oclusaoMotor;
        AudioSource fonteDsp;

        static readonly List<MotoSomVeiculo> todas = new List<MotoSomVeiculo>();
        public static IReadOnlyList<MotoSomVeiculo> Todas => todas;

        // estado anterior (detecção de eventos)
        int marchaAnt = -1; bool pmAnt, ligadoAnt = true, caidaAnt, estacionadaAnt; float wheelieAnt, velVertAnt, gasAnt;
        float cooldownImpacto, cooldownSusp, tempoParado, tempoDesligado = 99f, proximoEstalido, tempoSuperficie;
        float dopplerSm = 1f; Vector3 posAnt; bool temPosAnt;
        int superficie;
        public int Superficie => superficie;
        /// <summary>Ganho de LOD para o motor desta moto (1 perto; cai com muitas motos ao redor).</summary>
        public float GanhoLod { get; private set; } = 1f;
        public float DistanciaOuvinte { get; private set; }
        public bool CamadasAtivas { get; private set; } = true;
        public bool Ocluida { get; private set; }

        public static MotoSomVeiculo Criar(MotoController m, Transform raiz)
        {
            var c = raiz.gameObject.GetComponent<MotoSomVeiculo>() ?? raiz.gameObject.AddComponent<MotoSomVeiculo>();
            c.moto = m;
            var go = new GameObject("SomVeiculo"); go.layer = 2;
            go.transform.SetParent(raiz, false); go.transform.localPosition = new Vector3(0f, .35f, 0f);
            go.AddComponent<AudioSource>();
            c.dsp = go.AddComponent<MotoSomVeiculoDsp>();
            if (m.remote) c.dsp.TornarEspacial(3f, 120f);
            m.somVeiculo = c;
            return c;
        }

        public void Configurar(MotoFisica f) { fisica = f; marchaAnt = -1; ligadoAnt = true; }

        void Awake() { rb = GetComponent<Rigidbody>(); }
        void OnEnable() { if (!todas.Contains(this)) todas.Add(this); }
        void OnDisable() { todas.Remove(this); if (dsp != null) Silenciar(); }

        void Silenciar()
        {
            dsp.velocidade = 0f; dsp.freioFrente = dsp.freioTras = 0f; dsp.arrasto = 0f; dsp.ventoinha = 0f; dsp.correnteCarga = 0f; dsp.deslizeFrente = 0f;
        }

        void Update()
        {
            if (moto == null || dsp == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var f = fisica ?? MotoFisica.Para(0);
            bool remota = moto.remote;

            // ---------- LOD / ouvinte ----------
            var ouvinte = Ouvinte();
            DistanciaOuvinte = ouvinte != null ? Vector3.Distance(ouvinte.position, transform.position) : 0f;
            AtualizarLod(remota, ouvinte, dt);

            bool guardada = moto.Guardada;
            // Nunca desabilitar o componente DSP: sem o callback, a fonte 3D tocaria o clipe constante (DC).
            // Pausar a fonte é o que poupa CPU.
            var fonte = fonteDsp != null ? fonteDsp : (fonteDsp = dsp.GetComponent<AudioSource>());
            if (guardada || !CamadasAtivas) { Silenciar(); if (fonte.isPlaying) fonte.Pause(); return; }
            if (!fonte.isPlaying) fonte.UnPause();

            float v = Mathf.Abs(moto.ForwardSpeed);
            bool caida = moto.Crashed, chao = moto.Grounded && !caida;
            float w = moto.Wheelie;
            float frente = chao && w < 2f ? 1f : 0f, tras = chao && w > -2f ? 1f : 0f;

            // ---------- superfície (raycast a cada 0,12 s) ----------
            tempoSuperficie -= dt;
            if (tempoSuperficie <= 0f)
            {
                tempoSuperficie = .12f;
                if (Physics.Raycast(transform.position + Vector3.up * .6f, Vector3.down, out var hit, 2.2f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    superficie = SomSuperficie.Classificar(hit.collider);
            }

            // ---------- volumes do jogador ----------
            dsp.ganhoPneus = KxSomMix.Volume(KxSomMix.Canal.Pneus);
            dsp.ganhoMec = KxSomMix.Volume(KxSomMix.Canal.Mecanica);
            dsp.ganhoColisao = KxSomMix.Volume(KxSomMix.Canal.Colisoes);
            dsp.ganhoGeral = remota ? KxSomMix.Volume(KxSomMix.Canal.OutrasMotos) * GanhoLod : 1f;

            // ---------- contínuos ----------
            dsp.velocidade = chao ? v : 0f;
            dsp.rodaFrente = frente; dsp.rodaTras = tras;
            dsp.superficie = superficie;
            float fr = moto.FrontBrake, tr = moto.RearBrakeLever;
            dsp.freioFrente = fr; dsp.freioTras = tr;
            // Sem sensor de deslizamento por roda: o limite é a força de frenagem pedida contra a aderência da ficha.
            float pedido = fr * f.FreioDiantG / Mathf.Max(.4f, f.GripMu * SuperficieAderencia(superficie));
            float noLimite = Mathf.Clamp01((pedido - .92f) / .25f) * frente * Mathf.Clamp01((v - 3f) / 5f);
            dsp.abs = f.Abs ? noLimite : 0f;
            dsp.deslizeFrente = f.Abs ? noLimite * .35f : noLimite;   // com ABS a roda não trava: só o limite
            float rodaRps = v / (2f * Mathf.PI * Mathf.Max(.2f, moto.wheelRadius));
            dsp.correnteHz = f.CoroaDentes > 0 ? rodaRps * f.CoroaDentes : 0f;
            dsp.correnteCarga = moto.Neutral ? 0f : Mathf.Clamp01(moto.Throttle * (1f - moto.Clutch));
            dsp.cravos = f.Cravos;
            // ventoinha: motor ligado, parado há mais de 75 s (arrefecimento só com o ar parado)
            tempoParado = moto.EngineOn && v < 1f ? tempoParado + dt : Mathf.Max(0f, tempoParado - dt * 3f);
            dsp.ventoinha = f.ArrefecimentoLiquido && moto.EngineOn && tempoParado > 75f ? 1f : 0f;
            dsp.arrasto = caida ? Mathf.Clamp01(v / 12f) : 0f;

            DetectarEventos(f, v, chao, w, caida, dt);
        }

        void DetectarEventos(MotoFisica f, float v, bool chao, float w, bool caida, float dt)
        {
            cooldownImpacto -= dt; cooldownSusp -= dt;
            // câmbio
            int marcha = moto.Gear; bool pm = moto.Neutral;
            if (marchaAnt >= 0 && marcha != marchaAnt && !moto.Automatica)
            {
                if (pm && !pmAnt) dsp.Disparar(MotoSomVeiculoDsp.Tipo.PontoMorto, .7f);
                else
                {
                    // 1ª a partir do neutro é o engate mais audível; com quickshifter a troca é mais limpa
                    float k = marchaAnt == 0 ? 1f : (f.Quickshifter && moto.Clutch < .3f ? .45f : .7f);
                    dsp.Disparar(MotoSomVeiculoDsp.Tipo.Engate, k, marcha);
                }
            }
            marchaAnt = marcha; pmAnt = pm;

            // folga da transmissão: abrir/fechar o acelerador de uma vez em marcha
            float gas = moto.Throttle;
            if (chao && !pm && moto.Clutch < .3f && v > 1f && Mathf.Abs(gas - gasAnt) > .5f) dsp.Disparar(MotoSomVeiculoDsp.Tipo.Folga, .6f);
            gasAnt = gas;

            // roda da frente voltando ao chão (fim do grau): força pela velocidade angular de descida
            if (wheelieAnt > 2f && w <= 2f && chao)
            {
                float desc = Mathf.Clamp01((wheelieAnt - w) / dt / 160f);
                dsp.Disparar(MotoSomVeiculoDsp.Tipo.Aterrissagem, Mathf.Lerp(.25f, 1f, desc));
            }
            wheelieAnt = w;

            // suspensão: pico de aceleração vertical (buraco, meio-fio, queda de salto)
            if (rb != null && !moto.remote)
            {
                float vy = rb.linearVelocity.y;
                float acel = (vy - velVertAnt) / dt;
                if (chao && acel > 25f && cooldownSusp <= 0f) { dsp.Disparar(MotoSomVeiculoDsp.Tipo.Suspensao, Mathf.Clamp01((acel - 25f) / 90f)); cooldownSusp = .12f; }
                velVertAnt = vy;
            }

            // queda
            if (caida && !caidaAnt) Impacto(Mathf.Clamp01(v / 15f + .35f), MotoSomVeiculoDsp.Tipo.ImpactoPlastico, 0f, true);
            caidaAnt = caida;

            // descanso lateral
            bool est = moto.Parked;
            if (est != estacionadaAnt) dsp.Disparar(MotoSomVeiculoDsp.Tipo.Descanso, .8f);
            estacionadaAnt = est;

            // partida / desligamento
            bool ligado = moto.EngineOn;
            if (ligado && !ligadoAnt && moto.Rpm < moto.IdleRpmValue * .6f)
            {
                dsp.Disparar(MotoSomVeiculoDsp.Tipo.Chave, .8f);
                dsp.Disparar(MotoSomVeiculoDsp.Tipo.Partida, .9f, MotoSomPerfis.ParaNome(f.Nome).cilindros);
            }
            if (!ligado && ligadoAnt) { tempoDesligado = 0f; proximoEstalido = 2f; }
            ligadoAnt = ligado;
            // metal esfriando: estalidos enquanto o coletor contrai. A cadência sai da temperatura simulada (EscapeSistema),
            // não de um relógio: moto que só manobrou fria não estala, moto que veio de corte de giro estala por minutos.
            if (!ligado)
            {
                tempoDesligado += dt; proximoEstalido -= dt; float contracao = EscapeSistema.Garantir(moto).Contracao;
                if (contracao > .02f && proximoEstalido <= 0f) { dsp.Disparar(MotoSomVeiculoDsp.Tipo.Estalido, Mathf.Lerp(.10f, .55f, contracao) * Random.Range(.6f, 1f)); proximoEstalido = Random.Range(.5f, 2.2f) / Mathf.Max(.12f, contracao); }
            }
            else if (ligado) tempoDesligado = 99f;
        }

        void OnCollisionEnter(Collision c)
        {
            if (moto == null || dsp == null || moto.remote) return;
            float energia = c.impulse.magnitude;   // N·s — mesma escala para qualquer massa
            float forca = Mathf.Clamp01((energia - 60f) / 1400f);
            if (forca <= 0f) return;
            var outro = c.collider;
            int s = SomSuperficie.Classificar(outro);
            var tipo = outro != null && outro.attachedRigidbody != null && !outro.attachedRigidbody.isKinematic ? MotoSomVeiculoDsp.Tipo.ImpactoMetal
                     : s == SomSuperficie.Metal ? MotoSomVeiculoDsp.Tipo.ImpactoMetal
                     : (s == SomSuperficie.Terra || s == SomSuperficie.Grama || s == SomSuperficie.Lama || s == SomSuperficie.Areia) ? MotoSomVeiculoDsp.Tipo.ImpactoBorracha
                     : MotoSomVeiculoDsp.Tipo.ImpactoParede;
            Impacto(forca, tipo, Random.value, false);
        }

        /// <summary>Uma colisão dispara no máximo um impacto a cada 80 ms (contatos repetidos do mesmo choque não empilham).</summary>
        void Impacto(float forca, MotoSomVeiculoDsp.Tipo tipo, float variacao, bool queda)
        {
            if (cooldownImpacto > 0f && !queda) return;
            cooldownImpacto = .08f;
            dsp.Disparar(tipo, forca, variacao);
            if (queda) dsp.Disparar(MotoSomVeiculoDsp.Tipo.ImpactoMetal, forca * .8f, Random.value);   // guidão/pedaleira batendo
        }

        static float SuperficieAderencia(int s) => s switch
        {
            SomSuperficie.AsfaltoMolhado => .7f, SomSuperficie.Terra => .6f, SomSuperficie.Areia => .45f, SomSuperficie.Cascalho => .55f,
            SomSuperficie.Lama => .35f, SomSuperficie.Grama => .5f, SomSuperficie.Paralelepipedo => .8f, SomSuperficie.Metal => .65f, SomSuperficie.Agua => .6f, _ => 1f
        };

        // ------------------------------------------------------------------ LOD, Doppler e oclusão
        static Transform ouvinteCache; static float ouvinteBusca;
        static Transform Ouvinte()
        {
            if (ouvinteCache != null && ouvinteCache.gameObject.activeInHierarchy) return ouvinteCache;
            if (Time.unscaledTime < ouvinteBusca) return null;
            ouvinteBusca = Time.unscaledTime + 1f;
            var l = Object.FindAnyObjectByType<AudioListener>();
            ouvinteCache = l != null ? l.transform : null;
            return ouvinteCache;
        }


        static float proximaOrdem; static int remotasPerto;

        void AtualizarLod(bool remota, Transform ouvinte, float dt)
        {
            if (!remota) { GanhoLod = 1f; CamadasAtivas = true; return; }
            // ranking global a cada 0,5 s: quantas remotas estão perto (para o abafamento do chat de voz)
            if (Time.unscaledTime >= proximaOrdem)
            {
                proximaOrdem = Time.unscaledTime + .5f; remotasPerto = 0;
                foreach (var m in todas) if (m != null && m.moto != null && m.moto.remote && m.DistanciaOuvinte < 40f) remotasPerto++;
            }
            int posicao = 0; foreach (var m in todas) if (m != null && m != this && m.moto != null && m.moto.remote && m.DistanciaOuvinte < DistanciaOuvinte) posicao++;
            bool cheia = posicao < KxSomMix.VozesRemotasCheias;
            CamadasAtivas = cheia && DistanciaOuvinte < KxSomMix.DistanciaCamadas;
            GanhoLod = KxSomMix.Abafamento(remotasPerto);

            // motor remoto além do alcance: desliga a fonte (o callback deixa de rodar)
            var fonteMotor = moto.engineAudio != null ? moto.engineAudio.GetComponent<AudioSource>() : null;
            if (fonteMotor != null)
            {
                bool audivel = DistanciaOuvinte < 280f && (cheia || DistanciaOuvinte < 60f);
                if (audivel && !fonteMotor.isPlaying) fonteMotor.Play(); else if (!audivel && fonteMotor.isPlaying) fonteMotor.Pause();
            }

            // Doppler na cadência (o clipe 3D é constante; ver EngineAudio.doppler)
            if (ouvinte != null && moto.engineAudio != null)
            {
                Vector3 p = transform.position;
                Vector3 vel = temPosAnt ? (p - posAnt) / dt : Vector3.zero; posAnt = p; temPosAnt = true;
                Vector3 dir = (ouvinte.position - p); float d = dir.magnitude;
                float vr = d > .01f ? Vector3.Dot(vel, dir / d) : 0f;   // + aproximando
                float alvo = KxSomMix.Espacial ? 343f / Mathf.Max(200f, 343f - Mathf.Clamp(vr, -80f, 80f)) : 1f;
                dopplerSm = Mathf.Lerp(dopplerSm, alvo, 1f - Mathf.Exp(-dt / .12f));
                moto.engineAudio.doppler = dopplerSm;
                AtualizarOclusao(ouvinte.position, p, dt);
            }
        }

        float proximaOclusao;
        void AtualizarOclusao(Vector3 ouvinte, Vector3 p, float dt)
        {
            if (Time.unscaledTime < proximaOclusao) return;
            proximaOclusao = Time.unscaledTime + .2f;
            bool bloqueado = KxSomMix.Espacial && KxSomMix.NivelQualidade >= KxSomMix.Qualidade.Media &&
                             Physics.Linecast(ouvinte, p + Vector3.up * .5f, out var h, ~(1 << 2), QueryTriggerInteraction.Ignore) && h.collider.attachedRigidbody == null;
            Ocluida = bloqueado;
            if (oclusaoMotor == null && moto.engineAudio != null)
                oclusaoMotor = moto.engineAudio.GetComponent<AudioLowPassFilter>() ?? moto.engineAudio.gameObject.AddComponent<AudioLowPassFilter>();
            if (oclusaoMotor != null)
            {
                // absorção do ar com a distância + parede entre o ouvinte e a moto
                float ar = Mathf.Lerp(22000f, 6000f, Mathf.Clamp01(DistanciaOuvinte / 250f));
                oclusaoMotor.cutoffFrequency = bloqueado ? Mathf.Min(ar, 1400f) : ar;
                oclusaoMotor.lowpassResonanceQ = 1f;
            }
        }
    }
}
