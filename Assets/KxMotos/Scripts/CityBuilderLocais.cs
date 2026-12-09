using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Garagens (puxar e guardar a moto) e oficinas (peças e preparação) na cidade.
    /// Ficam em cantos de quarteirões de prédios, com a porta virada para a rua. Uma garagem fica bem
    /// ao lado de onde o jogador nasce, e uma oficina no quarteirão vizinho; as outras se espalham pela
    /// cidade. A posição sai sempre igual (não usa o sorteio da cidade), então no online o amigo vê
    /// as mesmas garagens e oficinas nos mesmos lugares.
    /// </summary>
    public static partial class CityBuilder
    {
        const int GaragensExtras = 3, OficinasExtras = 3;

        struct BlocoPredios { public Transform blk; public int bx, bz; public bool downtown; }
        static readonly List<BlocoPredios> blocosPredios = new List<BlocoPredios>();
        static Material matGaragem, matOficina, matPiso, matVermelho, matPneu, matFaixaAzul, matFaixaLaranja;

        static void BeginLocais()
        {
            blocosPredios.Clear();
            Locais.Todos.Clear();
        }

        // quarteirões do centro ao lado da rua onde o jogador nasce (a rua leste-oeste do meio, z = 0)
        static int SpawnBx => N / 2;          // quarteirão a leste da Av. Brasil: garagem
        static int SpawnBz => N / 2 - 1;      // logo ao sul da Av. Getúlio Vargas
        static int OficinaBx => N / 2 - 1;    // quarteirão a oeste: oficina

        /// <summary>Canto do quarteirão que fica sem prédio (0-3, como no BuildTowers), ou -1.</summary>
        static int QuadranteLivre(int bx, int bz)
        {
            if (bz != SpawnBz) return -1;
            if (bx == SpawnBx) return 2;        // canto noroeste: de frente para a rua do spawn, perto da avenida
            if (bx == OficinaBx) return 3;      // canto nordeste: do outro lado da avenida
            return -1;
        }

        static void AnotarPredios(Transform blk, int bx, int bz, bool downtown) =>
            blocosPredios.Add(new BlocoPredios { blk = blk, bx = bx, bz = bz, downtown = downtown });

        static void MateriaisLocais()
        {
            if (matGaragem != null) return;
            matGaragem = KxGame.PbrMat("reboco", new Vector2(3f, 2f), new Color(0.86f, 0.9f, 0.95f)) ?? KxGame.Mat(new Color(0.86f, 0.9f, 0.95f));
            matOficina = KxGame.PbrMat("reboco", new Vector2(3f, 2f), new Color(0.95f, 0.86f, 0.72f)) ?? KxGame.Mat(new Color(0.95f, 0.86f, 0.72f));
            matPiso = KxGame.Mat(new Color(0.42f, 0.43f, 0.45f), 0.35f);
            matVermelho = KxGame.Mat(new Color(0.65f, 0.06f, 0.05f), 0.5f, 0.2f);
            matPneu = KxGame.Mat(new Color(0.05f, 0.05f, 0.055f), 0.15f);
            matFaixaAzul = KxGame.Mat(new Color(0.08f, 0.38f, 0.95f), 0.4f);
            matFaixaLaranja = KxGame.Mat(new Color(0.98f, 0.45f, 0.05f), 0.4f);
        }

        /// <summary>Monta as garagens e oficinas e põe o ponto de nascer na rua em frente à primeira garagem.</summary>
        static void BuildLocais(List<Vector3> roadPoints, List<Vector3> roadDirs)
        {
            MateriaisLocais();
            float inner = Block / 2f - Walk, q = inner / 2f;
            Locais.Local primeira = null;
            var usados = new List<Vector3>();

            // 1) ao lado de onde nasce
            foreach (var b in blocosPredios)
            {
                if (b.bz != SpawnBz) continue;
                if (b.bx == SpawnBx) { primeira = Predio(b.blk, -q, false); usados.Add(primeira.centro); }
                else if (b.bx == OficinaBx) usados.Add(Predio(b.blk, q, true).centro);
            }

            // 2) espalhadas: em quarteirões de prédios fora do centro (o canto nordeste deles é sempre livre),
            //    sempre o mais longe possível das que já existem, alternando garagem e oficina
            var livres = new List<BlocoPredios>();
            foreach (var b in blocosPredios) if (!b.downtown) livres.Add(b);
            int faltaG = GaragensExtras, faltaO = OficinasExtras;
            bool vezOficina = false;
            while ((faltaG > 0 || faltaO > 0) && livres.Count > 0)
            {
                int best = -1; float bestD = -1f;
                for (int i = 0; i < livres.Count; i++)
                {
                    Vector3 c = livres[i].blk.position;
                    float dmin = float.MaxValue;
                    foreach (var u in usados) dmin = Mathf.Min(dmin, (u - c).sqrMagnitude);
                    if (usados.Count == 0) dmin = 0f;
                    if (dmin > bestD) { bestD = dmin; best = i; }
                }
                bool oficina = faltaG <= 0 || (vezOficina && faltaO > 0);
                var l = Predio(livres[best].blk, q, oficina);
                usados.Add(l.centro);
                livres.RemoveAt(best);
                if (oficina) faltaO--; else faltaG--;
                vezOficina = !vezOficina;
            }

            // 3) nasce na rua, logo antes da porta da garagem (faixa da direita, indo para leste)
            if (primeira != null)
            {
                float line = -Half + (N / 2) * Pitch;
                roadPoints.Insert(0, new Vector3(primeira.porta.x - 6f, 0.05f, line - 3.5f));
                roadDirs.Insert(0, Vector3.right);
            }
        }

        /// <summary>
        /// Um galpão no canto do quarteirão (cx: centro do canto em x; o fundo do lote fica em z), com a porta
        /// de enrolar aberta para a rua (+z local do quarteirão).
        /// </summary>
        static Locais.Local Predio(Transform blk, float cx, bool oficina)
        {
            float inner = Block / 2f - Walk;
            float W = oficina ? 14f : 12f, D = oficina ? 13f : 11f, H = oficina ? 5.6f : 4.8f;
            float doorW = oficina ? 9f : 7f, doorH = 3.6f, t = 0.3f;
            float front = inner - 0.6f;
            var root = new GameObject(oficina ? "Oficina" : "Garagem").transform;
            root.SetParent(blk, false);
            root.localPosition = new Vector3(cx, Curb, front - D / 2f);
            Material wall = oficina ? matOficina : matGaragem;
            Material faixa = oficina ? matFaixaLaranja : matFaixaAzul;

            // paredes, laje e frente com a porta
            Box(root, new Vector3(-W / 2f + t / 2f, H / 2f, 0f), new Vector3(t, H, D), wall);
            Box(root, new Vector3(W / 2f - t / 2f, H / 2f, 0f), new Vector3(t, H, D), wall);
            Box(root, new Vector3(0f, H / 2f, -D / 2f + t / 2f), new Vector3(W, H, t), wall);
            Box(root, new Vector3(0f, H + 0.15f, 0f), new Vector3(W + 0.6f, 0.3f, D + 0.6f), metalDark);
            float side = (W - doorW) / 2f;
            Box(root, new Vector3(-W / 2f + side / 2f, H / 2f, D / 2f - t / 2f), new Vector3(side, H, t), wall);
            Box(root, new Vector3(W / 2f - side / 2f, H / 2f, D / 2f - t / 2f), new Vector3(side, H, t), wall);
            Box(root, new Vector3(0f, doorH + (H - doorH) / 2f, D / 2f - t / 2f), new Vector3(doorW, H - doorH, t), wall);
            // porta de enrolar recolhida (o rolo fica em cima, por dentro) e trilhos dos lados
            Cyl(root, new Vector3(0f, doorH - 0.25f, D / 2f - 0.55f), new Vector3(0.5f, doorW / 2f, 0.5f), new Vector3(0f, 0f, 90f), metalDark);
            Box(root, new Vector3(-doorW / 2f + 0.05f, doorH / 2f, D / 2f - 0.35f), new Vector3(0.1f, doorH, 0.12f), poleMat, false);
            Box(root, new Vector3(doorW / 2f - 0.05f, doorH / 2f, D / 2f - 0.35f), new Vector3(0.1f, doorH, 0.12f), poleMat, false);
            // faixa colorida na fachada (azul: garagem · laranja: oficina) e placa com o nome
            Box(root, new Vector3(0f, H - 0.3f, D / 2f + 0.03f), new Vector3(W, 0.4f, 0.06f), faixa, false);
            Placa(root, new Vector3(0f, doorH + (H - doorH - 0.5f) / 2f, D / 2f + 0.07f), oficina ? "OFICINA" : "GARAGEM", doorW);
            // piso de cimento e luz no teto
            Box(root, new Vector3(0f, 0.012f, 0f), new Vector3(W - 0.6f, 0.02f, D - 0.6f), matPiso, false);
            Box(root, new Vector3(0f, H - 0.08f, 0f), new Vector3(W * 0.5f, 0.08f, 0.35f), lampMat, false);
            Box(root, new Vector3(0f, H - 0.08f, -D / 4f), new Vector3(W * 0.5f, 0.08f, 0.35f), lampMat, false);

            if (oficina) MoveisOficina(root, W, D);
            else MoveisGaragem(root, W, D);

            CityMap.AddBox(root, Vector3.zero, new Vector3(W, 0f, D), CityMap.Kind.Tower, H);
            CityMap.AddPlace(root.position, oficina ? "OFICINA" : "GARAGEM", false);

            var l = new Locais.Local
            {
                tipo = oficina ? Locais.Tipo.Oficina : Locais.Tipo.Garagem,
                centro = root.position,
                porta = root.TransformPoint(new Vector3(0f, 0f, D / 2f + 1.6f)),
                saida = root.TransformPoint(new Vector3(0f, 0f, D / 2f - 2.4f)),
                dentro = root.TransformPoint(new Vector3(0f, 0f, -D / 2f + 3f)),
                yaw = root.eulerAngles.y,
            };
            l.nome = (oficina ? "Oficina" : "Garagem") + " · " + CityMap.StreetAt(l.porta + root.forward * 4f);
            Locais.Todos.Add(l);
            return l;
        }

        static void MoveisGaragem(Transform root, float W, float D)
        {
            // vagas pintadas no chão
            for (int i = -1; i <= 1; i++)
                Box(root, new Vector3(i * 2.6f, 0.026f, -0.5f), new Vector3(0.1f, 0.01f, D - 3.5f), yellowPaint, false);
            // estante no fundo com caixas e um pneu
            Box(root, new Vector3(-W / 2f + 2.2f, 1.1f, -D / 2f + 0.65f), new Vector3(3.6f, 2.2f, 0.7f), metalDark);
            Box(root, new Vector3(-W / 2f + 1.5f, 1.65f, -D / 2f + 0.65f), new Vector3(0.8f, 0.5f, 0.55f), doorWood, false);
            Box(root, new Vector3(-W / 2f + 2.6f, 0.65f, -D / 2f + 0.65f), new Vector3(1.0f, 0.45f, 0.55f), doorWood, false);
            Cyl(root, new Vector3(W / 2f - 0.9f, 0.32f, -D / 2f + 1.0f), new Vector3(0.62f, 0.12f, 0.62f), Vector3.zero, matPneu);
            Cyl(root, new Vector3(W / 2f - 0.9f, 0.56f, -D / 2f + 1.0f), new Vector3(0.62f, 0.12f, 0.62f), Vector3.zero, matPneu);
        }

        static void MoveisOficina(Transform root, float W, float D)
        {
            // bancada com morsa no lado esquerdo
            Box(root, new Vector3(-W / 2f + 0.75f, 0.92f, -1f), new Vector3(1.1f, 0.08f, 4.5f), doorWood);
            Box(root, new Vector3(-W / 2f + 0.75f, 0.45f, -1f), new Vector3(1.0f, 0.9f, 4.3f), metalDark);
            Box(root, new Vector3(-W / 2f + 0.8f, 1.08f, -2.4f), new Vector3(0.25f, 0.25f, 0.35f), poleMat, false);
            // painel de ferramentas na parede do fundo
            Box(root, new Vector3(-1.5f, 2.0f, -D / 2f + 0.33f), new Vector3(4.5f, 1.6f, 0.06f), matPiso, false);
            for (int i = 0; i < 7; i++)
                Box(root, new Vector3(-3.3f + i * 0.6f, 2.0f + (i % 2) * 0.35f, -D / 2f + 0.38f), new Vector3(0.08f, 0.5f, 0.05f), i % 3 == 0 ? matVermelho : poleMat, false);
            // elevador de moto no meio (plataforma baixa com rampa)
            Box(root, new Vector3(1.5f, 0.25f, -1.5f), new Vector3(0.9f, 0.5f, 2.6f), matVermelho, false);
            Box(root, new Vector3(1.5f, 0.12f, 0.35f), new Vector3(0.9f, 0.08f, 1.2f), poleMat, false).transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            // pilhas de pneus, tambores de óleo e compressor
            for (int s = 0; s < 2; s++)
                for (int k = 0; k < 4; k++)
                    Cyl(root, new Vector3(W / 2f - 0.9f, 0.13f + k * 0.25f, -D / 2f + 1.0f + s * 1.4f), new Vector3(0.66f, 0.12f, 0.66f), Vector3.zero, matPneu);
            Cyl(root, new Vector3(W / 2f - 0.8f, 0.45f, 1.2f), new Vector3(0.6f, 0.45f, 0.6f), Vector3.zero, matVermelho);
            Cyl(root, new Vector3(W / 2f - 0.8f, 0.45f, 2.0f), new Vector3(0.6f, 0.45f, 0.6f), Vector3.zero, matFaixaAzul);
            Box(root, new Vector3(-W / 2f + 0.8f, 0.45f, 2.2f), new Vector3(0.6f, 0.9f, 1.0f), matFaixaLaranja);
        }

        static GameObject Cyl(Transform parent, Vector3 localPos, Vector3 scale, Vector3 euler, Material m, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(euler);
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>Placa com letras (canvas no mundo: o mesmo shader da interface, que sempre vai para o build).</summary>
        static void Placa(Transform parent, Vector3 localPos, string texto, float largura)
        {
            var go = new GameObject("Placa", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localPosition = localPos;
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);   // a frente do canvas olha para quem está na rua
            rt.sizeDelta = new Vector2(largura * 100f, 70f);
            rt.localScale = Vector3.one * 0.01f;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var font = Resources.Load<Font>("Fonts/Rajdhani-Bold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tgo = new GameObject("Texto", typeof(RectTransform));
            var trt = (RectTransform)tgo.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var tx = tgo.AddComponent<Text>();
            tx.font = font;
            tx.text = texto;
            tx.fontSize = 64;
            tx.alignment = TextAnchor.MiddleCenter;
            tx.color = new Color(0.08f, 0.1f, 0.14f);
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            tx.verticalOverflow = VerticalWrapMode.Overflow;
            tx.raycastTarget = false;
        }
    }

    /// <summary>
    /// Garagens, oficinas e remap: os da cidade (montados pelo CityBuilder) ou os marcados à mão num
    /// mapa importado (LocaisMapa.cs). Oficina e remap de carro ficam reservados ("em breve").
    /// </summary>
    public static class Locais
    {
        public enum Tipo { Garagem, Oficina, Remap, OficinaCarro, RemapCarro, Posto }

        public class Local
        {
            public Tipo tipo;
            public string nome;
            public bool noMapa = true;
            public Vector3? marcadorMapa;
            public Vector3 PontoMapa => marcadorMapa ?? centro;
            public Vector3 centro;   // meio do galpão
            public Vector3 porta;    // na calçada, em frente à porta
            public Vector3 saida;    // onde a moto aparece ao ser puxada (dentro, de frente para a rua)
            public Vector3 dentro;   // onde a moto fica guardada
            public float yaw;        // a porta olha para cá (graus)
            public float raio;       // > 0: raio do aviso só deste local (pontos marcados perto uns dos outros)

            /// <summary>Lugar de carro: ainda não tem carro no jogo, só o ponto reservado.</summary>
            public bool EmBreve => tipo == Tipo.OficinaCarro || tipo == Tipo.RemapCarro;
        }

        public static readonly List<Local> Todos = new List<Local>();

        /// <summary>Distância (no chão) de um ponto até o local: conta a calçada em frente e o galpão inteiro.</summary>
        public static float Distancia(Local l, Vector3 p)
        {
            Vector2 a = new Vector2(l.porta.x, l.porta.z), b = new Vector2(l.dentro.x, l.dentro.z), x = new Vector2(p.x, p.z);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(x - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
            return Vector2.Distance(x, a + ab * t);
        }

        /// <summary>Local mais perto do ponto (até raio metros), ou null.</summary>
        public static Local Perto(Vector3 p, float raio)
        {
            Local best = null; float bd = raio;
            foreach (var l in Todos)
            {
                float d = Distancia(l, p);
                if (d <= bd && (l.raio <= 0f || d <= l.raio)) { bd = d; best = l; }
            }
            return best;
        }

        /// <summary>Tem algum local deste tipo no mapa atual?</summary>
        public static bool Existe(Tipo t)
        {
            foreach (var l in Todos) if (l.tipo == t) return true;
            return false;
        }
    }
}
