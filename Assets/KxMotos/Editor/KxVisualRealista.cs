using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Troca os materiais do mapa Projeto Grau 2 pelo shader KxMotos/SuperficieRealista com a biblioteca de
    /// materiais PBR (Assets/KxMotos/Art/MateriaisRealistas, texturas CC0 da Poly Haven).
    ///
    /// Reprodutível: pode rodar de novo quantas vezes quiser (as regras definem o resultado, não o estado anterior).
    /// O arquivo .mat continua o mesmo (mesmo GUID): a cena não muda, só o shader e as propriedades do material.
    /// Para desfazer: restaurar a pasta Material do backup (Backup_Visual_PG2_*\LEIA-ME.md).
    ///
    /// Menu: KxMotos > Visual > Aplicar materiais realistas no mapa. Lote:
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxVisualRealista.Batch -quit
    /// Relatório: Logs/Visual/conversao_materiais.csv
    /// </summary>
    public static class KxVisualRealista
    {
        public const string Biblioteca = "Assets/KxMotos/Art/MateriaisRealistas";
        public const string NomeShader = "KxMotos/SuperficieRealista";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------------ biblioteca (id Poly Haven → pasta e tamanho real)
        static readonly Dictionary<string, (string grupo, float metros)> Conjuntos = new Dictionary<string, (string, float)>
        {
            { "asphalt_03", ("Asfalto", 2.05f) }, { "asphalt_02", ("Asfalto", 3.0f) },
            { "concrete_pavement", ("Calcada", 1.8f) }, { "interlocking_concrete_pavers", ("Calcada", 1.8f) }, { "cracked_concrete", ("Calcada", 2.0f) },
            { "granular_concrete", ("MeioFio", 2.4f) },
            { "painted_plaster_wall", ("Reboco", 2.0f) }, 
             { "grey_plaster_03", ("Reboco", 1.0f) },
            { "brick_wall_02", ("Tijolo", 2.0f) },
            { "clay_roof_tiles_02", ("Telha", 2.5f) }, 
            { "concrete_wall_008", ("Concreto", 2.71f) },
            { "green_metal_rust", ("Metal", 1.0f) }, { "painted_metal_shutter", ("Metal", 2.0f) }, 
            { "old_planks_02", ("Madeira", 2.0f) },
            { "dry_ground_01", ("Terra", 4.0f) }, 
            { "Grass001", ("Grama", 1.4f) },    // ambientCG (CC0)
            { "gray_rocks", ("Pedra", 1.8f) }, { "forest_leaves_02", ("Folhagem", 3.0f) }, 
        };

        public enum Modo { Nenhum = 0, Realcar = 1, Substituir = 2, Terreno = 3 }

        /// <summary>Receita de um material.</summary>
        public sealed class Receita
        {
            public Modo modo;
            public string c1, c2, c3;               // conjuntos (camadas 1, 2 e 3)
            public float escala = -1f;              // metros por repetição (−1 = tamanho real do conjunto)
            public float normal = 1f, lisura = 1f, ao = 1f, metal = 1f;
            public float detCor = 0.55f, detLisura = 0.85f, detMatiz = 0.35f, mipOrig = 0f, vidro = 0f;
            public float ruido = 18f, variacao = 0.4f, sujeira = 0.3f, escorrido = 0f;
            public float terra = 0.3f, pedra = 1f, inclinacao = 0.45f;
            public Color tint = Color.white, tint2 = Color.white, tint3 = Color.white;
            public Color corSujeira = new Color(0.42f, 0.38f, 0.33f);
            public string regra;
            public Receita Com(Action<Receita> a) { var r = (Receita)MemberwiseClone(); a(r); return r; }
        }

        // ---- receitas base
        static Receita Realcar(string c, float detCor = 0.55f, float normal = 1f) => new Receita { modo = Modo.Realcar, c1 = c, detCor = detCor, normal = normal };
        static Receita Subst(string c) => new Receita { modo = Modo.Substituir, c1 = c, detCor = 1f };
        static Receita Terreno(float terra) => new Receita
        {
            // grama de gramado (ambientCG Grass001: verde de grama-esmeralda), terra marrom e pedra cinza nas encostas
            modo = Modo.Terreno, c1 = "Grass001", c2 = "dry_ground_01", c3 = "gray_rocks", terra = terra, pedra = 1f, inclinacao = 0.42f,
            ruido = 26f, variacao = 0.5f, sujeira = 0.1f, lisura = 0.45f, tint = new Color(0.78f, 0.84f, 0.62f), tint2 = new Color(0.86f, 0.74f, 0.62f),
            corSujeira = new Color(0.45f, 0.38f, 0.28f),
        };

        static readonly Receita Asfalto = Realcar("asphalt_02", 0.6f).Com(r => { r.detMatiz = 0f; r.tint = new Color(0.92f, 0.93f, 0.95f); r.ruido = 14f; r.variacao = 0.35f; r.sujeira = 0.22f; r.corSujeira = new Color(0.3f, 0.29f, 0.27f); });
        static readonly Receita AsfaltoNovo = Subst("asphalt_02").Com(r => { r.ruido = 14f; r.variacao = 0.4f; r.sujeira = 0.25f; r.corSujeira = new Color(0.3f, 0.29f, 0.27f); r.tint = new Color(0.82f, 0.83f, 0.86f); });
        static readonly Receita AsfaltoVelho = Subst("asphalt_03").Com(r => { r.tint = new Color(0.95f, 1.1f, 1.28f); r.ruido = 14f; r.variacao = 0.4f; r.sujeira = 0.28f; r.corSujeira = new Color(0.3f, 0.29f, 0.27f); });
        static readonly Receita Calcada = Subst("concrete_pavement").Com(r => { r.tint = new Color(0.9f, 0.98f, 1.1f); r.ruido = 12f; r.variacao = 0.35f; r.sujeira = 0.25f; });
        static readonly Receita Concreto = Subst("concrete_wall_008").Com(r => { r.tint = new Color(0.92f, 0.97f, 1.1f); r.ruido = 14f; r.escorrido = 0.55f; r.sujeira = 0.35f; });
        static readonly Receita Reboco = Realcar("painted_plaster_wall", 0.5f, 0.85f).Com(r => { r.ruido = 12f; r.escorrido = 0.5f; r.sujeira = 0.3f; r.variacao = 0.3f; });
        static readonly Receita Fachada = Reboco.Com(r => { r.vidro = 1f; });
        static readonly Receita TerraDet = Realcar("dry_ground_01", 0.45f, 0.9f).Com(r => { r.ruido = 30f; r.sujeira = 0.15f; });

        // ---- regras por nome (material ou textura principal), sem acento e em minúsculas; a primeira que casa vale
        static readonly (string[] chaves, Receita receita)[] Regras =
        {
            (new[] { "forestmossy", "grassmedium", "grama01", "grasss" }, Terreno(0.25f)),
            (new[] { "ground_soil", "=dirt" }, Terreno(0.92f)),
            (new[] { "treerootspine" }, Subst("forest_leaves_02").Com(r => { r.ruido = 30f; r.sujeira = 0.1f; })),
            (new[] { "faixasdepedestre" }, Asfalto.Com(r => r.detCor = 0.35f)),
            (new[] { "roadcracked_brokenline", "baseloravenida", "basecoloravenida", "concrete_wall_012", "road_road_0005", "doubleline", "brokenline", "ciclofaixa" }, Asfalto),
            (new[] { "road_asphalt2b", "asphaltold1", "roadold_plain", "2025-05-02 205733", "asphalt14", "road_gravel" }, AsfaltoNovo),
            (new[] { "asphalt_broken", "asphaltold_new", "asphalt16" }, AsfaltoVelho),
            (new[] { "=34c" }, Realcar("concrete_pavement", 0.35f, 0.8f).Com(r => { r.ruido = 14f; r.sujeira = 0.2f; })),
            (new[] { "chaoautoescola", "2025-05-26 202904" }, Realcar("granular_concrete", 0.2f, 0.6f).Com(r => r.ruido = 14f)),
            (new[] { "barraco", "casafavela", "casadebarro" }, Fachada),
            (new[] { "portao" }, Realcar("green_metal_rust", 0.2f, 0.6f).Com(r => r.detLisura = 0.5f)),
            (new[] { "textureseamless-oldjoo" }, Realcar("granular_concrete", 0.2f, 0.5f)),
            (new[] { "winter_park" }, new Receita { modo = Modo.Nenhum }),
            (new[] { "concreteplates1", "medievalfloor3", "concreteplatesold", "concretesidewalk7", "calcada1", "calcadaretxt", "oldfloora" }, Calcada),
            (new[] { "concrete_pavers_diff" }, Subst("interlocking_concrete_pavers").Com(r => { r.ruido = 20f; r.sujeira = 0.35f; })),
            (new[] { "concretefloors0041", "concrete_base13", "concrete_base12" }, Subst("cracked_concrete").Com(r => { r.tint = new Color(0.95f, 1.06f, 1.22f); r.ruido = 20f; r.sujeira = 0.35f; })),
            (new[] { "concretebunker7", "concrete_0018", "concretebare", "concretedirty0", "concrete03" }, Concreto),
            (new[] { "concretedamagedrebar", "concretemossy", "concretebunkerdirty", "plasterdamaged", "concretefencesoviet", "paredes", "parede1" }, Reboco),
            (new[] { "roads0132", "textureseamless-uluuu9", "granular" }, Realcar("granular_concrete", 0.5f).Com(r => r.ruido = 16f)),
            (new[] { "textureseamless-hlh7" }, Realcar("concrete_pavement", 0.3f, 0.6f).Com(r => r.ruido = 20f)),
            (new[] { "cobblestone", "2025-06-21 133841", "stonejapanese", "tilessquarepool" }, Realcar("granular_concrete", 0.15f, 0.5f).Com(r => { r.escala = 1f; r.ruido = 16f; })),
            (new[] { "ground080", "ground079" }, Realcar("dry_ground_01", 0.2f, 0.5f).Com(r => { r.escala = 2f; r.ruido = 40f; r.sujeira = 0f; })),
            (new[] { "textureseamless-qjtx", "=223", "textureseamless-mbfc", "textureseamless-x3y" }, TerraDet),
            (new[] { "roofing_asbestos" }, Realcar("concrete_wall_008", 0.45f, 0.8f).Com(r => { r.escala = 1.5f; r.escorrido = 0.3f; })),
            (new[] { "rooftiles", "telha", "telhado" }, Realcar("clay_roof_tiles_02", 0.5f)),
            (new[] { "brick", "tijolo" }, Realcar("brick_wall_02", 0.5f).Com(r => r.escorrido = 0.3f)),
            (new[] { "doorsrollup" }, Realcar("painted_metal_shutter", 0.45f)),
            (new[] { "propsgeral", "atlas_02props", "bancoitu", "energia_base" }, Realcar("grey_plaster_03", 0.2f, 0.4f)),
        };

        // ---- por superfície (classificação do KxInventarioVisual), quando nenhuma regra casou
        static Receita PorSuperficie(string sup)
        {
            switch (sup)
            {
                case "fachada_atlas": return Fachada;
                case "reboco": return Reboco;
                case "concreto": return Realcar("concrete_wall_008", 0.5f).Com(r => { r.escorrido = 0.45f; r.ruido = 14f; });
                case "calcada": return Calcada;
                case "asfalto": return Asfalto;
                case "faixa_pintura_rua": return Asfalto.Com(r => r.detCor = 0.5f);
                case "meio_fio": return Realcar("granular_concrete", 0.5f);
                case "terra": return TerraDet;
                case "grama": return Terreno(0.2f);
                case "telha": return Realcar("clay_roof_tiles_02", 0.5f);
                case "tijolo": return Realcar("brick_wall_02", 0.5f);
                case "metal": return Realcar("green_metal_rust", 0.35f, 0.8f).Com(r => { r.detLisura = 0.6f; r.sujeira = 0.2f; });
                case "madeira": return Realcar("old_planks_02", 0.35f, 0.6f);
                default: return null;
            }
        }

        public static Receita Escolher(Material m, string superficie)
        {
            var nomes = new List<string> { KxInventarioVisual.Normalizar(m.name) };
            var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
            if (tex != null) nomes.Add(KxInventarioVisual.Normalizar(tex.name));
            foreach (var (chaves, receita) in Regras)
                foreach (var c in chaves)
                    if (c.StartsWith("=") ? nomes.Any(n => n == c.Substring(1)) : nomes.Any(n => n.Contains(c)))   // "=x": nome exato
                        return receita.Com(r => r.regra = "nome:" + c);
            var p = PorSuperficie(superficie);
            return p?.Com(r => r.regra = "superficie:" + superficie);
        }

        // ------------------------------------------------------------------ aplicação
        static Texture2D Tex(string conjunto, string tipo)
        {
            if (string.IsNullOrEmpty(conjunto) || !Conjuntos.TryGetValue(conjunto, out var c)) return null;
            string ext = tipo == "cor" ? ".jpg" : ".png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{Biblioteca}/{c.grupo}/{conjunto}/{conjunto}_{tipo}{ext}");
        }

        static float Metros(string conjunto) => conjunto != null && Conjuntos.TryGetValue(conjunto, out var c) ? c.metros : 2f;

        static readonly string[] PalavrasModo = { "_KXMODO_NENHUM", "_KXMODO_REALCAR", "_KXMODO_SUBSTITUIR", "_KXMODO_TERRENO" };

        public static void Aplicar(Material m, Receita r, Shader sh, Texture2D ruido)
        {
            m.shader = sh;   // mesmo nome de propriedades do Lit: texturas, cor, recorte e transparência continuam
            foreach (var k in PalavrasModo) m.DisableKeyword(k);
            m.EnableKeyword(PalavrasModo[(int)r.modo]);
            m.SetFloat("_KxModo", (int)r.modo);
            void T(string prop, Texture2D t) => m.SetTexture(prop, t);   // camada sem conjunto fica vazia (sem referência solta)
            T("_KxCor", Tex(r.c1, "cor")); T("_KxNormal", Tex(r.c1, "normal")); T("_KxMascara", Tex(r.c1, "mascara"));
            T("_KxCor2", Tex(r.c2, "cor")); T("_KxNormal2", Tex(r.c2, "normal")); T("_KxMascara2", Tex(r.c2, "mascara"));
            T("_KxCor3", Tex(r.c3, "cor")); T("_KxNormal3", Tex(r.c3, "normal")); T("_KxMascara3", Tex(r.c3, "mascara"));
            T("_KxRuido", ruido);
            m.SetFloat("_KxEscala", r.escala > 0f ? r.escala : Metros(r.c1));
            m.SetFloat("_KxEscala2", Metros(r.c2));
            m.SetFloat("_KxEscala3", Metros(r.c3));
            m.SetColor("_KxCorTint", r.tint); m.SetColor("_KxCorTint2", r.tint2); m.SetColor("_KxCorTint3", r.tint3);
            m.SetFloat("_KxForcaNormal", r.normal);
            m.SetFloat("_KxLisura", r.lisura);
            m.SetFloat("_KxMetalico", r.metal);
            m.SetFloat("_KxForcaAO", r.ao);
            m.SetFloat("_KxDetalheCor", r.detCor);
            m.SetFloat("_KxDetalheLisura", r.detLisura);
            m.SetFloat("_KxDetalheMatiz", r.detMatiz);
            m.SetFloat("_KxMipOriginal", r.mipOrig);
            m.SetFloat("_KxVidroAtlas", r.vidro);
            m.SetFloat("_KxAntiRepeticao", 1f);
            m.SetFloat("_KxRuidoEscala", r.ruido);
            m.SetFloat("_KxVariacao", r.variacao);
            m.SetFloat("_KxSujeira", r.sujeira);
            m.SetColor("_KxSujeiraCor", r.corSujeira);
            m.SetFloat("_KxEscorrido", r.escorrido);
            m.SetFloat("_KxInclinacao", r.inclinacao);
            m.SetFloat("_KxTerra", r.terra);
            m.SetFloat("_KxPedra", r.pedra);
            // nos modos Substituir/Terreno o relevo vem só do material real
            if (r.modo == Modo.Substituir || r.modo == Modo.Terreno) m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        /// <summary>Lisura padrão do AssetRipper (0,5) deixa tudo com cara de plástico: ajusta os materiais que ficam no Lit.</summary>
        static bool AjustarLit(Material m, string sup)
        {
            if (!m.HasProperty("_Smoothness") || m.IsKeywordEnabled("_METALLICSPECGLOSSMAP")) return false;
            float s = m.GetFloat("_Smoothness");
            if (Mathf.Abs(s - 0.5f) > 0.001f) return false;
            float novo = sup == "vidro" ? 0.95f : sup == "agua" ? s : sup == "folhagem" ? 0.18f : 0.28f;
            if (Mathf.Approximately(novo, s)) return false;
            m.SetFloat("_Smoothness", novo);
            EditorUtility.SetDirty(m);
            return true;
        }

        [MenuItem("KxMotos/Visual/Aplicar materiais realistas no mapa", priority = 10)]
        public static void Menu() => Rodar();

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Rodar()
        {
            var sh = Shader.Find(NomeShader);
            if (sh == null) throw new Exception("Shader " + NomeShader + " não encontrado (compilou?).");
            var ruido = AssetDatabase.LoadAssetAtPath<Texture2D>(Biblioteca + "/Comum/kx_ruido_variacao.png");
            if (ruido == null) throw new Exception("Textura de ruído não encontrada.");

            var itens = KxInventarioVisual.Coletar().Where(i => i.origem.StartsWith("mapa")).ToList();
            var csv = new StringBuilder("material;superficie;shader_antes;modo;regra;conjunto1;conjunto2;conjunto3;escala_m;area_m2\n");
            int convertidos = 0, ajustados = 0;
            foreach (var it in itens)
            {
                var m = it.mat;
                if (m == null || m.shader == null) continue;
                string antes = m.shader.name;
                bool lit = antes == "Universal Render Pipeline/Lit" || antes == NomeShader;
                bool transparente = m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
                Receita r = lit && !transparente ? Escolher(m, it.superficie) : null;
                if (r != null && r.modo != Modo.Nenhum)
                {
                    Aplicar(m, r, sh, ruido);
                    convertidos++;
                }
                else if (lit && m.shader == sh)
                {
                    // regra mudou para "Nenhum": o material fica no shader novo, mas sem modo (igual ao Lit)
                    foreach (var k in PalavrasModo) m.DisableKeyword(k);
                    m.EnableKeyword("_KXMODO_NENHUM"); m.SetFloat("_KxModo", 0f);
                    foreach (var tp in new[] { "_KxCor", "_KxNormal", "_KxMascara", "_KxCor2", "_KxNormal2", "_KxMascara2", "_KxCor3", "_KxNormal3", "_KxMascara3" }) m.SetTexture(tp, null);
                    EditorUtility.SetDirty(m);
                }
                else if (lit && AjustarLit(m, it.superficie)) ajustados++;
                csv.Append(m.name.Replace(';', ',')).Append(';').Append(it.superficie).Append(';').Append(antes).Append(';')
                   .Append(r != null ? r.modo.ToString() : "-").Append(';').Append(r?.regra ?? "").Append(';')
                   .Append(r?.c1).Append(';').Append(r?.c2).Append(';').Append(r?.c3).Append(';')
                   .Append(r != null ? (r.escala > 0 ? r.escala : Metros(r.c1)).ToString("0.##", inv) : "").Append(';')
                   .Append(it.area.ToString("0", inv)).AppendLine();
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/conversao_materiais.csv", csv.ToString(), new UTF8Encoding(true));
            Debug.Log($"[KxVisual] Materiais do mapa: {convertidos} no KxSuperficieRealista, {ajustados} Lit com lisura corrigida. Relatório: Logs/Visual/conversao_materiais.csv");
        }
    }
}
