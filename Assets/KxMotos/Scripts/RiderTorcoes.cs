using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Torção de um membro (coxa+canela ou braço+antebraço) nos ossos que levam a pele.
    ///
    /// No MotocaLoko (Character Creator) Thigh, Calf, Upperarm e Forearm têm peso ZERO na malha: a pele toda segue os
    /// auxiliares Twist01 (metade de cima) e Twist02 (metade de baixo, filho do Twist01). O Humanoid só move os principais,
    /// então, sem esta regra, a torção inteira do quadril quebrava na virilha e a do pé no tornozelo. (KneeShareBone,
    /// ElbowShareBone, ToeBaseShareBone e RibsTwist também têm peso zero: não deformam nada e ficam como estão.)
    ///
    /// Regra: em cima a pele acompanha o osso pai (bacia, clavícula); na articulação do meio acompanha o plano em que o
    /// joelho dobra de verdade (no original do Mixamo a coxa e a canela ficam a 5–7° dele); embaixo acompanha o pé/a mão. Os auxiliares ficam no meio do caminho.
    /// </summary>
    public sealed class TorcaoMembro
    {
        // fração do giro entre as duas pontas de cada metade: coxa (bacia → joelho) e canela (joelho → pé)
        const float Cima1 = .5f, Cima2 = .9f, Baixo1 = .1f, Baixo2 = .6f;
        // abaixo disso o membro está quase reto e o plano da dobra não é confiável
        const float DobraMinima = 12f, DobraCerta = 32f;

        readonly Transform pai, a, b, c, a1, a2, b1, b2;
        readonly Quaternion rPai, rA, rB, rC, lA1, lA2, lB1, lB2;   // descanso (mundo → pele) e locais dos auxiliares
        readonly Vector3 dirA, dirB, eixoA, eixoB;                  // no descanso: direções dos membros e eixo da dobra
        readonly bool dobradica;                                    // joelho: a pele segue o plano da dobra
        public readonly string nome;

        /// <summary>Com o personagem na pose de descanso. eixo = eixo da dobra do joelho;
        /// zero = cotovelo: no original ele foge ~24° do plano da dobra (o antebraço gira sobre si), então vale a rotação dos ossos.</summary>
        public TorcaoMembro(string nome, Transform pai, Transform a, Transform b, Transform c, Transform a1, Transform a2, Transform b1, Transform b2, Vector3 eixo)
        {
            this.nome = nome; this.pai = pai; this.a = a; this.b = b; this.c = c;
            this.a1 = a1; this.a2 = a2; this.b1 = b1; this.b2 = b2;
            rPai = Quaternion.Inverse(pai.rotation); rA = Quaternion.Inverse(a.rotation); rB = Quaternion.Inverse(b.rotation); rC = Quaternion.Inverse(c.rotation);
            lA1 = a1.localRotation; lA2 = a2.localRotation; lB1 = b1.localRotation; lB2 = b2.localRotation;
            dobradica = eixo != Vector3.zero;
            dirA = (b.position - a.position).normalized; dirB = (c.position - b.position).normalized;
            if (eixo == Vector3.zero) eixo = Vector3.Cross(dirA, dirB);
            eixoA = Vector3.ProjectOnPlane(eixo, dirA).normalized; eixoB = Vector3.ProjectOnPlane(eixo, dirB).normalized;
        }

        public static bool Serve(Transform a, Transform b, Transform a1, Transform a2, Transform b1, Transform b2) =>
            a1 != null && a2 != null && b1 != null && b2 != null && a1.parent == a && a2.parent == a1 && b1.parent == b && b2.parent == b1;

        static Vector3 NoPlano(Vector3 v, Vector3 eixo, Vector3 reserva)
        {
            v = Vector3.ProjectOnPlane(v, eixo);
            return v.sqrMagnitude > 1e-6f ? v.normalized : reserva;
        }

        /// <summary>peso 0 = auxiliares no descanso; 1 = regra completa.</summary>
        public void Aplicar(float peso)
        {
            Vector3 dA = (b.position - a.position).normalized, dB = (c.position - b.position).normalized;
            Quaternion pPai = pai.rotation * rPai, pA = a.rotation * rA, pB = b.rotation * rB, pC = c.rotation * rC;
            Vector3 zeroA = NoPlano(pA * eixoA, dA, a.right), zeroB = NoPlano(pB * eixoB, dB, b.right);

            // articulação do meio: plano da dobra; com o membro quase reto, a média do que o Animator deu às duas metades
            Vector3 meio = zeroA + zeroB;
            if (meio.sqrMagnitude < .01f) meio = zeroA;
            float dobra = Vector3.Angle(dA, dB);
            float certeza = !dobradica ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DobraMinima, DobraCerta, dobra));
            Vector3 normal = Vector3.Cross(dA, dB);
            if (certeza > 0f && normal.sqrMagnitude > 1e-6f)
            {
                normal.Normalize();
                // dobrado para o lado errado (só no ragdoll): fica com o rolamento da pose
                certeza *= Mathf.InverseLerp(-.2f, .3f, Vector3.Dot(normal, meio.normalized));
                meio = Vector3.Slerp(meio.normalized, normal, certeza);
            }
            Vector3 meioA = NoPlano(meio, dA, zeroA), meioB = NoPlano(meio, dB, zeroB);

            // pontas: pele do pai e do pé/mão, levadas até a direção do membro pelo menor giro (sem torcer)
            Vector3 topo = NoPlano(Quaternion.FromToRotation(pPai * dirA, dA) * (pPai * eixoA), dA, zeroA);
            Vector3 fundo = NoPlano(Quaternion.FromToRotation(pC * dirB, dB) * (pC * eixoB), dB, zeroB);

            float m = Vector3.SignedAngle(zeroA, meioA, dA), t = Mathf.DeltaAngle(0f, Vector3.SignedAngle(meioA, topo, dA));
            float n = Vector3.SignedAngle(zeroB, meioB, dB), f = Mathf.DeltaAngle(0f, Vector3.SignedAngle(meioB, fundo, dB));
            // perna passando por cima do banco: a conta dá a volta em ±180°. Segue o lado em que vinha e limita a torção.
            if (Time.frameCount - ultimoQuadro > 1) { ultimoT = t; ultimoF = f; }
            ultimoQuadro = Time.frameCount;
            t = ultimoT = Seguir(t, ultimoT); f = ultimoF = Seguir(f, ultimoF);
            t = Limitar(t); f = Limitar(f);
            Girar(a, a1, a2, lA1, lA2, dA, (m + t * (1f - Cima1)) * peso, (m + t * (1f - Cima2)) * peso);
            Girar(b, b1, b2, lB1, lB2, dB, (n + f * Baixo1) * peso, (n + f * Baixo2) * peso);
        }

        float ultimoT, ultimoF;
        int ultimoQuadro = -10;

        static float Seguir(float ang, float anterior)
        {
            while (ang - anterior > 180f) ang -= 360f;
            while (ang - anterior < -180f) ang += 360f;
            // quase na singularidade (perna aberta ao máximo) a conta muda depressa demais para uma coxa de verdade
            ang = Mathf.MoveTowards(anterior, ang, 1300f * Mathf.Min(Time.deltaTime, 0.05f));
            return Mathf.Clamp(ang, -340f, 340f);
        }

        /// <summary>Até 65° passa igual; daí em diante cresce cada vez menos, até 90° (limite do quadril e do punho).</summary>
        static float Limitar(float ang)
        {
            float m = Mathf.Abs(ang);
            return m <= 65f ? ang : Mathf.Sign(ang) * (65f + 25f * (1f - Mathf.Exp(-(m - 65f) / 25f)));
        }

        static void Girar(Transform osso, Transform um, Transform dois, Quaternion l1, Quaternion l2, Vector3 eixo, float g1, float g2)
        {
            Quaternion r = osso.rotation * l1;
            um.rotation = Quaternion.AngleAxis(g1, eixo) * r;
            dois.rotation = Quaternion.AngleAxis(g2, eixo) * r * l2;
        }

        /// <summary>Os quatro membros do esqueleto do Character Creator, com o personagem na pose de descanso.</summary>
        public static List<TorcaoMembro> Criar(System.Func<string, Transform> osso, Vector3 direita)
        {
            var lista = new List<TorcaoMembro>(4);
            foreach (string l in new[] { "L_", "R_" })
            {
                Transform B(string n) => osso("CC_Base_" + l + n);
                void Membro(string nome, Transform pai, string a, string b, string c, Vector3 eixo)
                {
                    Transform ta = B(a), tb = B(b), tc = B(c), a1 = B(a + "Twist01"), a2 = B(a + "Twist02"), b1 = B(b + "Twist01"), b2 = B(b + "Twist02");
                    if (pai != null && ta != null && tb != null && tc != null && Serve(ta, tb, a1, a2, b1, b2))
                        lista.Add(new TorcaoMembro(l + nome, pai, ta, tb, tc, a1, a2, b1, b2, eixo));
                }
                Membro("perna", osso("CC_Base_Hip"), "Thigh", "Calf", "Foot", direita);
                Membro("braco", B("Clavicle"), "Upperarm", "Forearm", "Hand", Vector3.zero);
            }
            return lista;
        }
    }
}
