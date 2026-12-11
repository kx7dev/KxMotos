using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace KxMotos
{
    /// <summary>
    /// Subir e descer da moto com as animações do pacote "Motorcycle Interaction Animset FREE" (AS_Mount_Left / AS_Dismount_Left).
    ///
    /// O clipe foi gravado numa moto só. Aqui ele dá o movimento (tronco, balanço, tempo) e a trajetória é levada para os pontos
    /// reais de cada moto: em pé ao lado dela, pé de apoio no chão, pé direito por cima da rabeta até a pedaleira, mãos na
    /// manopla e bacia no banco. A outra ponta é a própria pose de pilotagem parado (RidePose), então sentar e sair não têm emenda.
    /// </summary>
    public partial class Rider
    {
        public const string ParamFaseMontarAPe = "FaseMontar";
        public const string EstadoSubir = "MotoSubir", EstadoDescer = "MotoDescer";
        public const int AcaoSubir = 31, AcaoDescer = 32;
        static readonly int FaseMontarId = Animator.StringToHash(ParamFaseMontarAPe);

        // quadros do clipe (30 por segundo) onde cada contato começa e termina
        const float SubirQuadros = 40f, DescerQuadros = 45f;
        // começa já com os pés juntos (antes disso o clipe só sai de uma pose de pernas abertas) e acaba sentado
        const float SubirDe = 7f, SubirAte = 36f, DescerDe = 3f, DescerAte = 29f;
        const float SubirRitmo = 21f, DescerRitmo = 21.5f;        // quadros por segundo no jogo: um pouco mais calmo que o gravado
        const float SubirSenta = 1.15f, SubirAcomoda = 0.62f;   // s: quando a pose de pilotagem começa a entrar e quanto leva
        const float DescerSolta = 0.34f;                        // s: pilotagem → clipe
        static float TempoSubir => SubirSenta + SubirAcomoda;
        static float TempoDescer => DescerSolta * 0.5f + (DescerAte - DescerDe) / DescerRitmo;

        bool MontarAnimado => animatorAPe.IsValid() && rigPG2 && moto != null && temClipeMontar;
        bool temClipeMontar = true;
        float TempoTransicao => !MontarAnimado ? TransitionTime : state == State.Mounting ? TempoSubir : TempoDescer;

        /// <summary>
        /// Folgas de cada moto (m), achadas pelo KxTesteMontar -kxAjustar: a malha do piloto contra a malha da moto, subindo e
        /// descendo. lado = distância em pé; perna/recuo = pé direito mais alto / mais à frente ao passar (baú, bolsa, rabeta alta);
        /// quadril = bacia mais alta; maoD/maoFrente = mão direita solta mais alta / à frente; maoE = esquerda por fora da carenagem;
        /// joelho/joelhoE = joelho direito/esquerdo para fora; pisaFora/pisaFrente = onde o pé esquerdo pisa para sentar.
        /// </summary>
        public struct FichaMontar
        {
            public float lado, perna, recuo, quadril, maoD, maoFrente, maoE, joelho, pisaFora, pisaFrente, joelhoE;
            public FichaMontar(float lado, float perna, float recuo, float quadril, float maoD, float maoFrente, float maoE, float joelho, float pisaFora, float pisaFrente, float joelhoE)
            {
                this.lado = lado; this.perna = perna; this.recuo = recuo; this.quadril = quadril;
                this.maoD = maoD; this.maoFrente = maoFrente; this.maoE = maoE; this.joelho = joelho;
                this.pisaFora = pisaFora; this.pisaFrente = pisaFrente; this.joelhoE = joelhoE;
            }
        }
#if UNITY_EDITOR
        public static FichaMontar? FichaMontarTeste;
#endif
        public static FichaMontar FichaDeMontar(int tipo, bool subir)
        {
#if UNITY_EDITOR
            if (FichaMontarTeste.HasValue) return FichaMontarTeste.Value;
#endif
            return (tipo, subir) switch
            {
                //FICHAS
                (0, true) => new FichaMontar(-0.092f, 0.072f, 0f, 0.072f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),   // Yamaha XJ6F
                (3, true) => new FichaMontar(-0.22f, 0f, 0.42f, 0.062f, 0.13f, 0.1f, 0f, 0f, 0f, 0f, 0f),   // Honda CB500X
                (4, true) => new FichaMontar(-0.092f, 0.133f, 0.009f, 0.12f, 0.076f, 0f, 0f, 0f, 0f, 0f, 0f),   // Honda Twister 300
                (5, true) => new FichaMontar(-0.204f, 0.141f, -0.06f, 0f, 0.096f, 0f, 0.059f, 0f, 0f, 0f, 0f),   // BMW S1000 RR
                (6, true) => new FichaMontar(-0.11f, 0f, 0.023f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),   // MV Agusta Brutale 1000 Serie Oro
                (7, true) => new FichaMontar(-0.067f, 0.107f, 0.355f, 0.072f, 0.044f, 0f, 0.059f, -0.008f, 0.191f, 0f, 0f),   // Honda Africa Twin CRF1100L
                (8, true) => new FichaMontar(-0.211f, 0.203f, -0.06f, 0.12f, 0.074f, 0f, 0f, 0f, 0f, 0f, 0f),   // Ducati Streetfighter V4 S
                (9, true) => new FichaMontar(-0.124f, 0.037f, 0f, 0.03f, 0f, 0f, 0.06f, 0f, 0.03f, 0f, 0.10f),   // Honda CG 160 Fan 2025
                (0, false) => new FichaMontar(-0.156f, 0.095f, 0f, 0.048f, 0.06f, 0f, 0f, 0f, 0f, 0f, 0f),   // Yamaha XJ6F
                (3, false) => new FichaMontar(-0.205f, 0.18f, 0.215f, 0.12f, 0.12f, 0.14f, 0f, -0.002f, 0f, 0.023f, 0f),   // Honda CB500X
                (4, false) => new FichaMontar(-0.067f, 0.217f, -0.06f, 0.09f, 0.12f, 0.001f, 0f, 0f, 0f, 0f, 0f),   // Honda Twister 300
                (5, false) => new FichaMontar(-0.156f, 0.141f, -0.037f, 0.109f, 0.2f, 0.009f, 0.037f, 0f, 0f, 0f, 0f),   // BMW S1000 RR
                (6, false) => new FichaMontar(-0.089f, 0.022f, -0.014f, 0.018f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),   // MV Agusta Brutale 1000 Serie Oro
                (7, false) => new FichaMontar(-0.107f, 0.144f, 0.259f, 0.12f, 0.067f, 0f, 0.068f, 0.351f, 0.26f, 0.046f, 0f),   // Honda Africa Twin CRF1100L
                (8, false) => new FichaMontar(-0.22f, 0.07f, 0.179f, 0.12f, 0f, 0f, 0f, 0f, 0f, 0f, 0f),   // Ducati Streetfighter V4 S
                (9, false) => new FichaMontar(-0.22f, 0.08f, 0f, 0f, 0.136f, 0.096f, 0f, 0f, 0f, 0f, 0f),   // Honda CG 160 Fan 2025
                //FIM
                _ => new FichaMontar(-.06f, .06f, 0f, .02f, .04f, 0f, 0f, 0f, 0f, 0f, 0f),
            };
        }

        // ---- pontos do clipe no corpo deste personagem (referencial: chão embaixo da moto, frente da moto = +z)
        struct PontosClipe { public Vector3 bacia, peE, peD, maoE, maoD; }
        PontosClipe clipeSentado, clipeEmPe;
        bool clipeMedido;

        static float Curva01(float f, float a, float b) => Smooth(Mathf.Clamp01((f - a) / (b - a)));

        void PosarClipeMontar(bool subir, float quadro, Vector3 origem, Quaternion rumo)
        {
            if (Time.frameCount - ultimoQuadroAPe > 1 || clipeTocando != (subir ? 1 : 2))
            {
                animatorAPe.Play("Base Layer." + (subir ? EstadoSubir : EstadoDescer), 0, 0f);
                clipeTocando = subir ? 1 : 2;
            }
            ultimoQuadroAPe = Time.frameCount;
            animatorAPe.SetFloat(VelocidadeId, 0f);
            animatorAPe.SetInteger(AcaoId, subir ? AcaoSubir : AcaoDescer);
            animatorAPe.SetFloat(FaseMontarId, Mathf.Clamp01(quadro / (subir ? SubirQuadros : DescerQuadros)));
            graph.Evaluate(0f);
            // o grafo avalia no referencial do modelo: põe o modelo com a origem no chão, embaixo da moto
            model.SetPositionAndRotation(origem, rumo * modelLocal0);
        }
        int clipeTocando;
        /// <summary>Quanto a pose deste quadro já é a de pilotagem (1) ou a do clipe (0).</summary>
        float pilotandoAgora;
        /// <summary>Parado em cima desta moto o pé esquerdo alcança o chão (guardado enquanto pilota).</summary>
        bool peNoChaoParado, semApoioParado;

        PontosClipe LerPontos(Vector3 origem, Quaternion rumo)
        {
            Quaternion inv = Quaternion.Inverse(rumo);
            Vector3 L(Transform t) => inv * (t.position - origem);
            return new PontosClipe { bacia = L(pelvis), peE = L(footL), peD = L(footR), maoE = L(handL), maoD = L(handR) };
        }

        /// <summary>Uma vez, ao criar o piloto: mede no corpo dele onde o clipe senta, pisa e segura.</summary>
        void PrepararMontar()
        {
            if (!animatorAPe.IsValid() || !rigPG2) { temClipeMontar = false; return; }
            temClipeMontar = animatorAPe.HasState(0, Animator.StringToHash("Base Layer." + EstadoSubir));
            if (!temClipeMontar) return;
            Vector3 p = model.position; Quaternion r = model.rotation;
            bool ligado = anim.enabled; anim.enabled = true;
            MedirClipeMontar();
            anim.enabled = ligado;
            for (int i = 0; i < bones.Count; i++) { bones[i].localRotation = rest[i]; bones[i].localPosition = restPos[i]; }
            model.SetPositionAndRotation(p, r);
            ultimoQuadroAPe = -2; clipeTocando = 0;
        }

        void MedirClipeMontar()
        {
            if (clipeMedido) return;
            clipeMedido = true;
            PosarClipeMontar(true, SubirAte, Vector3.zero, Quaternion.identity);
            clipeSentado = LerPontos(Vector3.zero, Quaternion.identity);
            PosarClipeMontar(true, SubirDe, Vector3.zero, Quaternion.identity);
            clipeEmPe = LerPontos(Vector3.zero, Quaternion.identity);
        }

        /// <summary>Chão ao lado da moto, sem contar a própria moto nem o piloto.</summary>
        float ChaoAoLado(Vector3 p)
        {
            float baseY = moto.transform.position.y;
            int n = Physics.RaycastNonAlloc(new Vector3(p.x, baseY + 0.6f, p.z), Vector3.down, pisosAPe, 1.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float y = baseY, menor = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var h = pisosAPe[i];
                if (h.distance >= menor || h.normal.y < 0.6f || h.collider == cc) continue;
                Transform t = h.collider.transform;
                if (t.IsChildOf(moto.transform) || t.IsChildOf(transform) || (walker != null && t.IsChildOf(walker))) continue;
                menor = h.distance; y = h.point.y;
            }
            return y;
        }

        /// <summary>Onde o piloto fica em pé para subir (e onde termina de descer), no chão ao lado desta moto.</summary>
        Vector3 PontoEmPeMontar()
        {
            Vector3 d = DeslocamentoEmPe() + clipeEmPe.bacia;
            Vector3 p = moto.transform.position + BikeRight * d.x + BikeFwd * d.z;
            p.y = ChaoAoLado(p);
            return p;
        }

        /// <summary>Do referencial do clipe para esta moto, com o piloto ainda em pé: alinha o banco no comprimento e afasta do lado.</summary>
        Vector3 DeslocamentoEmPe() => new Vector3(FichaDeMontar(moto.tipoModelo, state != State.Dismounting).lado, 0f, HipPoint.z - clipeSentado.bacia.z);

        // ---- pose de pilotagem do quadro, guardada para misturar
        struct Alvo { public Vector3 p; public Quaternion r; }
        readonly List<Quaternion> pilotandoLocal = new List<Quaternion>();
        Vector3 eixoJoelhoMontaria, poloJoelhoMontaria;
        State estadoPoloMontaria;
        int quadroPoloMontaria = -2;

        static Alvo De(Transform t) => new Alvo { p = t.position, r = t.rotation };

        /// <summary>u = 0 pilotando, 1 em pé ao lado (a mesma linha do tempo nos dois sentidos, e na rede).</summary>
        void PoseMontar(float u, bool subir)
        {
            float quadro, pilota;
            if (subir)
            {
                float s = (1f - u) * TempoSubir;
                quadro = Mathf.Min(SubirAte, SubirDe + s * SubirRitmo);
                pilota = Curva01(s, SubirSenta, TempoSubir);
            }
            else
            {
                float s = u * TempoDescer;
                quadro = Mathf.Clamp(DescerDe + (s - DescerSolta * 0.5f) * DescerRitmo, DescerDe, DescerAte);
                pilota = 1f - Curva01(s, 0f, DescerSolta);
            }

            pilotandoAgora = pilota;

            // 1) pilotagem parada, nesta moto, com a inclinação do descanso deste quadro
            // sem apoio no chão quando, parado nesta moto, o pé já ficava na pedaleira: ele sobe quando a moto é erguida
            semApoioParado = !peNoChaoParado;
            RidePose(-1f);
            semApoioParado = false;
            Alvo baciaP = De(pelvis), peEP = De(footL), peDP = De(footR), maoEP = De(handL), maoDP = De(handR);
            if (pilota >= 1f) { moto.GuidaoSeguro = 1f; return; }
            pilotandoLocal.Clear();
            foreach (var b in bones) pilotandoLocal.Add(b.localRotation);
            bool apoiado = apoioParado > 0.5f;

            // 2) clipe, com a origem no chão embaixo da moto
            for (int i = 0; i < bones.Count; i++) { bones[i].localRotation = rest[i]; bones[i].localPosition = restPos[i]; }
            Quaternion rumo = Quaternion.LookRotation(BikeFwd, Vector3.up);
            Vector3 origem = moto.transform.position;
            FichaMontar ficha = FichaDeMontar(moto.tipoModelo, subir);
            // com alguém na garupa a perna passa dobrada na frente dele, por cima do tanque/banco
            foreach (var outro in ativos)
                if (outro != null && outro.pillionHost == moto && outro.gameObject.activeInHierarchy)
                { ficha.perna = Mathf.Max(ficha.perna, .16f); ficha.recuo = Mathf.Max(ficha.recuo, subir ? .30f : .23f); ficha.quadril = Mathf.Max(ficha.quadril, .12f); }
            Vector3 emPe = DeslocamentoEmPe();
            origem.y = ChaoAoLado(origem + rumo * (emPe + clipeEmPe.bacia));
            PosarClipeMontar(subir, quadro, origem, rumo);
            Alvo bacia = De(pelvis), peE = De(footL), peD = De(footR), maoE = De(handL), maoD = De(handR);

            // quanto cada parte já está na moto (0 em pé ao lado, 1 no lugar de pilotar)
            float noBanco, pisou, naPedaleira, seguraE, seguraD, passando, soltaD, relaxa;
            if (subir)
            {
                noBanco = Curva01(quadro, 15f, 30f); pisou = Curva01(quadro, 23.5f, 29.5f); naPedaleira = Curva01(quadro, 13f, 30f);
                seguraE = Curva01(quadro, 11f, 19f); seguraD = Curva01(quadro, 17f, 25f);
                passando = Curva01(quadro, 10f, 19.5f) * (1f - Curva01(quadro, 23.5f, 31f));
                soltaD = Curva01(quadro, 7f, 11f) * (1f - seguraD);
                relaxa = 1f - Curva01(quadro, 7f, 12f);
            }
            else
            {
                noBanco = 1f - Curva01(quadro, 8f, 21f); pisou = 1f - Curva01(quadro, 3.5f, 8.5f); naPedaleira = 1f - Curva01(quadro, 7f, 24f);
                seguraE = 1f - Curva01(quadro, 16f, 24f); seguraD = 1f - Curva01(quadro, 11f, 18f);
                passando = Curva01(quadro, 5.5f, 13f) * (1f - Curva01(quadro, 16.5f, 26f));
                soltaD = (1f - seguraD) * (1f - Curva01(quadro, 24f, 29f));
                relaxa = Curva01(quadro, 21f, 28.5f);
            }

            // 3) trajetórias levadas para esta moto
            Vector3 Mundo(Vector3 local) => rumo * local;
            Vector3 dEmPe = Mundo(emPe);
            Vector3 dBanco = baciaP.p - (origem + Mundo(clipeSentado.bacia));
            Vector3 dPedal = peDP.p - (origem + Mundo(clipeSentado.peD));
            Vector3 dBacia = Vector3.Lerp(dEmPe, dBanco, noBanco);
            Vector3 alvoBacia = bacia.p + dBacia + Vector3.up * (ficha.quadril * passando);

            // pé esquerdo: pisa no chão mais perto da moto; se a perna alcança o chão sentado, é o mesmo ponto em que ele fica parado
            Vector3 dPisada = apoiado ? Vector3.ProjectOnPlane(peEP.p - (origem + Mundo(clipeSentado.peE)), Vector3.up) : Mundo(new Vector3(.04f, 0f, emPe.z));
            dPisada += Mundo(new Vector3(-ficha.pisaFora, 0f, ficha.pisaFrente)) * (apoiado ? 1f - pilota : 1f);
            Vector3 alvoPeE = peE.p + Vector3.Lerp(dEmPe, dPisada, pisou);
            Vector3 alvoPeD = peD.p + Vector3.Lerp(dEmPe, dPedal, naPedaleira) + (Vector3.up * ficha.perna + BikeFwd * ficha.recuo) * passando;

            // 4) mistura com a pilotagem (sentando ou saindo) e fecha as pontas com IK
            for (int i = 0; i < bones.Count; i++)
            {
                Transform b = bones[i];
                if (b == pelvis) continue;
                if (pilota > 0f) b.localRotation = Quaternion.Slerp(b.localRotation, pilotandoLocal[i], pilota);
            }
            pelvis.SetPositionAndRotation(Vector3.Lerp(alvoBacia, baciaP.p, pilota), Quaternion.Slerp(bacia.r, baciaP.r, pilota));

            // o braço alcança a manopla daqui? Guidão baixo e longe (esportivas): a mão solta antes de esticar demais
            float vaiSegurar = seguraE;
            seguraE *= Alcance(upL, loL, handL, maoEP.p, pilota); seguraD *= Alcance(upR, loR, handR, maoDP.p, pilota);
            for (int i = 0; i < bones.Count; i++)
            {
                Transform b = bones[i];
                float w = b != handL && b.IsChildOf(handL) ? seguraE : b != handR && b.IsChildOf(handR) ? seguraD : 0f;
                if (w > pilota) b.localRotation = Quaternion.Slerp(b.localRotation, pilotandoLocal[i], Mathf.InverseLerp(pilota, 1f, w));
            }
            // mãos: soltas acompanham o corpo; presas ficam na manopla
            float altoE = 4f * seguraE * (1f - seguraE), altoD = Mathf.Max(4f * seguraD * (1f - seguraD), soltaD);
            Vector3 alvoMaoE = Vector3.Lerp(maoE.p + dBacia, maoEP.p, seguraE) + (Vector3.up - BikeRight) * (ficha.maoE * .707f * altoE);
            Vector3 alvoMaoD = Vector3.Lerp(maoD.p + dBacia, maoDP.p, seguraD) + (Vector3.up * ficha.maoD + BikeFwd * ficha.maoFrente) * altoD;
            // em pé, os braços ficam soltos ao lado do corpo (o clipe ainda está com eles abertos por cima da moto)
            Vector3 soltoMao = alvoBacia + Mundo(new Vector3(0f, -.05f, .05f));
            alvoMaoE = Vector3.Lerp(alvoMaoE, soltoMao - BikeRight * .31f, relaxa);
            alvoMaoD = Vector3.Lerp(alvoMaoD, soltoMao + BikeRight * .25f, relaxa);
            // quem segura o guidão endireita a direção; no descanso ele fica virado para a esquerda, prensando a mão no tanque
            moto.GuidaoSeguro = Mathf.Max(vaiSegurar, pilota);
            Quaternion rMaoE = Quaternion.Slerp(maoE.r, maoEP.r, seguraE), rMaoD = Quaternion.Slerp(maoD.r, maoDP.r, seguraD);


            Quaternion rPeE = Quaternion.Slerp(peE.r, peEP.r, Mathf.Max(pilota, apoiado ? pisou : 0f)), rPeD = Quaternion.Slerp(peD.r, peDP.r, Mathf.Max(pilota, naPedaleira * naPedaleira));
            alvoPeE = SolaNoChao(calcadoL, alvoPeE, rPeE, pilota < 0.5f || apoiado ? 1f : 0f);
            alvoPeD = SolaNoChao(calcadoR, alvoPeD, rPeD, 0f);
            // indo do chão para a pedaleira o pé sobe e passa por fora dela
            float troca = apoiado ? 0f : Mathf.Sin(pilota * Mathf.PI);
            alvoPeE = Vector3.Lerp(alvoPeE, peEP.p, pilota) + (Vector3.up * .05f - BikeRight * .06f) * troca;
            alvoPeD = Vector3.Lerp(alvoPeD, peDP.p, pilota);
            MembroNatural(thighL, calfL, footL, alvoPeE, frenteCanelaL, -ficha.joelhoE * pisou * (1f - pilota)); footL.rotation = rPeE;
            // passando por cima do banco a perna vai bem dobrada: o pé não chega a menos de 40 cm do quadril e o joelho tem rumo
            // certo (para a direita e para a frente, como no clipe), senão ele trocava de lado num quadro
            Vector3 doQuadril = alvoPeD - thighR.position;
            float perto = doQuadril.magnitude;
            if (perto < .40f) alvoPeD = thighR.position + doQuadril / Mathf.Max(.01f, perto) * Mathf.Lerp(perto, .40f, 1f - pilota);
            MembroNatural(thighR, calfR, footR, alvoPeD, frenteCanelaR, ficha.joelho * passando,
                passando * (1f - pilota), BikeRight * .75f + BikeFwd * .62f + Vector3.up * .22f);
            footR.rotation = rPeD;
            MembroNatural(upL, loL, handL, Vector3.Lerp(alvoMaoE, maoEP.p, pilota), Vector3.zero, 0f);
            handL.rotation = Quaternion.Slerp(Quaternion.Slerp(rMaoE, maoEP.r, pilota), handL.rotation, relaxa);
            MembroNatural(upR, loR, handR, Vector3.Lerp(alvoMaoD, maoDP.p, pilota), Vector3.zero, 0f);
            handR.rotation = Quaternion.Slerp(Quaternion.Slerp(rMaoD, maoDP.r, pilota), handR.rotation, relaxa);
        }

        static float Alcance(Transform ombro, Transform cotovelo, Transform mao, Vector3 alvo, float pilota)
        {
            float braco = (cotovelo.position - ombro.position).magnitude + (mao.position - cotovelo.position).magnitude;
            float d = (alvo - ombro.position).magnitude / Mathf.Max(.1f, braco);
            return Mathf.Max(pilota, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.97f, 1.20f, d)));
        }

        /// <summary>Sola nunca abaixo do chão; com "encosta" em 1 e o pé baixo, ela assenta nele.</summary>
        Vector3 SolaNoChao(Calcado calcado, Vector3 tornozelo, Quaternion rotacao, float encosta)
        {
            if (calcado == null) return tornozelo;
            float baixo = PontoBaixoCalcado(calcado, tornozelo, rotacao, new Vector3(0f, ChaoAoLado(tornozelo), 0f), Vector3.up);
            float perto = encosta * (1f - Mathf.InverseLerp(0.02f, 0.06f, baixo));
            tornozelo.y += baixo < 0.003f ? 0.003f - baixo : (0.003f - baixo) * perto;
            return tornozelo;
        }

        /// <summary>IK de dois ossos que mantém o lado para onde a pose já dobra.</summary>
        void MembroNatural(Transform a, Transform b, Transform c, Vector3 alvo, Vector3 frenteLocal, float paraFora, float fixo = 0f, Vector3 rumoFixo = default)
        {
            Vector3 linha = (c.position - a.position).normalized;
            Vector3 rumo = Vector3.ProjectOnPlane(b.position - a.position, linha);
            if (frenteLocal != Vector3.zero) rumo += Vector3.ProjectOnPlane(b.rotation * frenteLocal, linha) * 0.03f;
            if (paraFora != 0f) rumo += BikeRight * paraFora;
            Vector3 eixoAlvo = (alvo - a.position).normalized;
            rumo = Quaternion.FromToRotation(linha, eixoAlvo) * rumo;
            if (fixo > 0f) rumo = Vector3.Slerp(rumo.normalized, rumoFixo.normalized, fixo);
            if (a == thighR && !UsaMolejoLegado) rumo = ContinuarPoloMontaria(eixoAlvo, rumo);
            TwoBone(a, b, c, alvo, a.position + rumo);
        }

        Vector3 ContinuarPoloMontaria(Vector3 eixo, Vector3 desejado)
        {
            if (eixo.sqrMagnitude < .5f) return desejado;
            Vector3 projecao = Vector3.ProjectOnPlane(desejado, eixo);
            bool anteriorValido = estadoPoloMontaria == state && Time.frameCount - quadroPoloMontaria <= 1
                && poloJoelhoMontaria.sqrMagnitude > .5f;
            if (anteriorValido)
            {
                Vector3 anterior = Quaternion.FromToRotation(eixoJoelhoMontaria, eixo) * poloJoelhoMontaria;
                // Perto da singularidade do IK, o hint do clipe pode cruzar o eixo quadril–pé.
                // Transporta o plano anterior antes de seguir a direção nova, mantendo o tornozelo no alvo.
                float limite = 570f * Time.deltaTime;
                float giro = projecao.sqrMagnitude > 1e-5f ? Vector3.SignedAngle(anterior, projecao, eixo) : 0f;
                projecao = Quaternion.AngleAxis(Mathf.Clamp(giro, -limite, limite), eixo) * anterior;
            }
            poloJoelhoMontaria = projecao.normalized;
            eixoJoelhoMontaria = eixo;
            estadoPoloMontaria = state;
            quadroPoloMontaria = Time.frameCount;
            return projecao;
        }
    }
}
