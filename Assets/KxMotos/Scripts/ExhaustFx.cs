using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Pipocos e estouros na boca do escapamento.
    /// Pipoco: chama curta azulada que vira laranja. Estouro (k alto): chama maior, faíscas,
    /// um pouco de fumaça e clarão forte. O objeto aponta (eixo Z) na direção da saída do cano.
    /// </summary>
    public class ExhaustFx : MonoBehaviour
    {
        public EngineAudio engineAudio;
        public ChaseCamera chaseCamera;

        Light flash;
        ParticleSystem flame, sparks, smoke;
        float flashT, flashDur = 0.06f, flashPeak;
        static Texture2D blobTex;

        void Awake()
        {
            var lightGo = new GameObject("PopFlash");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.05f, 0.12f);
            flash = lightGo.AddComponent<Light>();
            flash.type = LightType.Point;
            flash.color = new Color(1f, 0.55f, 0.2f);
            flash.range = 3f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;

            flame = MakeFlame();
            sparks = MakeSparks();
            smoke = MakeSmoke();
        }

        // ------------------------------------------------------------------ partículas
        ParticleSystem NewSystem(string name, bool local, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.2f;
            main.maxParticles = max;
            main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 0f;
            return ps;
        }

        ParticleSystem MakeFlame()
        {
            // espaço local: a chama fica presa na ponteira mesmo com a moto a 200 km/h
            var ps = NewSystem("Chama", true, 128);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.12f);
            main.startColor = Color.white;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.018f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.55f, 0.7f, 1f), 0f),     // núcleo azulado (combustão)
                    new GradientColorKey(new Color(1f, 0.78f, 0.38f), 0.18f), // amarelo
                    new GradientColorKey(new Color(1f, 0.38f, 0.06f), 0.55f), // laranja
                    new GradientColorKey(new Color(0.55f, 0.08f, 0.02f), 1f)  // vermelho escuro
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.02f;
            r.lengthScale = 1.8f;
            r.material = ParticleMat(true, 3.2f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        ParticleSystem MakeSparks()
        {
            var ps = NewSystem("Faiscas", false, 96);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.45f, 0.1f));
            main.gravityModifier = 1.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.02f;

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.9f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var c = ps.collision;
            c.enabled = true;
            c.type = ParticleSystemCollisionType.World;
            c.quality = ParticleSystemCollisionQuality.Low;
            c.dampen = 0.5f;
            c.bounce = 0.3f;
            c.collidesWith = ~(1 << 2);

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 1f;
            r.material = ParticleMat(true, 4f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        ParticleSystem MakeSmoke()
        {
            var ps = NewSystem("Fumaca", false, 24);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            main.startColor = new Color(0.55f, 0.55f, 0.57f, 0.22f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.03f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.03f;

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.5f);

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 3f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.material = ParticleMat(false, 1f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static Material ParticleMat(bool additive, float hdr)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", additive ? (int)BlendMode.One : (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.EnableKeyword("_BLENDMODE_ALPHA");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(hdr, hdr, hdr, 1f)); // acima de 1: brilha com o Bloom
            m.SetTexture("_BaseMap", BlobTexture());
            return m;
        }

        static Texture2D BlobTexture()
        {
            if (blobTex != null) return blobTex;
            const int n = 64;
            blobTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    blobTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            blobTex.Apply();
            return blobTex;
        }

        // ------------------------------------------------------------------ pipoco / estouro
        /// <param name="k">0..1. Acima de 0,85 vira estouro (bang).</param>
        public void Pop(float k)
        {
            k = Mathf.Clamp01(k);
            bool bang = k > 0.85f;
            engineAudio?.QueuePop(k);

            var main = flame.main;
            main.startSpeedMultiplier = bang ? 1.5f : 1f;
            main.startSizeMultiplier = bang ? 1.45f : 1f;
            flame.Emit(Mathf.RoundToInt(6 + k * 14 + (bang ? 10 : 0)));

            if (k > 0.65f) sparks.Emit(Mathf.RoundToInt((k - 0.5f) * (bang ? 30f : 12f)));
            if (bang) smoke.Emit(Random.Range(1, 3));

            flashDur = bang ? 0.09f : 0.05f;
            flashT = flashDur;
            flashPeak = bang ? 45f * k : 22f * k;
            flash.range = bang ? 4.5f : 2.2f + 1.5f * k;
            flash.color = bang ? new Color(1f, 0.7f, 0.35f) : new Color(1f, 0.5f, 0.18f);

            chaseCamera?.Shake((bang ? 0.06f : 0.03f) * k);
        }

        void Update()
        {
            if (flashT > 0f)
            {
                flashT -= Time.deltaTime;
                float x = Mathf.Clamp01(flashT / flashDur);
                flash.intensity = flashPeak * x * x;
            }
            else flash.intensity = 0f;
        }
    }
}
