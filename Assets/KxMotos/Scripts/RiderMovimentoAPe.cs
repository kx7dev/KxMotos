using UnityEngine;
using UnityEngine.Playables;

namespace KxMotos
{
    public partial class Rider
    {
        // Os valores são usados nos quatro bits altos do estado a pé da rede.
        enum FootAction : byte
        {
            Grounded, Jump, Fall, LandSoft, LandHard, Vault, Climb,
            TurnLeft90, TurnRight90, TurnLeft180, TurnRight180
        }

        const float FootGravity = 13f;
        const float FootJumpSpeed = 4.65f;
        const float FootStepHeight = 0.35f;
        const float FootSnapDistance = 0.22f;
        const float VaultDuration = 0.68f, ClimbDuration = 1.05f;
        // Tempos medidos nos clipes do Mixamo (30 fps), um pouco acelerados para o controle responder:
        // giro de 90° gravado em 0,93 s e de 180° em 1,6 s; pouso pesado em 1,53 s; pouso parado em 0,6 s.
        const float FootTurn90Duration = 0.62f, FootTurn180Duration = 1.0f;
        const float FootLandHardDuration = 1.2f;
        // pouso leve com o clipe de pouso (toque → em pé, 0,6 s gravados); quem salta andando ou correndo em
        // terreno plano emenda o toque direto nos passos, como gente de verdade (o clipe do salto já termina no toque)
        const float FootLandSoftDuration = 0.45f, FootLandFlowSpeed = 1.2f, FootLandFlowDrop = 1.0f;
        // Impulso do salto: agachar e empurrar o chão antes de sair (parado) ou na própria passada (correndo).
        const float FootJumpPrepStill = 0.15f, FootJumpPrepRunning = 0.04f;
        // Queda maior que isso (ou mais rápida) vira pouso pesado; correndo, aguenta mais antes de travar.
        const float FootHardDrop = 1.9f, FootHardDropRunning = 2.6f, FootHardSpeed = 6.2f;
        readonly RaycastHit[] footMotionHits = new RaycastHit[16];
        readonly Collider[] footMotionOverlaps = new Collider[12];
        FootAction footAction;
        float footActionPhase, footActionTime, footAirPeakY;
        bool footGrounded;
        float footTurnFrom, footTurnDelta, footTurnDuration;
        float footJumpPrep, footJumpTotal, footLandDuration;
        /// <summary>0 = salto parado, 1 = salto correndo (escolhe o clipe e o tempo de impulso).</summary>
        float saltoCorrida;
        bool saltoEspelho;
        // salto pedido andando/correndo: espera o empurrão do pé que está no chão (o clipe começa no empurrão)
        float saltoPendente = -1f;
        bool saltoPendenteEspelho;
        const float SaltoEsperaMaxima = 0.18f;
        // depois de tocar o chão, um apoio antes de saltar de novo (o salto anterior ainda está saindo no Animator)
        const float SaltoRecuperacao = 0.15f;
        float ultimoToque = -10f;
        float footTraverseSpeed;

        // Progresso do giro do corpo no próprio clipe (21 amostras do início ao fim do recorte importado).
        // O Rider gira o piloto exatamente nessa curva: o giro da raiz do clipe é descartado e os pés ficam plantados.
        static readonly float[] CurvaGiroE90 = { 0.000f, 0.060f, 0.121f, 0.176f, 0.222f, 0.261f, 0.299f, 0.336f, 0.367f, 0.398f, 0.436f, 0.488f, 0.551f, 0.619f, 0.695f, 0.796f, 0.875f, 0.933f, 0.974f, 0.994f, 1.000f };
        static readonly float[] CurvaGiroD90 = { 0.000f, 0.030f, 0.058f, 0.085f, 0.114f, 0.145f, 0.182f, 0.227f, 0.276f, 0.325f, 0.387f, 0.471f, 0.575f, 0.682f, 0.762f, 0.814f, 0.856f, 0.893f, 0.929f, 0.970f, 1.000f };
        static readonly float[] CurvaGiroE180 = { 0.000f, 0.034f, 0.072f, 0.113f, 0.158f, 0.206f, 0.259f, 0.315f, 0.373f, 0.434f, 0.497f, 0.559f, 0.620f, 0.680f, 0.736f, 0.790f, 0.839f, 0.885f, 0.927f, 0.965f, 1.000f };
        static readonly float[] CurvaGiroD180 = { 0.000f, 0.036f, 0.074f, 0.117f, 0.163f, 0.212f, 0.266f, 0.323f, 0.383f, 0.444f, 0.506f, 0.568f, 0.629f, 0.687f, 0.743f, 0.795f, 0.843f, 0.888f, 0.929f, 0.966f, 1.000f };

        static float Amostrar(float[] curva, float u)
        {
            float x = Mathf.Clamp01(u) * (curva.Length - 1);
            int a = Mathf.Min((int)x, curva.Length - 2);
            return Mathf.Lerp(curva[a], curva[a + 1], x - a);
        }

        float CurvaDoGiro(float u)
        {
            switch (footAction)
            {
                case FootAction.TurnLeft90: return Amostrar(CurvaGiroE90, u);
                case FootAction.TurnRight90: return Amostrar(CurvaGiroD90, u);
                case FootAction.TurnLeft180: return Amostrar(CurvaGiroE180, u);
                case FootAction.TurnRight180: return Amostrar(CurvaGiroD180, u);
                default: return Mathf.SmoothStep(0f, 1f, u);
            }
        }
        Vector3 footTraverseFrom, footTraverseTo;
        float footTraverseTop, footTraverseYaw;

        bool FootActionInAir => footAction == FootAction.Jump || footAction == FootAction.Fall;
        bool FootActionTraversal => footAction == FootAction.Vault || footAction == FootAction.Climb;
        bool FootActionTurn => footAction >= FootAction.TurnLeft90;
        /// <summary>Pousando (leve ou pesado): os pés ficam plantados enquanto as pernas amortecem e o corpo freia.</summary>
        bool PousoComPesPlantados => footAction == FootAction.LandHard || footAction == FootAction.LandSoft;

        public bool PodeInteragirAPe => state == State.Walking && !FootActionInAir && !FootActionTraversal;

        void ResetFootMotion()
        {
            SetFootAction(FootAction.Grounded);
            footGrounded = false;
            footAirPeakY = walker != null ? walker.position.y : 0f;
            vy = 0f;
        }

        void SetFootAction(FootAction next)
        {
            if (next != FootAction.Grounded) saltoPendente = -1f;
            footAction = next;
            footActionPhase = 0f;
            footActionTime = 0f;
            footJumpPrep = 0f;
        }

        bool TryFootTurn(float deltaYaw)
        {
            if (!footGrounded || walkSpeed > 0.35f || Mathf.Abs(deltaYaw) < 67f ||
                footAction != FootAction.Grounded) return false;
            bool halfTurn = Mathf.Abs(deltaYaw) >= 135f;
            bool rightTurn = deltaYaw > 0f;
            SetFootAction(halfTurn
                ? (rightTurn ? FootAction.TurnRight180 : FootAction.TurnLeft180)
                : (rightTurn ? FootAction.TurnRight90 : FootAction.TurnLeft90));
            footTurnFrom = walkYaw;
            footTurnDelta = deltaYaw;
            footTurnDuration = halfTurn ? FootTurn180Duration : FootTurn90Duration;
            return true;
        }

        // ---- curva andando/correndo
        float velGiro;   // graus/s

        /// <summary>
        /// Quanto o corpo vira neste quadro. O giro acelera e freia (as pernas precisam de um instante para mudar o rumo) e é
        /// limitado pela aderência: correndo mais rápido a curva abre. Antes ligava e desligava a até 360°/s num quadro.
        /// </summary>
        float PassoDoGiro(float delta, float dt)
        {
            float maximo = Mathf.Lerp(320f, 135f, Mathf.InverseLerp(1.2f, 6.2f, walkSpeed));
            float arranque = Mathf.Lerp(2600f, 1500f, Mathf.InverseLerp(1.2f, 6.2f, walkSpeed));
            if (FootActionInAir) { maximo *= 0.5f; arranque *= 0.5f; }
            float alvo = Mathf.Clamp(delta * 9f, -maximo, maximo);
            velGiro = Mathf.MoveTowards(velGiro, alvo, arranque * dt);
            float passo = velGiro * dt;
            if (Mathf.Abs(passo) >= Mathf.Abs(delta) && passo * delta >= 0f) { passo = delta; velGiro = 0f; }
            return passo;
        }

        // ---- tronco na curva, no arranque e na freada
        const float TroncoCurvaMaximo = 4f, TroncoArranqueMaximo = 4f, TroncoFreadaMaximo = 3f;
        float troncoCurva, velTroncoCurva, troncoArranque, velTroncoArranque;
        int quadroTronco;

        /// <summary>
        /// Só o tronco inclina, pouco e devagar, e a cabeça continua nivelada; bacia, pernas e pés ficam como no clipe.
        /// (Antes o corpo inteiro girava até 10° em volta dos pés a cada toque de lado: parecia que ia tombar.)
        /// </summary>
        void InclinarTroncoAPe(Quaternion rumo)
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            if (Time.frameCount - quadroTronco > 1) troncoCurva = velTroncoCurva = troncoArranque = velTroncoArranque = 0f;
            quadroTronco = Time.frameCount;
            bool chao = !FootActionInAir && !FootActionTraversal && !FootActionTurn && !PousoComPesPlantados;
            float paraFrente = strafing || !chao ? 0f : Mathf.Clamp01(Mathf.Cos(moveAngle * Mathf.Deg2Rad));
            // correção pequena de rumo não inclina; curva de verdade inclina em proporção à força lateral
            float lateral = animSpeed * yawRate * Mathf.Deg2Rad;
            lateral = Mathf.Sign(lateral) * Mathf.Max(0f, Mathf.Abs(lateral) - 1f);
            float curva = Mathf.Clamp(lateral * 0.9f, -TroncoCurvaMaximo, TroncoCurvaMaximo) * paraFrente;
            float arranque = Mathf.Clamp(accel * 1.1f, -TroncoFreadaMaximo, TroncoArranqueMaximo) * paraFrente;
            troncoCurva = Mathf.SmoothDamp(troncoCurva, curva, ref velTroncoCurva, 0.22f, Mathf.Infinity, dt);
            troncoArranque = Mathf.SmoothDamp(troncoArranque, arranque, ref velTroncoArranque, 0.16f, Mathf.Infinity, dt);
            if (Mathf.Abs(troncoCurva) + Mathf.Abs(troncoArranque) < 0.02f) return;

            Vector3 frente = rumo * Vector3.forward, direita = rumo * Vector3.right;
            Quaternion cabeca = head.rotation;
            Transform alto = spine3 != null ? spine3 : spine2;
            Inclinar(spine1); Inclinar(spine2); Inclinar(alto);
            void Inclinar(Transform osso)
            {
                if (osso == null) return;
                Rot(osso, troncoArranque / 3f, direita);
                Rot(osso, -troncoCurva / 3f, frente);
            }
            // os olhos ficam no horizonte: o pescoço desfaz quase toda a inclinação
            head.rotation = Quaternion.Slerp(head.rotation, cabeca, 0.8f);
        }

        void AdvanceFootTurn(float dt, ref float targetSpeed)
        {
            footActionTime += dt;
            footActionPhase = Mathf.Clamp01(footActionTime / footTurnDuration);
            walkYaw = footTurnFrom + footTurnDelta * CurvaDoGiro(footActionPhase);
            targetSpeed *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 1f, footActionPhase));
            if (footActionPhase >= 1f) SetFootAction(FootAction.Grounded);
        }

        bool IsFootSurface(Collider candidate)
        {
            if (candidate == null || candidate == cc || candidate.transform.IsChildOf(transform)) return false;
            return candidate.attachedRigidbody == null || candidate.attachedRigidbody.isKinematic;
        }

        bool ProbeFootGround(Vector3 at, float above, float below, out RaycastHit floor)
        {
            floor = default;
            float nearest = float.PositiveInfinity;
            float minUp = Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad);
            int hits = Physics.RaycastNonAlloc(at + Vector3.up * above, Vector3.down, footMotionHits,
                above + below, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = footMotionHits[i];
                if (hit.distance >= nearest || !IsFootSurface(hit.collider)) continue;
                nearest = hit.distance;
                floor = hit;
            }
            return floor.collider != null && floor.normal.y >= minUp;
        }

        bool FootJumpAvailable => footGrounded || (!FootActionInAir &&
            ProbeFootGround(walker.position, 0.10f, 0.08f, out _));

        /// <summary>
        /// Parado: salta na hora (com o agachamento do clipe). Andando ou correndo: espera o fim do apoio do pé que está
        /// no chão (até 0,18 s), que é onde a gente de verdade decola e onde o clipe do Mixamo começa.
        /// </summary>
        void PedirSalto()
        {
            if (footAction == FootAction.Jump || saltoPendente >= 0f) return;
            float recupera = ultimoToque + SaltoRecuperacao - Time.time;
            if (recupera > 0f && animatorAPe.IsValid())
            {
                // guarda o pedido: salta assim que o pé apoiar
                saltoPendente = recupera;
                saltoPendenteEspelho = EspelharSaltoAgora(gaitPhase, Mathf.InverseLerp(1.2f, 3.5f, walkSpeed));
                return;
            }
            if (walkSpeed < FootLandFlowSpeed || !animatorAPe.IsValid()) { StartFootJump(); return; }
            float k = Mathf.InverseLerp(1.2f, 3.5f, walkSpeed);
            Empurroes(k, out float empurraE, out float empurraD);
            float dE = Mathf.Repeat(empurraE - gaitPhase, 1f), dD = Mathf.Repeat(empurraD - gaitPhase, 1f);
            float ciclosPorSegundo = Mathf.Max(0.2f, animSpeed / (2f * PassoAtual(animSpeed)));
            bool esquerdo = dE <= dD;
            float espera = Mathf.Min(dE, dD) / ciclosPorSegundo;
            if (espera <= 0.02f || espera > SaltoEsperaMaxima)
            {
                // longe demais (passada lenta): salta já com o pé que está apoiado
                StartFootJump();
                return;
            }
            saltoPendente = espera;
            saltoPendenteEspelho = esquerdo;
        }

        /// <summary>
        /// O salto correndo do Mixamo decola com um pé e pousa com o outro (o do joelho que subiu). A passada recomeça
        /// no toque desse pé, para os passos continuarem do salto sem trocar as pernas.
        /// </summary>
        void EmendarPassadaNoToque()
        {
            // sem espelho: decola com o direito e pousa com o esquerdo (fase 0 = toque do esquerdo)
            gaitPhase = saltoEspelho ? 0.48f : 0f;
        }

        void AvancarSaltoPendente(float dt)
        {
            if (saltoPendente < 0f) return;
            if (!footGrounded || footAction != FootAction.Grounded) { saltoPendente = -1f; return; }
            saltoPendente -= dt;
            if (saltoPendente > 0f) return;
            saltoPendente = -1f;
            StartFootJump();
            saltoEspelho = walkSpeed >= FootLandFlowSpeed ? saltoPendenteEspelho : saltoEspelho;
        }

        void StartFootJump()
        {
            if (footAction == FootAction.Jump) return;   // já está no impulso
            SetFootAction(FootAction.Jump);
            saltoCorrida = Mathf.InverseLerp(1.2f, 3.5f, walkSpeed);
            saltoEspelho = EspelharSaltoAgora(gaitPhase, saltoCorrida);
            footJumpPrep = Mathf.Lerp(FootJumpPrepStill, FootJumpPrepRunning, saltoCorrida);
            // impulso + voo de ida e volta à mesma altura: a fase do salto cobre o clipe até tocar o chão
            footJumpTotal = footJumpPrep + 2f * FootJumpSpeed / FootGravity;
            footAirPeakY = walker.position.y;
        }

        /// <summary>Fração da fase do salto gasta no impulso, antes de sair do chão.</summary>
        float FracaoImpulsoSalto => footJumpTotal > 0f
            ? 1f - 2f * FootJumpSpeed / FootGravity / footJumpTotal
            : Mathf.Lerp(FootJumpPrepStill, FootJumpPrepRunning, saltoCorrida) / (Mathf.Lerp(FootJumpPrepStill, FootJumpPrepRunning, saltoCorrida) + 2f * FootJumpSpeed / FootGravity);

        void MoveFootBody(float dt, bool auto)
        {
            if (footAction == FootAction.Jump && footJumpPrep > 0f)
            {
                // impulso: o corpo ainda está apoiado; agacha e empurra o chão antes de sair
                footJumpPrep -= dt;
                footActionTime += dt;
                footActionPhase = Mathf.Clamp01(footActionTime / footJumpTotal);
                cc.stepOffset = FootStepHeight;
                cc.Move((planarVel + Vector3.down * 2f) * dt);
                if (footJumpPrep <= 0f)
                {
                    footJumpPrep = 0f;
                    footGrounded = false;
                    footAirPeakY = walker.position.y;
                    vy = FootJumpSpeed;
                }
                return;
            }

            bool airborne = FootActionInAir;
            cc.stepOffset = airborne || !footGrounded ? 0f : FootStepHeight;
            vy = footGrounded && !airborne ? -2f : Mathf.Max(-30f, vy - FootGravity * dt);
            CollisionFlags flags = cc.Move((planarVel + Vector3.up * vy) * dt);
            if ((flags & CollisionFlags.Above) != 0 && vy > 0f) vy = 0f;

            bool grounded = vy <= 0f && (flags & CollisionFlags.Below) != 0;
            // Descidas de degrau e rampa: alcance curto, insuficiente para puxar o piloto ao chão durante um salto.
            if (!grounded && vy <= 0f && !airborne && footGrounded &&
                ProbeFootGround(walker.position, 0.03f, FootSnapDistance, out var step))
            {
                float drop = walker.position.y - step.point.y;
                if (drop >= 0f)
                {
                    flags = cc.Move(Vector3.down * (drop + 0.02f));
                    grounded = (flags & CollisionFlags.Below) != 0;
                }
            }

            if (grounded)
            {
                if (airborne) ultimoToque = Time.time;
                if (airborne && !auto)
                {
                    float drop = footAirPeakY - walker.position.y;
                    float horizontal = Flat(planarVel).magnitude;
                    bool hard = -vy > FootHardSpeed + (horizontal > 3f ? 1.2f : 0f) ||
                        drop > (horizontal > 3f ? FootHardDropRunning : FootHardDrop);
                    bool emenda = !hard && horizontal >= FootLandFlowSpeed && drop < FootLandFlowDrop;
                    SetFootAction(hard ? FootAction.LandHard : emenda ? FootAction.Grounded : FootAction.LandSoft);
                    if (emenda) EmendarPassadaNoToque();
                    footLandDuration = hard ? FootLandHardDuration : FootLandSoftDuration;
                }
                else if (airborne) SetFootAction(FootAction.Grounded);
                else if (footAction == FootAction.LandSoft || footAction == FootAction.LandHard)
                {
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / Mathf.Max(0.05f, footLandDuration));
                    if (footActionPhase >= 1f) SetFootAction(FootAction.Grounded);
                }
                vy = -2f;
            }
            else
            {
                if (!airborne)
                {
                    if (footGrounded) footAirPeakY = walker.position.y;
                    if (footAirPeakY - walker.position.y > 0.12f || vy < -3f) SetFootAction(FootAction.Fall);
                }
                else if (footAction == FootAction.Jump)
                {
                    footAirPeakY = Mathf.Max(footAirPeakY, walker.position.y);
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / Mathf.Max(0.05f, footJumpTotal));
                    // o clipe do salto vai até tocar o chão; se o chão ficou mais baixo, segue caindo
                    if (footActionPhase >= 1f) SetFootAction(FootAction.Fall);
                }
                else
                {
                    footActionTime += dt;
                    footActionPhase = Mathf.Clamp01(footActionTime / 0.58f);
                }
            }
            footGrounded = grounded;
        }

        bool TryFootTraversal(Vector3 heading)
        {
            Vector3 start = walker.position;
            float radius = cc.radius;
            int hits = Physics.SphereCastNonAlloc(start + Vector3.up * 0.48f, 0.13f, heading,
                footMotionHits, radius + 0.58f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit face = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < hits; i++)
            {
                RaycastHit hit = footMotionHits[i];
                if (!IsFootSurface(hit.collider) || hit.distance >= nearest) continue;
                face = hit;
                nearest = hit.distance;
            }
            if (face.collider == null || Mathf.Abs(face.normal.y) > 0.28f || Vector3.Dot(-face.normal, heading) < 0.63f)
                return false;

            Vector3 edge = new Vector3(face.point.x, start.y, face.point.z);
            if (!ProbeFootGround(edge + heading * 0.14f, 1.68f, 0f, out var top) || top.collider != face.collider)
                return false;
            float wallHeight = top.point.y - start.y;
            if (wallHeight < 0.40f || wallHeight > 1.48f) return false;

            float apex = top.point.y + 0.12f;
            // Um obstáculo baixo e estreito permite cruzar e aterrissar no outro lado.
            // Pousa com folga do muro: a 0,64 m da borda o pé de trás do pouso ainda entrava na parede.
            if (wallHeight <= 0.92f)
                for (float depth = 0.84f; depth < 1.62f; depth += 0.20f)
                {
                    Vector3 beyond = edge + heading * depth;
                    if (!ProbeFootGround(beyond, 1.64f, 0.68f, out var landing) ||
                        top.point.y - landing.point.y < 0.27f || !ValidFootLanding(landing)) continue;
                    if (StartFootTraversal(FootAction.Vault, landing.point + Vector3.up * 0.04f, apex, heading)) return true;
                }

            // Degrau largo ou alto: o piloto precisa caber em pé e ter apoio suficiente no topo.
            Vector3 over = edge + heading * (radius + 0.19f);
            if (!ProbeFootGround(over, 1.64f, 0f, out var support) || support.collider != face.collider ||
                Mathf.Abs(support.point.y - top.point.y) > 0.14f || !ValidFootLanding(support)) return false;
            return StartFootTraversal(FootAction.Climb, support.point + Vector3.up * 0.04f, apex, heading);
        }

        bool ValidFootLanding(RaycastHit center)
        {
            // Testa a pegada à frente/atrás e aos lados antes de aceitar uma beirada estreita.
            float margin = cc.radius * 0.62f;
            Vector3 p = center.point;
            return HasFootprint(p + Vector3.forward * margin, p.y) && HasFootprint(p - Vector3.forward * margin, p.y) &&
                HasFootprint(p + Vector3.right * margin, p.y) && HasFootprint(p - Vector3.right * margin, p.y);
        }

        bool HasFootprint(Vector3 at, float floorY) => ProbeFootGround(at, 0.15f, 0.17f, out var sample) &&
            Mathf.Abs(sample.point.y - floorY) <= 0.13f;

        bool StartFootTraversal(FootAction action, Vector3 to, float apexY, Vector3 heading)
        {
            Vector3 from = walker.position;
            Vector3 raised = new Vector3(from.x, apexY, from.z);
            Vector3 across = new Vector3(to.x, apexY, to.z);
            if (!FootCapsuleClear(to) || !FootSweepClear(from, raised) || !FootSweepClear(raised, across) ||
                !FootSweepClear(across, to)) return false;

            SetFootAction(action);
            saltoEspelho = EspelharSaltoAgora(gaitPhase, Mathf.InverseLerp(1.2f, 3.5f, Flat(planarVel).magnitude));
            footTraverseFrom = from;
            footTraverseTo = to;
            footTraverseTop = apexY;
            footTraverseYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
            footTraverseSpeed = Flat(planarVel).magnitude;
            footGrounded = false;
            planarVel = Vector3.zero;
            walkSpeed = vy = 0f;
            return true;
        }

        void FootCapsule(Vector3 at, out Vector3 bottom, out Vector3 top, out float radius)
        {
            // O centro do raio sobe 1 cm para que um piso plano já em contato não bloqueie a sondagem.
            radius = cc.radius - 0.02f;
            Vector3 center = at + cc.center;
            float extent = cc.height * 0.5f - cc.radius;
            bottom = center - Vector3.up * extent;
            top = center + Vector3.up * extent;
        }

        bool FootSweepClear(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.001f) return true;
            FootCapsule(from, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, delta / distance,
                footMotionHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= footMotionHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (footMotionHits[i].collider != null && footMotionHits[i].collider != cc &&
                    !footMotionHits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }

        bool FootCapsuleClear(Vector3 at)
        {
            FootCapsule(at, out Vector3 bottom, out Vector3 top, out float radius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius, footMotionOverlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= footMotionOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (footMotionOverlaps[i] != null && footMotionOverlaps[i] != cc &&
                    !footMotionOverlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        void AdvanceFootTraversal(float dt)
        {
            bool climb = footAction == FootAction.Climb;
            footActionTime += dt;
            footActionPhase = Mathf.Clamp01(footActionTime / (climb ? ClimbDuration : VaultDuration));
            float liftUntil = climb ? 0.55f : 0.32f;
            float acrossUntil = climb ? 0.94f : 0.72f;
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(liftUntil, acrossUntil, footActionPhase));
            Vector3 next = Vector3.Lerp(footTraverseFrom, footTraverseTo, over);
            // a cápsula só sobe depois do impulso do salto no clipe (agachar e empurrar o chão)
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(climb ? ImpulsoEscalar : ImpulsoTranspor, liftUntil, footActionPhase));
            float settle = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(acrossUntil, 1f, footActionPhase));
            next.y = Mathf.Lerp(Mathf.Lerp(footTraverseFrom.y, footTraverseTop, lift), footTraverseTo.y, settle);
            walkYaw = Mathf.MoveTowardsAngle(walkYaw, footTraverseYaw, 420f * dt);
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
            cc.stepOffset = 0f;
            cc.Move(next - walker.position);

            if ((walker.position - next).sqrMagnitude > 0.10f * 0.10f)
            {
                // A trajetória deixa de ser válida se algo entrar nela depois do início.
                footAirPeakY = walker.position.y;
                SetFootAction(FootAction.Fall);
                return;
            }
            if (footActionPhase >= 1f)
            {
                cc.Move(Vector3.down * 0.10f);
                footGrounded = cc.isGrounded;
                footAirPeakY = walker.position.y;
                // muro baixo correndo: o salto do clipe termina no toque e emenda na corrida, com quase toda a velocidade;
                // devagar (ou escalando), pousa com os pés plantados e segue
                bool emenda = !climb && footGrounded && footTraverseSpeed >= FootLandFlowSpeed;
                ultimoToque = Time.time;
                SetFootAction(!footGrounded ? FootAction.Fall : climb || emenda ? FootAction.Grounded : FootAction.LandSoft);
                footLandDuration = FootLandSoftDuration;
                if (emenda)
                {
                    walkSpeed = animSpeed = footTraverseSpeed * 0.85f;
                    planarVel = Quaternion.Euler(0f, footTraverseYaw, 0f) * Vector3.forward * walkSpeed;
                    EmendarPassadaNoToque();
                }
            }
        }
    }
}
