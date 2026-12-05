using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Mapa da cidade no estilo de aplicativo de mapa: o CityBuilder anota tudo o que monta (casas, muros,
    /// piscinas, prédios, praças, árvores...) e aqui isso vira uma imagem desenhada com bordas suaves.
    /// Também tem os nomes das ruas, a rua onde o jogador está e a rota pelas ruas até um destino (GPS).
    /// </summary>
    public static class CityMap
    {
        public enum Kind { Sidewalk, Lot, Paved, ParkLawn, Path, Pool, Fountain, FountainWater, Wall, House, Tower, Tree, Shrub }

        struct RectF { public float x0, z0, x1, z1, h; public Kind k; }
        struct CircleF { public float x, z, r; public Kind k; }

        static readonly List<RectF> rects = new List<RectF>();
        static readonly List<CircleF> circles = new List<CircleF>();

        // grade de ruas (mesma do CityBuilder)
        static int N;
        static float Half, Pitch, Street, Block;
        public static bool HasGrid => N > 0;

        /// <summary>Nomes e pontos de referência (praças, centro) para o mapa grande.</summary>
        public struct Place { public Vector2 pos; public string name; public bool big; }
        public static readonly List<Place> Places = new List<Place>();

        // ruas no sentido norte-sul (x fixo, de oeste para leste) e leste-oeste (z fixo, de sul para norte)
        static readonly string[] NamesX =
        {
            "Av. Marginal Oeste", "Rua das Palmeiras", "Rua Tiradentes", "Rua XV de Novembro", "Av. Brasil",
            "Rua Sete de Setembro", "Rua Santos Dumont", "Rua das Acácias", "Av. Marginal Leste",
        };
        static readonly string[] NamesZ =
        {
            "Av. Marginal Sul", "Rua Bahia", "Rua Paraná", "Rua Minas Gerais", "Av. Getúlio Vargas",
            "Rua Pernambuco", "Rua Goiás", "Rua Amazonas", "Av. Marginal Norte",
        };
        static readonly string[] ParkNames =
        {
            "Praça da Matriz", "Praça da Liberdade", "Praça das Flores", "Praça do Coreto", "Praça São Pedro",
            "Praça dos Pássaros", "Praça da Paz", "Praça das Águas", "Praça do Sol", "Praça da Estação",
            "Praça Santa Rita", "Praça do Ipê",
        };
        static int parkCount;

        // ------------------------------------------------------------------ anotações do CityBuilder
        public static void Begin(int n, float half, float pitch, float street, float block)
        {
            rects.Clear(); circles.Clear(); Places.Clear();
            N = n; Half = half; Pitch = pitch; Street = street; Block = block;
            parkCount = 0;
        }

        public static void AddRect(float x0, float z0, float x1, float z1, Kind k, float h = 0f)
        {
            rects.Add(new RectF { x0 = Mathf.Min(x0, x1), z0 = Mathf.Min(z0, z1), x1 = Mathf.Max(x0, x1), z1 = Mathf.Max(z0, z1), k = k, h = h });
        }

        /// <summary>Caixa no espaço local de t (como o CityBuilder.Box): anota a "pegada" dela no chão.</summary>
        public static void AddBox(Transform t, Vector3 localCenter, Vector3 size, Kind k, float h = 0f)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var c = localCenter + new Vector3((i & 1) == 0 ? -size.x / 2f : size.x / 2f, 0f, (i & 2) == 0 ? -size.z / 2f : size.z / 2f);
                var w = t.TransformPoint(c);
                x0 = Mathf.Min(x0, w.x); z0 = Mathf.Min(z0, w.z); x1 = Mathf.Max(x1, w.x); z1 = Mathf.Max(z1, w.z);
            }
            AddRect(x0, z0, x1, z1, k, h);
        }

        public static void AddBounds(Bounds b, Kind k, float h = 0f) => AddRect(b.min.x, b.min.z, b.max.x, b.max.z, k, h);

        public static void AddCircle(Vector3 worldPos, float r, Kind k) => circles.Add(new CircleF { x = worldPos.x, z = worldPos.z, r = r, k = k });

        public static void AddPark(Vector3 center)
        {
            string n = ParkNames[parkCount % ParkNames.Length];
            parkCount++;
            Places.Add(new Place { pos = new Vector2(center.x, center.z), name = n });
        }

        public static void AddPlace(Vector3 center, string name, bool big) =>
            Places.Add(new Place { pos = new Vector2(center.x, center.z), name = name, big = big });

        // ------------------------------------------------------------------ cores (vista aérea ilustrada, sol da tarde vindo do noroeste)
        static readonly Color32 CForest = new Color32(38, 74, 40, 255);           // chão da mata fechada
        static readonly Color32[] CForestCrowns =
        {
            new Color32(56, 108, 48, 255), new Color32(66, 122, 54, 255), new Color32(48, 96, 44, 255),
            new Color32(80, 132, 58, 255), new Color32(44, 90, 50, 255), new Color32(94, 140, 62, 255),
        };
        static readonly Color32[] CTreeCrowns =
        {
            new Color32(70, 138, 56, 255), new Color32(88, 154, 64, 255), new Color32(60, 122, 52, 255),
            new Color32(104, 162, 70, 255), new Color32(78, 146, 74, 255),
        };
        static readonly Color32 CIpeAmarelo = new Color32(232, 190, 46, 255);
        static readonly Color32 CIpeRoxo = new Color32(196, 102, 172, 255);
        static readonly Color32 CAsphalt = new Color32(64, 69, 78, 255);
        static readonly Color32 CAsphaltAv = new Color32(52, 56, 64, 255);
        static readonly Color32 CRoadOuter = new Color32(132, 118, 92, 255);       // terra batida na beira da cidade
        static readonly Color32 CWhiteLine = new Color32(238, 240, 236, 255);
        static readonly Color32 CYellowLine = new Color32(248, 194, 44, 255);
        static readonly Color32 CSidewalk = new Color32(206, 198, 184, 255);
        static readonly Color32 CCurb = new Color32(238, 234, 226, 255);
        static readonly Color32 CLawn = new Color32(104, 160, 68, 255);
        static readonly Color32 CHedge = new Color32(56, 106, 44, 255);
        static readonly Color32 CPaved = new Color32(182, 175, 162, 255);
        static readonly Color32 CPark = new Color32(92, 170, 62, 255);
        static readonly Color32 CPath = new Color32(230, 204, 150, 255);
        static readonly Color32 CPathEdge = new Color32(186, 160, 114, 255);
        static readonly Color32 CStone = new Color32(216, 208, 192, 255);
        static readonly Color32 CPool = new Color32(50, 200, 232, 255);
        static readonly Color32 CPoolDeep = new Color32(18, 132, 196, 255);
        static readonly Color32 CPoolEdge = new Color32(246, 244, 238, 255);
        static readonly Color32 CWall = new Color32(238, 230, 214, 255);
        // telhados: muita telha de barro (como no Brasil), alguns de fibrocimento, ardósia e metal colorido
        static readonly Color32[] CRoofs =
        {
            new Color32(200, 96, 58, 255), new Color32(216, 122, 72, 255), new Color32(180, 74, 50, 255),
            new Color32(158, 90, 64, 255), new Color32(208, 136, 94, 255), new Color32(102, 108, 120, 255),
            new Color32(192, 196, 200, 255), new Color32(78, 118, 162, 255), new Color32(100, 140, 94, 255),
        };
        static readonly int[] RoofWeights = { 6, 5, 4, 2, 3, 2, 2, 1, 1 };
        static readonly Color32 CTowerParapet = new Color32(190, 194, 202, 255);
        static readonly Color32[] CTowerRoofs =
        {
            new Color32(92, 100, 116, 255), new Color32(108, 100, 94, 255), new Color32(76, 98, 118, 255), new Color32(124, 128, 134, 255),
        };
        static readonly Color32 CRoofUnit = new Color32(216, 220, 226, 255);
        static readonly Color32 CHeli = new Color32(62, 66, 74, 255);
        static readonly Color32 CSolar = new Color32(38, 64, 118, 255);

        /// <summary>Cor do fundo em volta do mapa (mata), para a interface combinar com a imagem.</summary>
        public static Color ForestColor => CForest;

        /// <summary>Cores da legenda do mapa grande (as mesmas da imagem).</summary>
        public static readonly (string nome, Color cor)[] Legend =
        {
            ("Casas", (Color)CRoofs[0]), ("Prédios", (Color)CTowerRoofs[0]), ("Praças", (Color)CPark),
            ("Piscinas", (Color)CPool), ("Ruas", (Color)CAsphalt), ("Mata", (Color)CForestCrowns[1]),
        };

        // ------------------------------------------------------------------ texturas (ruído pronto, repetível)
        const int NT = 256;
        static float[] noiseGrain, noiseBlotch;

        static void MakeNoise()
        {
            if (noiseGrain != null) return;
            var r = new System.Random(1234);
            noiseGrain = new float[NT * NT];
            for (int i = 0; i < noiseGrain.Length; i++) noiseGrain[i] = (float)r.NextDouble();
            noiseBlotch = new float[NT * NT];
            foreach (int cells in new[] { 4, 8, 16, 32 })
            {
                float w = 1f / Mathf.Sqrt(cells);
                var lat = new float[cells * cells];
                for (int i = 0; i < lat.Length; i++) lat[i] = (float)r.NextDouble();
                float step = (float)NT / cells;
                for (int y = 0; y < NT; y++)
                {
                    float fy = y / step; int y0 = (int)fy; float ty = fy - y0; ty = ty * ty * (3f - 2f * ty);
                    int ya = y0 % cells, yb = (y0 + 1) % cells;
                    for (int x = 0; x < NT; x++)
                    {
                        float fx = x / step; int x0 = (int)fx; float tx = fx - x0; tx = tx * tx * (3f - 2f * tx);
                        int xa = x0 % cells, xb = (x0 + 1) % cells;
                        float v = Mathf.Lerp(Mathf.Lerp(lat[ya * cells + xa], lat[ya * cells + xb], tx),
                                             Mathf.Lerp(lat[yb * cells + xa], lat[yb * cells + xb], tx), ty);
                        noiseBlotch[y * NT + x] += v * w;
                    }
                }
            }
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (float v in noiseBlotch) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
            for (int i = 0; i < noiseBlotch.Length; i++) noiseBlotch[i] = (noiseBlotch[i] - lo) / Mathf.Max(1e-5f, hi - lo);
        }

        static uint Hash(float x, float z)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(z * 10f) * 19349663u;
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return h;
            }
        }

        /// <summary>Material de chão: cor + granulado + manchas + desenho (grade de piso ou listras de grama cortada).</summary>
        struct Mat
        {
            public Color32 c; public float grain, blotch, period, amp; public int pattern;
            public Mat(Color32 c, float grain, float blotch, int pattern = 0, float period = 1f, float amp = 0f)
            {
                this.c = c; this.grain = grain; this.blotch = blotch; this.pattern = pattern; this.period = period; this.amp = amp;
            }
        }
        const int PatNone = 0, PatGrid = 1, PatStripes = 2;

        // ------------------------------------------------------------------ desenho
        class Painter
        {
            public readonly int W;
            public readonly Color32[] px;
            readonly float ox, oz, ppm;
            byte[] shadow;
            const float TintR = 0.46f, TintG = 0.52f, TintB = 0.7f;   // sombra azulada (luz do céu)

            public Painter(int w, float minX, float minZ, float sizeMeters)
            {
                W = w; px = new Color32[w * w]; ox = minX; oz = minZ; ppm = w / sizeMeters;
            }

            public float Ppm => ppm;

            static byte B(float v) => (byte)(v <= 0f ? 0f : v >= 255f ? 255f : v);
            public static Color32 Mul(Color32 c, float k) => new Color32(B(c.r * k), B(c.g * k), B(c.b * k), 255);

            void Blend(int i, Color32 c, float a)
            {
                if (a >= 0.996f) { px[i] = c; return; }
                if (a <= 0.004f) return;
                var d = px[i];
                px[i] = new Color32((byte)(d.r + (c.r - d.r) * a), (byte)(d.g + (c.g - d.g) * a), (byte)(d.b + (c.b - d.b) * a), 255);
            }

            void Darken(int i, float a)
            {
                if (a <= 0.004f) return;
                var d = px[i];
                px[i] = new Color32(B(d.r * (1f - a * (1f - TintR))), B(d.g * (1f - a * (1f - TintG))), B(d.b * (1f - a * (1f - TintB))), 255);
            }

            static float Noise(int x, int z, float grain, float blotch)
            {
                int i = ((z & 255) << 8) | (x & 255);
                int j = ((((z / 3) + 101) & 255) << 8) | (((x / 3) + 37) & 255);
                return grain * (noiseGrain[i] - 0.5f) * 2f + blotch * (noiseBlotch[i] + noiseBlotch[j] - 1f);
            }

            float GridLine(float wx, float wz, float period)
            {
                float gx = wx / period; gx -= Mathf.Floor(gx);
                float gz = wz / period; gz -= Mathf.Floor(gz);
                float d = Mathf.Min(Mathf.Min(gx, 1f - gx), Mathf.Min(gz, 1f - gz)) * period * ppm;   // em pixels
                return Mathf.Clamp01(1.1f - d);
            }

            /// <summary>Retângulo com material (borda suave exata: cobertura de cada pixel).</summary>
            public void RectMat(float x0, float z0, float x1, float z1, Mat m, float a = 1f)
            {
                float fx0 = (x0 - ox) * ppm, fz0 = (z0 - oz) * ppm, fx1 = (x1 - ox) * ppm, fz1 = (z1 - oz) * ppm;
                if (fx1 <= fx0 || fz1 <= fz0) return;
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx0)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx1) - 1);
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz0)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz1) - 1);
                float inv = 1f / ppm;
                bool plain = m.grain == 0f && m.blotch == 0f && m.pattern == PatNone;
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float cz = Mathf.Min(zi + 1f, fz1) - Mathf.Max(zi, fz0);
                    if (cz <= 0f) continue;
                    if (cz > 1f) cz = 1f;
                    float wz = oz + (zi + 0.5f) * inv;
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float cx = Mathf.Min(xi + 1f, fx1) - Mathf.Max(xi, fx0);
                        if (cx <= 0f) continue;
                        if (cx > 1f) cx = 1f;
                        if (plain) { Blend(row + xi, m.c, a * cx * cz); continue; }
                        float k = 1f + Noise(xi, zi, m.grain, m.blotch);
                        if (m.pattern == PatGrid) k -= m.amp * GridLine(ox + (xi + 0.5f) * inv, wz, m.period);
                        else if (m.pattern == PatStripes) k += m.amp * Mathf.Clamp(Mathf.Sin((ox + (xi + 0.5f) * inv) * Mathf.PI / m.period) * 3f, -1f, 1f);
                        Blend(row + xi, Mul(m.c, k), a * cx * cz);
                    }
                }
            }

            public void Rect(float x0, float z0, float x1, float z1, Color32 c, float a = 1f) => RectMat(x0, z0, x1, z1, new Mat(c, 0f, 0f), a);

            /// <summary>Sombra em um retângulo (escurece o que já está desenhado).</summary>
            public void ShadowRect(float x0, float z0, float x1, float z1, float a)
            {
                float fx0 = (x0 - ox) * ppm, fz0 = (z0 - oz) * ppm, fx1 = (x1 - ox) * ppm, fz1 = (z1 - oz) * ppm;
                if (fx1 <= fx0 || fz1 <= fz0) return;
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx0)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx1) - 1);
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz0)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz1) - 1);
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float cz = Mathf.Clamp01(Mathf.Min(zi + 1f, fz1) - Mathf.Max(zi, fz0));
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float cx = Mathf.Clamp01(Mathf.Min(xi + 1f, fx1) - Mathf.Max(xi, fx0));
                        Darken(row + xi, a * cx * cz);
                    }
                }
            }

            /// <summary>Linha fina (mínimo de 1 pixel) de largura w em metros.</summary>
            public void Line(float x0, float z0, float x1, float z1, float w, Color32 c, float a = 1f)
            {
                float minW = 1.1f / ppm;
                float ww = Mathf.Max(w, minW), k = w < minW ? Mathf.Lerp(0.55f, 1f, w / minW) : 1f;
                if (Mathf.Abs(z1 - z0) < 1e-4f) Rect(Mathf.Min(x0, x1), z0 - ww / 2f, Mathf.Max(x0, x1), z0 + ww / 2f, c, a * k);
                else Rect(x0 - ww / 2f, Mathf.Min(z0, z1), x0 + ww / 2f, Mathf.Max(z0, z1), c, a * k);
            }

            public void Circle(float x, float z, float r, Color32 c, float a = 1f)
            {
                float fx = (x - ox) * ppm, fz = (z - oz) * ppm, fr = Mathf.Max(0.6f, r * ppm);
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx - fr - 1f)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx + fr + 1f));
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz - fr - 1f)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz + fr + 1f));
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float dz = zi + 0.5f - fz;
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float dx = xi + 0.5f - fx;
                        float cov = fr - Mathf.Sqrt(dx * dx + dz * dz) + 0.5f;
                        if (cov <= 0f) continue;
                        Blend(row + xi, c, a * Mathf.Min(1f, cov));
                    }
                }
            }

            /// <summary>Sombra redonda (copa de árvore).</summary>
            public void ShadowCircle(float x, float z, float r, float a)
            {
                float fx = (x - ox) * ppm, fz = (z - oz) * ppm, fr = Mathf.Max(0.6f, r * ppm);
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx - fr - 1f)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx + fr + 1f));
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz - fr - 1f)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz + fr + 1f));
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float dz = zi + 0.5f - fz;
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float dx = xi + 0.5f - fx;
                        float cov = (fr - Mathf.Sqrt(dx * dx + dz * dz)) / 1.5f + 0.5f;   // borda um pouco mais macia
                        if (cov <= 0f) continue;
                        Darken(row + xi, a * Mathf.Min(1f, cov));
                    }
                }
            }

            /// <summary>Copa de árvore: bola iluminada do noroeste, com textura de folhas.</summary>
            public void Sphere(float x, float z, float r, Color32 c, float a = 1f)
            {
                float fx = (x - ox) * ppm, fz = (z - oz) * ppm, fr = Mathf.Max(0.8f, r * ppm);
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx - fr - 1f)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx + fr + 1f));
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz - fr - 1f)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz + fr + 1f));
                float inv = 1f / fr;
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float dz = zi + 0.5f - fz;
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float dx = xi + 0.5f - fx;
                        float cov = fr - Mathf.Sqrt(dx * dx + dz * dz) + 0.5f;
                        if (cov <= 0f) continue;
                        float nx = dx * inv, nz = dz * inv, nn = 1f - nx * nx - nz * nz;
                        float ny = nn > 0f ? Mathf.Sqrt(nn) : 0f;
                        float l = Mathf.Max(0f, -0.45f * nx + 0.55f * nz + 0.7f * ny);
                        float k = 0.52f + 0.68f * l + (noiseGrain[((zi & 255) << 8) | (xi & 255)] - 0.5f) * 0.24f;
                        Blend(row + xi, Mul(c, k), a * Mathf.Min(1f, cov));
                    }
                }
            }

            /// <summary>Telhado de quatro águas: cada lado com uma luz, fileiras de telha e beiral escuro.</summary>
            public void HipRoof(float x0, float z0, float x1, float z1, Color32 c)
            {
                float fx0 = (x0 - ox) * ppm, fz0 = (z0 - oz) * ppm, fx1 = (x1 - ox) * ppm, fz1 = (z1 - oz) * ppm;
                if (fx1 <= fx0 || fz1 <= fz0) return;
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(fx0)), ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(fx1) - 1);
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz0)), iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz1) - 1);
                float period = Mathf.Max(3.2f, 0.45f * ppm);   // fileiras de telha (em pixels)
                float tw = 6.2831853f / period;
                float eave = Mathf.Max(0.8f, 0.25f * ppm);
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float cz = Mathf.Min(zi + 1f, fz1) - Mathf.Max(zi, fz0);
                    if (cz <= 0f) continue;
                    if (cz > 1f) cz = 1f;
                    int row = zi * W;
                    for (int xi = ix0; xi <= ix1; xi++)
                    {
                        float cx = Mathf.Min(xi + 1f, fx1) - Mathf.Max(xi, fx0);
                        if (cx <= 0f) continue;
                        if (cx > 1f) cx = 1f;
                        float ks = 0f;
                        for (int s = 0; s < 4; s++)   // 4 amostras por pixel: as quinas do telhado ficam lisas
                        {
                            float sx = xi + ((s & 1) == 0 ? 0.25f : 0.75f), sz = zi + ((s & 2) == 0 ? 0.25f : 0.75f);
                            float dl = sx - fx0, dr = fx1 - sx, db = sz - fz0, dt = fz1 - sz;
                            float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(db, dt));
                            float f = m == dt ? 1.14f : m == dl ? 1.0f : m == db ? 0.74f : 0.85f;   // norte, oeste, sul, leste
                            if (m < 0f) m = 0f;
                            f *= 1f + 0.07f * Mathf.Sin(m * tw);
                            if (m < eave) f *= 0.72f;
                            ks += f;
                        }
                        float k = ks * 0.25f + (noiseGrain[((zi & 255) << 8) | (xi & 255)] - 0.5f) * 0.06f;
                        Blend(row + xi, Mul(c, k), cx * cz);
                    }
                }
            }

            /// <summary>Sombra comprida de uma construção: o retângulo "arrastado" na direção do sol.</summary>
            public void SweepShadow(float x0, float z0, float x1, float z1, float dx, float dz)
            {
                if (shadow == null) shadow = new byte[px.Length];
                float fx0 = (x0 - ox) * ppm, fz0 = (z0 - oz) * ppm, fx1 = (x1 - ox) * ppm, fz1 = (z1 - oz) * ppm;
                float fdx = dx * ppm, fdz = dz * ppm;
                int iz0 = Mathf.Max(0, Mathf.FloorToInt(fz0 + Mathf.Min(0f, fdz)));
                int iz1 = Mathf.Min(W - 1, Mathf.CeilToInt(fz1 + Mathf.Max(0f, fdz)) - 1);
                for (int zi = iz0; zi <= iz1; zi++)
                {
                    float pz = zi + 0.5f, tlo, thi;
                    if (Mathf.Abs(fdz) < 1e-4f)
                    {
                        if (pz < fz0 || pz > fz1) continue;
                        tlo = 0f; thi = 1f;
                    }
                    else
                    {
                        float ta = (pz - fz1) / fdz, tb = (pz - fz0) / fdz;
                        tlo = Mathf.Max(0f, Mathf.Min(ta, tb));
                        thi = Mathf.Min(1f, Mathf.Max(ta, tb));
                        if (tlo > thi) continue;
                    }
                    float xa = fdx >= 0f ? fx0 + tlo * fdx : fx0 + thi * fdx;
                    float xb = fdx >= 0f ? fx1 + thi * fdx : fx1 + tlo * fdx;
                    int xs = Mathf.Max(0, Mathf.FloorToInt(xa)), xe = Mathf.Min(W - 1, Mathf.CeilToInt(xb) - 1);
                    int row = zi * W;
                    for (int xi = xs; xi <= xe; xi++)
                    {
                        float cov = Mathf.Min(xi + 1f, xb) - Mathf.Max(xi, xa);
                        if (cov <= 0f) continue;
                        byte v = (byte)(Mathf.Min(1f, cov) * 255f);
                        if (v > shadow[row + xi]) shadow[row + xi] = v;
                    }
                }
            }

            public void ApplyShadow(float strength)
            {
                if (shadow == null) return;
                for (int i = 0; i < px.Length; i++)
                    if (shadow[i] != 0) Darken(i, shadow[i] * (strength / 255f));
                System.Array.Clear(shadow, 0, shadow.Length);
            }
        }

        static bool AvenueX(int k) => NameX(k).StartsWith("Av.");
        static bool AvenueZ(int k) => NameZ(k).StartsWith("Av.");

        /// <summary>Faixas de uma rua entre duas esquinas: zebra, linha de retenção, bordas brancas e faixa amarela.</summary>
        static void RoadMarks(Painter p, float line, float a, float e, bool alongX, bool avenue)
        {
            void R(float u0, float v0, float u1, float v1, Color32 c, float al)
            {
                if (alongX) p.Rect(u0, v0, u1, v1, c, al);
                else p.Rect(v0, u0, v1, u1, c, al);
            }
            float hw = Street / 2f;
            float lw = Mathf.Max(0.16f, 1f / p.Ppm);
            float la = Mathf.Clamp(0.16f / lw * 1.35f, 0.6f, 1f);
            for (float o = -hw + 1.3f; o <= hw - 1.2f; o += 1.1f)
            {
                R(a + 0.6f, line + o - 0.28f, a + 3.6f, line + o + 0.28f, CWhiteLine, 0.9f);
                R(e - 3.6f, line + o - 0.28f, e - 0.6f, line + o + 0.28f, CWhiteLine, 0.9f);
            }
            // linha de retenção só na mão que chega na esquina (no Brasil se anda pela direita)
            bool north = alongX;
            R(a + 4.0f, north ? line : line - hw + 0.5f, a + 4.45f, north ? line + hw - 0.5f : line, CWhiteLine, 0.9f);
            R(e - 4.45f, north ? line - hw + 0.5f : line, e - 4.0f, north ? line : line + hw - 0.5f, CWhiteLine, 0.9f);
            // bordas
            R(a + 4.6f, line - hw + 0.8f - lw / 2f, e - 4.6f, line - hw + 0.8f + lw / 2f, CWhiteLine, la * 0.85f);
            R(a + 4.6f, line + hw - 0.8f - lw / 2f, e - 4.6f, line + hw - 0.8f + lw / 2f, CWhiteLine, la * 0.85f);
            // centro: avenida com faixa dupla contínua, rua com faixa tracejada
            if (avenue)
            {
                R(a + 4.6f, line - 0.26f - lw / 2f, e - 4.6f, line - 0.26f + lw / 2f, CYellowLine, la);
                R(a + 4.6f, line + 0.26f - lw / 2f, e - 4.6f, line + 0.26f + lw / 2f, CYellowLine, la);
            }
            else
            {
                for (float t = a + 5.5f; t < e - 8f; t += 7f) R(t, line - lw / 2f, t + 3.5f, line + lw / 2f, CYellowLine, la);
            }
        }

        static void DrawTower(Painter p, RectF r)
        {
            uint h = Hash(r.x0 + r.x1, r.z0 + r.z1);
            var roof = CTowerRoofs[h % (uint)CTowerRoofs.Length];
            p.RectMat(r.x0, r.z0, r.x1, r.z1, new Mat(CTowerParapet, 0.03f, 0.02f));
            const float e = 0.7f;
            float ix0 = r.x0 + e, iz0 = r.z0 + e, ix1 = r.x1 - e, iz1 = r.z1 - e;
            if (ix1 <= ix0 || iz1 <= iz0) return;
            p.RectMat(ix0, iz0, ix1, iz1, new Mat(roof, 0.07f, 0.05f));
            // a mureta faz sombra por dentro (sol do noroeste)
            p.ShadowRect(ix0, iz1 - 0.8f, ix1, iz1, 0.45f);
            p.ShadowRect(ix0, iz0, ix0 + 0.8f, iz1 - 0.8f, 0.45f);
            float w = ix1 - ix0, d = iz1 - iz0;
            var rnd = new System.Random((int)(h & 0x7fffffff));
            if (w > 15f && d > 15f && r.h >= 50f && (h >> 8) % 3 == 0)
            {
                // heliponto
                float cx = (ix0 + ix1) / 2f, cz = (iz0 + iz1) / 2f, rr = Mathf.Min(w, d) * 0.32f;
                p.Circle(cx, cz, rr, CHeli);
                p.Circle(cx, cz, rr * 0.9f, CYellowLine);
                p.Circle(cx, cz, rr * 0.82f, CHeli);
                float hh = rr * 0.42f, bw = rr * 0.11f;
                p.Rect(cx - hh, cz - hh, cx - hh + bw * 2f, cz + hh, CWhiteLine);
                p.Rect(cx + hh - bw * 2f, cz - hh, cx + hh, cz + hh, CWhiteLine);
                p.Rect(cx - hh, cz - bw, cx + hh, cz + bw, CWhiteLine);
            }
            else if ((h >> 8) % 3 == 1 && w > 10f && d > 10f)
            {
                // placas solares em fileiras
                var solar = new Mat(CSolar, 0.05f, 0f);
                for (float zz = iz0 + 1.6f; zz + 1f <= iz1 - 1.6f; zz += 1.25f)
                    for (float xx = ix0 + 1.6f; xx + 1.7f <= ix1 - 1.6f; xx += 1.85f)
                        p.RectMat(xx, zz, xx + 1.7f, zz + 1f, solar);
            }
            else
            {
                // casa de máquinas, caixa d'água e ar-condicionado
                int units = 2 + (int)((h >> 4) % 3);
                for (int u = 0; u < units; u++)
                {
                    float uw = 2f + (float)rnd.NextDouble() * 2.4f, ud = 1.5f + (float)rnd.NextDouble() * 1.6f;
                    if (w < uw + 3f || d < ud + 3f) break;
                    float ux = ix0 + 1.5f + (float)rnd.NextDouble() * (w - uw - 3f);
                    float uz = iz0 + 1.5f + (float)rnd.NextDouble() * (d - ud - 3f);
                    p.ShadowRect(ux + 0.45f, uz - 0.65f, ux + uw + 0.45f, uz + ud - 0.65f, 0.55f);
                    p.RectMat(ux, uz, ux + uw, uz + ud, new Mat(CRoofUnit, 0.04f, 0f));
                    p.Rect(ux, uz + ud - 0.3f, ux + uw, uz + ud, Painter.Mul(CRoofUnit, 1.1f));
                }
            }
        }

        /// <summary>Lote de uma casa: tom de grama próprio, cerca viva nas divisas e caminho de pedra até a porta.</summary>
        static void DrawLot(Painter p, RectF wall, RectF house)
        {
            bool alongX = wall.x1 - wall.x0 >= wall.z1 - wall.z0;
            float hcx = (house.x0 + house.x1) / 2f, hcz = (house.z0 + house.z1) / 2f;
            float lx0, lz0, lx1, lz1, wx0, wz0, wx1, wz1;
            if (alongX)
            {
                lx0 = wall.x0; lx1 = wall.x1;
                if (hcz < (wall.z0 + wall.z1) / 2f) { lz1 = wall.z0; lz0 = house.z0 - 4.5f; wz0 = house.z1; wz1 = wall.z0; }
                else { lz0 = wall.z1; lz1 = house.z1 + 4.5f; wz0 = wall.z1; wz1 = house.z0; }
                wx0 = hcx - 0.8f; wx1 = hcx + 0.8f;
            }
            else
            {
                lz0 = wall.z0; lz1 = wall.z1;
                if (hcx < (wall.x0 + wall.x1) / 2f) { lx1 = wall.x0; lx0 = house.x0 - 4.5f; wx0 = house.x1; wx1 = wall.x0; }
                else { lx0 = wall.x1; lx1 = house.x1 + 4.5f; wx0 = wall.x1; wx1 = house.x0; }
                wz0 = hcz - 0.8f; wz1 = hcz + 0.8f;
            }
            if (lx1 <= lx0 || lz1 <= lz0) return;
            uint h = Hash(lx0 + lx1, lz0 + lz1);
            float tone = 0.9f + (h % 17u) / 16f * 0.18f;
            p.RectMat(lx0, lz0, lx1, lz1, new Mat(Painter.Mul(CLawn, tone), 0.07f, 0.08f));
            var hedge = new Mat(CHedge, 0.14f, 0f);
            const float hw = 0.35f;
            if (alongX) { p.RectMat(lx0, lz0, lx0 + hw, lz1, hedge); p.RectMat(lx1 - hw, lz0, lx1, lz1, hedge); }
            else { p.RectMat(lx0, lz0, lx1, lz0 + hw, hedge); p.RectMat(lx0, lz1 - hw, lx1, lz1, hedge); }
            if (wx1 > wx0 && wz1 > wz0) p.RectMat(wx0, wz0, wx1, wz1, new Mat(CStone, 0.08f, 0.03f, PatGrid, 0.8f, 0.12f));
        }

        static Color32 RoofColor(uint h)
        {
            int total = 0;
            foreach (int w in RoofWeights) total += w;
            int pick = (int)(h % (uint)total);
            for (int i = 0; i < RoofWeights.Length; i++)
            {
                if (pick < RoofWeights[i]) return CRoofs[i];
                pick -= RoofWeights[i];
            }
            return CRoofs[0];
        }

        /// <summary>Desenha o mapa. center/size: a área do mundo (em metros) que a imagem cobre.</summary>
        public static Texture2D Render(int pixels, out Vector2 center, out float size)
        {
            MakeNoise();
            float L = Half + Street / 2f;            // borda do asfalto
            float extent = L + 70f;                  // um pouco de mata em volta
            center = Vector2.zero;
            size = extent * 2f;
            var p = new Painter(pixels, -extent, -extent, size);
            var sun = new Vector2(0.55f, -0.83f);    // para onde a sombra vai (sudeste)

            // ---------- chão da mata
            p.RectMat(-extent, -extent, extent, extent, new Mat(CForest, 0.07f, 0.12f));

            // ---------- asfalto (avenidas um pouco mais escuras) e terra na beira
            p.RectMat(-L - 1.4f, -L - 1.4f, L + 1.4f, L + 1.4f, new Mat(CRoadOuter, 0.1f, 0.1f));
            p.RectMat(-L, -L, L, L, new Mat(CAsphalt, 0.05f, 0.06f));
            float hwS = Street / 2f;
            for (int k = 0; k <= N; k++)
            {
                float c = LinePos(k);
                if (AvenueX(k)) p.RectMat(c - hwS, -L, c + hwS, L, new Mat(CAsphaltAv, 0.05f, 0.06f));
                if (AvenueZ(k)) p.RectMat(-L, c - hwS, L, c + hwS, new Mat(CAsphaltAv, 0.05f, 0.06f));
            }

            // ---------- calçadas (guia clara + piso em placas) e o miolo de cada quarteirão
            var walk = new Mat(CSidewalk, 0.05f, 0.05f, PatGrid, 2f, 0.1f);
            foreach (var r in rects)
            {
                if (r.k != Kind.Sidewalk) continue;
                p.Rect(r.x0, r.z0, r.x1, r.z1, CCurb);
                p.RectMat(r.x0 + 0.35f, r.z0 + 0.35f, r.x1 - 0.35f, r.z1 - 0.35f, walk);
            }
            foreach (var r in rects)
            {
                switch (r.k)
                {
                    case Kind.Lot: p.RectMat(r.x0, r.z0, r.x1, r.z1, new Mat(CLawn, 0.07f, 0.1f)); break;
                    case Kind.Paved: p.RectMat(r.x0, r.z0, r.x1, r.z1, new Mat(CPaved, 0.05f, 0.05f, PatGrid, 1.6f, 0.08f)); break;
                    case Kind.ParkLawn: p.RectMat(r.x0, r.z0, r.x1, r.z1, new Mat(CPark, 0.05f, 0.06f, PatStripes, 3.5f, 0.05f)); break;
                }
            }
            // lotes das casas (cada muro vem logo depois da sua casa na lista)
            int lastHouse = -1;
            for (int i = 0; i < rects.Count; i++)
            {
                if (rects[i].k == Kind.House) { lastHouse = i; continue; }
                if (rects[i].k != Kind.Wall || lastHouse < 0) continue;
                DrawLot(p, rects[i], rects[lastHouse]);
                lastHouse = -1;
            }
            foreach (var r in rects) if (r.k == Kind.Path) p.Rect(r.x0, r.z0, r.x1, r.z1, CPathEdge);
            foreach (var r in rects) if (r.k == Kind.Path) p.RectMat(r.x0 + 0.3f, r.z0 + 0.3f, r.x1 - 0.3f, r.z1 - 0.3f, new Mat(CPath, 0.07f, 0.05f));
            foreach (var r in rects)   // os caminhos se cruzam: o miolo por cima das bordas
                if (r.k == Kind.Path)
                {
                    bool alongX = r.x1 - r.x0 > r.z1 - r.z0;
                    float cx = (r.x0 + r.x1) / 2f, cz = (r.z0 + r.z1) / 2f;
                    if (alongX) p.RectMat(cx - 2f + 0.3f, cz - 2f + 0.3f, cx + 2f - 0.3f, cz + 2f - 0.3f, new Mat(CPath, 0.07f, 0.05f));
                }
            foreach (var c in circles)
            {
                if (c.k == Kind.Fountain)
                {
                    p.Circle(c.x, c.z, c.r + 0.6f, CPathEdge);
                    p.Circle(c.x, c.z, c.r, CStone);
                }
                else if (c.k == Kind.FountainWater)
                {
                    p.Circle(c.x, c.z, c.r, CPoolDeep);
                    p.Circle(c.x - c.r * 0.12f, c.z + c.r * 0.12f, c.r * 0.72f, CPool, 0.85f);
                    p.Circle(c.x, c.z, c.r * 0.18f, CWhiteLine, 0.9f);   // jato d'água
                }
            }
            foreach (var r in rects)
            {
                if (r.k != Kind.Pool) continue;
                p.Rect(r.x0 - 0.35f, r.z0 - 0.35f, r.x1 + 0.35f, r.z1 + 0.35f, CPoolEdge);
                p.RectMat(r.x0, r.z0, r.x1, r.z1, new Mat(CPool, 0.03f, 0.03f));
                // parte funda mais escura
                bool longX = r.x1 - r.x0 >= r.z1 - r.z0;
                if (longX) p.Rect(r.x0 + (r.x1 - r.x0) * 0.55f, r.z0, r.x1, r.z1, CPoolDeep, 0.45f);
                else p.Rect(r.x0, r.z0, r.x1, r.z0 + (r.z1 - r.z0) * 0.45f, CPoolDeep, 0.45f);
                p.ShadowRect(r.x0, r.z1 - 0.35f, r.x1, r.z1, 0.35f);   // borda faz sombra na água
                p.ShadowRect(r.x0, r.z0, r.x0 + 0.35f, r.z1 - 0.35f, 0.35f);
            }

            // ---------- sinalização das ruas
            for (int k = 0; k <= N; k++)
            {
                float line = LinePos(k);
                for (int b = 0; b < N; b++)
                {
                    float a = LinePos(b) + Street / 2f, e = LinePos(b + 1) - Street / 2f;
                    RoadMarks(p, line, a, e, true, AvenueZ(k));    // rua leste-oeste (z fixo)
                    RoadMarks(p, line, a, e, false, AvenueX(k));   // rua norte-sul (x fixo)
                }
            }

            // ---------- sombras compridas das construções e muros (sol da tarde)
            foreach (var r in rects)
            {
                float hgt = r.k == Kind.Wall ? 2f : (r.k == Kind.House || r.k == Kind.Tower) ? r.h : 0f;
                if (hgt <= 0f) continue;
                float len = Mathf.Min(hgt * 0.42f, 24f);
                p.SweepShadow(r.x0, r.z0, r.x1, r.z1, sun.x * len, sun.y * len);
            }
            p.ApplyShadow(0.62f);

            // ---------- muros e telhados
            foreach (var r in rects) if (r.k == Kind.Wall) p.Rect(r.x0, r.z0, r.x1, r.z1, CWall, 0.95f);
            foreach (var r in rects)
            {
                if (r.k == Kind.House) p.HipRoof(r.x0, r.z0, r.x1, r.z1, RoofColor(Hash(r.x0 + r.x1, r.z0 + r.z1)));
                else if (r.k == Kind.Tower) DrawTower(p, r);
            }

            // ---------- árvores: da cidade (com alguns ipês floridos) e a mata em volta
            var trees = new List<Vector4>();   // x, z, raio, cor (índice; negativo = mata)
            foreach (var c in circles)
            {
                if (c.k != Kind.Tree && c.k != Kind.Shrub) continue;
                uint h = Hash(c.x, c.z);
                float col = c.k == Kind.Shrub ? 2f : (h % 100u) < 5u ? 100f : (h % 100u) < 9u ? 101f : (h >> 7) % (uint)CTreeCrowns.Length;
                trees.Add(new Vector4(c.x, c.z, c.r, col));
            }
            var tr = new System.Random(7);
            for (int i = 0; i < 34000; i++)
            {
                float x = (float)(tr.NextDouble() * 2 - 1) * extent, z = (float)(tr.NextDouble() * 2 - 1) * extent;
                float r = 2.2f + (float)tr.NextDouble() * 2.8f;
                if (Mathf.Abs(x) < L + 2.5f + r && Mathf.Abs(z) < L + 2.5f + r) continue;
                trees.Add(new Vector4(x, z, r, -1f - tr.Next(CForestCrowns.Length)));
            }
            // de sudeste para noroeste: a sombra de cada copa cai nas copas vizinhas já desenhadas
            trees.Sort((A, Bv) => (Bv.x - Bv.y).CompareTo(A.x - A.y));
            foreach (var t in trees)
            {
                float r = t.z;
                Color32 col = t.w < 0f ? CForestCrowns[(int)(-t.w - 1f)]
                    : t.w >= 101f ? CIpeRoxo : t.w >= 100f ? CIpeAmarelo : CTreeCrowns[(int)t.w];
                p.ShadowCircle(t.x + sun.x * r * 0.75f, t.y + sun.y * r * 0.75f, r * 0.95f, 0.5f);
                p.Sphere(t.x, t.y, r, col);
            }

            var tex = new Texture2D(pixels, pixels, TextureFormat.RGBA32, true)
            {
                name = "MapaCidade",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 2,
            };
            tex.SetPixels32(p.px);
            tex.Apply(true, true);   // gera os mipmaps e libera a cópia na memória do processador
            return tex;
        }

        // ------------------------------------------------------------------ ruas
        public static int Lines => N + 1;
        public static float LinePos(int k) => -Half + k * Pitch;
        public static float GridHalf => Half;
        public static float StreetWidth => Street;
        public static string NameX(int k) => NamesX[Mathf.Clamp(k, 0, NamesX.Length - 1)];
        public static string NameZ(int k) => NamesZ[Mathf.Clamp(k, 0, NamesZ.Length - 1)];

        /// <summary>Nome da rua onde o ponto está (na esquina, as duas). Fora da cidade: "Estrada de terra".</summary>
        public static string StreetAt(Vector3 p)
        {
            if (!HasGrid) return "";
            float L = Half + Street / 2f;
            if (Mathf.Abs(p.x) > L + 6f || Mathf.Abs(p.z) > L + 6f) return "Fora da cidade";
            int kx = Mathf.Clamp(Mathf.RoundToInt((p.x + Half) / Pitch), 0, N);
            int kz = Mathf.Clamp(Mathf.RoundToInt((p.z + Half) / Pitch), 0, N);
            float dx = Mathf.Abs(p.x - LinePos(kx)), dz = Mathf.Abs(p.z - LinePos(kz));
            float w = Street / 2f + 0.5f;
            if (dx <= w && dz <= w) return NameX(kx) + "  ×  " + NameZ(kz);
            return dx <= dz ? NameX(kx) : NameZ(kz);
        }

        /// <summary>Nome da rua de um trecho reto da rota (norte-sul ou leste-oeste).</summary>
        public static string StreetOfSegment(Vector2 a, Vector2 b)
        {
            if (!HasGrid) return "";
            if (Mathf.Abs(b.y - a.y) >= Mathf.Abs(b.x - a.x))
                return NameX(Mathf.Clamp(Mathf.RoundToInt((a.x + Half) / Pitch), 0, N));
            return NameZ(Mathf.Clamp(Mathf.RoundToInt((a.y + Half) / Pitch), 0, N));
        }

        /// <summary>Praça ou lugar com nome a menos de "radius" metros do ponto (ou null).</summary>
        public static string PlaceNear(Vector2 p, float radius)
        {
            string best = null; float bd = radius * radius;
            foreach (var pl in Places)
            {
                if (pl.big) continue;
                float d = (pl.pos - p).sqrMagnitude;
                if (d < bd) { bd = d; best = pl.name; }
            }
            return best;
        }

        /// <summary>Ponto da rua mais próxima (no meio da pista).</summary>
        public static Vector2 SnapToStreet(Vector3 p) => HasGrid ? Snap(new Vector2(p.x, p.z), out _, out _) : new Vector2(p.x, p.z);

        // ------------------------------------------------------------------ GPS
        static Vector2 Snap(Vector2 p, out bool onX, out int line)
        {
            p.x = Mathf.Clamp(p.x, -Half, Half);
            p.y = Mathf.Clamp(p.y, -Half, Half);
            int kx = Mathf.Clamp(Mathf.RoundToInt((p.x + Half) / Pitch), 0, N);
            int kz = Mathf.Clamp(Mathf.RoundToInt((p.y + Half) / Pitch), 0, N);
            float dx = Mathf.Abs(p.x - LinePos(kx)), dz = Mathf.Abs(p.y - LinePos(kz));
            if (dx <= dz) { onX = true; line = kx; return new Vector2(LinePos(kx), p.y); }
            onX = false; line = kz; return new Vector2(p.x, LinePos(kz));
        }

        static void Ends(Vector2 s, bool onX, out Vector2 a, out Vector2 b)
        {
            float t = onX ? s.y : s.x;
            int i = Mathf.Clamp(Mathf.FloorToInt((t + Half) / Pitch), 0, N - 1);
            float lo = LinePos(i), hi = LinePos(i + 1);
            a = onX ? new Vector2(s.x, lo) : new Vector2(lo, s.y);
            b = onX ? new Vector2(s.x, hi) : new Vector2(hi, s.y);
        }

        static float Manhattan(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        /// <summary>
        /// Rota pelas ruas (sem cortar quarteirão) de "from" até "to". Devolve o comprimento em metros.
        /// pts recebe os pontos (x, z) da rota.
        /// </summary>
        public static float Route(Vector3 from, Vector3 to, List<Vector2> pts)
        {
            pts.Clear();
            if (!HasGrid) return 0f;
            var f = new Vector2(from.x, from.z);
            var t = new Vector2(to.x, to.z);
            var A = Snap(f, out bool aX, out int aL);
            var B = Snap(t, out bool bX, out int bL);
            pts.Add(f);
            pts.Add(A);
            if (aX == bX && aL == bL)
            {
                pts.Add(B);
            }
            else
            {
                Ends(A, aX, out var a0, out var a1);
                Ends(B, bX, out var b0, out var b1);
                Vector2 bestA = a0, bestB = b0;
                float best = float.MaxValue;
                foreach (var ia in new[] { a0, a1 })
                    foreach (var ib in new[] { b0, b1 })
                    {
                        float c = (ia - A).magnitude + Manhattan(ia, ib) + (ib - B).magnitude;
                        if (c < best) { best = c; bestA = ia; bestB = ib; }
                    }
                pts.Add(bestA);
                // entre esquinas: anda primeiro na rua em que já está
                var corner = aX ? new Vector2(bestA.x, bestB.y) : new Vector2(bestB.x, bestA.y);
                pts.Add(corner);
                pts.Add(bestB);
                pts.Add(B);
            }
            pts.Add(t);

            // tira pontos repetidos e pontos no meio de uma reta
            for (int i = pts.Count - 2; i >= 1; i--)
            {
                if ((pts[i] - pts[i + 1]).sqrMagnitude < 0.01f) { pts.RemoveAt(i); continue; }
                Vector2 d0 = pts[i] - pts[i - 1], d1 = pts[i + 1] - pts[i];
                if (d0.sqrMagnitude < 0.01f) { pts.RemoveAt(i); continue; }
                if (Mathf.Abs(d0.x * d1.y - d0.y * d1.x) < 0.01f && Vector2.Dot(d0, d1) > 0f) pts.RemoveAt(i);
            }
            float len = 0f;
            for (int i = 1; i < pts.Count; i++) len += (pts[i] - pts[i - 1]).magnitude;
            return len;
        }
    }
}
