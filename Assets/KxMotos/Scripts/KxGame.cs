using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Monta o jogo inteiro quando você aperta Play: pista, cenário, moto, câmera, som e painel.
    /// A moto 3D é carregada de Assets/KxMotos/Resources/Motos (qualquer .glb colocado lá).
    /// </summary>
    public partial class KxGame : MonoBehaviour
    {
        public static KxGame Instance { get; private set; }

        // Se a moto aparecer de costas, troque para true.
        public static bool GirarModelo180 = false;
        const float BikeLength = 2.1f;     // comprimento real da XJ6F em metros (a CG 125 usa MotoCG.Length)
        const float RoadHalfWidth = 6f;

        MotoController moto;
        ChaseCamera chase;
        readonly List<Vector3> track = new List<Vector3>();
        readonly List<Vector3> roadDirs = new List<Vector3>();

        // true = cidade de mundo aberto; false = pista de teste
        public static bool ModoCidade = true;

        // ---------------------------------------------------------------- motos do jogo
        // Yamaha XJ6F: Assets/KxMotos/Resources/Motos · Honda CG 125: Assets/KxMotos/Resources/MotoCG
        // depois delas, as motos com ficha (MotoModelos.Fichas): PCX, CB500X, Twister 300 e S1000 RR
        public const int MotoXJ6F = 0, MotoCG125 = 1, PrimeiraFicha = 2;
        public static readonly string[] MotoNomes = Lista(new[] { "Yamaha XJ6F", "Honda CG 125" }, f => f.Nome);
        static readonly string[] MotoPastas = Lista(new[] { "Motos", "MotoCG" }, f => f.Pasta);

        static string[] Lista(string[] first, System.Func<MotoSpec, string> of)
        {
            var l = new List<string>(first);
            foreach (var f in MotoModelos.Fichas) l.Add(of(f));
            return l.ToArray();
        }

        /// <summary>Ficha da moto (null para a XJ6F e a CG, que têm encaixe próprio).</summary>
        public static MotoSpec Ficha(int kind) =>
            kind >= PrimeiraFicha && kind - PrimeiraFicha < MotoModelos.Fichas.Length ? MotoModelos.Fichas[kind - PrimeiraFicha] : null;

        /// <summary>Pasta do modelo dentro de Assets/KxMotos/Resources.</summary>
        public static string PastaDaMoto(int kind) => MotoPastas[Mathf.Clamp(kind, 0, MotoPastas.Length - 1)];

        /// <summary>Motos retiradas do jogo: somem da troca de moto e da garagem, mas os arquivos, perfis e os
        /// números de tipo continuam (saves e multiplayer usam esses números). Para reativar uma moto,
        /// basta tirar o número dela desta lista. 1 = Honda CG 125, 2 = Honda PCX.</summary>
        public static readonly int[] MotosDesativadas = { MotoCG125, PrimeiraFicha };

        /// <summary>A moto pode ser escolhida pelo jogador?</summary>
        public static bool MotoDisponivel(int kind) =>
            kind >= 0 && kind < MotoNomes.Length && System.Array.IndexOf(MotosDesativadas, kind) < 0;

        /// <summary>Próxima moto disponível depois de "kind" (dá a volta na lista; XJ6F se nenhuma).</summary>
        public static int ProximaDisponivel(int kind)
        {
            for (int i = 1; i <= MotoNomes.Length; i++)
            {
                int k = ((kind + i) % MotoNomes.Length + MotoNomes.Length) % MotoNomes.Length;
                if (MotoDisponivel(k)) return k;
            }
            return MotoXJ6F;
        }

        /// <summary>Moto escolhida no menu (fica salva no aparelho). Uma moto retirada que ficou salva
        /// vira a próxima disponível.</summary>
        public static int MotoEscolhida
        {
            get { int k = Mathf.Clamp(PlayerPrefs.GetInt("kx_moto", MotoXJ6F), 0, MotoNomes.Length - 1); return MotoDisponivel(k) ? k : ProximaDisponivel(k); }
            set { PlayerPrefs.SetInt("kx_moto", value); PlayerPrefs.Save(); }
        }

        /// <summary>Moto montada agora (se a CG não estiver no projeto, continua a XJ6F).</summary>
        public static int MotoAtual { get; private set; }

        /// <summary>Cor de fábrica (posição na lista de cores do menu): azul Yamaha na XJ6F, vermelho na CG...</summary>
        public static int IndiceCorDeFabrica(int kind)
        {
            var f = Ficha(kind);
            string nome = f != null ? f.CorFabrica : kind == MotoCG125 ? "Vermelho" : "Azul Yamaha";
            for (int i = 0; i < Hud.Cores.Length; i++)
                if (Hud.Cores[i].nome == nome) return i;
            return 0;
        }

        public static Color CorDeFabrica(int kind) => Hud.Cores[IndiceCorDeFabrica(kind)].cor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<KxGame>() == null)
                new GameObject("KxGame").AddComponent<KxGame>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 100f;

            SetupLighting();
            // mapa importado (ex.: Projeto Grau 2, KxMapas.cs) ou a cidade gerada por código
            if (ModoCidade) { if (!KxMapas.Montar(track, roadDirs)) CityBuilder.Build(track, roadDirs); }
            else { BuildTrack(); BuildScenery(); }
            BuildBike();
            SetupCamera();
            RenderSetup.Apply(Camera.main);
            KxOnline.Create(moto);   // modo online (só conecta quando o jogador cria ou entra numa sala)
            BuildUI();
            ResetBikeToTrack(0);
        }

        // ---------------------------------------------------------------- luz e clima
        void SetupLighting()
        {
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type != LightType.Directional) continue;
                l.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                l.shadows = LightShadows.Soft;
                l.color = new Color(1f, 0.96f, 0.9f);
            }
            var ceu = Resources.Load<Texture2D>("Texturas/ceu_kloofendal");
            var sky = ceu != null ? KxShaders.NewSky() : null;   // material base: garante o shader do céu no build do celular
            if (sky != null)
            {
                sky.SetTexture("_MainTex", ceu);
                sky.SetFloat("_Mapping", 1f);
                sky.SetFloat("_ImageType", 0f);
                sky.SetFloat("_Exposure", 1.0f);
                sky.SetFloat("_Rotation", 40f);
                RenderSettings.skybox = sky;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 1f;
                DynamicGI.UpdateEnvironment();

                // reflexo do céu na pintura e no cromado da moto
                var probeGo = new GameObject("ReflexoCeu");
                var probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
                probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
                probe.cullingMask = 0;
                probe.size = new Vector3(3000f, 1000f, 3000f);
                probe.resolution = 256;
                probe.importance = 0;
                probe.RenderProbe();
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 180f;
            RenderSettings.fogEndDistance = 1100f;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
        }

        internal static Material Mat(Color c, float smooth = 0.2f, float metal = 0f)
        {
            var m = new Material(KxShaders.Lit) { enableInstancing = true };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            return m;
        }

        internal static Material TexMat(Texture2D tex, Vector2 tiling, float smooth = 0.2f)
        {
            var m = Mat(Color.white, smooth);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling);
            return m;
        }

        /// <summary>Material fotorrealista do Poly Haven (cor + relevo + brilho), ou null se não achar.</summary>
        internal static Material PbrMat(string name, Vector2 tiling, Color tint, float normalStrength = 1f)
        {
            var cor = Resources.Load<Texture2D>("Texturas/" + name + "_cor");
            if (cor == null) return null;
            var m = Mat(tint, 1f);
            m.name = name;
            m.SetTexture("_BaseMap", cor);
            m.SetTextureScale("_BaseMap", tiling);
            var nor = Resources.Load<Texture2D>("Texturas/" + name + "_normal");
            if (nor != null)
            {
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", normalStrength);
                m.EnableKeyword("_NORMALMAP");
            }
            var mask = Resources.Load<Texture2D>("Texturas/" + name + "_mask");
            if (mask != null)
            {
                m.SetTexture("_MetallicGlossMap", mask);
                m.SetFloat("_Smoothness", 1f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else m.SetFloat("_Smoothness", 0.25f);
            return m;
        }

        internal static Texture2D NoiseTex(int size, Color a, Color b, float speckle, int seed)
        {
            var rnd = new System.Random(seed);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color[size * size];
            float ox = rnd.Next(1000), oy = rnd.Next(1000);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // ruído em várias escalas (repetível nas bordas)
                    float u = x / (float)size, v = y / (float)size, n = 0f, amp = 0.5f;
                    for (int o = 1; o <= 4; o++)
                    {
                        int f = 4 << o;
                        n += amp * Mathf.PerlinNoise(ox + Mathf.Sin(u * 2f * Mathf.PI) * f / 6.28f + Mathf.Cos(u * 2f * Mathf.PI) * f / 6.28f,
                                                     oy + Mathf.Sin(v * 2f * Mathf.PI) * f / 6.28f + Mathf.Cos(v * 2f * Mathf.PI) * f / 6.28f);
                        amp *= 0.5f;
                    }
                    float sp = (float)rnd.NextDouble();
                    Color c = Color.Lerp(a, b, n);
                    if (sp < speckle) c *= 1.35f; else if (sp > 1f - speckle) c *= 0.7f;
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        internal static Texture2D FacadeTex(Color wall, Color glass, int seed)
        {
            var rnd = new System.Random(seed);
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool win = (x % 32) > 6 && (x % 32) < 26 && (y % 32) > 8 && (y % 32) < 26;
                    float j = 0.92f + 0.08f * (float)rnd.NextDouble();
                    Color c = win ? Color.Lerp(glass, glass * 1.6f, ((x / 32 + y / 32 * 3 + seed) % 5) / 5f) : wall * j;
                    c.a = 1f;
                    px[y * n + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------------------------------------------------------- pista
        void BuildTrack()
        {
            // circuito de ~2,4 km
            Vector3[] ctrl =
            {
                new Vector3(0, 0, 0), new Vector3(300, 0, 0), new Vector3(420, 0, 80), new Vector3(420, 0, 250),
                new Vector3(300, 0, 330), new Vector3(150, 0, 300), new Vector3(80, 0, 380), new Vector3(-80, 0, 380),
                new Vector3(-150, 0, 250), new Vector3(-120, 0, 100), new Vector3(-60, 0, 30),
            };
            int n = ctrl.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = ctrl[(i - 1 + n) % n], p1 = ctrl[i], p2 = ctrl[(i + 1) % n], p3 = ctrl[(i + 2) % n];
                int steps = Mathf.CeilToInt(Vector3.Distance(p1, p2) / 4f);
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    track.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Chao";
            ground.transform.position = new Vector3(135f, 0f, 190f);
            ground.transform.localScale = new Vector3(120f, 1f, 120f);
            ground.GetComponent<Renderer>().sharedMaterial =
                PbrMat("rocky_terrain_02", new Vector2(400f, 400f), new Color(0.78f, 0.86f, 0.62f), 1.2f) ??
                TexMat(NoiseTex(256, new Color(0.17f, 0.27f, 0.09f), new Color(0.36f, 0.46f, 0.2f), 0.08f, 3), new Vector2(240f, 240f), 0.05f);

            Ribbon("Asfalto", -RoadHalfWidth, RoadHalfWidth, 0.02f,
                PbrMat("asphalt_02", new Vector2(3f, 2f), Color.white) ??
                TexMat(NoiseTex(256, new Color(0.11f, 0.11f, 0.12f), new Color(0.24f, 0.24f, 0.25f), 0.18f, 5), new Vector2(3f, 1.5f), 0.3f));
            var calcada = PbrMat("concrete_pavers", new Vector2(1.5f, 4f), Color.white);
            if (calcada != null)
            {
                Ribbon("CalcadaDir", RoadHalfWidth + 1.2f, RoadHalfWidth + 4.5f, 0.022f, calcada);
                Ribbon("CalcadaEsq", -RoadHalfWidth - 4.5f, -RoadHalfWidth - 1.2f, 0.022f, calcada);
            }
            Ribbon("FaixaCentro", -0.12f, 0.12f, 0.03f, Mat(new Color(0.95f, 0.8f, 0.15f), 0.3f), true);
            var white = Mat(new Color(0.92f, 0.92f, 0.9f), 0.3f);
            Ribbon("FaixaDir", RoadHalfWidth - 0.55f, RoadHalfWidth - 0.3f, 0.03f, white);
            Ribbon("FaixaEsq", -RoadHalfWidth + 0.3f, -RoadHalfWidth + 0.55f, 0.03f, white);
            Ribbon("ZebraDir", RoadHalfWidth, RoadHalfWidth + 1.2f, 0.025f, Mat(new Color(0.75f, 0.1f, 0.08f), 0.3f));
            Ribbon("ZebraEsq", -RoadHalfWidth - 1.2f, -RoadHalfWidth, 0.025f, Mat(new Color(0.75f, 0.1f, 0.08f), 0.3f));
        }

        void Ribbon(string name, float offA, float offB, float y, Material mat, bool dashed = false)
        {
            int n = track.Count;
            var verts = new Vector3[(n + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[n * 6];
            float dist = 0f;
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = track[i % n];
                Vector3 tan = (track[(i + 1) % n] - track[(i - 1 + n) % n]).normalized;
                Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                if (i > 0) dist += Vector3.Distance(track[(i - 1) % n], p);
                verts[i * 2] = p + right * offA + Vector3.up * y;
                verts[i * 2 + 1] = p + right * offB + Vector3.up * y;
                uvs[i * 2] = new Vector2(0f, dist / 8f);
                uvs[i * 2 + 1] = new Vector2(1f, dist / 8f);
            }
            for (int i = 0; i < n; i++)
            {
                int v = i * 2, t = i * 6;
                if (dashed && (i % 3) != 0) continue; // faixa tracejada: 4 m pintado, 8 m vazio
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        float DistToTrack(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var t in track) best = Mathf.Min(best, (t - p).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        // ---------------------------------------------------------------- cenário
        void BuildScenery()
        {
            var rnd = new System.Random(7);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var root = new GameObject("Cenario").transform;

            Texture2D[] facades =
            {
                FacadeTex(new Color(0.78f, 0.74f, 0.66f), new Color(0.12f, 0.18f, 0.26f), 1),
                FacadeTex(new Color(0.58f, 0.6f, 0.63f), new Color(0.1f, 0.16f, 0.22f), 2),
                FacadeTex(new Color(0.9f, 0.86f, 0.78f), new Color(0.15f, 0.2f, 0.28f), 3),
                FacadeTex(new Color(0.82f, 0.6f, 0.45f), new Color(0.1f, 0.14f, 0.2f), 4),
                FacadeTex(new Color(0.42f, 0.44f, 0.48f), new Color(0.2f, 0.28f, 0.36f), 5),
            };
            for (int i = 0; i < 90; i++)
            {
                var p = new Vector3(R(-350f, 650f), 0f, R(-250f, 650f));
                if (DistToTrack(p) < 30f) continue;
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                float h = R(8f, 45f);
                b.transform.SetParent(root);
                b.transform.position = p + Vector3.up * h / 2f;
                b.transform.localScale = new Vector3(R(10f, 25f), h, R(10f, 25f));
                b.transform.rotation = Quaternion.Euler(0f, R(0f, 90f), 0f);
                float w = b.transform.localScale.x;
                int kind = rnd.Next(4);
                Material bm = null;
                if (kind == 0) bm = PbrMat("brick_wall_02", new Vector2(w / 2f, h / 2f), Color.white);
                else if (kind == 1) bm = PbrMat("blue_plaster_weathered", new Vector2(w / 3f, h / 3f), Color.white);
                b.GetComponent<Renderer>().sharedMaterial = bm ?? TexMat(facades[rnd.Next(facades.Length)], new Vector2(Mathf.Round(w / 4f), Mathf.Round(h / 3.5f)), 0.35f);
            }

            var trunk = Mat(new Color(0.33f, 0.24f, 0.16f), 0.05f);
            var leaves = Mat(new Color(0.15f, 0.35f, 0.12f), 0.05f);
            for (int i = 0; i < 220; i++)
            {
                var p = new Vector3(R(-300f, 600f), 0f, R(-200f, 600f));
                float d = DistToTrack(p);
                if (d < 12f || d > 60f) continue;
                float h = R(3f, 7f);
                var t = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                t.transform.SetParent(root);
                t.transform.position = p + Vector3.up * h / 2f;
                t.transform.localScale = new Vector3(0.35f, h / 2f, 0.35f);
                t.GetComponent<Renderer>().sharedMaterial = trunk;
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                c.transform.SetParent(root);
                c.transform.position = p + Vector3.up * (h + 0.8f);
                float s = R(2.5f, 4.5f);
                c.transform.localScale = new Vector3(s, s * 0.9f, s);
                c.GetComponent<Renderer>().sharedMaterial = leaves;
                Destroy(c.GetComponent<Collider>());
            }
        }

        // ---------------------------------------------------------------- moto
        void BuildBike()
        {
            var root = new GameObject("Moto");
            root.layer = 2; // Ignore Raycast: a suspensão não detecta a própria moto
            var rb = root.AddComponent<Rigidbody>();
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.35f;
            col.height = 2.0f;
            col.center = new Vector3(0f, 0.75f, 0f);

            var pivot = new GameObject("LeanPivot").transform;
            pivot.SetParent(root.transform, false);

            var input = root.AddComponent<MotoInput>();
            moto = root.AddComponent<MotoController>();
            moto.input = input;
            moto.leanPivot = pivot;

            int kind = MotoEscolhida;
            GameObject model = LoadModel(ref kind);
            MotoAtual = kind;
            MotoVisual.CorPintura = CorSalva(kind);   // cor escolhida (oficina/pausa) ou a de fábrica
            Vector3 exhaustPos = new Vector3(0.18f, 0.28f, -0.1f);
            Vector3 exhaustDir = new Vector3(0.25f, -0.12f, -1f);
            if (model != null)
            {
                moto.wheelVisuals = FitModel(model, pivot, moto, ref exhaustPos, ref exhaustDir, true, kind);
                Rider.Create(pivot, moto); // piloto (Assets/KxMotos/Resources/Piloto)
            }
            else
            {
                moto.wheelVisuals = BuildPlaceholderBike(pivot);
                Debug.Log("[KxMotos] Nenhum .glb em Assets/KxMotos/Resources/Motos. Usando moto provisória.");
            }
            SetLayer(root, 2);

            var audioGo = new GameObject("SomMotor");
            audioGo.transform.SetParent(root.transform, false);
            audioGo.AddComponent<AudioSource>();
            var engine = audioGo.AddComponent<EngineAudio>();
            moto.engineAudio = engine;
            MotoSomVeiculo.Criar(moto, root.transform);   // pneus, freio, vento, câmbio, impactos (Audio/)

            var exGo = new GameObject("Escapamento");
            exGo.transform.SetParent(pivot, false);
            exGo.transform.localPosition = exhaustPos;
            exGo.transform.localRotation = Quaternion.LookRotation(exhaustDir.normalized, Vector3.up);
            var ex = exGo.AddComponent<ExhaustFx>();
            ex.engineAudio = engine;
            moto.exhaust = ex;
            ex.Encaixar(moto,kind);

            // faíscas: rabeta no grau, pedaleira na curva, tênis no chão
            var scGo = new GameObject("Faiscas");
            scGo.transform.SetParent(root.transform, false);
            var sc = scGo.AddComponent<ScrapeFx>();
            sc.engineAudio = engine;
            sc.body = rb;
            sc.moto = moto;
            moto.scrapeFx = sc;
            moto.Configurar(MotoFisica.Para(kind));   // física, marchas, som e pipocos reais desta moto
            moto.ajusteRemap = RemapAjuste.Carregar(kind);   // ajuste fino do remap desta moto (MotoMods.cs)
            moto.AplicarMods(MotoMods.Carregar(kind)); // peças da oficina salvas para esta moto (KxGaragem.cs)
            moto.ComputeContactAngles();
            MotoPecasSeparadas.Preparar(moto, kind);
            (moto.GetComponent<MotoMontagem>() ?? moto.gameObject.AddComponent<MotoMontagem>()).Configurar(moto, kind);
            MotoDirecao.Aplicar(moto, kind);   // batente e cabos flexíveis desta moto (depois do perfil da oficina)
            KxAcabamentoMoto.Aplicar(moto.gameObject);   // materiais finais antes da rabeta e da pintura guardarem os originais
            moto.ConfigurarRua(kind);
            moto.ConfigurarCombustivel(kind);
            (moto.GetComponent<MotoPersonalizacao>() ?? moto.gameObject.AddComponent<MotoPersonalizacao>()).Configurar(moto, kind);
            moto.GetComponent<MotoMontagem>().Carregar();
        }

        public static string ModelCredit;

        /// <summary>A moto do jogador (a deste aparelho).</summary>
        public MotoController LocalMoto => moto;

        /// <summary>
        /// Moto de um amigo (modo online): o mesmo modelo, piloto, som, escapamento e faíscas,
        /// mas sem física, sem colisão e sem controles. A posição e o estado vêm pela rede.
        /// </summary>
        public MotoController BuildRemoteBike(int kind, out Rider rider, out Material paint, out Material headlight)
        {
            rider = null; paint = null; headlight = null;
            var root = new GameObject("MotoAmigo");
            var rb = root.AddComponent<Rigidbody>();
            var pivot = new GameObject("LeanPivot").transform;
            pivot.SetParent(root.transform, false);

            var m = root.AddComponent<MotoController>();
            m.remote = true;
            m.leanPivot = pivot;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.isKinematic = true;
            rb.detectCollisions = false;

            GameObject model = LoadModel(ref kind);
            Vector3 exhaustPos = new Vector3(0.18f, 0.28f, -0.1f);
            Vector3 exhaustDir = new Vector3(0.25f, -0.12f, -1f);
            if (model != null)
            {
                m.wheelVisuals = FitModel(model, pivot, m, ref exhaustPos, ref exhaustDir, false, kind);
                paint = MotoVisual.LastPaint;
                headlight = MotoVisual.LastHeadlight;
                rider = Rider.CreateRemote(pivot, m);
            }
            else m.wheelVisuals = BuildPlaceholderBike(pivot);
            SetLayer(root, 2);

            // som do motor do amigo: vem do lugar da moto dele (3D), mais baixo de longe
            var audioGo = new GameObject("SomMotor");
            audioGo.transform.SetParent(root.transform, false);
            audioGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            audioGo.AddComponent<AudioSource>();
            var engine = audioGo.AddComponent<EngineAudio>();
            engine.MakeSpatial(4f, 300f);
            m.engineAudio = engine;
            MotoSomVeiculo.Criar(m, root.transform);

            var exGo = new GameObject("Escapamento");
            exGo.transform.SetParent(pivot, false);
            exGo.transform.localPosition = exhaustPos;
            exGo.transform.localRotation = Quaternion.LookRotation(exhaustDir.normalized, Vector3.up);
            var ex = exGo.AddComponent<ExhaustFx>();
            ex.engineAudio = engine;
            m.exhaust = ex;
            ex.Encaixar(m,kind);

            var scGo = new GameObject("Faiscas");
            scGo.transform.SetParent(root.transform, false);
            var sc = scGo.AddComponent<ScrapeFx>();
            sc.engineAudio = engine;
            sc.moto = m;
            m.scrapeFx = sc;
            m.Configurar(MotoFisica.Para(kind));   // a moto do amigo soa e anda igual à real
            m.ComputeContactAngles();
            MotoPecasSeparadas.Preparar(m,kind);
            m.gameObject.AddComponent<MotoMontagem>().Configurar(m,kind);
            MotoDirecao.Aplicar(m, kind);
            KxAcabamentoMoto.Aplicar(m.gameObject);   // materiais finais antes da rabeta e da pintura guardarem os originais
            m.ConfigurarRua(kind);
            m.ConfigurarCombustivel(kind);
            m.gameObject.AddComponent<MotoPersonalizacao>().Configurar(m,kind);
            return m;
        }

        /// <param name="kind">Moto pedida; volta com a que foi carregada (sem a CG no projeto, vem a XJ6F).</param>
        static GameObject LoadModel(ref int kind)
        {
            kind = Mathf.Clamp(kind, 0, MotoPastas.Length - 1);
            var importado = MotoImportadaPG2.Modelo(kind);
            if (importado != null)
            {
                ModelCredit = importado.name + " · Projeto Grau 2";
                return importado;
            }
            var all = Resources.LoadAll<GameObject>(MotoPastas[kind]);
            if ((all == null || all.Length == 0) && kind != MotoXJ6F)
            {
                Debug.Log("[KxMotos] " + MotoNomes[kind] + " não encontrada em Assets/KxMotos/Resources/" + MotoPastas[kind] + ". Usando a XJ6F.");
                kind = MotoXJ6F;
                all = Resources.LoadAll<GameObject>(MotoPastas[kind]);
            }
            if (all == null || all.Length == 0) return null;
            ModelCredit = all[0].name;
            return all[0];
        }

        /// <summary>Medidas padrão (XJ6F) antes de encaixar um modelo: cada encaixe troca o que mede.</summary>
        static void DefaultGeometry(MotoController m)
        {
            m.steerPivot = null;
            m.steerAxis = new Vector3(0f, 0.9f, -0.42f);
            m.frontContactZ = 0.72f; m.rearContactZ = -0.72f;
            m.tireCrown = 0.07f;
            m.wheelRadius = 0.31f;
            m.wheelbase = 1.44f;
            m.tailPoint = new Vector3(0f, 0.84f, -0.99f);
            m.pegPoint = new Vector3(0.335f, 0.33f, -0.30f);
            m.barEnd = new Vector3(0.44f, 1.07f, 0.29f);
            m.engineSide = new Vector3(0.2f, 0.45f, 0.05f);
            m.riderHip = new Vector3(0f, 0.935f, -0.35f);
            m.riderPeg = new Vector3(0.29f, 0.345f, -0.30f);
            m.riderGrip = new Vector3(0.37f, 1.07f, 0.29f);
            m.riderGripLeft = m.gripAxisLeft = Vector3.zero;
            m.garupaHip = m.garupaPeg = m.garupaGrab = Vector3.zero;
            m.riderTailGrab = new Vector3(0.13f, 0.88f, -0.62f);
            m.gripAxis = Vector3.zero;
            m.maoManete = new Vector3(0.01f, 0.03f, 0.015f);   // CG 125 (manete colado na manopla)
            m.maos = null;                                      // cada encaixe põe a ficha das mãos da sua moto
        }

        /// <summary>Está trocando de moto agora (o menu mostra "carregando").</summary>
        public bool TrocandoMoto { get; private set; }

        /// <summary>
        /// Troca a moto do jogador sem reiniciar o jogo: a mesma física, controles, câmera, som e online;
        /// só o modelo, as medidas e o piloto são montados de novo. Use com o jogo pausado.
        /// </summary>
        public void TrocarMoto(int kind, System.Action pronto = null)
        {
            if (TrocandoMoto || moto == null) return;
            StartCoroutine(TrocarMotoRotina(kind, pronto));
        }

        System.Collections.IEnumerator TrocarMotoRotina(int kind, System.Action pronto)
        {
            TrocandoMoto = true;
            yield return null;   // deixa o menu mostrar "carregando" antes da pausa de montagem
            try { MontarMoto(kind); }
            catch (System.Exception e) { Debug.LogException(e); }
            TrocandoMoto = false;
            pronto?.Invoke();
        }

        void MontarMoto(int kind)
        {
            MotoEscolhida = kind;
            var root = moto.transform;
            var pivot = moto.leanPivot;
            Vector3 pos = root.position;
            float yaw = root.eulerAngles.y;

            // tira o modelo antigo e o piloto (montado, caído ou a pé); o escapamento só muda de lugar
            if (Rider.Instance != null) { Rider.Instance.gameObject.SetActive(false); Destroy(Rider.Instance.gameObject); }
            if (chase != null) chase.walker = null;
            Transform keep = moto.exhaust != null ? moto.exhaust.transform : null;
            var old = new List<GameObject>();
            foreach (Transform c in pivot) if (c != keep) old.Add(c.gameObject);
            KxAcabamentoMoto.Liberar(old);
            foreach (var g in old) { g.SetActive(false); Destroy(g); }

            // mede o modelo novo com a moto parada na origem
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            DefaultGeometry(moto);
            GameObject model = LoadModel(ref kind);
            MotoAtual = kind;
            MotoVisual.SetPaint(CorSalva(kind));
            Vector3 exhaustPos = new Vector3(0.18f, 0.28f, -0.1f);
            Vector3 exhaustDir = new Vector3(0.25f, -0.12f, -1f);
            if (model != null)
            {
                moto.wheelVisuals = FitModel(model, pivot, moto, ref exhaustPos, ref exhaustDir, true, kind);
                Rider.Create(pivot, moto);
            }
            else moto.wheelVisuals = BuildPlaceholderBike(pivot);
            if (keep != null)
            {
                keep.localPosition = exhaustPos;
                keep.localRotation = Quaternion.LookRotation(exhaustDir.normalized, Vector3.up);
                moto.exhaust.Encaixar(moto,kind);
            }
            SetLayer(root.gameObject, 2);
            moto.Configurar(MotoFisica.Para(kind));   // troca a física/som para a moto nova
            moto.ajusteRemap = RemapAjuste.Carregar(kind);   // o ajuste do remap dela
            moto.AplicarMods(MotoMods.Carregar(kind)); // e as peças da oficina dela
            moto.ComputeContactAngles();
            MotoPecasSeparadas.Preparar(moto, kind);
            (moto.GetComponent<MotoMontagem>() ?? moto.gameObject.AddComponent<MotoMontagem>()).Configurar(moto, kind);
            MotoDirecao.Aplicar(moto, kind);   // batente e cabos flexíveis desta moto (depois do perfil da oficina)
            KxAcabamentoMoto.Aplicar(moto.gameObject);   // materiais finais antes da rabeta e da pintura guardarem os originais
            moto.ConfigurarRua(kind);
            moto.ConfigurarCombustivel(kind);
            (moto.GetComponent<MotoPersonalizacao>() ?? moto.gameObject.AddComponent<MotoPersonalizacao>()).Configurar(moto, kind);
            moto.GetComponent<MotoMontagem>().Carregar();

            // de volta onde estava, em pé e parada
            moto.ResetTo(pos + Vector3.up * 0.1f, Quaternion.Euler(0f, yaw, 0f));
            // o piloto novo nasce montado: a moto sai do descanso (estava estacionada se ele tinha descido ou guardado)
            if (!moto.Guardada && moto.Parked) moto.SetParked(false);
            chase?.Snap();
            Resources.UnloadUnusedAssets();   // libera a memória da moto antiga
        }

        static void SetLayer(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayer(c.gameObject, layer);
        }

        static Bounds WorldBounds(GameObject go)
        {
            bool any = false;
            var b = new Bounds(go.transform.position, Vector3.one);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static Bounds BoundsOf(GameObject root, string contains, out bool found)
        {
            found = false;
            var b = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.gameObject.name.IndexOf(contains, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!found) { b = r.bounds; found = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static bool NameHas(Component c, string part) =>
            c.gameObject.name.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;

        /// <param name="kind">Moto carregada (a ficha dela diz como montar).</param>
        /// <summary>XJ6F: distância (m) da coluna de direção real ao eixo da roda dianteira, perpendicular à coluna.</summary>
        const float OffsetMesaXJ6F = 0.028f;

        static Transform[] FitModel(GameObject prefab, Transform pivot, MotoController moto, ref Vector3 exhaustPos, ref Vector3 exhaustDir, bool local = true, int kind = -1)
        {
            var inst = Instantiate(prefab, pivot);
            inst.name = "Modelo";
            moto.tipoModelo = kind;
            moto.modeloPG2 = false;
            if (prefab == MotoImportadaPG2.Modelo(kind))
            {
                inst.name = prefab.name;
                var eixos = MotoImportadaPG2.Encaixar(inst, moto, ref exhaustPos, ref exhaustDir);
                if (eixos != null)
                {
                    inst.name = "Modelo";
                    moto.modeloPG2 = true;
                    MotoVisual.LimparUltimosMateriais();
                    return eixos;
                }
                inst.SetActive(false);
                Destroy(inst);
                Debug.LogError("[KxMotos] Pontos de montagem inválidos em " + prefab.name);
                var originais = Resources.LoadAll<GameObject>(PastaDaMoto(kind));
                if (originais.Length == 0) return BuildPlaceholderBike(pivot);
                inst = Instantiate(originais[0], pivot);
                inst.name = "Modelo";
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var c in inst.GetComponentsInChildren<Camera>()) c.enabled = false;
            foreach (var l in inst.GetComponentsInChildren<Light>()) l.enabled = false;

            // Honda CG 125: encaixe próprio (frente com esqueleto, guidão virado e cavalete no modelo)
            if (MotoCG.IsCG(inst))
            {
                var cgWheels = MotoCG.Fit(inst, pivot, moto, ref exhaustPos, ref exhaustDir, local);
                if (cgWheels != null)
                {
                    // manoplas da CG: eixo real da borracha (guidão com recuo forte, medido no Blender) e as mãos
                    moto.gripAxis = new Vector3(0.765f, -0.179f, -0.620f);
                    moto.maos = MaosFicha.CG;
                    // A ficha da CG contém a boca e o eixo medidos no modelo já encaixado.
                    return cgWheels;
                }
            }

            // PCX, CB500X, Twister 300, S1000 RR: montadas pela ficha (MotoModelos)
            var ficha = Ficha(kind);
            if (ficha != null)
            {
                var w = MotoModelos.Fit(inst, ficha, pivot, moto, ref exhaustPos, ref exhaustDir, local);
                if (w != null)
                {
                    // Preserva a calibração da boca; o nó do silencioso costuma ficar na origem do modelo.
                    return w;
                }
            }

            moto.gripAxis = new Vector3(0.963f, -0.046f, -0.267f);   // XJ6F: manopla com recuo (medida no Blender)
            moto.maoManete = new Vector3(0.02f, 0.07f, 0.03f);
            moto.maos = MaosFicha.XJ6F;
            MotoVisual.BakeSkinnedMeshes(inst);
            MotoVisual.RemoveDuplicateParts(inst);
            MotoVisual.ApplyRealMaterials(inst, local);

            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            var b = WorldBounds(inst);
            if (b.size.x > b.size.z) inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

            // frente da moto: o farol tem que ficar na frente da lanterna
            var head = BoundsOf(inst, "headlight", out bool hasHead);
            var tail = BoundsOf(inst, "taillight", out bool hasTail);
            if (hasHead && hasTail && head.center.z < tail.center.z)
                inst.transform.localRotation *= Quaternion.Euler(0f, 180f, 0f);
            if (GirarModelo180) inst.transform.localRotation *= Quaternion.Euler(0f, 180f, 0f);

            b = WorldBounds(inst);
            inst.transform.localScale *= BikeLength / Mathf.Max(b.size.z, 0.001f);

            // apoia os dois pneus no chão (o ponto mais baixo de cada pneu em y = 0)
            b = WorldBounds(inst);
            float groundY = b.min.y;
            var tf = BoundsOf(inst, "pneu [wheel_lf]", out bool hasTf);
            var tr = BoundsOf(inst, "pneu [wheel_lr]", out bool hasTr);
            if (hasTf && hasTr) groundY = Mathf.Min(tf.min.y, tr.min.y);
            inst.transform.position += new Vector3(pivot.position.x - b.center.x, pivot.position.y - groundY, pivot.position.z - b.center.z);

            // rodas girando: cria um eixo no centro de cada roda
            Transform frontAxle = null, rearAxle = null;
            foreach (var tag in new[] { "wheel_lf", "wheel_lr" })
            {
                var wb = BoundsOf(inst, "pneu [" + tag, out bool hasP);
                if (!hasP) wb = BoundsOf(inst, tag, out hasP);
                if (!hasP) continue;
                var axle = new GameObject("Eixo_" + tag).transform;
                axle.SetPositionAndRotation(wb.center, pivot.rotation);
                axle.SetParent(inst.transform, true);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    if (r.enabled && NameHas(r, tag)) r.transform.SetParent(axle, true);
                if (tag == "wheel_lf") frontAxle = axle; else rearAxle = axle;

                // onde o pneu toca o chão e o raio do perfil dele
                float z = pivot.InverseTransformPoint(wb.center).z;
                if (tag == "wheel_lf") moto.frontContactZ = z; else moto.rearContactZ = z;
                moto.tireCrown = Mathf.Clamp(wb.size.x * 0.5f, 0.04f, 0.1f);
                if (tag == "wheel_lr") moto.wheelRadius = Mathf.Clamp(wb.size.y * 0.5f, 0.25f, 0.4f);
            }

            // direção: garfo, guidão, manoplas e roda da frente giram em volta da coluna de direção
            if (frontAxle != null)
            {
                var clamp = BoundsOf(inst, "forks_front", out bool hasClamp);
                Vector3 axleP = pivot.InverseTransformPoint(frontAxle.position);
                Vector3 axis = hasClamp ? pivot.InverseTransformPoint(clamp.center) - axleP : new Vector3(0f, 0.9f, -0.42f);
                axis.x = 0f;
                float rake = Vector3.Angle(Vector3.up, axis);
                if (axis.y <= 0f || rake < 18f || rake > 34f) axis = new Vector3(0f, Mathf.Cos(25f * Mathf.Deg2Rad), -Mathf.Sin(25f * Mathf.Deg2Rad));

                var steer = new GameObject("Direcao").transform;
                steer.SetParent(pivot, false);
                // a coluna real não passa pelo eixo da roda: o eixo fica à frente dela (offset da mesa).
                // Medido na caixa de direção do quadro da XJ6F (Blender, kx_direcao_unity.py): 0,028 m
                // perpendicular ao eixo de direção, para trás. Girar no eixo da roda fazia a mesa varrer a caixa.
                steer.localPosition = axleP - Vector3.Cross(Vector3.right, axis.normalized) * OffsetMesaXJ6F;
                steer.localRotation = Quaternion.identity;
                var parts = new List<Renderer>();
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.transform.IsChildOf(frontAxle)) continue;
                    if (NameHas(r, "forks_front") || NameHas(r, "forks_l") || NameHas(r, "manopla") ||
                        NameHas(r, "mudguard") || NameHas(r, "handlebar") || NameHas(r, "hbgrip"))
                        parts.Add(r);
                }
                foreach (var r in parts) r.transform.SetParent(steer, true);
                frontAxle.SetParent(steer, true);
                moto.steerPivot = steer;
                moto.steerAxis = axis.normalized;
            }

            // ponteira do escapamento: a boca real do cano (parte mais traseira do silencioso)
            // XJ6: centro da saída lateral, conferido no modelo normalizado.
            exhaustPos=new Vector3(.1442f,.2871f,-.4225f);
            exhaustDir=new Vector3(.33f,.0471f,-.9428f).normalized;

            // ponta da rabeta (lanterna): é ela que encosta no asfalto no grau alto
            var tl = BoundsOf(inst, "taillight", out bool hasTl);
            if (hasTl)
            {
                Vector3 lo = pivot.InverseTransformPoint(tl.min), hi = pivot.InverseTransformPoint(tl.max);
                var tp = new Vector3(0f, Mathf.Min(lo.y, hi.y), Mathf.Min(lo.z, hi.z));
                if (tp.y > 0.5f && tp.y < 1.1f && tp.z < -0.7f && tp.z > -1.3f) moto.tailPoint = tp;
            }

            // balança da XJ6F (medida no Blender, kx_balanca.py): braço + para-lama colado, pinça,
            // corrente e adesivos pivotam no quadro; o pneu, o aro e o disco giram no eixo
            if (rearAxle != null)
                moto.MontarBalanca(pivot, rearAxle, inst.transform, new[] { "fazer600_mgrd_r1_ng*", "Corrente*", "Yamalube*" },
                                   new Vector3(0f, 0.442f, 1.923f), hasTr ? tr.size.y * 0.5f : moto.wheelRadius);

            var wheels = new List<Transform>();
            if (frontAxle != null) wheels.Add(frontAxle);
            if (rearAxle != null) wheels.Add(rearAxle);
            return wheels.Count > 0 ? wheels.ToArray() : null;
        }

        static Transform[] BuildPlaceholderBike(Transform pivot)
        {
            var paint = Mat(new Color(0.05f, 0.2f, 0.65f), 0.8f, 0.3f);
            var black = Mat(new Color(0.04f, 0.04f, 0.04f), 0.4f);
            var metal = Mat(new Color(0.7f, 0.7f, 0.72f), 0.85f, 1f);

            void Part(PrimitiveType t, Vector3 pos, Vector3 scale, Vector3 rot, Material m, Transform parent = null)
            {
                var g = GameObject.CreatePrimitive(t);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(parent ?? pivot, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                g.transform.localRotation = Quaternion.Euler(rot);
                g.GetComponent<Renderer>().sharedMaterial = m;
            }

            Transform Wheel(float z)
            {
                var w = new GameObject("Roda").transform;
                w.SetParent(pivot, false);
                w.localPosition = new Vector3(0f, 0.31f, z);
                Part(PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.62f, 0.06f, 0.62f), new Vector3(0, 0, 90), black, w);
                Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.5f, 0.05f), Vector3.zero, metal, w);
                Part(PrimitiveType.Cube, Vector3.zero, new Vector3(0.13f, 0.05f, 0.5f), Vector3.zero, metal, w);
                return w;
            }

            var front = Wheel(0.72f);
            var rear = Wheel(-0.72f);
            Part(PrimitiveType.Cube, new Vector3(0, 0.55f, 0f), new Vector3(0.25f, 0.35f, 1.1f), Vector3.zero, metal);       // motor/quadro
            Part(PrimitiveType.Cube, new Vector3(0, 0.95f, 0.2f), new Vector3(0.38f, 0.25f, 0.55f), new Vector3(-8, 0, 0), paint); // tanque
            Part(PrimitiveType.Cube, new Vector3(0, 0.92f, -0.4f), new Vector3(0.28f, 0.1f, 0.6f), new Vector3(6, 0, 0), black);   // banco
            Part(PrimitiveType.Cube, new Vector3(0, 1.05f, 0.6f), new Vector3(0.5f, 0.35f, 0.25f), new Vector3(-30, 0, 0), paint); // carenagem
            Part(PrimitiveType.Cylinder, new Vector3(0, 0.7f, 0.68f), new Vector3(0.06f, 0.4f, 0.06f), new Vector3(-25, 0, 0), metal); // garfo
            Part(PrimitiveType.Cylinder, new Vector3(0, 1.08f, 0.5f), new Vector3(0.04f, 0.36f, 0.04f), new Vector3(0, 0, 90), black); // guidão
            Part(PrimitiveType.Cylinder, new Vector3(0.18f, 0.28f, -0.05f), new Vector3(0.12f, 0.12f, 0.12f), new Vector3(90, 0, 0), metal); // ponteira
            return new[] { front, rear };
        }

        public void ResetBikeToTrack()
        {
            if (moto.Guardada) return;   // guardada na garagem: só sai puxando lá (KxGaragem.cs)
            ResetBikeToTrack(NearestTrackIndex(moto.transform.position));
        }

        void ResetBikeToTrack(int i)
        {
            Vector3 p = track[i];
            Vector3 dir = roadDirs.Count == track.Count ? roadDirs[i] : (track[(i + 3) % track.Count] - p).normalized;
            Rider.Instance?.ForceRide();   // voltar para a rua coloca o piloto de volta na moto
            moto.ResetTo(p + Vector3.up * 0.1f, Quaternion.LookRotation(dir, Vector3.up));
            chase?.Snap();
        }

        int NearestTrackIndex(Vector3 pos)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < track.Count; i++)
            {
                float d = (track[i] - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        // ---------------------------------------------------------------- câmera
        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            chase = cam.gameObject.AddComponent<ChaseCamera>();
            chase.moto = moto;
            moto.exhaust.chaseCamera = chase;
        }

        // ---------------------------------------------------------------- painel e botões
        void BuildUI()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            var canvasGo = new GameObject("HUD");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Expand: a tela nunca fica menor que 1920x1080 "unidades" (cabe em iPhone comprido, iPad 4:3 e PC)
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasGo.AddComponent<GraphicRaycaster>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // botões da tela (joystick, pedais, grau, garupa...) só no celular; no PC é teclado/mouse/controle
            bool touch = Plataforma.Toque;

            var hud = canvasGo.AddComponent<Hud>();
            if (ModoCidade && CityBuilder.MapTexture != null)
                hud.Init(canvasGo.transform, font, moto, CityBuilder.MapTexture, CityBuilder.MapCenter, CityBuilder.MapSize, touch);
            else
                hud.Init(canvasGo.transform, font, moto, null, Vector2.zero, 1f, touch);
        }

        static RectTransform MakeRect(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Rect", typeof(RectTransform), typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        static Text MakeText(Transform parent, Font font, string s, int size, Vector2 anchor, Vector2 pos, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Shadow));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(400f, size * 1.3f);
            var t = go.GetComponent<Text>();
            t.font = font; t.text = s; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static TouchButton MakeButton(Transform parent, Font font, string label, Vector2 anchor, Vector2 pos, float size = 190f)
        {
            var rt = MakeRect(parent, anchor, pos, new Vector2(size, size), new Color(1f, 1f, 1f, 0.18f));
            var t = MakeText(rt, font, label, Mathf.RoundToInt(size * 0.28f), new Vector2(0.5f, 0.5f), Vector2.zero, TextAnchor.MiddleCenter);
            t.rectTransform.sizeDelta = new Vector2(size, size);
            return rt.gameObject.AddComponent<TouchButton>();
        }
    }
}
