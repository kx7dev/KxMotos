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
    /// Detalhes de bairro brasileiro sobre as casas do mapa Projeto Grau 2: caixas d'água de polietileno azul
    /// (500/1000 L) nas lajes planas e condensadoras de ar-condicionado nas paredes laterais.
    /// Objetos SEPARADOS, sem colisor (não mexem na física nem nos colisores do mapa), com GPU instancing,
    /// distância de corte (LOD com culled a ~6 % da tela) e semente fixa. Tudo fica em "KxDetalhesBairro" na cena
    /// do mapa (apagado e refeito a cada execução). Lote: -executeMethod KxMotos.EditorTools.KxDetalhesBairro.Batch -quit
    /// </summary>
    public static class KxDetalhesBairro
    {
        const int Semente = 1208;
        const string Pasta = KxVisualRealista.Biblioteca + "/Detalhes";

        static Material Mat(string nome, Color cor, float lisura, float metal = 0f)
        {
            if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder(KxVisualRealista.Biblioteca, "Detalhes");
            string p = $"{Pasta}/{nome}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", cor); m.SetFloat("_Smoothness", lisura); m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh Primitiva(PrimitiveType t)
        {
            var g = GameObject.CreatePrimitive(t);
            var mesh = g.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(g);
            return mesh;
        }

        static GameObject Peca(Transform pai, string nome, Mesh mesh, Material mat, Vector3 posLocal, Vector3 escala, Quaternion rot)
        {
            var g = new GameObject(nome);
            g.transform.SetParent(pai, false);
            g.transform.localPosition = posLocal; g.transform.localRotation = rot; g.transform.localScale = escala;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.renderingLayerMask = 1u | KxDecalquesRua.CamadaMapa;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return g;
        }

        static void Lod(GameObject raiz, float corte)
        {
            var lg = raiz.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(corte, raiz.GetComponentsInChildren<Renderer>()) });
            lg.RecalculateBounds();
        }

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); } catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        [MenuItem("KxMotos/Visual/Caixas d'água e ar-condicionado nas casas", priority = 13)]
        public static void Rodar()
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            foreach (var r in cena.GetRootGameObjects()) if (r.name == "KxDetalhesBairro") Object.DestroyImmediate(r);
            Physics.SyncTransforms();
            var azul = Mat("kx_caixa_agua_azul", new Color(0.09f, 0.27f, 0.55f), 0.42f);
            var tampa = Mat("kx_caixa_agua_tampa", new Color(0.08f, 0.24f, 0.5f), 0.5f);
            var branco = Mat("kx_ar_condicionado", new Color(0.78f, 0.78f, 0.76f), 0.35f);
            var grade = Mat("kx_ar_condicionado_grade", new Color(0.18f, 0.18f, 0.19f), 0.3f, 0.6f);
            var cil = Primitiva(PrimitiveType.Cylinder); var esf = Primitiva(PrimitiveType.Sphere); var cubo = Primitiva(PrimitiveType.Cube);
            var raiz = new GameObject("KxDetalhesBairro").transform;
            var rnd = new System.Random(Semente);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int caixas = 0, aparelhos = 0;
            var usados = new List<Vector3>();
            int mascara = ~(1 << 2);

            // casas: renderers dos materiais de fachada (atlas), altura de 2,5 a 14 m
            var casas = new List<Renderer>();
            foreach (var root in cena.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    string n = KxInventarioVisual.Normalizar(r.name);
                    if (n.Contains("low") || n.StartsWith("lod")) continue;   // só o nível de detalhe principal
                    var b = r.bounds;
                    if (b.size.y < 2.5f || b.size.y > 14f || b.size.x > 60f || b.size.z > 60f || b.size.x < 4f || b.size.z < 4f) continue;
                    if (!r.sharedMaterials.Any(m => m != null && KxInventarioVisual.Classificar(m, new[] { r.name }, false) == "fachada_atlas")) continue;
                    casas.Add(r);
                }
            casas = casas.OrderBy(c => c.bounds.center.x).ThenBy(c => c.bounds.center.z).ToList();

            foreach (var casa in casas)
            {
                var b = casa.bounds;
                // caixa d'água: em ~45 % das casas, num ponto da laje plana
                if (rnd.NextDouble() < 0.45)
                    for (int t = 0; t < 4; t++)
                    {
                        var q = new Vector3(R(b.min.x + 1.2f, b.max.x - 1.2f), b.max.y + 5f, R(b.min.z + 1.2f, b.max.z - 1.2f));
                        if (!Physics.Raycast(q, Vector3.down, out var h, 12f, mascara, QueryTriggerInteraction.Ignore)) continue;
                        if (h.normal.y < 0.97f || h.point.y < b.max.y - 1.5f) continue;            // laje plana no alto da casa
                        if (usados.Any(u => (u - h.point).sqrMagnitude < 9f)) continue;
                        bool mil = rnd.NextDouble() < 0.6;                                          // 1000 L (Ø1,40 × 0,95 m) ou 500 L
                        float d = mil ? 1.4f : 1.15f, alt = mil ? 0.95f : 0.75f;
                        var g = new GameObject("CaixaDagua" + (mil ? "1000L" : "500L"));
                        g.transform.SetParent(raiz, false);
                        g.transform.SetPositionAndRotation(h.point, Quaternion.Euler(0f, R(0f, 360f), 0f));
                        Peca(g.transform, "corpo", cil, azul, new Vector3(0f, alt * 0.5f, 0f), new Vector3(d, alt * 0.5f, d), Quaternion.identity);
                        Peca(g.transform, "tampa", esf, tampa, new Vector3(0f, alt, 0f), new Vector3(d * 0.98f, 0.22f, d * 0.98f), Quaternion.identity);
                        Lod(g, 0.012f);
                        usados.Add(h.point); caixas++;
                        break;
                    }
                // condensadora de ar-condicionado na parede (em ~25 % das casas)
                if (rnd.NextDouble() < 0.25)
                {
                    var lados = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
                    var s = lados[rnd.Next(4)];
                    var o = b.center + s * (Vector3.Scale(b.extents, new Vector3(Mathf.Abs(s.x), 0, Mathf.Abs(s.z))).magnitude + 3f);
                    o.y = b.min.y + R(2.2f, Mathf.Min(b.size.y - 0.8f, 5.5f));
                    if (Physics.Raycast(o, -s, out var hp, 6f, mascara, QueryTriggerInteraction.Ignore) && Mathf.Abs(hp.normal.y) < 0.1f)
                    {
                        var n = new Vector3(hp.normal.x, 0f, hp.normal.z).normalized;
                        var g = new GameObject("ArCondicionado");
                        g.transform.SetParent(raiz, false);
                        g.transform.SetPositionAndRotation(hp.point + n * 0.17f, Quaternion.LookRotation(n, Vector3.up));
                        Peca(g.transform, "gabinete", cubo, branco, Vector3.zero, new Vector3(0.8f, 0.55f, 0.3f), Quaternion.identity);
                        Peca(g.transform, "ventilador", cil, grade, new Vector3(-0.12f, 0f, 0.151f), new Vector3(0.42f, 0.005f, 0.42f), Quaternion.Euler(90f, 0f, 0f));
                        Peca(g.transform, "suporte", cubo, grade, new Vector3(0f, -0.3f, -0.05f), new Vector3(0.85f, 0.04f, 0.4f), Quaternion.identity);
                        Lod(g, 0.01f);
                        aparelhos++;
                    }
                }
            }
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            AssetDatabase.SaveAssets();
            string rel = $"KxDetalhesBairro — semente {Semente}: {casas.Count} casas analisadas, {caixas} caixas d'água, {aparelhos} ar-condicionados (sem colisor)";
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/detalhes_bairro.txt", rel + "\n");
            Debug.Log("[KxVisual] " + rel);
        }
    }
}
