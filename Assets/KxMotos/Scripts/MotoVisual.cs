using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Prepara o modelo 3D da moto para o jogo:
    /// 1) transforma peças com "esqueleto" (SkinnedMesh) em peças fixas, para as rodas girarem certo;
    /// 2) troca os materiais do modelo (todos vinham transparentes e brancos) por materiais reais com cor.
    /// </summary>
    public static class MotoVisual
    {
        // Cor principal da pintura. Azul Yamaha "Race Blu".
        public static Color CorPintura = new Color(0.02f, 0.13f, 0.62f);

        public static void BakeSkinnedMeshes(GameObject root)
        {
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                Mesh baked;
                if (smr.sharedMesh.isReadable)
                {
                    baked = new Mesh { name = smr.sharedMesh.name + "_fixo" };
                    smr.BakeMesh(baked, true);
                    baked.RecalculateBounds();
                }
                else baked = smr.sharedMesh; // malha não legível: usa a pose original

                var go = new GameObject(smr.gameObject.name);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                if (smr.sharedMesh.isReadable)
                {
                    Vector3 ps = root.transform.lossyScale;
                    go.transform.localScale = new Vector3(1f / ps.x, 1f / ps.y, 1f / ps.z);
                }
                else go.transform.localScale = smr.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = baked;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = smr.sharedMaterials;
                smr.enabled = false;
            }
        }

        static Shader lit;
        static Material paintMat, headlightMat;
        static readonly Color HeadlightGlow = new Color(2.2f, 2.2f, 2.0f);
        public static bool HeadlightOn { get; private set; } = true;

        /// <summary>Liga/desliga o farol (botão do painel).</summary>
        public static void SetHeadlight(bool on)
        {
            HeadlightOn = on;
            if (headlightMat != null) headlightMat.SetColor("_EmissionColor", on ? HeadlightGlow : Color.black);
        }

        /// <summary>Troca a cor da pintura da moto (menu de pausa).</summary>
        public static void SetPaint(Color c)
        {
            CorPintura = c;
            if (paintMat != null) paintMat.SetColor("_BaseColor", c);
        }

        /// <summary>Converte materiais do pipeline antigo (Standard) para URP, mantendo texturas e cor.</summary>
        public static void ConvertToURP(GameObject root)
        {
            if (lit == null) lit = KxShaders.Lit;
            var cache = new System.Collections.Generic.Dictionary<Material, Material>();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null || src.shader == null) continue;
                    string sn = src.shader.name;
                    if (sn.StartsWith("Universal Render Pipeline") || sn.StartsWith("Shader Graphs")) continue;
                    if (!cache.TryGetValue(src, out var dst))
                    {
                        dst = new Material(lit) { name = src.name + "_URP", enableInstancing = true };
                        if (src.HasProperty("_MainTex") && src.GetTexture("_MainTex") != null)
                        {
                            dst.SetTexture("_BaseMap", src.GetTexture("_MainTex"));
                            dst.SetTextureScale("_BaseMap", src.GetTextureScale("_MainTex"));
                        }
                        if (src.HasProperty("_Color")) dst.SetColor("_BaseColor", src.GetColor("_Color"));
                        if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null)
                        {
                            dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                            dst.EnableKeyword("_NORMALMAP");
                        }
                        if (src.HasProperty("_OcclusionMap") && src.GetTexture("_OcclusionMap") != null)
                            dst.SetTexture("_OcclusionMap", src.GetTexture("_OcclusionMap"));
                        float gloss = src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.3f;
                        dst.SetFloat("_Smoothness", gloss);
                        dst.SetFloat("_Metallic", src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f);
                        bool transparent = src.name.ToLowerInvariant().Contains("glass") || (src.HasProperty("_Mode") && src.GetFloat("_Mode") >= 2f);
                        if (transparent)
                        {
                            var c = dst.GetColor("_BaseColor"); c.a = Mathf.Min(c.a, 0.35f); dst.SetColor("_BaseColor", c);
                            KxShaders.MakeTransparent(dst);
                            dst.SetFloat("_Smoothness", 0.95f);
                        }
                        cache[src] = dst;
                    }
                    mats[i] = dst;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Material Lit(string name, Color c, float smooth, float metal)
        {
            if (lit == null) lit = KxShaders.Lit;
            var m = KxAcabamentoMoto.Registrar(new Material(lit) { name = name, enableInstancing = true });
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Cull", 0f);       // o modelo original é dupla face: sem isso aparecem "buracos" nas peças
            m.doubleSidedGI = true;
            return m;
        }

        /// <summary>Pintura de moto de verdade: base metálica + camada de verniz por cima.</summary>
        static Material Paint(Color c)
        {
            if (KxShaders.Moto != null)
            {
                var t = KxAcabamentoMoto.Registrar(new Material(KxShaders.Moto) { name = "Pintura", enableInstancing = true });
                t.SetColor("_BaseColor", c); t.SetFloat("_Metallic", .30f); t.SetFloat("_Smoothness", .58f); t.SetFloat("_Verniz", 1f); t.SetFloat("_VernizLisura", .96f); t.SetFloat("_Flocos", .30f);
                t.SetFloat("_Cull", 0f); t.doubleSidedGI = true; if (!Application.isMobilePlatform) t.EnableKeyword("_CLEARCOAT"); return t;
            }
            // no celular: pintura metálica brilhante no Lit (o verniz do Complex Lit pesa e varia entre aparelhos)
            var complex = Application.isMobilePlatform ? null : KxShaders.ComplexLit;
            if (complex == null) return Lit("Pintura", c, 0.86f, 0.45f);
            var m = new Material(complex) { name = "Pintura", enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", 0.55f);
            m.SetFloat("_Smoothness", 0.62f);
            if (m.HasProperty("_ClearCoat")) m.SetFloat("_ClearCoat", 1f);
            m.SetFloat("_ClearCoatMask", 1f);
            m.SetFloat("_ClearCoatSmoothness", 0.96f);
            m.EnableKeyword("_CLEARCOAT");
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            return m;
        }

        static bool NameHas(Component c, string part) =>
            c.gameObject.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>
        /// O modelo tem peças repetidas uma em cima da outra (pedaleiras). As duas cópias brigam
        /// pela mesma posição na tela e ficam piscando. Desliga a cópia.
        /// </summary>
        public static void RemoveDuplicateParts(GameObject root)
        {
            var list = new List<MeshFilter>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                if (r != null && r.enabled && mf.sharedMesh != null) list.Add(mf);
            }
            for (int i = 0; i < list.Count; i++)
            {
                var ri = list[i].GetComponent<Renderer>();
                if (!ri.enabled) continue;
                for (int j = i + 1; j < list.Count; j++)
                {
                    var rj = list[j].GetComponent<Renderer>();
                    if (!rj.enabled) continue;
                    Bounds a = ri.bounds, b = rj.bounds;
                    if ((a.center - b.center).sqrMagnitude > 0.002f * 0.002f || (a.size - b.size).sqrMagnitude > 0.003f * 0.003f) continue;
                    int va = list[i].sharedMesh.vertexCount, vb = list[j].sharedMesh.vertexCount;
                    if (Mathf.Abs(va - vb) > Mathf.Max(va, vb) * 0.05f) continue;
                    string ma = ri.sharedMaterial != null ? ri.sharedMaterial.name.Split('.')[0] : "";
                    string mb = rj.sharedMaterial != null ? rj.sharedMaterial.name.Split('.')[0] : "";
                    if (ma != mb) continue;
                    rj.enabled = false;
                }
            }
        }

        // nomes de peça / material que marcam o escapamento nos modelos (BMW: "exhaust_*" + mat "..._exhaust";
        // CB500X: "escapamento", "Exhaust", "Muffler", "silenciador"; XJ6: "escape", "exhaust")
        static readonly string[] ExhaustTokens =
            { "escap", "exhaust", "muffler", "silenc", "tubo", "scarico", "auspuff", "downpipe", "tailpipe" };

        static bool TokenHit(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (var t in ExhaustTokens)
                if (s.IndexOf(t, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>
        /// Acha a boca do escapamento no próprio modelo já montado: a ponta mais traseira do silencioso.
        /// Localiza as peças do escape pelo nome/material e mede direto do modelo (via caixa do renderer,
        /// então funciona mesmo com a malha sem leitura). Devolve posição e direção no espaço de <paramref name="space"/>.
        /// </summary>
        public static bool FindExhaustOutlet(GameObject root, Transform space, out Vector3 outlet, out Vector3 dir)
        {
            outlet = Vector3.zero;
            dir = new Vector3(0.45f, -0.12f, -1f).normalized;
            var pts = new List<Vector3>();
            var seen = new HashSet<Renderer>();

            // soma os pontos de um renderer (vértices se a malha for legível; senão os 8 cantos da caixa)
            void AddRenderer(Renderer r)
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer || !seen.Add(r)) return;
                var mf = r.GetComponent<MeshFilter>();
                var m = mf != null ? mf.sharedMesh : null;
                if (m != null && m.isReadable)
                {
                    var v = m.vertices;
                    Matrix4x4 M = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    for (int i = 0; i < v.Length; i++) pts.Add(M.MultiplyPoint3x4(v[i]));
                }
                else
                {
                    Bounds b = r.bounds;   // caixa no mundo (sempre válida, mesmo sem Read/Write)
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 c = b.center + Vector3.Scale(b.extents,
                            new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        pts.Add(space.InverseTransformPoint(c));
                    }
                }
            }

            // 1) nós com nome de escape: pega a geometria de TODA a sub-árvore (grupos como "silenciador"/
            //    "escapamento" guardam a malha nos filhos — caso da CB500X). Se não há nenhuma malha na
            //    sub-árvore, o nó é um locator vazio: guarda a posição dele (caso da BMW "exhaust_1..5").
            var locators = new List<Vector3>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!TokenHit(t.gameObject.name)) continue;
                var renderers=t.GetComponentsInChildren<Renderer>(true);
                foreach (var r in renderers) AddRenderer(r);
                // Renderers já visitados ou desativados não transformam um nó de malha em locator.
                if (renderers.Length==0&&t.childCount==0)locators.Add(space.InverseTransformPoint(t.position));
            }
            // 2) geometria do escape identificada pelo MATERIAL (BMW: malha "Object_53" com material
            //    "bmw_m1krr_exhaust", cujo nó não tem nome de escape)
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
                bool matHit = false;
                foreach (var mm in r.sharedMaterials) if (mm != null && TokenHit(mm.name)) { matHit = true; break; }
                if (matHit) AddRenderer(r);
            }
            // locators precisos definem o cano (BMW): com 3+ eles mandam, pois marcam o trajeto exato
            // até a boca. Com poucos, só reforçam a geometria.
            // Ossos que descrevem o trajeto do cano não são a boca da ponteira.
            // A malha visível tem prioridade; locators só ajudam quando ela não existe.
            if(pts.Count==0)pts.AddRange(locators);
            if (pts.Count < 1) return false;
            if (pts.Count < 4)
            {
                // poucos pontos (locators soltos): a ponteira é o mais ao fundo (menor Z no espaço do pivot)
                int bi = 0;
                for (int i = 1; i < pts.Count; i++) if (pts[i].z < pts[bi].z) bi = i;
                outlet = pts[bi];
                dir = new Vector3((outlet.x >= 0f ? 1f : -1f) * 0.3f, -0.1f, -1f).normalized;
                return true;
            }

            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in pts) { if (p.z < minZ) minZ = p.z; if (p.z > maxZ) maxZ = p.z; }
            float span = Mathf.Max(0.05f, maxZ - minZ);
            float tipBand = Mathf.Min(0.05f, span * 0.3f);     // só a pontinha do silencioso
            Vector3 tip = Vector3.zero, body = Vector3.zero; int nt = 0, nb = 0;
            foreach (var p in pts)
            {
                if (p.z <= minZ + tipBand) { tip += p; nt++; }
                else if (p.z <= minZ + span * 0.6f) { body += p; nb++; }
            }
            tip /= Mathf.Max(nt, 1);
            outlet = new Vector3(tip.x, tip.y, minZ);   // centro da boca do cano (para trás)
            if (nb > 0)
            {
                body /= nb;
                Vector3 d = outlet - body;
                if (d.z < -0.01f)
                {
                    d /= -d.z; // normaliza para "1 para trás"
                    float dx = Mathf.Clamp(d.x, -0.7f, 0.7f);
                    // ponteira de lado: a chama abre um pouco para fora, longe do pneu traseiro
                    if (Mathf.Abs(outlet.x) > 0.05f) dx = Mathf.Sign(outlet.x) * Mathf.Max(Mathf.Abs(dx), 0.35f);
                    dir = new Vector3(dx, Mathf.Clamp(d.y, -0.4f, 0.05f), -1f).normalized;
                }
            }
            else dir = new Vector3((outlet.x >= 0f ? 1f : -1f) * 0.3f, -0.1f, -1f).normalized;
            return true;
        }

        static Material Emissive(string name, Color c, Color glow)
        {
            var m = Lit(name, c, 0.9f, 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        static Material Glass()
        {
            var m = Lit("Vidro", new Color(0.85f, 0.9f, 0.95f, 0.22f), 0.97f, 0f);
            m.SetFloat("_Cull", 2f); // vidro transparente: só a face da frente, senão o reflexo dobra
            KxShaders.MakeTransparent(m);
            return m;
        }

        static Texture OriginalTexture(Material src)
        {
            if (src == null) return null;
            foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex", "baseColorTexture_Texture" })
                if (src.HasProperty(p) && src.GetTexture(p) != null) return src.GetTexture(p);
            return null;
        }

        /// <summary>Pintura e farol da última moto montada (o modo online usa na moto do amigo).</summary>
        public static Material LastPaint { get; private set; }
        internal static void LimparUltimosMateriais() { LastPaint = LastHeadlight = null; }
        public static Material LastHeadlight { get; private set; }

        /// <summary>Liga/desliga o farol de uma moto qualquer (moto do amigo no modo online).</summary>
        public static void SetHeadlight(Material m, bool on)
        {
            if (m != null) m.SetColor("_EmissionColor", on ? HeadlightGlow : Color.black);
        }

        /// <summary>
        /// Materiais da Honda CG 125: tanque com a cor escolhida, cromados, quadro preto, banco e pneus
        /// com a textura original, farol que liga/desliga, lanterna, piscas e painel acesos.
        /// </summary>
        public static void ApplyCGMaterials(GameObject root, bool local = true)
        {
            var paint = Paint(CorPintura);
            if (local) paintMat = paint;
            LastPaint = paint;
            var headlight = Emissive("Farol", Color.white, HeadlightGlow);
            if (local) headlightMat = headlight;
            LastHeadlight = headlight;
            if (local && !HeadlightOn) headlight.SetColor("_EmissionColor", Color.black);

            var chrome = Lit("Cromado", new Color(0.8f, 0.8f, 0.83f), 0.9f, 1f);
            var engine = Lit("Motor", new Color(0.46f, 0.47f, 0.5f), 0.55f, 1f);
            var frame = Lit("Quadro", new Color(0.03f, 0.03f, 0.035f), 0.55f, 0.6f);
            var blackPlastic = Lit("PlasticoPreto", new Color(0.02f, 0.02f, 0.022f), 0.8f, 0.1f);
            var labels = Lit("Adesivos", new Color(0.75f, 0.75f, 0.8f), 0.3f, 0f);
            var mirror = Lit("Espelho", new Color(0.75f, 0.85f, 0.95f), 0.97f, 1f);
            var glass = Glass();
            var indicator = Emissive("Pisca", new Color(1f, 0.45f, 0.05f), new Color(0.25f, 0.1f, 0f));
            var taillight = Emissive("Lanterna", new Color(0.8f, 0.02f, 0.02f), new Color(1.2f, 0.02f, 0.02f));
            var backlight = Emissive("LuzPainel", new Color(0.05f, 0.45f, 0.8f), new Color(0.05f, 0.3f, 0.6f));
            var needle = Emissive("Ponteiro", new Color(1f, 0.05f, 0f), new Color(0.8f, 0.03f, 0f));
            var gray = Lit("Cinza", new Color(0.6f, 0.6f, 0.6f), 0.5f, 0f);
            var cache = new Dictionary<Material, Material>();

            Material Textured(string name, Material src, Color fallback, float smooth)
            {
                if (src != null && cache.TryGetValue(src, out var done)) return done;
                var tex = OriginalTexture(src);
                var m = Lit(name, tex != null ? Color.white : fallback, smooth, 0f);
                if (tex != null) m.SetTexture("_BaseMap", tex);
                if (src != null) cache[src] = m;
                return m;
            }

            Material Dial(Material src)
            {
                if (src != null && cache.TryGetValue(src, out var done)) return done;
                var m = Emissive("Painel", Color.white, new Color(0.6f, 0.6f, 0.6f));
                var tex = OriginalTexture(src);
                if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
                if (src != null) cache[src] = m;
                return m;
            }

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    Material m;
                    if (n.StartsWith("rubber")) m = Textured("Pneu", mats[i], new Color(0.032f, 0.032f, 0.032f), 0.25f);
                    else if (n.StartsWith("leather")) m = Textured("Banco", mats[i], new Color(0.03f, 0.03f, 0.032f), 0.3f);
                    else if (n.StartsWith("metalbody")) m = paint;
                    else if (n.StartsWith("metalbase")) m = chrome;
                    else if (n.StartsWith("darkerenginemetal")) m = engine;
                    else if (n.StartsWith("metal_subframe")) m = frame;
                    else if (n.StartsWith("plastic")) m = blackPlastic;
                    else if (n.StartsWith("sidebits")) m = labels;
                    else if (n.StartsWith("glasstransparent")) m = glass;
                    else if (n.StartsWith("glass")) m = mirror;
                    else if (n.StartsWith("sidelight")) m = indicator;
                    else if (n.StartsWith("headlight")) m = headlight;
                    else if (n.StartsWith("rearlight")) m = taillight;
                    else if (n.StartsWith("speedometer") || n.StartsWith("tachometer") || n.StartsWith("odometer")) m = Dial(mats[i]);
                    else if (n.StartsWith("underlaylight")) m = backlight;
                    else if (n.StartsWith("needle")) m = needle;
                    else if (n.StartsWith("greenlight")) m = gray;
                    else m = blackPlastic;
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        static bool In(string[] names, string n)
        {
            if (names == null || string.IsNullOrEmpty(n)) return false;
            foreach (var x in names)
                if (string.Equals(x, n, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static float GetF(Material m, float fallback, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p)) return m.GetFloat(p);
            return fallback;
        }

        static Color GetC(Material m, Color fallback, params string[] props)
        {
            foreach (var p in props) if (m.HasProperty(p)) return m.GetColor(p);
            return fallback;
        }

        static Texture GetT(Material m, out Vector2 scale, out Vector2 offset, params string[] props)
        {
            scale = Vector2.one; offset = Vector2.zero;
            foreach (var p in props)
            {
                if (!m.HasProperty(p)) continue;
                var t = m.GetTexture(p);
                if (t == null) continue;
                scale = m.GetTextureScale(p);
                offset = m.GetTextureOffset(p);
                return t;
            }
            return null;
        }

        /// <summary>
        /// Material do glTF (shader do glTFast) convertido para o Lit do jogo: mesma cor, textura, metal,
        /// rugosidade, relevo, brilho e transparência. Assim a moto usa os shaders que já vão no build do iPhone.
        /// </summary>
        static bool EhPneu(string nome) => nome.StartsWith("tyre_f") || nome.StartsWith("tyre_r");
        static readonly Dictionary<Mesh, Mesh> malhasPneu = new Dictionary<Mesh, Mesh>();
        /// <summary>
        /// Pneus da Brutale e da Ducati: o modelo pinta a borracha com um mapa de DETALHE claro vezes preto, marcado como
        /// transparente, e usa o segundo mapa de coordenadas. Convertido ao pé da letra, o pneu saía branco e quadriculado.
        /// Aqui a borracha vem pronta (Resources/Pneus, do mesmo detalhe), é opaca e usa as coordenadas certas.
        /// </summary>
        static void ArrumarPneu(Renderer r)
        {
            var sk = r as SkinnedMeshRenderer; var mf = r.GetComponent<MeshFilter>(); var mesh = sk != null ? sk.sharedMesh : mf != null ? mf.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) return; var uv2 = mesh.uv2; if (uv2 == null || uv2.Length != mesh.vertexCount) return;
            if (!malhasPneu.TryGetValue(mesh, out var nova) || nova == null) { nova = Object.Instantiate(mesh); nova.name = mesh.name + " (pneu)"; nova.uv = uv2; nova.RecalculateTangents(); malhasPneu[mesh] = nova; }
            if (sk != null) sk.sharedMesh = nova; else mf.sharedMesh = nova;
        }

        static Material FromGltf(Material src)
        {
            if (EhPneu(src.name))
            {
                var b = Lit(src.name, Color.white, .30f, 0f); b.SetTexture("_BaseMap", Resources.Load<Texture2D>("Pneus/pneu_" + (src.name.StartsWith("tyre_f") ? "dianteiro" : "traseiro"))); var rel = GetT(src, out _, out _, "normalTexture", "_BumpMap");
                if (rel != null) { b.SetTexture("_BumpMap", rel); b.SetFloat("_BumpScale", 1.1f); b.EnableKeyword("_NORMALMAP"); } return b;
            }
            Color c = GetC(src, Color.white, "baseColorFactor", "_BaseColor", "_Color");
            Texture tex = GetT(src, out Vector2 st, out Vector2 so, "baseColorTexture", "_BaseMap", "_MainTex");
            float metal = GetF(src, 0f, "metallicFactor", "_Metallic");
            float rough = GetF(src, -1f, "roughnessFactor");
            float smooth = rough >= 0f ? 1f - rough : GetF(src, 0.5f, "_Smoothness", "_Glossiness");
            var m = Lit(src.name, c, Mathf.Clamp01(smooth), Mathf.Clamp01(metal));
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", st);
                m.SetTextureOffset("_BaseMap", so);
            }
            Texture nrm = GetT(src, out _, out _, "normalTexture", "_BumpMap");
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", GetF(src, 1f, "normalTexture_scale", "_BumpScale"));
                m.EnableKeyword("_NORMALMAP");
            }
            Color e = GetC(src, Color.black, "emissiveFactor", "_EmissionColor");
            if (e.maxColorComponent > 0.01f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", e);
                Texture et = GetT(src, out _, out _, "emissiveTexture", "_EmissionMap");
                if (et != null) m.SetTexture("_EmissionMap", et);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            int q = src.renderQueue;
            if (q >= 2900 || c.a < 0.98f)
            {
                KxShaders.MakeTransparent(m);       // vidro, lentes, viseira
            }
            else if (q >= 2400 || src.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                m.SetFloat("_AlphaClip", 1f);        // corrente, grades
                m.SetFloat("_Cutoff", GetF(src, 0.5f, "alphaCutoff", "_Cutoff"));
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return m;
        }

        /// <summary>
        /// Materiais das motos com ficha (MotoModelos): as peças da ficha viram pintura (cor do menu), farol
        /// (liga/desliga), lanterna e piscas acesos; o resto mantém o material do modelo, no shader do jogo.
        /// </summary>
        public static void ApplyModelMaterials(GameObject root, MotoSpec s, bool local = true)
        {
            var paint = Paint(CorPintura);
            if (local) paintMat = paint;
            LastPaint = paint;
            var headlight = Emissive("Farol", Color.white, HeadlightGlow);
            if (local) headlightMat = headlight;
            LastHeadlight = headlight;
            if (local && !HeadlightOn) headlight.SetColor("_EmissionColor", Color.black);
            var taillight = Emissive("Lanterna", new Color(0.8f, 0.02f, 0.02f), new Color(1.2f, 0.02f, 0.02f));
            var indicator = Emissive("Pisca", new Color(1f, 0.45f, 0.05f), new Color(0.25f, 0.1f, 0f));
            var dark = Lit("PretoBrilho", new Color(0.02f, 0.02f, 0.022f), 0.8f, 0.1f);
            if (s.Pasta != "MotoPCX")
            {
                // farol, setas e lanterna destas motos são da KxIluminacaoMoto (lente com interior em 3D e luz de verdade).
                // O que sobra do modelo em volta das lentes vira carcaça apagada: nada brilha por conta própria.
                KxAcabamentoMoto.DescartarSemUso(root, headlight, taillight, indicator);   // os acesos só servem à PCX
                headlight = Lit("Farol", new Color(0.05f, 0.05f, 0.055f), 0.6f, 0.2f);
                taillight = Lit("Lanterna", new Color(0.10f, 0.004f, 0.004f), 0.88f, 0f);
                indicator = dark;
                LastHeadlight = null; if (local) headlightMat = null;
            }
            var cache = new Dictionary<Material, Material>();

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    string n = src != null ? src.name : "";
                    Material m;
                    if (In(s.Pintura, n)) m = paint;
                    else if (In(s.Farol, n)||In(s.FarolPecas,r.name)) m = headlight;
                    else if (In(s.Lanterna, n)||In(s.LanternaPecas,r.name)) m = taillight;
                    else if (In(s.Pisca, n)||In(s.PiscaPecas,r.name)) m = indicator;
                    else if (In(s.Escurecer, n) || src == null) m = dark;
                    else { if (EhPneu(n)) ArrumarPneu(r); if (!cache.TryGetValue(src, out m)) { m = FromGltf(src); cache[src] = m; } }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                // pecinhas (parafusos, fios) não fazem sombra que apareça: poupa o iPhone
                r.shadowCastingMode = r.bounds.size.magnitude < 0.08f ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            KxAcabamentoMoto.DescartarSemUso(root, LastHeadlight == headlight ? null : headlight, taillight, indicator, dark);
        }

        /// <param name="local">false = moto de um amigo: a cor e o farol dela não mudam com o menu deste aparelho.</param>
        public static void ApplyRealMaterials(GameObject root, bool local = true)
        {
            var paint = Paint(CorPintura);
            if (local) paintMat = paint;
            LastPaint = paint;
            var blackPlastic = Lit("PlasticoPreto", new Color(0.035f, 0.035f, 0.04f), 0.45f, 0f);
            var matteBlack = Lit("PretoFosco", new Color(0.03f, 0.03f, 0.03f), 0.25f, 0f);
            var frameMetal = Lit("Quadro", new Color(0.16f, 0.16f, 0.17f), 0.6f, 0.85f);
            var rims = Lit("Rodas", new Color(0.06f, 0.06f, 0.065f), 0.7f, 0.7f);
            var rubber = Lit("Pneu", new Color(0.032f, 0.032f, 0.032f), 0.2f, 0f);
            var seat = Lit("Banco", new Color(0.03f, 0.03f, 0.032f), 0.3f, 0f);
            var steel = Lit("Escapamento", new Color(0.5f, 0.48f, 0.46f), 0.62f, 1f);       // inox escovado
            var header = Lit("Coletor", new Color(0.36f, 0.27f, 0.2f), 0.45f, 1f);         // curvas do coletor (inox queimado)
            var chrome = Lit("Cromado", new Color(0.85f, 0.85f, 0.87f), 0.93f, 1f);
            var glass = Glass();
            var headlight = Emissive("Farol", Color.white, HeadlightGlow);
            if (local) headlightMat = headlight;
            LastHeadlight = headlight;
            if (local && !HeadlightOn) headlight.SetColor("_EmissionColor", Color.black);
            var indicator = Emissive("Pisca", new Color(1f, 0.45f, 0.05f), new Color(0.25f, 0.1f, 0f));
            var taillight = Emissive("Lanterna", new Color(0.8f, 0.02f, 0.02f), new Color(1.2f, 0.02f, 0.02f));

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name.ToLowerInvariant() : "";
                    string obj = r.gameObject.name.ToLowerInvariant();
                    Material m;
                    if (n.Contains("[primary]")) m = paint;
                    else if (n.Contains("[wheel]")) m = rims;
                    else if (n.Contains("glass")) m = glass;
                    else if (n.Contains("dials"))
                    {
                        m = Emissive("Painel", Color.white, new Color(0.6f, 0.6f, 0.6f));
                        var tex = OriginalTexture(mats[i]);
                        if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
                    }
                    else if (n.Contains("vehiclelights")) m = headlight;
                    else if (n.Contains("laranja") || n.Contains("orange")) m = indicator;
                    else if (n.Contains("red")) m = taillight;
                    else if (n.Contains("cinza")) m = chrome;
                    else if (n.Contains("ferrujo")) m = header;
                    else if (n.Contains("carpet") || n.Contains("interior")) m = seat;
                    else if (n.StartsWith("black")) m = obj.Contains("pneu") ? rubber : matteBlack;
                    else if (n.StartsWith("gray56")) m = obj.Contains("wheel") ? rims : frameMetal;
                    else if (n.StartsWith("plastics_detail")) m = obj.Contains("escape") ? steel : blackPlastic;
                    else m = blackPlastic;
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = ShadowCastingMode.On;
            }
        }
    }
}
