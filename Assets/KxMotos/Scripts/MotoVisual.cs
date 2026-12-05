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
            var m = new Material(lit) { name = name, enableInstancing = true };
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

        /// <summary>
        /// Acha a boca do escapamento no próprio modelo: a ponta mais traseira do silencioso.
        /// Devolve a posição e a direção do cano no espaço de <paramref name="space"/>.
        /// </summary>
        public static bool FindExhaustOutlet(GameObject root, Transform space, out Vector3 outlet, out Vector3 dir)
        {
            outlet = Vector3.zero;
            dir = new Vector3(0.45f, -0.12f, -1f).normalized;
            var pts = new List<Vector3>();
            bool any = false;
            var eb = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<Renderer>();
                if (r == null || !r.enabled || !NameHas(mf, "escape")) continue;
                if (!any) { eb = r.bounds; any = true; } else eb.Encapsulate(r.bounds);
                var m = mf.sharedMesh;
                if (m == null || !m.isReadable) continue;
                var v = m.vertices;
                Matrix4x4 M = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < v.Length; i++) pts.Add(M.MultiplyPoint3x4(v[i]));
            }
            if (!any) return false;

            if (pts.Count > 50)
            {
                float minZ = float.MaxValue;
                foreach (var p in pts) if (p.z < minZ) minZ = p.z;
                Vector3 tip = Vector3.zero, body = Vector3.zero; int nt = 0, nb = 0;
                foreach (var p in pts)
                {
                    if (p.z < minZ + 0.03f) { tip += p; nt++; }
                    else if (p.z < minZ + 0.15f) { body += p; nb++; }
                }
                tip /= Mathf.Max(nt, 1);
                outlet = new Vector3(tip.x, tip.y, minZ);
                if (nb > 0)
                {
                    body /= nb;
                    Vector3 d = outlet - body;
                    if (d.z < -0.01f)
                    {
                        d /= -d.z; // normaliza para "1 para trás"
                        float dx = Mathf.Clamp(d.x, -0.6f, 0.6f);
                        // ponteira de lado (embaixo do motor): a chama abre para fora, sem bater no pneu traseiro
                        if (Mathf.Abs(outlet.x) > 0.05f) dx = Mathf.Sign(outlet.x) * Mathf.Max(Mathf.Abs(dx), 0.45f);
                        dir = new Vector3(dx, Mathf.Clamp(d.y, -0.35f, -0.08f), -1f).normalized;
                    }
                }
            }
            else
            {
                // malha não legível: proporções medidas no modelo da XJ6F (ponteira embaixo do motor, lado direito)
                Vector3 mn = space.InverseTransformPoint(eb.min), mx = space.InverseTransformPoint(eb.max);
                Vector3 lo = Vector3.Min(mn, mx), hi = Vector3.Max(mn, mx);
                outlet = new Vector3(Mathf.Lerp(lo.x, hi.x, 0.84f), Mathf.Lerp(lo.y, hi.y, 0.40f), lo.z + 0.01f);
            }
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
        public static Material LastHeadlight { get; private set; }

        /// <summary>Liga/desliga o farol de uma moto qualquer (moto do amigo no modo online).</summary>
        public static void SetHeadlight(Material m, bool on)
        {
            if (m != null) m.SetColor("_EmissionColor", on ? HeadlightGlow : Color.black);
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
