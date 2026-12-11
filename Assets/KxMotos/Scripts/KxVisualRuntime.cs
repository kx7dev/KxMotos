using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Visual realista em tempo de execução (criado pelo RenderSetup). Só mexe em aparência:
    /// nada de física, hierarquia, pivôs ou posições da moto e do piloto.
    ///  - PC: céu HDRI 4K (Resources/Visual/ceu_kloofendal_4k, se existir), sol com sombra cheia (a luz do céu e o SSAO
    ///    fazem o preenchimento) e um reflection probe que acompanha a moto (a pintura e o cromado refletem a rua de
    ///    verdade, não só o céu). O probe obedece à opção "Reflexos em tempo real" do menu de gráficos.
    ///  - PC e celular: acabamento físico dos materiais das motos (KxAcabamentoMoto), com pintura em verniz e flocos
    ///    metálicos só no PC.
    /// </summary>
    public class KxVisualRuntime : MonoBehaviour
    {
        public static KxVisualRuntime Instance { get; private set; }

        ReflectionProbe probe;
        int renderId = -1;
        Vector3 ultimoPonto = new Vector3(1e9f, 0f, 0f);
        float proximaVarredura;

        public static void Criar(GameObject dono)
        {
            if (Instance != null) return;
            // -kxSemVisual: desliga tudo isto (comparação A/B nos testes de postura e para isolar problemas)
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kxSemVisual") >= 0) return;
            Instance = dono.AddComponent<KxVisualRuntime>();
        }

        void Start()
        {
            bool mobile = Application.isMobilePlatform;
            if (!mobile)
            {
                // céu 4K: mesmo HDRI (Poly Haven, CC0), mais nitidez nas nuvens
                var ceu4k = Resources.Load<Texture2D>("Visual/ceu_kloofendal_4k");
                if (ceu4k != null && RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_MainTex"))
                {
                    RenderSettings.skybox.SetTexture("_MainTex", ceu4k);
                    DynamicGI.UpdateEnvironment();
                    var ceuProbe = GameObject.Find("ReflexoCeu");
                    if (ceuProbe != null && ceuProbe.TryGetComponent<ReflectionProbe>(out var rp)) rp.RenderProbe();
                }
                foreach (var l in FindObjectsByType<Light>())
                {
                    if (l.type != LightType.Directional || !l.enabled) continue;
                    l.shadowStrength = 1f;                         // sombra cheia: o preenchimento vem do céu (ambiente) e do SSAO
                    l.color = new Color(1f, 0.955f, 0.885f);       // sol de meio de tarde (~5300 K), coerente com o HDRI
                }
                var go = new GameObject("ReflexoMoto");
                go.transform.SetParent(transform, false);
                probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;   // uma face por quadro: sem engasgo
                probe.resolution = 128;
                probe.size = new Vector3(36f, 14f, 36f);
                probe.blendDistance = 6f;
                probe.importance = 5;
                probe.hdr = true;
                probe.nearClipPlane = 1.7f;     // a própria moto e o piloto ficam fora do reflexo
                probe.farClipPlane = 140f;
                probe.shadowDistance = 30f;
                probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                probe.cullingMask = ~(1 << 2 | 1 << 5);   // sem Ignore Raycast e UI
            }
            // bloom com teto: nenhum ponto isolado muito forte (reflexo de 1 pixel, luz colada numa peça) vira bola de luz.
            // Céu, sol, postes, janelas e faróis continuam brilhando (ficam bem abaixo disso na imagem).
            var rs = RenderSetup.Instance;
            if (rs != null && rs.bloom != null) rs.bloom.clamp.Override(16f);
            // dia e noite: sol, céu, lua, postes, janelas e farol (KxCicloDia.cs) — depois do céu 4K acima
            KxCicloDia.Criar(gameObject);
            // vento nas árvores e grama 3D perto da câmera (KxVegetacao.cs)
            KxVegetacao.Criar(gameObject);
        }

        void LateUpdate()
        {
            // acabamento das motos (inclusive as dos outros jogadores e depois de trocar de moto)
            if (Time.unscaledTime >= proximaVarredura)
            {
                proximaVarredura = Time.unscaledTime + 0.5f;
                foreach (var m in FindObjectsByType<MotoController>()) { KxAcabamentoMoto.Aplicar(m.gameObject); KxPainelOLED.Garantir(m); KxIluminacaoMoto.Garantir(m); EscapeSistema.Garantir(m); }
            }

            if (probe == null) return;
            bool ligado = QualitySettings.realtimeReflectionProbes;
            probe.enabled = ligado;
            var moto = KxGame.Instance != null ? KxGame.Instance.LocalMoto : null;
            if (!ligado || moto == null) return;
            var alvo = moto.transform.position + Vector3.up * 1.2f;
            probe.transform.position = alvo;
            // renderiza de novo quando a anterior terminou e a moto andou (uma face por quadro)
            if ((renderId < 0 || probe.IsFinishedRendering(renderId)) && (alvo - ultimoPonto).sqrMagnitude > 4f)
            {
                renderId = probe.RenderProbe();
                ultimoPonto = alvo;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
    }

    /// <summary>
    /// Materiais das motos com acabamento de verdade, no shader KxMotos/MotoRealista, pelo nome do material/textura/peça:
    /// cromado (metal 1, lisura 0,93), alumínio escovado, borracha fosca com micro-relevo, couro do banco,
    /// plástico preto acetinado e pintura com flocos metálicos sob o verniz (Complex Lit, só PC).
    /// Os materiais são copiados antes de mudar (nada é gravado nos assets); só a pintura do jogo (MotoVisual.Paint)
    /// muda no lugar, para o menu de cor continuar valendo. Farol, lanterna, piscas e vidros não mudam.
    /// </summary>
    public static class KxAcabamentoMoto
    {
        static readonly HashSet<Material> prontos = new HashSet<Material>();
        static readonly Dictionary<Material, Material> copias = new Dictionary<Material, Material>();
        static readonly HashSet<int> raizesFeitas = new HashSet<int>();
        static Texture2D flocos, escovado, borracha;
        static bool carregou;

        enum Acab { Nenhum, Outro, Cromado, Aluminio, Borracha, Couro, Plastico, Pintura, Atlas }

        static readonly (Acab a, string[] chaves)[] Regras =
        {
            (Acab.Nenhum, new[] { "glass", "vidro", "lens", "lente", "visor", "viseira", "farol", "lanterna", "pisca", "light", "led", "emiss", "display", "painel", "dash" }),
            (Acab.Borracha, new[] { "tire", "tyre", "pneu", "rubber", "borracha", "grip", "manopla" }),
            (Acab.Cromado, new[] { "chrome", "cromo", "cromad", "mirror", "espelho", "ponteira", "exhaust", "escap" }),
            (Acab.Aluminio, new[] { "alum", "rim", "roda", "wheel", "disc", "disco", "brake", "freio", "fork", "garfo", "swing", "balanca", "engine", "motor", "metal", "steel", "aco" }),
            (Acab.Couro, new[] { "seat", "banco", "assento", "leather", "couro" }),
            (Acab.Plastico, new[] { "plastic", "plastico", "pretobrilho", "black", "preto" }),
            (Acab.Pintura, new[] { "pintura", "paint", "carpaint", "body", "tank", "tanque", "fairing", "carenagem" }),
        };

        // materiais criados em jogo para uma moto só: liberados quando ela sai de cena
        static readonly HashSet<Material> criados = new HashSet<Material>();
        static readonly Dictionary<Material, Material> origemDe = new Dictionary<Material, Material>();
        internal static Material Registrar(Material m) { criados.Add(m); return m; }
        public static int Criados => criados.Count;
        /// <summary>Destrói os materiais que pertencem só a esta moto (troca de moto, jogador que saiu).</summary>
        public static void Liberar(IEnumerable<GameObject> raizes)
        {
            var alvo = new HashSet<Material>();
            foreach (var g in raizes) if (g != null) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null) { if (criados.Contains(m)) alvo.Add(m); if (origemDe.TryGetValue(m, out var o) && o != null && criados.Contains(o)) { alvo.Add(m); alvo.Add(o); } }
            foreach (var m in alvo) { criados.Remove(m); prontos.Remove(m); copias.Remove(m); origemDe.Remove(m); Object.Destroy(m); }
            var mortos = new List<Material>(); foreach (var m in criados) if (m == null) mortos.Add(m); foreach (var m in mortos) criados.Remove(m);
        }

        /// <summary>Materiais criados para a moto que nenhuma peça acabou usando.</summary>
        internal static void DescartarSemUso(GameObject raiz, params Material[] lista)
        {
            var usados = new HashSet<Material>(); foreach (var r in raiz.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null) usados.Add(m);
            foreach (var m in lista) if (m != null && !usados.Contains(m)) { criados.Remove(m); Object.Destroy(m); }
        }

        static readonly string[] NomesPintura = { "cor tanque", "cor lateral", "cor traseira", "cor mascara", "cor asa", "lataria", "basecolor" };
        /// <summary>Tinta de fábrica das motos importadas (o nome do material diz a região).</summary>
        public static bool EhPintura(string nome) { nome = Norm(nome); foreach (var c in NomesPintura) if (nome.StartsWith(c)) return true; return nome.StartsWith("pintura") || nome.StartsWith("rgbd40000") || nome.StartsWith("material.015") || nome.StartsWith("mvls"); }
        static bool EhAtlas(string nome) { nome = Norm(nome); return nome.StartsWith("xj6") || nome.StartsWith("parte preta") || nome.StartsWith("guid") || nome == "motor" || nome.StartsWith("motor ("); }

        static void Carregar()
        {
            if (carregou) return;
            carregou = true;
            flocos = Resources.Load<Texture2D>("Visual/kx_moto_flocos_normal");
            escovado = Resources.Load<Texture2D>("Visual/kx_moto_escovado_normal");
            borracha = Resources.Load<Texture2D>("Visual/kx_moto_borracha_normal");
        }

        static string Norm(string s) => string.IsNullOrEmpty(s) ? "" : s.ToLowerInvariant();

        static Acab Classificar(Material m, Renderer r)
        {
            if (EhPintura(m.name)) return Acab.Pintura; if (EhAtlas(m.name)) return Acab.Atlas;
            string nome = Norm(m.name);
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) nome += " " + Norm(m.GetTexture("_BaseMap").name);
            string peca = Norm(r.name) + " " + (r.transform.parent != null ? Norm(r.transform.parent.name) : "");
            foreach (var (a, ch) in Regras) foreach (var c in ch) if (nome.Contains(c)) return a;
            foreach (var (a, ch) in Regras) foreach (var c in ch) if (peca.Contains(c)) return a;
            return Acab.Outro;
        }

        public static void Aplicar(GameObject raiz)
        {
            if (raiz == null) return;
            Carregar();
            bool mobile = Application.isMobilePlatform;
            foreach (var r in raiz.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!r.gameObject.activeInHierarchy) continue;   // peça guardada ou moto antiga saindo de cena: trata quando (e se) aparecer
                if (r.GetComponentInParent<Rider>() != null) continue;   // piloto e garupa ficam como estão
                if (r.GetComponentInParent<EscapePeca>() != null) continue;   // escapamentos modelados já têm o material físico certo
                var mats = r.sharedMaterials;
                bool mudou = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || prontos.Contains(m)) continue;
                    if (copias.TryGetValue(m, out var c)) { mats[i] = c; mudou = true; continue; }
                    if (m.renderQueue >= 2900) { prontos.Add(m); continue; }   // vidro, lente, viseira
                    var a = Classificar(m, r);
                    if (a == Acab.Nenhum) { prontos.Add(m); continue; }
                    // a pintura do jogo (MotoVisual.Paint) muda no lugar, para o menu de cor continuar valendo;
                    // o resto é copiado antes de mudar (nunca altera um material de arquivo do projeto)
                    var alvo = m.name == "Pintura" ? m : new Material(m) { name = m.name + " (acabamento)" };
                    Acabar(alvo, a, mobile);
                    prontos.Add(alvo);
                    ParaMoto(alvo, a, mobile);
                    if (alvo != m) { copias[m] = alvo; origemDe[alvo] = m; mats[i] = alvo; mudou = true; }
                }
                if (mudou) r.sharedMaterials = mats;
            }
        }

        /// <summary>Passa para o shader das motos guardando texturas, cor, relevo e recorte do material original.</summary>
        static void ParaMoto(Material m, Acab a, bool mobile)
        {
            var s = KxShaders.Moto; if (s == null || m.shader == s || !m.shader.name.StartsWith("Universal Render Pipeline/") || !m.HasProperty("_BaseMap")) return;
            bool relevo = m.IsKeywordEnabled("_NORMALMAP") && m.GetTexture("_BumpMap") != null, brilho = m.IsKeywordEnabled("_EMISSION"), recorte = m.IsKeywordEnabled("_ALPHATEST_ON"), mascara = m.IsKeywordEnabled("_METALLICSPECGLOSSMAP") && m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null; int fila = m.renderQueue;
            m.shader = s; var k = new List<string>(); if (relevo) k.Add("_NORMALMAP"); if (brilho) k.Add("_EMISSION"); if (recorte) k.Add("_ALPHATEST_ON"); if (!mobile) k.Add("_CLEARCOAT"); m.shaderKeywords = k.ToArray(); m.renderQueue = recorte ? fila : -1; m.enableInstancing = true;
            m.SetFloat("_UsaMascara", mascara ? 1f : 0f); m.SetFloat("_Surface", 0f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 0f); m.SetFloat("_ZWrite", 1f); m.SetFloat("_MapaMistura", 1f);
            if (a == Acab.Pintura) { m.SetFloat("_Verniz", 1f); m.SetFloat("_VernizLisura", .955f); m.SetFloat("_Metallic", Mathf.Min(m.GetFloat("_Metallic"), .30f)); m.SetFloat("_Smoothness", .58f); m.SetFloat("_Flocos", .22f); if (m.GetTexture("_BaseMap") != null) m.SetFloat("_MapaMistura", 0f); }   // a textura dessas motos é só sombra pintada
            if (a == Acab.Atlas) m.SetFloat("_PbrDoMapa", 1f);
        }

        static void Set(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }

        static void Normal(Material m, Texture2D t, float escala, float forca)
        {
            if (t == null || !m.HasProperty("_BumpMap") || m.GetTexture("_BumpMap") != null) return;   // não troca o relevo do modelo
            m.SetTexture("_BumpMap", t);
            Set(m, "_BumpScale", forca);
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null) m.SetTextureScale("_BaseMap", new Vector2(escala, escala));
            else return;   // com textura de cor, a escala é a da cor: o micro-relevo não entra para não esticar
            m.EnableKeyword("_NORMALMAP");
        }

        static void Acabar(Material m, Acab a, bool mobile)
        {
            switch (a)
            {
                case Acab.Cromado:
                    Set(m, "_Metallic", 1f); Set(m, "_Smoothness", 0.93f);
                    if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); if (c.maxColorComponent < 0.5f) m.SetColor("_BaseColor", new Color(0.86f, 0.87f, 0.9f, c.a)); }
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    break;
                case Acab.Aluminio:
                    // só ajusta quem é metálico ou cinza claro (motor pintado de preto continua fosco)
                    if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") >= 0.3f)
                    {
                        Set(m, "_Smoothness", Mathf.Clamp(m.GetFloat("_Smoothness"), 0.55f, 0.72f));
                        if (!mobile) Normal(m, escovado, 6f, 0.25f);
                    }
                    break;
                case Acab.Borracha:
                    Set(m, "_Metallic", 0f); Set(m, "_Smoothness", 0.28f);
                    if (m.HasProperty("_BaseColor")) { var c = m.GetColor("_BaseColor"); if (c.maxColorComponent < 0.25f) m.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.038f, c.a)); }
                    if (!mobile) Normal(m, borracha, 10f, 0.35f);
                    break;
                case Acab.Couro:
                    Set(m, "_Metallic", 0f); Set(m, "_Smoothness", 0.36f);
                    break;
                case Acab.Plastico:
                    if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") < 0.3f) Set(m, "_Smoothness", Mathf.Clamp(m.GetFloat("_Smoothness"), 0.4f, 0.6f));
                    break;
                case Acab.Pintura:
                    // verniz já vem do MotoVisual.Paint (Complex Lit) no PC: soma os flocos metálicos sob o verniz
                    if (!mobile && m.IsKeywordEnabled("_CLEARCOAT")) Normal(m, flocos, 60f, 0.12f);
                    break;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar() { criados.Clear(); origemDe.Clear(); prontos.Clear(); copias.Clear(); raizesFeitas.Clear(); carregou = false; }
    }
}
