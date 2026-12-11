using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Levantar do chão depois da queda: saída do ragdoll para a animação sem girar osso pelo lado errado, e o levantar
    /// de bruços (empurra o chão, quatro apoios, um pé à frente, em pé), que o Mixamo baixado não tem.
    /// </summary>
    public partial class Rider
    {
        // ---- ragdoll → pose de levantar
        // A diferença entre a pose em que o corpo parou e a primeira pose do levantar é medida UMA vez e some aos poucos por
        // cima da animação. Misturar as duas poses a cada quadro (Slerp) trocava de lado quando a diferença passava de 180°:
        // o braço pulava 91° num quadro.
        readonly List<Quaternion> sobraLevantar = new List<Quaternion>();
        Vector3 sobraPelvePos;
        Quaternion sobraPelveRot;

        void MisturarDoRagdoll(float peso)
        {
            if (snap.Count != bones.Count) return;
            if (sobraLevantar.Count != bones.Count)
            {
                sobraLevantar.Clear();
                for (int i = 0; i < bones.Count; i++) sobraLevantar.Add(Curta(Quaternion.Inverse(bones[i].localRotation) * snap[i]));
                sobraPelvePos = snapPelvisPos - pelvis.position;
                sobraPelveRot = Curta(Quaternion.Inverse(pelvis.rotation) * snapPelvisRot);
            }
            if (peso >= 1f) return;
            float resta = 1f - peso;
            Vector3 p = pelvis.position + sobraPelvePos * resta;
            Quaternion r = pelvis.rotation * Quaternion.Slerp(Quaternion.identity, sobraPelveRot, resta);
            for (int i = 0; i < bones.Count; i++)
                if (bones[i] != pelvis) bones[i].localRotation *= Quaternion.Slerp(Quaternion.identity, sobraLevantar[i], resta);
            pelvis.SetPositionAndRotation(p, r);
        }

        static Quaternion Curta(Quaternion q) => q.w < 0f ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;

        // ---- de bruços
        static AnimationCurve Curva(params float[] tv)
        {
            var k = new Keyframe[tv.Length / 2];
            for (int i = 0; i < k.Length; i++) k[i] = new Keyframe(tv[i * 2], tv[i * 2 + 1]);
            var c = new AnimationCurve(k);
            for (int i = 1; i < k.Length - 1; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        // metros a partir do ponto em que fica em pé (z para a frente); 0,30 = quatro apoios, 0,55 = um joelho no chão
        static readonly AnimationCurve BrucosQuadrilZ = Curva(0f, -.27f, .16f, -.27f, .32f, -.27f, .55f, -.22f, .78f, -.07f, 1f, 0f);
        static readonly AnimationCurve BrucosQuadrilY = Curva(0f, .20f, .16f, .36f, .32f, .50f, .55f, .53f, .78f, .76f, 1f, 1f);   // 1 = em pé
        static readonly AnimationCurve BrucosBacia = Curva(0f, 84f, .16f, 82f, .32f, 76f, .55f, 38f, .78f, 24f, 1f, 0f);
        static readonly AnimationCurve BrucosCosta = Curva(0f, -6f, .16f, -10f, .32f, 2f, .55f, 24f, .78f, 22f, 1f, 3f);
        static readonly AnimationCurve BrucosPeEZ = Curva(0f, -.98f, .16f, -.86f, .32f, -.70f, .40f, -.45f, .50f, .10f, .55f, .12f, 1f, .06f);
        static readonly AnimationCurve BrucosPeDZ = Curva(0f, -.98f, .16f, -.86f, .32f, -.70f, .62f, -.66f, .74f, -.34f, .86f, .00f, 1f, .00f);

        /// <summary>De bruços: empurra o chão com as mãos, quatro apoios, traz o pé esquerdo, apoia no joelho e fica em pé.</summary>
        void GetUpPose(float g)
        {
            Quaternion yaw = Quaternion.Euler(0f, walkYaw, 0f);
            Vector3 fwd = yaw * Vector3.forward, right = yaw * Vector3.right, w = walker.position;
            float gy = GroundY(w, w.y), emPe = hipH - StandDrop;

            float y = BrucosQuadrilY.Evaluate(g);
            if (g > .78f) y = Mathf.Lerp(.76f, emPe, Seg(g, .74f, .99f));
            Vector3 quadril = w + fwd * BrucosQuadrilZ.Evaluate(g);
            quadril.y = Mathf.Lerp(GroundY(quadril, gy), gy, Seg(g, .3f, .8f)) + Mathf.Min(y, emPe);

            // pés: ponta apoiada atrás (empurrando) até virem para a frente, um de cada vez, com a sola chata
            float chatoE = Seg(g, .40f, .51f), chatoD = Seg(g, .72f, .85f);
            float ponta = ballH + .125f;
            Vector3 Pe(float z, float lado, float chato, float arco)
            {
                Vector3 p = w + fwd * z + right * lado * Mathf.Lerp(FootSide * 1.25f, FootSide, g);
                p.y = GroundY(p, gy) + Mathf.Lerp(ponta, ankleH, chato) + Mathf.Sin(arco * Mathf.PI) * .09f;
                return p;
            }
            var pose = new Pose { frame = yaw, hip = quadril, pelvisPitch = BrucosBacia.Evaluate(g), spinePitch = BrucosCosta.Evaluate(g) };
            pose.ankleL = Pe(BrucosPeEZ.Evaluate(g), -1f, chatoE, Mathf.InverseLerp(.34f, .52f, g));
            pose.ankleR = Pe(BrucosPeDZ.Evaluate(g), 1f, chatoD, Mathf.InverseLerp(.64f, .86f, g));
            Vector3 naPonta = (Vector3.down * .93f + fwd * .36f).normalized;
            pose.footDirL = Vector3.Slerp(naPonta, FlatFootDir(fwd, 0f), chatoE);
            pose.footDirR = Vector3.Slerp(naPonta, FlatFootDir(fwd, 0f), chatoD);
            // joelho embaixo do quadril enquanto está no chão; depois para a frente
            Vector3 chao = Vector3.down + fwd * .35f, frente = fwd;
            pose.poleL = quadril + Vector3.Slerp(chao, frente, chatoE) - right * .16f;
            pose.poleR = quadril + Vector3.Slerp(chao, frente, Seg(g, .66f, .84f)) + right * .16f;
            float apoio = Seg(g, .34f, .58f) * (1f - Seg(g, .70f, .98f));
            pose.swingL = 20f * apoio;
            pose.swingR = 4f * apoio;
            pose.elbow = Mathf.Lerp(12f, 34f, apoio);
            ApplyPose(pose);
            MaoNoJoelho(upL, loL, handL, calfL, thighL, -1f, apoio, fwd, right);

            MaoNoChao(upL, loL, handL, palmLocalL, fingersL, -1f, 1f - Seg(g, .36f, .50f), w, fwd, right, gy);
            MaoNoChao(upR, loR, handR, palmLocalR, fingersR, 1f, 1f - Seg(g, .42f, .58f), w, fwd, right, gy);
            MisturarDoRagdoll(Seg(g, 0f, .30f));
            MaosForaDoChao(Seg(g, 0f, .045f));
        }

        /// <summary>Mão de apoio: se a palma ou a ponta dos dedos entrou no chão, o braço dobra até ela encostar.</summary>
        void MaosForaDoChao(float peso = 1f)
        {
            MaoForaDoChao(upL, loL, handL, fingersL, peso);
            MaoForaDoChao(upR, loR, handR, fingersR, peso);
        }

        void MaoForaDoChao(Transform braco, Transform antebraco, Transform mao, List<Transform[]> dedos, float peso)
        {
            const float folgaPulso = .045f, folgaDedo = .014f;
            Vector3 p = mao.position;
            float chao = GroundY(p, walker.position.y), baixo = p.y - folgaPulso;
            if (baixo > chao + .25f) return;
            foreach (var d in dedos)
            {
                Transform a = d[2];
                if (a == null) continue;
                // ponta do dedo: a última falange segue por mais ~2,5 cm além da junta
                Vector3 ponta = a.position + (a.position - d[1].position).normalized * .025f;
                baixo = Mathf.Min(baixo, Mathf.Min(a.position.y, ponta.y) - folgaDedo);
            }
            if (baixo >= chao) return;
            Quaternion r = mao.rotation;
            // o cotovelo também sai do chão junto com a mão
            float sobe = (chao - baixo) * peso;
            TwoBone(braco, antebraco, mao, p + Vector3.up * sobe, antebraco.position + Vector3.up * sobe);
            mao.rotation = r;
        }

        /// <summary>Apoia a mão em cima do joelho que subiu e empurra para levantar.</summary>
        void MaoNoJoelho(Transform braco, Transform antebraco, Transform mao, Transform joelho, Transform coxa, float lado, float peso, Vector3 fwd, Vector3 right)
        {
            if (peso <= 0f) return;
            Vector3 alvo = Vector3.Lerp(joelho.position, coxa.position, .22f) + Vector3.up * .11f;
            TwoBone(braco, antebraco, mao, Vector3.Lerp(mao.position, alvo, peso),
                Vector3.Lerp(antebraco.position, braco.position + right * lado * .5f - fwd * .35f - Vector3.up * .2f, peso));
        }

        void MaoNoChao(Transform braco, Transform antebraco, Transform mao, Vector3 palma, List<Transform[]> dedos, float lado, float peso,
            Vector3 w, Vector3 fwd, Vector3 right, float gy)
        {
            if (peso <= 0f) return;
            Vector3 solto = mao.position;
            Quaternion rotSolta = mao.rotation;
            Vector3 chao = w + fwd * .25f + right * lado * .25f;
            chao.y = GroundY(chao, gy) + .055f;
            // cotovelo para trás e um pouco para fora, como numa flexão
            TwoBone(braco, antebraco, mao, Vector3.Lerp(solto, chao, peso),
                Vector3.Lerp(antebraco.position, braco.position - fwd * .7f + right * lado * .45f + Vector3.up * .1f, peso));
            Transform meio = dedos.Count > 1 ? dedos[1][0] : null;
            if (meio == null) return;
            Vector3 d = (meio.position - mao.position).normalized, querDedo = (fwd + right * lado * .15f).normalized;
            mao.rotation = Quaternion.FromToRotation(d, querDedo) * mao.rotation;
            Vector3 p = Vector3.ProjectOnPlane(mao.TransformDirection(palma), querDedo);
            if (p.sqrMagnitude > 1e-6f) mao.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(p, Vector3.down, querDedo), querDedo) * mao.rotation;
            mao.rotation = Quaternion.Slerp(rotSolta, mao.rotation, peso);
        }
    }
}
