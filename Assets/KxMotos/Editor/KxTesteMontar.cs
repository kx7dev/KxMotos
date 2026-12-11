using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Descer e subir em TODAS as motos disponíveis, no jogo rodando (cópia de QA): para a moto, aperta F, desce, anda até o lado,
    /// aperta F e sobe. Mede a cada 2 quadros:
    /// - atravessamento: arestas da malha do piloto que cortam a malha da moto, por parte do corpo, descontado o contato normal
    ///   de estar pilotando (calça no banco, luva na manopla), e ossos (coxa, canela, pé, antebraço) que passam por dentro dela;
    /// - estalos: maior giro de um osso com pele e maior pulo de bacia, pés e mãos num quadro;
    /// - pé de apoio escorregando e sola entrando no chão;
    /// - emenda com a pilotagem e com o andar.
    /// Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteMontar.Batch -kxSaida &lt;pasta&gt; [-kxTipos 0,5] [-kxSemFotos]
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteMontar
    {
        const string Chave = "kx.teste.montar";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static string saida;
        static int ultimoQuadro = -1, tipo = -1, quadro, fase, quadroFase, erros;
        static bool fotos = true;
        static int[] so;
        static MotoController moto; static Rider piloto, garupa;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly StringBuilder csv = new StringBuilder("moto;fase;quadro;estado;tl;parte;arestas;bacia;peE;peD;maoE;maoD;lean" + Environment.NewLine);
        static readonly List<string> problemas = new List<string>();

        static KxTesteMontar()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
            Application.logMessageReceived += Console;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = false;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            Application.logMessageReceived -= Console; Application.logMessageReceived += Console;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Console(string msg, string pilha, LogType t)
        {
            if (t != LogType.Error && t != LogType.Exception && t != LogType.Assert) return;
            if (pilha != null && pilha.Contains("UnityEditor.Search")) return;
            erros++;
            if (problemas.Count < 60) problemas.Add($"console {t}: {msg.Split('\n')[0]}");
        }

        static object Campo(object o, string n) => o.GetType().GetField(n, Privado)?.GetValue(o);
        static T P<T>(string n) => (T)Campo(piloto, n);
        static string Estado() => Campo(piloto, "state").ToString();
        static void F() => typeof(MotoInput).GetField("dismountReq", Privado).SetValue(moto.input, true);

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || Rider.Instance == null) return;
                if (saida == null)
                {
                    var a = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(a, "-kxSaida"), j = Array.IndexOf(a, "-kxTipos");
                    saida = Path.GetFullPath(i >= 0 ? a[i + 1] : "Logs/Montar"); Directory.CreateDirectory(saida);
                    if (j >= 0) so = a[j + 1].Split(',').Select(int.Parse).ToArray();
                    fotos = Array.IndexOf(a, "-kxSemFotos") < 0;
                    ajustar = Array.IndexOf(a, "-kxAjustar") >= 0;
                    Time.captureFramerate = 60;
                }
                if (Time.timeScale == 0f) Time.timeScale = 1f;
                if (moto == null && !ProximaMoto()) return;
                quadro++; quadroFase++;
                if (ajustar) Ajustar(); else Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); problemas.Add("EXCEÇÃO: " + ex.Message); Finalizar(); }
        }

        static bool ProximaMoto()
        {
            do tipo++; while (tipo < KxGame.MotoNomes.Length && (!KxGame.MotoDisponivel(tipo) || so != null && !so.Contains(tipo)));
            if (tipo >= KxGame.MotoNomes.Length) { Finalizar(); return false; }
            typeof(KxGame).GetMethod("MontarMoto", Privado).Invoke(KxGame.Instance, new object[] { tipo });
            moto = KxGame.Instance.LocalMoto; piloto = Rider.Instance;
            moto.input.enabled = false;
            typeof(MotoInput).GetField("<Move>k__BackingField", Privado).SetValue(moto.input, Vector2.zero);
            piloto.ForceRide();
            if (garupa != null) Object.Destroy(garupa.gameObject);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kxGarupa") >= 0)
            {
                garupa = Rider.CreateRemote(moto.leanPivot, moto);
                garupa.SetPillion(moto);
            }
            PrepararMalhas();
            UnityEngine.Random.InitState(11);
            fase = 0; quadroFase = 0; refArestas.Clear(); m = null;
            return true;
        }

        // 0 pilotando parado · 1 descendo · 2 em pé · 3 andando até subir · 4 subindo · 5 pilotando de novo
        static readonly string[] Nomes = { "pilotando", "descer", "em_pe", "aproximar", "subir", "pilotando_depois" };
        static void Fase(int f) { fase = f; quadroFase = 0; }

        static void Passo()
        {
            string e = Estado();
            switch (fase)
            {
                case 0:
                    if (quadroFase == 1) m = new Medida { nome = Nome(0) };
                    if (quadroFase > 100 && quadroFase <= 130 && quadroFase % 5 == 0) MedirReferencia();
                    if (quadroFase == 131) { F(); m = new Medida { nome = Nome(1) }; }
                    if (e != "Riding" && quadroFase > 131) { Fase(1); goto case 1; }
                    if (quadroFase > 200) { problemas.Add($"{Nome(0)}: não desceu (ficou em {e})"); Proxima(); }
                    break;
                case 1:
                    Medir(e);
                    if (e == "Walking") { m.duracao = quadroFase / 60f; Fase(2); }
                    else if (quadroFase > 400) { problemas.Add($"{Nome(1)}: travou em {e}"); Proxima(); }
                    break;
                case 2:
                    Medir(e);   // emenda com o parado
                    if (quadroFase == 60)
                    {
                        Concluir();
                        piloto.FicarAPe(moto.transform.TransformPoint(new Vector3(-2.2f, 0f, -1.6f)), moto.transform.eulerAngles.y + 120f);
                    }
                    if (quadroFase == 75) { F(); m = new Medida { nome = Nome(4) }; Fase(3); }
                    break;
                case 3:
                    if (e == "Mounting") { Fase(4); goto case 4; }
                    if (quadroFase > 900) { problemas.Add($"{Nome(4)}: não chegou na moto (ficou em {e})"); Proxima(); }
                    break;
                case 4:
                    Medir(e);
                    if (e == "Riding") { m.duracao = quadroFase / 60f; Fase(5); }
                    else if (quadroFase > 500) { problemas.Add($"{Nome(4)}: travou em {e}"); Proxima(); }
                    break;
                case 5:
                    Medir(e);
                    if (quadroFase > 60) { Concluir(); Proxima(); }
                    break;
            }
        }

        // ------------------------------------------------------------------ ajuste automático das folgas de cada moto
        static bool ajustar, ajustaSubir = true;
        static Rider.FichaMontar melhorFicha; static float melhorCusto; static int param, sentido, voltas, avaliacoes;
        static readonly float[] passoParam = { .04f, .06f, .06f, .03f, .06f, .06f, .06f, .08f, .06f, .06f, .08f };
        static readonly float[] minimo = { -.22f, 0f, -.06f, 0f, 0f, -.12f, 0f, -.1f, -.08f, -.12f, 0f }, maximo = { .02f, .24f, .42f, .12f, .15f, .20f, .30f, .4f, .26f, .36f, .45f };
        static float escala = 1f;

        static float[] Vetor(Rider.FichaMontar f) => new[] { f.lado, f.perna, f.recuo, f.quadril, f.maoD, f.maoFrente, f.maoE, f.joelho, f.pisaFora, f.pisaFrente, f.joelhoE };
        static Rider.FichaMontar DeVetor(float[] v) => new Rider.FichaMontar(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10]);

        static void Ajustar()
        {
            if (quadroFase <= 100) return;
            if (quadroFase <= 130) { if (quadroFase % 5 == 0) MedirReferencia(); return; }
            if (quadroFase == 131)
            {
                // moto parada no descanso, posta à mão
                piloto.enabled = false; moto.enabled = false; moto.GetComponent<Rigidbody>().isKinematic = true;
                Set(moto, "parked", true); Set(moto, "lean", -moto.kickstandLean); Set(moto, "steer", 0f);
                moto.leanPivot.localRotation = Quaternion.Euler(0f, 0f, moto.kickstandLean);
                if (moto.steerPivot != null) moto.steerPivot.localRotation = Quaternion.identity;
                Set(moto, "inclinacaoDescanso", -moto.kickstandLean);
                Rider.FichaMontarTeste = null; melhorFicha = Rider.FichaDeMontar(tipo, ajustaSubir);
                { var v0 = Vetor(melhorFicha); for (int k = 0; k < v0.Length; k++) v0[k] = Mathf.Clamp(v0[k], minimo[k], maximo[k]); melhorFicha = DeVetor(v0); } Rider.FichaMontarTeste = melhorFicha;
                for (int k = 0; k < 4; k++) Custo(out _);   // a pose assenta
                melhorCusto = Custo(out string d); param = 0; sentido = 1; voltas = 0; escala = 1.6f;
                rel.AppendLine($"{tipo} {KxGame.MotoNomes[tipo]} {(ajustaSubir ? "SUBIR" : "DESCER")}: pé no chão parado {P<bool>("peNoChaoParado")}, começo {melhorCusto:F0} [{d}]");
                return;
            }
            // descida por coordenadas, um passo por quadro
            for (int n = 0; n < 2; n++)
            {
                var v = Vetor(melhorFicha);
                v[param] = Mathf.Clamp(v[param] + passoParam[param] * escala * sentido, minimo[param], maximo[param]);
                Rider.FichaMontarTeste = DeVetor(v);
                float c = Custo(out _);
                if (c < melhorCusto - .5f) { melhorCusto = c; melhorFicha = DeVetor(v); continue; }
                if (sentido > 0) { sentido = -1; continue; }
                sentido = 1;
                if (++param < passoParam.Length) continue;
                param = 0; escala *= .62f;
                if (++voltas < 5) continue;
                Rider.FichaMontarTeste = melhorFicha; melhorCusto = Custo(out string fim);
                var f = Vetor(melhorFicha);
                rel.AppendLine($"   fim {melhorCusto:F0} [{fim}]");
                foreach (var k in momentos.OrderByDescending(x => x.n).Take(7)) rel.AppendLine($"      {k.n:F0} {k.onde}");
                rel.AppendLine("FICHA " + string.Format(inv, "                ({0}, {3}) => new FichaMontar({1}),   // {2}", tipo, string.Join(", ", f.Select(x => x.ToString("0.###", inv) + "f")), KxGame.MotoNomes[tipo], ajustaSubir ? "true" : "false"));
                if (ajustaSubir) { ajustaSubir = false; quadroFase = 130; return; }
                ajustaSubir = true;
                Rider.FichaMontarTeste = null; piloto.enabled = true; moto.enabled = true; moto.GetComponent<Rigidbody>().isKinematic = false;
                Proxima(); return;
            }
        }

        static readonly List<(float n, string onde)> momentos = new List<(float, string)>();
        static void Set(object o, string n, object v) => o.GetType().GetField(n, Privado).SetValue(o, v);

        static float Custo(out string detalhe)
        {
            avaliacoes++; momentos.Clear();
            float total = 0f; var soma = new Dictionary<string, float>();
            var campoEstado = typeof(Rider).GetField("state", Privado); var late = typeof(Rider).GetMethod("LateUpdate", Privado);
            foreach (bool subir in new[] { ajustaSubir })
            {
                campoEstado.SetValue(piloto, Enum.Parse(campoEstado.FieldType, subir ? "Mounting" : "Dismounting"));
                ((Animator)Campo(piloto, "anim")).enabled = true;
                var antes = new Dictionary<string, Vector3>();
                int amostras = subir ? 42 : 40;
                for (int i = 0; i <= amostras; i++)
                {
                    float u = subir ? 1f - i / (float)amostras * .80f : .04f + i / (float)amostras * .96f;
                    Set(piloto, "tl", u); Set(piloto, "quadroPose", -1); Set(piloto, "pesoTorcaoAPe", 1f); Set(piloto, "apoioParado", P<bool>("peNoChaoParado") ? 1f : 0f);
                    late.Invoke(piloto, null);
                    foreach (string j in new[] { "calfR", "footR", "calfL", "handL", "handR" })
                    {
                        Vector3 p = P<Transform>(j).position;
                        if (antes.TryGetValue(j, out var pa))
                        {
                            float tranco = (p - pa).magnitude - .165f;   // acima disso, entre duas amostras, a perna chicoteia
                            if (tranco > 0f) { total += 260f * tranco; soma["tranco " + j] = (soma.TryGetValue("tranco " + j, out float z) ? z : 0f) + tranco * 260f; }
                        }
                        antes[j] = p;
                    }
                    foreach (var k in Arestas())
                    {
                        float extra = k.Value - (refArestas.TryGetValue(k.Key, out int r) ? r : 0) * 1.1f - 2f;
                        if (extra <= 0f) continue;
                        soma[k.Key] = (soma.TryGetValue(k.Key, out float z) ? z : 0f) + extra; total += extra; momentos.Add((extra, string.Format(inv, "{0} {1} tl{2:F2}", k.Key, subir ? "subir" : "descer", u)));
                    }
                    foreach (var (a, b, nome) in Linhas) if (Corta(P<Transform>(a).position, P<Transform>(b).position)) { total += 40f; soma["osso " + nome] = (soma.TryGetValue("osso " + nome, out float z) ? z : 0f) + 1f; }
                }
            }
            detalhe = string.Join(", ", soma.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value:F0}"));
            // prefere ficar perto do clipe original
            var v = Vetor(Rider.FichaMontarTeste ?? melhorFicha);
            return total + 60f * Mathf.Abs(v[0] + .06f) + 45f * v[1] + 60f * Mathf.Abs(v[2]) + 90f * v[3] + 45f * v[4] + 45f * Mathf.Abs(v[5]) + 45f * v[6] + 45f * Mathf.Abs(v[7]) + 45f * Mathf.Abs(v[8]) + 45f * Mathf.Abs(v[9]) + 30f * v[10];
        }

        static string Nome(int f) => $"{tipo}_{new string(KxGame.MotoNomes[tipo].Where(char.IsLetterOrDigit).ToArray())}_{Nomes[f]}";
        static void Proxima() { moto = null; }

        // ------------------------------------------------------------------ malhas
        static Scene cena; static PhysicsScene fisica;
        static readonly List<(Transform de, Transform para, MeshCollider mc)> copias = new List<(Transform, Transform, MeshCollider)>();
        static SkinnedMeshRenderer pele; static Mesh assada; static readonly List<Vector3> vs = new List<Vector3>();
        static int[] ea, eb; static string[] parte;
        static readonly string[] Partes = { "pes", "canelas", "coxas", "quadril", "tronco", "bracos", "antebracos", "maos", "cabeca" };

        static string ParteDe(string osso)
        {
            string n = osso.Replace("CC_Base_", "");
            bool T(params string[] x) => x.Any(n.Contains);
            if (T("Toe", "Foot")) return "pes";
            if (T("Calf")) return "canelas";
            if (T("Thigh")) return "coxas";
            if (T("Hip", "Pelvis")) return "quadril";
            if (T("Upperarm", "Clavicle")) return "bracos";
            if (T("Forearm")) return "antebracos";
            if (T("Hand", "Thumb", "Index", "Mid", "Ring", "Pinky")) return "maos";
            if (T("Head", "Neck", "Facial", "Eye", "Jaw", "Teeth", "Tongue")) return "cabeca";
            return "tronco";
        }

        static void PrepararMalhas()
        {
            if (!cena.IsValid())
            {
                cena = SceneManager.CreateScene("Medida da moto", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                fisica = cena.GetPhysicsScene();
            }
            foreach (var c in copias) if (c.para != null) Object.DestroyImmediate(c.para.gameObject);
            copias.Clear();
            foreach (var r in moto.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.transform.IsChildOf(piloto.transform) || garupa != null && r.transform.IsChildOf(garupa.transform)) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount < 3) continue;
                if (mf.sharedMesh.GetTopology(0) != MeshTopology.Triangles || mf.sharedMesh.vertexCount < 9) continue;
                var lod = r.GetComponentInParent<LODGroup>();
                if (lod != null && lod.GetLODs().Length > 0 && !lod.GetLODs()[0].renderers.Contains(r)) continue;
                var g = new GameObject(r.name); SceneManager.MoveGameObjectToScene(g, cena);
                var mc = g.AddComponent<MeshCollider>();
                mc.cookingOptions = MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices;
                mc.sharedMesh = mf.sharedMesh;
                copias.Add((r.transform, g.transform, mc));
            }
            pele = piloto.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh.vertexCount > 5000);
            if (assada == null) assada = new Mesh();
            if (ea == null)
            {
                var w = pele.sharedMesh.boneWeights; var b = pele.bones; var tr = pele.sharedMesh.triangles; var v0 = pele.sharedMesh.vertices;
                var la = new List<int>(); var lb = new List<int>(); var lp = new List<string>(); var vistos = new HashSet<long>();
                for (int i = 0; i < tr.Length; i += 3)
                    for (int k = 0; k < 3; k++)
                    {
                        int x = tr[i + k], y = tr[i + (k + 1) % 3]; if (x > y) (x, y) = (y, x);
                        if (!vistos.Add(((long)x << 32) | (uint)y) || (v0[x] - v0[y]).magnitude < .006f) continue;
                        la.Add(x); lb.Add(y); lp.Add(ParteDe(b[w[x].boneIndex0].name));
                    }
                ea = la.ToArray(); eb = lb.ToArray(); parte = lp.ToArray();
            }
        }

        static bool Corta(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float l = d.magnitude; if (l < 1e-5f) return false; d /= l;
            return fisica.Raycast(a, d, l, ~0, QueryTriggerInteraction.Ignore) || fisica.Raycast(b, -d, l, ~0, QueryTriggerInteraction.Ignore);
        }

        static Dictionary<string, int> Arestas()
        {
            foreach (var (de, para, _) in copias) { para.SetPositionAndRotation(de.position, de.rotation); para.localScale = de.lossyScale; }
            Physics.SyncTransforms();
            pele.BakeMesh(assada); assada.GetVertices(vs);
            var mundo = Matrix4x4.TRS(pele.transform.position, pele.transform.rotation, Vector3.one);
            for (int i = 0; i < vs.Count; i++) vs[i] = mundo.MultiplyPoint3x4(vs[i]);
            var n = Partes.ToDictionary(x => x, x => 0);
            var caixa = new Bounds(copias[0].mc.bounds.center, Vector3.zero); foreach (var c in copias) caixa.Encapsulate(c.mc.bounds);
            caixa.Expand(.02f);
            for (int i = 0; i < ea.Length; i++)
            {
                if (!caixa.Contains(vs[ea[i]]) && !caixa.Contains(vs[eb[i]])) continue;
                if (Corta(vs[ea[i]], vs[eb[i]])) n[parte[i]]++;
            }
            return n;
        }

        static readonly Dictionary<string, int> refArestas = new Dictionary<string, int>();
        static void MedirReferencia() { foreach (var k in Arestas()) refArestas[k.Key] = Mathf.Max(refArestas.TryGetValue(k.Key, out int v) ? v : 0, k.Value); }

        // ------------------------------------------------------------------ medida
        sealed class Medida
        {
            public string nome; public float duracao;
            public readonly Dictionary<string, (int n, string onde)> pior = new Dictionary<string, (int, string)>();
            public readonly Dictionary<string, int> quadrosRuins = new Dictionary<string, int>();
            public readonly Dictionary<string, (int n, string onde)> ossos = new Dictionary<string, (int, string)>();
            public (float v, string onde) giro, pulo, sola; public float escorrega; public int quadros;
        }
        static Medida m;
        static readonly Dictionary<string, Quaternion> rot = new Dictionary<string, Quaternion>();
        static readonly Dictionary<string, Vector3> pos = new Dictionary<string, Vector3>();
        static readonly HashSet<string> tirou = new HashSet<string>();

        static readonly (string a, string b, string nome)[] Linhas =
        {
            ("thighL", "calfL", "coxa E"), ("thighR", "calfR", "coxa D"), ("calfL", "footL", "canela E"), ("calfR", "footR", "canela D"),
            ("footL", "ballL", "pé E"), ("footR", "ballR", "pé D"), ("loL", "handL", "antebraço E"), ("loR", "handR", "antebraço D"), ("upL", "loL", "braço E"), ("upR", "loR", "braço D"),
        };

        static void Medir(string estado)
        {
            m.quadros++;
            float tl = P<float>("tl");
            string onde = string.Format(inv, "q{0} {1} tl{2:F2}", quadroFase, estado, tl);
            if (m.quadros == 1) { rot.Clear(); pos.Clear(); }
            // estalos, em relação à moto
            var ossosPele = pele.bones;
            foreach (var t in ossosPele)
            {
                string n = t.name;
                if (n.EndsWith("_Thigh") || n.EndsWith("_Calf") || n.EndsWith("_Upperarm") || n.EndsWith("_Forearm") || n.Contains("Share") || n.Contains("Ribs") || n.Contains("Breast") || ParteDe(n) == "maos" && !n.EndsWith("_Hand") || ParteDe(n) == "cabeca" && !n.EndsWith("Head")) continue;
                if (rot.TryGetValue(n, out var q)) { float a = Quaternion.Angle(q, t.rotation); if (a > m.giro.v) m.giro = (a, n.Replace("CC_Base_", "") + " " + onde); }
                rot[n] = t.rotation;
            }
            foreach (string n in new[] { "pelvis", "footL", "footR", "handL", "handR", "head", "calfL", "calfR" })
            {
                Vector3 p = P<Transform>(n).position;
                if (pos.TryGetValue(n, out var antes)) { float d = (p - antes).magnitude; if (d > m.pulo.v) m.pulo = (d, n + " " + onde); }
                pos[n] = p;
            }
            // solas
            foreach (string l in new[] { "L", "R" })
            {
                Transform pe = P<Transform>("foot" + l); object c = Campo(piloto, "calcado" + l);
                var am = (Vector3[])c.GetType().GetField("amostras").GetValue(c);
                float baixo = float.MaxValue; for (int i = 0; i < 26; i++) baixo = Mathf.Min(baixo, (pe.position + pe.rotation * am[i]).y);
                float chao = Chao(pe.position); if (float.IsNaN(chao)) continue;
                if (chao - baixo > m.sola.v) m.sola = (chao - baixo, l + " " + onde);
            }
            if (quadroFase % 2 == 0 && estado != "Walking" && estado != "Riding" && P<float>("pilotandoAgora") < .9f)   // nas pontas já é a pose de pilotagem, que tem teste próprio
            {
                var n = Arestas();
                foreach (var k in n)
                {
                    int extra = k.Value - Mathf.CeilToInt((refArestas.TryGetValue(k.Key, out int r) ? r : 0) * 1.15f) - 3;
                    if (extra > 0)
                    {
                        if (!m.pior.TryGetValue(k.Key, out var p) || extra > p.n) m.pior[k.Key] = (extra, onde);
                        m.quadrosRuins[k.Key] = (m.quadrosRuins.TryGetValue(k.Key, out int z) ? z : 0) + 1;
                    }
                }
                foreach (var (a, b, nome) in Linhas)
                    if (Corta(P<Transform>(a).position, P<Transform>(b).position))
                        m.ossos[nome] = (m.ossos.TryGetValue(nome, out var o) ? (o.n + 1, o.onde) : (1, onde));
                string maior = n.OrderByDescending(x => x.Value - (refArestas.TryGetValue(x.Key, out int r) ? r : 0)).First().Key;
                Vector3 V(string t) => moto.transform.InverseTransformPoint(P<Transform>(t).position);
                string S(Vector3 v) => string.Format(inv, "{0:F3} {1:F3} {2:F3}", v.x, v.y, v.z);
                csv.AppendLine(string.Format(inv, "{0};{1};{2};{3};{4:F3};{5};{6};{7};{8};{9};{10};{11};{12:F1}", tipo, Nomes[fase], quadroFase, estado, tl, maior,
                    string.Join(" ", n.Select(x => x.Value)), S(V("pelvis")), S(V("footL")), S(V("footR")), S(V("handL")), S(V("handR")), moto.Lean));
            }
            if (fotos)
            {
                int passo = fase == 1 || fase == 4 ? quadroFase / 12 : -1;
                if (passo >= 0 && quadroFase % 12 == 1 && tirou.Add(m.nome + passo)) Foto($"{m.nome}_{passo:00}");
                if ((fase == 2 || fase == 5) && (quadroFase == 8 || quadroFase == 40) && tirou.Add(m.nome + "z" + quadroFase)) Foto($"{m.nome}_z{quadroFase}");
            }
        }

        static float Chao(Vector3 p)
        {
            float y = float.NaN, menor = float.MaxValue;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * .5f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (h.distance < menor && !h.collider.transform.IsChildOf(moto.transform) && !h.collider.transform.IsChildOf(piloto.transform) && h.collider.name != "Corpo a pé" && !(h.collider is CharacterController))
                { menor = h.distance; y = h.point.y; }
            return y;
        }

        static void Concluir()
        {
            var l = new StringBuilder($"{m.nome}: {m.duracao.ToString("F2", inv)} s");
            l.Append(string.Format(inv, " | giro {0:F0}° ({1}) | pulo {2:F3} m ({3}) | sola no chão {4:F1} cm ({5})", m.giro.v, m.giro.onde, m.pulo.v, m.pulo.onde, m.sola.v * 100f, m.sola.onde));
            l.Append(" | ATRAVESSA: " + (m.pior.Count == 0 ? "nada" : string.Join(", ", m.pior.OrderByDescending(x => x.Value.n).Select(x => $"{x.Key} {x.Value.n} arestas em {m.quadrosRuins[x.Key]} medidas ({x.Value.onde})"))));
            if (m.ossos.Count > 0) l.Append(" | OSSO DENTRO: " + string.Join(", ", m.ossos.Select(x => $"{x.Key} {x.Value.n}x ({x.Value.onde})")));
            rel.AppendLine(l.ToString());
            foreach (var k in m.pior) if (k.Value.n > 25 || m.quadrosRuins[k.Key] > 6 && k.Value.n > 12) problemas.Add($"{m.nome}: {k.Key} atravessa a moto ({k.Value.n} arestas, {k.Value.onde})");
            foreach (var k in m.ossos) if (k.Value.n > 1) problemas.Add($"{m.nome}: {k.Key} por dentro da moto em {k.Value.n} medidas ({k.Value.onde})");
            if (m.giro.v > 35f) problemas.Add(string.Format(inv, "{0}: estalo de {1:F0}° ({2})", m.nome, m.giro.v, m.giro.onde));
            if (m.pulo.v > .12f) problemas.Add(string.Format(inv, "{0}: pulo de {1:F2} m num quadro ({2})", m.nome, m.pulo.v, m.pulo.onde));
            if (m.sola.v > .03f) problemas.Add(string.Format(inv, "{0}: sola {1:F1} cm dentro do chão ({2})", m.nome, m.sola.v * 100f, m.sola.onde));
        }

        // ------------------------------------------------------------------ fotos
        static Camera cam; static Light luz;
        static void Foto(string nome)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (cam == null)
            {
                cam = new GameObject("Camera montar").AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.nearClipPlane = .05f; cam.farClipPlane = 40f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.80f, .83f, .87f); cam.orthographicSize = 1.12f;
                luz = new GameObject("Luz montar").AddComponent<Light>(); luz.type = LightType.Directional; luz.intensity = 2.2f; luz.shadows = LightShadows.None;
            }
            Vector3 f = Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            Vector3 alvo = moto.transform.position + Vector3.up * .95f - r * .25f - f * .1f;
            foreach (var (s, d) in new[] { ("tras", -f + Vector3.up * .18f), ("esq", -r + Vector3.up * .15f), ("34", -f * .8f - r + Vector3.up * .45f), ("frente", f * .9f - r * .6f + Vector3.up * .25f) })
            {
                cam.transform.SetPositionAndRotation(alvo + d.normalized * 8f, Quaternion.LookRotation(-d.normalized, Vector3.up));
                luz.enabled = true; luz.transform.rotation = cam.transform.rotation * Quaternion.Euler(22f, 24f, 0f);
                const int w = 460, h = 460; cam.aspect = 1f;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32); var ant = RenderTexture.active;
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                File.WriteAllBytes(Path.Combine(saida, $"{nome}_{s}.png"), t.EncodeToPNG());
                RenderTexture.active = ant; RenderTexture.ReleaseTemporary(rt); Object.Destroy(t); luz.enabled = false;
            }
        }

        static void Finalizar()
        {
            EditorApplication.update -= Executar; Application.logMessageReceived -= Console; SessionState.EraseBool(Chave);
            rel.AppendLine(); rel.AppendLine(problemas.Count == 0 ? "RESULTADO: OK, sem problemas" : $"RESULTADO: {problemas.Count} problema(s)");
            foreach (var p in problemas) rel.AppendLine(" - " + p);
            rel.AppendLine($"erros no console: {erros}");
            if (saida != null) { File.WriteAllText(Path.Combine(saida, "relatorio.txt"), rel.ToString()); File.WriteAllText(Path.Combine(saida, "montar.csv"), csv.ToString()); }
            Debug.Log("[KxTesteMontar]\n" + rel);
            EditorApplication.Exit(problemas.Count == 0 ? 0 : 1);
        }
    }
}
