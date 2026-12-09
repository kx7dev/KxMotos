using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Encaixe da Honda CG 125 ("Motorbike - Honda CG 125", LazyAstronaut3D, Sketchfab).
    ///
    /// A frente desse modelo tem "esqueleto": garfo, farol, painel, guidão e roda da frente seguem
    /// o osso "Front_00", que é a própria coluna de direção. O modelo vem estacionado: guidão virado,
    /// cavalete central aberto e a moto 2° de nariz para baixo. Aqui o guidão é endireitado, o cavalete
    /// escondido, a moto nivelada nos dois pneus, e as peças ligadas ao que o jogo já usa
    /// (eixos das rodas, direção, escapamento, lanterna e os pontos do piloto).
    ///
    /// Tudo é feito movendo ossos e transforms: funciona mesmo com a malha sem leitura (Read/Write).
    /// </summary>
    public static class MotoCG
    {
        public const float Length = 1.98f;   // comprimento real da CG 125 (m)

        // medidas tiradas do modelo (espaço do LeanPivot, em metros, com a moto montada por Fit)
        static readonly Vector3 Hip = new Vector3(0f, 0.905f, -0.34f);       // sentado no fundo do banco
        static readonly Vector3 Peg = new Vector3(0.195f, 0.235f, -0.21f);    // pé na pedaleira
        static readonly Vector3 PegTip = new Vector3(0.22f, 0.21f, -0.21f);   // ponta da pedaleira (raspa na curva)
        static readonly Vector3 Grip = new Vector3(0.235f, 1.04f, 0.11f);     // manoplas
        static readonly Vector3 BarEnd = new Vector3(0.30f, 1.04f, 0.11f);    // ponta do guidão
        static readonly Vector3 EngineSide = new Vector3(0.15f, 0.45f, -0.05f);
        static readonly Vector3 TailGrab = new Vector3(0.13f, 0.80f, -0.72f); // alça traseira
        static readonly Vector3 Tail = new Vector3(0f, 0.655f, -0.958f);      // lanterna / ponta do para-lama
        static readonly Vector3 ExhaustTip = new Vector3(0.1214f, 0.3898f, -0.8795f);  // centro da boca conferido nas duas vistas
        static readonly Vector3 ExhaustDir = new Vector3(0.1f, 0.27f, -1f);       // silencioso subindo para trás

        // Balança traseira: o modelo original trazia braço e caixa da corrente fundidos no quadro.
        // O kx_cortar_balanca_cg.py (Blender) separa essas peças em nós "KX_Balanca_*" e mede o pivô
        // (relativo ao cubo, em raios do pneu: 0, cima, frente).
        static readonly string[] Balanca = { "KX_Balanca*" };
        static readonly Vector3 PivoBalanca = new Vector3(0f, -0.012f, 1.32f);

        /// <summary>O modelo instanciado é a CG 125?</summary>
        public static bool IsCG(GameObject inst)
        {
            bool front = false, body = false;
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Front_00") front = true;
                else if (t.name == "BikeFront" || t.name == "CG_125") body = true;
                if (front && body) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ medidas das peças
        static Mesh MeshOf(Renderer r) =>
            r is SkinnedMeshRenderer s ? s.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);

        static string Tag(Renderer r)
        {
            var m = MeshOf(r);
            string mat = r.sharedMaterial != null ? r.sharedMaterial.name : "";
            return r.gameObject.name + "|" + (m != null ? m.name : "") + "|" + mat;
        }

        static bool Has(Renderer r, string part) => Tag(r).IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        static bool IsFrontWheel(Renderer r) =>
            Has(r, "FrontWheel") ||
            (r is SkinnedMeshRenderer && (r.gameObject.name == "Object_12" || r.gameObject.name == "Object_13" || r.gameObject.name == "Object_14"));

        static bool IsRearWheel(Renderer r) => r.gameObject.name.StartsWith("Rest.001");
        static bool IsKickstand(Renderer r) => Has(r, "KickStand");

        /// <summary>Malha → mundo. Peça com esqueleto: a pose de montagem, que é a do osso do quadro.</summary>
        static Matrix4x4 MeshToWorld(Renderer r, Transform frameBone, Matrix4x4 frameBind) =>
            r is SkinnedMeshRenderer && frameBone != null ? frameBone.localToWorldMatrix * frameBind : r.transform.localToWorldMatrix;

        /// <summary>Centro (espaço do pivot), raio e meia-largura de um pneu. Pneu é um disco: o centro da caixa é exato.</summary>
        static bool Tire(List<Renderer> parts, Transform pivot, Transform frameBone, Matrix4x4 frameBind,
                         out Vector3 center, out float radius, out float halfWidth) =>
            Tire(parts, pivot, frameBone, frameBind, out center, out radius, out halfWidth, out _);

        /// <param name="axle">Direção do eixo da roda (o lado mais fino do pneu), espaço do pivot.</param>
        static bool Tire(List<Renderer> parts, Transform pivot, Transform frameBone, Matrix4x4 frameBind,
                         out Vector3 center, out float radius, out float halfWidth, out Vector3 axle)
        {
            center = Vector3.zero; radius = 0f; halfWidth = 0.05f; axle = Vector3.right;
            foreach (var r in parts)
            {
                var m = MeshOf(r);
                if (m == null || !Has(r, "Rubber")) continue;
                Matrix4x4 M = pivot.worldToLocalMatrix * MeshToWorld(r, frameBone, frameBind);
                var b = m.bounds;
                center = M.MultiplyPoint3x4(b.center);
                Vector3 vx = M.MultiplyVector(new Vector3(b.extents.x, 0f, 0f));
                Vector3 vy = M.MultiplyVector(new Vector3(0f, b.extents.y, 0f));
                Vector3 vz = M.MultiplyVector(new Vector3(0f, 0f, b.extents.z));
                float ex = vx.magnitude, ey = vy.magnitude, ez = vz.magnitude;
                radius = Mathf.Max(ex, Mathf.Max(ey, ez));
                halfWidth = Mathf.Min(ex, Mathf.Min(ey, ez));
                axle = (ex <= ey && ex <= ez ? vx : ey <= ez ? vy : vz).normalized;
                return true;
            }
            return false;
        }

        /// <summary>Caixa (espaço do pivot) das peças.</summary>
        static bool BoxOf(List<Renderer> parts, Transform pivot, Transform frameBone, Matrix4x4 frameBind, out Bounds box)
        {
            box = new Bounds();
            bool any = false;
            foreach (var r in parts)
            {
                var m = MeshOf(r);
                if (m == null) continue;
                Matrix4x4 M = pivot.worldToLocalMatrix * MeshToWorld(r, frameBone, frameBind);
                var b = m.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = M.MultiplyPoint3x4(c);
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
                }
            }
            return any;
        }

        // ------------------------------------------------------------------ montagem
        /// <summary>Monta a CG no LeanPivot. Devolve os eixos das rodas, ou null se o modelo não for o esperado
        /// (aí o KxGame usa o encaixe genérico).</summary>
        public static Transform[] Fit(GameObject inst, Transform pivot, MotoController moto,
                                      ref Vector3 exhaustPos, ref Vector3 exhaustDir, bool local)
        {
            // 1) ossos: direção (Front_00) e quadro (Root_01)
            Transform steerBone = null, frameBone = null;
            Matrix4x4 steerBind = Matrix4x4.identity, frameBind = Matrix4x4.identity;
            var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var s in smrs)
            {
                if (s.sharedMesh == null) continue;
                var bones = s.bones;
                var bp = s.sharedMesh.bindposes;
                for (int i = 0; i < bones.Length && i < bp.Length; i++)
                {
                    if (bones[i] == null) continue;
                    if (steerBone == null && bones[i].name == "Front_00") { steerBone = bones[i]; steerBind = bp[i]; }
                    else if (frameBone == null && bones[i].name == "Root_01") { frameBone = bones[i]; frameBind = bp[i]; }
                }
            }

            var front = new List<Renderer>();
            var rear = new List<Renderer>();
            var visible = new List<Renderer>();
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (IsKickstand(r)) continue;
                visible.Add(r);
                if (IsFrontWheel(r)) front.Add(r);
                else if (IsRearWheel(r)) rear.Add(r);
            }
            if (steerBone == null || frameBone == null || front.Count == 0 || rear.Count == 0)
            {
                Debug.LogWarning("[KxMotos] CG 125: peças não encontradas (ossos " + (steerBone != null) + "/" + (frameBone != null) +
                                 ", rodas " + front.Count + "/" + rear.Count + "). Usando o encaixe genérico.");
                return null;
            }

            // a partir daqui o modelo é mexido
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                if (IsKickstand(r)) r.enabled = false;   // cavalete central aberto: a moto anda apoiada nos pneus
            foreach (var s in smrs) s.updateWhenOffscreen = true;
            // materiais antes de separar as peças (a roda da frente sai de dentro do modelo)
            MotoVisual.ApplyCGMaterials(inst, local);

            // a raiz do modelo (Sketchfab_model) já traz a rotação que deixa a moto em pé (o arquivo vem
            // "deitado", com Z para cima): só zera a posição, a rotação e a escala ficam
            inst.transform.localPosition = Vector3.zero;

            // 2) guidão reto: o osso da direção volta para a pose de montagem (onde ele casa com o quadro)
            Matrix4x4 meshToWorld = frameBone.localToWorldMatrix * frameBind;
            Matrix4x4 straight = meshToWorld * steerBind.inverse;
            steerBone.SetPositionAndRotation(straight.GetColumn(3), Quaternion.LookRotation(straight.GetColumn(2), straight.GetColumn(1)));

            // 3) em pé, de frente para +Z (da roda de trás para a da frente) e nivelada (centros das rodas
            //    na mesma altura), qualquer que seja a posição em que o arquivo chegou:
            //    frente = de uma roda à outra; lado = eixo da roda; cima = para onde fica o resto da moto
            Tire(front, pivot, frameBone, frameBind, out Vector3 fc, out _, out _, out Vector3 axle);
            Tire(rear, pivot, frameBone, frameBind, out Vector3 rc, out _, out _);
            Vector3 fwd = (fc - rc).normalized;
            Vector3 side = Vector3.ProjectOnPlane(axle, fwd).normalized;
            Vector3 up = Vector3.Cross(fwd, side).normalized;
            if (BoxOf(visible, pivot, frameBone, frameBind, out Bounds body) && Vector3.Dot(body.center - (fc + rc) * 0.5f, up) < 0f) up = -up;
            inst.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(fwd, up)) * inst.transform.localRotation;

            // 4) tamanho real: do fim do pneu de trás à frente do pneu da frente
            Tire(front, pivot, frameBone, frameBind, out fc, out float rf, out _);
            Tire(rear, pivot, frameBone, frameBind, out rc, out float rr, out _);
            float len = (fc.z + rf) - (rc.z - rr);
            inst.transform.localScale *= Length / Mathf.Max(len, 0.001f);

            // 5) os dois pneus no chão, a moto centrada no pivot
            Tire(front, pivot, frameBone, frameBind, out fc, out rf, out float hw);
            Tire(rear, pivot, frameBone, frameBind, out rc, out rr, out _);
            Vector3 shift = new Vector3(-(fc.x + rc.x) * 0.5f, -Mathf.Min(fc.y - rf, rc.y - rr), -((fc.z + rf) + (rc.z - rr)) * 0.5f);
            inst.transform.localPosition += shift;
            fc += shift; rc += shift;

            moto.frontContactZ = fc.z;
            moto.rearContactZ = rc.z;
            moto.wheelbase = fc.z - rc.z;
            moto.wheelRadius = Mathf.Clamp(rr, 0.25f, 0.4f);
            moto.tireCrown = Mathf.Clamp(hw, 0.04f, 0.1f);

            // 6) roda de trás: eixo no centro, girando com as peças da roda
            var rearAxle = new GameObject("Eixo_wheel_lr").transform;
            rearAxle.SetPositionAndRotation(pivot.TransformPoint(rc), pivot.rotation);
            rearAxle.SetParent(inst.transform, true);
            foreach (var r in rear) r.transform.SetParent(rearAxle, true);

            // 7) direção: o osso da frente gira em volta da coluna; a roda da frente ganha um osso próprio
            //    preso ao eixo, para girar sem levar o garfo junto
            Vector3 axis = pivot.InverseTransformDirection(-steerBone.up);
            axis.x = 0f;
            float rake = Vector3.Angle(Vector3.up, axis);
            Vector3 steerAt = pivot.InverseTransformPoint(steerBone.position);
            if (axis.y <= 0f || axis.z > 0f || rake < 15f || rake > 38f)
            {
                axis = new Vector3(0f, Mathf.Cos(26f * Mathf.Deg2Rad), -Mathf.Sin(26f * Mathf.Deg2Rad));
                steerAt = fc;
            }
            var steer = new GameObject("Direcao").transform;
            steer.SetParent(pivot, false);
            steer.localPosition = steerAt;
            steer.localRotation = Quaternion.identity;

            var frontAxle = new GameObject("Eixo_wheel_lf").transform;
            frontAxle.SetPositionAndRotation(pivot.TransformPoint(fc), pivot.rotation);
            frontAxle.SetParent(steer, true);

            var wheelBone = new GameObject("OssoRodaDianteira").transform;
            wheelBone.SetParent(steerBone.parent, false);
            wheelBone.localPosition = steerBone.localPosition;
            wheelBone.localRotation = steerBone.localRotation;
            wheelBone.localScale = steerBone.localScale;
            wheelBone.SetParent(frontAxle, true);
            foreach (var r in front)
            {
                if (!(r is SkinnedMeshRenderer s)) { r.transform.SetParent(frontAxle, true); continue; }
                var bones = s.bones;
                for (int i = 0; i < bones.Length; i++) if (bones[i] == steerBone) bones[i] = wheelBone;
                s.bones = bones;
            }
            steerBone.SetParent(steer, true);
            moto.steerPivot = steer;
            moto.steerAxis = axis.normalized;

            // 8) pontos que o jogo usa: escapamento, rabeta, pedaleiras, guidão e o piloto
            exhaustPos = ExhaustTip;
            exhaustDir = ExhaustDir.normalized;
            moto.tailPoint = Tail;
            foreach (var r in visible)
            {
                if (!Has(r, "RearLight") || r is SkinnedMeshRenderer) continue;
                var b = r.bounds;
                Vector3 lo = pivot.InverseTransformPoint(b.min), hi = pivot.InverseTransformPoint(b.max);
                var tp = new Vector3(0f, Mathf.Min(lo.y, hi.y), Mathf.Min(lo.z, hi.z));
                if (tp.y > 0.45f && tp.y < 0.95f && tp.z < -0.75f && tp.z > -1.2f) moto.tailPoint = tp;
                break;
            }
            moto.pegPoint = PegTip;
            moto.barEnd = BarEnd;
            moto.engineSide = EngineSide;
            moto.riderHip = Hip;
            moto.riderPeg = Peg;
            moto.riderTailGrab = TailGrab;
            moto.riderGrip = Grip;
            // manoplas medidas no modelo (borracha das pontas do guidão), se fizerem sentido
            var grips = new List<Renderer>();
            foreach (var r in visible) if (r is SkinnedMeshRenderer && Has(r, "LEATHER") && !IsFrontWheel(r)) grips.Add(r);
            if (BoxOf(grips, pivot, frameBone, frameBind, out Bounds gb))
            {
                // centro de cada borracha (12 cm de ponta a ponta): média dos dois lados, que não ficam
                // exatamente simétricos depois de endireitar o guidão (medido no Blender)
                float half = (Mathf.Abs(gb.min.x) + Mathf.Abs(gb.max.x)) * 0.5f - 0.0605f;
                if (half > 0.15f && half < 0.4f && gb.center.y > 0.8f && gb.center.y < 1.3f && gb.center.z > -0.2f && gb.center.z < 0.5f)
                    moto.riderGrip = new Vector3(half, gb.center.y, gb.center.z);
            }

            // tira balança/pinça/suporte do eixo que gira (só pneu/aro/disco/coroa giram)
            moto.MontarBalanca(pivot, rearAxle, inst.transform, Balanca, PivoBalanca, rr);

            return new[] { frontAxle, rearAxle };
        }
    }
}
