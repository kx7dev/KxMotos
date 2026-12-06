using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Garupa (passageiro): um segundo piloto sentado no banco de trás da moto de um amigo, no modo online.
    /// É o mesmo personagem do Rider, só que sentado atrás do piloto, segurando na alça e com os pés nas
    /// pedaleiras traseiras. Quem decide se alguém está de garupa (e em qual moto) é o KxOnline, pela rede.
    /// O corpo NÃO vira filho da moto do amigo: a pose posiciona o modelo no mundo a cada quadro em relação
    /// ao leanPivot do host, então se o amigo trocar de moto (RebuildBike) a garupa não é destruída junto.
    /// </summary>
    public partial class Rider
    {
        [System.NonSerialized] public MotoController pillionHost;   // moto em que este piloto está de garupa (null = não está)
        Transform pillionGrabL, pillionGrabR;

        public bool IsPillion => pillionHost != null;

        /// <summary>Senta este piloto na garupa da moto host, ou tira da garupa com host = null.</summary>
        public void SetPillion(MotoController host)
        {
            if (host == pillionHost) return;

            if (host != null)
            {
                if (host.leanPivot == null) return;
                if (cc != null) cc.enabled = false;
                SetRagdoll(false, Vector3.zero);
                pillionHost = host;
                transform.SetParent(null, true);   // solto no mundo: a pose coloca o corpo no banco de trás do host
                SetState(State.Riding);
                tl = 0f;
                footDrag = 0f;
                return;
            }

            // desceu da garupa
            var oldHost = pillionHost;
            pillionHost = null;
            if (remote)
            {
                AttachToBike();          // amigo: volta para a própria moto e segue o que vier pela rede
                SetState(State.Riding);
                tl = 0f;
            }
            else
            {
                // jogador local: desce pelo lado esquerdo da moto do amigo e fica a pé ali mesmo
                // (antes voltava para o lado da própria moto, que podia estar longe)
                transform.SetParent(null, true);
                if (oldHost != null)
                {
                    Vector3 hf = Flat(oldHost.transform.forward).normalized;
                    if (hf.sqrMagnitude < 0.01f) hf = Vector3.forward;
                    Vector3 hr = Vector3.Cross(Vector3.up, hf);
                    Vector3 p = oldHost.transform.position - hr * 0.95f - hf * 0.35f;
                    p.y = GroundY(p, oldHost.transform.position.y);
                    BeginWalkingAt(p, Mathf.Atan2(hf.x, hf.z) * Mathf.Rad2Deg);
                }
                else BeginWalking();
            }
        }

        /// <summary>Pose sentado no banco de trás, em relação ao leanPivot da moto do host.</summary>
        void PillionPose()
        {
            Transform hp = pillionHost.leanPivot;
            if (hp == null) return;
            if (pillionGrabL == null)
            {
                pillionGrabL = new GameObject("GarupaAlcaEsq").transform;
                pillionGrabR = new GameObject("GarupaAlcaDir").transform;
                pillionGrabL.SetParent(transform, false);
                pillionGrabR.SetParent(transform, false);
            }

            model.localRotation = modelLocal0;
            Vector3 up = hp.up, fwd = hp.forward, right = hp.right;
            float lean = pillionHost.Lean;
            float speed = pillionHost.SpeedKmh;
            float tuck = Mathf.InverseLerp(90f, 190f, speed);

            // 1) sentado no banco de trás DESTA moto (ponto por moto; fallback deriva do quadril do piloto)
            Vector3 seat = pillionHost.GarupaHip;
            model.position += hp.TransformPoint(seat) - pelvis.position;

            // 2) tronco quase ereto, acompanhando a inclinação da moto; deita um pouco em alta velocidade
            Rot(pelvis, 6f, right);
            Transform[] spines = { spine1, spine2, spine3 };
            float[] share = { 0.4f, 0.3f, 0.3f };
            float fwdLean = Mathf.Lerp(6f, 20f, tuck);
            for (int i = 0; i < 3; i++) if (spines[i] != null) Rot(spines[i], fwdLean * share[i], right);
            if (spine1 != null) Rot(spine1, -lean * 0.12f, fwd);

            // 3) cabeça olhando para frente, mais nivelada que a moto
            if (neck != null) Rot(neck, -(fwdLean + 6f) * 0.45f, right);
            Rot(head, -(fwdLean + 6f) * 0.3f, right);
            Rot(head, lean * 0.4f, fwd);

            // 4) pernas: pés nas pedaleiras traseiras
            PillionLeg(-1f, up, fwd, right);
            PillionLeg(1f, up, fwd, right);

            // 5) braços: mãos onde a garupa segura NESTA moto (alça traseira ou cintura do piloto, por moto)
            Vector3 g = pillionHost.GarupaGrab;
            Vector3 gl = new Vector3(-g.x, g.y, g.z);
            Vector3 gr = new Vector3(g.x, g.y, g.z);
            pillionGrabL.position = hp.TransformPoint(gl);
            pillionGrabR.position = hp.TransformPoint(gr);
            Arm(upL, loL, handL, pillionGrabL, -1f, palmLocalL, fingersL, up, fwd, right);
            Arm(upR, loR, handR, pillionGrabR, 1f, palmLocalR, fingersR, up, fwd, right);
        }

        /// <summary>Perna da garupa: pé na pedaleira traseira, joelho dobrado para frente.</summary>
        void PillionLeg(float side, Vector3 up, Vector3 fwd, Vector3 right)
        {
            Transform hp = pillionHost.leanPivot;
            Transform thigh = side < 0f ? thighL : thighR;
            Transform calf = side < 0f ? calfL : calfR;
            Transform foot = side < 0f ? footL : footR;
            Transform ball = side < 0f ? ballL : ballR;
            Vector3 peg = pillionHost.GarupaPeg;   // pedaleira TRASEIRA desta moto (ponto do tornozelo), por moto
            Vector3 ankle = hp.TransformPoint(new Vector3(peg.x * side, peg.y, peg.z)) + up * 0.075f - fwd * 0.05f;
            Vector3 knee = hp.TransformPoint(new Vector3(0.24f * side, peg.y + 0.43f, peg.z + 0.45f));
            TwoBone(thigh, calf, foot, ankle, knee);
            Vector3 want = (fwd * 0.92f - up * 0.38f + right * side * 0.08f).normalized;
            foot.rotation = Quaternion.FromToRotation(ball.position - foot.position, want) * foot.rotation;
        }
    }
}
