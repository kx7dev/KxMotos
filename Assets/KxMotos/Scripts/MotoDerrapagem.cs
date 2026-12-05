using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Derrapagem com a roda de trás (botão DERRAPAR no iPhone, tecla Z no PC, seta-esquerda no controle).
    /// Segurando o botão o pneu traseiro perde a aderência lateral: com o acelerador fechado a roda trava
    /// e a moto escorrega freando (o "rabo" sai na curva); acelerando ela gira em falso (power slide) e
    /// sai de lado. O guidão controla o quanto a traseira sai; passou de ~45° a moto volta sozinha
    /// (o piloto corrige), para não rodar no lugar. Fica marca preta no asfalto, fumaça e o chiado do pneu.
    /// </summary>
    public partial class MotoController
    {
        float drift;          // 0..1: quanto o pneu de trás está escorregando agora
        bool netDrift;        // moto do amigo: veio pela rede que ele está derrapando
        float netDriftK;
        DerrapagemFx driftFx;

        /// <summary>0..1: quanto a moto está derrapando (moto do amigo: o que veio pela rede).</summary>
        public float Derrapagem => remote ? netDriftK : drift;

        /// <summary>A cada passo da física, com as rodas no chão: liga/desliga a derrapagem.</summary>
        void UpdateDrift(float dt)
        {
            bool want = input != null && input.Drift && !parked && !fallen && wheelie > -2f && wheelie < 4f
                        && Mathf.Abs(forwardSpeed) > 2f;
            drift = Mathf.MoveTowards(drift, want ? 1f : 0f, (want ? 4f : 2f) * dt);
        }

        /// <summary>Pneu de trás arrastando de lado: freia (bem mais com a roda travada).</summary>
        float DriftDecel() => drift * (throttle < 0.3f ? 0.35f : 0.1f) * G;

        /// <summary>
        /// Passou de ~40° de lado: o piloto corrige o guidão e a moto volta para a direção em que está indo
        /// (sem isso ela rodaria no lugar).
        /// </summary>
        float DriftLimitYaw(float targetYaw, float side)
        {
            if (drift < 0.01f) return targetYaw;
            float slip = Mathf.Atan2(side, Mathf.Max(Mathf.Abs(forwardSpeed), 0.5f)) * Mathf.Rad2Deg;
            float k = Mathf.InverseLerp(40f, 60f, Mathf.Abs(slip));
            if (k <= 0f) return targetYaw;
            // velocidade para a direita (side > 0) = virar para a direita alinha a moto de novo
            float back = Mathf.Sign(side) * 1.6f;
            return Mathf.Lerp(targetYaw, back, k);
        }

        /// <summary>Giro visual da roda de trás: travada (freando) ou girando em falso (acelerando).</summary>
        float RearSpinK()
        {
            float d = Derrapagem;
            if (d < 0.05f) return 1f;
            if (throttle < 0.3f) return 1f - 0.95f * d;
            return 1f + 0.6f * d * throttle;
        }

        /// <summary>Marca no asfalto, fumaça e chiado (na moto do jogador e na do amigo).</summary>
        void UpdateDriftFx(float dt)
        {
            if (remote) netDriftK = Mathf.MoveTowards(netDriftK, netDrift ? 1f : 0f, dt * 4f);
            float d = Derrapagem;
            if (driftFx == null)
            {
                if (d <= 0.01f) { if (engineAudio != null) engineAudio.skid = 0f; return; }
                var go = new GameObject("Derrapagem");
                go.transform.SetParent(transform, false);
                driftFx = go.AddComponent<DerrapagemFx>();
            }
            float spd = Mathf.Abs(forwardSpeed);
            float k = (grounded && !fallen && !Guardada) ? d * Mathf.Clamp01(spd / 6f) : 0f;
            driftFx.Tick(this, k, spd, dt);
            if (engineAudio != null) engineAudio.skid = k;
        }
    }

    /// <summary>Marca de pneu (rastro preto no chão) e fumaça branca saindo do pneu de trás.</summary>
    public class DerrapagemFx : MonoBehaviour
    {
        Transform markT;
        TrailRenderer mark;
        ParticleSystem smoke;
        float smokeAcc;
        static Texture2D blob;

        void Awake()
        {
            // marca de pneu: um rastro deitado no asfalto que vai sumindo em ~25 s
            var mg = new GameObject("MarcaPneu");
            markT = mg.transform;
            markT.SetParent(null, false);   // solto no mundo: a marca fica no chão, não vai junto com a moto
            mark = mg.AddComponent<TrailRenderer>();
            mark.time = 25f;
            mark.minVertexDistance = 0.18f;
            mark.widthMultiplier = 0.12f;
            mark.numCapVertices = 0;
            mark.alignment = LineAlignment.TransformZ;   // deitado: a face aponta para cima (eixo Z do objeto)
            mark.textureMode = LineTextureMode.Stretch;
            mark.shadowCastingMode = ShadowCastingMode.Off;
            mark.receiveShadows = false;
            mark.emitting = false;
            var mm = KxShaders.NewParticle(false);
            mm.SetColor("_BaseColor", Color.white);
            mm.SetTexture("_BaseMap", Texture2D.whiteTexture);
            mark.material = mm;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.03f, 0.03f, 0.03f), 0f), new GradientColorKey(new Color(0.03f, 0.03f, 0.03f), 1f) },
                      new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.55f, 0.7f), new GradientAlphaKey(0f, 1f) });
            mark.colorGradient = g;

            // fumaça do pneu
            var sg = new GameObject("FumacaPneu");
            sg.transform.SetParent(transform, false);
            smoke = sg.AddComponent<ParticleSystem>();
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = smoke.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 160;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startColor = new Color(0.86f, 0.86f, 0.88f, 0.32f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.02f;
            var em = smoke.emission; em.rateOverTime = 0f;
            var shape = smoke.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;
            var sz = smoke.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 4f));
            var col = smoke.colorOverLifetime;
            col.enabled = true;
            var cg = new Gradient();
            cg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            col.color = cg;
            var r = sg.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            var sm = KxShaders.NewParticle(false);
            sm.SetColor("_BaseColor", Color.white);
            sm.SetTexture("_BaseMap", Blob());
            r.material = sm;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <param name="k">0..1: força da derrapagem agora (0 = parou de derrapar).</param>
        public void Tick(MotoController m, float k, float speed, float dt)
        {
            // ponto onde o pneu de trás toca o chão
            Vector3 p = m.transform.TransformPoint(0f, 0f, m.rearContactZ);
            if (Physics.Raycast(p + Vector3.up * 1f, Vector3.down, out RaycastHit h, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                p.y = h.point.y;
            Vector3 fwd = m.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            markT.SetPositionAndRotation(p + Vector3.up * 0.012f, Quaternion.LookRotation(Vector3.up, fwd));
            bool on = k > 0.2f;
            if (mark.emitting != on) mark.emitting = on;   // desligar deixa um vão: cada derrapagem é uma marca

            if (k > 0.05f && Time.timeScale > 0f)
            {
                smoke.transform.position = p + Vector3.up * 0.15f;
                smokeAcc += k * (12f + speed * 2.5f) * dt;
                int n = Mathf.FloorToInt(smokeAcc);
                if (n > 0) { smoke.Emit(Mathf.Min(n, 8)); smokeAcc -= n; }
            }
            else smokeAcc = 0f;
        }

        void OnDestroy()
        {
            if (markT != null) Destroy(markT.gameObject);
        }

        static Texture2D Blob()
        {
            if (blob != null) return blob;
            const int n = 64;
            blob = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    blob.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            blob.Apply();
            return blob;
        }
    }
}
