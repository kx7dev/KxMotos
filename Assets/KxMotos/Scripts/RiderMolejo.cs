using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        [System.NonSerialized] public bool PreviaMolejoAtiva;
#if UNITY_EDITOR
        public static bool MolejoLegadoNaBancada;
        static bool UsaMolejoLegado => MolejoLegadoNaBancada;
        bool modoAnteriorDaBancada;
#else
        const bool UsaMolejoLegado = false;
#endif
        readonly MolejoCorporal corpo = new MolejoCorporal();
        MotoController motoAmostrada;
        Vector3 velocidadeAnterior, giroAnterior, aceleracaoFiltrada, giroFiltrado, giroDerivado;
        float leanAnterior, suspensaoAnterior, impactoCorporal, tempoCorporal, tempoSemRodas;
        bool rodaFrenteAnterior, rodaTrasAnterior, garupaAmostrada;
        float interpolacaoCorporal, acumuladorPrevia;
        float desdePassoCorporal, ultimoPassoCorporal, intervaloCorporal;
        MolejoCorporal.Entrada entradaCorporalAtual;

        readonly MolejoPG2 molejo = new MolejoPG2();
        ContrapesoPilotoPG2 contrapeso;
        Vector3 quadrilCurva, ultimaPosicaoMoto, velocidadeRemota;
        float quadrilRoll, troncoRoll, peitoCurva, comandoPeso, corpoNoGrau, grauPeso;
        float ultimoRoll, rollVel;
        float encaixeTronco;
        uint resetDaMoto;
        bool amostraPiloto, posePiloto, amostraNoChao, encaixePronto;

        void LimparMolejo()
        {
            molejo.Reset(); contrapeso = default;
            LimparAmostragemCorporal();
            quadrilCurva = Vector3.zero;
            quadrilRoll = troncoRoll = peitoCurva = comandoPeso = corpoNoGrau = grauPeso = ultimoRoll = rollVel = 0f;
            amostraPiloto = posePiloto = amostraNoChao = encaixePronto = false;
            encaixeTronco = 0f;
            basculaPelve = 0f;   // montar, descer ou reset: a báscula da pelve recomeça (RiderErgonomia)
            olharArf=olharRoll=olharYaw=0f;
            dynLean = dynBody = dynWheelie = 0f;
        }

        void LimparAmostragemCorporal()
        {
            corpo.Reset();
            motoAmostrada = null;
            aceleracaoFiltrada = giroFiltrado = giroDerivado = Vector3.zero;
            impactoCorporal = tempoCorporal = tempoSemRodas = acumuladorPrevia = 0f;
            desdePassoCorporal = ultimoPassoCorporal = intervaloCorporal = 0f;
            entradaCorporalAtual = default;
        }

        void OnDisable() => LimparMolejo();

        float SuavizarEncaixe(float alvo, float dt)
        {
            if (!encaixePronto) { encaixeTronco = alvo; encaixePronto = true; }
            // TransitionToTarget da referência: 5 no chão, 20 para o tronco no grau.
            encaixeTronco = Mathf.Lerp(encaixeTronco, alvo, dt * Mathf.Lerp(5f, 20f, corpoNoGrau));
            return encaixeTronco;
        }

        void FixedUpdate()
        {
            if (PreviaMolejoAtiva) return;
#if UNITY_EDITOR
            if (modoAnteriorDaBancada != UsaMolejoLegado)
            {
                modoAnteriorDaBancada = UsaMolejoLegado;
                LimparMolejo();
                molejoGarupa.Reset();
                poseGarupaPronta = false;
            }
#endif
            if (!UsaMolejoLegado)
            {
                if (pillionHost == null && moto != null && resetDaMoto != moto.ResetSequence)
                {
                    LimparMolejo();
                    resetDaMoto = moto.ResetSequence;
                }
                AmostrarCorpo();
                if (pillionHost != null && resetGarupa != pillionHost.ResetSequence)
                {
                    resetGarupa = pillionHost.ResetSequence;
                    poseGarupaPronta = false;
                }
                return;
            }
            if (pillionHost != null)
            {
                if (resetGarupa != pillionHost.ResetSequence)
                {
                    resetGarupa = pillionHost.ResetSequence;
                    molejoGarupa.Reset();
                    poseGarupaPronta = false;
                }
                if (UsaMolejoLegado)
                    molejoGarupa.Amostrar(pillionHost.BodyVelocity, pillionHost.transform.rotation,
                        pillionHost.Grounded, Vector3.up, Time.fixedDeltaTime);
                return;
            }
            if (moto == null || model == null || state != State.Riding || moto.Fallen || pillionHost != null)
            {
                if (amostraPiloto || posePiloto) LimparMolejo();
                return;
            }
            Vector3 pos = moto.PhysicsPosition;
            float deslocamentoNormal=moto.BodyVelocity.magnitude*Time.fixedDeltaTime;
            float saltoTeleport=Mathf.Max(3f,deslocamentoNormal*4f+.5f);
            if (resetDaMoto != moto.ResetSequence || (amostraPiloto && (pos - ultimaPosicaoMoto).sqrMagnitude > saltoTeleport*saltoTeleport))
                LimparMolejo();
            resetDaMoto = moto.ResetSequence;
            ultimaPosicaoMoto = pos;
            Vector3 v = moto.BodyVelocity;
            if (!amostraPiloto) velocidadeRemota = v;
            // A rede chega a 20 Hz; elimina os degraus entre pacotes antes de derivar a aceleração.
            if (remote)
            {
                velocidadeRemota = Vector3.Lerp(velocidadeRemota, v, 1f - Mathf.Exp(-Time.fixedDeltaTime / 0.1f));
                v = velocidadeRemota;
            }
            if (UsaMolejoLegado)
            {
                Vector3 normal = Vector3.up;
                if (moto.Grounded && !amostraNoChao && Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down,
                    out var hit, 2f, ~(1 << 2), QueryTriggerInteraction.Ignore)) normal = hit.normal;
                molejo.Amostrar(v, moto.transform.rotation, moto.Grounded, normal, Time.fixedDeltaTime);
            }
            amostraNoChao = moto.Grounded;
            amostraPiloto = true;
        }

        void AtualizarMolejo(float dt)
        {
            if (moto == null || dt <= 0f) return;
            if (resetDaMoto != moto.ResetSequence)
            {
                LimparMolejo();
                resetDaMoto = moto.ResetSequence;
            }
            // Os alvos são calculados no espaço da moto; o solver do personagem resolve os ossos depois.
            float lean = moto.InclinacaoCurva, grau = Mathf.Max(0f, moto.Wheelie);
            if (!posePiloto) { ultimoRoll = lean; posePiloto = true; }
            rollVel = (lean - ultimoRoll) / dt;
            ultimoRoll = lean;
            comandoPeso = Mathf.Lerp(comandoPeso, Mathf.Abs(moto.Steering) > 0.01f ? 1f : 0f, dt * 20f);
            corpoNoGrau = Mathf.Lerp(corpoNoGrau, Mathf.Clamp01(grau / 15f), dt * 5f);
            grauPeso = Mathf.Lerp(grauPeso, Mathf.Clamp01(grau / 62f), dt * 5f);
            float lateral = contrapeso.Passo(lean, rollVel, moto.VelocidadeArfagemVisual, moto.Steering, corpoNoGrau, dt);
            float groundRoll = Mathf.Clamp(-lean / 40f,-1f,1f); // limite do rig, inclusive em raspadas laterais
            Vector3 hip = new Vector3(-groundRoll * 0.2f, -Mathf.Abs(groundRoll * 0.1f), 0f);
            hip.y -= grauPeso * 0.02f;
            hip.x -= Mathf.Clamp(lateral / 30f, -1f, 1f) * 0.07f * Mathf.Clamp01(grau / 5f);
            float k = Mathf.Clamp01(dt * 5f);
            quadrilCurva = Vector3.Lerp(quadrilCurva, hip, k);
            quadrilRoll = Mathf.Lerp(quadrilRoll, groundRoll * 20f * comandoPeso, k);
            float alvoTronco = groundRoll * 10f + moto.Steering * 16f * (1f - corpoNoGrau) + lateral;
            float corpoK = Mathf.Clamp01(dt * Mathf.Lerp(5f, 20f, corpoNoGrau));
            troncoRoll = Mathf.Lerp(troncoRoll, alvoTronco, corpoK);
            troncoRoll=Mathf.Clamp(troncoRoll,-32f,32f);
            peitoCurva = Mathf.Lerp(peitoCurva, 15f * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(groundRoll)), 1.5f) * (1f - corpoNoGrau), k);
            if (UsaMolejoLegado)
                molejo.Avancar(molejo.Entrada, dt, Mathf.Max(grauPeso, corpoNoGrau), !remote && chase != null && chase.FirstPerson);
            else PrepararCorpo(moto, false);
        }

        float DeltaPoseMolejo => PreviaMolejoAtiva ? Time.unscaledDeltaTime : Time.deltaTime;

        void AmostrarCorpo()
        {
            var host = pillionHost != null ? pillionHost : moto;
            bool garupa = pillionHost != null;
            if (host == null || model == null || state != State.Riding || host.Fallen)
            {
                if (motoAmostrada != null) LimparAmostragemCorporal();
                return;
            }

            float dt = Time.fixedDeltaTime;
            Vector3 posicao = host.PhysicsPosition;
            Vector3 velocidade = host.BodyVelocity;
            float lean = host.InclinacaoCurva;
            float suspensao = host.remote ? -host.MovimentoSuspensao
                : Mathf.Lerp(host.CompressaoFrente, host.CompressaoTras, garupa ? .75f : .55f);
            bool frente = host.ApoioFrenteMolejo, tras = host.ApoioTrasMolejo;
            bool apoiada = frente || tras || host.RabetaNoChao;
            Vector3 giro = host.GiroChassiMolejo;
            giro.x = -host.VelocidadeArfagemVisual;

            float salto = Mathf.Max(3f, velocidade.magnitude * dt * 4f + .5f);
            if (motoAmostrada != host || garupaAmostrada != garupa || resetCorporal != host.ResetSequence ||
                (posicao - posicaoCorporal).sqrMagnitude > salto * salto)
            {
                LimparAmostragemCorporal();
                motoAmostrada = host;
                garupaAmostrada = garupa;
                resetCorporal = host.ResetSequence;
                velocidadeAnterior = velocidade;
                giroAnterior = giro;
                leanAnterior = lean;
                suspensaoAnterior = suspensao;
                rodaFrenteAnterior = frente;
                rodaTrasAnterior = tras;
                posicaoCorporal = posicao;
                return;
            }
            posicaoCorporal = posicao;

            if (host.remote) velocidade = Vector3.Lerp(velocidadeAnterior, velocidade, 1f - Mathf.Exp(-dt / .065f));
            Vector3 dv = (velocidade - velocidadeAnterior) / dt;
            if (!apoiada) dv -= Physics.gravity;
            var inversa = Quaternion.Inverse(host.RotacaoChassiMolejo);
            Vector3 acel = Vector3.ClampMagnitude(inversa * dv, 44f);
            giro.z = -Mathf.Clamp(Mathf.DeltaAngle(leanAnterior, lean) / dt, -155f, 155f);
            Vector3 ang = Vector3.ClampMagnitude((giro - giroAnterior) / dt, 1200f);
            float filtro = 1f - Mathf.Exp(-dt / .065f);
            aceleracaoFiltrada = Vector3.Lerp(aceleracaoFiltrada, acel, filtro);
            giroFiltrado = Vector3.Lerp(giroFiltrado, giro, filtro);
            giroDerivado = Vector3.Lerp(giroDerivado, ang, filtro);

            bool tocou = (frente && !rodaFrenteAnterior) || (tras && !rodaTrasAnterior);
            float cursoPorSegundo = Mathf.Clamp((suspensao - suspensaoAnterior) / dt, 0f, 1.5f);
            float pouso = tocou ? Mathf.Clamp01(-velocidadeAnterior.y / 5f) : 0f;
            if (tocou && frente && !rodaFrenteAnterior)
                pouso = Mathf.Max(pouso, Mathf.Clamp01(-host.VelocidadeArfagemVisual / 95f) * .70f);
            impactoCorporal = Mathf.Max(impactoCorporal * Mathf.Exp(-dt / .13f),
                Mathf.Max(apoiada ? cursoPorSegundo * .64f : 0f, pouso * (tempoSemRodas > .12f ? 1.35f : .72f)));
            tempoSemRodas = apoiada ? 0f : tempoSemRodas + dt;
            velocidadeAnterior = velocidade;
            giroAnterior = giro;
            leanAnterior = lean;
            suspensaoAnterior = suspensao;
            rodaFrenteAnterior = frente;
            rodaTrasAnterior = tras;
            tempoCorporal += dt;

            float grau = Mathf.InverseLerp(5f, 42f, host.Wheelie);
            float curvaFechada = Mathf.InverseLerp(22f, 95f, Mathf.Abs(giroFiltrado.y));
            float quebrao = grau * Mathf.Clamp(giroFiltrado.z * .012f - host.Steering * .7f, -1f, 1f);
            var entrada = new MolejoCorporal.Entrada
            {
                acel = aceleracaoFiltrada, giro = giroFiltrado, acelAngular = giroDerivado,
                grau = grau, quebrao = quebrao,
                zerinho = curvaFechada * Mathf.InverseLerp(.45f, .85f, Mathf.Abs(host.Steering))
                    * (1f - Mathf.InverseLerp(24f, 58f, Mathf.Abs(host.SpeedKmh))),
                freio = Mathf.Max(host.FrontBrake, host.RearBrakeLever), acelerador = host.Throttle,
                impacto = impactoCorporal,
                secundario = .58f * Mathf.Sin(tempoCorporal * 1.83f) + .14f * Mathf.Sin(tempoCorporal * .93f),
                vibracao = host.EngineOn ? host.Rpm / Mathf.Max(1500f, host.RedlineRpm) * Mathf.Sin(tempoCorporal * 42f) : 0f
            };
            // O pacote novo transporta estímulos da moto, preservando uma simulação por ocupante.
            // A garupa local pode pilotar sua resposta sobre as amostras do condutor remoto.
            if (remote && net.temMolejo) AplicarAmostraRemota(ref entrada, net.entradaMolejo);
            else if (garupa && host.remote && pilotoDaGarupa != null && pilotoDaGarupa.moto == host && pilotoDaGarupa.net.temMolejo)
                AplicarAmostraRemota(ref entrada, pilotoDaGarupa.net.entradaMolejo);
            entradaCorporalAtual = entrada;
            desdePassoCorporal += dt;
            // O jogador local conserva a frequência da física. Ocupantes remotos distantes usam metade dela.
            // As entradas continuam sendo filtradas a cada passo de física.
            bool longe = remote && ReduzirDetalheDosDedos();
            if (longe && desdePassoCorporal < 1.5f * dt) return;
            corpo.Passo(entrada, PerfilOcupante(host, garupa), RespostaMoto(host.tipoModelo), garupa, desdePassoCorporal);
            intervaloCorporal = desdePassoCorporal;
            ultimoPassoCorporal = Time.fixedTime;
            desdePassoCorporal = 0f;
        }

        uint resetCorporal;
        Vector3 posicaoCorporal;

        static void AplicarAmostraRemota(ref MolejoCorporal.Entrada entrada, in MolejoCorporal.Entrada rede)
        {
            entrada.acel = rede.acel;
            entrada.giro = rede.giro;
            entrada.acelAngular = rede.acelAngular;
            entrada.grau = rede.grau;
            entrada.quebrao = rede.quebrao;
            entrada.zerinho = rede.zerinho;
            entrada.impacto = rede.impacto;
        }

        PerfilMolejo PerfilOcupante(MotoController host, bool garupa)
        {
            if (PreviaMolejoAtiva) return MolejoConfiguracoes.ObterPrevia(host.tipoModelo, garupa);
            if (remote) return net.temMolejo ? net.perfilMolejo : PerfilMolejo.ObterPredefinido(PerfilMolejo.Padrao);
            return MolejoConfiguracoes.Obter(host.tipoModelo, garupa);
        }

        // Ajustes da reação, separados das fichas geométricas e dos pontos de contato existentes.
        static float RespostaMoto(int tipo) => tipo switch
        {
            0 => 1.00f, // XJ6F
            3 => 1.03f, // CB500X
            4 => 1.08f, // Twister
            5 => .92f,  // S1000RR
            6 => .96f,  // Brutale
            7 => 1.10f, // Africa Twin
            8 => .94f,  // Streetfighter
            9 => 1.10f, // CG 160: leve, dois amortecedores curtos
            _ => 1f
        };

        void PrepararCorpo(MotoController host, bool garupa)
        {
            if (!PreviaMolejoAtiva)
            {
                interpolacaoCorporal = Mathf.Clamp01((Time.time - ultimoPassoCorporal) / Mathf.Max(Time.fixedDeltaTime, intervaloCorporal));
                return;
            }

            if (!MolejoConfiguracoes.TryPrevia(host.tipoModelo, garupa, out float t, out int cena)) return;
            acumuladorPrevia += Mathf.Min(Time.unscaledDeltaTime, .09f);
            const float passo = .01f;
            float onda = Mathf.Sin(t * (Mathf.PI * 2f / 6f));
            float alterna = Mathf.Sin(t * (Mathf.PI * 6f / 6f));
            float curva = Mathf.Sin((t - .3f) * 3.4f);
            float grau = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.15f, 5.85f, t));
            float impacto = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(2.7f, 3.35f, t));
            grau *= grau;
            impacto *= impacto;
            var entrada = new MolejoCorporal.Entrada
            {
                acel = cena switch
                {
                    0 => new Vector3(1.2f * alterna, 0f, 8f * onda),
                    1 => new Vector3(4f * curva * grau, .7f * onda, 2f * onda),
                    2 => new Vector3(0f, 12f * impacto, 1.2f * onda),
                    _ => new Vector3(5.5f * grau, 0f, 1.4f * onda)
                },
                grau = cena == 1 ? grau : 0f, quebrao = cena == 1 ? curva * grau : 0f,
                zerinho = cena == 3 ? grau : 0f,
                giro = cena == 1 ? new Vector3(5f * onda, 12f * curva, 35f * grau * Mathf.Cos((t - .3f) * 3.4f))
                    : cena == 3 ? new Vector3(0f, 70f * grau, 0f) : Vector3.zero,
                freio = Mathf.Max(0f, -onda), acelerador = Mathf.Max(0f, onda),
                impacto = cena == 2 ? impacto : 0f,
                secundario = onda, vibracao = .35f * Mathf.Sin(t * 42f)
            };
            var perfil = PerfilOcupante(host, garupa);
            while (acumuladorPrevia >= passo)
            {
                corpo.Passo(entrada, perfil, RespostaMoto(host.tipoModelo), garupa, passo);
                acumuladorPrevia -= passo;
            }
            interpolacaoCorporal = acumuladorPrevia / passo;
        }

        Vector3 AnguloCorporal(MolejoCorporal.Regiao regiao) => UsaMolejoLegado
            ? Vector3.zero : corpo.Angulo(regiao, interpolacaoCorporal);

        Vector3 DeslocamentoCorporal => corpo.Quadril(interpolacaoCorporal);

        void RodarCorpo(Transform osso, Transform referencia, MolejoCorporal.Regiao regiao, float intensidade = 1f)
        {
            if (osso != null && !UsaMolejoLegado)
                osso.rotation = MolejoCorporal.Rotacao(referencia.TransformDirection(AnguloCorporal(regiao)) * intensidade) * osso.rotation;
        }

        void RodarTronco(Transform osso, MolejoCorporal.Regiao regiao, Vector3 limite)
        {
            if (osso != null && !UsaMolejoLegado)
                osso.rotation = MolejoCorporal.Rotacao(pivot.TransformDirection(Vector3.Scale(limite, AnguloCorporal(regiao)))) * osso.rotation;
        }

        Vector3 PoloCotoveloCorporal(Transform referencia, float lado)
        {
            var ombro = AnguloCorporal(MolejoCorporal.Regiao.Ombro);
            var braco = AnguloCorporal(MolejoCorporal.Regiao.Braco);
            var cotovelo = AnguloCorporal(MolejoCorporal.Regiao.Cotovelo);
            return referencia.TransformDirection(new Vector3(lado * Mathf.Clamp(ombro.x * .005f + lado * braco.z * .003f, -.055f, .07f),
                Mathf.Clamp(cotovelo.x * .005f, -.065f, .065f), Mathf.Clamp((braco.x + cotovelo.y) * .005f, -.07f, .07f)));
        }
    }

    public partial class MotoController
    {
        internal bool ApoioFrenteMolejo => remote ? Grounded && Wheelie < 3f : contatoSusp[0] && Wheelie < 3f;
        internal bool ApoioTrasMolejo => remote ? Grounded && Wheelie > -3f : contatoSusp[1] && Wheelie > -3f;
        internal Quaternion RotacaoChassiMolejo => remote || rb == null ? transform.rotation : rb.rotation;
        internal Vector3 GiroChassiMolejo => Quaternion.Inverse(RotacaoChassiMolejo)
            * (remote || rb == null ? Vector3.up * (steer * Mathf.Min(70f, Mathf.Abs(forwardSpeed) * 6f))
                : rb.angularVelocity * Mathf.Rad2Deg);
    }
}
