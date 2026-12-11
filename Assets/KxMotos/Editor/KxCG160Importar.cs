using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using P = KxMotos.MotoParticao;

namespace KxMotos
{
    /// <summary>
    /// Honda CG 160 Fan 2025: configura o FBX (sem compressão de malha, normais do modelo, hierarquia preservada), cria os materiais de função,
    /// a malha da tela do painel, os manetes, o perfil e a partição da oficina. Rodar depois de Tools/CG160/preparar.py.
    /// Menu KxMotos > CG 160 > Importar, ou -executeMethod KxMotos.KxCG160Importar.Batch (cópia de QA).
    /// </summary>
    public static class KxCG160Importar
    {
        const string Pasta = "Assets/KxMotos/Resources/MotoCG160/", Fbx = Pasta + "Honda_CG160_Fan_2025.fbx", Arte = "Assets/KxMotos/Art/CG160/";
        const int K = MotoCG160.Tipo;

        public static void Batch() { try { Importar(); EditorApplication.Exit(0); } catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); } }

        [MenuItem("KxMotos/CG 160/Importar")]
        public static void Importar()
        {
            foreach (var d in new[] { Arte + "Materiais", Arte + "Texturas" }) Directory.CreateDirectory(d);
            AssetDatabase.Refresh(); var mats = Materiais(); Modelo(mats); var raiz = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            Tela(raiz); Manetes(raiz); Oficina(raiz); AssetDatabase.SaveAssets(); Conferir(raiz);
        }

        // ------------------------------------------------------------------ texturas próprias (nada do pacote original vai para o jogo)
        static Texture2D Textura(string nome, int n, bool normal, System.Func<float, float, Color> f)
        {
            string p = Arte + "Texturas/" + nome + ".png"; var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) t.SetPixel(x, y, f((x + .5f) / n, (y + .5f) / n)); t.Apply(); File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p);
            var i = (TextureImporter)AssetImporter.GetAtPath(p); i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; i.sRGBTexture = !normal; i.mipmapEnabled = true; i.wrapMode = TextureWrapMode.Repeat; i.anisoLevel = 8; i.maxTextureSize = n; i.textureCompression = TextureImporterCompression.CompressedHQ; i.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        static float Celula(float u, float v, int n, out float borda)
        {
            float x = u * n, y = v * n, d1 = 9f, d2 = 9f; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), id = 0;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    int cx = (ix + i + n) % n, cy = (iy + j + n) % n; var r = new System.Random(cx * 7349 + cy * 911 + 17); float px = ix + i + (float)r.NextDouble() * .8f + .1f, py = iy + j + (float)r.NextDouble() * .8f + .1f, d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    if (d < d1) { d2 = d1; d1 = d; id = cx * 31 + cy; } else if (d < d2) d2 = d;
                }
            borda = d2 - d1; return id;
        }
        static Texture2D Relevo(string nome, int n, int celulas, float forca, float vinco) => Textura(nome, n, true, (u, v) =>
        {
            float A(float a, float b) { Celula(Mathf.Repeat(a, 1f), Mathf.Repeat(b, 1f), celulas, out float bd); return Mathf.SmoothStep(0f, 1f, bd / vinco); }
            float e = 1f / n, dx = (A(u + e, v) - A(u - e, v)) * forca, dy = (A(u, v + e) - A(u, v - e)) * forca; var k = new Vector3(-dx, -dy, 1f).normalized; return new Color(k.x * .5f + .5f, k.y * .5f + .5f, k.z * .5f + .5f, 1f);
        });

        static Dictionary<string, Material> Materiais()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var r = new Dictionary<string, Material>();
            var grao = Relevo("cg_grao_plastico", 256, 40, .55f, .55f); var courino = Relevo("cg_grao_courino", 512, 34, .80f, .30f);
            Material M(string nome, Color cor, float metal, float lisura, Texture2D normal = null, float forca = 1f, float escala = 1f, bool vidro = false, Texture2D mapa = null)
            {
                string p = Arte + "Materiais/" + nome + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); bool novo = m == null; if (novo) m = new Material(lit); m.shader = lit; m.name = nome;
                m.SetColor("_BaseColor", cor); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", lisura); m.SetTexture("_BaseMap", mapa); m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", forca); m.SetTextureScale("_BaseMap", Vector2.one * escala);
                if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP"); m.enableInstancing = true; if (vidro) KxShaders.MakeTransparent(m);
                if (novo) AssetDatabase.CreateAsset(m, p); EditorUtility.SetDirty(m); r[nome] = m; return m;
            }
            Color C(float v, float b = 0f) => new Color(v, v, v + b);
            // cores em sRGB linearizado pelo Unity: plástico preto ~0,05, alumínio fundido ~0,62, borracha ~0,06
            M("Pintura_cg", new Color(.10f, .18f, .60f), .30f, .58f);
            M("cg_plastico_fosco", C(.055f, .002f), 0f, .42f); M("cg_plastico_texturizado", C(.048f, .002f), 0f, .34f, grao, .35f, 9f);
            M("cg_quadro", C(.045f, .002f), .20f, .62f); M("cg_motor_escuro", C(.075f, .003f), .25f, .48f);
            M("cg_aluminio_fundido", C(.50f, .005f), .86f, .42f, grao, .16f, 14f); M("cg_aluminio_acetinado", C(.66f, .006f), 1f, .60f); M("cg_parafuso", C(.62f, .008f), 1f, .70f);
            M("cg_cromado", C(.86f, .01f), 1f, .94f); M("cg_tubo_preto", C(.052f, .001f), .15f, .46f); M("cg_tubo_interno", C(.018f), 0f, .08f); M("cg_mola_escura", C(.050f, .002f), .25f, .66f);
            M("cg_disco_usinado", C(.60f, .005f), 1f, .66f); M("cg_borracha_pneu", C(.060f), 0f, .26f); M("cg_borracha", C(.055f), 0f, .30f); M("cg_aro_liga", C(.052f, .002f), .35f, .66f);
            M("cg_banco_courino", C(.058f, .001f), 0f, .36f, courino, .55f, 3.2f); M("cg_corrente", new Color(.42f, .40f, .37f), 1f, .48f);
            M("cg_selo_prata", C(.80f, .01f), .55f, .70f); M("cg_selo_vermelho", new Color(.78f, .03f, .03f), 0f, .68f); M("cg_selo_branco", C(.86f), 0f, .68f); M("cg_aviso_laranja", new Color(.85f, .30f, .03f), 0f, .50f);
            M("cg_espelho", new Color(.82f, .86f, .90f), 1f, .985f);
            M("cg_vidro_painel", new Color(.75f, .80f, .85f, .045f), 0f, .95f, vidro: true); M("cg_vidro_farol", new Color(.85f, .90f, .95f, .18f), 0f, .96f, vidro: true); M("cg_vidro_pisca", new Color(.90f, .90f, .90f, .20f), 0f, .95f, vidro: true);
            M("cg_refletor", new Color(.50f, .02f, .02f), 0f, .80f); M("cg_tela", C(.012f), 0f, .70f); M("cg_farol_interno", C(.70f), .9f, .80f); M("cg_pisca_interno", C(.66f), .9f, .78f);
            M("cg_lanterna_lente", new Color(.42f, .015f, .012f), 0f, .90f); M("cg_lanterna_fundo", C(.40f), .8f, .70f);
            M("cg_placa_br", Color.white, 0f, .52f, mapa: AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/KxMotos/Art/OficinaReforma/Materiais/kx_ref_placa.png"));
            return r;
        }

        static void Modelo(Dictionary<string, Material> mats)
        {
            var i = (ModelImporter)AssetImporter.GetAtPath(Fbx); if (i == null) throw new FileNotFoundException(Fbx);
            i.globalScale = 1f; i.useFileScale = true; i.meshCompression = ModelImporterMeshCompression.Off; i.isReadable = true; i.meshOptimizationFlags = 0; i.weldVertices = false; i.keepQuads = false; i.indexFormat = ModelImporterIndexFormat.Auto;
            i.importNormals = ModelImporterNormals.Import; i.importTangents = ModelImporterTangents.CalculateMikk; i.importBlendShapes = false; i.importCameras = i.importLights = i.importVisibility = false; i.preserveHierarchy = true; i.sortHierarchyByName = false;
            i.addCollider = false; i.animationType = ModelImporterAnimationType.None; i.importAnimation = false; i.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; i.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in mats) i.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.Key), m.Value);
            i.SaveAndReimport();
        }

        // do espaço do modelo importado (de costas para +Z, X espelhado pelo FBX) para o do LeanPivot
        static Matrix4x4 ParaLean(GameObject raiz, Transform t) => Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) * raiz.transform.worldToLocalMatrix * t.localToWorldMatrix;
        static Transform Achar(GameObject raiz, string n) => raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n) ?? throw new InvalidDataException("Peça ausente no FBX: " + n);

        static void Tela(GameObject raiz)
        {
            var t = Achar(raiz, "cg_tela"); var src = t.GetComponent<MeshFilter>().sharedMesh; var m = Object.Instantiate(src); m.name = "tela_09_0"; m.subMeshCount = 1;
            string p = "Assets/KxMotos/Resources/PainelOLED/tela_09_0.asset"; var a = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (a != null) { EditorUtility.CopySerialized(m, a); a.name = m.name; EditorUtility.SetDirty(a); } else AssetDatabase.CreateAsset(m, p);
            var uv = m.uv; float w = uv.Max(q => q.x) - uv.Min(q => q.x), h = uv.Max(q => q.y) - uv.Min(q => q.y); if (w < 120f || h < 50f) throw new InvalidDataException("UV da tela não está em milímetros: " + w + " x " + h);
            string f = "Assets/KxMotos/Resources/PainelOLED/telas_medidas.json"; var l = JsonUtility.FromJson<KxPainelOLED.ListaTelas>(File.ReadAllText(f)); var lista = l.telas.Where(x => x.moto != K).ToList();
            lista.Add(new KxPainelOLED.Tela { moto = K, indice = 0, caminho = "LeanPivot/Direcao/cg_tela", peca = "cg_tela", malha = "tela_09_0", largura = w, altura = h }); l.telas = lista.ToArray();
            File.WriteAllText(f, "{\"telas\":[\n" + string.Join(",\n", l.telas.Select(x => JsonUtility.ToJson(x))) + "\n]}\n"); AssetDatabase.ImportAsset(f);
        }

        // ------------------------------------------------------------------ manetes e acelerador (Resources/Pecas/manetes.json)
        [System.Serializable] sealed class Catalogo { public Ficha[] motos; }
        [System.Serializable] sealed class Ficha { public int moto; public Manete[] manetes; public Manete acelerador, manoplaEsquerda; }
        [System.Serializable] sealed class Manete { public bool direita; public string nome; public Vector3 pivo; public Vector3[] amostras, linha; public Vector3 eixo; public float raio; public int faces; }
        static void Manetes(GameObject raiz)
        {
            Manete Uma(string n, bool dir, bool punho)
            {
                var t = Achar(raiz, n); var me = t.GetComponent<MeshFilter>().sharedMesh; var M = ParaLean(raiz, t); var v = me.vertices.Select(q => M.MultiplyPoint3x4(q)).ToArray(); int faces = 0; for (int s = 0; s < me.subMeshCount; s++) faces += (int)me.GetIndexCount(s) / 3;
                v = v.OrderBy(q => Mathf.Abs(q.x)).ToArray(); Vector3 Fatia(float f) { float x = Mathf.Lerp(Mathf.Abs(v[0].x), Mathf.Abs(v[v.Length - 1].x), f); var l = v.Where(q => Mathf.Abs(Mathf.Abs(q.x) - x) < .007f).ToArray(); return l.Aggregate(Vector3.zero, (a, b) => a + b) / Mathf.Max(1, l.Length); }
                var r = new Manete { direita = dir, nome = n, faces = faces, amostras = new[] { v[v.Length / 8], v[v.Length / 2], v[v.Length * 7 / 8] } };
                var f = MotoCG160.Ficha;
                if (punho) { r.pivo = dir ? f.Manopla : f.ManoplaEsq; r.eixo = dir ? f.EixoManopla : f.EixoManoplaEsq; r.raio = .0136f; }
                else { r.pivo = Fatia(.06f); r.linha = new[] { Fatia(dir ? .40f : .48f), Fatia(dir ? .62f : .66f), Fatia(dir ? .83f : .86f) }; }
                return r;
            }
            string p = "Assets/KxMotos/Resources/Pecas/manetes.json"; var c = JsonUtility.FromJson<Catalogo>(File.ReadAllText(p)); var nova = new Ficha { moto = K, manetes = new[] { Uma("Manete_embreagem", false, false), Uma("Manete_freio", true, false) }, acelerador = Uma("Punho_direito", true, true), manoplaEsquerda = Uma("Punho_esquerdo", false, true) };
            // acrescenta no texto, sem regravar as outras motos
            string txt = File.ReadAllText(p), ini = "{\"moto\": " + K + ","; int i = txt.IndexOf(ini, System.StringComparison.Ordinal); if (i < 0) i = txt.IndexOf("{\"moto\":" + K + ",", System.StringComparison.Ordinal);
            if (i >= 0) txt = txt.Substring(0, txt.LastIndexOf(',', i)) + "]}"; int fim = txt.LastIndexOf(']'); txt = txt.Substring(0, fim).TrimEnd() + ", " + JsonUtility.ToJson(nova) + "]}\n";
            if (JsonUtility.FromJson<Catalogo>(txt).motos.Length < c.motos.Length) throw new InvalidDataException("manetes.json"); File.WriteAllText(p, txt); AssetDatabase.ImportAsset(p);
        }

        // ------------------------------------------------------------------ oficina
        static T Criar<T>(string p) where T : ScriptableObject { var a = AssetDatabase.LoadAssetAtPath<T>(p); if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, p); } return a; }
        static void Oficina(GameObject raiz)
        {
            var f = Criar<MotoOficinaPerfil>("Assets/KxMotos/Resources/Pecas/Perfis/moto_" + K + ".asset"); f.moto = K; f.origemModelo = "Honda CG 160 Fan 2025 (Tools/CG160)"; f.bolhaDependeFrente = false;
            f.contatoPiloto = new Vector3(.222f, .2975f, -.096f); f.contatoGarupa = new Vector3(.200f, .4340f, -.431f);
            f.contatosIndividuais = new[] { new Vector3(-.222f, .2975f, -.096f), new Vector3(.222f, .2975f, -.096f), new Vector3(-.196f, .4340f, -.431f), new Vector3(.200f, .4340f, -.431f) }; EditorUtility.SetDirty(f);

            var a = Criar<P>("Assets/KxMotos/Resources/Pecas/Particoes/moto_" + K + ".asset"); a.moto = K; a.versao = 1; var l = new List<P.Peca>(); string baseC = "Modelo[0]/" + raiz.transform.GetChild(0).name + "[0]/";
            void Pc(string nome, int slot, string parte) { Achar(raiz, nome); l.Add(new P.Peca { caminho = baseC + nome + "[0]", partes = new[] { new P.Parte { slot = slot, parte = parte } } }); }
            int S(MotoSlot s) => (int)s;
            Pc("Escape", S(MotoSlot.Escape), "silencioso"); Pc("Escape_duto", S(MotoSlot.Escape), "duto");
            Pc("Frente", S(MotoSlot.Frente), "mascara"); Pc("Frente_abas", S(MotoSlot.Frente), "abas"); foreach (var n in new[] { "Farol_carcaca", "Farol_refletor", "Farol_vidro" }) Pc(n, S(MotoSlot.Frente), "farol");
            Pc("Painel", S(MotoSlot.Painel), "carcaca"); Pc("Painel_vidro", S(MotoSlot.Painel), "lente"); Pc("Painel_gravura", S(MotoSlot.Painel), "carcaca"); Pc("cg_tela", S(MotoSlot.Painel), "tela");
            Pc("Rabeta", S(MotoSlot.Rabeta), "rabeta"); Pc("Rabeta_lateral", S(MotoSlot.Rabeta), "lateral"); Pc("Alcas", S(MotoSlot.Rabeta), "alcas"); Pc("Lanterna_fundo", S(MotoSlot.Rabeta), "lanterna"); Pc("Lanterna_lente", S(MotoSlot.Rabeta), "lanterna");
            Pc("Suporte_placa", S(MotoSlot.Placa), "suporte"); Pc("Placa", S(MotoSlot.Placa), "placa"); Pc("Paralama_diant", S(MotoSlot.Paralama), "paralama");
            Pc("Tanque_abas", S(MotoSlot.Carenagem), "aletas"); Pc("Laterais", S(MotoSlot.Carenagem), "tampas");
            foreach (var d in new[] { "esq", "dir" })
            {
                Pc("Retrovisor_" + d, S(MotoSlot.Retrovisores), d);
                foreach (var n in new[] { "Seta_frente_", "Seta_vidro_frente_", "Seta_lampada_frente_" }) Pc(n + d, S(MotoSlot.SetasFrente), d);
                foreach (var n in new[] { "Seta_tras_", "Seta_lampada_tras_" }) Pc(n + d, S(MotoSlot.SetasTras), d);
                Pc("Pedaleira_piloto_" + d, -2, "pedaleira_" + d); Pc("Pedaleira_garupa_" + d, -2, "pedaleira_garupa_" + d);
            }
            Pc("Quadro", -1, "quadro"); Pc("Banco", -1, "banco"); Pc("Roda_diant_aro", -1, "aro"); Pc("Roda_tras_aro", -1, "aro");
            a.pecas = l.ToArray();
            P.Opcao O(MotoSlot s, string id, string nome, string desc, params string[] mantem) => new P.Opcao { slot = (int)s, id = id, nome = nome, descricao = desc, mantem = mantem };
            a.opcoes = new[]
            {
                O(MotoSlot.Frente, "nenhuma", "Sem frente", "Retira farol, máscara e abas; garfo, mesa e guidão à mostra"),
                O(MotoSlot.Painel, "nenhuma", "Sem painel", "Retira o painel Blackout; as informações continuam no HUD"),
                O(MotoSlot.Rabeta, "nenhuma", "Sem rabeta", "Retira rabeta, laterais, alças e lanterna; fica o banco no subchassi"), O(MotoSlot.Rabeta, "sem_alcas", "Sem alças", "Rabeta de fábrica sem as alças da garupa", "rabeta", "lateral", "lanterna"),
                O(MotoSlot.Placa, "nenhuma", "Sem suporte de placa", "Retira suporte, refletor e placa"), O(MotoSlot.Placa, "sem_placa", "Só o suporte", "Suporte de fábrica sem a placa", "suporte"),
                O(MotoSlot.Paralama, "nenhuma", "Sem paralama dianteiro", "Retira a peça e os parafusos"),
                O(MotoSlot.Retrovisores, "nenhuma", "Sem retrovisores", "Hastes e espelhos retirados"), O(MotoSlot.Retrovisores, "so_esq", "Só o esquerdo", "Retira o espelho direito", "esq"), O(MotoSlot.Retrovisores, "so_dir", "Só o direito", "Retira o espelho esquerdo", "dir"),
                O(MotoSlot.SetasFrente, "nenhuma", "Sem setas dianteiras", "Corpo, lente e luz saem juntos"), O(MotoSlot.SetasTras, "nenhuma", "Sem setas traseiras", "Corpo, lente e luz saem juntos"),
                O(MotoSlot.Carenagem, "nenhuma", "Sem aletas e tampas", "Motor, filtro e quadro à mostra"), O(MotoSlot.Carenagem, "sem_aletas", "Sem aletas do tanque", "Ficam as tampas laterais", "tampas"), O(MotoSlot.Carenagem, "sem_tampas", "Sem tampas laterais", "Ficam as aletas do tanque", "aletas")
            };
            P.Dependencia D(MotoSlot s, MotoSlot requer, string[] aceita) => new P.Dependencia { slot = (int)s, requer = (int)requer, aceita = aceita };
            a.dependencias = new[] { D(MotoSlot.SetasFrente, MotoSlot.Frente, new[] { "original" }), D(MotoSlot.Painel, MotoSlot.Frente, new[] { "original" }), D(MotoSlot.Placa, MotoSlot.Rabeta, new[] { "original", "sem_alcas" }), D(MotoSlot.SetasTras, MotoSlot.Placa, new[] { "original", "sem_placa" }) };
            a.nomes = new[] { new P.NomeSlot { slot = (int)MotoSlot.Carenagem, nome = "Aletas e tampas" } }; a.apoios = new P.Apoio[0]; a.trocas = new string[0]; EditorUtility.SetDirty(a);
        }

        // ------------------------------------------------------------------ conferência contra o Blender
        static void Conferir(GameObject raiz)
        {
            int tri = 0, vert = 0; var vazios = new List<string>(); var sb = new System.Text.StringBuilder();
            foreach (var f in raiz.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = f.sharedMesh; int t = 0; for (int s = 0; s < m.subMeshCount; s++) t += (int)m.GetIndexCount(s) / 3; tri += t; vert += m.vertexCount; if (t == 0) vazios.Add(f.name);
                foreach (var x in f.GetComponent<MeshRenderer>().sharedMaterials) if (x == null || !AssetDatabase.GetAssetPath(x).StartsWith(Arte)) vazios.Add(f.name + " material " + (x != null ? x.name : "nulo"));
                sb.AppendLine($"{f.name};{t};{m.vertexCount};{m.subMeshCount};normais={m.normals.Length == m.vertexCount};tangentes={m.tangents.Length == m.vertexCount};uv={m.uv.Length == m.vertexCount};cor={m.colors32.Length == m.vertexCount}");
            }
            var b = new Bounds(); bool pr = true; foreach (var r in raiz.GetComponentsInChildren<Renderer>()) { if (pr) { b = r.bounds; pr = false; } else b.Encapsulate(r.bounds); }
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/cg160_fbx.csv", sb.ToString()); Debug.Log($"RESULTADO CG 160: {tri} triângulos, {vert} vértices, {raiz.GetComponentsInChildren<MeshFilter>(true).Length} peças, caixa {b.size:F3}, problemas: {(vazios.Count == 0 ? "nenhum" : string.Join(", ", vazios))}");
        }
    }
}
