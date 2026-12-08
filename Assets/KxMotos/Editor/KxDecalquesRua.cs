using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Espalha decalques de rua no mapa Projeto Grau 2 (URP Decal Projector), sempre do mesmo jeito (semente fixa):
    /// rachaduras, remendos, manchas de óleo, marcas de freada e tampas de bueiro no asfalto (pelos pontos de rua das
    /// faixas de tráfego), e limo/sujeira na base dos muros e paredes ao lado da rua.
    ///
    /// Tudo fica num objeto só, "KxDecalques", na cena do mapa (apagado e refeito a cada execução).
    /// Os decalques usam o Rendering Layer 4 ("KxMapa"): só os renderers do mapa recebem (a moto, o piloto e
    /// os outros jogadores passam por cima sem "pegar" a rachadura). No celular o Mobile_Renderer não tem o recurso
    /// de decalque: nada é desenhado e nada pesa na GPU.
    /// Os colisores do mapa não são tocados.
    /// Lote: -executeMethod KxMotos.EditorTools.KxDecalquesRua.Batch -quit
    /// </summary>
    public static class KxDecalquesRua
    {
        public const int Semente = 20261208;
        public const uint CamadaMapa = 1u << 4;
        const string Pasta = KxVisualRealista.Biblioteca + "/Decalques";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        sealed class Tipo
        {
            public string nome; public float chance; public Vector2 tamMin, tamMax; public float profundidade, distancia, normal;
            public Material mat;
        }

        static Material Material(string nome, float forcaNormal)
        {
            string caminho = $"{Pasta}/{nome}.mat";
            var sh = Shader.Find("Shader Graphs/Decal");
            if (sh == null) throw new Exception("Shader de decalque do URP não encontrado.");
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, caminho); }
            m.shader = sh;
            m.SetTexture("Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pasta}/{nome}_cor.png"));
            m.SetTexture("Normal_Map", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Pasta}/{nome}_normal.png"));
            m.SetFloat("Normal_Blend", forcaNormal);
            m.enableInstancing = true;   // todos os decalques do mesmo tipo saem numa chamada só
            EditorUtility.SetDirty(m);
            return m;
        }

        [MenuItem("KxMotos/Visual/Espalhar decalques no mapa", priority = 12)]
        public static void Menu() => Rodar(true);

        public static void Batch()
        {
            int code = 0;
            try { Rodar(true); } catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Rodar(bool salvar)
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            foreach (var r in cena.GetRootGameObjects()) if (r.name == "KxDecalques") Object.DestroyImmediate(r);
            Physics.SyncTransforms();

            // os renderers do mapa passam a aceitar a camada dos decalques (além da padrão)
            int marcados = 0;
            foreach (var root in cena.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if ((r.renderingLayerMask & CamadaMapa) == 0) { r.renderingLayerMask |= CamadaMapa; marcados++; }

            var chao = new[]
            {
                new Tipo { nome = "kx_decal_rachadura", chance = 0.09f, tamMin = new Vector2(1.2f, 1.2f), tamMax = new Vector2(3.2f, 3.2f), profundidade = 0.6f, distancia = 70f, normal = 0.8f },
                new Tipo { nome = "kx_decal_remendo", chance = 0.045f, tamMin = new Vector2(1.0f, 0.8f), tamMax = new Vector2(3.5f, 2.2f), profundidade = 0.6f, distancia = 110f, normal = 0.5f },
                new Tipo { nome = "kx_decal_oleo", chance = 0.07f, tamMin = new Vector2(0.6f, 0.6f), tamMax = new Vector2(1.6f, 1.6f), profundidade = 0.5f, distancia = 60f, normal = 0.2f },
                new Tipo { nome = "kx_decal_pneu", chance = 0.03f, tamMin = new Vector2(3f, 0.6f), tamMax = new Vector2(9f, 0.7f), profundidade = 0.5f, distancia = 80f, normal = 0.1f },
                new Tipo { nome = "kx_decal_bueiro", chance = 0.05f, tamMin = new Vector2(0.75f, 0.75f), tamMax = new Vector2(0.75f, 0.75f), profundidade = 0.4f, distancia = 60f, normal = 1f },
            };
            foreach (var t in chao) t.mat = Material(t.nome, t.normal);
            var limo = new Tipo { nome = "kx_decal_limo", chance = 0.12f, tamMin = new Vector2(2f, 0.9f), tamMax = new Vector2(5f, 1.8f), profundidade = 0.8f, distancia = 90f, normal = 0.4f };
            limo.mat = Material(limo.nome, limo.normal);

            // pontos de rua (os mesmos do "nascer na rua")
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/KxMotos/Resources/Mapas/ProjetoGrau2_ruas.json");
            var txt = ta.text; int a = txt.IndexOf("\"ruas\":[", StringComparison.Ordinal) + 8, b = txt.IndexOf(']', a);
            var n = txt.Substring(a, b - a).Split(',').Select(x => float.Parse(x, inv)).ToArray();
            var raiz = new GameObject("KxDecalques");
            var rnd = new System.Random(Semente);
            float R(float x0, float x1) => x0 + (float)rnd.NextDouble() * (x1 - x0);
            var cont = new Dictionary<string, int>();
            var usados = new List<Vector3>();
            var bueiros = new List<Vector3>();
            int mascara = ~(1 << 2);

            bool Perto(Vector3 p, float d) { foreach (var u in usados) if ((u - p).sqrMagnitude < d * d) return true; return false; }

            for (int i = 0; i + 4 < n.Length; i += 5)
            {
                var p = new Vector3(n[i], n[i + 1], n[i + 2]);
                var dir = new Vector3(n[i + 3], 0f, n[i + 4]);
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                var lado = Vector3.Cross(Vector3.up, dir);

                // ---- chão (asfalto)
                foreach (var t in chao)
                {
                    if (rnd.NextDouble() > t.chance) continue;
                    // bueiro fica perto da sarjeta; o resto em qualquer lugar da faixa
                    float desloc = t.nome == "kx_decal_bueiro" ? R(2.2f, 3.2f) * (rnd.NextDouble() < 0.5 ? -1 : 1) : R(-2.6f, 2.6f);
                    var q = p + lado * desloc + dir * R(-4f, 4f);
                    if (!Physics.Raycast(q + Vector3.up * 3f, Vector3.down, out var h, 8f, mascara, QueryTriggerInteraction.Ignore)) continue;
                    if (h.normal.y < 0.9f) continue;
                    if (Perto(h.point, 1.2f)) continue;
                    if (t.nome == "kx_decal_bueiro" && bueiros.Exists(u => (u - h.point).sqrMagnitude < 30f * 30f)) continue;
                    if (t.nome == "kx_decal_bueiro") bueiros.Add(h.point);
                    float yaw = t.nome == "kx_decal_pneu" ? Vector3.SignedAngle(Vector3.forward, dir, Vector3.up) + 90f + R(-8f, 8f) : R(0f, 360f);
                    var tam = Vector2.Lerp(t.tamMin, t.tamMax, (float)rnd.NextDouble());
                    Criar(raiz.transform, t, h.point + Vector3.up * 0.2f, Quaternion.LookRotation(Vector3.down, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward), new Vector3(tam.x, tam.y, t.profundidade));
                    usados.Add(h.point);
                    cont[t.nome] = (cont.TryGetValue(t.nome, out int c) ? c : 0) + 1;
                }

                // ---- limo na base de muro/parede ao lado da rua
                if (rnd.NextDouble() < limo.chance)
                {
                    var s = rnd.NextDouble() < 0.5 ? lado : -lado;
                    var o = p + Vector3.up * 0.6f;
                    if (Physics.Raycast(o, s, out var hp, 14f, mascara, QueryTriggerInteraction.Ignore) && Mathf.Abs(hp.normal.y) < 0.2f && hp.distance > 2f)
                    {
                        // chão na frente da parede (o decalque começa no chão)
                        var frente = hp.point + hp.normal * 0.3f;
                        float yChao = Physics.Raycast(frente + Vector3.up * 1.5f, Vector3.down, out var hc, 4f, mascara, QueryTriggerInteraction.Ignore) ? hc.point.y : hp.point.y - 0.6f;
                        var tam = Vector2.Lerp(limo.tamMin, limo.tamMax, (float)rnd.NextDouble());
                        var centro = new Vector3(hp.point.x, yChao + tam.y * 0.5f - 0.05f, hp.point.z) + hp.normal * 0.2f;
                        if (!Perto(centro, 2.5f))
                        {
                            var normalPlana = new Vector3(hp.normal.x, 0f, hp.normal.z).normalized;
                            Criar(raiz.transform, limo, centro, Quaternion.LookRotation(-normalPlana, Vector3.up), new Vector3(tam.x, tam.y, limo.profundidade));
                            usados.Add(centro);
                            cont[limo.nome] = (cont.TryGetValue(limo.nome, out int c) ? c : 0) + 1;
                        }
                    }
                }
            }

            int total = cont.Values.Sum();
            if (salvar) { EditorSceneManager.MarkSceneDirty(cena); EditorSceneManager.SaveScene(cena); }
            AssetDatabase.SaveAssets();
            var rel = new StringBuilder($"KxDecalquesRua — semente {Semente}, {total} decalques; renderers marcados com a camada do mapa: {marcados}\n");
            foreach (var kv in cont.OrderBy(k => k.Key)) rel.AppendLine($"{kv.Key};{kv.Value}");
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/decalques.txt", rel.ToString());
            Debug.Log("[KxVisual] " + rel);
        }

        static void Criar(Transform pai, Tipo t, Vector3 pos, Quaternion rot, Vector3 tam)
        {
            var g = new GameObject(t.nome);
            g.transform.SetParent(pai, false);
            g.transform.SetPositionAndRotation(pos, rot);
            g.isStatic = false;   // decalque não entra em batching estático nem em lightmap
            var d = g.AddComponent<DecalProjector>();
            d.material = t.mat;
            d.size = tam;
            d.pivot = new Vector3(0f, 0f, tam.z * 0.5f);
            d.drawDistance = t.distancia;
            d.startAngleFade = 60f; d.endAngleFade = 85f;   // não "escorre" em superfícies de lado
            d.fadeFactor = 1f;
            d.renderingLayerMask = CamadaMapa;
        }
    }
}
