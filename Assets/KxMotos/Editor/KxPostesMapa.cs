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
    /// Luminárias dos postes do mapa Projeto Grau 2, para o ciclo de dia e noite (KxCicloDia):
    ///  1. mede, na malha de cada poste, onde fica a luminária original (a ponta do braço curvo, a mais de 5 m de
    ///     altura e de 1,6 a 5 m do eixo do poste; malhas com vários postes são separadas por grupos de células de 1 m);
    ///  2. nos postes que só seguram fios e ficam a até 10 m de uma rua, sem outra luminária a menos de 24 m, coloca
    ///     uma luminária simples (braço + cabeça, como as de rua no Brasil), virada para a rua. Objetos separados,
    ///     SEM colisor, em "KxLuminarias" na cena do mapa (apagados e refeitos a cada execução);
    ///  3. grava todas em Resources/Mapas/ProjetoGrau2_postes.txt ("x;y;z;dx;dz" por linha, mundo, metros).
    /// Lote: -executeMethod KxMotos.EditorTools.KxPostesMapa.Batch -quit
    /// </summary>
    public static class KxPostesMapa
    {
        public const string Arquivo = "Assets/KxMotos/Resources/Mapas/ProjetoGrau2_postes.txt";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const float DistanciaEntreLuminarias = 24f, DistanciaDaRua = 10f;

        public static void Batch()
        {
            int code = 0;
            try { Rodar(); } catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        struct Poste { public Vector3 basePoste; public float topo; }

        [MenuItem("KxMotos/Visual/Luminárias dos postes (medir e completar)", priority = 30)]
        public static void Rodar()
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            foreach (var r0 in cena.GetRootGameObjects()) if (r0.name == "KxLuminarias") Object.DestroyImmediate(r0);
            var lums = new List<(Vector3 p, Vector2 d)>();
            var soFios = new List<Poste>();
            int fora = 0;
            foreach (var root in cena.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string nome = r.name.ToLowerInvariant();
                    if (!(nome.StartsWith("meshposte") || nome.StartsWith("postep-") || nome.StartsWith("poste"))) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || r.bounds.size.y < 6f) continue;
                    var todos = mf.sharedMesh.vertices.Select(v => r.transform.TransformPoint(v)).ToArray();
                    foreach (var vs in Grupos(todos))
                    {
                        float yMin = vs.Min(v => v.y), yMax = vs.Max(v => v.y);
                        if (yMax - yMin < 6f || yMax - yMin > 16f) { fora++; continue; }
                        var pe = vs.Where(v => v.y < yMin + .4f).ToArray();
                        var basePoste = new Vector3(pe.Average(v => v.x), yMin, pe.Average(v => v.z));
                        var alto = vs.Where(v => v.y > yMin + 5f).ToArray();
                        if (alto.Length == 0) continue;
                        Vector3 ponta = alto.OrderByDescending(v => new Vector2(v.x - basePoste.x, v.z - basePoste.z).sqrMagnitude).First();
                        var braco = new Vector2(ponta.x - basePoste.x, ponta.z - basePoste.z);
                        var cabeca = alto.Where(v => new Vector2(v.x - ponta.x, v.z - ponta.z).sqrMagnitude < .36f && Mathf.Abs(v.y - ponta.y) < 1f).ToArray();
                        if (braco.magnitude < 1.6f || braco.magnitude > 5f || cabeca.Length < 12)
                        {
                            if (!soFios.Any(q => (q.basePoste - basePoste).sqrMagnitude < 1f)) soFios.Add(new Poste { basePoste = basePoste, topo = yMax });
                            continue;
                        }
                        Vector3 lum = new Vector3(cabeca.Average(v => v.x), cabeca.Min(v => v.y) - .05f, cabeca.Average(v => v.z));
                        if (lums.Any(l => (l.p - lum).sqrMagnitude < 1f)) continue;   // malhas repetidas (LOD)
                        lums.Add((lum, braco.normalized));
                    }
                }
            int originais = lums.Count;

            // pontos das faixas de rua (os mesmos do "nascer na rua")
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/KxMotos/Resources/Mapas/ProjetoGrau2_ruas.json");
            var txt = ta.text; int a = txt.IndexOf("\"ruas\":[", StringComparison.Ordinal) + 8, b = txt.IndexOf(']', a);
            var n = txt.Substring(a, b - a).Split(',').Select(x => float.Parse(x, inv)).ToArray();
            var ruas = new List<Vector2>();
            for (int i = 0; i + 4 < n.Length; i += 5) ruas.Add(new Vector2(n[i], n[i + 2]));

            var raiz = new GameObject("KxLuminarias").transform;
            var metal = Mat("kx_luminaria_braco", new Color(.42f, .42f, .4f), .35f, .6f);
            var corpo = Mat("kx_luminaria_corpo", new Color(.22f, .23f, .24f), .45f, .2f);
            var lente = Mat("kx_luminaria_lente", new Color(.85f, .82f, .75f), .8f, 0f);
            var cil = Primitiva(PrimitiveType.Cylinder); var cubo = Primitiva(PrimitiveType.Cube);
            int novas = 0;
            foreach (var p in soFios.OrderBy(q => q.basePoste.x).ThenBy(q => q.basePoste.z))
            {
                var b2 = new Vector2(p.basePoste.x, p.basePoste.z);
                float melhor = float.MaxValue; Vector2 rua = b2;
                foreach (var q in ruas) { float d = (q - b2).sqrMagnitude; if (d < melhor) { melhor = d; rua = q; } }
                if (melhor > DistanciaDaRua * DistanciaDaRua || melhor < .25f) continue;
                Vector2 dir = (rua - b2).normalized;
                float altura = Mathf.Min(p.topo - p.basePoste.y - 1.6f, 8.6f);
                if (altura < 6f) continue;
                Vector3 inicio = p.basePoste + Vector3.up * altura;
                Vector3 d3 = new Vector3(dir.x, 0f, dir.y);
                Vector3 cabecaPos = inicio + d3 * 1.9f + Vector3.up * .32f;
                Vector3 lum = cabecaPos - Vector3.up * .1f;
                if (lums.Any(l => (new Vector2(l.p.x, l.p.z) - new Vector2(lum.x, lum.z)).sqrMagnitude < DistanciaEntreLuminarias * DistanciaEntreLuminarias)) continue;
                // braço inclinado (sobe ~10°) e cabeça na ponta
                var g = new GameObject("Luminaria");
                g.transform.SetParent(raiz, false);
                g.transform.position = inicio;
                Vector3 meio = inicio + d3 * .95f + Vector3.up * .16f;
                Peca(g.transform, "braco", cil, metal, meio, Quaternion.FromToRotation(Vector3.up, (cabecaPos - inicio).normalized), new Vector3(.07f, 1f, .07f));
                Peca(g.transform, "cabeca", cubo, corpo, cabecaPos, Quaternion.LookRotation(d3), new Vector3(.3f, .12f, .62f));
                Peca(g.transform, "lente", cubo, lente, cabecaPos - Vector3.up * .065f, Quaternion.LookRotation(d3), new Vector3(.24f, .02f, .5f));
                var lg = g.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(.006f, g.GetComponentsInChildren<Renderer>()) });
                lg.RecalculateBounds();
                lums.Add((lum, dir));
                novas++;
            }

            var sb = new StringBuilder("# luminárias dos postes do mapa Projeto Grau 2 (KxPostesMapa): x;y;z;dx;dz\n");
            foreach (var (p, d) in lums) sb.AppendLine(string.Join(";", F(p.x), F(p.y), F(p.z), F(d.x), F(d.y)));
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo));
            File.WriteAllText(Arquivo, sb.ToString());
            AssetDatabase.ImportAsset(Arquivo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            AssetDatabase.SaveAssets();
            string resumo = $"KxPostesMapa: {originais} luminárias originais + {novas} novas em postes de fio ({soFios.Count} postes só de fios; {fora} peças fora de 6–16 m)";
            File.WriteAllText("Logs/Visual/postes.txt", resumo + "\n");
            Debug.Log("[KxVisual] " + resumo);
        }

        static Material Mat(string nome, Color cor, float lisura, float metal)
        {
            string pasta = KxVisualRealista.Biblioteca + "/Detalhes";
            if (!AssetDatabase.IsValidFolder(pasta)) AssetDatabase.CreateFolder(KxVisualRealista.Biblioteca, "Detalhes");
            string p = $"{pasta}/{nome}.mat";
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

        static void Peca(Transform pai, string nome, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 escala)
        {
            var g = new GameObject(nome);
            g.transform.SetParent(pai, true);
            g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = escala;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.renderingLayerMask = 1u | KxDecalquesRua.CamadaMapa;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        }

        // vértices agrupados por células de 1 m (x, z) ligadas entre si (8 vizinhos)
        static List<Vector3[]> Grupos(Vector3[] vs)
        {
            var celulas = new Dictionary<Vector2Int, List<Vector3>>();
            foreach (var v in vs)
            {
                var c = new Vector2Int(Mathf.FloorToInt(v.x), Mathf.FloorToInt(v.z));
                if (!celulas.TryGetValue(c, out var l)) celulas[c] = l = new List<Vector3>();
                l.Add(v);
            }
            var grupos = new List<Vector3[]>();
            var visto = new HashSet<Vector2Int>();
            foreach (var c0 in celulas.Keys)
            {
                if (!visto.Add(c0)) continue;
                var fila = new Queue<Vector2Int>(); fila.Enqueue(c0);
                var g = new List<Vector3>();
                while (fila.Count > 0)
                {
                    var c = fila.Dequeue(); g.AddRange(celulas[c]);
                    for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                    {
                        var vz = new Vector2Int(c.x + dx, c.y + dz);
                        if (celulas.ContainsKey(vz) && visto.Add(vz)) fila.Enqueue(vz);
                    }
                }
                grupos.Add(g.ToArray());
            }
            return grupos;
        }

        static string F(float v) => v.ToString("0.###", inv);
    }
}
