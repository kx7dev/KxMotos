using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>
    /// Vegetação viva (criado pelo KxVisualRuntime). Só aparência: nada de física.
    ///  - Vento: direção e força globais (_KxVento) para o shader KxMotos/Vegetacao (árvores, coqueiros, arbustos) e para
    ///    a grama 3D. A direção vira devagar e a força respira; à noite o vento acalma um pouco.
    ///  - Grama 3D: lê Resources/Mapas/ProjetoGrau2_grama.bytes (gerado pelo KxVegetacaoMapa no editor: altura do chão e
    ///    onde é gramado, a cada 0,5 m) e desenha tufos de folhas por instância (Graphics.RenderMeshPrimitives, um desenho
    ///    por bloco de 16 m visível). Três níveis de distância: 12 tufos/m² perto, 4/m² no meio e 1/m² até o máximo
    ///    (no fim a grama afunda devagar no gramado, sem borda). Os blocos são preparados antes de a câmera chegar,
    ///    do mais perto para o mais longe, com no máximo 1,5 ms por quadro. A cor vem do próprio material do chão.
    ///  - Menu de gráficos (grupo VEGETAÇÃO): "Grama 3D" (desligada / até 60 m / até 120 m / até 220 m) e "Vento".
    ///    No celular a grama 3D começa desligada.
    /// </summary>
    public class KxVegetacao : MonoBehaviour
    {
        public static KxVegetacao Instance { get; private set; }
        /// <summary>0 desligada; 1 perto (até 60 m); 2 normal (até 120 m); 3 longe (até 220 m, praticamente o horizonte).</summary>
        public static int GramaNivel = 2;
        /// <summary>0 parado; 1 brisa; 2 ventando.</summary>
        public static int VentoNivel = 1;
        /// <summary>Árvores e arbustos reais (KxNaturezaTroca na cena do mapa) ou os originais do mapa.</summary>
        public static bool ArvoresReais = true;
        KxNaturezaTroca troca; string mapaDaTroca;
        /// <summary>Diagnóstico (fotos de conferência): blocos prontos, blocos desenhados e tufos desenhados no último quadro.</summary>
        public static int BlocosAtivos, BlocosDesenhados, TufosDesenhados;
        // raios de cada opção: x = densidade cheia (12 tufos/m²), y = meio (4/m²), z = máximo (1/m², afundando no fim)
        static readonly Vector3[] raios = { Vector3.zero, new Vector3(25f, 40f, 60f), new Vector3(35f, 70f, 120f), new Vector3(35f, 90f, 220f) };
        static readonly float[] forcasVento = { 0f, .7f, 1.25f };
        const float MsPorQuadro = 1.5f;   // tempo máximo gerando blocos em cada quadro (o resto fica para o próximo)

        static readonly int idVento = Shader.PropertyToID("_KxVento");
        static readonly int idCamera = Shader.PropertyToID("_KxGramaCamera");
        static readonly int idRaios = Shader.PropertyToID("_KxGramaRaios");
        static readonly int idInst = Shader.PropertyToID("_KxGramaInst");

        // ---------------------------------------------------------------- dados do gramado
        class Bloco
        {
            public int bx, bz;
            public float baseY;
            public short[] alt;      // (Lado/2+1)² cantos a cada 1 m, cm acima de baseY
            public byte[] mask;      // Lado² subcélulas de 0,5 m, em bits (1 = grama)
            public byte mat;         // material do gramado (n-1)
            public Bounds limites;
            // tufos gerados (na GPU) e até que nível: -1 nenhum, 0 só os de longe, 1 até o meio, 2 todos
            public GraphicsBuffer buf; public int n; public int nivel = -1; public bool ativo;
            public MaterialPropertyBlock mpb;
        }
        float passo = .5f; int lado = 32;
        readonly Dictionary<long, Bloco> blocos = new Dictionary<long, Bloco>();
        readonly List<Material> matsGrama = new List<Material>();
        readonly List<Bloco> ativos = new List<Bloco>();
        readonly List<(float d, Bloco b, int nivel)> fila = new List<(float, Bloco, int)>();
        string mapaCarregado;
        Mesh tufo;
        Material modeloGrama;
        Vector3 ultimaCamera = new Vector3(1e9f, 0, 0);
        Vector3 raioAtual;
        readonly Plane[] planos = new Plane[6];
        readonly System.Diagnostics.Stopwatch relogio = new System.Diagnostics.Stopwatch();
        float anguloVento;

        public static void Criar(GameObject dono)
        {
            if (Instance != null) return;
            Instance = dono.AddComponent<KxVegetacao>();
        }

        void Start()
        {
            anguloVento = 35f;
            modeloGrama = Resources.Load<Material>("Visual/kx_grama_perto");
            tufo = CriarTufo();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            LimparBlocos();
            Shader.SetGlobalVector(idVento, Vector4.zero);
        }

        void LimparBlocos()
        {
            foreach (var b in blocos.Values) Liberar(b);
            ativos.Clear(); fila.Clear();
        }

        static void Liberar(Bloco b)
        {
            b.buf?.Release(); b.buf = null; b.n = 0; b.nivel = -1; b.ativo = false;
        }

        // ---------------------------------------------------------------- quadro
        void Update()
        {
            // vento: direção passeia devagar (±40° em minutos), força respira; à noite acalma
            float t = Time.time;
            float dir = (anguloVento + Mathf.Sin(t * .011f) * 40f + Mathf.Sin(t * .037f) * 12f) * Mathf.Deg2Rad;
            float forca = forcasVento[Mathf.Clamp(VentoNivel, 0, 2)] * (.8f + .2f * Mathf.Sin(t * .07f)) * (1f - .3f * KxCicloDia.Noite);
            Shader.SetGlobalVector(idVento, new Vector4(Mathf.Cos(dir), Mathf.Sin(dir), forca, 0f));

            Vector3 r = raios[Mathf.Clamp(GramaNivel, 0, 3)];
            if (KxMapas.Pronto && mapaCarregado != KxMapas.Atual) { mapaCarregado = KxMapas.Atual; Carregar(); }
            // vegetação real do mapa: troca quando o mapa abre e quando a opção muda
            if (KxMapas.Pronto && mapaDaTroca != KxMapas.Atual) { mapaDaTroca = KxMapas.Atual; troca = FindFirstObjectByType<KxNaturezaTroca>(FindObjectsInactive.Include); if (troca != null) troca.Aplicar(ArvoresReais); }
            if (troca != null && troca.Realista != ArvoresReais) troca.Aplicar(ArvoresReais);
            if (r.z <= 0f || blocos.Count == 0 || modeloGrama == null || !SystemInfo.supportsComputeShaders)
            {
                if (ativos.Count > 0) LimparBlocos();
                return;
            }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            Shader.SetGlobalVector(idRaios, new Vector4(r.x, r.y, r.z, 0f));
            if (r != raioAtual || (c - ultimaCamera).sqrMagnitude > 9f) { raioAtual = r; ultimaCamera = c; EscolherBlocos(c, r); }
            ProcessarFila();
            Desenhar(cam, c, r.z);
        }

        // nível que o bloco precisa a esta distância (com folga: o bloco fica pronto antes de chegar perto)
        static int NivelPara(float d, Vector3 r) => d <= r.x + 14f ? 2 : d <= r.y + 14f ? 1 : d <= r.z + 6f ? 0 : -1;

        void EscolherBlocos(Vector3 c, Vector3 r)
        {
            float tam = lado * passo;
            float alcance = r.z + tam;
            fila.Clear();
            // os que já estão prontos: soltar os que ficaram longe, baixar o nível dos que se afastaram (com folga)
            for (int i = ativos.Count - 1; i >= 0; i--)
            {
                var b = ativos[i];
                float d = DistanciaXZ(b.limites, c);
                int precisa = NivelPara(d, r);
                if (d > alcance + 2f * tam) { Liberar(b); ativos.RemoveAt(i); continue; }
                if (precisa >= 0 && b.nivel > precisa && NivelPara(d - 24f, r) < b.nivel) fila.Add((d + 400f, b, precisa));   // depois dos que faltam
            }
            int bx0 = Mathf.FloorToInt((c.x - alcance) / tam), bx1 = Mathf.FloorToInt((c.x + alcance) / tam);
            int bz0 = Mathf.FloorToInt((c.z - alcance) / tam), bz1 = Mathf.FloorToInt((c.z + alcance) / tam);
            for (int bz = bz0; bz <= bz1; bz++)
                for (int bx = bx0; bx <= bx1; bx++)
                {
                    if (!blocos.TryGetValue(Chave(bx, bz), out var b)) continue;
                    float d = DistanciaXZ(b.limites, c);
                    int precisa = NivelPara(d, r);
                    if (precisa > b.nivel) fila.Add((d, b, precisa));
                }
            fila.Sort((x, y) => y.d.CompareTo(x.d));   // o mais perto no fim (sai primeiro)
        }

        void ProcessarFila()
        {
            relogio.Restart();
            while (fila.Count > 0 && (relogio.Elapsed.TotalMilliseconds < MsPorQuadro))
            {
                var (_, b, nivel) = fila[fila.Count - 1];
                fila.RemoveAt(fila.Count - 1);
                if (b.nivel == nivel) continue;
                Gerar(b, nivel);
                if (!b.ativo) { b.ativo = true; ativos.Add(b); }
            }
        }

        static float DistanciaXZ(Bounds b, Vector3 p)
        {
            float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x), dz = Mathf.Max(b.min.z - p.z, 0f, p.z - b.max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static long Chave(int bx, int bz) => ((long)bx << 32) ^ (uint)bz;

        // tufos do bloco: até 3 por subcélula de 0,5 m (12 por m²), posições sorteadas com semente fixa pela posição.
        // Cada tufo leva o seu nível no w (parte inteira): 0 = 1 por m² (fica até o máximo), 1 = 4 por m² (até o meio),
        // 2 = os outros (só perto). As posições não mudam com o nível: os níveis de longe são subconjuntos dos de perto.
        readonly List<Vector4> lista = new List<Vector4>(4096);
        void Gerar(Bloco b, int nivel)
        {
            lista.Clear();
            float tam = lado * passo;
            float ox = b.bx * tam, oz = b.bz * tam;
            int l2 = lado / 2 + 1;
            int mb = b.mat;
            b.buf?.Release(); b.buf = null; b.n = 0; b.nivel = nivel;
            if (mb == 0 || mb > matsGrama.Count || matsGrama[mb - 1] == null) return;
            for (int j = 0; j < lado; j++)
                for (int i = 0; i < lado; i++)
                {
                    int q = j * lado + i;
                    if ((b.mask[q >> 3] & (1 << (q & 7))) == 0) continue;
                    int ci = i >> 1, cj = j >> 1;     // célula de 1 m das alturas
                    float h00 = b.alt[cj * l2 + ci], h10 = b.alt[cj * l2 + ci + 1], h01 = b.alt[(cj + 1) * l2 + ci], h11 = b.alt[(cj + 1) * l2 + ci + 1];
                    float bxF = (i & 1) * .5f, bzF = (j & 1) * .5f;   // onde a subcélula começa dentro da célula de 1 m
                    uint s = Hash((uint)(b.bx * 73856093) ^ (uint)(b.bz * 19349663) ^ (uint)(j * lado + i) * 83492791u);
                    for (int k = 0; k < 3; k++)
                    {
                        s = Hash(s); float fx = (s & 0xFFFF) / 65535f; float fz = (s >> 16) / 65535f;
                        s = Hash(s); float sorteio = (s & 0xFFFFFF) / 16777215f;
                        int nivelTufo = k > 0 ? 2 : ((i | j) & 1) == 0 ? 0 : 1;
                        if (nivelTufo > nivel) continue;
                        float ux = bxF + fx * .5f, uz = bzF + fz * .5f;
                        float hcm = Mathf.Lerp(Mathf.Lerp(h00, h10, ux), Mathf.Lerp(h01, h11, ux), uz);
                        lista.Add(new Vector4(ox + (i + fx) * passo, b.baseY + hcm * .01f - .015f, oz + (j + fz) * passo, nivelTufo + sorteio * .999f));
                    }
                }
            if (lista.Count == 0) return;
            b.buf = new GraphicsBuffer(GraphicsBuffer.Target.Structured, lista.Count, 16);
            b.buf.SetData(lista);
            b.n = lista.Count;
            b.mpb ??= new MaterialPropertyBlock();
            b.mpb.SetBuffer(idInst, b.buf);
        }

        static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU; x ^= x >> 15; x *= 0x846ca68bU; x ^= x >> 16;
            return x;
        }

        void Desenhar(Camera cam, Vector3 c, float raio)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, planos);
            Shader.SetGlobalVector(idCamera, c);
            BlocosAtivos = ativos.Count; BlocosDesenhados = 0; TufosDesenhados = 0;
            foreach (var b in ativos)
            {
                if (b.n == 0 || DistanciaXZ(b.limites, c) > raio) continue;
                if (!GeometryUtility.TestPlanesAABB(planos, b.limites)) continue;
                var rp = new RenderParams(matsGrama[b.mat - 1])
                {
                    worldBounds = b.limites,
                    matProps = b.mpb,
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    // sem RenderParams.camera: restringir à câmera faz o URP não desenhar nesta câmera do jogo.
                    // Camada 2 (Ignore Raycast): os reflection probes do jogo não a enxergam (grama fora do reflexo)
                    layer = 2,
                    renderingLayerMask = 1u,
                };
                Graphics.RenderMeshPrimitives(rp, tufo, 0, b.n);
                BlocosDesenhados++; TufosDesenhados += b.n;
            }
        }

        // ---------------------------------------------------------------- arquivo do mapa
        void Carregar()
        {
            LimparBlocos();
            blocos.Clear();
            foreach (var m in matsGrama) if (m != null) Destroy(m);
            matsGrama.Clear();
            if (KxMapas.Atual != KxMapas.ProjetoGrau2 || modeloGrama == null) return;
            var ta = Resources.Load<TextAsset>("Mapas/ProjetoGrau2_grama");
            if (ta == null) return;
            var nomes = new List<string>();
            using (var ms = new MemoryStream(ta.bytes))
            using (var gz = new GZipStream(ms, CompressionMode.Decompress))
            using (var r = new BinaryReader(gz))
            {
                if (r.ReadInt32() != 0x4B584732) return;
                passo = r.ReadSingle(); lado = r.ReadInt32();
                int nm = r.ReadInt32();
                for (int i = 0; i < nm; i++) nomes.Add(r.ReadString());
                int nb = r.ReadInt32();
                int nc = (lado / 2 + 1) * (lado / 2 + 1);
                float tam = lado * passo;
                for (int k = 0; k < nb; k++)
                {
                    var b = new Bloco { bx = r.ReadInt16(), bz = r.ReadInt16(), baseY = r.ReadSingle(), mat = r.ReadByte(), alt = new short[nc] };
                    short ant = 0; int max = 0;
                    for (int i = 0; i < nc; i++) { ant += r.ReadInt16(); b.alt[i] = ant; if (ant > max) max = ant; }
                    b.mask = r.ReadBytes(lado * lado / 8);
                    b.limites = new Bounds();
                    b.limites.SetMinMax(new Vector3(b.bx * tam, b.baseY - .2f, b.bz * tam), new Vector3((b.bx + 1) * tam, b.baseY + max * .01f + .8f, (b.bz + 1) * tam));
                    blocos[Chave(b.bx, b.bz)] = b;
                }
            }
            // material de grama para cada gramado do mapa (mesmas texturas e tons do chão)
            var achados = new Dictionary<string, Material>();
            foreach (var rr in FindObjectsByType<MeshRenderer>())
                foreach (var m in rr.sharedMaterials)
                    if (m != null && nomes.Contains(m.name) && !achados.ContainsKey(m.name)) achados[m.name] = m;
            foreach (var n in nomes)
            {
                if (!achados.TryGetValue(n, out var chao)) { matsGrama.Add(null); continue; }
                var g = new Material(modeloGrama) { name = "Grama3D " + n };
                foreach (var p in new[] { "_KxCor", "_KxRuido" }) if (chao.HasProperty(p)) g.SetTexture(p, chao.GetTexture(p));
                foreach (var p in new[] { "_KxEscala", "_KxRuidoEscala", "_KxTerra" }) if (chao.HasProperty(p)) g.SetFloat(p, chao.GetFloat(p));
                if (chao.HasProperty("_KxCorTint")) g.SetColor("_KxCorTint", chao.GetColor("_KxCorTint"));
                matsGrama.Add(g);
            }
            int validos = 0; foreach (var m in matsGrama) if (m != null) validos++;
            Debug.Log($"[KxVegetacao] grama 3D: {blocos.Count} blocos, {validos}/{nomes.Count} materiais de gramado");
        }

        // ---------------------------------------------------------------- malha do tufo
        /// <summary>Tufo de 7 folhas finas (3 segmentos cada, ponta afinando), ~12 cm de raio. uv.y = altura 0..1.</summary>
        static Mesh CriarTufo()
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var tri = new List<int>();
            var rnd = new System.Random(20261208);
            for (int f = 0; f < 7; f++)
            {
                float ang = f * 2.399963f + (float)rnd.NextDouble() * .4f;   // ângulo dourado: folhas espalhadas
                float raio = (float)rnd.NextDouble() * .12f;
                var basePos = new Vector3(Mathf.Cos(ang) * raio, 0f, Mathf.Sin(ang) * raio);
                float giro = (float)rnd.NextDouble() * Mathf.PI * 2f;
                var lado = new Vector3(Mathf.Cos(giro), 0f, Mathf.Sin(giro));
                var normal = Vector3.Cross(lado, Vector3.up).normalized;
                float largura = .016f + (float)rnd.NextDouble() * .01f;
                float alturaF = .7f + (float)rnd.NextDouble() * .3f;
                float curva = .3f + (float)rnd.NextDouble() * .7f;
                float fase = (float)rnd.NextDouble();
                int o = vs.Count;
                for (int s = 0; s <= 3; s++)
                {
                    float h = s / 3f;
                    float w = largura * (1f - h * .85f);
                    var c = basePos + Vector3.up * (h * alturaF);
                    if (s < 3)
                    {
                        vs.Add(c - lado * w); vs.Add(c + lado * w);
                        ns.Add(normal); ns.Add(normal);
                        uv.Add(new Vector2(-1f, h * alturaF)); uv.Add(new Vector2(1f, h * alturaF));
                        uv2.Add(new Vector2(curva, fase)); uv2.Add(new Vector2(curva, fase));
                    }
                    else
                    {
                        vs.Add(c); ns.Add(normal); uv.Add(new Vector2(0f, alturaF)); uv2.Add(new Vector2(curva, fase));
                    }
                }
                // 3 segmentos: 2 quads + ponta
                for (int s = 0; s < 2; s++)
                {
                    int a = o + s * 2;
                    tri.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
                tri.AddRange(new[] { o + 4, o + 6, o + 5 });
            }
            var m = new Mesh { name = "TufoGrama" };
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(tri, 0);
            m.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(2, 2, 2));
            return m;
        }
    }
}
