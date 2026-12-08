using System;
using System.Collections.Generic;
using System.Globalization;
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
    /// Inventário visual do mapa Projeto Grau 2 e das motos/veículos.
    /// Para cada material: shader, texturas (resolução da imagem e tamanho máximo de importação no PC e no iPhone),
    /// quantos renderers o usam, área aproximada na cena (m²), exemplos de objetos e a SUPERFÍCIE (asfalto, calçada,
    /// reboco, telha, pintura de moto, cromado...), deduzida pelos nomes do material, das texturas e dos objetos.
    ///
    /// Saída: Logs/Visual/inventario.csv (separador ";", decimais com ponto) e Logs/Visual/inventario_resumo.txt.
    /// Menu: KxMotos > Visual > Inventário. Lote:
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxInventarioVisual.Batch -quit
    /// A classificação também é usada pelo KxVisualRealista (troca de materiais), por isso fica pública.
    /// </summary>
    public static class KxInventarioVisual
    {
        public const string CenaMapa = "Assets/KxMotos/Maps/ProjetoGrau2/Cena/KxMapa_ProjetoGrau2.unity";
        public const string PastaMapa = "Assets/KxMotos/Maps/ProjetoGrau2";
        public static readonly string[] PastasVeiculos =
        {
            "Assets/KxMotos/PG2Veiculos", "Assets/KxMotos/Resources/PG2Veiculos", "Assets/KxMotos/Resources/MotoAfricaTwin",
            "Assets/KxMotos/Resources/MotoBrutale", "Assets/KxMotos/Resources/MotoDucati",
        };
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        public sealed class Item
        {
            public Material mat;
            public string caminho, origem, superficie;
            public int renderers;
            public double area;
            public readonly HashSet<string> objetos = new HashSet<string>();
        }

        // ------------------------------------------------------------------ classificação
        // ordem importa: a primeira regra que bate decide. Palavras sem acento e em minúsculas.
        static readonly (string sup, string[] chaves)[] Regras =
        {
            ("agua", new[] { "mar", "agua", "water", "espuma", "piscina", "pool" }),
            ("vidro", new[] { "vidro", "glass", "janelasestadio", "windshield" }),
            ("faixa_pintura_rua", new[] { "faixasdepedestre", "faixa", "ciclofaixa", "brokenline", "doubleline" }),
            ("meio_fio", new[] { "meiofio", "meio-fio", "meio_fio", "guia", "curb", "sarjeta" }),
            ("calcada", new[] { "calcada", "sidewalk", "pavers", "concreteplates", "cobblestone", "medievalfloor", "piso", "chaoautoescola", "concretefloors" }),
            ("asfalto", new[] { "asfalto", "asphalt", "road", "estrada", "avenida", "rua", "roads0", "rodovia", "gravel" }),
            ("grama", new[] { "grama", "grass", "gramado", "lawn" }),
            ("terra", new[] { "terra", "dirt", "ground", "soil", "barro", "lama", "terreno", "rubble", "areia", "sand" }),
            ("folhagem", new[] { "arvore", "tree", "leaf", "folha", "branch", "palm", "bush", "shrub", "vegeta", "plant", "pine", "trunk", "tronco", "galho", "arbusto" }),
            ("telha", new[] { "telha", "telhado", "roof", "rooftile", "asbest", "eternit" }),
            ("tijolo", new[] { "tijolo", "brick", "bloco" }),
            ("madeira", new[] { "madeira", "wood", "crate", "caixote", "porta", "door", "banco" }),
            ("metal", new[] { "metal", "ferro", "iron", "rust", "ferrug", "portao", "grade", "rollup", "aco", "steel", "zinco", "poste", "transformador", "energia", "antena", "cacamba" }),
            ("concreto", new[] { "concreto", "concrete", "cimento", "bunker", "muro", "stone", "pedra" }),
            ("reboco", new[] { "reboco", "plaster", "parede", "wall", "paredes" }),
            ("placa", new[] { "placa", "logo", "outdoor", "panfleto", "banner", "sign", "letreiro", "decal", "camiseta", "roupa", "pichacao", "grafite" }),
            ("fachada_atlas", new[] { "casa", "casas", "predio", "barraco", "favela", "igreja", "capela", "escola", "hotel", "delegacia", "galpao",
                                      "prefeitura", "academia", "mercad", "posto", "oficina", "loja", "fabrica", "mansao", "quarteirao", "estadio",
                                      "arquibancada", "desmanche", "construcao", "burguer", "conflito", "atlas", "interior", "brecho", "patio", "sp_0" }),
        };

        static readonly (string sup, string[] chaves)[] RegrasMoto =
        {
            ("vidro_moto", new[] { "glass", "vidro", "lens", "lente", "visor", "viseira", "windshield", "bolha", "cupula" }),
            ("borracha", new[] { "tire", "tyre", "pneu", "rubber", "borracha", "grip", "manopla" }),
            ("cromado", new[] { "chrome", "cromo", "cromad", "exhaust", "escap", "ponteira", "mirror", "espelho", "retrovisor" }),
            ("aluminio", new[] { "alum", "rim", "roda", "wheel", "disc", "disco", "brake", "freio", "fork", "garfo", "swing", "balanca", "engine", "motor", "metal" }),
            ("couro", new[] { "seat", "banco", "assento", "leather", "couro" }),
            ("emissivo_moto", new[] { "light", "farol", "lanterna", "pisca", "led", "head", "tail", "indicator", "painel", "dash", "display" }),
            ("plastico", new[] { "plastic", "plastico", "black", "preto", "carenagem_int", "fender" }),
            ("pintura_moto", new[] { "paint", "pintura", "body", "carenagem", "tank", "tanque", "fairing", "color", "cor" }),
        };

        public static string Normalizar(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(d.Length);
            foreach (char c in d)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        /// <summary>Superfície de um material do mapa (ou de veículo, se veiculo = true).</summary>
        public static string Classificar(Material m, IEnumerable<string> objetos, bool veiculo)
        {
            if (m == null) return "nulo";
            var partes = new List<string> { m.name };
            foreach (var p in m.GetTexturePropertyNames())
            {
                var t = m.GetTexture(p);
                if (t != null && (p == "_BaseMap" || p == "_MainTex" || p == "baseColorTexture")) partes.Add(t.name);
            }
            string nomes = Normalizar(string.Join(" ", partes));
            string objs = objetos != null ? Normalizar(string.Join(" ", objetos.Take(12))) : "";

            if (veiculo)
            {
                foreach (var (sup, ch) in RegrasMoto) if (ch.Any(nomes.Contains)) return sup;
                foreach (var (sup, ch) in RegrasMoto) if (ch.Any(objs.Contains)) return sup;
                if (m.HasProperty("_Metallic") && m.GetFloat("_Metallic") > 0.6f) return "aluminio";
                return "outro_moto";
            }
            if (m.shader != null && m.shader.name.Contains("Mar")) return "agua";
            // emissivo com textura de placa = placa
            foreach (var (sup, ch) in Regras) if (ch.Any(nomes.Contains)) return sup;
            foreach (var (sup, ch) in Regras) if (ch.Any(objs.Contains)) return sup;
            // nomes "genéricos" (Material.104, ChatGPT Image..., Captura de tela...): normalmente placas/pôsteres
            if (nomes.Contains("chatgpt") || nomes.Contains("gemini") || nomes.Contains("captura") || nomes.Contains("picsart") || nomes.Contains("whatsapp") || nomes.Contains("imagem_"))
                return "placa";
            return "outro";
        }

        // ------------------------------------------------------------------ coleta
        [MenuItem("KxMotos/Visual/Inventário (Logs/Visual/inventario.csv)", priority = 1)]
        public static void Menu()
        {
            Rodar();
            EditorUtility.RevealInFinder("Logs/Visual/inventario.csv");
        }

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>Coleta o inventário (abre a cena do mapa; não salva nada nela).</summary>
        public static List<Item> Coletar()
        {
            var itens = new Dictionary<Material, Item>();
            Item Pegar(Material m, string origem)
            {
                if (!itens.TryGetValue(m, out var it))
                    itens[m] = it = new Item { mat = m, caminho = AssetDatabase.GetAssetPath(m), origem = origem };
                return it;
            }

            // mapa: área real de cada submalha no mundo
            var cena = EditorSceneManager.OpenScene(CenaMapa, OpenSceneMode.Single);
            foreach (var root in cena.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        var it = Pegar(mats[i], "mapa");
                        it.renderers++;
                        if (it.objetos.Count < 40) it.objetos.Add(r.name);
                        if (mesh == null || i >= mesh.subMeshCount) continue;
                        try { it.area += Area(mesh, i, r.transform.localToWorldMatrix); }
                        catch { it.area += AreaAprox(r.bounds) / Mathf.Max(1, mats.Length); }
                    }
                }

            // veículos: prefabs e modelos (glb) das pastas das motos
            foreach (var pasta in PastasVeiculos)
            {
                if (!AssetDatabase.IsValidFolder(pasta)) continue;
                foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { pasta }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                    if (go == null) continue;
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            var it = Pegar(m, "veiculo:" + Path.GetFileNameWithoutExtension(p));
                            it.renderers++;
                            if (it.objetos.Count < 40) it.objetos.Add(r.name);
                        }
                }
                // materiais soltos (sem prefab que use) também entram
                foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { pasta }))
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                    if (m != null) Pegar(m, "veiculo:sem_uso");
                }
            }
            // materiais do mapa que não aparecem na cena
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { PastaMapa }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m != null) Pegar(m, "mapa:sem_uso");
            }

            foreach (var it in itens.Values)
                it.superficie = Classificar(it.mat, it.objetos, it.origem.StartsWith("veiculo"));
            return itens.Values.OrderBy(i => i.origem.StartsWith("veiculo") ? 1 : 0).ThenByDescending(i => i.area).ThenBy(i => i.mat.name).ToList();
        }

        static double Area(Mesh mesh, int sub, Matrix4x4 m)
        {
            var v = mesh.vertices;
            var t = mesh.GetTriangles(sub);
            double a = 0;
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                Vector3 p0 = m.MultiplyPoint3x4(v[t[k]]), p1 = m.MultiplyPoint3x4(v[t[k + 1]]), p2 = m.MultiplyPoint3x4(v[t[k + 2]]);
                a += 0.5 * Vector3.Cross(p1 - p0, p2 - p0).magnitude;
            }
            return a;
        }

        static double AreaAprox(Bounds b) => 2.0 * (b.size.x * b.size.y + b.size.y * b.size.z + b.size.x * b.size.z);

        static string Tex(Material m)
        {
            var sb = new StringBuilder();
            foreach (var p in m.GetTexturePropertyNames())
            {
                var t = m.GetTexture(p);
                if (t == null) continue;
                string tp = AssetDatabase.GetAssetPath(t);
                string res = t.width + "x" + t.height;
                var ti = AssetImporter.GetAtPath(tp) as TextureImporter;
                string imp = "";
                if (ti != null)
                {
                    ti.GetSourceTextureWidthAndHeight(out int w, out int h);
                    var pc = ti.GetPlatformTextureSettings("Standalone");
                    var ios = ti.GetPlatformTextureSettings("iPhone");
                    imp = $" fonte {w}x{h} pc{(pc.overridden ? pc.maxTextureSize : ti.maxTextureSize)} ios{(ios.overridden ? ios.maxTextureSize : ti.maxTextureSize)}";
                }
                if (sb.Length > 0) sb.Append(" | ");
                sb.Append(p).Append('=').Append(t.name).Append(" [").Append(res).Append(imp).Append(']');
            }
            return sb.ToString();
        }

        static string Csv(string s) => s == null ? "" : s.Replace(';', ',').Replace('\n', ' ').Replace('\r', ' ');

        public static void Rodar()
        {
            var itens = Coletar();
            Directory.CreateDirectory("Logs/Visual");
            var sb = new StringBuilder();
            sb.AppendLine("origem;superficie;material;caminho;shader;renderers;area_m2;texturas;objetos");
            foreach (var it in itens)
            {
                sb.Append(Csv(it.origem)).Append(';').Append(it.superficie).Append(';').Append(Csv(it.mat.name)).Append(';')
                  .Append(Csv(it.caminho)).Append(';').Append(Csv(it.mat.shader != null ? it.mat.shader.name : "?")).Append(';')
                  .Append(it.renderers).Append(';').Append(it.area.ToString("0.0", inv)).Append(';')
                  .Append(Csv(Tex(it.mat))).Append(';').Append(Csv(string.Join(", ", it.objetos.Take(8)))).AppendLine();
            }
            File.WriteAllText("Logs/Visual/inventario.csv", sb.ToString(), new UTF8Encoding(true));

            var res = new StringBuilder();
            res.AppendLine("Inventário visual — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            res.AppendLine($"Materiais: {itens.Count} (mapa {itens.Count(i => i.origem.StartsWith("mapa"))}, veículos {itens.Count(i => i.origem.StartsWith("veiculo"))})");
            res.AppendLine();
            res.AppendLine("Superfície | materiais | área m² (mapa)");
            foreach (var g in itens.GroupBy(i => i.superficie).OrderByDescending(g => g.Sum(i => i.area)))
                res.AppendLine($"{g.Key,-18} | {g.Count(),4} | {g.Sum(i => i.area),12:0}");
            File.WriteAllText("Logs/Visual/inventario_resumo.txt", res.ToString(), new UTF8Encoding(true));
            Debug.Log("[KxVisual] Inventário: " + itens.Count + " materiais → Logs/Visual/inventario.csv");
        }
    }
}
