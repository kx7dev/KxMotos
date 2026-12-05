using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Gera uma cidade brasileira de mundo aberto: grade de ruas com faixas e faixas de pedestre,
    /// calçadas com meio-fio, quarteirões de casas com muro, telhado e piscina, prédios no centro,
    /// praças e uma mata em volta da cidade.
    /// </summary>
    public static partial class CityBuilder
    {
        const int N = 8;              // quarteirões por lado
        const float Block = 80f;      // tamanho do quarteirão (com calçada)
        const float Street = 14f;     // largura da rua
        const float Walk = 4f;        // largura da calçada
        const float Curb = 0.15f;     // altura do meio-fio
        static float Pitch => Block + Street;
        static float Half => N * Pitch / 2f;

        static System.Random rnd;
        static KxPrefabs prefabs;

        // minimapa
        public static Texture2D MapTexture;
        public static Vector2 MapCenter;
        public static float MapSize;
        enum BlockKind { Casas, Predios, Praca }
        static readonly List<(Vector3 c, BlockKind k)> blocks = new List<(Vector3, BlockKind)>();
        static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // materiais
        static Material asphalt, sidewalk, lawn, glassDark, roofTile, doorWood, metalDark, water, leafA, leafB, leafC, bark, poleMat, lampMat, yellowPaint, whitePaint;
        static Material[] plasterTints, towerMats;

        static readonly Color[] HouseColors =
        {
            new Color(0.97f, 0.95f, 0.9f), new Color(0.98f, 0.9f, 0.7f), new Color(0.75f, 0.88f, 0.75f),
            new Color(0.98f, 0.78f, 0.68f), new Color(0.78f, 0.86f, 0.95f), new Color(0.95f, 0.95f, 0.95f),
            new Color(0.96f, 0.84f, 0.55f), new Color(0.85f, 0.7f, 0.85f),
        };

        public static void Build(List<Vector3> roadPoints, List<Vector3> roadDirs)
        {
            rnd = new System.Random(2026);
            prefabs = KxPrefabs.Get();
            blocks.Clear();
            CityMap.Begin(N, Half, Pitch, Street, Block);   // o mapa anota tudo o que for montado
            MakeMaterials();
            var root = new GameObject("Cidade").transform;

            // chão de terra/mato em volta
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Terreno";
            ground.transform.SetParent(root);
            ground.transform.localScale = new Vector3(260f, 1f, 260f);
            ground.transform.position = new Vector3(0f, -0.03f, 0f); // abaixo do asfalto: sem "briga" de camadas piscando ao longe
            ground.GetComponent<Renderer>().sharedMaterial =
                KxGame.PbrMat("rocky_terrain_02", new Vector2(700f, 700f), new Color(0.62f, 0.72f, 0.45f), 1.2f) ?? lawn;

            // asfalto cobrindo a área urbana (os quarteirões ficam por cima)
            float L = Half + Street / 2f;
            var road = GameObject.CreatePrimitive(PrimitiveType.Plane);
            road.name = "Asfalto"; // com colisão: os pneus pisam exatamente na superfície do asfalto
            road.transform.SetParent(root);
            road.transform.position = new Vector3(0f, 0.01f, 0f);
            road.transform.localScale = new Vector3(L * 2f / 10f, 1f, L * 2f / 10f);
            var am = new Material(asphalt);
            am.SetTextureScale("_BaseMap", new Vector2(L * 2f / 4f, L * 2f / 4f));
            road.GetComponent<Renderer>().sharedMaterial = am;

            var paintY = new MeshBuilder();
            var paintW = new MeshBuilder();
            BeginLocais();

            for (int bx = 0; bx < N; bx++)
                for (int bz = 0; bz < N; bz++)
                {
                    Vector3 c = BlockCenter(bx, bz);
                    var blk = new GameObject($"Quarteirao_{bx}_{bz}").transform;
                    blk.SetParent(root);
                    blk.position = c;
                    BuildSidewalk(blk);
                    bool downtown = Mathf.Abs(bx - (N - 1) / 2f) < 1.2f && Mathf.Abs(bz - (N - 1) / 2f) < 1.2f;
                    float roll = (float)rnd.NextDouble();
                    // garagem e oficina perto de onde o jogador nasce: um canto do quarteirão fica livre (CityBuilderLocais.cs)
                    int livre = QuadranteLivre(bx, bz);
                    if (downtown || roll < 0.15f) { BuildTowers(blk, downtown, livre); blocks.Add((c, BlockKind.Predios)); AnotarPredios(blk, bx, bz, downtown); }
                    else if (roll < 0.3f) { BuildPark(blk); blocks.Add((c, BlockKind.Praca)); }
                    else { BuildHouses(blk); blocks.Add((c, BlockKind.Casas)); }
                }

            // marcação das ruas
            for (int k = 0; k <= N; k++)
            {
                float line = -Half + k * Pitch;
                for (int b = 0; b < N; b++)
                {
                    float a = -Half + b * Pitch + Street / 2f, e = a + Block;
                    // faixa amarela tracejada no centro
                    for (float t = a + 3f; t < e - 3f; t += 9f)
                    {
                        paintY.Quad(new Vector3(t, 0.016f, line - 0.1f), new Vector3(t + 3f, 0.016f, line + 0.1f));
                        paintY.Quad(new Vector3(line - 0.1f, 0.016f, t), new Vector3(line + 0.1f, 0.016f, t + 3f));
                    }
                    // faixas de pedestre nas duas pontas
                    for (int s = -5; s <= 5; s++)
                    {
                        float o = s * 1.1f;
                        paintW.Quad(new Vector3(a + 0.5f, 0.016f, line + o - 0.25f), new Vector3(a + 3.5f, 0.016f, line + o + 0.25f));
                        paintW.Quad(new Vector3(e - 3.5f, 0.016f, line + o - 0.25f), new Vector3(e - 0.5f, 0.016f, line + o + 0.25f));
                        paintW.Quad(new Vector3(line + o - 0.25f, 0.016f, a + 0.5f), new Vector3(line + o + 0.25f, 0.016f, a + 3.5f));
                        paintW.Quad(new Vector3(line + o - 0.25f, 0.016f, e - 3.5f), new Vector3(line + o + 0.25f, 0.016f, e - 0.5f));
                    }
                }

                // pontos para nascer/voltar na rua (faixa da direita)
                for (float t = -Half; t <= Half; t += 6f)
                {
                    roadPoints.Add(new Vector3(t, 0.05f, line - 3.5f)); roadDirs.Add(Vector3.right);
                    roadPoints.Add(new Vector3(line + 3.5f, 0.05f, t)); roadDirs.Add(Vector3.forward);
                }
            }
            // começa no meio da cidade
            int mid = roadPoints.Count / 2;
            (roadPoints[0], roadPoints[mid]) = (roadPoints[mid], roadPoints[0]);
            (roadDirs[0], roadDirs[mid]) = (roadDirs[mid], roadDirs[0]);

            // garagens e oficinas; o jogador nasce na rua bem em frente a uma garagem
            BuildLocais(roadPoints, roadDirs);

            paintY.Build("FaixaAmarela", root, yellowPaint);
            paintW.Build("FaixaPedestre", root, whitePaint);

            BuildForest(root);
            CityMap.AddPlace(Vector3.zero, "CENTRO", true);
            BuildMapTexture();

            StaticBatchingUtility.Combine(root.gameObject);
        }

        static Vector3 BlockCenter(int bx, int bz) =>
            new Vector3(-Half + Street / 2f + Block / 2f + bx * Pitch, 0f, -Half + Street / 2f + Block / 2f + bz * Pitch);

        // ------------------------------------------------------------ materiais
        static void MakeMaterials()
        {
            asphalt = KxGame.PbrMat("asphalt_02", Vector2.one, Color.white) ?? KxGame.Mat(new Color(0.15f, 0.15f, 0.16f), 0.3f);
            sidewalk = KxGame.PbrMat("concrete_pavers", new Vector2(Block / 2f, Block / 2f), Color.white) ?? KxGame.Mat(new Color(0.6f, 0.6f, 0.58f), 0.2f);
            lawn = KxGame.PbrMat("rocky_terrain_02", new Vector2(30f, 30f), new Color(0.45f, 0.62f, 0.3f), 1.2f) ?? KxGame.Mat(new Color(0.25f, 0.4f, 0.15f), 0.05f);
            glassDark = KxGame.Mat(new Color(0.08f, 0.11f, 0.15f), 0.95f, 0.2f);
            roofTile = KxGame.PbrMat("brick_wall_02", new Vector2(4f, 4f), new Color(0.95f, 0.55f, 0.4f)) ?? KxGame.Mat(new Color(0.6f, 0.25f, 0.15f), 0.3f);
            doorWood = KxGame.Mat(new Color(0.35f, 0.2f, 0.1f), 0.4f);
            metalDark = KxGame.Mat(new Color(0.1f, 0.1f, 0.1f), 0.6f, 0.8f);
            water = KxGame.Mat(new Color(0.1f, 0.55f, 0.75f), 0.98f, 0f);
            leafA = KxGame.Mat(new Color(0.13f, 0.32f, 0.1f), 0.1f);
            leafB = KxGame.Mat(new Color(0.2f, 0.4f, 0.12f), 0.1f);
            leafC = KxGame.Mat(new Color(0.1f, 0.26f, 0.12f), 0.1f);
            bark = KxGame.Mat(new Color(0.3f, 0.22f, 0.15f), 0.1f);
            poleMat = KxGame.Mat(new Color(0.35f, 0.36f, 0.37f), 0.5f, 0.8f);
            lampMat = KxGame.Mat(new Color(1f, 0.95f, 0.8f), 0.9f);
            lampMat.EnableKeyword("_EMISSION");
            lampMat.SetColor("_EmissionColor", new Color(1.5f, 1.4f, 1.1f));
            yellowPaint = KxGame.Mat(new Color(0.95f, 0.78f, 0.12f), 0.35f);
            whitePaint = KxGame.Mat(new Color(0.93f, 0.93f, 0.9f), 0.35f);

            plasterTints = new Material[HouseColors.Length];
            for (int i = 0; i < HouseColors.Length; i++)
                plasterTints[i] = KxGame.PbrMat("reboco", new Vector2(3f, 1.5f), HouseColors[i], 0.8f) ?? KxGame.Mat(HouseColors[i], 0.15f);

            towerMats = new[]
            {
                KxGame.PbrMat("brick_wall_02", new Vector2(8f, 20f), Color.white) ?? KxGame.Mat(new Color(0.6f, 0.35f, 0.25f)),
                KxGame.TexMat(KxGame.FacadeTex(new Color(0.85f, 0.83f, 0.8f), new Color(0.12f, 0.18f, 0.26f), 11), new Vector2(7f, 14f), 0.4f),
                KxGame.TexMat(KxGame.FacadeTex(new Color(0.55f, 0.58f, 0.62f), new Color(0.15f, 0.22f, 0.3f), 12), new Vector2(7f, 14f), 0.5f),
                KxGame.TexMat(KxGame.FacadeTex(new Color(0.92f, 0.88f, 0.78f), new Color(0.1f, 0.15f, 0.22f), 13), new Vector2(7f, 14f), 0.35f),
                KxGame.PbrMat("reboco", new Vector2(8f, 20f), new Color(0.95f, 0.92f, 0.85f)) ?? KxGame.Mat(Color.white),
            };
        }

        // ------------------------------------------------------------ peças básicas
        static GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Material m, bool collider = true, float rotY = 0f)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!collider) Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static void BuildSidewalk(Transform blk)
        {
            Box(blk, new Vector3(0f, Curb / 2f, 0f), new Vector3(Block, Curb, Block), sidewalk);
            CityMap.AddBox(blk, Vector3.zero, new Vector3(Block, 0f, Block), CityMap.Kind.Sidewalk);
            // postes de luz
            float e = Block / 2f - 0.8f;
            for (float t = -Block / 2f + 10f; t <= Block / 2f - 10f; t += 30f)
            {
                Lamp(blk, new Vector3(t, Curb, e), 180f);
                Lamp(blk, new Vector3(t, Curb, -e), 0f);
                Lamp(blk, new Vector3(e, Curb, t), 270f);
                Lamp(blk, new Vector3(-e, Curb, t), 90f);
            }
        }

        static void Lamp(Transform blk, Vector3 p, float rotY)
        {
            var l = new GameObject("Poste").transform;
            l.SetParent(blk, false);
            l.localPosition = p;
            l.localRotation = Quaternion.Euler(0f, rotY, 0f);
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.transform.SetParent(l, false);
            pole.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            pole.transform.localScale = new Vector3(0.14f, 3.5f, 0.14f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;
            Box(l, new Vector3(0f, 6.9f, -0.9f), new Vector3(0.1f, 0.1f, 1.8f), poleMat, false);
            Box(l, new Vector3(0f, 6.8f, -1.7f), new Vector3(0.35f, 0.12f, 0.6f), lampMat, false);
        }

        static void Tree(Transform parent, Vector3 p, float scale)
        {
            var pf = prefabs != null ? KxPrefabs.Pick(prefabs.arvores, rnd) : null;
            CityMap.AddCircle(parent.TransformPoint(p), pf != null ? 1.6f + 1.4f * scale : 2.2f * scale, CityMap.Kind.Tree);
            if (pf != null)
            {
                var inst = Object.Instantiate(pf, parent, false);
                inst.name = "Arvore";
                inst.transform.localPosition = p;
                inst.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                inst.transform.localScale = pf.transform.localScale * Mathf.Clamp(scale * 0.6f, 0.7f, 1.3f);
                var col = inst.AddComponent<CapsuleCollider>();
                col.radius = 0.25f / Mathf.Max(inst.transform.lossyScale.x, 0.01f);
                col.height = 4f / Mathf.Max(inst.transform.lossyScale.y, 0.01f);
                col.center = new Vector3(0f, col.height / 2f, 0f);
                return;
            }
            var t = new GameObject("Arvore").transform;
            t.SetParent(parent, false);
            t.localPosition = p;
            t.localScale = Vector3.one * scale;
            float h = R(2.5f, 4f);
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.transform.SetParent(t, false);
            trunk.transform.localPosition = new Vector3(0f, h / 2f, 0f);
            trunk.transform.localScale = new Vector3(0.3f, h / 2f, 0.3f);
            trunk.GetComponent<Renderer>().sharedMaterial = bark;
            var leaves = new[] { leafA, leafB, leafC };
            int n = rnd.Next(3, 6);
            for (int i = 0; i < n; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(t, false);
                float r = R(1.6f, 2.6f);
                s.transform.localPosition = new Vector3(R(-1f, 1f), h + R(0.3f, 1.6f), R(-1f, 1f));
                s.transform.localScale = new Vector3(r, r * R(0.75f, 0.95f), r);
                s.GetComponent<Renderer>().sharedMaterial = leaves[rnd.Next(leaves.Length)];
            }
        }

        static void Plants(Transform parent, Vector3 center, float halfSize, int count)
        {
            if (prefabs == null || prefabs.plantas == null || prefabs.plantas.Length == 0) return;
            for (int i = 0; i < count; i++)
            {
                var pf = KxPrefabs.Pick(prefabs.plantas, rnd);
                var inst = Object.Instantiate(pf, parent, false);
                inst.transform.localPosition = center + new Vector3(R(-halfSize, halfSize), 0f, R(-halfSize, halfSize));
                inst.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                inst.transform.localScale = pf.transform.localScale * R(0.8f, 1.3f);
                CityMap.AddCircle(inst.transform.position, 0.9f, CityMap.Kind.Shrub);
                foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            }
        }

        // ------------------------------------------------------------ casas
        static void BuildHouses(Transform blk)
        {
            float inner = Block / 2f - Walk;            // borda do lote
            Box(blk, new Vector3(0f, Curb + 0.01f, 0f), new Vector3(inner * 2f, 0.02f, inner * 2f), lawn, false);
            CityMap.AddBox(blk, Vector3.zero, new Vector3(inner * 2f, 0f, inner * 2f), CityMap.Kind.Lot);
            // 4 lados, 3 lotes por lado (cantos ficam para árvores)
            for (int side = 0; side < 4; side++)
            {
                var sideT = new GameObject("Lado").transform;
                sideT.SetParent(blk, false);
                sideT.localRotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (int i = 0; i < 3; i++)
                {
                    float x = -14f + i * 14f;
                    House(sideT, new Vector3(x, Curb, inner));
                }
                Tree(sideT, new Vector3(-inner + 4f, Curb, inner - 4f), R(0.9f, 1.2f));
            }
            // árvores no miolo do quarteirão
            for (int i = 0; i < 4; i++) Tree(blk, new Vector3(R(-8f, 8f), Curb, R(-8f, 8f)), R(0.8f, 1.3f));
        }

        /// <summary>Casa com frente para +Z local. front = posição do muro (beira do lote).</summary>
        static void House(Transform sideT, Vector3 front)
        {
            var h = new GameObject("Casa").transform;
            h.SetParent(sideT, false);
            h.localPosition = front;
            var wallMat = plasterTints[rnd.Next(plasterTints.Length)];
            var muroMat = plasterTints[rnd.Next(plasterTints.Length)];

            float w = R(8f, 11f), d = R(8f, 11f);
            if (prefabs != null && prefabs.casas != null && prefabs.casas.Length > 0 && rnd.NextDouble() < 0.22)
            {
                PrefabHouse(h, KxPrefabs.Pick(prefabs.casas, rnd), R(3.5f, 5f));
                Muro(h, muroMat);
                return;
            }
            bool twoFloors = rnd.NextDouble() < 0.35;
            float hgt = twoFloors ? 6.2f : 3.2f;
            float setback = R(3.5f, 5f);
            Vector3 c = new Vector3(0f, hgt / 2f, -setback - d / 2f);
            Box(h, c, new Vector3(w, hgt, d), wallMat);
            CityMap.AddBox(h, c, new Vector3(w + 0.8f, 0f, d + 0.8f), CityMap.Kind.House, hgt + 1.8f);

            // telhado de duas águas
            var roof = new GameObject("Telhado");
            roof.transform.SetParent(h, false);
            roof.transform.localPosition = new Vector3(0f, hgt, c.z);
            roof.AddComponent<MeshFilter>().sharedMesh = GableMesh(w + 0.8f, d + 0.8f, R(1.4f, 2.2f));
            roof.AddComponent<MeshRenderer>().sharedMaterial = roofTile;

            // porta e janelas na frente
            float fz = -setback + 0.03f;
            Box(h, new Vector3(0f, 1.05f, fz), new Vector3(1.0f, 2.1f, 0.06f), doorWood, false);
            Box(h, new Vector3(-w * 0.3f, 1.6f, fz), new Vector3(1.5f, 1.2f, 0.06f), glassDark, false);
            Box(h, new Vector3(w * 0.3f, 1.6f, fz), new Vector3(1.5f, 1.2f, 0.06f), glassDark, false);
            if (twoFloors)
                for (int i = -1; i <= 1; i++)
                    Box(h, new Vector3(i * w * 0.3f, 4.6f, fz), new Vector3(1.4f, 1.2f, 0.06f), glassDark, false);

            Muro(h, muroMat);

            // piscina em algumas casas
            if (rnd.NextDouble() < 0.25)
            {
                var pc = new Vector3(R(-2f, 2f), 0.03f, -setback - d - 2.5f);
                var ps = new Vector3(R(3f, 4.5f), 0.06f, R(2f, 2.8f));
                Box(h, pc, ps, water, false);
                CityMap.AddBox(h, pc, ps, CityMap.Kind.Pool);
            }
        }

        static void Muro(Transform h, Material muroMat)
        {
            float mh = R(1.6f, 2.2f), lot = 13.6f;
            float gap = 3.2f, seg = (lot - gap) / 2f;
            Box(h, new Vector3(-lot / 2f + seg / 2f, mh / 2f, -0.1f), new Vector3(seg, mh, 0.18f), muroMat);
            Box(h, new Vector3(lot / 2f - seg / 2f, mh / 2f, -0.1f), new Vector3(seg, mh, 0.18f), muroMat);
            Box(h, new Vector3(0f, mh * 0.45f, -0.1f), new Vector3(gap, mh * 0.9f, 0.06f), metalDark);
            CityMap.AddBox(h, new Vector3(0f, 0f, -0.1f), new Vector3(lot, 0f, 0.35f), CityMap.Kind.Wall);
        }

        /// <summary>Casa da Asset Store, encaixada no lote (máx. 11 x 11 m), virada para a rua.</summary>
        static void PrefabHouse(Transform h, GameObject pf, float setback)
        {
            var inst = Object.Instantiate(pf, h, false);
            inst.name = "CasaModelo";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            MotoVisual.ConvertToURP(inst);
            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;
            var b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            float s = 11f / Mathf.Max(b.size.x, b.size.z, 0.01f);
            inst.transform.localScale *= s;
            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            // encaixa: centralizada, no chão, frente no recuo do lote
            Vector3 l1 = h.InverseTransformPoint(b.min), l2 = h.InverseTransformPoint(b.max);
            Vector3 lo = Vector3.Min(l1, l2), hi = Vector3.Max(l1, l2);
            inst.transform.position += h.TransformVector(new Vector3(-(lo.x + hi.x) / 2f, -lo.y, -setback - hi.z));
            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            CityMap.AddBounds(b, CityMap.Kind.House, b.size.y);
        }

        static Mesh GableMesh(float w, float d, float rise)
        {
            float x = w / 2f, z = d / 2f;
            var v = new[]
            {
                // água esquerda
                new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(0, rise, z), new Vector3(0, rise, -z),
                // água direita
                new Vector3(x, 0, z), new Vector3(x, 0, -z), new Vector3(0, rise, -z), new Vector3(0, rise, z),
                // oitões
                new Vector3(-x, 0, -z), new Vector3(0, rise, -z), new Vector3(x, 0, -z),
                new Vector3(x, 0, z), new Vector3(0, rise, z), new Vector3(-x, 0, z),
            };
            float sl = Mathf.Sqrt(x * x + rise * rise) / 2f;
            var uv = new[]
            {
                new Vector2(0, 0), new Vector2(d / 2f, 0), new Vector2(d / 2f, sl), new Vector2(0, sl),
                new Vector2(0, 0), new Vector2(d / 2f, 0), new Vector2(d / 2f, sl), new Vector2(0, sl),
                new Vector2(0, 0), new Vector2(x / 2f, rise / 2f), new Vector2(w / 2f, 0),
                new Vector2(0, 0), new Vector2(x / 2f, rise / 2f), new Vector2(w / 2f, 0),
            };
            var t = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7, 8, 9, 10, 11, 12, 13 };
            var m = new Mesh { name = "Telhado", vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------ prédios
        /// <param name="livre">Canto (0-3) que fica sem prédio para uma garagem/oficina, ou -1.</param>
        static void BuildTowers(Transform blk, bool downtown, int livre = -1)
        {
            float inner = Block / 2f - Walk;
            CityMap.AddBox(blk, Vector3.zero, new Vector3(inner * 2f, 0f, inner * 2f), CityMap.Kind.Paved);
            int n = downtown ? 4 : rnd.Next(2, 4);
            for (int i = 0; i < n; i++)
            {
                float qx = (i % 2 == 0 ? -1 : 1) * inner / 2f, qz = (i < 2 ? -1 : 1) * inner / 2f;
                float fw = R(22f, 30f), fd = R(22f, 30f);
                float h = downtown ? R(35f, 90f) : R(12f, 40f);
                var m = towerMats[rnd.Next(towerMats.Length)];
                if (i == livre) continue;   // sorteia igual (a cidade não muda), mas deixa o canto livre
                var tower = Box(blk, new Vector3(qx, Curb + h / 2f, qz), new Vector3(fw, h, fd), m);
                CityMap.AddBox(blk, new Vector3(qx, 0f, qz), new Vector3(fw, 0f, fd), CityMap.Kind.Tower, h);
                var inst = new Material(m);
                inst.SetTextureScale("_BaseMap", new Vector2(Mathf.Round(fw / 4f), Mathf.Round(h / 3.5f)));
                tower.GetComponent<Renderer>().sharedMaterial = inst;
                // térreo com vitrines
                Box(blk, new Vector3(qx, Curb + 1.6f, qz), new Vector3(fw + 0.1f, 3.2f, fd + 0.1f), glassDark, false);
                // topo
                Box(blk, new Vector3(qx, Curb + h + 0.4f, qz), new Vector3(fw - 1f, 0.8f, fd - 1f), metalDark, false);
            }
        }

        // ------------------------------------------------------------ praça
        static void BuildPark(Transform blk)
        {
            float inner = Block / 2f - Walk;
            Box(blk, new Vector3(0f, Curb + 0.01f, 0f), new Vector3(inner * 2f, 0.02f, inner * 2f), lawn, false);
            // caminhos em cruz
            Box(blk, new Vector3(0f, Curb + 0.02f, 0f), new Vector3(4f, 0.02f, inner * 2f), sidewalk, false);
            Box(blk, new Vector3(0f, Curb + 0.024f, 0f), new Vector3(inner * 2f, 0.02f, 4f), sidewalk, false);
            CityMap.AddBox(blk, Vector3.zero, new Vector3(inner * 2f, 0f, inner * 2f), CityMap.Kind.ParkLawn);
            CityMap.AddBox(blk, Vector3.zero, new Vector3(4f, 0f, inner * 2f), CityMap.Kind.Path);
            CityMap.AddBox(blk, Vector3.zero, new Vector3(inner * 2f, 0f, 4f), CityMap.Kind.Path);
            CityMap.AddCircle(blk.position, 3.5f, CityMap.Kind.Fountain);
            CityMap.AddCircle(blk.position, 3.2f, CityMap.Kind.FountainWater);
            CityMap.AddPark(blk.position);
            // chafariz
            var f = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            f.transform.SetParent(blk, false);
            f.transform.localPosition = new Vector3(0f, Curb + 0.35f, 0f);
            f.transform.localScale = new Vector3(7f, 0.35f, 7f);
            f.GetComponent<Renderer>().sharedMaterial = sidewalk;
            var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(w.GetComponent<Collider>());
            w.transform.SetParent(blk, false);
            w.transform.localPosition = new Vector3(0f, Curb + 0.72f, 0f);
            w.transform.localScale = new Vector3(6.4f, 0.02f, 6.4f);
            w.GetComponent<Renderer>().sharedMaterial = water;
            // árvores
            for (int i = 0; i < 26; i++)
            {
                var p = new Vector3(R(-inner + 3f, inner - 3f), Curb, R(-inner + 3f, inner - 3f));
                if (Mathf.Abs(p.x) < 4f || Mathf.Abs(p.z) < 4f) continue;
                Tree(blk, p, R(0.9f, 1.5f));
            }
            // plantas em volta do chafariz e nos cantos
            for (int q = 0; q < 4; q++)
            {
                var qc = Quaternion.Euler(0f, q * 90f + 45f, 0f) * new Vector3(0f, Curb, 16f);
                Plants(blk, qc, 5f, 10);
            }
            // bancos
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var q = Quaternion.Euler(0f, a, 0f);
                Box(blk, q * new Vector3(0f, Curb + 0.45f, 8f) + Vector3.zero, new Vector3(2f, 0.1f, 0.6f), doorWood, true, a);
            }
        }

        // ------------------------------------------------------------ mata em volta
        static void BuildForest(Transform root)
        {
            var forest = new GameObject("Mata").transform;
            forest.SetParent(root);
            float inner = Half + Street + 6f, outer = Half + 220f;
            for (int i = 0; i < 1600; i++)
            {
                var p = new Vector3(R(-outer, outer), 0f, R(-outer, outer));
                if (Mathf.Abs(p.x) < inner && Mathf.Abs(p.z) < inner) continue;
                Tree(forest, p, R(1.2f, 2.4f));
            }
        }

        // ------------------------------------------------------------ minimapa
        static void BuildMapTexture()
        {
            // celular: 2048 px (≈2,3 px por metro); PC: 3072 px
            MapTexture = CityMap.Render(Application.isMobilePlatform ? 2048 : 3072, out MapCenter, out MapSize);
        }

        // ------------------------------------------------------------ malha de pintura
        class MeshBuilder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<int> t = new List<int>();

            public void Quad(Vector3 a, Vector3 b)
            {
                int i = v.Count;
                v.Add(new Vector3(a.x, a.y, a.z)); v.Add(new Vector3(a.x, a.y, b.z));
                v.Add(new Vector3(b.x, a.y, b.z)); v.Add(new Vector3(b.x, a.y, a.z));
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Build(string name, Transform parent, Material m)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
        }
    }
}
