using UnityEngine;

namespace KxMotos
{
    /// <summary>O que o piloto manda pela internet no modo online.</summary>
    public struct RiderNet
    {
        public byte state;       // montado, descendo, andando, caído...
        public float phase;      // andamento da animação do estado (descer/subir, levantar, levantar a moto)
        public Vector3 walkPos;  // corpo a pé
        public float walkYaw, animSpeed, moveAngle, footDrag;
        public byte flags;       // 1 levantando pela direita · 2 andando de lado · 4 caiu para trás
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

        public static Rider CreateRemote(Transform leanPivot, MotoController moto)
        {
            var prefab = Resources.Load<GameObject>("Piloto/source/Mozo_x");
            if (prefab == null)
            {
                var all = Resources.LoadAll<GameObject>("Piloto");
                if (all != null && all.Length > 0) prefab = all[0];
            }
            if (prefab == null) return null;

            var go = new GameObject("PilotoAmigo");
            go.transform.SetParent(leanPivot, false);
            var r = go.AddComponent<Rider>();
            r.remote = true;
            if (!r.Setup(prefab, leanPivot, moto)) { Destroy(go); return null; }
            return r;
        }

        public void WriteNet(ref RiderNet s)
        {
            s.state = (byte)state;
            s.phase = state == State.GettingUp ? gt : state == State.PickingUp ? pt : tl;
            s.walkPos = walker != null ? walker.position : transform.position;
            s.walkYaw = walkYaw;
            s.animSpeed = animSpeed;
            s.moveAngle = moveAngle;
            s.footDrag = footDrag;
            byte f = 0;
            if (pickSide > 0f) f |= 1;
            if (strafing) f |= 2;
            if (thrownBack) f |= 4;
            s.flags = f;
        }

        public void ReadNet(in RiderNet s)
        {
            net = s;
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
                    break;
                case State.Dismounting:
                case State.Mounting:
                    tl = Mathf.Clamp01(net.phase);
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
                    gaitPhase = Mathf.Repeat(gaitPhase + animSpeed / (2f * StepLength(animSpeed)) * dt, 1f);
                    breath += dt;
                    break;
                case State.Thrown:
                    thrownTime += dt;
                    walker.position = new Vector3(pelvis.position.x, GroundY(pelvis.position, pelvis.position.y - 0.9f), pelvis.position.z);
                    break;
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
