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
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Bancada do molejo: pilota cada moto com a física real (MotoController, suspensão, grau, quebrão) e grava,
    /// quadro a quadro, a posição de cada osso no referencial da moto, os erros de contato e a câmera.
    /// Injeta comandos de entrada e prepara posições iniciais para cenários repetíveis.
    ///   Unity -batchmode -projectPath QA -executeMethod KxMotos.KxTesteCorpoSolto.Batch -kxSaida pasta
    ///   -kxMotos 0,5 (padrão: todas as disponíveis)  -kxFases grau,quebrao (padrão: todas)  -kxFps 60
    ///   -kxFotos (amostras em JPG)  -kxVideo (uma imagem a cada dois quadros)  -kxGarupa  -kxFpsVariavel  -kxRemotos 14
    /// Tools/Molejo/analisar.py resume os CSVs e verifica os critérios numéricos.
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteCorpoSolto
    {
        const string Chave = "kx.teste.corpo.solto";
        const BindingFlags P = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static readonly string[] args = Environment.GetCommandLineArgs();
        static readonly FieldInfo modoLegado = typeof(Rider).GetField("MolejoLegadoNaBancada", P);

        sealed class Fase { public string nome; public float dur; public Action<float> comando; public Action iniciar; }
        static List<Fase> fases;
        static int iMoto = -1, iFase, ultimo = -1, quadrosFase;
        static float tFase;
        static int[] motos;
        static MotoController moto; static Rider piloto, garupa; static Rigidbody rb;
        static ChaseCamera cameraJogo;
        static string saida; static StreamWriter csv; static bool video, fotos;
        static string[] fasesComFotos;
        static Camera cam; static Transform pista;
        static readonly string[] ossos = { "pelvis","spine1","spine2","spine3","neck","head","clavL","clavR","upL","upR","loL","loR","handL","handR","thighL","thighR","calfL","calfR","footL","footR" };
        static Transform[] t, ossosGarupa;
        static readonly System.Random sorteio = new System.Random(7);
        static readonly int[] fpsVariaveis = { 24, 38, 60, 93, 120, 144 };
        static readonly int[] fimSegmento = { 10, 12, 11, 13, 16, 18, 17, 19 };
        static readonly int[] inicioSegmento = { 8, 10, 9, 11, 14, 16, 15, 17 };
        static readonly float[] segmentos = new float[8];
        static readonly List<Mesh> malhas = new List<Mesh>();
        static readonly List<(MotoController moto, Rider piloto, Vector3 distancia)> remotos = new();
        static Material materialPista;
        static float tempoLimite;
        static float ultimaFoto;
        static float inicioAr;
        static bool registrouAr, registrouPouso;
        static float proximoPacote;
        static int quantosRemotos;
        static Recorder registroMola, registroPose;

        static string Arg(string nome, string padrao = null) { int i = Array.IndexOf(args, nome); return i >= 0 && i + 1 < args.Length ? args[i + 1] : padrao; }
        static bool Tem(string nome) => Array.IndexOf(args, nome) >= 0;

        static KxTesteCorpoSolto()
        {
            if (Application.isBatchMode && Tem("-kxAntigo")) modoLegado?.SetValue(null, true);
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            tempoLimite = (float)EditorApplication.timeSinceStartup + 120f;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Só em batchmode, numa cópia de QA.");
            if (Application.productName.IndexOf("QA", StringComparison.OrdinalIgnoreCase) < 0 && !Application.dataPath.Contains("QA"))
                throw new InvalidOperationException("Este ensaio exige a cópia de QA (produto atual: " + Application.productName + ").");
            KxGame.ModoCidade = false;
            tempoLimite = (float)EditorApplication.timeSinceStartup + 120f;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimo) return;
            ultimo = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || Rider.Instance == null)
                {
                    if (EditorApplication.timeSinceStartup > tempoLimite) throw new TimeoutException("A sessão de jogo não inicializou.");
                    return;
                }
                if (saida == null) Preparar();
                if (moto == null) { ProximaMoto(); return; }
                AtualizarRemotos();
                Gravar();
                tFase += Time.deltaTime; quadrosFase++;
                if (tFase >= fases[iFase].dur) { iFase++; tFase = 0f; quadrosFase = 0; if (iFase < fases.Count) Iniciar(); }
                if (iFase >= fases.Count) { moto = null; return; }
                if (Time.captureFramerate > 0 && Tem("-kxFpsVariavel")) Time.captureFramerate = fpsVariaveis[sorteio.Next(fpsVariaveis.Length)];
                fases[iFase].comando(tFase);
            }
            catch (Exception ex) { Debug.LogException(ex); Finalizar(1); }
        }

        static void Preparar()
        {
            saida = Path.GetFullPath(Arg("-kxSaida", "Logs/CorpoSolto")); Directory.CreateDirectory(saida);
            int fps = int.Parse(Arg("-kxFps", "60"), inv);
            if (fps < 15 || fps > 240) throw new ArgumentOutOfRangeException(nameof(fps));
            Time.captureFramerate = fps;
            video = Tem("-kxVideo"); fotos = Tem("-kxFotos");
            fasesComFotos = Arg("-kxFotosFases")?.Split(',');
            quantosRemotos = int.Parse(Arg("-kxRemotos", "0"), inv);
            if (quantosRemotos < 0 || quantosRemotos > 14) throw new ArgumentOutOfRangeException(nameof(quantosRemotos));
            csv = new StreamWriter(Path.Combine(saida, "corpo.csv"));
            var sb = new StringBuilder("moto;fase;t;tf;kmh;grau;lean;steer;gas;freio;chao;");
            foreach (var o in ossos) sb.Append($"{o}_x;{o}_y;{o}_z;");
            sb.Append("troncoP;troncoR;troncoY;cabP;cabR;cabY;pulsoL;pulsoR;peL;peR;gluZ;gluF;cotL;cotR;camx;camy;camz;camP;camY;camR;molejo_ms;");
            sb.Append("dt;montado;queda;motor;derrapagem;re;fp;maoLAtiva;maoRAtiva;peLAtivo;peRAtivo;bancoMedido;variacaoOssoMm;garupa;garupaMaoL;garupaMaoR;garupaPeL;garupaPeR;distJoelhoLm;distJoelhoRm;garupaTroncoP;garupaTroncoR;garupaPelveX;garupaPelveY;garupaPelveZ;reset;pose_ms;amostras_mola;amostras_pose");
            csv.WriteLine(sb);
            motos = Arg("-kxMotos") is string m ? m.Split(',').Select(int.Parse).ToArray()
                : Enumerable.Range(0, KxGame.MotoNomes.Length).Where(KxGame.MotoDisponivel).ToArray();
            var filtro = Arg("-kxFases")?.Split(',');
            fases = Roteiro().Where(f => filtro == null || filtro.Contains(f.nome)).ToList();
            if (motos.Length == 0 || motos.Any(i => i < 0 || i >= KxGame.MotoNomes.Length || !KxGame.MotoDisponivel(i)))
                throw new ArgumentException("Informe apenas IDs de motos disponíveis.");
            if (fases.Count == 0 || filtro != null && filtro.Any(n => !fases.Any(f => f.nome == n)))
                throw new ArgumentException("O filtro inclui fase inexistente.");
            string grausDeFps = Tem("-kxFpsVariavel") ? "variável" : fps.ToString(inv);
            File.WriteAllLines(Path.Combine(saida, "ensaio.txt"), new[] {
                $"Unity {Application.unityVersion}", $"FPS: {grausDeFps}",
                $"Motos: {string.Join(", ", motos)}", $"Fases: {string.Join(", ", fases.Select(f => f.nome))}",
                $"Garupa: {Tem("-kxGarupa")}", $"GPU: {SystemInfo.graphicsDeviceName}",
                $"Modo legado solicitado: {Tem("-kxAntigo")}", $"Passo fixo: {Time.fixedDeltaTime.ToString(inv)} s",
                $"Remotos simulados com snapshots a 20 Hz (sem transporte): {quantosRemotos}"
            });
            modoLegado?.SetValue(null, Tem("-kxAntigo"));
            registroMola = Recorder.Get("KxMotos.MolejoCorporal");
            registroPose = Recorder.Get("KxMotos.PoseOcupante");
            if (registroMola.isValid) registroMola.enabled = true;
            if (registroPose.isValid) registroPose.enabled = true;
        }

        static void ProximaMoto()
        {
            foreach (var remoto in remotos) Object.Destroy(remoto.moto.gameObject);
            remotos.Clear();
            if (garupa != null) { garupa.SetPillion(null); Object.Destroy(garupa.gameObject); garupa = null; }
            iMoto++;
            if (iMoto >= motos.Length) { Finalizar(0); return; }
            int tipo = motos[iMoto];
            KxGame.Instance.GetType().GetMethod("MontarMoto", P).Invoke(KxGame.Instance, new object[] { tipo });
            moto = KxGame.Instance.LocalMoto; piloto = Rider.Instance; rb = moto.GetComponent<Rigidbody>();
            cameraJogo = Camera.main != null ? Camera.main.GetComponent<ChaseCamera>() : null;
            t = OssosDe(piloto);
            CarregarComprimentos();
            if (Tem("-kxGarupa") || fases.Any(f => f.nome == "garupa"))
            {
                garupa = Rider.CreateRemote(moto.leanPivot, moto);
                if (garupa == null) throw new InvalidOperationException("Não foi possível criar o garupa de ensaio.");
                ossosGarupa = OssosDe(garupa);
                if (ossosGarupa.Any(osso => osso == null)) throw new InvalidOperationException("Rig incompleto no garupa.");
                MontarGarupa(Tem("-kxGarupa"));
            }
            piloto.ForceRide(); moto.SetParked(false); moto.input.enabled = false;
            iFase = 0; tFase = 0f; quadrosFase = 0; Iniciar();
            for (int i = 0; i < quantosRemotos; i++)
            {
                var outra = KxGame.Instance.BuildRemoteBike(motos[(iMoto + i) % motos.Length], out var amigo, out _, out _);
                if (amigo == null) throw new InvalidOperationException($"Remoto {i} sem rig.");
                float lado = 3.2f * ((i % 5) + 1) * (i % 2 == 0 ? 1f : -1f);
                remotos.Add((outra, amigo, new Vector3(lado, 0f, -7f * (i / 5 + 1) - (i >= 10 ? 55f : 0f))));
            }
            fases[0].comando(0f);
            Debug.Log($"CorpoSolto: moto {tipo} {KxGame.MotoNomes[tipo]}");
        }

        static void AtualizarRemotos()
        {
            if (remotos.Count == 0 || Time.time < proximoPacote) return;
            proximoPacote = Time.time + .05f;
            MotoNet estadoMoto = default;
            RiderNet estadoPiloto = default;
            moto.WriteNet(ref estadoMoto);
            piloto.WriteNet(ref estadoPiloto);
            var origem = estadoMoto.pos;
            foreach (var remoto in remotos)
            {
                estadoMoto.pos = origem + remoto.distancia;
                remoto.moto.transform.SetPositionAndRotation(estadoMoto.pos, estadoMoto.rot);
                remoto.moto.ReadNet(estadoMoto);
                remoto.piloto.ReadNet(estadoPiloto);
            }
        }

        // ------------------------------------------------------------------ pista e comandos
        internal static Transform[] OssosDe(Rider rider) => ossos.Select(n => (Transform)typeof(Rider).GetField(n, P).GetValue(rider)).ToArray();

        static void CarregarComprimentos()
        {
            if (t.Any(osso => osso == null)) throw new InvalidOperationException("Rig incompleto no piloto.");
            for (int i = 0; i < segmentos.Length; i++)
                segmentos[i] = Vector3.Distance(t[inicioSegmento[i]].position, t[fimSegmento[i]].position);
        }
        static void Set(string prop, object v)
        {
            var f = typeof(MotoInput).GetField($"<{prop}>k__BackingField", P);
            f.SetValue(moto.input, v);
        }
        static void Cmd(float gas = 0f, float freio = 0f, float tras = 0f, float dir = 0f, float corpo = 0f, float embr = 0f, bool drift = false)
        {
            Set("Throttle", gas); Set("Brake", freio); Set("RearBrake", tras); Set("Steer", dir); Set("Body", corpo); Set("Clutch", embr); Set("Drift", drift);
        }
        static void Velocidade(float kmh)
        {
            typeof(MotoController).GetField("forwardSpeed", P).SetValue(moto, kmh / 3.6f);
            rb.linearVelocity = moto.transform.forward * kmh / 3.6f;
        }
        static void Zerar(float kmh = 0f)
        {
            moto.ResetTo(new Vector3(0f, .05f, 2000f), Quaternion.identity); moto.SetParked(false);
            if (kmh > 0f) Velocidade(kmh);
        }
        /// <summary>Mantém a velocidade com acelerador/freio suaves.</summary>
        static float Gas(float kmh) => Mathf.Clamp01(.15f + (kmh - moto.SpeedKmh) * .06f);

        static bool Cruzou(float tempo, float marco) => tempo >= marco && tempo - Time.deltaTime < marco;

        static void MontarGarupa(bool montado)
        {
            garupa.SetPillion(montado ? moto : null);
            garupa.gameObject.SetActive(montado);
        }

        /// <summary>Equilibra o grau como um jogador: gás e corpo para subir, freio de trás para baixar.</summary>
        static void Grau(float alvo, float dir = 0f, float kmh = 45f)
        {
            float prev = alvo - moto.Wheelie - moto.PitchRate * .22f;
            float gas = Mathf.Clamp01(.34f + prev * .035f + (kmh - moto.SpeedKmh) * .006f);
            float freio = Mathf.Clamp01((-prev - 4f) * .05f);
            Cmd(gas, 0f, freio, dir, moto.Wheelie < alvo * .6f ? 1f : prev > 6f ? .5f : 0f);
        }

        static List<Fase> Roteiro()
        {
            var l = new List<Fase>();
            void F(string n, float d, Action ini, Action<float> c) => l.Add(new Fase { nome = n, dur = d, iniciar = ini, comando = c });
            F("parado", 2.5f, () => Zerar(), s => Cmd());
            F("motor_desligado", 2f, () => { Zerar(); moto.DesligarMotor(); }, s => Cmd());
            F("leve", 4f, () => Zerar(), s => Cmd(s > .3f && s < 2.5f ? .22f : 0f, freio: s > 2.5f ? .35f : 0f));
            F("arrancada", 3f, () => Zerar(), s => Cmd(s > .3f ? 1f : 0f, corpo: -.15f));
            F("freada", 3f, () => Zerar(75f), s => Cmd(s < .8f ? Gas(75f) : 0f, s > .8f ? 1f : 0f, s > .8f ? .4f : 0f));
            F("curvas", 6f, () => Zerar(50f), s => Cmd(Gas(50f), dir: s < .6f ? 0f : s < 2.4f ? .7f : s < 4.2f ? -.7f : 0f));
            F("ziguezague", 5f, () => Zerar(45f), s => Cmd(Gas(45f), dir: s < .5f ? 0f : Mathf.Sign(Mathf.Sin((s - .5f) * Mathf.PI * 1.25f)) * .8f));
            F("lombada", 4f, () => { Zerar(40f); Lombadas(); }, s => Cmd(Gas(40f)));
            F("subida_descida", 7f, () => { Zerar(30f); Malha("Subida e descida", new Vector3(0f, 0f, 2008f), 36f,
                z => 1.3f * (1f - Mathf.Cos(2f * Mathf.PI * z / 36f))); }, s => Cmd(Gas(30f)));
            F("re", 4f, () => Zerar(), s => Cmd(freio: s > .7f && s < 3.5f ? .8f : 0f));
            F("grau", 8f, () => { Zerar(38f); }, s => { if (s < .3f) Cmd(Gas(40f)); else if (s < 5.8f) Grau(s < 3f ? 45f : 62f); else Cmd(0f, 0f, moto.Wheelie > 20f ? .35f : .1f); });
            F("quebrao", 8f, () => { Zerar(38f); }, s => { if (s < .3f) Cmd(Gas(40f)); else if (s < 7f) Grau(55f, s < 1.8f ? 0f : Mathf.Sign(Mathf.Sin((s - 1.8f) * Mathf.PI * 1f)) * 1f); else Cmd(0f, 0f, .35f); });
            F("zerinho", 5f, () => { Zerar(14f); }, s => Cmd(Gas(14f), dir: s < .4f ? 0f : 1f));
            F("rl", 4f, () => Zerar(60f), s => { float sobe = -moto.Wheelie - moto.PitchRate * .25f; Cmd(s < .6f ? Gas(60f) : 0f, s > .6f && s < 2.4f ? Mathf.Clamp01(.75f + (16f - sobe) * .04f) : 0f, 0f, 0f, s > .4f && s < 2.2f ? -1f : 0f); });
            F("derrapagem", 4f, () => Zerar(45f), s => Cmd(s < .5f ? Gas(45f) : .9f, dir: s < .5f ? 0f : s < 2f ? .8f : -.6f, drift: s > .5f && s < 3f));
            F("borrachao", 3.5f, () => Zerar(16f), s => Cmd(s < .5f ? Gas(16f) : .95f, drift: s > .5f && s < 2.7f));
            F("salto", 4f, () => { Zerar(50f); Rampa(); }, s => Cmd(Gas(50f)));
            F("primeira_pessoa", 8f, () => { Zerar(38f); Vista(true); }, s => {
                if (s < .3f) Cmd(Gas(40f));
                else if (s < 6f) Grau(50f, .55f * Mathf.Sin(s * Mathf.PI * 1.2f));
                else Cmd(0f, 0f, .3f);
            });
            F("teleporte", 4f, () => Zerar(38f), s => {
                if (Cruzou(s, 1.7f)) moto.ResetTo(new Vector3(18f, .05f, 2030f), Quaternion.Euler(0f, 35f, 0f));
                if (s < 1.68f) Grau(44f, .4f); else Cmd();
            });
            F("respawn", 4f, () => Zerar(38f), s => {
                if (Cruzou(s, 1.7f)) KxGame.Instance.ResetBikeToTrack();
                if (s < 1.68f) Grau(44f, .4f); else Cmd();
            });
            F("garupa", 8f, () => { Zerar(38f); MontarGarupa(false); }, s => {
                if (Cruzou(s, .45f) || Cruzou(s, 6.85f)) MontarGarupa(true);
                if (Cruzou(s, 6.25f)) MontarGarupa(false);
                if (s < 1f) Cmd(Gas(40f));
                else if (s < 5.6f) Grau(46f, .6f * Mathf.Sin(s * Mathf.PI));
                else Cmd(0f, 0f, .28f);
            });
            return l;
        }

        static void Iniciar()
        {
            if (pista != null) Object.Destroy(pista.gameObject);
            foreach (var malha in malhas) Object.Destroy(malha);
            malhas.Clear();
            pista = new GameObject("Pista do ensaio").transform;
            ultimaFoto = -1f;
            inicioAr = -1f;
            registrouAr = registrouPouso = false;
            Caixa("Chao", new Vector3(0f, -.5f, 2000f), new Vector3(900f, 1f, 1800f));
            if (piloto.OnFoot) piloto.ForceRide();   // a fase anterior pode ter terminado em queda
            moto.input.enabled = false;
            Vista(false);
            fases[iFase].iniciar();
        }
        static void Vista(bool primeiraPessoa)
        {
            if (cameraJogo == null) return;
            for (int i = 0; i < 4 && cameraJogo.FirstPerson != primeiraPessoa; i++) cameraJogo.CycleView();
        }
        static void Caixa(string nome, Vector3 c, Vector3 s, float arf = 0f)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = nome; g.transform.SetParent(pista, false);
            g.transform.SetPositionAndRotation(c, Quaternion.Euler(arf, 0f, 0f)); g.transform.localScale = s;
        }
        static void Malha(string nome, Vector3 inicio, float comp, Func<float, float> h)
        {
            int n = 40; var v = new List<Vector3>(); var f = new List<int>();
            for (int i = 0; i <= n; i++) { float z = comp * i / n, y = h(z) + .002f; v.Add(new Vector3(-5f, y, z)); v.Add(new Vector3(5f, y, z)); }
            for (int i = 0; i < n; i++) { int a = i * 2; f.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 }); }
            var m = new Mesh(); m.SetVertices(v); m.SetTriangles(f, 0); m.RecalculateNormals(); malhas.Add(m);
            var g = new GameObject(nome); g.transform.SetParent(pista, false); g.transform.position = inicio;
            if (materialPista == null) materialPista = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = materialPista;
            g.AddComponent<MeshCollider>().sharedMesh = m;
        }
        static void Lombadas()
        {
            for (int i = 0; i < 3; i++) Malha("Lombada", new Vector3(0f, 0f, 2012f + i * 8f), 1.6f, z => .10f * Mathf.Pow(Mathf.Sin(Mathf.PI * z / 1.6f), 2f));
        }
        static void Rampa() => Malha("Rampa", new Vector3(0f, 0f, 2012f), 6f, z => .9f * Mathf.Pow(z / 6f, 1.6f));

        // ------------------------------------------------------------------ medidas
        static string N(float v) => v.ToString("0.#####", inv);
        static void Gravar()
        {
            var raiz = moto.leanPivot; var sb = new StringBuilder();
            sb.Append(motos[iMoto]).Append(';').Append(fases[iFase].nome).Append(';').Append(N(Time.time)).Append(';').Append(N(tFase)).Append(';')
              .Append(N(moto.SpeedKmh)).Append(';').Append(N(moto.Wheelie)).Append(';').Append(N(moto.Lean)).Append(';').Append(N(moto.Steering)).Append(';')
              .Append(N(moto.Throttle)).Append(';').Append(N(moto.FrontBrake)).Append(';').Append(moto.Grounded ? 1 : 0).Append(';');
            foreach (var o in t)
            {
                var l = raiz.InverseTransformPoint(o.position);
                if (!Finito(l) || !Finito(o.rotation)) throw new InvalidOperationException($"Transformação inválida em {o.name}.");
                sb.Append(N(l.x)).Append(';').Append(N(l.y)).Append(';').Append(N(l.z)).Append(';');
            }
            // eixos do tórax e da cabeça no referencial da moto (arfagem, rolagem, guinada por vetores, sem Euler)
            Vector3 cima = raiz.InverseTransformDirection((t[4].position - t[2].position).normalized), lado = raiz.InverseTransformDirection((t[9].position - t[8].position).normalized);
            sb.Append(N(Mathf.Atan2(cima.z, cima.y) * 57.29578f)).Append(';').Append(N(Mathf.Asin(Mathf.Clamp(cima.x, -1f, 1f)) * 57.29578f)).Append(';').Append(N(-Mathf.Atan2(lado.z, lado.x) * 57.29578f)).Append(';');
            Vector3 face = (Vector3)typeof(Rider).GetField("headFaceLocal", P).GetValue(piloto);
            Vector3 fr = raiz.InverseTransformDirection(t[5].TransformDirection(face)), topo = raiz.InverseTransformDirection((t[5].position - t[4].position).normalized);
            sb.Append(N(-Mathf.Asin(Mathf.Clamp(fr.y, -1f, 1f)) * 57.29578f)).Append(';').Append(N(Mathf.Asin(Mathf.Clamp(topo.x, -1f, 1f)) * 57.29578f)).Append(';').Append(N(Mathf.Atan2(fr.x, fr.z) * 57.29578f)).Append(';');
            sb.Append(N(Vector3.Distance(t[12].position, Valor<Vector3>(piloto, "alvoPulsoL")) * 1000f)).Append(';').Append(N(Vector3.Distance(t[13].position, Valor<Vector3>(piloto, "alvoPulsoR")) * 1000f)).Append(';');
            sb.Append(N(Pe(piloto, false, -1f, t[18]))).Append(';').Append(N(Pe(piloto, false, 1f, t[19]))).Append(';');
            bool tem = piloto.CentroGluteosEditor(out var g, out float folga) && float.IsFinite(folga);
            sb.Append(N(tem ? g.z : 0f)).Append(';').Append(N(tem ? folga * 1000f : 0f)).Append(';');
            sb.Append(N(180f - Vector3.Angle(t[8].position - t[10].position, t[12].position - t[10].position))).Append(';').Append(N(180f - Vector3.Angle(t[9].position - t[11].position, t[13].position - t[11].position))).Append(';');
            var c = Camera.main != null ? Camera.main.transform : raiz; var cl = moto.transform.InverseTransformPoint(c.position); var ce = c.rotation * Vector3.forward; var cu = c.rotation * Vector3.up;
            sb.Append(N(cl.x)).Append(';').Append(N(cl.y)).Append(';').Append(N(cl.z)).Append(';').Append(N(-Mathf.Asin(ce.y) * 57.29578f)).Append(';').Append(N(Mathf.Atan2(ce.x, ce.z) * 57.29578f)).Append(';').Append(N(Vector3.SignedAngle(Vector3.ProjectOnPlane(Vector3.up, ce), cu, ce)));
            sb.Append(';').Append(N(Custo(registroMola))).Append(';');
            bool montado = !piloto.OnFoot && !moto.Crashed;
            bool re = Valor<float>(piloto, "reverseU") > .001f;
            bool peL = montado && !re && Valor<float>(piloto, "apoioParado") <= .001f;
            bool peR = montado && !re && Valor<float>(piloto, "footDrag") <= .001f;
            float diferencaSegmento = 0f;
            for (int i = 0; i < segmentos.Length; i++)
                diferencaSegmento = Mathf.Max(diferencaSegmento, Mathf.Abs(segmentos[i] - Vector3.Distance(t[inicioSegmento[i]].position, t[fimSegmento[i]].position)));
            sb.Append(N(Time.deltaTime)).Append(';').Append(Bit(montado)).Append(';').Append(Bit(moto.Crashed)).Append(';').Append(Bit(moto.EngineOn)).Append(';');
            sb.Append(N(moto.Derrapagem)).Append(';').Append(Bit(re)).Append(';').Append(Bit(cameraJogo != null && cameraJogo.FirstPerson)).Append(';');
            sb.Append(Bit(montado)).Append(';').Append(Bit(montado)).Append(';').Append(Bit(peL)).Append(';').Append(Bit(peR)).Append(';');
            sb.Append(Bit(tem)).Append(';').Append(N(diferencaSegmento * 1000f)).Append(';');
            RegistrarGarupa(sb, raiz);
            sb.Append(moto.ResetSequence).Append(';').Append(N(Custo(registroPose))).Append(';');
            sb.Append(registroMola.isValid ? registroMola.sampleBlockCount : 0).Append(';').Append(registroPose.isValid ? registroPose.sampleBlockCount : 0);
            csv.WriteLine(sb);
            if (video && quadrosFase % 2 == 0) Foto($"{motos[iMoto]}_{fases[iFase].nome}");
            else if (fotos && !video && (fasesComFotos == null || fasesComFotos.Contains(fases[iFase].nome)))
            {
                string serie = $"{motos[iMoto]}_{fases[iFase].nome}";
                float fracao = fases[iFase].dur * .25f;
                int amostra = Mathf.FloorToInt(tFase / fracao);
                if (amostra > ultimaFoto && amostra > 0)
                {
                    ultimaFoto = amostra;
                    Foto(serie, $"amostra-{amostra:00}");
                }
                if (fases[iFase].nome == "salto") FotografarSalto(serie);
            }
        }

        static void FotografarSalto(string serie)
        {
            if (tFase < .3f || registrouPouso) return;
            if (!moto.Grounded)
            {
                if (inicioAr < 0f) inicioAr = tFase;
                if (!registrouAr && tFase - inicioAr >= .18f)
                {
                    registrouAr = true;
                    Foto(serie, "no-ar");
                }
            }
            else if (registrouAr)
            {
                registrouPouso = true;
                Foto(serie, "pouso");
            }
            else inicioAr = -1f;
        }

        static bool Finito(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
        static bool Finito(Quaternion q) => float.IsFinite(q.x) && float.IsFinite(q.y) && float.IsFinite(q.z) && float.IsFinite(q.w);
        static int Bit(bool v) => v ? 1 : 0;
        internal static T Valor<T>(Rider r, string nome) => (T)typeof(Rider).GetField(nome, P).GetValue(r);

        static void RegistrarGarupa(StringBuilder sb, Transform raiz)
        {
            bool ativo = garupa != null && garupa.IsPillion;
            sb.Append(Bit(ativo)).Append(';');
            if (!ativo) { sb.Append("0;0;0;0;0;0;0;0;0;0;0;"); return; }
            foreach (var o in ossosGarupa)
                if (!Finito(o.position) || !Finito(o.rotation)) throw new InvalidOperationException($"Transformação inválida no garupa: {o.name}.");
            var apoiosL = Valor<Transform>(garupa, "pillionGrabL");
            var apoiosR = Valor<Transform>(garupa, "pillionGrabR");
            float maoL = apoiosL == null ? 0f : Vector3.Distance(ossosGarupa[12].position, apoiosL.position) * 1000f;
            float maoR = apoiosR == null ? 0f : Vector3.Distance(ossosGarupa[13].position, apoiosR.position) * 1000f;
            Vector3 cima = raiz.InverseTransformDirection((ossosGarupa[4].position - ossosGarupa[2].position).normalized);
            Vector3 pelve = raiz.InverseTransformPoint(ossosGarupa[0].position);
            sb.Append(N(maoL)).Append(';').Append(N(maoR)).Append(';');
            sb.Append(N(Pe(garupa, true, -1f, ossosGarupa[18]))).Append(';').Append(N(Pe(garupa, true, 1f, ossosGarupa[19]))).Append(';');
            sb.Append(N(Vector3.Distance(t[16].position, ossosGarupa[16].position))).Append(';').Append(N(Vector3.Distance(t[17].position, ossosGarupa[17].position))).Append(';');
            sb.Append(N(Mathf.Atan2(cima.z, cima.y) * Mathf.Rad2Deg)).Append(';').Append(N(Mathf.Asin(Mathf.Clamp(cima.x, -1f, 1f)) * Mathf.Rad2Deg)).Append(';');
            sb.Append(N(pelve.x)).Append(';').Append(N(pelve.y)).Append(';').Append(N(pelve.z)).Append(';');
        }

        static readonly MethodInfo alvoPe = typeof(Rider).GetMethod("AlvoPe", P);
        static readonly MethodInfo malhaVisivelEmPrimeiraPessoa = typeof(ChaseCamera).GetMethod("UsarMalhaPrimeiraPessoaEditor", P);
        internal static Vector3 PosicaoAlvoPe(Rider pessoa, MotoController referencia, bool naGarupa, float lado)
        {
            var a = new object[] { referencia, naGarupa, lado, Vector3.zero, Quaternion.identity };
            alvoPe.Invoke(pessoa, a);
            return (Vector3)a[3];
        }
        static float Pe(Rider pessoa, bool naGarupa, float lado, Transform pe)
            => Vector3.Distance(pe.position, PosicaoAlvoPe(pessoa, moto, naGarupa, lado)) * 1000f;
        static float Custo(Recorder registro) => registro.isValid ? registro.elapsedNanoseconds * .000001f : 0f;

        static RenderTexture rt, rtPrimeiraPessoa;
        static Texture2D cpu, cpuPrimeiraPessoa;
        /// <summary>Lado e três-quartos traseiro na mesma imagem, com a câmera presa ao rumo da moto (não ao corpo).</summary>
        static void Foto(string serie, string nome = null)
        {
            const int L = 560, A = 520;
            if (cam == null)
            {
                cam = new GameObject("Câmera do ensaio").AddComponent<Camera>(); if (Camera.main != null) cam.CopyFrom(Camera.main);
                cam.enabled = false; cam.fieldOfView = 30f; cam.nearClipPlane = .05f; cam.farClipPlane = 200f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .68f, .74f);
                rt = new RenderTexture(L, A, 24); cpu = new Texture2D(L * 2, A, TextureFormat.RGB24, false);
            }
            Directory.CreateDirectory(Path.Combine(saida, serie));
            var b = moto.transform; float alto = Mathf.Clamp01(moto.Wheelie / 60f);
            var alvo = b.position + Vector3.up * Mathf.Lerp(.95f, 1.15f, alto) - b.forward * .25f * alto;
            bool comGarupa = garupa != null && garupa.IsPillion;
            if (comGarupa) alvo -= b.forward * .23f;
            for (int i = 0; i < 2; i++)
            {
                Vector3 d = i == 0 ? b.right : (-b.forward + b.right * .35f + Vector3.up * .16f).normalized;
                cam.transform.SetPositionAndRotation(alvo + d * (comGarupa ? 5.2f : 4.8f), Quaternion.LookRotation(-d, Vector3.up));
                cam.fieldOfView = 30f;
                cam.aspect = (float)L / A; cam.targetTexture = rt;
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt; cpu.ReadPixels(new Rect(0, 0, L, A), i * L, 0, false);
            }
            cpu.Apply(false); RenderTexture.active = null; cam.targetTexture = null;
            string arquivo = Path.Combine(saida, serie, nome ?? $"{quadrosFase / 2:0000}");
            File.WriteAllBytes(arquivo + ".jpg", cpu.EncodeToJPG(88));
            if (cameraJogo != null && cameraJogo.FirstPerson) FotoPrimeiraPessoa(arquivo);
        }

        static void FotoPrimeiraPessoa(string arquivo)
        {
            const int largura = 960, altura = 540;
            if (rtPrimeiraPessoa == null)
            {
                rtPrimeiraPessoa = new RenderTexture(largura, altura, 24);
                cpuPrimeiraPessoa = new Texture2D(largura, altura, TextureFormat.RGB24, false);
            }
            var jogo = Camera.main;
            cam.transform.SetPositionAndRotation(jogo.transform.position, jogo.transform.rotation);
            cam.fieldOfView = jogo.fieldOfView;
            cam.aspect = (float)largura / altura;
            cam.targetTexture = rtPrimeiraPessoa;
            var anterior = RenderTexture.active;
            try
            {
                CapturarPrimeiraPessoa(jogo, arquivo + "-fp-jogo.jpg");
                try
                {
                    malhaVisivelEmPrimeiraPessoa?.Invoke(cameraJogo, new object[] { true });
                    CapturarPrimeiraPessoa(cam, arquivo + "-fp.jpg");
                }
                finally { malhaVisivelEmPrimeiraPessoa?.Invoke(cameraJogo, new object[] { false }); }
            }
            finally
            {
                RenderTexture.active = anterior;
                cam.targetTexture = null;
            }
        }

        static void CapturarPrimeiraPessoa(Camera origem, string arquivo)
        {
            RenderPipeline.SubmitRenderRequest(origem, new UniversalRenderPipeline.SingleCameraRequest { destination = rtPrimeiraPessoa });
            RenderTexture.active = rtPrimeiraPessoa;
            cpuPrimeiraPessoa.ReadPixels(new Rect(0, 0, rtPrimeiraPessoa.width, rtPrimeiraPessoa.height), 0, 0, false);
            cpuPrimeiraPessoa.Apply(false);
            File.WriteAllBytes(arquivo, cpuPrimeiraPessoa.EncodeToJPG(88));
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar; SessionState.EraseBool(Chave);
            if (registroMola != null && registroMola.isValid) registroMola.enabled = false;
            if (registroPose != null && registroPose.isValid) registroPose.enabled = false;
            csv?.Dispose(); Debug.Log("RESULTADO CorpoSolto: " + (codigo == 0 ? "gravado em " + saida : "FALHOU"));
            EditorApplication.Exit(codigo);
        }
    }
}
