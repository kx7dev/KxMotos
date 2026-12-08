using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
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
            quadrilCurva = Vector3.zero;
            quadrilRoll = troncoRoll = peitoCurva = comandoPeso = corpoNoGrau = grauPeso = ultimoRoll = rollVel = 0f;
            amostraPiloto = posePiloto = amostraNoChao = encaixePronto = false;
            encaixeTronco = 0f;
            basculaPelve = 0f;   // montar, descer ou reset: a báscula da pelve recomeça (RiderErgonomia)
            olharArf=olharRoll=olharYaw=0f;
            dynLean = dynBody = dynWheelie = 0f;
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
            if (pillionHost != null)
            {
                if (resetGarupa != pillionHost.ResetSequence)
                {
                    resetGarupa = pillionHost.ResetSequence;
                    molejoGarupa.Reset();
                    poseGarupaPronta = false;
                }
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
            Vector3 normal = Vector3.up;
            if (moto.Grounded && !amostraNoChao && Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down,
                out var hit, 2f, ~(1 << 2), QueryTriggerInteraction.Ignore)) normal = hit.normal;
            molejo.Amostrar(v, moto.transform.rotation, moto.Grounded, normal, Time.fixedDeltaTime);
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
            float lean = moto.Lean, grau = Mathf.Max(0f, moto.Wheelie);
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
            molejo.Avancar(molejo.Entrada, dt, Mathf.Max(grauPeso, corpoNoGrau), !remote && chase != null && chase.FirstPerson);
        }
    }
}
