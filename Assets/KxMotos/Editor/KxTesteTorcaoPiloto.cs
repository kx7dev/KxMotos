using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Medidas de corpo torto, por etapa do KxTesteAnimacoesMixamo (grava torcao.csv e saltos.csv):
    /// - joelho: para onde ele aponta em relação ao rumo do corpo (dobrado mais de 25°);
    /// - pé: rotação contra o clipe original do Mixamo na mesma fase da passada, bico para dentro/fora, sola contra o chão;
    /// - degraus de torção da pele em cada junta (bacia→coxa→joelho→canela→pé e ombro→mão);
    /// - quebra da pele: arestas da malha esticadas/achatadas contra a pose de descanso;
    /// - maior salto de rotação num quadro e maior tranco (mudança de giro de um quadro para o outro), por osso.
    /// </summary>
    public static partial class KxTesteAnimacoesMixamo
    {
        const float RampaX = 60f, Rampa2X = 78f, IrregularX = 105f;

        // ------------------------------------------------------------------ pátio: rampas e terreno irregular
        static void MontarTerrenos()
        {
            Rampa("Rampa 15", RampaX, 15f);
            Rampa("Rampa 25", Rampa2X, 25f);
            // gramado irregular: ondas de até ±7 cm e calombos curtos, triângulos de 0,25 m (a normal muda a cada passo)
            const int nx = 81, nz = 241; const float p = .25f;
            var v = new Vector3[nx * nz]; var tri = new List<int>();
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                {
                    float px = (x - nx / 2) * p, pz = (z - nz / 2) * p;
                    v[z * nx + x] = new Vector3(px, AlturaIrregular(px, pz), pz);
                    if (x + 1 < nx && z + 1 < nz) { int i = z * nx + x; tri.AddRange(new[] { i, i + nx, i + 1, i + 1, i + nx, i + nx + 1 }); }
                }
            var m = new Mesh { name = "Irregular", vertices = v, triangles = tri.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            var g = new GameObject("Terreno irregular");
            g.transform.SetParent(raizPatio, false);
            g.transform.position = Patio + new Vector3(IrregularX, 0f, 0f);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            g.AddComponent<MeshRenderer>().sharedMaterial = raizPatio.Find("Muro").GetComponent<MeshRenderer>().sharedMaterial;
            g.AddComponent<MeshCollider>().sharedMesh = m;
        }

        static float AlturaIrregular(float x, float z) =>
            (Mathf.PerlinNoise(x * .55f + 31.7f, z * .55f + 12.3f) - .5f) * .14f + (Mathf.PerlinNoise(x * 1.9f + 7.1f, z * 1.9f + 3.9f) - .5f) * .07f;

        static void Rampa(string nome, float x, float graus)
        {
            Caixa(nome, Vector3.zero, new Vector3(14f, 1f, 70f));
            var t = raizPatio.Find(nome);
            t.rotation = Quaternion.Euler(-graus, 0f, 0f);
            t.position = Patio + new Vector3(x, 0f, 0f) - t.up * .5f;   // a superfície passa pela origem da rampa
        }

        static IEnumerable<Etapa> EtapasTerreno()
        {
            Vector3 NaRampa(float x, float g, float z) => new Vector3(x, z * Mathf.Tan(g * Mathf.Deg2Rad) + .03f, z);
            Etapa E(string nome, Vector3 onde, float yaw, Action<float> roda, float dur, params float[] fotos) => new Etapa
            {
                nome = nome, duracao = dur, medir = "passos", aoComecar = () => ColocarAPe(onde, yaw), aoRodar = roda, estadosEsperados = new[] { "Passos" }, fotos = fotos,
            };
            yield return E("30_rampa15_sobe_andando", NaRampa(RampaX, 15f, -8f), 0f, t => Mover(0f, 1f), 3.5f, 2.6f, 2.8f, 3f);
            yield return E("31_rampa15_sobe_correndo", NaRampa(RampaX, 15f, -14f), 0f, t => Mover(0f, 1f, true), 3.5f, 2.6f, 2.72f, 2.84f);
            yield return E("32_rampa15_desce_correndo", NaRampa(RampaX, 15f, 12f), 180f, t => Mover(0f, -1f, true), 3.5f, 2.6f, 2.72f, 2.84f);
            yield return E("33_rampa25_sobe_correndo", NaRampa(Rampa2X, 25f, -14f), 0f, t => Mover(0f, 1f, true), 3.5f, 2.6f, 2.72f, 2.84f);
            yield return E("34_rampa15_atravessa_correndo", NaRampa(RampaX, 15f, 0f) - new Vector3(6f, 0f, 0f), 90f, t => Mover(1f, 0f, true), 2.9f, 2.2f, 2.32f);
            var parado = E("35_rampa15_parado", NaRampa(RampaX, 15f, 0f), 0f, t => Mover(0f, 0f), 2f, 1.6f);
            parado.estadosEsperados = new[] { "Parado" }; parado.medir = "paradoRampa"; yield return parado;
            yield return E("36_irregular_andando", new Vector3(IrregularX, .12f, -20f), 0f, t => Mover(0f, 1f), 5f, 3f, 3.3f);
            yield return E("37_irregular_correndo", new Vector3(IrregularX, .12f, -20f), 0f, t => Mover(0f, 1f, true), 6f, 3f, 3.12f, 3.24f);
            yield return E("38_irregular_sprint", new Vector3(IrregularX, .12f, -24f), 0f, t => Mover(0f, 1f, true, true), 6f, 3f, 3.1f);
        }

        static readonly HashSet<int> fotosMontar = new HashSet<int>();
        /// <summary>Montando: a perna que passa por cima do banco, de perto.</summary>
        static void FotosMontar()
        {
            if (Estado() != "Mounting") return;
            int passo = Mathf.RoundToInt(Campo<float>("tl") * 10f);
            if (passo < 2 || passo > 9 || !fotosMontar.Add(passo)) return;
            Vector3 q = Campo<Transform>("pelvis").position, r = moto.transform.right, f = moto.transform.forward;
            Foto($"24_montar_{10 - passo}_tras", q, -f + Vector3.up * .25f, 1.0f);
            Foto($"24_montar_{10 - passo}_lado", q, -r + f * .4f + Vector3.up * .25f, 1.0f);
        }

        /// <summary>Queda com o corpo posto de bruços ou de costas no meio do ragdoll (a física assenta o corpo).</summary>
        static Etapa QuedaVirada(string nome, bool brucos)
        {
            var e = Queda(nome, false);
            var roda = e.aoRodar;
            bool virou = false;
            e.aoRodar = t =>
            {
                roda(t);
                if (virou || t < 1.6f || Estado() != "Thrown") return;
                virou = true;
                Transform pelvis = Campo<Transform>("pelvis"), neck = Campo<Transform>("neck");
                Vector3 cabeca = Vector3.ProjectOnPlane(neck.position - pelvis.position, Vector3.up).normalized;
                if (cabeca.sqrMagnitude < .5f) cabeca = Vector3.forward;
                Vector3 ombros = Campo<Transform>("upR").position - Campo<Transform>("upL").position;
                Vector3 coluna = (neck.position - pelvis.position).normalized;
                Vector3 peito = Vector3.Cross(ombros, coluna).normalized;
                Quaternion de = Quaternion.LookRotation(coluna, peito), para = Quaternion.LookRotation(cabeca, brucos ? Vector3.down : Vector3.up);
                Quaternion q = para * Quaternion.Inverse(de) * pelvis.rotation;
                Vector3 p = pelvis.position; p.y = Chao(pelvis.position) + .45f;
                pelvis.SetPositionAndRotation(p, q);
                foreach (var rb in Campo<List<Rigidbody>>("ragRb"))
                {
                    rb.position = rb.transform.position; rb.rotation = rb.transform.rotation;
                    rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                }
                Physics.SyncTransforms();
            };
            return e;
        }

        // ------------------------------------------------------------------ medidas por quadro
        sealed class Torcao
        {
            public readonly Dictionary<string, List<float>> v = new Dictionary<string, List<float>>();
            public readonly Dictionary<string, (float valor, string onde)> pior = new Dictionary<string, (float, string)>();
            public void Juntar(string nome, float x, string onde = "")
            {
                if (float.IsNaN(x)) return;
                if (!v.TryGetValue(nome, out var l)) v[nome] = l = new List<float>();
                l.Add(x);
                if (!pior.TryGetValue(nome, out var p) || x > p.valor) pior[nome] = (x, onde);
            }
            public float P(string nome, float p) => v.TryGetValue(nome, out var l) ? Percentil(l, p) : 0f;
            public float Max(string nome) => pior.TryGetValue(nome, out var p) ? p.valor : 0f;
        }
        static readonly Dictionary<string, Torcao> torcoes = new Dictionary<string, Torcao>();
        static readonly StringBuilder saltosCsv = new StringBuilder("quadro;etapa;estado;anim;g;osso;salto;tranco" + Environment.NewLine);

        static Dictionary<string, Quaternion> descansoPele;     // inversa da rotação de descanso de cada osso, no espaço do modelo
        static Dictionary<string, Transform> ossoPorNome;
        static SkinnedMeshRenderer pelePiloto;
        static Mesh malhaAssada;
        static int[] arestaA, arestaB; static float[] arestaL; static string[] arestaRegiao;
        static readonly List<Vector3> vertices = new List<Vector3>();
        static readonly Dictionary<string, Vector3[][]> tabelaPerna = new Dictionary<string, Vector3[][]>();   // direções coxaE, canelaE, coxaD, canelaD
        static readonly Dictionary<string, (Quaternion[] peL, Quaternion[] peR)> tabelaPe = new Dictionary<string, (Quaternion[], Quaternion[])>();
        const int AmostrasTabela = 96;

        static readonly string[] CadeiaPerna = { "Hip", "ThighTwist01", "ThighTwist02", "CalfTwist01", "CalfTwist02", "Foot" };
        static readonly string[] CadeiaBraco = { "Clavicle", "UpperarmTwist01", "UpperarmTwist02", "ForearmTwist01", "ForearmTwist02", "Hand" };
        static readonly string[] JuntasPerna = { "virilha", "meio da coxa", "joelho", "meio da canela", "tornozelo" };
        static readonly string[] JuntasBraco = { "ombro", "meio do braco", "cotovelo", "meio do antebraco", "punho" };

        static string RegiaoDe(string a, string b)
        {
            bool F(string s, string fim) => s.EndsWith(fim, StringComparison.Ordinal);
            bool Tem(string x, string y) => (F(a, x) && F(b, y)) || (F(b, x) && F(a, y));
            if (Tem("Hip", "ThighTwist01") || Tem("ThighTwist01", "ThighTwist01")) return "virilha";
            if (Tem("ThighTwist01", "ThighTwist02") || Tem("ThighTwist02", "ThighTwist02")) return "coxa";
            if (Tem("ThighTwist02", "CalfTwist01")) return "joelho";
            if (Tem("CalfTwist01", "CalfTwist01") || Tem("CalfTwist01", "CalfTwist02") || Tem("CalfTwist02", "CalfTwist02")) return "canela";
            if (Tem("CalfTwist02", "Foot") || Tem("Foot", "Foot")) return "tornozelo";
            if (Tem("UpperarmTwist01", "Spine02") || Tem("UpperarmTwist01", "Clavicle") || Tem("UpperarmTwist01", "UpperarmTwist01")) return "ombro";
            if (Tem("UpperarmTwist01", "UpperarmTwist02") || Tem("UpperarmTwist02", "UpperarmTwist02")) return "braco";
            if (Tem("UpperarmTwist02", "ForearmTwist01")) return "cotovelo";
            if (Tem("ForearmTwist01", "ForearmTwist01") || Tem("ForearmTwist01", "ForearmTwist02") || Tem("ForearmTwist02", "ForearmTwist02")) return "antebraco";
            if (Tem("ForearmTwist02", "Hand") || Tem("ForearmTwist01", "Hand")) return "punho";
            return null;
        }

        static void PrepararTorcao()
        {
            Transform model = Campo<Transform>("model");
            ossoPorNome = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!ossoPorNome.ContainsKey(t.name)) ossoPorNome[t.name] = t;
            var prefab = Object.Instantiate(Resources.Load<GameObject>(MotoImportadaPG2.Pasta + "MotocaLoko"), Vector3.zero, Quaternion.identity);
            descansoPele = new Dictionary<string, Quaternion>();
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true)) if (!descansoPele.ContainsKey(t.name)) descansoPele[t.name] = Quaternion.Inverse(t.rotation);
            Object.DestroyImmediate(prefab);

            pelePiloto = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh.vertexCount > 5000);
            malhaAssada = new Mesh();
            var m = pelePiloto.sharedMesh; var vs = m.vertices; var w = m.boneWeights; var bs = pelePiloto.bones;
            var vistas = new HashSet<long>(); var la = new List<int>(); var lb = new List<int>(); var ll = new List<float>(); var lr = new List<string>();
            var tr = m.triangles;
            for (int i = 0; i < tr.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = tr[i + k], b = tr[i + (k + 1) % 3]; if (a > b) (a, b) = (b, a);
                    if (!vistas.Add(((long)a << 32) | (uint)b)) continue;
                    string reg = RegiaoDe(bs[w[a].boneIndex0].name, bs[w[b].boneIndex0].name); float l = (vs[a] - vs[b]).magnitude;
                    if (reg == null || l < .006f) continue;
                    la.Add(a); lb.Add(b); ll.Add(l); lr.Add(reg);
                }
            arestaA = la.ToArray(); arestaB = lb.ToArray(); arestaL = ll.ToArray(); arestaRegiao = lr.ToArray();

            foreach (string c in new[] { "Walk", "Run", "Sprint", "GetUp" })
            {
                var o = KxOriginaisMixamo.Carregar(c);
                if (o == null) continue;
                var l = new Quaternion[AmostrasTabela + 1]; var r = new Quaternion[AmostrasTabela + 1];
                var dirs = new Vector3[4][]; for (int i = 0; i < 4; i++) dirs[i] = new Vector3[AmostrasTabela + 1];
                tabelaPerna[c] = dirs;
                for (int i = 0; i <= AmostrasTabela; i++)
                {
                    o.Amostrar(o.laco ? i / (float)AmostrasTabela : Mathf.Min(.9999f, i / (float)AmostrasTabela));
                    l[i] = o.Pele("LeftFoot"); r[i] = o.Pele("RightFoot");
                    int k = 0;
                    foreach (string s in new[] { "Left", "Right" })
                    {
                        dirs[k++][i] = (o.Pos(s + "Leg") - o.Pos(s + "UpLeg")).normalized;
                        dirs[k++][i] = (o.Pos(s + "Foot") - o.Pos(s + "Leg")).normalized;
                    }
                }
                tabelaPe[c] = (l, r);
                Object.DestroyImmediate(o.go);
            }
        }

        static Quaternion Pele(string osso)
        {
            Transform t = ossoPorNome["CC_Base_" + osso];
            return t.rotation * descansoPele["CC_Base_" + osso];
        }

        static Quaternion PeOriginal(string clipe, bool direito, float u)
        {
            var t = direito ? tabelaPe[clipe].peR : tabelaPe[clipe].peL;
            float x = Mathf.Clamp01(u) * AmostrasTabela; int i = Mathf.Min((int)x, AmostrasTabela - 1);
            return Quaternion.Slerp(t[i], t[i + 1], x - i);
        }

        /// <summary>Direção da coxa (0) ou da canela (1) no original, na fase e velocidade dadas.</summary>
        static Vector3 PernaOriginal(bool direito, int parte, float fase, float vel)
        {
            Vector3 D(string c) { var t = tabelaPerna[c][(direito ? 2 : 0) + parte]; return t[Mathf.Clamp(Mathf.RoundToInt(fase * AmostrasTabela), 0, AmostrasTabela)]; }
            return vel <= 1.45f ? D("Walk") : vel <= 4f ? Vector3.Slerp(D("Walk"), D("Run"), (vel - 1.45f) / 2.55f) : Vector3.Slerp(D("Run"), D("Sprint"), (vel - 4f) / 2.2f);
        }

        /// <summary>Giro em torno do membro entre a pele de dois ossos vizinhos (tira a dobra, fica a torção).</summary>
        static float Degrau(string a, string b, Vector3 eixoDescanso)
        {
            Quaternion d = Quaternion.Inverse(Pele(a)) * Pele(b);   // no espaço de descanso
            float ang = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), eixoDescanso), d.w) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(0f, ang));
        }

        /// <summary>Direção do membro no descanso: a direção atual levada de volta pela pele do osso.</summary>
        static Vector3 EixoDescanso(string de, string ate)
        {
            Transform a = ossoPorNome["CC_Base_" + de], b = ossoPorNome["CC_Base_" + ate];
            return (Quaternion.Inverse(Pele(de)) * (b.position - a.position)).normalized;
        }

        static readonly Dictionary<string, Quaternion> rotAnterior = new Dictionary<string, Quaternion>();
        static readonly Dictionary<string, Quaternion> giroAnterior = new Dictionary<string, Quaternion>();
        static int[] verticesMao;
        static string etapaTorcao = "", estadoTorcao = "";
        static Quaternion semRumoAnterior = Quaternion.identity;
        static readonly string[] OssosSalto = new[] { "Hip", "Waist", "Spine01", "Spine02", "NeckTwist01", "Head" }.Concat(
            new[] { "L_", "R_" }.SelectMany(l => new[] { "ThighTwist01", "ThighTwist02", "CalfTwist01", "CalfTwist02", "Foot", "ToeBase",
                "Clavicle", "UpperarmTwist01", "UpperarmTwist02", "ForearmTwist01", "ForearmTwist02", "Hand" }.Select(n => l + n))).ToArray();

        static void MedirTorcao(Etapa et, float t)
        {
            if (!torcoes.TryGetValue(et.nome, out var m)) torcoes[et.nome] = m = new Torcao();
            string estado = Estado(), anim = EstadoAnimator();
            bool nova = etapaTorcao != et.nome; etapaTorcao = et.nome;
            float g = estado == "GettingUp" ? Campo<float>("gt") : -1f;
            string onde = $"q{quadro} {estado}/{Acao()}/{anim}" + (g >= 0f ? string.Format(inv, " g{0:F2}", g) : "");

            // saltos: rotação de cada osso que leva pele, no referencial do rumo do corpo (Thigh, Calf, Upperarm e Forearm
            // não têm peso na malha e ficam de fora)
            Quaternion semRumo = estado == "Walking" || estado == "Approaching" ? Quaternion.Inverse(Quaternion.Euler(0f, Campo<float>("walkYaw"), 0f)) : Quaternion.identity;
            if (estado != estadoTorcao && semRumoAnterior != semRumo)
                foreach (string n in rotAnterior.Keys.ToArray()) rotAnterior[n] = semRumo * Quaternion.Inverse(semRumoAnterior) * rotAnterior[n];
            estadoTorcao = estado; semRumoAnterior = semRumo;
            if (nova || estado == "Riding") { rotAnterior.Clear(); giroAnterior.Clear(); }
            foreach (string n in OssosSalto)
            {
                Transform o = ossoPorNome["CC_Base_" + n];
                Quaternion q = semRumo * o.rotation;
                if (rotAnterior.TryGetValue(n, out var antes))
                {
                    Quaternion giro = q * Quaternion.Inverse(antes);
                    float salto = Quaternion.Angle(antes, q);
                    float tranco = giroAnterior.TryGetValue(n, out var ga) ? Quaternion.Angle(ga, giro) : 0f;
                    giroAnterior[n] = giro;
                    if (estado != "Thrown" && estado != "Riding" && t > .35f)
                    {
                        m.Juntar(n.EndsWith("ToeBase", StringComparison.Ordinal) ? "salto dedos do pe" : "salto", salto, n + " " + onde); m.Juntar("tranco", tranco, n + " " + onde);
                        if (salto > 12f || tranco > 10f) saltosCsv.AppendLine(string.Format(inv, "{0};{1};{2};{3};{4:F3};{5};{6:F1};{7:F1}", quadro, et.nome, estado, anim, g, n, salto, tranco));
                    }
                }
                rotAnterior[n] = q;
            }
            if (estado != "Walking" && estado != "Approaching" && estado != "GettingUp") return;
            if (t < .35f) return;

            // torção entre vizinhos
            foreach (string l in new[] { "L_", "R_" })
            {
                Vector3 coxa = EixoDescanso(l + "Thigh", l + "Calf"), canela = EixoDescanso(l + "Calf", l + "Foot");
                Vector3 braco = EixoDescanso(l + "Upperarm", l + "Forearm"), ante = EixoDescanso(l + "Forearm", l + "Hand");
                for (int i = 0; i < 5; i++)
                {
                    m.Juntar("torcao " + JuntasPerna[i], Degrau(i == 0 ? "Hip" : l + CadeiaPerna[i], l + CadeiaPerna[i + 1], i <= 1 ? coxa : canela), onde);
                    m.Juntar("torcao " + JuntasBraco[i], Degrau(l + CadeiaBraco[i], l + CadeiaBraco[i + 1], i <= 1 ? braco : ante), onde);
                }
            }

            // quebra da pele
            if (quadro % 3 == 0)
            {
                pelePiloto.BakeMesh(malhaAssada); malhaAssada.GetVertices(vertices);
                var max = new Dictionary<string, float>(); var min = new Dictionary<string, float>();
                for (int i = 0; i < arestaA.Length; i++)
                {
                    float q = (vertices[arestaA[i]] - vertices[arestaB[i]]).magnitude / (arestaL[i] * escalaMalha);
                    string r = arestaRegiao[i];
                    if (!max.TryGetValue(r, out float a) || q > a) max[r] = q;
                    if (!min.TryGetValue(r, out float b) || q < b) min[r] = q;
                }
                foreach (var k in max) { m.Juntar("esticou " + k.Key, k.Value, onde); m.Juntar("achatou " + k.Key, 1f / Mathf.Max(.02f, min[k.Key]), onde); }
            }

            // mão dentro do chão: malha das mãos contra o piso (levantando e no pouso pesado)
            if (quadro % 3 == 0 && (estado == "GettingUp" || Acao() == "LandHard"))
            {
                if (verticesMao == null)
                {
                    var w = pelePiloto.sharedMesh.boneWeights; var bs = pelePiloto.bones; Transform hl = Campo<Transform>("handL"), hr = Campo<Transform>("handR");
                    verticesMao = Enumerable.Range(0, w.Length).Where(i => w[i].weight0 > .5f && (bs[w[i].boneIndex0].IsChildOf(hl) || bs[w[i].boneIndex0].IsChildOf(hr))).ToArray();
                }
                var mundo = Matrix4x4.TRS(pelePiloto.transform.position, pelePiloto.transform.rotation, Vector3.one);
                float fundo = 0f;
                foreach (int i in verticesMao) { Vector3 p = mundo.MultiplyPoint3x4(vertices[i]); float y = Chao(p + Vector3.up * .3f); if (!float.IsNaN(y)) fundo = Mathf.Max(fundo, y - p.y); if (fundo == 0f && p.y > y + .5f) break; }
                m.Juntar("mao dentro do chao (cm)", fundo * 100f, onde);
            }

            // joelho e pé
            float walkYaw = Campo<float>("walkYaw"), vel = Campo<float>("animSpeed");
            Quaternion desfaz = Quaternion.Inverse(Quaternion.Euler(0f, walkYaw, 0f));
            bool passos = et.medir == "passos" && estado == "Walking" && Acao() == "Grounded" && anim == "Passos" && t > 1.2f && vel > 1f;
            foreach (string l in new[] { "L", "R" })
            {
                Transform th = Campo<Transform>("thigh" + l), ca = Campo<Transform>("calf" + l), ft = Campo<Transform>("foot" + l);
                Vector3 dA = (ca.position - th.position).normalized, dB = (ft.position - ca.position).normalized;
                float dobra = Vector3.Angle(dA, dB);
                if (dobra > 25f)
                {
                    Vector3 eixo = (ft.position - th.position).normalized;
                    if (passos)
                        m.Juntar("joelho fora da frente", Vector3.Angle(Vector3.ProjectOnPlane(Vector3.forward, desfaz * eixo), desfaz * Vector3.ProjectOnPlane(ca.position - th.position, eixo)), onde);
                    if (passos)
                    {
                        Vector3 oA = PernaOriginal(l == "R", 0, Campo<float>("gaitPhase"), vel), oB = PernaOriginal(l == "R", 1, Campo<float>("gaitPhase"), vel);
                        if (Vector3.Angle(oA, oB) > 25f)
                            m.Juntar("joelho x original", Vector3.Angle(Vector3.Cross(oA, oB), desfaz * Vector3.Cross(dA, dB)), onde);
                    }
                    // pele do joelho (metade de baixo da coxa e de cima da canela) contra o plano em que ele dobra
                    Vector3 n = Vector3.Cross(dA, dB).normalized;
                    float a = Vector3.Angle(Vector3.ProjectOnPlane(Pele(l + "_ThighTwist02") * Vector3.right, dA), n), b = Vector3.Angle(Vector3.ProjectOnPlane(Pele(l + "_CalfTwist01") * Vector3.right, dB), n);
                    m.Juntar("pele do joelho fora do plano", Mathf.Max(a, b), onde);
                }
                // o pé acompanha a inclinação do piso (até 27°): desconta antes de comparar com o clipe, gravado no plano
                Vector3 inclina = ChaoNormal(Sola(l), out _, out var nPiso) ? Vector3.RotateTowards(Vector3.up, nPiso, 27f * Mathf.Deg2Rad, 0f) : Vector3.up;
                Quaternion pe = desfaz * Quaternion.FromToRotation(inclina, Vector3.up) * Pele(l + "_Foot");
                if (passos)
                {
                    float fase = Campo<float>("gaitPhase");
                    Quaternion w = PeOriginal("Walk", l == "R", fase), ru = PeOriginal("Run", l == "R", fase), sp = PeOriginal("Sprint", l == "R", fase);
                    Quaternion alvo = vel <= 1.45f ? w : vel <= 4f ? Quaternion.Slerp(w, ru, (vel - 1.45f) / 2.55f) : Quaternion.Slerp(ru, sp, (vel - 4f) / 2.2f);
                    m.Juntar("pe x original", Quaternion.Angle(pe, alvo), onde);
                    Vector3 fa = Vector3.ProjectOnPlane(pe * Vector3.forward, Vector3.up), fb = Vector3.ProjectOnPlane(alvo * Vector3.forward, Vector3.up);
                    if (fa.magnitude > .45f && fb.magnitude > .45f) m.Juntar("bico x original", Vector3.Angle(fa, fb), onde);
                }
                if (estado == "GettingUp" && g > .4f && Campo<bool>("levantarAnimado"))
                {
                    float fase = ((UnityEngine.Animations.AnimatorControllerPlayable)Campo("animatorAPe")).GetFloat(Rider.ParamFaseLevantarAPe);
                    m.Juntar("pe x original", Quaternion.Angle(pe, Quaternion.Euler(0f, 7f, 0f) * PeOriginal("GetUp", l == "R", fase)), onde);
                }
                // sapato contra o chão (plano do piso sob a sola)
                if ((estado == "Walking" || g > .5f) && ChaoNormal(Sola(l), out var ponto, out var normal))
                {
                    object calcado = Campo("calcado" + l);
                    var am = (Vector3[])calcado.GetType().GetField("amostras").GetValue(calcado);
                    float baixo = float.MaxValue;
                    for (int i = 0; i < 26 && i < am.Length; i++) baixo = Mathf.Min(baixo, Vector3.Dot(ft.position + ft.rotation * am[i] - ponto, normal));
                    if (baixo < .06f) m.Juntar("sapato afundado (cm)", Mathf.Max(0f, -baixo) * 100f, onde);
                    if (et.medir == "paradoRampa" || et.medir == "parado")
                    {
                        m.Juntar("parado: sapato no ar (cm)", Mathf.Max(0f, baixo) * 100f, onde);
                        m.Juntar("sola x chao", Vector3.Angle(Pele(l + "_Foot") * Vector3.up, normal), onde);
                    }
                }
            }
        }

        // BakeMesh já devolve a malha no tamanho do jogo
        static float escalaMalha => Campo<Transform>("model").lossyScale.x;

        static bool ChaoNormal(Vector3 p, out Vector3 ponto, out Vector3 normal)
        {
            ponto = normal = Vector3.zero; float menor = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * .4f, Vector3.down, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (h.distance < menor && !h.collider.transform.IsChildOf(piloto.transform) && (moto == null || !h.collider.transform.IsChildOf(moto.transform)))
                { menor = h.distance; ponto = h.point; normal = h.normal; }
            return menor < float.MaxValue;
        }

        static void ConcluirTorcao()
        {
            rel.AppendLine();
            rel.AppendLine("TORÇÃO E DEFORMAÇÃO (graus; mediana / 95% / máximo)");
            var csv = new StringBuilder("etapa;medida;mediana;p95;maximo;onde" + Environment.NewLine);
            foreach (var e in torcoes)
            {
                var m = e.Value;
                foreach (string k in m.v.Keys) csv.AppendLine(string.Format(inv, "{0};{1};{2:F2};{3:F2};{4:F2};{5}", e.Key, k, m.P(k, .5f), m.P(k, .95f), m.Max(k), m.pior[k].onde));
                string T(string n, string k) => m.v.ContainsKey(k) ? string.Format(inv, " | {0} {1:F0}/{2:F0}/{3:F0}", n, m.P(k, .5f), m.P(k, .95f), m.Max(k)) : "";
                string maiorJunta = JuntasPerna.Concat(JuntasBraco).Where(j => m.v.ContainsKey("torcao " + j)).OrderByDescending(j => m.P("torcao " + j, .95f)).FirstOrDefault();
                string maiorPele = m.v.Keys.Where(k => k.StartsWith("esticou ", StringComparison.Ordinal)).OrderByDescending(k => m.P(k, .95f)).FirstOrDefault();
                rel.AppendLine(e.Key + T("joelho", "joelho fora da frente") + T("joelho x orig", "joelho x original") + T("pele joelho", "pele do joelho fora do plano") + T("pe", "pe x original") + T("bico", "bico x original")
                    + T("virilha", "torcao virilha") + T("tornozelo", "torcao tornozelo") + T("punho", "torcao punho")
                    + (maiorJunta != null ? $" | pior junta {maiorJunta}" + string.Format(inv, " {0:F0}", m.P("torcao " + maiorJunta, .95f)) : "")
                    + (maiorPele != null ? string.Format(inv, " | pele esticou {0} x{1:F2}", maiorPele.Substring(8), m.P(maiorPele, .95f)) : "")
                    + T("sapato cm", "sapato afundado (cm)") + T("no ar cm", "parado: sapato no ar (cm)") + T("mao no chao cm", "mao dentro do chao (cm)")
                    + (m.v.ContainsKey("salto") ? string.Format(inv, " | salto {0:F0}° {1} | tranco {2:F0}° {3}", m.Max("salto"), m.pior["salto"].onde, m.Max("tranco"), m.pior["tranco"].onde) : ""));
                if (m.P("joelho x original", .95f) > 20f) problemas.Add(string.Format(inv, "{0}: joelho virado ({1:F0}° fora do original)", e.Key, m.P("joelho x original", .95f)));
                if (m.P("mao dentro do chao (cm)", .95f) > 3f) problemas.Add(string.Format(inv, "{0}: mão {1:F1} cm dentro do chão", e.Key, m.P("mao dentro do chao (cm)", .95f)));
                if (m.P("pe x original", .5f) > 15f) problemas.Add(string.Format(inv, "{0}: pé a {1:F0}° do original (mediana)", e.Key, m.P("pe x original", .5f)));
                if (m.P("bico x original", .95f) > 20f) problemas.Add(string.Format(inv, "{0}: bico do pé até {1:F0}° fora do original", e.Key, m.P("bico x original", .95f)));
                foreach (string j in JuntasPerna) if (m.P("torcao " + j, .95f) > 40f) problemas.Add(string.Format(inv, "{0}: torção de {1:F0}° num ponto só ({2})", e.Key, m.P("torcao " + j, .95f), j));
                foreach (string j in JuntasBraco) if (m.P("torcao " + j, .95f) > 45f) problemas.Add(string.Format(inv, "{0}: torção de {1:F0}° num ponto só ({2})", e.Key, m.P("torcao " + j, .95f), j));
                // no sprint o próprio clipe gira rápido (original: mão 36° e dedos do pé 47° por quadro, tocado 1,18x no jogo)
                if (m.Max("salto dedos do pe") > 60f) problemas.Add(string.Format(inv, "{0}: dedos do pé pularam {1:F0}° num quadro", e.Key, m.Max("salto dedos do pe")));
                if (m.Max("salto") > 45f) problemas.Add(string.Format(inv, "{0}: osso pulou {1:F0}° num quadro ({2})", e.Key, m.Max("salto"), m.pior["salto"].onde));
            }
            if (saida == null) return;
            File.WriteAllText(Path.Combine(saida, "torcao.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(saida, "saltos.csv"), saltosCsv.ToString());
        }

        // ------------------------------------------------------------------ fotos de perto
        static void PrepararFoto(bool antes)
        {
            foreach (var r in moto.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(piloto.transform)) r.forceRenderingOff = antes && Estado() != "Riding" && Estado() != "Mounting";
            if (luzFoto == null)
            {
                luzFoto = new GameObject("Luz das fotos").AddComponent<Light>();
                luzFoto.type = LightType.Directional; luzFoto.intensity = 2.2f; luzFoto.shadows = LightShadows.None;
            }
            luzFoto.enabled = antes;
            if (antes) luzFoto.transform.rotation = camFoto.transform.rotation * Quaternion.Euler(18f, 22f, 0f);
        }
        static Light luzFoto;

        static void FotosPernas(string nome)
        {
            Transform walker = Campo<Transform>("walker");
            Vector3 q = Campo<Transform>("pelvis").position, alvo = new Vector3(q.x, walker.position.y + .5f, q.z);
            Vector3 f = walker.forward, r = walker.right;
            Foto(nome + "_pernas_lado", alvo, r, .62f);
            float cima = nome.StartsWith("3", StringComparison.Ordinal) ? .55f : 0f;   // rampas e calombos tapam a vista rasante
            Foto(nome + "_pernas_frente", alvo, f + Vector3.up * cima, .62f);
            Foto(nome + "_pernas_tras", alvo, -f - r * .5f + Vector3.up * cima, .62f);
        }

        static void FotosChao(string nome)
        {
            Transform walker = Campo<Transform>("walker");
            Vector3 q = Campo<Transform>("pelvis").position, alvo = new Vector3(q.x, walker.position.y + .55f, q.z);
            Vector3 f = walker.forward, r = walker.right;
            Foto(nome + "_lado", alvo, r + Vector3.up * .25f, 1.05f);
            Foto(nome + "_34", alvo, f + r * .8f + Vector3.up * .45f, 1.05f);
        }
    }
}
