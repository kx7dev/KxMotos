using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Faísca de metal e raspa de plástico no ponto exato do contato (MotoRaspagem). Cada grão nasce com uma fração da
    /// velocidade da peça: visto da moto corre para trás, junto ao asfalto, com ricochete curto. A quantidade acompanha metal,
    /// piso, carga, velocidade e o tempo encostado; batida rápida solta poucos grãos. Sem luz extra e sem chama.
    /// Um só par de sistemas por moto, com teto de partículas, reaproveitado para todos os pontos.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class ScrapeFx : MonoBehaviour
    {
        public EngineAudio engineAudio;
        public Rigidbody body;
        [System.NonSerialized] public MotoController moto;
        ParticleSystem sparks, poeira; Material material, materialPoeira; float nivel, tom = 1f, pedidoNivel, pedidoTom, pesoTom, restoF, restoP; uint rng = 98731;
        float Rand() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return (rng & 0xFFFFFF) / 16777216f; }
        /// <summary>Grãos emitidos desde o início (testes).</summary>
        public int TotalFaiscas { get; private set; }
        public int TotalPoeira { get; private set; }
        public int Vivas => (sparks != null ? sparks.particleCount : 0) + (poeira != null ? poeira.particleCount : 0);

        void Awake()
        {
            sparks = Sistema("FaiscasDeContato", 240); var m = sparks.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.08f, .14f); m.startSize = new ParticleSystem.MinMaxCurve(.0018f, .0040f); m.startColor = Color.white; m.gravityModifier = 1.1f;
            var col = sparks.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .90f, .66f), 0f), new GradientColorKey(new Color(1f, .62f, .22f), .35f), new GradientColorKey(new Color(.85f, .22f, .04f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.75f, .5f), new GradientAlphaKey(0f, 1f) }); col.color = g;
            var c = sparks.collision; c.enabled = true; c.type = ParticleSystemCollisionType.World; c.quality = ParticleSystemCollisionQuality.Low; c.dampen = .35f; c.bounce = .38f; c.lifetimeLoss = .25f; c.radiusScale = .5f; c.collidesWith = ~(1 << 2); c.maxCollisionShapes = 32;
            var r = sparks.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .0065f; r.lengthScale = 1.2f; r.minParticleSize = .0011f;   // da câmera de trás o grão não pode sumir entre dois pixels
            material = KxShaders.NewParticle(true); material.SetTexture("_BaseMap", TexturasEfeito.Faisca); r.sharedMaterial = material;
            poeira = Sistema("ResiduoDaRaspagem", 48); var d = poeira.main; d.startLifetime = new ParticleSystem.MinMaxCurve(.10f, .34f); d.startSize = new ParticleSystem.MinMaxCurve(.008f, .026f); d.startColor = new Color(.36f, .34f, .31f, .13f); d.gravityModifier = .12f;
            var pr = poeira.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Billboard; materialPoeira = KxShaders.NewParticle(false); materialPoeira.SetColor("_BaseColor", Color.white); materialPoeira.SetTexture("_BaseMap", TexturasEfeito.Faisca); pr.sharedMaterial = materialPoeira;
            var pc = poeira.colorOverLifetime; pc.enabled = true; var pg = new Gradient(); pg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(.6f, 0f), new GradientAlphaKey(0f, 1f) }); pc.color = pg;
            var ps = poeira.sizeOverLifetime; ps.enabled = true; ps.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 1.6f));
        }
        ParticleSystem Sistema(string nome, int max)
        {
            var go = new GameObject(nome); go.layer = 2; go.transform.SetParent(transform, false); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.duration = .25f; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var e = ps.emission; e.enabled = false; var s = ps.shape; s.enabled = false; var r = ps.GetComponent<ParticleSystemRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return ps;
        }

        /// <summary>Potência da raspada 0..1: força vezes velocidade, já com o "esquenta" dos primeiros instantes.</summary>
        static float Potencia(float carga, float v, float tempo) => Mathf.Clamp01(carga) * Mathf.Clamp01((v - 1f) / 17f) * Mathf.Lerp(.22f, 1f, Mathf.Clamp01(tempo / .22f));

        /// <summary>Um ponto raspando neste quadro. Devolve quantas faíscas por segundo ele está soltando.</summary>
        public float Contato(Vector3 ponto, Vector3 normal, Vector3 v, float carga, float metal, float faiscamento, float abrasao, float tempo)
        {
            if (!isActiveAndEnabled || !float.IsFinite(ponto.x + ponto.y + ponto.z + v.x + v.y + v.z + carga)) return 0f; float dt = Mathf.Min(Time.deltaTime, .05f), vt = v.magnitude; if (vt < .5f || dt <= 0f) return 0f;
            normal = normal.sqrMagnitude > .01f ? normal.normalized : Vector3.up; metal = Mathf.Clamp01(metal); float p = Potencia(carga, vt, tempo); var dir = v / vt; var lado = Vector3.Cross(normal, dir);
            float porSegundo = metal < .08f || faiscamento <= 0f ? 0f : metal * faiscamento * (9f + 950f * Mathf.Pow(p, 1.25f)), pPoeira = (1f - metal * .8f) * Mathf.Max(abrasao, .3f) * (6f + 46f * p);
            restoF += porSegundo * dt; restoP += pPoeira * dt; int n = Mathf.Min(40, (int)restoF), d = Mathf.Min(3, (int)restoP); restoF -= (int)restoF; restoP -= (int)restoP;
            if (n > 0)
            {
                if (!sparks.isPlaying) sparks.Play(false); float brilho = Mathf.Lerp(3.4f, 2.4f, KxCicloDia.Noite);
                for (int i = 0; i < n; i++)
                {
                    // maioria rente ao chão; uma em cada dez pula mais alto
                    float alto = Rand() < .10f ? 1.4f + 1.5f * Rand() : .15f + .9f * Rand() * Rand(), abre = (Rand() + Rand() - 1f); float quente = .55f + .75f * Rand();
                    sparks.Emit(new ParticleSystem.EmitParams { position = ponto + normal * .002f + lado * ((Rand() - .5f) * .010f) - dir * (vt * dt * Rand()), velocity = v * (.10f + .34f * Rand()) + normal * alto * (.6f + .5f * p) + lado * (abre * (.5f + .055f * vt)), startColor = new Color(quente, quente, quente, 1f), applyShapeToPosition = false }, 1);
                }
                material.SetColor("_BaseColor", new Color(brilho, brilho * .92f, brilho * .80f, 1f)); TotalFaiscas += n;
            }
            if (d > 0)
            {
                if (!poeira.isPlaying) poeira.Play(false);
                for (int i = 0; i < d; i++) poeira.Emit(new ParticleSystem.EmitParams { position = ponto + normal * .006f + lado * ((Rand() - .5f) * .02f), velocity = v * (.12f + .18f * Rand()) + normal * (.10f + .35f * Rand()) + lado * ((Rand() - .5f) * .7f), applyShapeToPosition = false }, 1); TotalPoeira += d;
            }
            float som = Mathf.Lerp(.10f, .30f, metal) * Mathf.Clamp01(.25f + p) * Mathf.Clamp01(vt / 5f) * Mathf.Lerp(.35f, 1f, abrasao); pedidoNivel = Mathf.Max(pedidoNivel, som); pedidoTom += metal * som; pesoTom += som; return porSegundo;
        }
        /// <summary>Compatibilidade: ponto raspando na velocidade da moto.</summary>
        public void Scrape(Vector3 ponto, float k, Vector3 normal, float metal = 1f) { if (float.IsFinite(k) && k > 0f) Contato(ponto, normal, Vector3.ProjectOnPlane(moto != null ? moto.BodyVelocity : body != null ? body.linearVelocity : Vector3.zero, normal.sqrMagnitude > .01f ? normal.normalized : Vector3.up), k, metal, 1f, 1f, .3f); }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (pesoTom > 0f) tom = pedidoTom / pesoTom; nivel = pedidoNivel > nivel ? Mathf.MoveTowards(nivel, pedidoNivel, dt * 6f) : Mathf.MoveTowards(nivel, pedidoNivel, dt * 3.2f); pedidoNivel = pedidoTom = pesoTom = 0f;
            if (engineAudio != null) { engineAudio.scrapeTom = tom; engineAudio.scrape = nivel; }
        }
        /// <summary>Apaga o que estiver no ar (teletransporte, troca de peça ou de moto).</summary>
        public void Limpar()
        {
            nivel = pedidoNivel = pedidoTom = pesoTom = restoF = restoP = 0f; if (sparks != null) sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); if (poeira != null) poeira.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); if (engineAudio != null) engineAudio.scrape = 0f;
        }
        void OnDisable() => Limpar();
        void OnDestroy() { if (material != null) Destroy(material); if (materialPoeira != null) Destroy(materialPoeira); }
    }
}
