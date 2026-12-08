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
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Teste da suspensão e do piloto com o jogo rodando (MotoController, Rider e KxGame reais).
    /// Monta uma pista sintética longe do circuito: lombada de 10 cm, buraco de 8 cm, degrau de 4 cm e
    /// ondulações de 2 cm, passa por ela a 20, 40 e 60 km/h e depois faz curvas fechadas no plano.
    /// Mede, por obstáculo: tempo no ar, quanto o corpo sobe, folga/penetração dos pneus desenhados e
    /// saltos do quadril/cabeça do piloto de um quadro para o outro (o "reset" do piloto).
    /// Uso (cópia de QA, com placa de vídeo):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteSuspensao.Batch
    ///             -kxSaida &lt;pasta&gt; -kxTag antes|depois [-kxMotos 0,4,8] -logFile &lt;log&gt;
    /// Lê e devolve a moto salva (PlayerPrefs "kx_moto") ao terminar.
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteSuspensao
    {
        const string Chave = "kx.teste.suspensao";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        // pista sintética (longe do circuito do KxGame)
        static readonly Vector3 Origem = new Vector3(3000f, 0f, 0f);
        static readonly Vector3 OrigemCurva = new Vector3(3000f, 0f, 2000f);
        static readonly Vector3 OrigemMorros = new Vector3(3100f, 0f, 3000f);   // chão facetado (como a malha do terreno)
        static readonly Vector3 OrigemQueda = new Vector3(3200f, 0f, 0f);
        const float CompMorros = 1200f;
        const float ZLombada = 60f, CompLombada = 1.6f, AltLombada = 0.10f;
        const float ZBuraco = 110f, CompBuraco = 0.8f, FundoBuraco = 0.08f;
        const float ZDegrau = 160f, CompDegrau = 3f, AltDegrau = 0.04f;
        const float ZOndas = 210f, AltOnda = 0.02f;
        const float ZFim = 250f;

        struct Trecho { public string nome; public float z0, z1; }
        static readonly Trecho[] Trechos =
        {
            new Trecho { nome = "plano", z0 = 20f, z1 = 50f },
            new Trecho { nome = "lombada", z0 = ZLombada - 3f, z1 = ZLombada + 15f },
            new Trecho { nome = "buraco", z0 = ZBuraco - 3f, z1 = ZBuraco + 15f },
            new Trecho { nome = "degrau", z0 = ZDegrau - 3f, z1 = ZDegrau + 15f },
            new Trecho { nome = "ondulacoes", z0 = ZOndas - 3f, z1 = ZOndas + 15f },
        };

        sealed class Medida
        {
            public int quadros, noAr, trocasContato;
            public float maiorFolga = float.MinValue, maiorPenetracao, subidaCorpo = float.MinValue, maiorVy = float.MinValue;
            public float saltoQuadril, saltoCabeca, maiorAcelVisual;
            public int resetsPiloto, foraDaCamera;
            public float maiorPouso;
        }

        static string saida, tag;
        static int[] motos;
        static int indiceMoto, fase, quadro, ultimoQuadro = -1, motoSalva;
        static MotoController moto;
        static Rider piloto;
        static MotoInput entrada;
        static Rigidbody rb;
        static readonly StringBuilder rel = new StringBuilder();
        static StringBuilder serie;
        static bool montado; static float fixoAnt;

        // cenário atual
        static string cenario;
        static float alvoKmh, esterco, tempoCenario, yRef;
        static bool emCurva, emMorro, emQueda, jaPousou;
        static Vector3 origemAtual;
        static Quaternion rumoAtual = Quaternion.identity;
        static readonly List<(Vector3, Quaternion)> linhas = new List<(Vector3, Quaternion)>();
        static int esperaMapa;
        static readonly float[] combustivelSalvo = new float[12];
        static float parada;
        static readonly StringBuilder decolagens = new StringBuilder();

        /// <summary>Espera o mapa e escolhe linhas de 500 m sobre o gramado (malhas Terreno_*), começando no chão.</summary>
        static bool PrepararTerreno()
        {
            if (linhas.Count > 0) return true;
            var todos = Object.FindObjectsByType<MeshCollider>();
            var terrenos = todos.Where(c => c.name.StartsWith("Terreno", StringComparison.Ordinal)
                || (c.transform.parent != null && c.transform.parent.name.StartsWith("Terreno", StringComparison.Ordinal))).ToArray();
            esperaMapa++;
            if (esperaMapa % 200 == 0)
            {
                // diagnóstico: o que foi carregado (mapa e maiores colisores)
                rel.AppendLine($"[{tag}] esperando terreno: mapa {KxMapas.Atual}, pronto {KxMapas.Pronto}, {todos.Length} MeshColliders");
                foreach (var c in todos.OrderByDescending(c => c.bounds.size.x * c.bounds.size.z).Take(8))
                    rel.AppendLine($"    {c.name} (pai {c.transform.parent?.name}) {c.bounds.size}");
                if (esperaMapa >= 1200) throw new InvalidOperationException("O mapa não tem malhas Terreno_*.");
            }
            if (terrenos.Length == 0) return false;
            var rnd = new System.Random(7);
            var conjunto = new HashSet<Collider>(terrenos);
            foreach (var t in terrenos.OrderByDescending(c => c.bounds.size.x * c.bounds.size.z).Take(4))
                for (int k = 0, achadas = 0; k < 30 && achadas < 2; k++)
                {
                    var b = t.bounds;
                    float ang = (float)rnd.NextDouble() * 360f;
                    var rumo = Quaternion.Euler(0f, ang, 0f);
                    Vector3 c = b.center + new Vector3((float)(rnd.NextDouble() - .5) * b.size.x * .3f, 0f, (float)(rnd.NextDouble() - .5) * b.size.z * .3f);
                    Vector3 ini = c - rumo * Vector3.forward * 150f;
                    if (!Physics.Raycast(new Vector3(ini.x, b.max.y + 50f, ini.z), Vector3.down, out var h, b.size.y + 200f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                    if (!conjunto.Contains(h.collider) || h.normal.y < .9f) continue;
                    linhas.Add((h.point, rumo)); achadas++;
                }
            rel.AppendLine($"[{tag}] mapa: {terrenos.Length} malhas Terreno_*, {linhas.Count} linhas de teste");
            foreach (var (o, r) in linhas) rel.AppendLine(string.Format(inv, "  linha em ({0:F0}; {1:F1}; {2:F0}) rumo {3:F0}°", o.x, o.y, o.z, r.eulerAngles.y));
            return linhas.Count > 0;
        }
        static Camera camJogo;
        static readonly Dictionary<string, Medida> medidas = new Dictionary<string, Medida>();
        static Vector3 quadrilAnt, cabecaAnt; static bool temAnt; static bool contatoAnt; static float visYAnt, visVAnt; static int visN;
        static readonly Queue<(float z, string trecho)> fila = new Queue<(float, string)>();

        // -kxCidade: roda no mapa da cidade, em linhas retas sobre as malhas Terreno_* (o gramado ondulado real)
        static readonly bool naCidade = Array.IndexOf(Environment.GetCommandLineArgs(), "-kxCidade") >= 0;

        static KxTesteSuspensao()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = naCidade;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = naCidade;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static T Campo<T>(object o, string nome) => (T)o.GetType().GetField(nome, Privado).GetValue(o);
        static void Definir(object o, string nome, object valor) => o.GetType().GetField(nome, Privado).SetValue(o, valor);
        static void Entrada(string prop, float v) =>
            typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado).SetValue(entrada, v);
        static string EstadoPiloto() => typeof(Rider).GetField("state", Privado).GetValue(piloto).ToString();

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || Rider.Instance == null) return;
                if (saida == null) Iniciar();
                quadro++;
                switch (fase)
                {
                    case 0: TrocarSeNecessario(); return;
                    case 1: Rodar(); return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                rel.AppendLine("ERRO: " + ex);
                Finalizar(1);
            }
        }

        static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kxSaida"), j = Array.IndexOf(args, "-kxTag"), m = Array.IndexOf(args, "-kxMotos");
            saida = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/Suspensao");
            tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
            motoSalva = PlayerPrefs.GetInt("kx_moto", KxGame.MotoXJ6F);
            // O combustível fica nos PlayerPrefs do editor, que a cópia de QA divide com o projeto do usuário
            // (mesma empresa/produto): guarda tudo e devolve no fim; durante o teste o tanque fica cheio.
            for (int k = 0; k < 12; k++)
                combustivelSalvo[k] = PlayerPrefs.HasKey("kx_combustivel_" + k) ? PlayerPrefs.GetFloat("kx_combustivel_" + k) : float.NaN;
            motos = m >= 0 && m + 1 < args.Length
                ? args[m + 1].Split(',').Select(s => int.Parse(s.Trim(), inv)).ToArray()
                : new[] { KxGame.MotoAtual };
            Directory.CreateDirectory(saida);
            Time.captureFramerate = Mathf.RoundToInt(1f / Time.fixedDeltaTime);   // um passo de física por quadro
            MontarPista();
            rel.AppendLine($"[{tag}] passo de física {Time.fixedDeltaTime * 1000f:F0} ms; motos {string.Join(",", motos)}");
            rel.AppendLine("moto;cenario;trecho;quadros;no_ar_ms;trocas_contato;folga_pneu_max_mm;penetracao_pneu_max_mm;subida_corpo_mm;vy_max_ms;acel_visual_max_g;salto_quadril_mm;salto_cabeca_mm;resets_piloto;fora_da_camera;pouso_max_ms");
        }

        // ------------------------------------------------------------------ pista
        static void MontarPista()
        {
            var raiz = new GameObject("PistaTesteSuspensao").transform;
            Caixa(raiz, "Piso A", Origem + new Vector3(0f, -0.5f, (-20f + ZBuraco) * .5f), new Vector3(10f, 1f, ZBuraco + 20f));
            Caixa(raiz, "Fundo do buraco", Origem + new Vector3(0f, -0.5f - FundoBuraco, ZBuraco + CompBuraco * .5f), new Vector3(10f, 1f, CompBuraco + .02f));
            float zb = ZBuraco + CompBuraco;
            Caixa(raiz, "Piso B", Origem + new Vector3(0f, -0.5f, (zb + 400f) * .5f), new Vector3(10f, 1f, 400f - zb));
            Caixa(raiz, "Degrau", Origem + new Vector3(0f, AltDegrau * .5f - .5f, ZDegrau + CompDegrau * .5f), new Vector3(10f, 1f, CompDegrau));
            for (int k = 0; k < 6; k++)
                Caixa(raiz, "Onda " + k, Origem + new Vector3(0f, AltOnda - .5f, ZOndas + k * .6f + .125f), new Vector3(10f, 1f, .25f));
            Lombada(raiz, Origem + new Vector3(0f, 0f, ZLombada));
            Caixa(raiz, "Plano das curvas", OrigemCurva + new Vector3(0f, -0.5f, 0f), new Vector3(400f, 1f, 400f));
            Caixa(raiz, "Plano da queda", OrigemQueda + new Vector3(0f, -0.5f, 100f), new Vector3(20f, 1f, 260f));
            Morros(raiz);
        }

        /// <summary>Altura dos morros: duas ondulações (1,2 m / 60 m e 0,5 m / 23 m) mais rugosidade de 4 cm.</summary>
        static float AlturaMorro(float z) => z < 20f ? 0f
            : Mathf.InverseLerp(20f, 60f, z) * (1.2f * Mathf.Sin(2f * Mathf.PI * z / 60f) + .5f * Mathf.Sin(2f * Mathf.PI * z / 23f + 1f))
              + .04f * Mathf.Sin(z * 1.7f) * Mathf.Sin(z * .63f);

        /// <summary>Faixa de 12 m em triângulos de 4 m (as arestas são quebras de inclinação, como no terreno do mapa).</summary>
        static void Morros(Transform pai)
        {
            const float passo = 4f, largura = 12f;
            int n = Mathf.CeilToInt(CompMorros / passo);
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float z = i * passo, y = AlturaMorro(z);
                v.Add(new Vector3(-largura * .5f, y, z)); v.Add(new Vector3(largura * .5f, y, z));
            }
            for (int i = 0; i < n; i++) { int a = i * 2; t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            var malha = new Mesh { name = "Morros", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            malha.SetVertices(v); malha.SetTriangles(t, 0); malha.RecalculateNormals();
            if (malha.normals[0].y < 0f) { t.Reverse(); malha.SetTriangles(t, 0); malha.RecalculateNormals(); }
            var g = new GameObject("Morros");
            g.transform.SetParent(pai, false); g.transform.position = OrigemMorros;
            g.AddComponent<MeshFilter>().sharedMesh = malha;
            g.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            g.AddComponent<MeshCollider>().sharedMesh = malha;
        }

        static void Caixa(Transform pai, string nome, Vector3 centro, Vector3 tamanho)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = nome; g.transform.SetParent(pai, false);
            g.transform.position = centro; g.transform.localScale = tamanho;
        }

        /// <summary>Lombada em perfil seno² (10 cm de altura, 1,6 m de comprimento), malha só da face de cima.</summary>
        static void Lombada(Transform pai, Vector3 inicio)
        {
            const int N = 32; const float L = 10f;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float s = CompLombada * i / N, h = AltLombada * Mathf.Pow(Mathf.Sin(Mathf.PI * s / CompLombada), 2f);
                v.Add(new Vector3(-L * .5f, h + .001f, s)); v.Add(new Vector3(L * .5f, h + .001f, s));
            }
            for (int i = 0; i < N; i++) { int a = i * 2; t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            var malha = new Mesh { name = "Lombada" };
            malha.SetVertices(v); malha.SetTriangles(t, 0); malha.RecalculateNormals();
            if (malha.normals[N].y < 0f) { t.Reverse(); malha.SetTriangles(t, 0); malha.RecalculateNormals(); }
            var g = new GameObject("Lombada");
            g.transform.SetParent(pai, false); g.transform.position = inicio;
            g.AddComponent<MeshFilter>().sharedMesh = malha;
            g.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            g.AddComponent<MeshCollider>().sharedMesh = malha;
        }

        // ------------------------------------------------------------------ roteiro
        static void TrocarSeNecessario()
        {
            if (indiceMoto >= motos.Length) { Finalizar(0); return; }
            int alvo = motos[indiceMoto];
            if (KxGame.Instance.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo && quadro < 5) { KxGame.Instance.TrocarMoto(alvo); return; }
            if (KxGame.MotoAtual != alvo) return;
            if (quadro < 20) return;
            if (naCidade && !PrepararTerreno()) { quadro = 10; return; }
            moto = KxGame.Instance.LocalMoto; piloto = Rider.Instance; entrada = moto.input;
            rb = moto.GetComponent<Rigidbody>();
            entrada.enabled = false;
            piloto.ForceRide();
            fila.Clear();
            if (naCidade)
            {
                for (int l = 0; l < linhas.Count; l++) foreach (var kmh in new[] { 100f, 130f, 160f }) fila.Enqueue((kmh, "terreno" + l));
                ProximoCenario(); fase = 1; return;
            }
            foreach (var kmh in new[] { 20f, 40f, 60f }) fila.Enqueue((kmh, "reta"));
            fila.Enqueue((30f, "curva_dir")); fila.Enqueue((50f, "curva_esq")); fila.Enqueue((45f, "zigue"));
            fila.Enqueue((50f, "queda"));
            foreach (var kmh in new[] { 100f, 130f, 160f }) fila.Enqueue((kmh, "morros"));
            ProximoCenario();
            fase = 1;
        }

        static void ProximoCenario()
        {
            if (fila.Count == 0)
            {
                indiceMoto++; fase = 0; quadro = 0;
                return;
            }
            var (kmh, nome) = fila.Dequeue();
            cenario = nome == "reta" || nome == "morros" || nome.StartsWith("terreno") ? $"{nome}_{kmh:F0}" : nome;
            alvoKmh = kmh; emCurva = nome.StartsWith("curva") || nome == "zigue"; tempoCenario = 0f;
            emMorro = nome == "morros" || nome.StartsWith("terreno"); emQueda = nome == "queda"; jaPousou = false;
            origemAtual = emMorro ? OrigemMorros : emQueda ? OrigemQueda : emCurva ? OrigemCurva : Origem;
            rumoAtual = Quaternion.identity;
            if (nome.StartsWith("terreno")) { var (o, r) = linhas[int.Parse(nome.Substring(7), inv)]; origemAtual = o; rumoAtual = r; }
            esterco = nome == "curva_dir" ? .55f : nome == "curva_esq" ? -.55f : 0f;
            Vector3 p = emCurva ? OrigemCurva + new Vector3(-60f, 0f, -60f) : origemAtual;
            if (moto.Tanque != null) moto.Tanque.litros = moto.Tanque.capacidade;
            moto.ResetTo(p + Vector3.up * (emQueda ? 1.5f : .035f), rumoAtual);
            piloto.ForceRide();
            float v = kmh / 3.6f;
            Definir(moto, "forwardSpeed", v);
            rb.linearVelocity = rumoAtual * Vector3.forward * v;
            if (emCurva || emMorro || emQueda) medidas[cenario] = new Medida();
            else foreach (var t in Trechos) { var md = new Medida(); medidas[cenario + "|" + t.nome] = md; nomeTrecho[md] = t.nome; }
            baseFolga[0] = baseFolga[1] = 0f; nBase[0] = nBase[1] = 0;
            temAnt = false; visN = 0; yRef = float.NaN; parada = 0f;
            serie = new StringBuilder("t;z;kmh;contato;contato_f;contato_t;comp_f_mm;comp_t_mm;corpo_y_mm;vy;folga_f_mm;folga_t_mm;lean;heave_mm;quadril_x_mm;quadril_y_mm;quadril_z_mm;estado\n");
            Debug.Log($"[KxTesteSuspensao] moto {KxGame.MotoAtual} cenário {cenario}");
        }

        static void Rodar()
        {
            float dt = Time.fixedDeltaTime;
            tempoCenario += dt;
            Vector3 pos = rb.position;
            float kmh = moto.SpeedKmh;

            // piloto automático: segura a velocidade e a faixa (ou o esterço da curva)
            float erro = alvoKmh - kmh;
            Entrada("Throttle", Mathf.Clamp01(.25f + erro * .12f));
            Entrada("Brake", erro < -6f ? Mathf.Clamp01(-erro * .05f) : 0f);
            if (cenario == "zigue") esterco = .45f * Mathf.Sign(Mathf.Sin(tempoCenario * Mathf.PI / 1.6f));
            if (emCurva) Entrada("Steer", esterco);
            else
            {
                float rumo = Vector3.SignedAngle(rumoAtual * Vector3.forward, Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up), Vector3.up);
                float lateral = Vector3.Dot(pos - origemAtual, rumoAtual * Vector3.right);
                Entrada("Steer", Mathf.Clamp(-.35f * lateral - .05f * rumo, -.4f, .4f));
            }

            Amostrar(pos, kmh);

            bool acabou = emCurva ? tempoCenario > 7f
                : emMorro ? Vector3.Dot(pos - origemAtual, rumoAtual * Vector3.forward) > (naCidade ? 450f : CompMorros - 30f) || tempoCenario > 60f
                : emQueda ? tempoCenario > 4f
                : pos.z > Origem.z + ZFim || tempoCenario > 40f;
            if (moto.Fallen || moto.Crashed) { rel.AppendLine($"{KxGame.MotoAtual};{cenario};CAIU em z={pos.z - Origem.z:F1}"); acabou = true; }
            parada = kmh < 2f && !emQueda ? parada + dt : 0f;
            if (parada > 2f) { rel.AppendLine($"{KxGame.MotoAtual};{cenario};PAROU (obstáculo) em {Vector3.Dot(pos - origemAtual, rumoAtual * Vector3.forward):F0} m"); acabou = true; }
            if (!acabou) return;
            File.WriteAllText(Path.Combine(saida, $"serie_{tag}_m{KxGame.MotoAtual}_{cenario}.csv"), serie.ToString());
            foreach (var kv in medidas.Where(k => k.Key.StartsWith(cenario, StringComparison.Ordinal)).ToList())
            {
                var md = kv.Value;
                string trecho = kv.Key.Contains("|") ? kv.Key.Split('|')[1] : "-";
                rel.AppendLine(string.Format(inv, "{0};{1};{2};{3};{4:F0};{5};{6:F1};{7:F1};{8:F1};{9:F2};{10:F2};{11:F1};{12:F1};{13}",
                    KxGame.MotoAtual, cenario, trecho, md.quadros, md.noAr * dt * 1000f, md.trocasContato,
                    md.maiorFolga * 1000f, md.maiorPenetracao * 1000f, md.subidaCorpo * 1000f, md.maiorVy,
                    md.maiorAcelVisual / 9.81f, md.saltoQuadril * 1000f, md.saltoCabeca * 1000f, md.resetsPiloto)
                    + string.Format(inv, ";{0};{1:F2}", md.foraDaCamera, md.maiorPouso));
                medidas.Remove(kv.Key);
            }
            ProximoCenario();
        }

        static void Amostrar(Vector3 pos, float kmh)
        {
            float z = Vector3.Dot(pos - origemAtual, rumoAtual * Vector3.forward);
            Medida md = null;
            if (emCurva) { if (tempoCenario > 1f) md = medidas[cenario]; }
            else if (emMorro) { if (z > 20f) md = medidas[cenario]; }
            else if (emQueda) { if (moto.Grounded) jaPousou = true; if (jaPousou) md = medidas[cenario]; }
            else foreach (var t in Trechos) if (z >= t.z0 && z < t.z1) { md = medidas[cenario + "|" + t.nome]; break; }

            // corpo: altura em relação ao chão plano medido no início
            if (float.IsNaN(yRef) && tempoCenario > .5f && z < 50f && !emQueda) yRef = pos.y;
            if (emQueda && jaPousou && float.IsNaN(yRef) && tempoCenario > 3f) yRef = pos.y;
            bool contato = moto.Grounded;
            var contatoSusp = Campo<bool[]>(moto, "contatoSusp");
            var comp = Campo<float[]>(moto, "compressaoSusp");

            // pneus desenhados: folga (+) ou penetração (-) entre a borracha e o chão logo abaixo
            float[] folga = new float[2];
            float lean = moto.Lean, crown = moto.tireCrown, R = moto.wheelRadius;
            for (int i = 0; i < 2 && i < moto.wheelVisuals.Length; i++)
            {
                // envoltória do pneu: altura que o centro da roda teria encostando no chão (esfera do raio da roda)
                var w = moto.wheelVisuals[i];
                float encosta = CentroEncostado(w.position, R);
                float bruto = float.IsNaN(encosta) ? float.NaN
                    : w.position.y - encosta - (R - crown) * (Mathf.Cos(lean * Mathf.Deg2Rad) - 1f);
                if (!float.IsNaN(bruto) && md != null && kvTrecho(md) == "plano" && emCurva == false) { baseFolga[i] += bruto; nBase[i]++; }
                folga[i] = float.IsNaN(bruto) ? float.NaN : bruto - (nBase[i] > 0 ? baseFolga[i] / nBase[i] : 0f);
            }

            // piloto: quadril e cabeça no espaço da moto inclinada (o que se vê como "pulo" do corpo)
            Transform pelvis = Campo<Transform>(piloto, "pelvis"), head = Campo<Transform>(piloto, "head");
            Vector3 quadril = moto.leanPivot.InverseTransformPoint(pelvis.position);
            Vector3 cabeca = moto.leanPivot.InverseTransformPoint(head.position);
            bool pose = Campo<bool>(piloto, "posePiloto");
            float visY = moto.leanPivot.position.y;

            if (md != null)
            {
                md.quadros++;
                if (!contato) md.noAr++;
                if (md.quadros > 1 && contato != contatoAnt) md.trocasContato++;
                for (int i = 0; i < 2; i++)
                    if (!float.IsNaN(folga[i]))
                    {
                        md.maiorFolga = Mathf.Max(md.maiorFolga, folga[i]);
                        md.maiorPenetracao = Mathf.Max(md.maiorPenetracao, -folga[i]);
                    }
                if (emMorro || emQueda)
                {
                    // chassi acima da posição de repouso sobre o chão logo abaixo (morros/queda não têm altura fixa)
                    float chao = Chao(pos);
                    if (!float.IsNaN(chao)) md.subidaCorpo = Mathf.Max(md.subidaCorpo, pos.y - chao + Campo<float>(moto, "offsetRepouso"));
                }
                else if (!float.IsNaN(yRef)) md.subidaCorpo = Mathf.Max(md.subidaCorpo, pos.y - yRef);
                md.maiorVy = Mathf.Max(md.maiorVy, rb.linearVelocity.y);
                if (temAnt)
                {
                    md.saltoQuadril = Mathf.Max(md.saltoQuadril, (quadril - quadrilAnt).magnitude);
                    md.saltoCabeca = Mathf.Max(md.saltoCabeca, (cabeca - cabecaAnt).magnitude);
                }
                if (!pose && EstadoPiloto() == "Riding") md.resetsPiloto++;
                // a moto continua no quadro da câmera de perseguição?
                if (camJogo == null) { var cc = Object.FindAnyObjectByType<ChaseCamera>(); if (cc != null) camJogo = cc.GetComponent<Camera>(); }
                if (camJogo != null && kmh > 5f)   // parada contra um muro a câmera encosta nele: não é seguimento
                {
                    Vector3 vp = camJogo.WorldToViewportPoint(moto.leanPivot.position + moto.leanPivot.up * .6f);
                    if (vp.z <= 0f || vp.x < .03f || vp.x > .97f || vp.y < .03f || vp.y > .97f) md.foraDaCamera++;
                }
                if (!contato && rb.linearVelocity.y < 0f) md.maiorPouso = Mathf.Max(md.maiorPouso, -rb.linearVelocity.y);
                if (visN >= 2)
                {
                    float vVis = (visY - visYAnt) / Time.deltaTime;
                    md.maiorAcelVisual = Mathf.Max(md.maiorAcelVisual, Mathf.Abs(vVis - visVAnt) / Time.deltaTime);
                }
            }
            // decolagens: ângulo entre a velocidade e o chão embaixo (o que provocou o voo)
            if (!contato && contatoAnt && emMorro)
            {
                Vector3 v = rb.linearVelocity;
                if (Physics.Raycast(pos + Vector3.up, Vector3.down, out var hc, 60f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                {
                    float alfa = Mathf.Asin(Mathf.Clamp(Vector3.Dot(v.normalized, hc.normal), -1f, 1f)) * Mathf.Rad2Deg;
                    // chão 3 m à frente: degrau/queda?
                    Vector3 frente = pos + Vector3.ProjectOnPlane(v, Vector3.up).normalized * 3f;
                    float queda = Physics.Raycast(frente + Vector3.up * 2f, Vector3.down, out var hf, 80f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hc.point.y - hf.point.y : float.NaN;
                    decolagens.AppendLine(string.Format(inv, "{0};{1};z={2:F0};kmh={3:F0};vy={4:F2};alfa={5:F1};normal_y={6:F3};desce_em_3m={7:F2};chao={8}",
                        KxGame.MotoAtual, cenario, z, kmh, v.y, alfa, hc.normal.y, queda, hc.collider.name));
                }
            }
            if (visN >= 1) visVAnt = (visY - visYAnt) / Time.deltaTime;
            visYAnt = visY; visN++;
            quadrilAnt = quadril; cabecaAnt = cabeca; temAnt = true; contatoAnt = contato;

            int passos = Mathf.RoundToInt((Time.fixedTime - fixoAnt) / Time.fixedDeltaTime); fixoAnt = Time.fixedTime;
            serie.AppendLine(string.Format(inv, "{0:F2};{1:F2};{2:F1};{3};{4};{5};{6:F1};{7:F1};{8:F1};{9:F3};{10:F1};{11:F1};{12:F1};{13:F1};{14:F1};{15:F1};{16:F1};{17}",
                tempoCenario, z, kmh, contato ? 1 : 0, contatoSusp[0] ? 1 : 0, contatoSusp[1] ? 1 : 0, comp[0] * 1000f, comp[1] * 1000f,
                float.IsNaN(yRef) ? 0f : (pos.y - yRef) * 1000f, rb.linearVelocity.y, folga[0] * 1000f, folga[1] * 1000f, lean,
                moto.MovimentoSuspensao * 1000f, quadril.x * 1000f, quadril.y * 1000f, quadril.z * 1000f, EstadoPiloto())
                + string.Format(inv, ";{0};{1:F3};{2:F1};{3:F1};{4:F1};{5:F1};{6:F3};{7:F3}", passos,
                    Campo<float>(piloto, "dynBody"), Campo<MolejoPG2>(piloto, "molejo").Quadril.z * 1000f,
                    Campo<Vector3>(piloto, "quadrilCurva").z * 1000f, Campo<float>(piloto, "encaixeLongitudinal") * 1000f,
                    Campo<float>(piloto, "aberturaAssento") * 1000f, Campo<float>(piloto, "footDrag"), Campo<float>(piloto, "reverseU")));
        }

        static float CentroEncostado(Vector3 p, float R)
        {
            foreach (var h in Physics.SphereCastAll(p + Vector3.up * 1.0f, R, Vector3.down, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.transform.IsChildOf(moto.transform)) continue;
                if (piloto != null && h.collider.transform.IsChildOf(piloto.transform)) continue;
                if (h.distance <= 0f) continue;
                return p.y + 1.0f - h.distance;
            }
            return float.NaN;
        }
        static readonly float[] baseFolga = new float[2]; static readonly int[] nBase = new int[2];
        static readonly Dictionary<Medida, string> nomeTrecho = new Dictionary<Medida, string>();
        static string kvTrecho(Medida m) => nomeTrecho.TryGetValue(m, out var n) ? n : "";

        static float Chao(Vector3 p)
        {
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 1.5f, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.transform.IsChildOf(moto.transform)) continue;
                if (piloto != null && h.collider.transform.IsChildOf(piloto.transform)) continue;
                return h.point.y;
            }
            return float.NaN;
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            if (PlayerPrefs.GetInt("kx_moto", motoSalva) != motoSalva) { PlayerPrefs.SetInt("kx_moto", motoSalva); PlayerPrefs.Save(); }
            for (int k = 0; k < 12; k++)
            {
                string chave = "kx_combustivel_" + k;
                if (float.IsNaN(combustivelSalvo[k])) PlayerPrefs.DeleteKey(chave); else PlayerPrefs.SetFloat(chave, combustivelSalvo[k]);
            }
            // a moto ainda viva salva o tanque ao sair: deixa nele o valor original
            var m = KxGame.Instance != null ? KxGame.Instance.LocalMoto : null;
            if (m != null && m.Tanque != null && KxGame.MotoAtual >= 0 && KxGame.MotoAtual < 12 && !float.IsNaN(combustivelSalvo[KxGame.MotoAtual]))
                m.Tanque.litros = combustivelSalvo[KxGame.MotoAtual];
            PlayerPrefs.Save();
            try { File.WriteAllText(Path.Combine(saida, $"suspensao_{tag}.txt"), rel.ToString()); } catch (IOException) { }
            try { if (decolagens.Length > 0) File.WriteAllText(Path.Combine(saida, $"decolagens_{tag}.txt"), decolagens.ToString()); } catch (IOException) { }
            Debug.Log(rel.ToString());
            EditorApplication.Exit(codigo);
        }
    }
}
