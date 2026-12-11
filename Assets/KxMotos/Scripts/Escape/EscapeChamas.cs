using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>Recursos compartilhados: ruído 3D, cores do óxido, materiais dos shaders do escapamento.</summary>
    public static class EscapeRecursos
    {
        static Texture3D ruido; static Texture2D tinta, nuvem;
        /// <summary>Ajuste único do brilho térmico ao tom da câmera do jogo.</summary>
        public const float Exposicao = 1f;
        public static Material Novo(string nome)
        {
            var b = Resources.Load<Material>("Escape/" + nome); if (b == null || b.shader == null || !b.shader.isSupported) { Debug.LogWarning("[KxMotos] Efeito de escapamento sem material: " + nome); return null; }
            var m = new Material(b) { name = nome, hideFlags = HideFlags.DontSave }; m.SetTexture("_KxRuido", Ruido); if (m.HasProperty("_KxTinta")) m.SetTexture("_KxTinta", Tinta); return m;
        }
        /// <summary>Ruído de valor em duas oitavas, periódico, 32³ em 8 bits (32 kB).</summary>
        public static Texture3D Ruido
        {
            get
            {
                if (ruido != null) return ruido; const int N = 32; var px = new byte[N * N * N]; var rng = new System.Random(4711); var a = Grade(rng, 8); var b = Grade(rng, 16);
                for (int z = 0, i = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++, i++) px[i] = (byte)(255f * Mathf.Clamp01((Amostra(a, 8, x / (float)N, y / (float)N, z / (float)N) * .65f + Amostra(b, 16, x / (float)N, y / (float)N, z / (float)N) * .35f - .5f) * 1.5f + .5f));
                ruido = new Texture3D(N, N, N, TextureFormat.R8, false) { name = "Ruído do escapamento", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave }; ruido.SetPixelData(px, 0); ruido.Apply(false, true); return ruido;
            }
        }
        static float[] Grade(System.Random r, int n) { var g = new float[n * n * n]; for (int i = 0; i < g.Length; i++) g[i] = (float)r.NextDouble(); return g; }
        static float Amostra(float[] g, int n, float u, float v, float w)
        {
            float x = u * n, y = v * n, z = w * n; int xi = (int)x, yi = (int)y, zi = (int)z; float S(float f) => f * f * (3f - 2f * f); float fx = S(x - xi), fy = S(y - yi), fz = S(z - zi); float G(int a, int b, int c) => g[a % n + n * (b % n + n * (c % n))];
            return Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(G(xi, yi, zi), G(xi + 1, yi, zi), fx), Mathf.Lerp(G(xi, yi + 1, zi), G(xi + 1, yi + 1, zi), fx), fy), Mathf.Lerp(Mathf.Lerp(G(xi, yi, zi + 1), G(xi + 1, yi, zi + 1), fx), Mathf.Lerp(G(xi, yi + 1, zi + 1), G(xi + 1, yi + 1, zi + 1), fx), fy), fz);
        }
        /// <summary>
        /// Cor do óxido pela temperatura máxima do metal, 200 a 800 °C. Linha 0, inox 304 (aquecido ao ar): palha 290-340, amarelo
        /// escuro 370, marrom 390, púrpura 420-450, azul 540, azul escuro 600. Linha 1, titânio: ouro ~385, púrpura ~412, azul ~440.
        /// São tons de superfície, multiplicam o reflexo: não emitem luz.
        /// </summary>
        public static Texture2D Tinta
        {
            get
            {
                if (tinta != null) return tinta;
                var inox = new (float t, Color c)[] { (200, Color.white), (270, Color.white), (290, K(1f, .955f, .83f)), (340, K(1f, .89f, .66f)), (370, K(.96f, .79f, .50f)), (390, K(.84f, .63f, .44f)), (420, K(.74f, .53f, .52f)), (450, K(.60f, .48f, .62f)), (540, K(.50f, .58f, .76f)), (600, K(.44f, .49f, .60f)), (700, K(.50f, .49f, .48f)), (800, K(.44f, .42f, .41f)) };
                var ti = new (float t, Color c)[] { (200, Color.white), (330, Color.white), (385, K(1f, .86f, .56f)), (412, K(.76f, .52f, .72f)), (440, K(.42f, .50f, .88f)), (500, K(.60f, .78f, .92f)), (560, K(.80f, .84f, .66f)), (640, K(.78f, .68f, .70f)), (800, K(.56f, .54f, .54f)) };
                tinta = new Texture2D(256, 2, TextureFormat.RGBA32, false, true) { name = "Cores do óxido", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
                for (int x = 0; x < 256; x++) { float t = 200f + x / 255f * 600f; tinta.SetPixel(x, 0, Em(inox, t)); tinta.SetPixel(x, 1, Em(ti, t)); }
                tinta.Apply(false, true); return tinta;
            }
        }
        static Color K(float r, float g, float b) => new Color(r, g, b);
        static Color Em((float t, Color c)[] l, float t) { for (int i = 1; i < l.Length; i++) if (t <= l[i].t) return Color.Lerp(l[i - 1].c, l[i].c, (t - l[i - 1].t) / (l[i].t - l[i - 1].t)); return l[l.Length - 1].c; }
        public static Texture2D Nuvem
        {
            get
            {
                if (nuvem != null) return nuvem; const int N = 64; var g = Grade(new System.Random(99), 8); nuvem = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Nuvem de vapor", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f, d = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), n = Amostra(g, 8, x / (float)N, y / (float)N, .3f) * .6f + Amostra(g, 8, x * 2f / N % 1f, y * 2f / N % 1f, .7f) * .4f; nuvem.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, d * 1.3f) * Mathf.Clamp01(n * 1.5f - .15f))); }
                nuvem.Apply(true, true); return nuvem;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { ruido = null; tinta = nuvem = null; }
    }

    /// <summary>
    /// Chamas de uma moto. Cada boca tem a sua: posição, direção e raio próprios. O volume nasce preso à boca e o gás já solto
    /// segue o ar (velocidade da moto e vento). Um conjunto fixo de vagas, sem alocação por evento.
    /// </summary>
    public sealed class EscapeChamas
    {
        struct Chama { public bool ativa, previa; public int boca; public float idade, injecao, duracao, semente, energia, riqueza, alcance, raio, atraso; }
        readonly EscapeSistema dono; readonly Chama[] vagas = new Chama[12]; MaterialPropertyBlock mpb; static Material mat; static Mesh caixa; Light luz; Color corLuz; float picoLuz, idadeLuz, durLuz; int bocaLuz;
        static int luzesNoQuadro, quadroLuzes; int proxima;
        public int Ativas { get; private set; } public int Total { get; private set; } public float UltimaDuracao { get; private set; } public float UltimoAlcance { get; private set; } public int UltimaBoca { get; private set; } = -1;
        static readonly int idBoca = Shader.PropertyToID("_KxMundoBoca"), idTempo = Shader.PropertyToID("_KxTempo"), idForma = Shader.PropertyToID("_KxForma"), idAr = Shader.PropertyToID("_KxAr"), idCorA = Shader.PropertyToID("_KxCorA"), idCorB = Shader.PropertyToID("_KxCorB"), idMin = Shader.PropertyToID("_KxMin"), idMax = Shader.PropertyToID("_KxMax");
        public EscapeChamas(EscapeSistema s) { dono = s; }

        public void Disparar(in EventoEscape ev, IReadOnlyList<ExhaustFx.Boca> bocas, int so, bool previa)
        {
            if (bocas == null || bocas.Count == 0) return; float claro = ev.chama > 0f ? ev.chama : ev.energia * .16f;   // sem chama por fora: só um clarão no fundo do cano
            if (ev.chama <= 0f && ev.energia < .12f) return; Total++;
            uint r = (uint)(ev.semente * 2654435761u) | 1u; float S() { r ^= r << 13; r ^= r >> 17; r ^= r << 5; return (r & 0xFFFF) / 65536f; }
            // bocas ligadas ao mesmo tubo dividem o gás, mas nunca igual: uma puxa mais, outra pode só clarear
            int forte = so >= 0 ? so : (int)(S() * bocas.Count) % bocas.Count; float soma = 0f;
            for (int i = 0; i < bocas.Count; i++)
            {
                if (so >= 0 && i != so) { continue; } float parte = i == forte ? 1f : bocas[i].ligada == bocas[forte].ligada ? .35f + .6f * S() : .15f + .55f * S(); parte *= bocas[i].peso;
                float ch = ev.chama * parte; bool visivel = ch > .07f; int pulsos = visivel ? Mathf.Max(1, (int)ev.pulsos) : 1;
                for (int p = 0; p < pulsos; p++)
                {
                    float f = p == 0 ? 1f : .75f - .22f * p; int v = Vaga(); if (v < 0) return; float e = visivel ? Mathf.Clamp01(ch * f) : 0f, raio = bocas[i].raio;
                    // alcance: alguns diâmetros da boca; um cano de 5 cm num evento forte passa de meio metro, um estalo fica em 10 cm
                    float alc = visivel ? raio * Mathf.Lerp(4.5f, 19f, Mathf.Pow(e, .8f)) * (.85f + .3f * S()) : raio * .9f, dur = Mathf.Clamp(ev.duracao * (visivel ? 1f : .7f) * (.8f + .4f * S()), .035f, .26f);
                    vagas[v] = new Chama { ativa = true, previa = previa, boca = i, idade = 0f, injecao = dur * (.34f + .14f * S()), duracao = dur, semente = S() * 13f + p * 1.7f, energia = Mathf.Max(.06f, visivel ? e : claro), riqueza = Mathf.Clamp01(ev.riqueza + .12f * (S() - .5f)), alcance = alc, raio = raio, atraso = (i == forte ? 0f : .004f + .010f * S()) + p * (.016f + .020f * S()) };
                    if (p == 0) { soma += e; if (i == forte) { UltimaDuracao = dur; UltimoAlcance = alc; UltimaBoca = i; } }
                }
            }
            Acender(ev, forte, soma, claro);
        }
        int Vaga()
        {
            int lim = Mathf.Min(vagas.Length, EscapeQualidade.ChamasPorMoto); for (int i = 0; i < lim; i++) if (!vagas[i].ativa) return i; proxima = (proxima + 1) % lim; return vagas[proxima].idade / vagas[proxima].duracao > .5f ? proxima : -1;
        }
        void Acender(in EventoEscape ev, int boca, float soma, float claro)
        {
            bocaLuz = boca; idadeLuz = 0f; durLuz = Mathf.Max(.05f, ev.duracao * .9f); picoLuz = soma > .05f ? Mathf.Lerp(.9f, 7.5f, Mathf.Clamp01(soma * .7f)) : claro * .6f; corLuz = Color.Lerp(new Color(.42f, .58f, 1f), new Color(1f, .60f, .27f), Mathf.SmoothStep(0f, 1f, (ev.riqueza - .25f) * 4f));
        }
        public void Parar() { for (int i = 0; i < vagas.Length; i++) vagas[i].ativa = false; Ativas = 0; picoLuz = 0f; if (luz != null) luz.enabled = false; }
        public void Destruir() { if (luz != null) Object.Destroy(luz.gameObject); }
        static Color Cor(EfeitoEscape e) => Color.Lerp(((Color)e.corA), Color.white, .12f);

        /// <summary>Clarão da queima nas paredes do cano (entra no material quente, sem luz extra).</summary>
        public Vector4 ClaraoInterno(EfeitoEscape e)
        {
            float f = 0f, riq = 0f; for (int i = 0; i < vagas.Length; i++) if (vagas[i].ativa && vagas[i].atraso <= 0f) { var c = vagas[i]; float k = Mathf.Clamp01(1f - c.idade / (c.injecao * 1.7f)); k *= k * c.energia; if (k > f) { f = k; riq = c.riqueza; } }
            var cor = e.colorida ? Cor(e) : Color.Lerp(new Color(.25f, .42f, 1f), new Color(1f, .56f, .20f), Mathf.SmoothStep(0f, 1f, (riq - .28f) * 5f)); cor = cor.linear * (f * 1.7f * e.intensidade); return new Vector4(cor.r, cor.g, cor.b, .30f + .5f * f);
        }

        public void Quadro(EscapeSistema s, EfeitoEscape efeito, bool original)
        {
            Ativas = 0; var ex = s.Moto.exhaust; if (original) efeito = EfeitoEscape.Padrao; bool perto = s.Distancia < EscapeQualidade.DistanciaChama; float dtJogo = Time.deltaTime, dtMenu = Time.timeScale < .01f ? Time.unscaledDeltaTime : dtJogo;
            for (int i = 0; i < vagas.Length; i++)
            {
                if (!vagas[i].ativa) continue; float dt = Mathf.Min(vagas[i].previa ? dtMenu : dtJogo, .034f);
                if (vagas[i].atraso > 0f) { vagas[i].atraso -= dt; if (vagas[i].atraso > 0f) continue; } else vagas[i].idade += dt;
                if (vagas[i].idade >= vagas[i].duracao || vagas[i].boca >= ex.Bocas.Count) { vagas[i].ativa = false; continue; }
                Ativas++; if (perto || vagas[i].previa) Desenhar(s, ex, vagas[i], efeito);
            }
            Luz(s, ex, efeito, dtMenu);
        }

        void Desenhar(EscapeSistema s, ExhaustFx ex, in Chama c, in EfeitoEscape e)
        {
            if (mat == null) { mat = EscapeRecursos.Novo("kx_escape_chama"); if (mat == null) return; }
            mat.SetFloat("_KxPassos", EscapeQualidade.Passos); bool prof = EscapeQualidade.Profundidade; if (prof != mat.IsKeywordEnabled("_KX_PROF")) { if (prof) mat.EnableKeyword("_KX_PROF"); else mat.DisableKeyword("_KX_PROF"); }
            if (caixa == null) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); caixa = g.GetComponent<MeshFilter>().sharedMesh; if (Application.isPlaying) Object.Destroy(g); else Object.DestroyImmediate(g); }
            if (mpb == null) mpb = new MaterialPropertyBlock(); ex.Pose(c.boca, out var p, out var q);
            // o ar visto pela boca: atrás da moto o vácuo carrega parte do ar junto (70 %)
            var ar = Quaternion.Inverse(q) * ((EscapeAmbiente.Vento - s.Moto.BodyVelocity) * .7f); ar = Vector3.ClampMagnitude(ar, 45f); if (ar.z < -3f) ar.z = -3f;
            float tau = Mathf.Lerp(.038f, .062f, c.energia), a = c.idade, lev = a - tau * (1f - Mathf.Exp(-a / tau)), z = c.alcance * (1f - Mathf.Exp(-a / tau)); var d = ar * lev;
            float R = c.raio * 1.5f + (z + Mathf.Abs(d.z)) * .27f + .03f; var mn = Vector3.Min(Vector3.zero, new Vector3(d.x, d.y, 0f)) - new Vector3(R, R, 0f); var mx = Vector3.Max(Vector3.zero, new Vector3(d.x, d.y, 0f)) + new Vector3(R, R, 0f); mn.z = .0005f; mx.z = Mathf.Max(.03f, (z + Mathf.Max(0f, d.z)) * 1.2f + .02f);
            mpb.SetMatrix(idBoca, Matrix4x4.TRS(p, q, Vector3.one).inverse); mpb.SetVector(idTempo, new Vector4(a, c.injecao, c.duracao, c.semente)); mpb.SetVector(idForma, new Vector4(c.raio, c.alcance, tau, c.energia)); mpb.SetVector(idAr, new Vector4(ar.x, ar.y, ar.z, c.riqueza)); mpb.SetVector(idMin, mn); mpb.SetVector(idMax, mx);
            var ca = ((Color)e.corA).linear; var cb = ((Color)e.corB).linear; mpb.SetVector(idCorA, new Vector4(ca.r, ca.g, ca.b, e.colorida ? 1f : 0f)); mpb.SetVector(idCorB, new Vector4(cb.r, cb.g, cb.b, e.intensidade));
            var m = Matrix4x4.TRS(p + q * ((mn + mx) * .5f), q, mx - mn); var rp = new RenderParams(mat) { matProps = mpb, layer = 2, worldBounds = new Bounds(p + q * ((mn + mx) * .5f), Vector3.one * (mx - mn).magnitude), shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }; Graphics.RenderMesh(rp, caixa, 0, m);
        }

        void Luz(EscapeSistema s, ExhaustFx ex, in EfeitoEscape e, float dt)
        {
            if (picoLuz <= 0f) { if (luz != null && luz.enabled) luz.enabled = false; return; }
            idadeLuz += dt; float k = 1f - idadeLuz / durLuz; if (k <= 0f || bocaLuz >= ex.Bocas.Count) { picoLuz = 0f; if (luz != null) luz.enabled = false; return; }
            if (quadroLuzes != Time.frameCount) { quadroLuzes = Time.frameCount; luzesNoQuadro = 0; } if (s.Distancia > EscapeQualidade.DistanciaChama * .6f || luzesNoQuadro >= EscapeQualidade.Luzes) { if (luz != null) luz.enabled = false; return; } luzesNoQuadro++;
            if (luz == null) { var g = new GameObject("Luz da chama") { layer = 2 }; g.transform.SetParent(s.transform, false); g.AddComponent<ExhaustFxMarca>(); luz = g.AddComponent<Light>(); luz.type = LightType.Point; luz.renderMode = LightRenderMode.ForcePixel; }
            luz.shadows = EscapeQualidade.SombraDaChama && !s.Moto.remote ? LightShadows.Hard : LightShadows.None; luz.shadowNearPlane = .05f; ex.Pose(bocaLuz, out var p, out var q);
            // fica no meio da chama, fora do metal: ilumina ponteira, rabeta, roda, balança e o asfalto perto dela
            luz.transform.position = p + q * Vector3.forward * (.05f + .05f * picoLuz / 7.5f); float tremor = .82f + .36f * Mathf.PerlinNoise(idadeLuz * 70f, picoLuz); luz.color = e.colorida ? Cor(e) : corLuz; luz.range = Mathf.Lerp(.35f, 2.6f, Mathf.Clamp01(picoLuz / 7.5f)); luz.intensity = picoLuz * k * k * tremor * e.intensidade * .22f; luz.enabled = true;
        }
        public Light LuzAtual => luz;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { mat = null; caixa = null; luzesNoQuadro = 0; }
    }
}
