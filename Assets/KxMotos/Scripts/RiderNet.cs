using UnityEngine;

namespace KxMotos
{
    /// <summary>O que o piloto manda pela internet no modo online.</summary>
    public struct RiderNet
    {
        // O nibble alto era reservado na v5; zero mantém a marcha estimada do pacote antigo.
        internal const byte GroundGaitCode = 15;
        public byte state;       // montado, descendo, andando, caído...
        public float phase;      // fase do estado, da ação a pé ou do ciclo da passada
        public Vector3 walkPos;  // corpo a pé
        public float walkYaw, animSpeed, moveAngle, footDrag;
        public byte flags;       // bits 0–3: lado/strafe/queda/re; bits 4–7: ação a pé ou GroundGaitCode
        public bool temMolejo;
        public MolejoCorporal.Entrada entradaMolejo;
        public PerfilMolejo perfilMolejo;

        internal byte FootCode => (byte)(flags >> 4);
        internal void SetFootCode(byte code) => flags = (byte)((flags & 0x0F) | (code << 4));
    }

    /// <summary>
    /// Piloto de um amigo (modo online). Usa o mesmo personagem, as mesmas poses e as mesmas animações
    /// do piloto do jogador, mas o estado (montado, descendo, andando, caído...) vem pela rede.
    /// A queda usa o corpo com física (ragdoll) aqui mesmo, com a velocidade que a moto dele tinha.
    /// </summary>
    public partial class Rider
    {
        [System.NonSerialized] public bool remote;
        bool thrownBack;
        RiderNet net;
        bool hasNet;
        bool hasRemoteGaitPhase;

        static bool IsWalkState(State s) => s == State.Walking || s == State.Approaching;

        public static Rider CreateRemote(Transform leanPivot, MotoController moto)
            => CriarOcupante(leanPivot, moto, true);

        public void WriteNet(ref RiderNet s)
        {
            s.state = (byte)state;
            s.phase = state == State.GettingUp ? gt : state == State.PickingUp ? pt : state==State.Riding?revPhase:tl;
            s.walkPos = walker != null ? walker.position : transform.position;
            s.walkYaw = walkYaw;
            s.animSpeed = animSpeed;
            s.moveAngle = moveAngle;
            s.footDrag = footDrag;
            byte f = 0;
            if (pickSide > 0f) f |= 1;
            if (strafing) f |= 2;
            if (thrownBack) f |= 4;
            if(moto!=null&&(moto.PreparandoRe||moto.Reversing))f|=8;
            s.flags = f;
            var host = pillionHost != null ? pillionHost : moto;
            s.temMolejo = state == State.Riding && host != null && host == motoAmostrada && !host.Fallen;
            if (s.temMolejo)
            {
                s.entradaMolejo = entradaCorporalAtual;
                s.perfilMolejo = MolejoConfiguracoes.Obter(host.tipoModelo, pillionHost != null);
            }
            if (!IsWalkState(state) || pillionHost != null) return;

            bool groundGait = footAction == FootAction.Grounded;
            s.SetFootCode(groundGait ? RiderNet.GroundGaitCode : (byte)footAction);
            s.phase = groundGait ? gaitPhase : footActionPhase;
        }

        public void ReadNet(in RiderNet s)
        {
            if(!float.IsFinite(s.phase)||!float.IsFinite(s.walkPos.x)||!float.IsFinite(s.walkPos.y)||!float.IsFinite(s.walkPos.z)||!float.IsFinite(s.walkYaw)||!float.IsFinite(s.animSpeed)||!float.IsFinite(s.moveAngle)||!float.IsFinite(s.footDrag))return;
            net = s;
            net.phase=Mathf.Clamp01(net.phase);net.footDrag=Mathf.Clamp01(net.footDrag);
            hasNet = true;
        }

        void RemoteUpdate(float dt)
        {
            if (model == null || moto == null || walker == null || !hasNet) return;
            if (net.state > (byte)State.PickingUp) return;
            var target = (State)net.state;
            if (target != state) RemoteEnter(target);

            switch (state)
            {
                case State.Riding:
                    footDrag = Mathf.MoveTowards(footDrag, net.footDrag, dt * 6f);
                    if((net.flags&8)!=0&&reAnterior)revPhase=Mathf.Repeat(revPhase+Mathf.DeltaAngle(revPhase*360f,net.phase*360f)/360f*(1f-Mathf.Exp(-8f*dt)),1f);
                    break;
                case State.Dismounting:
                case State.Mounting:
                    AvancarTransicao(Mathf.Clamp01(net.phase));
                    break;
                case State.GettingUp:
                    gt = Mathf.Clamp01(net.phase);
                    break;
                case State.PickingUp:
                    pt = Mathf.Clamp01(net.phase);
                    pickSide = (net.flags & 1) != 0 ? 1f : -1f;
                    FollowNetWalker(dt);
                    break;
                case State.Walking:
                case State.Approaching:
                    float prevYaw = walkYaw;
                    FollowNetWalker(dt);
                    yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(prevYaw, walkYaw) / Mathf.Max(dt, 1e-4f), 1f - Mathf.Exp(-5f * dt));
                    animSpeed = Mathf.Max(0f, net.animSpeed);
                    walkSpeed = animSpeed;
                    moveAngle = net.moveAngle;
                    strafing = (net.flags & 2) != 0;
                    FollowNetFootMotion(dt);
                    breath += dt;
                    break;
                case State.Thrown:
                    thrownTime += dt;
                    walker.position = new Vector3(pelvis.position.x, GroundY(pelvis.position, pelvis.position.y - 0.9f), pelvis.position.z);
                    break;
            }
        }

        void FollowNetFootMotion(float dt)
        {
            byte code = net.FootCode;
            bool action = code > 0 && code <= (byte)FootAction.TurnRight180;
            footAction = action ? (FootAction)code : FootAction.Grounded;
            footActionPhase = action ? net.phase : 0f;

            float gaitRate = animSpeed / (2f * PassoAtual(animSpeed));
            if (code == RiderNet.GroundGaitCode)
            {
                if (!hasRemoteGaitPhase) gaitPhase = Mathf.Repeat(net.phase, 1f);
                else
                {
                    float delta = Mathf.DeltaAngle(gaitPhase * 360f, net.phase * 360f) / 360f;
                    float advance = Mathf.Clamp(delta, 0f, Mathf.Max(.65f, gaitRate * 2f) * dt);
                    gaitPhase = Mathf.Repeat(gaitPhase + advance, 1f);
                }
                hasRemoteGaitPhase = true;
            }
            else
            {
                gaitPhase = Mathf.Repeat(gaitPhase + gaitRate * dt, 1f);
                hasRemoteGaitPhase = false;
            }
        }

        /// <summary>Corpo a pé vai para onde o amigo está (teleporta se ficou muito longe).</summary>
        void FollowNetWalker(float dt)
        {
            Vector3 to = net.walkPos - walker.position;
            float k = 1f - Mathf.Exp(-14f * dt);
            walker.position = to.sqrMagnitude > 25f ? net.walkPos : walker.position + to * k;
            walkYaw = Mathf.LerpAngle(walkYaw, net.walkYaw, k);
            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
        }

        void RemoteEnter(State target)
        {
            State from = state;
            if (cc != null) cc.enabled = false;   // o corpo do amigo não colide: só repete a posição dele
            if (IsWalkState(from) != IsWalkState(target))
            {
                ResetFootMotion();
                hasRemoteGaitPhase = false;
            }

            if (target == State.Thrown)
            {
                if (from != State.Riding)
                {
                    SetRagdoll(false, Vector3.zero);
                    AttachToBike();
                    SetState(State.Riding);
                }
                Throw((net.flags & 4) != 0);
                return;
            }

            if (from == State.Thrown)
            {
                // terminou de cair: levanta de onde o corpo parou aqui
                if (target == State.GettingUp) { BeginGetUp(); return; }
                SetRagdoll(false, Vector3.zero);
            }

            switch (target)
            {
                case State.Riding:
                case State.Dismounting:
                case State.Mounting:
                    AttachToBike();
                    if (target == State.Riding) { tl = 0f; footDrag = 0f; }
                    else tl = Mathf.Clamp01(net.phase);
                    SetState(target);
                    break;

                case State.GettingUp:
                    // entrou na sala com o amigo já caído: levanta de onde está
                    BeginGetUp();
                    break;

                case State.Walking:
                case State.Approaching:
                    if (from != State.Walking && from != State.Approaching)
                    {
                        if (from != State.GettingUp || (net.walkPos - walker.position).sqrMagnitude > 2.25f)
                        {
                            walker.position = net.walkPos;
                            walkYaw = net.walkYaw;
                            walker.rotation = Quaternion.Euler(0f, walkYaw, 0f);
                        }
                        walkSpeed = animSpeed = 0f; planarVel = Vector3.zero; moveAngle = 0f; gaitPhase = 0f; yawRate = 0f;
                    }
                    SetState(target);
                    break;

                case State.PickingUp:
                    pickSide = (net.flags & 1) != 0 ? 1f : -1f;
                    pt = Mathf.Clamp01(net.phase);
                    walker.position = net.walkPos;
                    SetState(target);
                    break;
            }
        }
    }
}
