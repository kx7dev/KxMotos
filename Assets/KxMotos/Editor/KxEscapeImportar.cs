using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Transforma os escapamentos modelados no Blender (ArtSources/Escape/modelos/*.bin, gerados por Tools/Escape/gerar.py) em
    /// prefabs de Resources/Escape/Modelos, com 3 níveis de detalhe, materiais físicos e as bocas medidas na malha. Os nomes dos
    /// materiais não usam "escap", "ponteira" nem "exhaust": essas palavras acionam o cromado automático do KxAcabamentoMoto.
    /// </summary>
    public static class KxEscapeImportar
    {
        const string Base = "Assets/KxMotos/Resources/Escape/", Arte = "Assets/KxMotos/Art/Escape/";
        static string Origem => Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtSources/Escape/modelos"));
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("KxMotos/Escapamento/Importar modelos")]
        public static void Importar()
        {
            foreach (var d in new[] { Base + "Modelos", Arte + "Malhas", Arte + "Materiais", Arte + "Texturas" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh(); Efeitos(); Materiais(); int n = 0;
            foreach (var f in Directory.GetFiles(Origem, "*.bin")) { Modelo(f); n++; } Rua(); ApoiosDaBrutale();
            AssetDatabase.SaveAssets(); Debug.Log("RESULTADO escapamentos importados: " + n);
        }
        public static void Batch() { try { Importar(); EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        /// <summary>
        /// Brutale: as hastes da pedaleira da garupa vinham retas do quadro de cima e atravessavam as saídas de baixo. Passam a
        /// nascer na chapa do calcanhar, por baixo dos tubos; a pedaleira e o contato do pé ficam no mesmo lugar.
        /// </summary>
        static void ApoiosDaBrutale()
        {
            for (int l = 0; l < 3; l++)
            {
                var m = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/KxMotos/Resources/Pecas/Apoios/6_" + l + ".asset"); if (m == null) throw new FileNotFoundException("apoios_6"); var v = m.vertices; var n = m.normals; bool mudou = false;
                foreach (int s in new[] { 1, -1 })
                {
                    var fim = new Vector3(.205f * s, .557f, -.490f); Vector3 a1 = new Vector3(.088f * s, .728f, -.293f), a2 = new Vector3(.1015f * s, .673f, -.213f), b1 = s > 0 ? new Vector3(.1765f, .507f, -.343f) : new Vector3(-.183f, .467f, -.361f), b2 = s > 0 ? new Vector3(.172f, .441f, -.379f) : new Vector3(-.167f, .430f, -.380f);
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (v[i].x * s < 0f) continue; var p = v[i]; bool parafuso = (p - a1).magnitude < .021f && Mathf.Abs(p.x - a1.x) < .0075f;
                        foreach (var (a, b) in new[] { (a1, b1), (a2, b2) })
                        {
                            var e = fim - a; float L = e.magnitude; e /= L; float t = Vector3.Dot(p - a, e); var r = p - a - e * t; if (t < -.012f || t > L + .012f || r.magnitude > .0135f) { if (!(parafuso && a == a1)) continue; }
                            var e2 = fim - b; float L2 = e2.magnitude; e2 /= L2; var q = Quaternion.FromToRotation(e, e2); v[i] = b + e2 * (t * L2 / L) + q * r; n[i] = q * n[i]; mudou = true; break;
                        }
                    }
                }
                if (mudou) { m.vertices = v; m.normals = n; m.RecalculateBounds(); EditorUtility.SetDirty(m); }
            }
        }

        /// <summary>Materiais dos efeitos em Resources: é o que leva os shaders para o jogo compilado.</summary>
        static void Efeitos()
        {
            foreach (var (nome, shader) in new[] { ("kx_escape_chama", "KxEscapeChama"), ("kx_escape_calor", "KxEscapeCalor"), ("kx_escape_ar", "KxEscapeArQuente") })
            {
                var s = AssetDatabase.LoadAssetAtPath<Shader>(Arte + "Shader/" + shader + ".shader"); if (s == null) throw new FileNotFoundException(shader); if (ShaderUtil.ShaderHasError(s)) throw new InvalidDataException("Shader com erro: " + shader);
                string p = Base + nome + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } m.shader = s; EditorUtility.SetDirty(m);
            }
        }

        static Texture2D Textura(string nome, int n, bool normal, System.Func<float, float, Color> f, bool alfaRecorte = false)
        {
            string p = Arte + "Texturas/" + nome + ".png"; var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f((x + .5f) / n, (y + .5f) / n)); t.Apply(); File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
            var i = (TextureImporter)AssetImporter.GetAtPath(p); i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = !normal; i.mipmapEnabled = true; i.wrapMode = TextureWrapMode.Repeat; i.anisoLevel = 8; i.maxTextureSize = n; i.mipMapsPreserveCoverage = alfaRecorte; i.alphaTestReferenceValue = .5f; i.alphaIsTransparency = alfaRecorte; i.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static Color N(float dx, float dy) { var v = new Vector3(-dx, -dy, 1f).normalized; return new Color(v.x * .5f + .5f, v.y * .5f + .5f, v.z * .5f + .5f, 1f); }
        /// <summary>Sarja 2x2: cada mecha passa por cima de duas e por baixo de duas, deslocada de uma por linha.</summary>
        static (bool vertical, float lado) Sarja(float u, float v)
        {
            float x = u * 8f, y = v * 8f; int i = (int)x, j = (int)y; bool vert = ((i + j) & 3) < 2; return (vert, vert ? x - i - .5f : y - j - .5f);
        }

        static void Materiais()
        {
            mats.Clear(); var lit = Shader.Find("Universal Render Pipeline/Lit");
            var tramaN = Textura("carbono_normal", 256, true, (u, v) => { var (a, l) = Sarja(u, v); float k = l * 1.1f; return a ? N(k, 0f) : N(0f, k); });
            var tramaC = Textura("carbono_cor", 256, false, (u, v) => { var (a, l) = Sarja(u, v); float k = (a ? .17f : .105f) * (1f - .45f * Mathf.Abs(l) * 2f * Mathf.Abs(l) * 2f); return new Color(k, k * 1.01f, k * 1.03f, 1f); });
            // furos em quincôncio, como nos tubos perfurados de silencioso
            var furo = Textura("tubo_perfurado", 256, false, (u, v) => { float d = 9f; for (int i = -1; i <= 4; i++) for (int j = -1; j <= 4; j++) { float cx = (i + (j & 1) * .5f + .25f) / 4f, cy = (j + .5f) / 4f; d = Mathf.Min(d, new Vector2(u - cx, v - cy).magnitude); } float a = Mathf.Clamp01((d - .072f) * 60f + .5f), b = Mathf.Lerp(.16f, .34f, Mathf.Clamp01((d - .07f) * 14f)); return new Color(b, b * .96f, b * .92f, a); }, true);
            var escovado = Resources.Load<Texture2D>("Visual/kx_moto_escovado_normal");
            Material M(string nome, Color cor, float metal, float lisura, Texture2D mapa = null, Texture2D normal = null, float forca = 1f, Vector2? escala = null, bool recorte = false)
            {
                string p = Arte + "Materiais/kx_tubo_" + nome + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); bool novo = m == null; if (novo) m = new Material(lit); m.shader = lit; m.SetColor("_BaseColor", cor); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", lisura); m.SetTexture("_BaseMap", mapa); m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", forca);
                m.SetTextureScale("_BaseMap", escala ?? Vector2.one); if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
                if (recorte) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .5f); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; }
                m.enableInstancing = true; if (novo) AssetDatabase.CreateAsset(m, p); EditorUtility.SetDirty(m); mats[nome] = m; return m;
            }
            // valores de refletância de metal nu (sRGB); a lisura separa tubo decapado, polido e soldado
            M("inox", new Color(.70f, .68f, .65f), 1f, .60f, null, escovado, .18f, new Vector2(2f, 3f)); M("inox_polido", new Color(.78f, .76f, .73f), 1f, .86f); M("titanio", new Color(.64f, .61f, .58f), 1f, .67f, null, escovado, .16f, new Vector2(2f, 4f));
            M("carbono", Color.white, 0f, .88f, tramaC, tramaN, .55f, new Vector2(5f, 15f)); M("preto", new Color(.052f, .052f, .055f), .15f, .42f); M("interior", new Color(.045f, .041f, .038f), .1f, .10f);
            M("fundo", new Color(.012f, .011f, .010f), 0f, 0f); M("perfurado", Color.white, .85f, .42f, furo, null, 1f, new Vector2(5f, 8f), true); M("solda", new Color(.58f, .54f, .50f), 1f, .52f); M("parafuso", new Color(.66f, .66f, .67f), 1f, .72f); M("borracha", new Color(.035f, .035f, .038f), 0f, .28f); M("aluminio", new Color(.66f, .66f, .67f), 1f, .58f, null, escovado, .22f, new Vector2(2f, 2f));
        }

        static Mesh Ler(BinaryReader r, string pm, string nome, Dictionary<string, Mesh> antigas, ref bool existe, out Material[] lm, System.Func<Vector3, Vector3> ponto = null, System.Func<Vector3, Vector3> direcao = null)
        {
            string S() => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte())); int nv = r.ReadInt32(); var v = new Vector3[nv]; var n = new Vector3[nv]; var uv = new Vector2[nv]; for (int i = 0; i < nv; i++) { v[i] = L(r); n[i] = L(r); if (ponto != null) { v[i] = ponto(v[i]); n[i] = direcao(n[i]); } uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); }
            if (!antigas.TryGetValue(nome, out var m)) m = new Mesh { name = nome }; else m.Clear(); if (nv > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n; m.uv = uv; int ns = r.ReadByte(); m.subMeshCount = ns; lm = new Material[ns];
            for (int s = 0; s < ns; s++) { lm[s] = mats[S()]; var t = new int[r.ReadInt32()]; for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32(); m.SetTriangles(t, s); }
            m.RecalculateTangents(); m.RecalculateBounds(); if (!antigas.ContainsKey(nome)) { if (!existe) { AssetDatabase.CreateAsset(m, pm); existe = true; } else AssetDatabase.AddObjectToAsset(m, pm); } EditorUtility.SetDirty(m); return m;
        }
        static Dictionary<string, Mesh> Antigas(string pm) { var d = new Dictionary<string, Mesh>(); foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pm)) if (o is Mesh x) d[x.name] = x; return d; }

        /// <summary>
        /// Ponteiras do catálogo de rua: troca só as malhas e os materiais dentro dos encaixes que a oficina já usa. Pose, coletor e
        /// apoio dos pés, conferidos moto a moto, ficam como estão. A alça vai até o chassi de cada moto (CB500X e Twister).
        /// </summary>
        static void Rua()
        {
            const string pecas = "Assets/KxMotos/Resources/Pecas/"; string pasta = Path.GetFullPath(Path.Combine(Application.dataPath, "../ArtSources/Escape/rua"));
            foreach (var c in OficinaCatalogo.Escapes)
            {
                string pm = Arte + "Malhas/" + c.id + ".asset"; var antigas = Antigas(pm); bool existe = antigas.Count > 0; var malhas = new Mesh[3]; var lm = new Material[3][]; Vector3 boca; float raio;
                using (var r = new BinaryReader(File.OpenRead(Path.Combine(pasta, c.id + ".bin")))) { r.ReadInt32(); r.ReadByte(); for (int l = 0; l < 3; l++) malhas[l] = Ler(r, pm, c.id + "_" + l, antigas, ref existe, out lm[l]); r.ReadByte(); boca = L(r); L(r); raio = r.ReadSingle(); }
                var alvos = new List<(string p, int moto)> { (pecas + "Modelos/" + c.id + ".prefab", -1) }; for (int k = 0; k < 9; k++) { string q = pecas + "Encaixes/moto_" + k + "_Escape_" + c.id + ".prefab"; if (File.Exists(q)) alvos.Add((q, k)); }
                foreach (var (p, k) in alvos)
                {
                    var g = PrefabUtility.LoadPrefabContents(p); var lg = g.GetComponent<LODGroup>(); var ls = lg.GetLODs(); var info = g.GetComponent<MotoPecaModelo>(); if ((info.saida - boca).magnitude > .002f) throw new InvalidDataException("Saída mudou: " + p); info.raioSaida = raio;
                    for (int l = 0; l < 3; l++) { var t = g.transform.Find("LOD" + l); t.GetComponent<MeshFilter>().sharedMesh = malhas[l]; t.GetComponent<MeshRenderer>().sharedMaterials = lm[l]; }
                    foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (r.name.StartsWith("Conex")) r.sharedMaterial = mats["inox"];
                    string sup = Path.Combine(pasta, "sup_" + k + "_" + c.id + ".bin");
                    if (File.Exists(sup))
                    {
                        var e = Resources.Load<MotoOficinaPerfil>("Pecas/Perfis/moto_" + k).EncaixePara(MotoSlot.Escape, c.id); var inv = Quaternion.Inverse(e.rotacao); string ps = Arte + "Malhas/suporte_" + k + "_" + c.id + ".asset"; var sa = Antigas(ps); bool se = sa.Count > 0; using var r = new BinaryReader(File.OpenRead(sup)); r.ReadInt32(); r.ReadByte();
                        for (int l = 0; l < 3; l++)
                        {
                            var m = Ler(r, ps, "suporte_" + k + "_" + c.id + "_" + l, sa, ref se, out var sm, v => inv * (v - e.posicao), v => inv * v); string nome = "Suporte LOD" + l; var t = g.transform.Find(nome); if (t == null) { t = new GameObject(nome, typeof(MeshFilter), typeof(MeshRenderer)).transform; t.SetParent(g.transform, false); t.gameObject.layer = 2; } t.GetComponent<MeshFilter>().sharedMesh = m; var mr = t.GetComponent<MeshRenderer>(); mr.sharedMaterials = sm;
                            var rs = new List<Renderer>(ls[l].renderers); if (!rs.Contains(mr)) rs.Add(mr); ls[l].renderers = rs.ToArray();
                        }
                        lg.SetLODs(ls);
                    }
                    lg.RecalculateBounds(); PrefabUtility.SaveAsPrefabAsset(g, p); PrefabUtility.UnloadPrefabContents(g);
                }
            }
        }

        static void Modelo(string arquivo)
        {
            string id = Path.GetFileNameWithoutExtension(arquivo); string saida = id == "dutos_8" ? "orig_8" : id; using var r = new BinaryReader(File.OpenRead(arquivo)); string S() => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            if (r.ReadInt32() != 3) throw new InvalidDataException("Versão: " + arquivo); int lods = r.ReadByte(); var g = new GameObject(saida); g.layer = 2; var grupos = new List<LOD>(); Bounds vol = default; string pm = Arte + "Malhas/" + saida + ".asset";
            var antigas = new Dictionary<string, Mesh>(); foreach (var o in AssetDatabase.LoadAllAssetsAtPath(pm)) if (o is Mesh x) antigas[x.name] = x; bool existe = antigas.Count > 0;
            float[] altura = { .16f, .05f, .008f };
            for (int l = 0; l < lods; l++)
            {
                var m = Ler(r, pm, saida + "_" + l, antigas, ref existe, out var lm); if (l == 0) vol = m.bounds;
                var f = new GameObject("LOD" + l); f.layer = 2; f.transform.SetParent(g.transform, false); f.AddComponent<MeshFilter>().sharedMesh = m; var mr = f.AddComponent<MeshRenderer>(); mr.sharedMaterials = lm; grupos.Add(new LOD(altura[l], new Renderer[] { mr }));
            }
            var peca = g.AddComponent<EscapePeca>(); peca.variante = id.StartsWith("orig_") || id == "dutos_8" ? "original" : id.StartsWith("cano_") ? "nenhuma" : id; peca.moto = id == "dutos_8" ? 8 : id.StartsWith("cano_") ? int.Parse(id.Substring(5)) : id.StartsWith("orig_") ? int.Parse(id.Substring(5)) : id.StartsWith("xj") ? 0 : id.StartsWith("bmw") ? 5 : id.StartsWith("mv") ? 6 : id.StartsWith("africa") ? 7 : id.StartsWith("cg160") ? 9 : 8;
            int nb = r.ReadByte(); peca.bocas = new Vector3[nb]; peca.eixos = new Vector3[nb]; peca.raios = new float[nb]; for (int i = 0; i < nb; i++) { peca.bocas[i] = L(r); peca.eixos[i] = L(r); peca.raios[i] = r.ReadSingle(); }
            var info = g.AddComponent<MotoPecaModelo>(); info.id = saida; info.categoria = "escape"; info.origem = "Tools/Escape"; info.volume = vol; info.entrada = new Vector3(0f, vol.center.y, vol.max.z); info.saida = peca.bocas[0]; info.raioSaida = peca.raios[0];
            var lg = g.AddComponent<LODGroup>(); lg.SetLODs(grupos.ToArray()); lg.RecalculateBounds(); PrefabUtility.SaveAsPrefabAsset(g, Base + "Modelos/" + saida + ".prefab"); Object.DestroyImmediate(g);
        }
        static Vector3 L(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
