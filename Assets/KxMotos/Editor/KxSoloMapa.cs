using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KxMotos.EditorTools
{
    /// <summary>Que tipo de superfície é um pedaço do mapa (pelo material desenhado ali).</summary>
    public enum Solo { Chao, Calcada, Rua, Construcao, Agua, Ignorar }

    /// <summary>
    /// Mapa das superfícies do Projeto Grau 2 lido dos próprios desenhos (não dos colisores: as ruas são malhas
    /// por cima do terreno e o colisor embaixo é o chão). Serve de zona de exclusão para plantar árvores, arbustos,
    /// palmeiras e pedras: tronco só em chão natural ou calçada, longe da pista, sem nada por cima (túnel, ponte,
    /// telhado) e sem morro íngreme. Usado pelo KxNaturezaFerramentas (troca) e pelo KxAuditoriaVegetacao.
    /// </summary>
    public class KxSoloMapa
    {
        struct Tri { public Vector3 a, b, c; public Solo s; public string nome; }
        readonly List<Tri> tris = new List<Tri>();
        readonly Dictionary<long, List<int>> grade = new Dictionary<long, List<int>>();
        const float Cel = 4f;

        // chão natural: dá para plantar
        static readonly string[] Natural = { "ForestMossy", "Soil", "TreeRoots", "GrassMedium", "QjTxYEz7iDQ", "Ground080", "Ground079", "Picsart", "Grama", "Terra", "Mud", "Dirt_" };
        // pista (motos passam): asfalto, avenidas, estrada de terra, trilha, ciclofaixa, paralelepípedo
        static readonly string[] Pista = { "Avenida", "Road", "road", "Asphalt", "Asfalto", "Rua", "CicloFaixa", "Cobblestone", "mbfcIcmBtF3", "ChatGPT Image", "Captura de tela 2025-05-02 205733", "Tunel", "Túnel" };
        // calçadas e pisos de pedestre
        static readonly string[] Pedestre = { "Calçada", "Calcada", "pavers", "Pavement", "Plates", "Sidewalk", "MedievalFloor", "OldFloor", "hlH7wcQy4WS", "Captura de tela 2025-06-21 133841", "Captura de tela 2025-05-26 202904", "Canteiro" };
        static readonly string[] Plantas = { "Tree 7 log", "Branches", "shrubbery", "Plants Texture", "Palm", "Pine", "Bark", "Leaf", "Leaves", "Folha", "Tronco", "kx_jacaranda", "kx_arbusto", "kx_rochedo" };
        static readonly string[] Aguas = { "Mar", "Espuma", "Agua", "Água", "Water", "Lago", "Rio" };

        public static Solo Classificar(Material m)
        {
            if (m == null) return Solo.Ignorar;
            string n = m.name;
            if (m.shader != null && (m.shader.name.Contains("Vegetacao") || m.shader.name.Contains("GramaPerto"))) return Solo.Ignorar;
            foreach (var k in Plantas) if (n.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return Solo.Ignorar;   // a própria planta não é piso
            if (n == "223") return Solo.Rua;                       // estrada de terra (textura com grama nas bordas)
            if (n == "34c") return Solo.Calcada;                    // lajotas
            foreach (var k in Aguas) if (n.Contains(k)) return Solo.Agua;
            foreach (var k in Natural) if (n.Contains(k)) return Solo.Chao;
            foreach (var k in Pista) if (n.Contains(k)) return Solo.Rua;
            foreach (var k in Pedestre) if (n.Contains(k)) return Solo.Calcada;
            return Solo.Construcao;                                  // telhados, paredes, props, prédios, pisos sem nome claro
        }

        public KxSoloMapa(Scene cena, System.Func<Renderer, bool> ignorar = null)
        {
            foreach (var r in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!r.gameObject.activeInHierarchy && r.transform.root.name != "KxNatureza") continue;
                if (r.transform.root.name == "KxNatureza" || (ignorar != null && ignorar(r))) continue;
                if (!r.enabled || r.name.StartsWith("Colisão")) continue;   // volumes de colisão invisíveis (ColisãoArvore...) não são piso
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh; var v = m.vertices; var mats = r.sharedMaterials; var M = r.transform.localToWorldMatrix;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    var solo = Classificar(mats[s]); if (solo == Solo.Ignorar) continue;
                    var t = m.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(v[t[i]]), b = M.MultiplyPoint3x4(v[t[i + 1]]), c = M.MultiplyPoint3x4(v[t[i + 2]]);
                        var n = Vector3.Cross(b - a, c - a); float mag = n.magnitude;
                        if (mag < 1e-6f || Mathf.Abs(n.y / mag) < .25f) continue;   // paredes verticais não contam como piso
                        int id = tris.Count; tris.Add(new Tri { a = a, b = b, c = c, s = solo, nome = mats[s].name + "@" + r.name });
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / Cel), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / Cel);
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / Cel), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / Cel);
                        if ((x1 - x0 + 1) * (z1 - z0 + 1) > 40000) continue;   // triângulo gigante (mar): fora
                        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                        {
                            long k = Chave(x, z);
                            if (!grade.TryGetValue(k, out var l)) grade[k] = l = new List<int>();
                            l.Add(id);
                        }
                    }
                }
            }
        }

        public int Triangulos => tris.Count;
        static long Chave(int x, int z) => ((long)x << 32) ^ (uint)z;

        readonly List<(float y, Solo s)> buf = new List<(float, Solo)>();
        /// <summary>Todas as superfícies que passam pelo ponto (x, z): altura e tipo.</summary>
        public List<(float y, Solo s)> Em(float x, float z)
        {
            buf.Clear();
            if (!grade.TryGetValue(Chave(Mathf.FloorToInt(x / Cel), Mathf.FloorToInt(z / Cel)), out var l)) return buf;
            foreach (int i in l)
            {
                var t = tris[i];
                if (Dentro(t, x, z, out float y)) buf.Add((y, t.s));
            }
            return buf;
        }

        static bool Dentro(Tri t, float x, float z, out float y)
        {
            y = 0f;
            float d = (t.b.z - t.c.z) * (t.a.x - t.c.x) + (t.c.x - t.b.x) * (t.a.z - t.c.z);
            if (Mathf.Abs(d) < 1e-8f) return false;
            float l1 = ((t.b.z - t.c.z) * (x - t.c.x) + (t.c.x - t.b.x) * (z - t.c.z)) / d;
            float l2 = ((t.c.z - t.a.z) * (x - t.c.x) + (t.a.x - t.c.x) * (z - t.c.z)) / d;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) return false;
            y = l1 * t.a.y + l2 * t.b.y + l3 * t.c.y;
            return true;
        }

        /// <summary>Diagnóstico: superfícies no ponto com material e objeto.</summary>
        public IEnumerable<string> Descrever(float x, float z)
        {
            if (!grade.TryGetValue(Chave(Mathf.FloorToInt(x / Cel), Mathf.FloorToInt(z / Cel)), out var l)) yield break;
            foreach (int i in l) if (Dentro(tris[i], x, z, out float y)) yield return $"{y:0.00} {tris[i].s} {tris[i].nome}";
        }

        /// <summary>Superfície mais perto da altura yRef (dentro da janela).</summary>
        public bool Perto(float x, float z, float yRef, float janela, out float y, out Solo s)
        {
            y = 0f; s = Solo.Ignorar; float melhor = janela;
            foreach (var e in Em(x, z)) { float d = Mathf.Abs(e.y - yRef); if (d <= melhor) { melhor = d; y = e.y; s = e.s; } }
            return s != Solo.Ignorar;
        }

        /// <summary>Regras de um tipo de planta.</summary>
        public struct Regra
        {
            public float raio;        // tronco/base: tudo dentro deste raio tem de ser chão ou calçada
            public float folgaRua;    // distância mínima da pista
            public float declive;     // diferença máxima de altura dentro do raio
            public float livreAcima;  // nada por cima (túnel, ponte, telhado) até esta altura
            public bool calcadaOk;    // pode ficar na calçada (canteiro)
            public static Regra Arvore => new Regra { raio = .8f, folgaRua = 2.5f, declive = 1.2f, livreAcima = 9f, calcadaOk = true };
            public static Regra Palmeira => new Regra { raio = .5f, folgaRua = 1.6f, declive = 1.2f, livreAcima = 9f, calcadaOk = true };
            public static Regra Arbusto => new Regra { raio = .45f, folgaRua = 1.2f, declive = 1.0f, livreAcima = 2.5f, calcadaOk = true };
            public static Regra Pedra => new Regra { raio = .6f, folgaRua = 1.0f, declive = 2.5f, livreAcima = 3f, calcadaOk = false };
        }

        /// <summary>O ponto serve para plantar? yBase = altura da base (o ponto mais baixo do chão em volta, sem raiz no ar).</summary>
        public bool Valido(Vector3 p, Regra r, out float yBase, out string motivo)
        {
            yBase = p.y; motivo = null;
            if (!Perto(p.x, p.z, p.y, 4f, out float yc, out Solo sc)) { motivo = "sem chão"; return false; }
            if (!(sc == Solo.Chao || (sc == Solo.Calcada && r.calcadaOk))) { motivo = "tronco em " + sc; return false; }
            float ymin = yc, ymax = yc;
            for (int i = 0; i < 9; i++)
            {
                Vector3 q = i == 0 ? p : p + new Vector3(Mathf.Cos(i * Mathf.PI / 4f), 0f, Mathf.Sin(i * Mathf.PI / 4f)) * r.raio;
                if (!Perto(q.x, q.z, yc, 1.5f, out float y, out Solo s)) { motivo = "borda (sem chão em volta)"; return false; }
                if (!(s == Solo.Chao || (s == Solo.Calcada && r.calcadaOk))) { motivo = "base encosta em " + s; return false; }
                ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y);
                foreach (var e in Em(q.x, q.z))
                    if (e.y > ymax + .6f && e.y < yc + r.livreAcima) { motivo = "coberto (" + e.s + " por cima: túnel/ponte/telhado)"; return false; }
            }
            if (ymax - ymin > r.declive) { motivo = $"declive {ymax - ymin:0.0} m"; return false; }
            // folga da pista: anéis a cada 0,35 m (do centro até a folga), pontos a cada ~0,4 m em volta
            for (float rr = 0f; rr <= r.folgaRua + 1e-3f; rr += .35f)
            {
                int n = rr < .01f ? 1 : Mathf.Max(8, Mathf.CeilToInt(2f * Mathf.PI * rr / .4f));
                for (int i = 0; i < n; i++)
                {
                    float a = i * Mathf.PI * 2f / n;
                    var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
                    foreach (var e in Em(q.x, q.z))
                        if (e.s == Solo.Rua && Mathf.Abs(e.y - yc) < 2.5f) { motivo = $"pista a {rr:0.0} m"; return false; }
                }
            }
            yBase = ymin;
            return true;
        }

        /// <summary>Procura o lugar válido mais perto (até raioBusca), longe das plantas já postas.</summary>
        public bool Achar(Vector3 p, Regra r, float raioBusca, IList<Vector3> outras, float distOutras, float giro, out Vector3 achado, out string motivo)
        {
            achado = p;
            if (Valido(p, r, out float y0, out motivo) && Longe(p, outras, distOutras)) { achado = new Vector3(p.x, y0, p.z); return true; }
            string primeiro = motivo ?? "perto de outra planta";
            for (float d = 1f; d <= raioBusca; d += 1f)
            {
                int n = Mathf.Max(8, Mathf.CeilToInt(d * 4f));
                for (int i = 0; i < n; i++)
                {
                    float a = giro + i * Mathf.PI * 2f / n;
                    var q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                    // o chão pode subir/descer no caminho: refaz a altura pela superfície mais perto
                    if (Perto(q.x, q.z, p.y, 4f, out float yq, out _)) q.y = yq;
                    if (Valido(q, r, out float yb, out _) && Longe(q, outras, distOutras)) { achado = new Vector3(q.x, yb, q.z); motivo = primeiro; return true; }
                }
            }
            motivo = primeiro;
            return false;
        }

        static bool Longe(Vector3 p, IList<Vector3> outras, float d)
        {
            if (outras == null) return true;
            float d2 = d * d;
            foreach (var o in outras) { float dx = o.x - p.x, dz = o.z - p.z; if (dx * dx + dz * dz < d2) return false; }
            return true;
        }

        internal static bool TentarPeDaPlanta(Transform planta, out Vector3 pe)
        {
            var renderers = planta.GetComponentsInChildren<Renderer>(true);
            var tronco = renderers.FirstOrDefault(r => r.sharedMaterials.Any(m => m && m.name.Contains("tronco")))
                ?? renderers.FirstOrDefault();
            if (tronco == null) { pe = planta.position; return false; }
            var material = tronco.sharedMaterials.FirstOrDefault(m => m && m.name.Contains("tronco"));
            pe = Pe(tronco, material != null ? material.name : null);
            return true;
        }

        /// <summary>Pé de um modelo de planta: centro dos vértices mais baixos (o tronco), em coordenadas do mundo.</summary>
        public static Vector3 Pe(Renderer r, string materialTronco = null)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) { var b = r.bounds; return new Vector3(b.center.x, b.min.y, b.center.z); }
            var m = mf.sharedMesh; var v = m.vertices; var M = r.transform.localToWorldMatrix;
            IEnumerable<int> idx = Enumerable.Range(0, v.Length);
            if (materialTronco != null)
            {
                var mats = r.sharedMaterials;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                    if (mats[s] && mats[s].name == materialTronco) { idx = m.GetTriangles(s).Distinct(); break; }
            }
            var w = idx.Select(i => M.MultiplyPoint3x4(v[i])).ToList();
            if (w.Count == 0) { var b = r.bounds; return new Vector3(b.center.x, b.min.y, b.center.z); }
            float miny = w.Min(q => q.y);
            var baixo = w.Where(q => q.y < miny + .6f).ToList();
            return new Vector3(baixo.Average(q => q.x), miny, baixo.Average(q => q.z));
        }
    }
}
