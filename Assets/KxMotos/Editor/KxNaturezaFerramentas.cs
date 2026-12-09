using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Vegetação real no mapa Projeto Grau 2: árvores, arbustos e rochedos reais da Poly Haven (CC0), preparados no Blender
    /// (Tools/Natureza: folhas em cartões com a transparência oficial, galhos e tronco reduzidos) e importados em
    /// Art/Natureza. Esta ferramenta:
    ///  1. configura a importação: níveis de detalhe automáticos da malha (Mesh LOD), normais da malha (as folhas apontam
    ///     para fora da copa), mipmaps das folhas preservando o recorte (a copa não "some" de longe);
    ///  2. cria os materiais (KxMotos/Vegetacao com vento: tronco, galhos e folhas; URP Lit nos rochedos) e os prefabs;
    ///  3. na cena do mapa, cria "KxNatureza" com uma árvore/arbusto novo no lugar de cada original (mesma base, altura e
    ///     largura parecidas, giro e tamanho sorteados com semente fixa) e o KxNaturezaTroca com a lista dos originais.
    ///     A cena fica com os originais ligados; o jogo troca pela opção "Árvores" (KxVegetacao).
    /// Árvores folhosas (Tree 7 / Branches) -> jacarandá; arbustos (shrubbery, Plants Texture) -> arbusto (Searsia lucida).
    /// Coqueiros e pinheiros continuam os originais (não há versão real CC0 deles).
    /// Lote: -executeMethod KxMotos.EditorTools.KxNaturezaFerramentas.Batch. Relatório: Logs/Visual/natureza_troca.txt
    /// </summary>
    public static class KxNaturezaFerramentas
    {
        const string Pasta = "Assets/KxMotos/Art/Natureza/";
        static readonly StringBuilder rel = new StringBuilder();

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); } catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); code = 1; }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/natureza_troca.txt", rel.ToString());
            Debug.Log("[KxNatureza]\n" + rel);
            EditorApplication.Exit(code);
        }

        [MenuItem("KxMotos/Visual/Vegetação real (árvores, arbustos, rochedos)", priority = 32)]
        public static void Rodar()
        {
            Texturas();
            var mats = Materiais();
            var prefabs = new Dictionary<string, GameObject>();
            foreach (var nome in new[] { "kx_jacaranda", "kx_arbusto", "kx_rochedo_a", "kx_rochedo_b", "kx_rochedo_c" })
                prefabs[nome] = Modelo(nome, mats);
            Trocar(prefabs);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ texturas
        static void Texturas()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Pasta + "Texturas" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                string n = Path.GetFileNameWithoutExtension(p);
                bool normal = n.EndsWith("_normal"), mascara = n.EndsWith("_mascara"), folha = n.Contains("folhas_cor") || n == "kx_arbusto_cor";
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = !normal && !mascara;
                ti.mipmapEnabled = true;
                ti.streamingMipmaps = false;
                ti.alphaSource = folha || mascara ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.alphaIsTransparency = folha;
                ti.mipMapsPreserveCoverage = folha;      // o recorte das folhas se mantém nos mipmaps (copa cheia de longe)
                ti.alphaTestReferenceValue = 0.45f;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                var ios = ti.GetPlatformTextureSettings("iPhone");
                ios.overridden = true; ios.maxTextureSize = 1024; ios.format = TextureImporterFormat.ASTC_6x6;
                ti.SetPlatformTextureSettings(ios);
                ti.SaveAndReimport();
            }
            rel.AppendLine("texturas configuradas");
        }

        // ------------------------------------------------------------------ materiais
        static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Pasta + "Texturas/" + n);
        static Texture2D TX(string baseNome) => T(baseNome + ".png") ?? T(baseNome + ".jpg");

        static Material Mat(string nome, string shader, string tex, bool folha, Action<Material> extra = null)
        {
            Directory.CreateDirectory(Pasta + "Materiais");
            string caminho = Pasta + "Materiais/" + nome + ".mat";
            var sh = Shader.Find(shader) ?? throw new Exception("shader " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, caminho); }
            m.shader = sh;
            m.SetTexture("_BaseMap", TX(tex + "_cor")); m.SetColor("_BaseColor", Color.white);
            var nrm = TX(tex + "_normal"); m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1f);
            if (nrm != null) m.EnableKeyword("_NORMALMAP");
            var msk = TX(tex + "_mascara");
            m.SetTexture("_MetallicGlossMap", msk); m.SetTexture("_OcclusionMap", msk);
            if (msk != null) { m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_OCCLUSIONMAP"); }
            m.SetFloat("_SmoothnessTextureChannel", 0f); m.SetFloat("_Smoothness", 1f); m.SetFloat("_OcclusionStrength", 1f);
            m.SetFloat("_AlphaClip", folha ? 1f : 0f); m.SetFloat("_Cutoff", 0.45f);
            if (folha) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", folha ? 0f : 2f);
            m.renderQueue = folha ? 2450 : 2000;
            m.SetOverrideTag("RenderType", folha ? "TransparentCutout" : "Opaque");
            m.enableInstancing = true;
            extra?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Dictionary<string, Material> Materiais()
        {
            const string veg = "KxMotos/Vegetacao";
            void Vento(Material m, float forca, float folhas, float trans, float variacao, float verso)
            {
                m.SetFloat("_KxVentoForca", forca); m.SetFloat("_KxVentoFolhas", folhas); m.SetFloat("_KxTranslucidez", trans);
                m.SetFloat("_KxVariacaoCor", variacao); m.SetFloat("_KxSaturacao", 1f); m.SetFloat("_KxVersoNormal", verso);
            }
            var d = new Dictionary<string, Material>
            {
                ["jacaranda_tree_trunk"] = Mat("kx_jacaranda_tronco", veg, "kx_jacaranda_tronco", false, m => Vento(m, 1f, 0f, 0f, .1f, 1f)),
                ["jacaranda_tree_branches"] = Mat("kx_jacaranda_galhos", veg, "kx_jacaranda_galhos", false, m => Vento(m, 1f, .3f, 0f, .1f, 1f)),
                ["jacaranda_tree_leaves"] = Mat("kx_jacaranda_folhas", veg, "kx_jacaranda_folhas", true, m => { Vento(m, 1f, 1f, .3f, .45f, 0f); m.SetFloat("_Smoothness", .35f); }),
            };
            var arb = Mat("kx_arbusto", veg, "kx_arbusto", true, m => { Vento(m, .55f, 1f, .25f, .45f, 0f); m.SetFloat("_Smoothness", .35f); });
            d["searsia_lucida"] = arb; d["searsia_lucida_leaves"] = arb; d["searsia_lucida_twigs"] = arb;
            foreach (var (fonte, nome) in new[] { ("boulder_04", "kx_rochedo_a"), ("boulder_01", "kx_rochedo_b"), ("boulder_02", "kx_rochedo_c") })
                // tom acinzentado: o líquen laranja dos rochedos da África do Sul fica mais perto do granito do litoral
                d[fonte] = Mat(nome, "Universal Render Pipeline/Lit", nome, false, m => m.SetColor("_BaseColor", new Color(.78f, .76f, .74f)));
            rel.AppendLine("materiais: " + string.Join(", ", d.Values.Distinct().Select(m => m.name)));
            return d;
        }

        // ------------------------------------------------------------------ modelo e prefab
        static GameObject Modelo(string nome, Dictionary<string, Material> mats)
        {
            string fbx = Pasta + "Modelos/" + nome + ".fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx) ?? throw new Exception("modelo " + fbx);
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false; mi.importLights = false; mi.importBlendShapes = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.isReadable = false;
            mi.bakeAxisConversion = true;   // o eixo do Blender (Z para cima) vai para a malha: a raiz fica sem giro
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            // níveis de detalhe automáticos na própria malha (Unity 6.2+): a árvore simplifica sozinha com a distância
            var pLod = typeof(ModelImporter).GetProperty("generateMeshLods");
            if (pLod != null) pLod.SetValue(mi, true); else rel.AppendLine("aviso: ModelImporter.generateMeshLods não existe nesta versão");
            foreach (var kv in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.SaveAndReimport();

            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            // o FBX chega com a correção de eixo do Blender na raiz (90° em X): o modelo fica dentro de um pai sem giro,
            // e é o pai que a troca gira e escala
            var go = new GameObject(nome);
            var filho = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
            filho.transform.SetParent(go.transform, false);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                var faltando = r.sharedMaterials.Where(m => m == null || !mats.ContainsValue(m)).Select(m => m ? m.name : "null").ToArray();
                if (faltando.Length > 0) rel.AppendLine($"aviso: {nome} com material sem remapear: {string.Join(", ", faltando)}");
            }
            var mf = go.GetComponentInChildren<MeshFilter>();
            int tris = mf != null ? (int)(Enumerable.Range(0, mf.sharedMesh.subMeshCount).Sum(s => mf.sharedMesh.GetIndexCount(s)) / 3) : 0;
            int lods = mf != null ? mf.sharedMesh.lodCount : 0;
            string prefab = Pasta + "Prefabs/" + nome + ".prefab";
            Directory.CreateDirectory(Pasta + "Prefabs");
            var p = PrefabUtility.SaveAsPrefabAsset(go, prefab);
            Object.DestroyImmediate(go);
            var b = Limites(p);
            rel.AppendLine($"{nome}: {tris} triângulos, {lods} níveis de detalhe, tamanho {b.size:F2}");
            return p;
        }

        static Bounds Limites(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Object.DestroyImmediate(go);
            return b;
        }

        // ------------------------------------------------------------------ pedras
        // As pedras do mapa são pedaços de baixo polígono dentro de malhas de props (atlas PropsGERAL, região de pedra
        // U 0,12–0,41 / V 0,70–1,0). Uma malha feita só desses pedaços vira rochedos reais: um por pedaço, do tamanho
        // dele, um pouco enterrado e com giro sorteado. Malhas misturadas (pedra + outra coisa) ficam como estão.
        static int Pedras(UnityEngine.SceneManagement.Scene cena, Transform pai, Dictionary<string, GameObject> prefabs, List<Renderer> originais)
        {
            var modelos = new[] { prefabs["kx_rochedo_a"], prefabs["kx_rochedo_b"], prefabs["kx_rochedo_c"] };
            var lim = modelos.Select(Limites).ToArray();
            int n = 0, malhas = 0;
            foreach (var r in cena.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (r.sharedMaterials.Length != 1 || r.sharedMaterial == null || r.sharedMaterial.name != "PropsGERAL") continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh; var v = m.vertices; var uv = m.uv; var tri = m.triangles;
                if (uv.Length != v.Length || tri.Length == 0 || tri.Length > 3 * 4000) continue;
                var chave = new Dictionary<Vector3Int, int>(); var id = new int[v.Length];
                for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 1000f); if (!chave.TryGetValue(k, out int j)) chave[k] = j = chave.Count; id[i] = j; }
                var raiz = Enumerable.Range(0, chave.Count).ToArray();
                int R(int x) { while (raiz[x] != x) { raiz[x] = raiz[raiz[x]]; x = raiz[x]; } return x; }
                for (int t = 0; t < tri.Length; t += 3) { int a = R(id[tri[t]]); raiz[R(id[tri[t + 1]])] = a; raiz[R(id[tri[t + 2]])] = a; }
                var comps = new Dictionary<int, (Bounds b, int n, bool pedra)>();
                for (int t = 0; t < tri.Length; t += 3)
                {
                    int c = R(id[tri[t]]);
                    var p0 = r.transform.TransformPoint(v[tri[t]]);
                    if (!comps.TryGetValue(c, out var e)) e = (new Bounds(p0, Vector3.zero), 0, true);
                    for (int k = 0; k < 3; k++)
                    {
                        e.b.Encapsulate(r.transform.TransformPoint(v[tri[t + k]]));
                        var u = uv[tri[t + k]];
                        if (u.x < .12f || u.x > .41f || u.y < .70f || u.y > 1.0f) e.pedra = false;
                    }
                    e.n++; comps[c] = e;
                }
                if (comps.Count == 0 || comps.Values.Any(e => !e.pedra || e.n > 200 || e.b.size.magnitude > 25f)) continue;
                malhas++;
                originais.Add(r);
                foreach (var e in comps.Values)
                {
                    var b = e.b;
                    var pe = new Vector3(b.center.x, b.min.y, b.center.z);
                    int qual = (int)(Sorteio(pe, 7) * 2.999f);
                    var bm = lim[qual];
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelos[qual], cena);
                    inst.transform.SetParent(pai, true);
                    inst.name = "Rochedo " + (++n);
                    float lx = b.size.x / Mathf.Max(bm.size.x, .1f), ly = b.size.y / Mathf.Max(bm.size.y, .1f), lz = b.size.z / Mathf.Max(bm.size.z, .1f);
                    float media = (lx + lz) * .5f;
                    inst.transform.SetPositionAndRotation(pe + Vector3.up * (b.size.y * -.12f), Quaternion.Euler(0f, Sorteio(pe, 8) * 360f, 0f));
                    // escala parecida com a da pedra original (sem achatar demais o modelo)
                    inst.transform.localScale = new Vector3(media, Mathf.Clamp(ly, media * .6f, media * 1.4f), media) * 1.05f;
                    // a base do modelo fica no meio (as pedras saem centradas): sobe metade da altura
                    var bi = inst.GetComponentsInChildren<Renderer>().Select(x => x.bounds).Aggregate((a, c2) => { a.Encapsulate(c2); return a; });
                    inst.transform.position += Vector3.up * (pe.y - b.size.y * .12f - bi.min.y);
                }
            }
            rel.AppendLine($"pedras: {malhas} malhas só de pedra, {n} pedaços");
            return n;
        }

        // ------------------------------------------------------------------ troca na cena
        static uint Hash(uint x) { x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16; return x; }
        static float Sorteio(Vector3 p, uint sal) => (Hash((uint)Mathf.RoundToInt(p.x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(p.z * 10f) * 19349663u ^ sal) & 0xFFFFFF) / 16777215f;

        static void Trocar(Dictionary<string, GameObject> prefabs)
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            foreach (var r0 in cena.GetRootGameObjects()) if (r0.name == "KxNatureza") Object.DestroyImmediate(r0);
            var raiz = new GameObject("KxNatureza");
            var novos = new GameObject("Modelos"); novos.transform.SetParent(raiz.transform, false);
            var troca = raiz.AddComponent<KxNaturezaTroca>();
            troca.novos = novos;
            var bJac = Limites(prefabs["kx_jacaranda"]); var bArb = Limites(prefabs["kx_arbusto"]);
            var originais = new List<Renderer>(); var grupos = new List<LODGroup>();
            int nArv = 0, nArb = 0;
            foreach (var g in cena.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<LODGroup>(true)))
            {
                var lods = g.GetLODs(); if (lods.Length == 0) continue;
                var r0 = lods[0].renderers.Where(r => r != null).ToArray(); if (r0.Length == 0) continue;
                var nomes = r0.SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).ToArray();
                bool arvore = nomes.Contains("Tree 7 log txtr") || nomes.Contains("Branches alfa txtr 1");
                bool arbusto = nomes.Contains("shrubbery-01_24") || nomes.Contains("Plants Texture_diffuseOriginal");
                if (!arvore && !arbusto) continue;
                var b = r0[0].bounds; foreach (var r in r0) b.Encapsulate(r.bounds);
                var pe = new Vector3(b.center.x, b.min.y, b.center.z);
                var modelo = arvore ? prefabs["kx_jacaranda"] : prefabs["kx_arbusto"];
                var bm = arvore ? bJac : bArb;
                float s1 = Sorteio(pe, 1), s2 = Sorteio(pe, 2), s3 = Sorteio(pe, 3);
                float alt = b.size.y / Mathf.Max(bm.size.y, .1f) * Mathf.Lerp(.9f, 1.08f, s1);
                float larg = (b.size.x + b.size.z) * .5f / Mathf.Max((bm.size.x + bm.size.z) * .5f, .1f) * Mathf.Lerp(.95f, 1.12f, s2);
                if (arvore) { alt = Mathf.Clamp(alt, .7f, 1.35f); larg = Mathf.Clamp(larg, .6f, 1.15f); }
                else { alt = Mathf.Clamp(alt, .7f, 2.2f); larg = Mathf.Clamp(larg, .7f, 2.0f); }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo, cena);
                inst.transform.SetParent(novos.transform, true);
                inst.transform.SetPositionAndRotation(pe + Vector3.down * .05f, Quaternion.Euler(0f, s3 * 360f, 0f));
                inst.transform.localScale = new Vector3(larg, alt, larg);
                inst.name = (arvore ? "Arvore " : "Arbusto ") + (arvore ? ++nArv : ++nArb);
                grupos.Add(g);
                foreach (var l in lods) foreach (var r in l.renderers) if (r != null && !originais.Contains(r)) originais.Add(r);
            }
            int nPed = Pedras(cena, novos.transform, prefabs, originais);
            troca.originais = originais.ToArray(); troca.gruposOriginais = grupos.ToArray();
            raiz.SetActive(true); novos.SetActive(false);   // a cena fica com os originais; o jogo troca (KxVegetacao)
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            rel.AppendLine($"troca: {nArv} árvores -> jacarandá, {nArb} arbustos -> Searsia, {nPed} pedras -> rochedos; {originais.Count} renderers originais na lista");
        }
    }
}
