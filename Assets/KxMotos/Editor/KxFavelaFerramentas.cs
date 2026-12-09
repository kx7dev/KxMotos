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
    ///  3. na cena do mapa, "KxFavela_Mineradora": células com LODGroup e colisor, terreno do morro refeito aqui (borda presa
    ///     no chão do mapa, miolo preso na favela, resto suavizado; buraco onde o mapa tem rua/construção), rampa de acesso
    ///     ao anel viário leste, plantas do mapa retiradas da área e o ponto de teste (KxFavelaTeste: F8 leva à entrada).
    /// Posição: a rua de entrada (local -160..-137, piso na cota -6,1, z -53,5) fica 57 m a leste do anel viário leste (x≈316,
    /// y -2,8), ligada a ele por uma rua de acesso; a encosta oeste do morro desce até o anel nesse espaço.
    /// Lote: -executeMethod KxMotos.EditorTools.KxFavelaFerramentas.Batch. Relatório: Logs/Visual/favela.txt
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

            var terr = TerrenoDoMorro(cena, raiz.transform);
            RecortarChao(cena, raiz.transform, terr.GetComponent<MeshRenderer>().bounds);
            Rampa(raiz.transform);
            int tiradas = TirarPlantas(cena, terr);
            rel.AppendLine($"plantas do mapa retiradas da área: {tiradas}");

            var teste = raiz.AddComponent<KxFavelaTeste>();
            teste.entrada = raiz.transform.TransformPoint(EntradaLocal); teste.rumo = 90f;
            rel.AppendLine($"entrada (F8): {teste.entrada:F1}");

            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Não foi possível salvar a cena da Mineradora.");
        }

        /// <summary>
        /// Morro: grade de 2 m em volta da favela (110 m de margem). Chão da favela = o piso mais baixo virado para cima
        /// nas colisões dela (não o fundo dos muros de arrimo, que no GTA ficavam enterrados); esse chão se estende até 6 m
        /// para fora das casas (plataforma) e depois desce suave (Laplace) até a borda, presa no chão do mapa. Onde o mapa
        /// tem pista do anel viário, o morro fica aberto. Material: o mesmo chão de mata do mapa.
        /// </summary>
        static GameObject TerrenoDoMorro(UnityEngine.SceneManagement.Scene cena, Transform raiz)
        {
            Physics.SyncTransforms();
            var lim = new Bounds(); bool tem = false;
            foreach (var r in raiz.GetComponentsInChildren<MeshRenderer>()) { if (!tem) { lim = r.bounds; tem = true; } else lim.Encapsulate(r.bounds); }
            const float P = 2f, M = 110f;
            var o = raiz.position;
            float x0 = lim.min.x - M - o.x, z0 = lim.min.z - M - o.z;
            int nx = Mathf.CeilToInt((lim.size.x + 2 * M) / P) + 1, ny = Mathf.CeilToInt((lim.size.z + 2 * M) / P) + 1;
            var solo = new KxSoloMapa(cena, r => r.transform.IsChildOf(raiz));
            var h = new float[ny, nx]; var fixo = new bool[ny, nx]; var buraco = new bool[ny, nx]; var fav = new bool[ny, nx];
            var mapaY = new float[ny, nx]; var tetos = new float[ny, nx];
            var js = File.ReadAllText(Pasta + "terreno.json");
            var tj = JsonUtility.FromJson<Terreno>(js);
            var ctrl = LerMatriz(js, "controle", tj.nx, tj.ny); var teto = LerMatriz(js, "teto", tj.nx, tj.ny);
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float wx = o.x + x0 + i * P, wz = o.z + z0 + j * P;
                    // chão da favela (peças de chão: ruas, escadarias, bases) e teto (piso térreo das casas): blender_terreno.py
                    float piso = float.NaN, tetoAqui = float.NaN;
                    int ti = Mathf.RoundToInt((x0 + i * P - tj.x0) / tj.passo), tk = Mathf.RoundToInt((z0 + j * P - tj.y0) / tj.passo);
                    if (ti >= 0 && tk >= 0 && ti < tj.nx && tk < tj.ny) { piso = ctrl[tk, ti] + o.y; tetoAqui = teto[tk, ti]; }
                    tetos[j, i] = tetoAqui;
                    float yMapa = float.NaN; bool construido = false;
                    foreach (var e in solo.Em(wx, wz))
                    {
                        if (e.s == Solo.Agua) continue;
                        if (float.IsNaN(yMapa) || e.y > yMapa) yMapa = e.y;
                        if (e.s == Solo.Rua && float.IsNaN(piso)) construido = true;   // só a pista do mapa abre buraco no morro
                    }
                    mapaY[j, i] = (float.IsNaN(yMapa) ? o.y - 2f : yMapa) - o.y;
                    bool borda = i == 0 || j == 0 || i == nx - 1 || j == ny - 1;
                    // o morro termina no anel viário leste (não passa para o outro lado da pista)
                    if (wx < 314f && float.IsNaN(piso)) construido = true;
                    if (!float.IsNaN(piso) && !borda) { h[j, i] = piso - o.y - .3f; fixo[j, i] = true; fav[j, i] = true; }
                    else if (borda || construido) { h[j, i] = mapaY[j, i] - .3f; fixo[j, i] = true; buraco[j, i] = construido; }
                    else h[j, i] = mapaY[j, i];
                }
            // rua de acesso: o terreno acompanha a rua (um pouco abaixo dela) do anel viário até a entrada
            float xRua = 316f - o.x, yAcesso = -2.8f - o.y;
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float lx = x0 + i * P, lz = z0 + j * P;
                    if (lx < xRua - 1f || lx > -156f || lz < -63f || lz > -44f) continue;
                    float tt = Mathf.InverseLerp(xRua, -158f, lx);
                    float yr = Mathf.Lerp(yAcesso, -6.1f, tt);
                    bool pista = lz >= -59.5f && lz <= -47.5f;
                    h[j, i] = pista ? yr - .25f : Mathf.Max(h[j, i], yr - .1f); fixo[j, i] = true; buraco[j, i] = false; fav[j, i] = fav[j, i] || pista;
                }
            // plataforma: o chão das casas continua até 6 m para fora (como o terreno original em volta)
            var dist = new int[ny, nx]; var fila = new Queue<(int, int)>();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { dist[j, i] = fav[j, i] ? 0 : int.MaxValue; if (fav[j, i]) fila.Enqueue((j, i)); }
            int[] dj = { 1, -1, 0, 0 }, di = { 0, 0, 1, -1 };
            while (fila.Count > 0)
            {
                var (j, i) = fila.Dequeue();
                if (dist[j, i] >= 3) continue;
                for (int k = 0; k < 4; k++)
                {
                    int jj = j + dj[k], ii = i + di[k];
                    if (jj <= 0 || ii <= 0 || jj >= ny - 1 || ii >= nx - 1 || fixo[jj, ii] || dist[jj, ii] != int.MaxValue) continue;
                    dist[jj, ii] = dist[j, i] + 1; h[jj, ii] = h[j, i]; fila.Enqueue((jj, ii));
                }
            }
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) if (dist[j, i] != int.MaxValue && dist[j, i] > 0) fixo[j, i] = true;
            for (int it = 0; it < 4000; it++)
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                        if (!fixo[j, i]) h[j, i] = .25f * (h[j - 1, i] + h[j + 1, i] + h[j, i - 1] + h[j, i + 1]);
            // teto: o chão nunca passa do piso térreo das casas (fundações/muros cobrem o vão, como no original)
            for (int rodada = 0; rodada < 4; rodada++)
            {
                bool mudou = false;
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                        if (!float.IsNaN(tetos[j, i]) && h[j, i] > tetos[j, i] - .3f) { h[j, i] = tetos[j, i] - .3f; fixo[j, i] = true; mudou = true; }
                if (!mudou) break;
                for (int it = 0; it < 800; it++)
                    for (int j = 1; j < ny - 1; j++)
                        for (int i = 1; i < nx - 1; i++)
                            if (!fixo[j, i]) h[j, i] = .25f * (h[j - 1, i] + h[j + 1, i] + h[j, i - 1] + h[j, i + 1]);
            }
            // suaviza a plataforma (sem mexer embaixo das casas)
            for (int it = 0; it < 6; it++)
                for (int j = 1; j < ny - 1; j++)
                    for (int i = 1; i < nx - 1; i++)
                        if (!fav[j, i] && !buraco[j, i] && i > 1 && j > 1 && i < nx - 2 && j < ny - 2)
                        {
                            h[j, i] = .5f * h[j, i] + .125f * (h[j - 1, i] + h[j + 1, i] + h[j, i - 1] + h[j, i + 1]);
                            if (!float.IsNaN(tetos[j, i])) h[j, i] = Mathf.Min(h[j, i], tetos[j, i] - .3f);
                        }
            var verts = new Vector3[nx * ny]; var uvs = new Vector2[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    float lx = x0 + i * P, lz = z0 + j * P;
                    bool livre = !fav[j, i] && !buraco[j, i] && i > 0 && j > 0 && i < nx - 1 && j < ny - 1;
                    float ond = livre ? (Mathf.PerlinNoise(lx * .05f + 3f, lz * .05f + 7f) - .5f) * 1.2f * Mathf.Clamp01((dist[j, i] == int.MaxValue ? 10 : dist[j, i]) / 8f) : 0f;
                    verts[j * nx + i] = new Vector3(lx, h[j, i] + ond, lz);
                    uvs[j * nx + i] = new Vector2((o.x + lx) / 4f, (o.z + lz) / 4f);
                }
            var tri = new List<int>();
            terrenoCelulas = new bool[ny, nx]; terX0 = x0 + o.x; terZ0 = z0 + o.z; terP = P;
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    if (buraco[j, i] || buraco[j, i + 1] || buraco[j + 1, i] || buraco[j + 1, i + 1]) continue;
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tri.AddRange(new[] { a, c, b, b, c, d });
                    terrenoCelulas[j, i] = true;
                }
            var me = new Mesh { name = "KxFavela_Terreno", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            me.vertices = verts; me.uv = uvs; me.triangles = tri.ToArray(); me.RecalculateNormals(); me.RecalculateTangents(); me.RecalculateBounds();
            me = SalvarMalha(me, Pasta + "KxFavela_Terreno.asset");
            var go = new GameObject("Terreno do morro"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            var chao = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/TCom_Ground_ForestMossy1_2x2_1K_albedo.mat");
            go.AddComponent<MeshRenderer>().sharedMaterial = chao != null ? chao : mats0();
            go.AddComponent<MeshCollider>().sharedMesh = me;
            int nf = fav.Cast<bool>().Count(x => x);
            rel.AppendLine($"terreno: {nx}x{ny} (2 m), {tri.Count / 3} triângulos, {nf} pontos de piso da favela, buracos (pista e limite oeste) {buraco.Cast<bool>().Count(x => x)}");
            return go;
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

        /// <summary>Rampa de asfalto do anel viário leste (borda da pista) até a rua de entrada da favela.</summary>
        static void Rampa(Transform raiz)
        {
            // em coordenadas locais da favela: rua de entrada em x -160, z -58,5..-48,5, cota -6,1
            float xRua = 316f - raiz.position.x, yRua = -2.8f - raiz.position.y;
            float x1 = -157f, y1 = -6.1f, z0 = -59f, z1 = -48f;
            var v = new[] { new Vector3(xRua, yRua + .02f, z0 - 2f), new Vector3(xRua, yRua + .02f, z1 + 2f), new Vector3(x1, y1 + .02f, z0), new Vector3(x1, y1 + .02f, z1) };
            var me = new Mesh { name = "KxFavela_Rampa" };
            me.vertices = v; me.uv = v.Select(p => new Vector2(p.x / 4f, p.z / 4f)).ToArray(); me.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            me.RecalculateNormals(); me.RecalculateBounds();
            me = SalvarMalha(me, Pasta + "KxFavela_Rampa.asset");
            var go = new GameObject("Acesso ao anel viario"); go.transform.SetParent(raiz, false); go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = me;
            go.AddComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Maps/ProjetoGrau2/Material/TCom_Road_Asphalt2B_4x4_1K_albedo (1).mat");
            go.AddComponent<MeshCollider>().sharedMesh = me;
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
