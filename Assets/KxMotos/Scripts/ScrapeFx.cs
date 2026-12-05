using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Faíscas de metal raspando no asfalto (rabeta no grau, pedaleira na curva, pé do piloto).
    /// Chame Scrape(ponto, intensidade) a cada quadro enquanto estiver encostando no chão.
    /// </summary>
    public class ScrapeFx : MonoBehaviour
    {
        public EngineAudio engineAudio;
        public Rigidbody body;

        ParticleSystem sparks;
        Light glow;
        float glowK, level, emitAcc;

        void Awake()
        {
            var go = new GameObject("Faiscas");
            go.transform.SetParent(transform, false);
            sparks = go.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.7f), new Color(1f, 0.55f, 0.15f));
            main.gravityModifier = 1.4f;
            var em = sparks.emission; em.rateOverTime = 0f;
            var shape = sparks.shape; shape.enabled = false;

            var col = sparks.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.55f, 0.1f), 0.4f), new GradientColorKey(new Color(0.8f, 0.15f, 0.02f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var c = sparks.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.dampen = 0.35f;
            c.bounce = 0.45f;
            c.lifetimeLoss = 0.2f;
            c.collidesWith = ~(1 << 2);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.035f;
            r.lengthScale = 1.2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.One);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(5f, 5f, 5f, 1f));
            r.material = m;

            var lg = new GameObject("BrilhoFaisca");
            lg.transform.SetParent(transform, false);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.6f, 0.2f);
            glow.range = 2.2f;
            glow.intensity = 0f;
            glow.shadows = LightShadows.None;
        }

        /// <param name="point">Ponto de contato no mundo.</param>
        /// <param name="k">0..1: força do contato.</param>
        public void Scrape(Vector3 point, float k)
        {
            Vector3 v = body != null ? body.linearVelocity : Vector3.zero;
            float speed = v.magnitude;
            if (speed < 1.2f) return;
            k = Mathf.Clamp01(k) * Mathf.Clamp01(speed / 8f);
            level = Mathf.Max(level, k);

            emitAcc += Time.deltaTime * (120f + 380f * k);
            int n = Mathf.FloorToInt(emitAcc);
            emitAcc -= n;
            Vector3 back = speed > 0.1f ? -v / speed : Vector3.back;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = point + Random.insideUnitSphere * 0.02f,
                    velocity = v * 0.55f + back * Random.Range(2f, 7f) + Vector3.up * Random.Range(0.3f, 2.2f) + Random.insideUnitSphere * 1.6f,
                    applyShapeToPosition = false
                };
                sparks.Emit(ep, 1);
            }
            glow.transform.position = point + Vector3.up * 0.1f;
            glowK = Mathf.Max(glowK, k);
        }

        void LateUpdate()
        {
            glow.intensity = glowK * Random.Range(3f, 9f);
            glowK = Mathf.MoveTowards(glowK, 0f, Time.deltaTime * 12f);
            if (engineAudio != null) engineAudio.scrape = level;
            level = Mathf.MoveTowards(level, 0f, Time.deltaTime * 10f);
        }
    }
}
