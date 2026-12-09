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
    /// Favela Mineradora (pacote Quebrada SHOP, convertido por Tools/Favela) no mapa Projeto Grau 2:
    ///  1. importação do FBX (células de 32 m: _LOD0 desenho, _COL colisão; Fav_Terreno), Mesh LOD automático;
    ///  2. materiais URP Lit a partir de materiais.json (texturas do pacote; CC0 do Poly Haven no lugar das de terceiros);
    ///  3. na cena do mapa, "KxFavela_Mineradora": células com LODGroup e colisor; terreno refeito aqui: dentro da área
    ///     construída é chão pavimentado que nunca passa dos pisos (terreno.json "area"/"chao", Tools/Favela/terreno_favela.py),
    ///     fora dela é o morro, encostado na borda e descendo até o chão do mapa (buraco onde o mapa tem pista); muros de
    ///     arrimo e fundações ("muros"); rua de acesso em asfalto do anel viário leste até a rua da favela, num vale aberto;
    ///     plantas do mapa retiradas da área e o ponto de teste (KxFavelaTeste: F8 leva à entrada).
    /// Posição: a rua de entrada (local -161,9..-134, piso na cota -6,15, z -53,5) fica 57 m a leste do anel viário leste
    /// (x≈316, y≈-2,8), ligada a ele pela rua de acesso.
    /// Lote: -executeMethod KxMotos.EditorTools.KxFavelaFerramentas.Batch (cena base) ou .Remontar (cena já integrada).
    /// Relatório: Logs/Visual/favela.txt
    /// </summary>
    public static class KxFavelaFerramentas
    {
        public const string Pasta = "Assets/KxMotos/Maps/Favelas/Mineradora/";
        const string Fbx = Pasta + "kx_favela_mineradora.fbx";
        public static readonly Vector3 Deslocamento = new Vector3(533f, 3.3f, -146.5f);
        public static readonly Vector3 EntradaLocal = new Vector3(-140f, -6.1f, -53.5f);
        static readonly StringBuilder rel = new StringBuilder();
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        public static void Batch()
        {
            rel.Clear();
            int code = 0;
            try
            {
                var args = Environment.GetCommandLineArgs();
                var cena = EditorSceneManager.OpenScene(KxMapaProjetoGrau2.CenaPath, OpenSceneMode.Single);
                if (cena.GetRootGameObjects().Any(g => g.name == "KxFavela_Mineradora"))
                    throw new InvalidOperationException("A Mineradora já está montada. Regenere em uma cópia da cena base, anterior à integração.");
                if (!args.Contains("-kxSoMontar")) { Importar(); Materiais(); }
                Montar(cena);
                AssetDatabase.SaveAssets();
                cena = EditorSceneManager.OpenScene(cena.path, OpenSceneMode.Single);
                KxVegetacaoMapa.ExportarGrama(cena);
                rel.AppendLine("grama 3D medida de novo");
                cena = EditorSceneManager.OpenScene(cena.path, OpenSceneMode.Single);
                KxMapaProjetoGrau2.GerarMinimapa(cena);
                rel.AppendLine("minimapa gerado de novo");
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); code = 1; }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/favela.txt", rel.ToString());
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ importação
        static void Importar()
        {
            AssetDatabase.Refresh();
            foreach (var png in Directory.GetFiles(Pasta + "Texturas", "*.png"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(png.Replace('\\', '/'));
                if (ti == null) continue;
                bool normal = png.EndsWith("_nor.png") || png.Contains("_n.") || png.ToLowerInvariant().Contains("normal");
                ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.alphaIsTransparency = !normal;
                ti.mipMapsPreserveCoverage = !normal;
                var ios = ti.GetPlatformTextureSettings("iPhone"); ios.overridden = true; ios.maxTextureSize = 512; ios.format = TextureImporterFormat.ASTC_6x6; ti.SetPlatformTextureSettings(ios);
                ti.SaveAndReimport();
            }
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = true;
            mi.importNormals = ModelImporterNormals.Import; mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Low; mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true;
            // Mesh LOD automático (Unity 6): cada célula ganha níveis mais leves para longe (PC e iPhone)
            var p = typeof(ModelImporter).GetProperty("generateMeshLods");
            if (p != null) p.SetValue(mi, true);
            mi.SaveAndReimport();
        }

        // ------------------------------------------------------------------ materiais
        [Serializable] class Mat { public string origem, textura, cc0, shader, @base, normal; public float[] cor, tinta; public float metal = 0f, rugosidade = .85f, alfa_valor = 1f; public bool alfa, emissivo; }

        static Dictionary<string, Material> Materiais()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var json = File.ReadAllText(Pasta + "materiais.json");
            // JsonUtility não lê dicionário: separa as entradas "nome": {...}
            var res = new Dictionary<string, Material>();
            Directory.CreateDirectory(Pasta + "Materiais");
            int i = 0, n = 0;
            while ((i = json.IndexOf("\"fv_", i, StringComparison.Ordinal)) >= 0)
            {
                int fim = json.IndexOf('"', i + 1); string nome = json.Substring(i + 1, fim - i - 1);
                int a = json.IndexOf('{', fim), b = json.IndexOf('}', a);
                var m = JsonUtility.FromJson<Mat>(json.Substring(a, b - a + 1));
                i = b;
                string caminho = Pasta + "Materiais/" + Limpo(nome) + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
                if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, caminho); }
                mat.shader = lit;
                Color cor = m.cor != null && m.cor.Length >= 3 ? new Color(m.cor[0], m.cor[1], m.cor[2]) : Color.white;
                var tex = !string.IsNullOrEmpty(m.@base) ? AssetDatabase.LoadAssetAtPath<Texture2D>(Pasta + m.@base) : null;
                if (tex != null) { mat.SetTexture("_BaseMap", tex); cor = Color.white; }
                if (m.tinta != null && m.tinta.Length >= 3) cor = new Color(m.tinta[0], m.tinta[1], m.tinta[2]);
                mat.SetColor("_BaseColor", new Color(cor.r, cor.g, cor.b, m.shader != null && m.shader.StartsWith("glass") ? .35f : 1f));
                var nor = !string.IsNullOrEmpty(m.normal) ? AssetDatabase.LoadAssetAtPath<Texture2D>(Pasta + m.normal) : null;
                if (nor != null) { mat.SetTexture("_BumpMap", nor); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", .8f); }
                // texturas CC0 vão em metros (como no Blender: UV x 0,5)
                if (m.origem == "cc0") { mat.SetTextureScale("_BaseMap", new Vector2(.5f, .5f)); }
                mat.SetFloat("_Metallic", m.metal); mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - m.rugosidade) * .6f);
                if (m.alfa) { mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", .45f); mat.EnableKeyword("_ALPHATEST_ON"); mat.SetFloat("_Cull", 0); mat.doubleSidedGI = true; }
                if (m.shader != null && m.shader.StartsWith("glass"))
                {
                    mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetOverrideTag("RenderType", "Transparent");
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = 3000; mat.SetFloat("_Smoothness", .9f);
                }
                if (m.emissivo && tex != null) { mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", tex); mat.SetColor("_EmissionColor", Color.white * .8f); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; }
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                res[nome] = mat; n++;
            }
            AssetDatabase.SaveAssets();
            // liga os materiais do FBX aos criados (pelo nome)
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            foreach (var kv in res) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            mi.SaveAndReimport();
            rel.AppendLine($"materiais: {n} (URP Lit)");
            return res;
        }

        static string Limpo(string s) { foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s.Replace('.', '_'); }

        // ------------------------------------------------------------------ montagem na cena
        [Serializable] class Terreno { public float x0, y0, passo, zbase; public int nx, ny; }

        /// <summary>
        /// Remonta a Mineradora na cena já integrada (sem precisar da cena base): devolve ao mapa as malhas de chão
        /// originais que o morro antigo tinha recortado, apaga KxFavela_Mineradora, reimporta o FBX e monta de novo
        /// com o terreno.json atual. Depois mede a grama 3D e gera o minimapa, como o Batch.
        /// Lote: -executeMethod KxMotos.EditorTools.KxFavelaFerramentas.Remontar. Relatório: Logs/Visual/favela.txt
        /// </summary>
        public static void Remontar()
        {
            rel.Clear();
            int code = 0;
            try
            {
                var cena = EditorSceneManager.OpenScene(KxMapaProjetoGrau2.CenaPath, OpenSceneMode.Single);
                var antiga = cena.GetRootGameObjects().FirstOrDefault(g => g.name == "KxFavela_Mineradora");
                if (antiga == null) throw new InvalidOperationException("KxFavela_Mineradora não está na cena: use o Batch na cena base.");
                rel.AppendLine("filhos antigos: " + string.Join(", ", antiga.transform.Cast<Transform>().Select(t => t.name).Where(n => !n.StartsWith("Fav_"))));
                rel.AppendLine($"chão do mapa devolvido: {DevolverChaoOriginal(cena, antiga.transform)} malhas");
                Object.DestroyImmediate(antiga);
                AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
                Montar(cena);
                AssetDatabase.SaveAssets();
                cena = EditorSceneManager.OpenScene(cena.path, OpenSceneMode.Single);
                KxVegetacaoMapa.ExportarGrama(cena);
                rel.AppendLine("grama 3D medida de novo");
                cena = EditorSceneManager.OpenScene(cena.path, OpenSceneMode.Single);
                KxMapaProjetoGrau2.GerarMinimapa(cena);
                rel.AppendLine("minimapa gerado de novo");
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); code = 1; }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/favela.txt", rel.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Troca as cópias de Recortes/ (chão do mapa sem a área do morro) pelas malhas originais do mapa.</summary>
        static int DevolverChaoOriginal(UnityEngine.SceneManagement.Scene cena, Transform favela)
        {
            var originais = new Dictionary<string, Mesh>();
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { KxMapaProjetoGrau2.Pasta + "/Mesh", KxMapaProjetoGrau2.Pasta + "/MeshSeparada" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>()) originais[m.name] = m;
            }
            Mesh Original(Mesh m)
            {
                if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(Pasta + "Recortes/", StringComparison.Ordinal)) return null;
                string nome = m.name.EndsWith("_semFavela", StringComparison.Ordinal) ? m.name.Substring(0, m.name.Length - "_semFavela".Length) : m.name;
                if (!originais.TryGetValue(nome, out var o)) throw new InvalidOperationException("Malha original do mapa não encontrada: " + nome);
                return o;
            }
            int n = 0;
            foreach (var g in cena.GetRootGameObjects().Where(g => g.transform != favela))
            {
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true)) { var o = Original(mf.sharedMesh); if (o != null) { mf.sharedMesh = o; n++; } }
                foreach (var mc in g.GetComponentsInChildren<MeshCollider>(true)) { var o = Original(mc.sharedMesh); if (o != null) mc.sharedMesh = o; }
            }
            return n;
        }

        static void Montar(UnityEngine.SceneManagement.Scene cena)
        {
            var raiz = new GameObject("KxFavela_Mineradora");
            raiz.transform.position = Deslocamento;
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            int celulas = 0, tris = 0;
            foreach (Transform c in modelo.transform)
            {
                if (!c.name.EndsWith("_LOD0")) continue;
                string nome = c.name.Substring(0, c.name.Length - 5);
                var go = new GameObject(nome); go.transform.SetParent(raiz.transform, false);
                go.isStatic = true;
                var vis = new GameObject("Desenho"); vis.transform.SetParent(go.transform, false); vis.isStatic = true;
                var mf = vis.AddComponent<MeshFilter>(); mf.sharedMesh = c.GetComponent<MeshFilter>().sharedMesh;
                var mr = vis.AddComponent<MeshRenderer>(); mr.sharedMaterials = c.GetComponent<MeshRenderer>().sharedMaterials;
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(.008f, new Renderer[] { mr }) });
                lg.RecalculateBounds();
                var col = modelo.transform.Find(nome + "_COL");
                if (col != null)
                {
                    var cg = new GameObject("Colisao"); cg.transform.SetParent(go.transform, false); cg.isStatic = true;
                    cg.AddComponent<MeshCollider>().sharedMesh = col.GetComponent<MeshFilter>().sharedMesh;
                }
                celulas++; tris += mf.sharedMesh.triangles.Length / 3;
            }
            rel.AppendLine($"células: {celulas}, {tris} triângulos no nível mais alto");

            var solo = new KxSoloMapa(cena, r => r.transform.IsChildOf(raiz.transform));
            var acesso = MedirAcesso(solo, raiz.transform.position);
            var cima = MedirRuaDeCima();
            var terr = TerrenoDoMorro(solo, raiz.transform, acesso, cima);
            RecortarChao(cena, raiz.transform, terr.GetComponent<MeshRenderer>().bounds);
            RuaDeAcesso(raiz.transform, acesso);
            RuaDeCima(raiz.transform, cima);
            int tiradas = TirarPlantas(cena, terr);
            rel.AppendLine($"plantas do mapa retiradas da área: {tiradas}");

            var teste = raiz.AddComponent<KxFavelaTeste>();
            teste.entrada = raiz.transform.TransformPoint(EntradaLocal); teste.rumo = 90f;
            rel.AppendLine($"entrada (F8): {teste.entrada:F1}");

            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Não foi possível salvar a cena da Mineradora.");
        }

        /// <summary>Rua de acesso: do anel viário leste até o começo da rua da favela (coordenadas locais da favela).</summary>
        struct Acesso
        {
            public float[] z, xIni, yIni;   // borda do anel viário medida em cada faixa da largura
            public float xFim, yFim, zc, meia;
            public float XIniMin => xIni.Min();
            public float Y(float x, float z)
            {
                float k = Mathf.Clamp((z - this.z[0]) / (this.z[this.z.Length - 1] - this.z[0]) * (this.z.Length - 1), 0, this.z.Length - 1.001f);
                int a = (int)k; float f = k - a;
                float x0 = Mathf.Lerp(xIni[a], xIni[a + 1], f), y0 = Mathf.Lerp(yIni[a], yIni[a + 1], f);
                return Mathf.Lerp(y0, yFim, Mathf.InverseLerp(x0, xFim, x));
            }
            public float XIni(float z)
            {
                float k = Mathf.Clamp((z - this.z[0]) / (this.z[this.z.Length - 1] - this.z[0]) * (this.z.Length - 1), 0, this.z.Length - 1.001f);
                int a = (int)k; return Mathf.Lerp(xIni[a], xIni[a + 1], k - a);
            }
        }

        static Acesso MedirAcesso(KxSoloMapa solo, Vector3 o)
        {
            // a rua da favela começa em x -161,9 (piso -6,15) e tem 11 m de largura (z -59..-48)
            var a = new Acesso { zc = EntradaLocal.z, meia = 5.5f, xFim = -161.7f, yFim = -6.155f, z = new float[7], xIni = new float[7], yIni = new float[7] };
            for (int k = 0; k < 7; k++)
            {
                a.z[k] = a.zc - a.meia + k * (2 * a.meia / 6f);
                float wz = o.z + a.z[k];
                bool achou = false;
                // de leste para oeste: a primeira pista é a borda do anel viário
                for (float wx = 335f; wx > 300f && !achou; wx -= .25f)
                    foreach (var e in solo.Em(wx, wz))
                        if (e.s == Solo.Rua && e.y > o.y - 14f && e.y < o.y + 2f) { a.xIni[k] = wx - o.x; a.yIni[k] = e.y - o.y + .01f; achou = true; break; }
                if (!achou) { a.xIni[k] = 316f - o.x; a.yIni[k] = -2.8f - o.y; }
            }
            rel.AppendLine("anel viário (borda leste, mundo): " + string.Join("; ", Enumerable.Range(0, 7).Select(k => $"z {o.z + a.z[k]:0.0}: x {o.x + a.xIni[k]:0.00} y {o.y + a.yIni[k]:0.00}")));
            return a;
        }

        /// <summary>Rua em polilinha (coordenadas locais da favela): pontos a cada ~2 m, altura em cada ponto, meia largura.</summary>
        internal sealed class Polilinha
        {
            public Vector2[] p; public float[] y; public float meia;
            public float Comprimento { get { float s = 0; for (int k = 1; k < p.Length; k++) s += Vector2.Distance(p[k - 1], p[k]); return s; } }
            /// <summary>Distância no plano até a rua e a altura da rua no ponto mais perto.</summary>
            public void Perto(float x, float z, out float d, out float yr)
            {
                d = float.PositiveInfinity; yr = 0f; var q = new Vector2(x, z);
                for (int k = 1; k < p.Length; k++)
                {
                    var ab = p[k] - p[k - 1]; float t = Mathf.Clamp01(Vector2.Dot(q - p[k - 1], ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                    float dd = Vector2.Distance(q, p[k - 1] + ab * t);
                    if (dd < d) { d = dd; yr = Mathf.Lerp(y[k - 1], y[k], t); }
                }
            }
        }

        /// <summary>
        /// Rua de cima: continua a rua principal da favela onde ela termina no morro (borda sul, cota 33,5: print 04),
        /// contorna a UPP por fora e sobe pelo leste até a praça da rua alta (cota 70,9), entrando de frente pelo vão aberto no
        /// guarda-corpo dela (Tools/Favela/blender_exportar_regras.py: EXCLUIR_OBJETOS). Pontos de passagem escolhidos
        /// na planta de cotas (terreno.json), longe da área construída; a altura sobe por igual ao longo da rua (~16 %).
        /// </summary>
        static readonly Vector2[] PontosRuaDeCima =
        {
            new Vector2(-4f, -101f), new Vector2(6f, -114f), new Vector2(14f, -128f), new Vector2(30f, -146f), new Vector2(55f, -152f),
            new Vector2(84f, -146f), new Vector2(104f, -128f), new Vector2(112f, -104f), new Vector2(100f, -92f), new Vector2(84f, -88f),
            new Vector2(70.4f, -83.2f), new Vector2(63.9f, -78.5f), new Vector2(56.6f, -73.3f),
        };

        internal static Polilinha MedirRuaDeCima()
        {
            var js = File.ReadAllText(Pasta + "terreno.json");
            var tj = JsonUtility.FromJson<Terreno>(js);
            var ctrl = LerMatriz(js, "controle", tj.nx, tj.ny);
            float Piso(Vector2 q)
            {
                // piso de rua mais perto (até 4 m) do ponto
                int ic = Mathf.RoundToInt((q.x - tj.x0) / tj.passo), jc = Mathf.RoundToInt((q.y - tj.y0) / tj.passo);
                float melhor = float.NaN, dist = float.MaxValue;
                for (int j = jc - 2; j <= jc + 2; j++)
                    for (int i = ic - 2; i <= ic + 2; i++)
                        if (j >= 0 && i >= 0 && j < tj.ny && i < tj.nx && !float.IsNaN(ctrl[j, i]) && (i - ic) * (i - ic) + (j - jc) * (j - jc) < dist)
                        { dist = (i - ic) * (i - ic) + (j - jc) * (j - jc); melhor = ctrl[j, i]; }
                if (float.IsNaN(melhor)) throw new InvalidOperationException($"Sem piso de rua perto de {q} para ligar a rua de cima.");
                return melhor;
            }
            // cantos arredondados (Chaikin) e pontos a cada 2 m
            var pts = PontosRuaDeCima.ToList();
            for (int it = 0; it < 4; it++)
            {
                var n = new List<Vector2> { pts[0] };
                for (int k = 0; k < pts.Count - 1; k++) { n.Add(Vector2.Lerp(pts[k], pts[k + 1], .25f)); n.Add(Vector2.Lerp(pts[k], pts[k + 1], .75f)); }
                n.Add(pts[pts.Count - 1]); pts = n;
            }
            var res = new List<Vector2> { pts[0] }; float sobra = 0f;
            for (int k = 1; k < pts.Count; k++)
            {
                var a = pts[k - 1]; var b = pts[k]; float L = Vector2.Distance(a, b), s = 2f - sobra;
                for (; s <= L; s += 2f) res.Add(Vector2.Lerp(a, b, s / L));
                sobra = L - (s - 2f);
            }
            if (Vector2.Distance(res[res.Count - 1], pts[pts.Count - 1]) > .2f) res.Add(pts[pts.Count - 1]);
            var r = new Polilinha { p = res.ToArray(), y = new float[res.Count], meia = 3.5f };
            float y0 = Piso(r.p[0]) - .005f, y1 = Piso(r.p[r.p.Length - 1]) - .005f, tot = r.Comprimento, acc = 0f;
            for (int k = 0; k < r.p.Length; k++) { if (k > 0) acc += Vector2.Distance(r.p[k - 1], r.p[k]); r.y[k] = Mathf.Lerp(y0, y1, acc / tot); }
            rel.AppendLine($"rua de cima: {tot:0} m, de {y0:0.0} a {y1:0.0} (local), rampa média {100f * (y1 - y0) / tot:0.0} %");
            return r;
        }

        /// <summary>Malha de asfalto da rua de cima, com colisão.</summary>
        static void RuaDeCima(Transform raiz, Polilinha rc)
        {
            var o = raiz.position; int n = rc.p.Length;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); float acc = 0f;
            for (int k = 0; k < n; k++)
            {
                var tan = (rc.p[Mathf.Min(n - 1, k + 1)] - rc.p[Mathf.Max(0, k - 1)]).normalized;
                var lado = new Vector2(tan.y, -tan.x) * rc.meia;
                if (k > 0) acc += Vector2.Distance(rc.p[k - 1], rc.p[k]);
                foreach (float s in new[] { -1f, 1f })
                {
                    var q = rc.p[k] + lado * s;
                    v.Add(new Vector3(q.x, rc.y[k], q.y)); uv.Add(new Vector2(acc / 4f, (s * rc.meia) / 4f));
                }
            }
            for (int k = 0; k < n - 1; k++) { int a = 2 * k, b = a + 1, c = a + 2, d = a + 3; t.AddRange(new[] { a, b, c, b, d, c }); }
            var me = new Mesh { name = "KxFavela_RuaDeCima" };
            me.SetVertices(v); me.SetUVs(0, uv); me.SetTriangles(t, 0); me.RecalculateNormals();
            if (me.normals[0].y < 0f) { for (int k = 0; k < t.Count; k += 3) (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]); me.SetTriangles(t, 0); me.RecalculateNormals(); }
            me.RecalculateTangents(); me.RecalculateBounds();
            me = SalvarMalha(me, Pasta + "KxFavela_RuaDeCima.asset");
            var go = new GameObject("Rua de cima"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/TCom_Road_Asphalt2B_4x4_1K_albedo (1).mat");
            go.AddComponent<MeshCollider>().sharedMesh = me;
        }

        const int Borda = 25;          // células de 2 m além da grade do terreno.json (o morro desce até o chão do mapa)
        const float Calcada = 2.5f;    // faixa de concreto dos dois lados da rua de acesso

        /// <summary>
        /// Terreno: dentro da área construída (terreno.json: "area"/"chao", blender_terreno.py + terreno_favela.py) é o chão
        /// pavimentado da favela; fora dela é o morro, que encosta na borda (faixa de 2 m na altura do chão da borda), desce
        /// suave (Laplace) até o chão do mapa e nunca sobe mais que 0,6 m por metro a partir da borda (sem grama por cima
        /// das ruas baixas da beirada). A rua de acesso corta o morro num vale aberto (o morro sobe a 0,3 m por metro a
        /// partir da calçada). Onde o mapa tem pista e a oeste do anel viário, o morro fica aberto. Muros de arrimo: "muros".
        /// </summary>
        static GameObject TerrenoDoMorro(KxSoloMapa solo, Transform raiz, Acesso ac, Polilinha rc)
        {
            Physics.SyncTransforms();
            var js = File.ReadAllText(Pasta + "terreno.json");
            var tj = JsonUtility.FromJson<Terreno>(js);
            if (js.IndexOf("\"chao\"", StringComparison.Ordinal) < 0)
                throw new InvalidOperationException("terreno.json sem \"chao\": rode Tools/Favela/blender_terreno.py.");
            var area = LerMatriz(js, "area", tj.nx, tj.ny); var chao = LerMatriz(js, "chao", tj.nx, tj.ny);
            float P = tj.passo;
            var o = raiz.position;
            float x0 = tj.x0 - Borda * P, z0 = tj.y0 - Borda * P;
            int nx = tj.nx + 2 * Borda, ny = tj.ny + 2 * Borda;
            var h = new float[ny, nx]; var fixo = new bool[ny, nx]; var buraco = new bool[ny, nx]; var piso = new bool[ny, nx];
            var dentro = new bool[ny, nx]; var teto = new float[ny, nx]; var minimo = new float[ny, nx];
            float NaArea(int j, int i)
            {
                int jj = j - Borda, ii = i - Borda;
                return jj >= 0 && ii >= 0 && jj < tj.ny && ii < tj.nx && area[jj, ii] > .5f ? chao[jj, ii] : float.NaN;
            }
            int nArea = 0, nAcesso = 0, nCima = 0;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float lx = x0 + i * P, lz = z0 + j * P, wx = o.x + lx, wz = o.z + lz;
                    teto[j, i] = float.PositiveInfinity; minimo[j, i] = float.NegativeInfinity;
                    float yMapa = float.NaN; bool ruaMapa = false;
                    foreach (var e in solo.Em(wx, wz))
                    {
                        if (e.s == Solo.Agua) continue;
                        if (float.IsNaN(yMapa) || e.y > yMapa) yMapa = e.y;
                        if (e.s == Solo.Rua) ruaMapa = true;
                    }
                    float mapaY = (float.IsNaN(yMapa) ? o.y - 2f : yMapa) - o.y;
                    bool borda = i == 0 || j == 0 || i == nx - 1 || j == ny - 1;
                    float c = NaArea(j, i);
                    float dz = Mathf.Abs(lz - ac.zc);
                    bool corredor = lx >= ac.XIni(lz) - .5f && lx <= ac.xFim + 1f && dz <= ac.meia + Calcada;
                    rc.Perto(lx, lz, out float dc, out float yc);
                    if (!float.IsNaN(c) && !borda) { h[j, i] = c; fixo[j, i] = true; piso[j, i] = true; dentro[j, i] = true; nArea++; }
                    else if (borda) { h[j, i] = mapaY - .3f; fixo[j, i] = true; }
                    else if (dc <= rc.meia + Calcada)
                    {
                        h[j, i] = dc <= rc.meia + .5f ? yc - .25f : yc - .03f; fixo[j, i] = true; piso[j, i] = true; nCima++;
                    }
                    else if (corredor && !ruaMapa)
                    {
                        float yr = ac.Y(lx, lz);
                        h[j, i] = dz <= ac.meia + .5f ? yr - .25f : yr - .03f; fixo[j, i] = true; piso[j, i] = true; nAcesso++;
                    }
                    else if (ruaMapa || wx < 314f) { h[j, i] = mapaY - .3f; fixo[j, i] = true; buraco[j, i] = true; }
                    else h[j, i] = mapaY;
                    // vale da entrada: o morro sobe devagar a partir da calçada da rua de acesso
                    if (!fixo[j, i] && lx >= ac.XIniMin - 2f && lx <= ac.xFim + 40f)
                        teto[j, i] = ac.Y(Mathf.Min(lx, ac.xFim), lz) + .15f * Mathf.Max(0f, dz - ac.meia - Calcada);
                    // rua de cima: corte (o morro sobe no máximo 0,45 m por metro) e aterro (desce no máximo 0,6 m por metro)
                    if (!fixo[j, i] && dc < 40f)
                    {
                        float fora = dc - rc.meia - Calcada;
                        teto[j, i] = Mathf.Min(teto[j, i], yc + .45f * fora);
                        minimo[j, i] = Mathf.Max(minimo[j, i], yc - .6f * fora);
                    }
                }
            // faixa: calçada de 2 m na borda da área, na altura do chão de lá (sem vão por baixo das casas da beirada e sem beco
            // terminando em grama); o morro começa depois dela
            int[] dj = { 1, -1, 0, 0 }, di = { 0, 0, 1, -1 };
            var faixa = new List<(int, int, float)>();
            for (int j = 1; j < ny - 1; j++)
                for (int i = 1; i < nx - 1; i++)
                {
                    if (fixo[j, i]) continue;
                    float m = float.PositiveInfinity;
                    for (int k = 0; k < 4; k++) if (dentro[j + dj[k], i + di[k]]) m = Mathf.Min(m, h[j + dj[k], i + di[k]]);
                    if (!float.IsPositiveInfinity(m)) faixa.Add((j, i, m));
                }
            var ehFaixa = new bool[ny, nx];
            foreach (var (j, i, m) in faixa) { h[j, i] = m; fixo[j, i] = true; ehFaixa[j, i] = true; piso[j, i] = true; }   // calçada de 2 m na beirada
            // limite perto da borda: até 12 m da área, o morro não passa do chão dela + 0,6 m por metro
            const int R = 6;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (fixo[j, i]) continue;
                    for (int b = Mathf.Max(0, j - R); b <= Mathf.Min(ny - 1, j + R); b++)
                        for (int a = Mathf.Max(0, i - R); a <= Mathf.Min(nx - 1, i + R); a++)
                            if (dentro[b, a]) teto[j, i] = Mathf.Min(teto[j, i], h[b, a] + 1f + .6f * P * Mathf.Max(Mathf.Abs(b - j), Mathf.Abs(a - i)));
                }
            Relaxar(h, fixo, 3000);
            for (int rodada = 0; rodada < 8; rodada++)
            {
                bool mudou = false;
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                    {
                        if (fixo[j, i]) continue;
                        if (h[j, i] > teto[j, i]) { h[j, i] = teto[j, i]; fixo[j, i] = true; mudou = true; }
                        else if (h[j, i] < minimo[j, i]) { h[j, i] = Mathf.Min(minimo[j, i], teto[j, i]); fixo[j, i] = true; mudou = true; }
                    }
                if (!mudou) break;
                Relaxar(h, fixo, 600);
            }
            // distância (em células) até o que é fixo de verdade (área, acesso, buraco), para a ondulação do morro
            var dist = new int[ny, nx]; var fila = new Queue<(int, int)>();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { bool f = piso[j, i] || buraco[j, i]; dist[j, i] = f ? 0 : int.MaxValue; if (f) fila.Enqueue((j, i)); }
            while (fila.Count > 0)
            {
                var (j, i) = fila.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int jj = j + dj[k], ii = i + di[k];
                    if (jj < 0 || ii < 0 || jj >= ny || ii >= nx || dist[jj, ii] != int.MaxValue) continue;
                    dist[jj, ii] = dist[j, i] + 1; fila.Enqueue((jj, ii));
                }
            }
            var verts = new Vector3[nx * ny]; var uvs = new Vector2[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float lx = x0 + i * P, lz = z0 + j * P;
                    bool livre = !piso[j, i] && !buraco[j, i] && i > 0 && j > 0 && i < nx - 1 && j < ny - 1;
                    float ond = livre ? (Mathf.PerlinNoise(lx * .05f + 3f, lz * .05f + 7f) - .5f) * 1.2f * Mathf.Clamp01((dist[j, i] - 3) / 8f) : 0f;
                    verts[j * nx + i] = new Vector3(lx, h[j, i] + ond, lz);
                    uvs[j * nx + i] = new Vector2((o.x + lx) / 4f, (o.z + lz) / 4f);
                }
            var triGrama = new List<int>(); var triPiso = new List<int>();
            terrenoCelulas = new bool[ny, nx]; terX0 = x0 + o.x; terZ0 = z0 + o.z; terP = P;
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    if (buraco[j, i] || buraco[j, i + 1] || buraco[j + 1, i] || buraco[j + 1, i + 1]) continue;
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    bool pavimentado = piso[j, i] && piso[j, i + 1] && piso[j + 1, i] && piso[j + 1, i + 1];
                    (pavimentado ? triPiso : triGrama).AddRange(new[] { a, c, b, b, c, d });
                    terrenoCelulas[j, i] = true;
                }
            var me = new Mesh { name = "KxFavela_Terreno", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, subMeshCount = 2 };
            me.vertices = verts; me.uv = uvs;
            me.SetTriangles(triGrama, 0); me.SetTriangles(triPiso, 1);
            me.RecalculateNormals(); me.RecalculateTangents(); me.RecalculateBounds();
            me = SalvarMalha(me, Pasta + "KxFavela_Terreno.asset");
            var go = new GameObject("Terreno do morro"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            var mato = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/TCom_Ground_ForestMossy1_2x2_1K_albedo.mat");
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mato != null ? mato : mats0(), MaterialCC0("KxFavela_ChaoPavimentado", "concreto", new Color(.78f, .77f, .74f), 2f) };
            go.AddComponent<MeshCollider>().sharedMesh = me;
            rel.AppendLine($"terreno: {nx}x{ny} (2 m), {triGrama.Count / 3} triângulos de morro, {triPiso.Count / 3} de chão pavimentado; " +
                           $"pontos da área construída {nArea}, do acesso {nAcesso}, da rua de cima {nCima}, faixa encostada {faixa.Count}, buracos (pista e oeste) {buraco.Cast<bool>().Count(x => x)}");
            // muro de arrimo na borda: onde o morro de fora ficou bem abaixo da beirada da favela ou das ruas (entrada aberta,
            // aterro da rua de cima), a beirada é segurada por muro em vez de barranco
            var murosBorda = new List<float[]>();
            for (int j = 1; j < ny - 1; j++)
                for (int i = 1; i < nx - 1; i++)
                {
                    if (!fixo[j, i] || buraco[j, i]) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        int jb = j + dj[k], ib = i + di[k];
                        if (piso[jb, ib] || buraco[jb, ib] || dentro[jb, ib] || ehFaixa[jb, ib]) continue;
                        if (!(dentro[j, i] || ehFaixa[j, i])) continue;
                        if (h[j, i] - h[jb, ib] <= 1f) continue;
                        float cx = x0 + (i + .5f * di[k]) * P, cz = z0 + (j + .5f * dj[k]) * P;
                        float tx = dj[k] * P * .5f, tz = di[k] * P * .5f;   // ao longo do muro
                        float bas = h[jb, ib] - .4f, top = h[j, i];
                        murosBorda.Add(new[] { cx - tx, cz - tz, cx + tx, cz + tz, bas, top, bas, top, (float)di[k], (float)dj[k] });
                    }
                }
            Muros(js, raiz, murosBorda);
            return go;
        }

        static void Relaxar(float[,] h, bool[,] fixo, int iteracoes)
        {
            int ny = h.GetLength(0), nx = h.GetLength(1);
            for (int it = 0; it < iteracoes; it++)
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                        if (!fixo[j, i]) h[j, i] = .25f * (h[j - 1, i] + h[j + 1, i] + h[j, i - 1] + h[j, i + 1]);
        }

        /// <summary>Muros de arrimo e fundações (terreno.json: "muros", da terreno_favela.py): reboco, com colisão.</summary>
        static void Muros(string js, Transform raiz, List<float[]> borda)
        {
            var lista = LerMuros(js);
            int internos = lista.Count;
            // muros da borda: emenda os cantos (mesma base e topo onde os trechos se tocam), sem dente de serra
            var bases = new Dictionary<(int, int), float>(); var topos = new Dictionary<(int, int), List<float>>();
            (int, int) Canto(float x, float z) => (Mathf.RoundToInt(x * 10f), Mathf.RoundToInt(z * 10f));
            foreach (var m in borda)
                for (int k = 0; k < 2; k++)
                {
                    var c = Canto(m[2 * k], m[2 * k + 1]);
                    bases[c] = bases.TryGetValue(c, out var b) ? Mathf.Min(b, m[4 + 2 * k]) : m[4 + 2 * k];
                    if (!topos.TryGetValue(c, out var l)) topos[c] = l = new List<float>();
                    l.Add(m[5 + 2 * k]);
                }
            foreach (var m in borda)
                for (int k = 0; k < 2; k++) { var c = Canto(m[2 * k], m[2 * k + 1]); m[4 + 2 * k] = bases[c]; m[5 + 2 * k] = topos[c].Average(); }
            lista.AddRange(borda);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            foreach (var m in lista)
            {
                // Blender (x, y) no plano = local (x, z); alturas já em y local
                var a0 = new Vector3(m[0], m[4], m[1]); var a1 = new Vector3(m[0], m[5], m[1]);
                var b0 = new Vector3(m[2], m[6], m[3]); var b1 = new Vector3(m[2], m[7], m[3]);
                var n = new Vector3(m[8], 0f, m[9]);
                var tan = (b0 - a0); tan.y = 0f; tan.Normalize();
                int k = v.Count;
                v.AddRange(new[] { a0, a1, b0, b1 });
                foreach (var p in new[] { a0, a1, b0, b1 }) uv.Add(new Vector2(Vector3.Dot(p, tan) / 3f, p.y / 3f));
                // a face da frente é a que vê o lado baixo (normal n)
                bool ok = Vector3.Dot(Vector3.Cross(a1 - a0, b0 - a0), n) > 0f;
                t.AddRange(ok ? new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 } : new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var me = new Mesh { name = "KxFavela_Muros", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            me.SetVertices(v); me.SetUVs(0, uv); me.SetTriangles(t, 0);
            me.RecalculateNormals(); me.RecalculateTangents(); me.RecalculateBounds();
            me = SalvarMalha(me, Pasta + "KxFavela_Muros.asset");
            var go = new GameObject("Muros de arrimo"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialCC0("KxFavela_Arrimo", "reboco", new Color(.74f, .72f, .68f), 1.5f);
            go.AddComponent<MeshCollider>().sharedMesh = me;
            rel.AppendLine($"muros de arrimo: {internos} trechos na área construída + {borda.Count} na borda, {t.Count / 3} triângulos");
        }

        /// <summary>Material URP Lit com uma textura CC0 da pasta (tipo_diff.png e tipo_nor.png; créditos no CREDITOS.txt).</summary>
        static Material MaterialCC0(string nome, string tipo, Color tinta, float escala)
        {
            string caminho = Pasta + "Materiais/" + nome + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, caminho); }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Pasta + "Texturas/" + tipo + "_diff.png");
            var nor = AssetDatabase.LoadAssetAtPath<Texture2D>(Pasta + "Texturas/" + tipo + "_nor.png");
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tinta);
            mat.SetTextureScale("_BaseMap", new Vector2(escala, escala));
            if (nor != null) { mat.SetTexture("_BumpMap", nor); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", .8f); }
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", .12f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static bool[,] terrenoCelulas; static float terX0, terZ0, terP;
        static bool CobertoPeloMorro(Vector3 a, Vector3 b, Vector3 c)
        {
            // Conservar a malha original onde ela atravessa o limite do morro ou um recorte de rua.
            // Remover pelo centro do triângulo deixa fendas compridas fora da cobertura.
            int i0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x, c.x) - terX0) / terP);
            int i1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x, c.x) - terX0) / terP);
            int j0 = Mathf.FloorToInt((Mathf.Min(a.z, b.z, c.z) - terZ0) / terP);
            int j1 = Mathf.FloorToInt((Mathf.Max(a.z, b.z, c.z) - terZ0) / terP);
            if (i0 < 1 || j0 < 1 || i1 >= terrenoCelulas.GetLength(1) - 2 || j1 >= terrenoCelulas.GetLength(0) - 2) return false;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    if (!terrenoCelulas[j, i]) return false;
            return true;
        }

        /// <summary>
        /// Recorta o chão antigo do mapa (só os pedaços de chão natural) onde o morro novo está: senão o gramado e a grama
        /// 3D dele atravessam as ruas baixas da favela. As cópias recortadas ficam em Recortes/ e trocam malha e colisor.
        /// </summary>
        static void RecortarChao(UnityEngine.SceneManagement.Scene cena, Transform raiz, Bounds area)
        {
            Directory.CreateDirectory(Pasta + "Recortes");
            int n = 0, tirados = 0;
            foreach (var r in cena.GetRootGameObjects().Where(g => g.transform != raiz).SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!r.bounds.Intersects(area) || r.transform.root.name == "KxNatureza") continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                bool temChao = mats.Any(m => m != null && KxSoloMapa.Classificar(m) == Solo.Chao);
                if (!temChao) continue;
                var src = mf.sharedMesh; var v = src.vertices; var M = r.transform.localToWorldMatrix;
                var novo = Object.Instantiate(src); novo.name = src.name + "_semFavela";
                int antes = 0, depois = 0;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var t = src.GetTriangles(s); antes += t.Length / 3;
                    if (s >= mats.Length || mats[s] == null || KxSoloMapa.Classificar(mats[s]) != Solo.Chao) { depois += t.Length / 3; continue; }
                    var fica = new List<int>(t.Length);
                    for (int k = 0; k < t.Length; k += 3)
                    {
                        var a = M.MultiplyPoint3x4(v[t[k]]);
                        var b = M.MultiplyPoint3x4(v[t[k + 1]]);
                        var c2 = M.MultiplyPoint3x4(v[t[k + 2]]);
                        if (CobertoPeloMorro(a, b, c2)) continue;
                        fica.Add(t[k]); fica.Add(t[k + 1]); fica.Add(t[k + 2]);
                    }
                    novo.SetTriangles(fica, s); depois += fica.Count / 3;
                }
                if (depois == antes) { Object.DestroyImmediate(novo); continue; }
                string caminho = Pasta + "Recortes/" + Limpo(r.name + "_" + src.name) + ".asset";
                novo = SalvarMalha(novo, caminho);
                foreach (var mc in r.GetComponents<MeshCollider>()) if (mc.sharedMesh == src) mc.sharedMesh = novo;
                mf.sharedMesh = novo; n++; tirados += antes - depois;
            }
            rel.AppendLine($"chão antigo recortado sob o morro: {n} malhas, {tirados} triângulos tirados");
        }

        static Mesh SalvarMalha(Mesh malha, string caminho)
        {
            var existente = AssetDatabase.LoadAssetAtPath<Mesh>(caminho);
            if (existente == null)
            {
                AssetDatabase.CreateAsset(malha, caminho);
                return malha;
            }
            EditorUtility.CopySerialized(malha, existente);
            EditorUtility.SetDirty(existente);
            Object.DestroyImmediate(malha);
            return existente;
        }

        static Material mats0() => AssetDatabase.LoadAssetAtPath<Material>(Pasta + "Materiais/fv_terreno_mapa.mat");

        /// <summary>
        /// Rua de acesso em asfalto do anel viário leste até a rua da favela: começa na borda medida do anel (cada faixa
        /// da largura na sua altura) e termina 5 mm abaixo do começo da rua da favela, sem degrau.
        /// </summary>
        static void RuaDeAcesso(Transform raiz, Acesso ac)
        {
            const int N = 40; int L = ac.z.Length; var o = raiz.position;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int s = 0; s <= N; s++)
                for (int k = 0; k < L; k++)
                {
                    float f = s / (float)N;
                    var p = new Vector3(Mathf.Lerp(ac.xIni[k], ac.xFim, f), Mathf.Lerp(ac.yIni[k], ac.yFim, f), ac.z[k]);
                    v.Add(p); uv.Add(new Vector2((o.x + p.x) / 4f, (o.z + p.z) / 4f));
                }
            for (int s = 0; s < N; s++)
                for (int k = 0; k < L - 1; k++)
                {
                    int a = s * L + k, b = a + 1, c = a + L, d = c + 1;
                    t.AddRange(new[] { a, b, c, b, d, c });
                }
            var me = new Mesh { name = "KxFavela_Rampa" };
            me.SetVertices(v); me.SetUVs(0, uv); me.SetTriangles(t, 0);
            me.RecalculateNormals(); me.RecalculateTangents(); me.RecalculateBounds();
            if (me.normals[0].y < 0f) throw new InvalidOperationException("Rua de acesso com a face para baixo.");
            me = SalvarMalha(me, Pasta + "KxFavela_Rampa.asset");
            var go = new GameObject("Acesso ao anel viario"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/TCom_Road_Asphalt2B_4x4_1K_albedo (1).mat");
            go.AddComponent<MeshCollider>().sharedMesh = me;
            rel.AppendLine($"rua de acesso: {ac.xFim - ac.XIniMin:0.0} m, {2 * ac.meia:0.0} m de largura, de y {o.y + ac.yIni.Average():0.00} a {o.y + ac.yFim:0.00} (mundo)");
        }

        /// <summary>Árvores, arbustos e pedras do mapa (originais e do KxNatureza) que ficariam dentro do morro saem.</summary>
        static int TirarPlantas(UnityEngine.SceneManagement.Scene cena, GameObject terreno)
        {
            var b = terreno.GetComponent<MeshRenderer>().bounds;
            int n = 0;
            var troca = cena.GetRootGameObjects().Select(g => g.GetComponent<KxNaturezaTroca>()).FirstOrDefault(x => x != null);
            var mc = terreno.GetComponent<MeshCollider>();
            Physics.SyncTransforms();
            bool Dentro(Vector3 p)
            {
                if (p.x < b.min.x || p.x > b.max.x || p.z < b.min.z || p.z > b.max.z) return false;
                // o morro está acima do pé da planta?
                return mc.Raycast(new Ray(new Vector3(p.x, b.max.y + 5f, p.z), Vector3.down), out var h, b.size.y + 20f) && h.point.y > p.y + .3f;
            }
            var retiradas = new List<Vector3>();
            if (troca != null && troca.novos != null)
                foreach (Transform t in troca.novos.transform)
                    if (t.gameObject.activeSelf && Dentro(t.position))
                    {
                        KxSoloMapa.TentarPeDaPlanta(t, out var pe);
                        retiradas.Add(pe);
                        t.gameObject.SetActive(false);
                        n++;
                    }
            foreach (var lg in cena.GetRootGameObjects().Where(g => g.name != "KxFavela_Mineradora" && g.name != "KxNatureza").SelectMany(g => g.GetComponentsInChildren<LODGroup>()))
                if (lg.gameObject.activeSelf && Dentro(lg.transform.position))
                {
                    KxSoloMapa.TentarPeDaPlanta(lg.transform, out var pe);
                    retiradas.Add(pe);
                    lg.gameObject.SetActive(false);
                    n++;
                }

            rel.AppendLine($"colisores de plantas retirados: {DesligarColisoresPlantas(cena, retiradas)}");
            return n;
        }

        internal static int DesligarColisoresPlantas(UnityEngine.SceneManagement.Scene cena, IReadOnlyList<Vector3> retiradas)
        {
            // O mapa guarda os colisores dos troncos em objetos separados dos modelos.
            int desligados = 0;
            foreach (var col in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider>())
                .Where(c => c.enabled && c.name.StartsWith("ColisãoArvore", StringComparison.Ordinal)))
            {
                var caixa = col.bounds;
                if (!retiradas.Any(p => p.y > caixa.min.y - 3f && p.y < caixa.max.y + 1f &&
                    new Vector2(p.x - caixa.center.x, p.z - caixa.center.z).sqrMagnitude < 6.25f)) continue;
                col.gameObject.SetActive(false);
                desligados++;
            }
            return desligados;
        }

        static List<float[]> LerMuros(string js)
        {
            var res = new List<float[]>();
            int i = js.IndexOf("\"muros\"", StringComparison.Ordinal); if (i < 0) return res;
            i = js.IndexOf('[', i) + 1;
            while (i < js.Length)
            {
                while (char.IsWhiteSpace(js[i]) || js[i] == ',') i++;
                if (js[i] == ']') break;
                int f = js.IndexOf(']', i);
                res.Add(js.Substring(i + 1, f - i - 1).Split(',').Select(x => float.Parse(x.Trim(), inv)).ToArray());
                i = f + 1;
            }
            return res;
        }

        // ------------------------------------------------------------------ JSON de matrizes (o JsonUtility não lê listas de listas)
        static float[,] LerMatriz(string js, string chave, int nx, int ny)
        {
            var r = new float[ny, nx]; int i = js.IndexOf("\"" + chave + "\"", StringComparison.Ordinal); i = js.IndexOf('[', i) + 1;
            for (int j = 0; j < ny; j++)
            {
                i = js.IndexOf('[', i) + 1; int f = js.IndexOf(']', i);
                var p = js.Substring(i, f - i).Split(',');
                for (int k = 0; k < nx; k++) { var v = p[k].Trim(); r[j, k] = v == "null" ? float.NaN : float.Parse(v, inv); }
                i = f + 1;
            }
            return r;
        }
    }
}
