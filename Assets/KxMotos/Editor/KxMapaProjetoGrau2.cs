using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Prepara o mapa "Projeto Grau 2" (Assets/KxMotos/Maps/ProjetoGrau2) para rodar no KxMotos (URP, PC e iPhone).
    ///
    /// O mapa veio de um build (AssetRipper). No build, o Unity junta as malhas estáticas em "Combined Mesh (root: scene)":
    /// cada objeto aponta para um pedaço de uma malha gigante já em coordenadas do mundo. Isso desenha, mas impede
    /// LOD, instancing, mover o mapa, assar luz e deixa o Unity "rejuntar" malhas já juntadas no build.
    /// Este passo separa cada pedaço de volta numa malha própria (no espaço local do objeto), reaproveitando a malha
    /// original do colisor quando ela é a mesma, e corrige materiais, colisores e o minimapa.
    ///
    /// Menu: KxMotos > Mapa Projeto Grau 2. Pode rodar de novo sem estragar nada (o que já foi feito é pulado).
    /// Relatório: Logs/KxMapaProjetoGrau2.txt
    /// </summary>
    public static class KxMapaProjetoGrau2
    {
        public const string Pasta = "Assets/KxMotos/Maps/ProjetoGrau2";
        public const string CenaPath = Pasta + "/Cena/KxMapa_ProjetoGrau2.unity";
        const string PastaMeshes = Pasta + "/MeshSeparada";
        const string PastaReflexos = Pasta + "/Reflexos";
        const string PastaMapas = "Assets/KxMotos/Resources/Mapas";
        const string MinimapaPng = PastaMapas + "/ProjetoGrau2_mapa.png";
        const string MinimapaJson = PastaMapas + "/ProjetoGrau2_mapa.json";
        const string Relatorio = "Logs/KxMapaProjetoGrau2.txt";

        static readonly StringBuilder log = new StringBuilder();
        static void Log(string s) { log.AppendLine(s); Debug.Log("[KxMapa] " + s); }

        // ------------------------------------------------------------------ menus
        [MenuItem("KxMotos/Mapa Projeto Grau 2/Preparar mapa (tudo)", priority = 1)]
        public static void PrepararTudo() => Rodar(true);

        [MenuItem("KxMotos/Mapa Projeto Grau 2/Preparar sem assar reflexos (rápido)", priority = 2)]
        public static void PrepararRapido() => Rodar(false);

        [MenuItem("KxMotos/Mapa Projeto Grau 2/Assar reflexos (Reflection Probes)", priority = 20)]
        public static void SoReflexos()
        {
            log.Clear();
            var cena = AbrirCena();
            AssarReflexos(cena);
            EditorSceneManager.SaveScene(cena);
            SalvarRelatorio();
        }

        [MenuItem("KxMotos/Mapa Projeto Grau 2/Gerar minimapa", priority = 21)]
        public static void SoMinimapa()
        {
            log.Clear();
            var cena = AbrirCena();
            GerarMinimapa(cena);
            SalvarRelatorio();
        }

        [MenuItem("KxMotos/Mapa Projeto Grau 2/Abrir cena do mapa", priority = 40)]
        public static void AbrirCenaMenu() => AbrirCena();

        /// <summary>Para linha de comando: -executeMethod KxMotos.EditorTools.KxMapaProjetoGrau2.Lote</summary>
        public static void Lote()
        {
            int code = 0;
            try { Rodar(true); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static void Rodar(bool reflexos)
        {
            log.Clear();
            Log("Preparar mapa Projeto Grau 2 — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            if (!File.Exists(CenaPath)) { Log("ERRO: cena não encontrada: " + CenaPath); SalvarRelatorio(); return; }
            var cena = AbrirCena();
            try
            {
                Separar(cena);
                Materiais(cena);
                Colisores(cena);
                Estaticos(cena);
                Luzes(cena);
                Ceu(cena);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                ApagarCombinadasSemUso();
                if (reflexos) { AssarReflexos(cena); EditorSceneManager.SaveScene(cena); }
                GerarMinimapa(cena);
                ColocarNoBuild();
                Resumo(cena);
                AssetDatabase.SaveAssets();
            }
            finally { SalvarRelatorio(); }
        }

        static Scene AbrirCena()
        {
            var atual = SceneManager.GetActiveScene();
            if (atual.path == CenaPath) return atual;
            if (!Application.isBatchMode) EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            return EditorSceneManager.OpenScene(CenaPath, OpenSceneMode.Single);
        }

        static IEnumerable<T> Todos<T>(Scene s) where T : Component
        {
            foreach (var r in s.GetRootGameObjects())
                foreach (var c in r.GetComponentsInChildren<T>(true))
                    yield return c;
        }

        // ------------------------------------------------------------------ 1. separar malhas combinadas
        class Dados
        {
            public Vector3[] v, n; public Vector4[] t; public Color32[] c;
            public readonly List<Vector4>[] uv = new List<Vector4>[8];
            public readonly int[] dim = new int[8];
        }

        static bool EhCombinada(Mesh m) => m != null && m.name.StartsWith("Combined Mesh", StringComparison.Ordinal);

        static Dados Ler(Mesh m, Dictionary<Mesh, Dados> cache)
        {
            if (cache.TryGetValue(m, out var d)) return d;
            if (!m.isReadable)
            {
                var so = new SerializedObject(m);
                var p = so.FindProperty("m_IsReadable");
                if (p != null) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
            d = new Dados { v = m.vertices, n = m.normals, t = m.tangents, c = m.colors32 };
            for (int ch = 0; ch < 8; ch++)
            {
                var a = (VertexAttribute)((int)VertexAttribute.TexCoord0 + ch);
                if (!m.HasVertexAttribute(a)) continue;
                d.dim[ch] = m.GetVertexAttributeDimension(a);
                d.uv[ch] = new List<Vector4>();
                m.GetUVs(ch, d.uv[ch]);
            }
            cache[m] = d;
            return d;
        }

        static Mesh Extrair(Mesh comb, Dados d, int first, int count, Transform tr)
        {
            Matrix4x4 w2l = tr.worldToLocalMatrix, l2wT = tr.localToWorldMatrix.transpose;
            bool espelhado = tr.localToWorldMatrix.determinant < 0f;
            var map = new Dictionary<int, int>();
            var subs = new List<int[]>();
            var topo = new List<MeshTopology>();
            var ordem = new List<int>();
            for (int s = first; s < first + count && s < comb.subMeshCount; s++)
            {
                var idx = comb.GetIndices(s);
                var tp = comb.GetTopology(s);
                for (int i = 0; i < idx.Length; i++)
                {
                    if (!map.TryGetValue(idx[i], out int ni)) { ni = ordem.Count; map[idx[i]] = ni; ordem.Add(idx[i]); }
                    idx[i] = ni;
                }
                // o Unity inverte os triângulos de objetos espelhados ao juntar; ao separar, desfaz
                if (espelhado && tp == MeshTopology.Triangles)
                    for (int i = 0; i + 2 < idx.Length; i += 3) { int x = idx[i + 1]; idx[i + 1] = idx[i + 2]; idx[i + 2] = x; }
                subs.Add(idx); topo.Add(tp);
            }
            int n = ordem.Count;
            var m = new Mesh();
            m.indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            var v = new Vector3[n];
            for (int i = 0; i < n; i++) v[i] = w2l.MultiplyPoint3x4(d.v[ordem[i]]);
            m.vertices = v;
            if (d.n != null && d.n.Length == d.v.Length)
            {
                var a = new Vector3[n];
                for (int i = 0; i < n; i++) a[i] = l2wT.MultiplyVector(d.n[ordem[i]]).normalized;
                m.normals = a;
            }
            if (d.t != null && d.t.Length == d.v.Length)
            {
                var a = new Vector4[n];
                for (int i = 0; i < n; i++)
                {
                    var t = d.t[ordem[i]];
                    Vector3 x = w2l.MultiplyVector(new Vector3(t.x, t.y, t.z)).normalized;
                    a[i] = new Vector4(x.x, x.y, x.z, t.w);
                }
                m.tangents = a;
            }
            if (d.c != null && d.c.Length == d.v.Length)
            {
                var a = new Color32[n];
                for (int i = 0; i < n; i++) a[i] = d.c[ordem[i]];
                m.colors32 = a;
            }
            for (int ch = 0; ch < 8; ch++)
            {
                if (d.uv[ch] == null || d.uv[ch].Count != d.v.Length) continue;
                if (d.dim[ch] <= 2)
                {
                    var a = new List<Vector2>(n);
                    for (int i = 0; i < n; i++) { var u = d.uv[ch][ordem[i]]; a.Add(new Vector2(u.x, u.y)); }
                    if (ch == 1) NormalizarUv2(a);
                    m.SetUVs(ch, a);
                }
                else if (d.dim[ch] == 3)
                {
                    var a = new List<Vector3>(n);
                    for (int i = 0; i < n; i++) { var u = d.uv[ch][ordem[i]]; a.Add(new Vector3(u.x, u.y, u.z)); }
                    m.SetUVs(ch, a);
                }
                else
                {
                    var a = new List<Vector4>(n);
                    for (int i = 0; i < n; i++) a.Add(d.uv[ch][ordem[i]]);
                    m.SetUVs(ch, a);
                }
            }
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetIndices(subs[s], topo[s], s, false);
            m.RecalculateBounds();
            m.name = tr.name;
            return m;
        }

        /// <summary>
        /// UV de luz (canal 2): o build já aplica a escala/posição do lightmap nela ao juntar as malhas.
        /// Para poder assar de novo, devolve a ilha ao quadrado 0..1.
        /// </summary>
        static void NormalizarUv2(List<Vector2> uv)
        {
            if (uv.Count == 0) return;
            Vector2 mn = uv[0], mx = uv[0];
            foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
            Vector2 sz = mx - mn;
            if (sz.x <= 1e-6f || sz.y <= 1e-6f) return;
            if (sz.x > 0.9f && sz.y > 0.9f && mn.x > -0.05f && mn.y > -0.05f) return;   // já está em 0..1
            float k = 1f / Mathf.Max(sz.x, sz.y);
            for (int i = 0; i < uv.Count; i++) uv[i] = (uv[i] - mn) * k;
        }

        static Hash128 Hash(Mesh m)
        {
            // posições arredondadas ao milímetro: o mesmo poste em lugares diferentes vira a mesma malha (instancing)
            var h = new Hash128();
            var v = m.vertices;
            var q = new int[v.Length * 3];
            for (int i = 0; i < v.Length; i++) { q[i * 3] = Mathf.RoundToInt(v[i].x * 1000f); q[i * 3 + 1] = Mathf.RoundToInt(v[i].y * 1000f); q[i * 3 + 2] = Mathf.RoundToInt(v[i].z * 1000f); }
            h.Append(q);
            var uv = new List<Vector2>(); m.GetUVs(0, uv);
            var qu = new int[uv.Count * 2];
            for (int i = 0; i < uv.Count; i++) { qu[i * 2] = Mathf.RoundToInt(uv[i].x * 4096f); qu[i * 2 + 1] = Mathf.RoundToInt(uv[i].y * 4096f); }
            h.Append(qu);
            h.Append(m.subMeshCount);
            for (int s = 0; s < m.subMeshCount; s++) h.Append(m.GetIndices(s));
            return h;
        }

        static bool Proximo(Bounds a, Bounds b)
        {
            float tol = Mathf.Max(0.02f, a.size.magnitude * 0.01f);
            return (a.center - b.center).magnitude < tol && (a.size - b.size).magnitude < tol;
        }

        static string NomeArquivo(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_');
            var r = sb.ToString().Trim('.', '_');
            return r.Length == 0 ? "malha" : (r.Length > 60 ? r.Substring(0, 60) : r);
        }

        static void Separar(Scene cena)
        {
            if (!AssetDatabase.IsValidFolder(PastaMeshes)) AssetDatabase.CreateFolder(Pasta, "MeshSeparada");
            var cache = new Dictionary<Mesh, Dados>();
            var porHash = new Dictionary<Hash128, Mesh>();
            int total = 0, reusadas = 0, novas = 0, repetidas = 0;
            var lista = Todos<MeshRenderer>(cena).ToList();
            for (int k = 0; k < lista.Count; k++)
            {
                var mr = lista[k];
                var so = new SerializedObject(mr);
                var pFirst = so.FindProperty("m_StaticBatchInfo.firstSubMesh");
                var pCount = so.FindProperty("m_StaticBatchInfo.subMeshCount");
                if (pFirst == null || pCount == null || pCount.intValue <= 0) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !EhCombinada(mf.sharedMesh)) continue;
                if (k % 25 == 0 && !Application.isBatchMode)
                    EditorUtility.DisplayProgressBar("Mapa Projeto Grau 2", "Separando malhas: " + mr.name, k / (float)lista.Count);

                var comb = mf.sharedMesh;
                var m = Extrair(comb, Ler(comb, cache), pFirst.intValue, pCount.intValue, mr.transform);
                Mesh final;
                var mc = mr.GetComponent<MeshCollider>();
                if (mc != null && mc.sharedMesh != null && !EhCombinada(mc.sharedMesh) && mc.sharedMesh.vertexCount == m.vertexCount
                    && mc.sharedMesh.subMeshCount == m.subMeshCount && Proximo(mc.sharedMesh.bounds, m.bounds))
                {
                    final = mc.sharedMesh;   // a malha original (a do colisor) é a mesma: usa ela, sem duplicar
                    UnityEngine.Object.DestroyImmediate(m);
                    reusadas++;
                }
                else
                {
                    var h = Hash(m);
                    if (porHash.TryGetValue(h, out final)) { UnityEngine.Object.DestroyImmediate(m); repetidas++; }
                    else
                    {
                        string path = AssetDatabase.GenerateUniqueAssetPath(PastaMeshes + "/" + NomeArquivo(mr.name) + ".asset");
                        AssetDatabase.CreateAsset(m, path);
                        porHash[h] = m; final = m; novas++;
                    }
                }
                mf.sharedMesh = final;
                pFirst.intValue = 0;
                pCount.intValue = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
                total++;
            }
            EditorUtility.ClearProgressBar();
            Log($"Malhas combinadas separadas: {total} objetos (reaproveitou a malha do colisor em {reusadas}, " +
                $"criou {novas} malhas novas, {repetidas} objetos repetidos dividem a mesma malha — instancing).");
        }

        static void ApagarCombinadasSemUso()
        {
            var usadas = new HashSet<string>(AssetDatabase.GetDependencies(CenaPath, true));
            int n = 0;
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Pasta + "/Mesh" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!Path.GetFileName(p).StartsWith("Combined Mesh", StringComparison.Ordinal) || usadas.Contains(p)) continue;
                if (AssetDatabase.DeleteAsset(p)) n++;
            }
            if (n > 0) Log($"Apagou {n} malhas combinadas do build que não são mais usadas.");
        }

        // ------------------------------------------------------------------ 2. materiais
        static void Materiais(Scene cena)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var mats = new HashSet<Material>();
            int vazios = 0;
            foreach (var r in Todos<Renderer>(cena))
                foreach (var m in r.sharedMaterials)
                    if (m != null) mats.Add(m); else vazios++;
            int erro = 0, inst = 0;
            foreach (var m in mats)
            {
                if (!AssetDatabase.GetAssetPath(m).StartsWith(Pasta, StringComparison.Ordinal)) continue;
                if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.isSupported)
                {
                    Log("  material sem shader válido, trocado por URP/Lit: " + m.name);
                    m.shader = lit; erro++;
                }
                if (!m.enableInstancing) { m.enableInstancing = true; inst++; }
                EditorUtility.SetDirty(m);
            }
            Log($"Materiais: {mats.Count} no mapa, {erro} sem shader corrigidos, GPU instancing ligado em {inst}. Espaços de material vazios: {vazios}.");
        }

        // ------------------------------------------------------------------ 3. colisores
        static void Colisores(Scene cena)
        {
            int convexos = 0, cinematicos = 0, combinados = 0;
            foreach (var rb in Todos<Rigidbody>(cena))
            {
                if (rb.isKinematic) continue;
                bool portao = rb.name.IndexOf("Cancela", StringComparison.OrdinalIgnoreCase) >= 0 || rb.name.IndexOf("Portao", StringComparison.OrdinalIgnoreCase) >= 0;
                foreach (var mc in rb.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mc.convex) continue;
                    if (portao) { rb.isKinematic = true; cinematicos++; break; }
                    mc.convex = true; convexos++;   // cone, caixa: peça solta que a moto pode derrubar
                }
            }
            foreach (var mc in Todos<MeshCollider>(cena))
                if (mc.sharedMesh != null && EhCombinada(mc.sharedMesh)) { combinados++; Log("  colisor usando malha combinada (verificar): " + Caminho(mc.transform)); }
            Log($"Colisores: {convexos} MeshCollider de peças soltas viraram convexos, {cinematicos} cancelas/portões ficaram fixos (cinemáticos), {combinados} colisores em malha combinada.");
        }

        static string Caminho(Transform t) => t.parent == null ? t.name : Caminho(t.parent) + "/" + t.name;

        // ------------------------------------------------------------------ 4. estático (batching, oclusão, GI)
        static void Estaticos(Scene cena)
        {
            const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                                            | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
            int n = 0;
            foreach (var r in Todos<MeshRenderer>(cena))
            {
                if (r.GetComponentInParent<Rigidbody>(true) != null) continue;   // peças que se mexem não podem ser estáticas
                var go = r.gameObject;
                var f = GameObjectUtility.GetStaticEditorFlags(go);
                if ((f & flags) == flags) continue;
                GameObjectUtility.SetStaticEditorFlags(go, f | flags);
                n++;
            }
            foreach (var rb in Todos<Rigidbody>(cena))
                foreach (var t in rb.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            Log($"Estático: {n} objetos marcados (batching, oclusão, GI, reflexos).");
        }

        // ------------------------------------------------------------------ 5. luzes e céu
        static void Luzes(Scene cena)
        {
            int dir = 0;
            foreach (var l in Todos<Light>(cena))
            {
                if (l.type != LightType.Directional) continue;
                // fica na cena só para assar luz/reflexo no editor; no jogo, o KxMapas desliga e usa o sol do KxMotos
                l.lightmapBakeType = LightmapBakeType.Mixed;
                l.shadows = LightShadows.Soft;
                l.gameObject.name = "Sol do mapa (desligado no jogo)";
                dir++;
            }
            Log($"Luzes: {Todos<Light>(cena).Count()} luzes ({dir} sol). Luzes de área são só para assar luz (não pesam no jogo).");
        }

        static Material CeuMaterial()
        {
            var tex = AssetDatabase.FindAssets("ceu_kloofendal t:Texture2D").Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Texture2D>).FirstOrDefault(t => t != null);
            var tpl = AssetDatabase.LoadAssetAtPath<Material>("Assets/KxMotos/Resources/Shaders/KxCeu.mat");
            string path = Pasta + "/Iluminacao/CeuDoMapa.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = tpl != null && tpl.shader != null && tex != null ? tpl.shader : Shader.Find("Skybox/Procedural");
            if (sh == null) return null;
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            if (tex != null && m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", tex);
                if (m.HasProperty("_Mapping")) m.SetFloat("_Mapping", 1f);
                if (m.HasProperty("_ImageType")) m.SetFloat("_ImageType", 0f);
                if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", 1f);
                if (m.HasProperty("_Rotation")) m.SetFloat("_Rotation", 40f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Ceu(Scene cena)
        {
            // a cena do mapa nunca é a "ativa" no jogo: isto só vale para editar a cena sozinha e para assar reflexos
            var sky = CeuMaterial();
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = false;
            var sol = Todos<Light>(cena).FirstOrDefault(l => l.type == LightType.Directional);
            if (sol != null) RenderSettings.sun = sol;
        }

        static void AssarReflexos(Scene cena)
        {
            if (!AssetDatabase.IsValidFolder(PastaReflexos)) AssetDatabase.CreateFolder(Pasta, "Reflexos");
            Ceu(cena);
            DynamicGI.UpdateEnvironment();
            var probes = Todos<ReflectionProbe>(cena).ToList();
            int ok = 0, falha = 0;
            for (int i = 0; i < probes.Count; i++)
            {
                var p = probes[i];
                if (p.mode == ReflectionProbeMode.Realtime) continue;
                if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Mapa Projeto Grau 2", "Assando reflexos " + (i + 1) + "/" + probes.Count, i / (float)probes.Count);
                string path = PastaReflexos + "/Reflexo_" + i.ToString("000") + ".exr";
                try
                {
                    if (p.resolution > 128) p.resolution = 128;
                    if (Lightmapping.BakeReflectionProbe(p, path))
                    {
                        AssetDatabase.ImportAsset(path);
                        var tex = AssetDatabase.LoadAssetAtPath<Texture>(path);
                        if (tex != null) { p.mode = ReflectionProbeMode.Custom; p.customBakedTexture = tex; ok++; }
                        else falha++;
                    }
                    else falha++;
                }
                catch (Exception e) { falha++; Debug.LogWarning("[KxMapa] reflexo " + p.name + ": " + e.Message); }
            }
            EditorUtility.ClearProgressBar();
            Log($"Reflexos: {ok} Reflection Probes assados (texturas em {PastaReflexos}), {falha} falharam.");
        }

        // ------------------------------------------------------------------ 6. minimapa (vista de cima)
        internal static void GerarMinimapa(Scene cena)
        {
            var rs = Todos<Renderer>(cena).Where(r => r.enabled && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer)).ToList();
            if (rs.Count == 0) { Log("Minimapa: nada para desenhar."); return; }
            // limites pela parte "jogável" (chão e ruas), sem o mar inteiro
            Bounds b = new Bounds();
            bool first = true;
            foreach (var r in rs)
            {
                if (r.bounds.size.x > 3000f || r.bounds.size.z > 3000f) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            float size = Mathf.Ceil(Mathf.Max(b.size.x, b.size.z) + 60f);
            var center = new Vector2(b.center.x, b.center.z);
            const int px = 2048;

            var go = new GameObject("CameraMinimapa") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size * 0.5f;
            cam.transform.position = new Vector3(center.x, b.max.y + 200f, center.y);
            cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = b.size.y + 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.33f, 0.38f);
            cam.aspect = 1f;
            var rt = new RenderTexture(px, px, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.allowHDR = false;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var materiais = new Dictionary<Material, Material>();
            var originais = new Dictionary<Renderer, Material[]>();
            var prev = RenderTexture.active;
            Texture2D tex = null;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            try
            {
                if (unlit == null) throw new InvalidOperationException("Shader URP Unlit indisponível para o minimapa.");
                foreach (var r in rs)
                {
                    var lista = r.sharedMaterials;
                    originais.Add(r, lista);
                    r.sharedMaterials = lista.Select(m => MaterialMinimapa(m, unlit, materiais)).ToArray();
                }

                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                else cam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(px, px, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, px, px), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(PastaMapas);
                File.WriteAllBytes(MinimapaPng, tex.EncodeToPNG());
                File.WriteAllText(MinimapaJson, "{\"centroX\":" + F(center.x) + ",\"centroZ\":" + F(center.y) + ",\"tamanho\":" + F(size) + "}");
                AssetDatabase.ImportAsset(MinimapaPng);
                AssetDatabase.ImportAsset(MinimapaJson);
                Log($"Minimapa: {px}x{px} cobrindo {size:0} m, centro ({center.x:0}, {center.y:0}) → {MinimapaPng}");
            }
            finally
            {
                foreach (var kv in originais) kv.Key.sharedMaterials = kv.Value;
                foreach (var mat in materiais.Values) UnityEngine.Object.DestroyImmediate(mat);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                RenderSettings.fog = fog;
                RenderTexture.active = prev;
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // A planta usa albedo e recorte alfa. Luz, emissão e brilho são da cena jogável.
        static Material MaterialMinimapa(Material original, Shader unlit, Dictionary<Material, Material> cache)
        {
            if (original == null || original.shader == null) return original;
            if (original.shader.name.StartsWith("KxMotos/Mapa/", StringComparison.Ordinal)) return original;
            if (cache.TryGetValue(original, out var mat)) return mat;

            mat = new Material(unlit) { hideFlags = HideFlags.HideAndDontSave };
            cache.Add(original, mat);
            if (original.mainTexture != null)
            {
                mat.mainTexture = original.mainTexture;
                mat.mainTextureScale = original.mainTextureScale;
                mat.mainTextureOffset = original.mainTextureOffset;
            }
            if (original.HasProperty("_BaseColor")) mat.color = original.GetColor("_BaseColor");
            else if (original.HasProperty("_Color")) mat.color = original.GetColor("_Color");
            if (original.HasProperty("_Cull")) mat.SetFloat("_Cull", original.GetFloat("_Cull"));
            if (original.HasProperty("_Cutoff") && original.IsKeywordEnabled("_ALPHATEST_ON"))
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", original.GetFloat("_Cutoff"));
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return mat;
        }

        /// <summary>Fotos de conferência (Logs/KxMapaFoto_*.png): materiais, escala e colisão visíveis de perto.</summary>
        [MenuItem("KxMotos/Mapa Projeto Grau 2/Tirar fotos de conferência", priority = 22)]
        public static void Fotos()
        {
            var cena = AbrirCena();
            Ceu(cena);
            // como no jogo: luz ambiente vinda do céu
            DynamicGI.UpdateEnvironment();
            if (Application.isBatchMode) { RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f); RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.42f); RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f); }
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(PastaMapas + "/ProjetoGrau2_ruas.json");
            var pts = new List<Vector3>(); var dirs = new List<Vector3>();
            if (ta != null)
            {
                var txt = ta.text; int a = txt.IndexOf("\"ruas\":[", StringComparison.Ordinal) + 8, b = txt.IndexOf(']', a);
                var nums = txt.Substring(a, b - a).Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                for (int i = 0; i + 4 < nums.Length; i += 5) { pts.Add(new Vector3(nums[i], nums[i + 1], nums[i + 2])); dirs.Add(new Vector3(nums[i + 3], 0, nums[i + 4])); }
            }
            var go = new GameObject("CameraFoto") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 1500f;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Physics.SyncTransforms();
            var vistas = new List<(string, Vector3, Quaternion)>();
            int[] idx = { 0, pts.Count / 5, pts.Count * 2 / 5, pts.Count * 3 / 5, pts.Count * 4 / 5 };
            foreach (int k in idx)
            {
                if (k >= pts.Count) continue;
                var p = pts[k];
                if (Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 14f)) p.y = hit.point.y;
                var d = dirs[k].sqrMagnitude > 0.01f ? dirs[k].normalized : Vector3.forward;
                vistas.Add(("rua" + k, p - d * 5f + Vector3.up * 2.2f, Quaternion.LookRotation(d * 10f - Vector3.up * 0.6f)));
            }
            if (pts.Count > 0) vistas.Add(("aerea", pts[0] + new Vector3(-120f, 90f, -120f), Quaternion.LookRotation(new Vector3(120f, -80f, 120f))));
            try
            {
                foreach (var (nome, pos, rot) in vistas)
                {
                    go.transform.SetPositionAndRotation(pos, rot);
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = prev;
                    Directory.CreateDirectory("Logs");
                    File.WriteAllBytes("Logs/KxMapaFoto_" + nome + ".png", tex.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(tex);
                }
                Debug.Log("[KxMapa] Fotos salvas em Logs/KxMapaFoto_*.png");
            }
            finally { cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go); }
        }

        public static void LoteFotos()
        {
            int code = 0;
            try { Fotos(); } catch (Exception e) { Debug.LogException(e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ 7. build
        static void ColocarNoBuild()
        {
            var lista = EditorBuildSettings.scenes.ToList();
            if (lista.Any(s => s.path == CenaPath)) return;
            if (lista.Count == 0) lista.Add(new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true));
            lista.Add(new EditorBuildSettingsScene(CenaPath, true));
            EditorBuildSettings.scenes = lista.ToArray();
            Log("Cena do mapa adicionada ao Build Settings (depois da cena principal).");
        }

        static void Resumo(Scene cena)
        {
            int r = Todos<MeshRenderer>(cena).Count(), lods = Todos<LODGroup>(cena).Count();
            long tris = 0; var malhas = new HashSet<Mesh>();
            foreach (var mf in Todos<MeshFilter>(cena))
                if (mf.sharedMesh != null && mf.GetComponent<MeshRenderer>() is MeshRenderer mr && mr.enabled)
                {
                    malhas.Add(mf.sharedMesh);
                    for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += mf.sharedMesh.GetIndexCount(s) / 3;
                }
            int comb = Todos<MeshFilter>(cena).Count(mf => mf.sharedMesh != null && EhCombinada(mf.sharedMesh));
            Log($"Resumo: {r} renderers, {malhas.Count} malhas diferentes, {lods} LOD Groups, ~{tris / 1000}k triângulos (todos os LODs somados), {comb} ainda em malha combinada.");
        }

        static void SalvarRelatorio()
        {
            try { Directory.CreateDirectory("Logs"); File.WriteAllText(Relatorio, log.ToString()); } catch (Exception) { }
        }
    }
}
