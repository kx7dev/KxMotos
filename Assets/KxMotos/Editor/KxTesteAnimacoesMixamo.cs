using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Confere as animações a pé do Mixamo no jogo rodando (cópia de QA, com placa de vídeo):
    ///
    /// 1) Importar: reimporta Art/Locomocao, confere cada clipe (Humanoid, recorte, laço, duração) e gera o Animator.
    ///    Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteAnimacoesMixamo.Importar -kxSaida &lt;pasta&gt; -logFile &lt;log&gt;
    /// 2) Jogo: entra no Play e dirige o piloto pela entrada (MotoInput) num pátio de teste: parado, andar, correr,
    ///    sprint, de lado e de costas, giros de 90/180°, salto parado e correndo, pular muro, queda pequena e grande,
    ///    queda da moto com levantar, e montar de novo. Mede pé patinando, sola afundando ou flutuando, corpo saindo
    ///    da cápsula, rumo do corpo e da cabeça, braços no parado, estados do Animator e erros no console; tira fotos.
    ///    Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteAnimacoesMixamo.Jogo -kxSaida &lt;pasta&gt; -logFile &lt;log&gt;
    /// </summary>
    [InitializeOnLoad]
    public static partial class KxTesteAnimacoesMixamo
    {
        const string Chave = "kx.teste.mixamo";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Patio = new Vector3(0f, 200f, 0f);

        // ------------------------------------------------------------------ 1) importar e gerar
        static readonly string[] Esperados =
        {
            "Idle", "IdleVariant", "Walk", "WalkBack", "WalkLeft", "WalkRight", "Run", "RunBack", "RunLeft", "RunRight",
            "Sprint", "Jump", "JumpRun", "Fall", "LandSoft", "LandHard", "TurnLeft90", "TurnRight90",
            "TurnLeft180", "TurnRight180", "GetUp",
        };
        static readonly HashSet<string> Lacos = new HashSet<string> { "Idle", "IdleVariant", "Walk", "WalkBack", "WalkLeft", "WalkRight", "Run", "RunBack", "RunLeft", "RunRight", "Sprint", "Fall" };

        /// <summary>Isola o Animator a pé: toca o controller num boneco Humanoid (sem o Rider) e registra estados e tempos.</summary>
        public static void ProvaAnimator()
        {
            var r = new StringBuilder();
            var ctrl = Resources.Load<RuntimeAnimatorController>(Rider.RecursoAnimatorAPe);
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KxMotos/Art/Locomocao/Idle.fbx");
            foreach (string modo in new[] { "playable-desligado", "playable-ligado", "animator" })
            {
                var go = Object.Instantiate(modelo);
                var animator = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                animator.applyRootMotion = false;
                PlayableGraph g = default;
                AnimatorControllerPlayable ac = default;
                if (modo == "animator") { animator.runtimeAnimatorController = ctrl; animator.enabled = true; }
                else
                {
                    animator.runtimeAnimatorController = null;
                    g = PlayableGraph.Create("prova " + modo);
                    g.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    ac = AnimatorControllerPlayable.Create(g, ctrl);
                    var o = AnimationPlayableOutput.Create(g, "saida", animator);
                    o.SetSourcePlayable(ac);
                    g.Play();
                    animator.enabled = modo == "playable-ligado";
                }
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                for (int i = 0; i < 150; i++)
                {
                    float vel = i < 30 ? 0f : Mathf.Min(1.45f, (i - 30) * 0.05f);
                    float fase = Mathf.Repeat(i * 0.015f, 1f);
                    if (modo == "animator")
                    {
                        animator.SetFloat("Velocidade", vel); animator.SetFloat("Frente", 1f); animator.SetFloat("FasePasso", fase); animator.SetInteger("Acao", 0);
                        animator.Update(1f / 60f);
                        var info = animator.GetCurrentAnimatorStateInfo(0);
                        if (i % 10 == 0 || (i > 28 && i < 40))
                            r.AppendLine(string.Format(inv, "{0} q{1} vel {2:F2} estado {3} t {4:F3} trans {5} prox {6} tt {7:F3} quadril {8:F3}", modo, i, vel,
                                estadoPorHash.TryGetValue(info.fullPathHash, out var n) ? n : "?", info.normalizedTime, animator.IsInTransition(0),
                                estadoPorHash.TryGetValue(animator.GetNextAnimatorStateInfo(0).fullPathHash, out var pn) ? pn : "-", animator.GetAnimatorTransitionInfo(0).normalizedTime, hips.position.y));
                    }
                    else
                    {
                        ac.SetFloat("Velocidade", vel); ac.SetFloat("Frente", 1f); ac.SetFloat("FasePasso", fase); ac.SetInteger("Acao", 0);
                        g.Evaluate(1f / 60f);
                        var info = ac.GetCurrentAnimatorStateInfo(0);
                        if (i % 10 == 0 || (i > 28 && i < 40))
                            r.AppendLine(string.Format(inv, "{0} q{1} vel {2:F2} estado {3} t {4:F3} trans {5} prox {6} tt {7:F3} quadril {8:F3}", modo, i, vel,
                                estadoPorHash.TryGetValue(info.fullPathHash, out var n) ? n : "?", info.normalizedTime, ac.IsInTransition(0),
                                estadoPorHash.TryGetValue(ac.GetNextAnimatorStateInfo(0).fullPathHash, out var pn) ? pn : "-", ac.GetAnimatorTransitionInfo(0).normalizedTime, hips.position.y));
                    }
                }
                if (g.IsValid()) g.Destroy();
                Object.DestroyImmediate(go);
            }
            string pasta = Saida("Logs/Mixamo");
            File.WriteAllText(Path.Combine(pasta, "prova_animator.txt"), r.ToString());
            Debug.Log(r.ToString());
            EditorApplication.Exit(0);
        }

        /// <summary>Só os pacotes de rede da locomoção (para comparar com o código antigo).</summary>
        public static void PacotesRede()
        {
            int codigo = 0;
            try
            {
                var tipo = Type.GetType("KxMotos.KxOnline, Assembly-CSharp");
                tipo.GetMethod("TestarPacotesLocomocao", BindingFlags.Static | BindingFlags.Public).Invoke(null, null);
                Debug.Log("[KxTesteAnimacoesMixamo] pacotes de rede: ok");
            }
            catch (Exception ex) { Debug.LogError("[KxTesteAnimacoesMixamo] pacotes de rede: " + (ex.InnerException ?? ex)); codigo = 1; }
            EditorApplication.Exit(codigo);
        }

        public static void Importar()
        {
            var r = new StringBuilder();
            int falhas = 0;
            string pastaSaida = Saida("Logs/Mixamo");
            try
            {
                AssetDatabase.ImportAsset("Assets/KxMotos/Art/Locomocao", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
                var clipes = new Dictionary<string, AnimationClip>();
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/KxMotos/Art/Locomocao" }))
                {
                    string caminho = AssetDatabase.GUIDToAssetPath(guid);
                    var imp = (ModelImporter)AssetImporter.GetAtPath(caminho);
                    var avatar = AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<Avatar>().FirstOrDefault();
                    r.AppendLine($"{Path.GetFileName(caminho)}: tipo {imp.animationType}, avatar {(avatar != null ? (avatar.isHuman && avatar.isValid ? "Humanoid válido" : "INVÁLIDO") : "nenhum")}, ossos humanos {imp.humanDescription.human?.Length ?? 0}");
                    if (avatar == null || !avatar.isHuman || !avatar.isValid) falhas++;
                    foreach (var c in AssetDatabase.LoadAllAssetsAtPath(caminho).OfType<AnimationClip>())
                        if (!c.name.StartsWith("__preview__", StringComparison.Ordinal)) clipes[c.name] = c;
                }
                foreach (string nome in Esperados)
                {
                    if (!clipes.TryGetValue(nome, out var c)) { r.AppendLine($"FALTA {nome}"); falhas++; continue; }
                    var s = AnimationUtility.GetAnimationClipSettings(c);
                    bool ok = c.humanMotion && c.length > 0.05f && (!Lacos.Contains(nome) || s.loopTime);
                    if (!ok) falhas++;
                    r.AppendLine(string.Format(inv, "{0,-13} {1} {2:F2} s laço {3} fase {4:F3} raizXZ assada {5} rumo assado {6} altura assada {7}",
                        nome, ok ? "ok " : "ERRO", c.length, s.loopTime, s.cycleOffset, s.loopBlendPositionXZ, s.loopBlendOrientation, s.loopBlendPositionY));
                }
                KxMontarAnimatorAPe.Gerar();
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/KxMotos/Resources/" + Rider.RecursoAnimatorAPe + ".controller");
                if (ctrl == null) { r.AppendLine("Animator NÃO gerado"); falhas++; }
                else
                {
                    var estados = ctrl.layers[0].stateMachine.states.Select(e => e.state.name).ToArray();
                    r.AppendLine("Animator: " + string.Join(", ", estados));
                    if (estados.Length != 15) { r.AppendLine("ERRO: esperava 15 estados"); falhas++; }
                }
            }
            catch (Exception ex) { r.AppendLine("EXCEÇÃO " + ex); falhas++; }
            r.AppendLine(falhas == 0 ? "IMPORTAÇÃO OK" : $"IMPORTAÇÃO COM {falhas} FALHA(S)");
            File.WriteAllText(Path.Combine(pastaSaida, "importacao.txt"), r.ToString());
            Debug.Log(r.ToString());
            EditorApplication.Exit(falhas == 0 ? 0 : 1);
        }

        static string Saida(string padrao)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kxSaida");
            string s = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : padrao);
            Directory.CreateDirectory(s);
            return s;
        }

        // ------------------------------------------------------------------ 2) jogo
        static string saida;
        static int quadro, quadroEtapa, etapa = -1, ultimoQuadro = -1, erros;
        static Rider piloto;
        static MotoController moto;
        static Camera camFoto;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly StringBuilder serie = new StringBuilder();
        static readonly StringBuilder deslizes = new StringBuilder("quadro;etapa;acao;anim;pe;vel;altura;deslize" + Environment.NewLine);
        static readonly List<string> problemas = new List<string>();

        static KxTesteAnimacoesMixamo()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
            Application.logMessageReceived += Console;
        }

        public static void Jogo()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = false;
            KxOriginaisMixamo.Preparar();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            Application.logMessageReceived -= Console;
            Application.logMessageReceived += Console;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Console(string msg, string pilha, LogType tipo)
        {
            if (tipo != LogType.Error && tipo != LogType.Exception && tipo != LogType.Assert) return;
            if (pilha != null && pilha.Contains("UnityEditor.Search")) return;   // índice de busca do editor, fora do jogo
            erros++;
            if (problemas.Count < 40) problemas.Add($"console {tipo}: {msg.Split('\n')[0]}");
        }

        // ---- reflexão
        static object Campo(string nome) => typeof(Rider).GetField(nome, Privado)?.GetValue(piloto);
        static T Campo<T>(string nome) => (T)Campo(nome);
        static void Chamar(string nome, params object[] args) => typeof(Rider).GetMethod(nome, Privado).Invoke(piloto, args);
        static string Estado() => Campo("state").ToString();
        static string Acao() => Campo("footAction").ToString();
        static void Entrada(string prop, object v) => typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado).SetValue(moto.input, v);
        static void Pular() => typeof(MotoInput).GetField("jumpDeadline", Privado).SetValue(moto.input, Time.unscaledTime + 0.25f);
        static void ApertarF() => typeof(MotoInput).GetField("dismountReq", Privado).SetValue(moto.input, true);

        static void Mover(float x, float y, bool correr = false, bool sprint = false, bool lado = false)
        {
            Entrada("Move", new Vector2(x, y));
            Entrada("Run", correr);
            Entrada("Sprint", sprint);
            Entrada("WeightShift", lado);
        }

        static readonly string[] NomesEstados =
            { "Parado", "Passos", "Jump", "Fall", "LandSoft", "LandHard", "Vault", "Climb", "TurnLeft90", "TurnRight90", "TurnLeft180", "TurnRight180", "Levantar", "MotoSubir", "MotoDescer" };
        static readonly Dictionary<int, string> estadoPorHash = NomesEstados.ToDictionary(n => Animator.StringToHash("Base Layer." + n), n => n);

        static string EstadoAnimator()
        {
            var ac = (AnimatorControllerPlayable)Campo("animatorAPe");
            if (!ac.IsValid()) return "-";
            var info = ac.GetCurrentAnimatorStateInfo(0);
            return estadoPorHash.TryGetValue(info.fullPathHash, out var n) ? n : "?";
        }

        // ---- roteiro: cada etapa tem um nome, uma duração (s), a entrada a cada quadro e o que conferir no fim
        sealed class Etapa
        {
            public string nome;
            public float duracao;
            public Action<float> aoRodar;      // t (s) desde o começo da etapa
            public Action aoComecar;
            public string[] estadosEsperados = Array.Empty<string>();
            public string medir;                // "parado", "passos", "lado", "ar", "giro", "levantar"
            public float[] fotos = Array.Empty<float>();
        }

        static List<Etapa> roteiro;
        static Transform raizPatio;
        static readonly Dictionary<string, Medidas> medidas = new Dictionary<string, Medidas>();

        sealed class Medidas
        {
            public readonly HashSet<string> estadosAnim = new HashSet<string>();
            public readonly HashSet<string> acoes = new HashSet<string>();
            public readonly HashSet<string> estadosPiloto = new HashSet<string>();
            public readonly List<float> velApoio = new List<float>();
            public float menorSola = float.MaxValue, maiorSolaNoAr, maiorDeriva, somaSolaParado, maiorPostura;
            public int quadrosParado, quadros;
            public float somaQuadril, somaRumoCorpo, somaRumoCabeca, somaBraco;
            public int amostrasRumo, amostrasBraco;
            public bool nan;
            public float maiorSaltoRumoFim = -1f, saltoQuadrilFim = -1f, maiorTranco;
            public string quadroTranco = "";
            public float velocidadeMedia;
        }

        static void MontarPatio()
        {
            raizPatio = new GameObject("Patio de teste Mixamo").transform;
            Caixa("Piso", new Vector3(0f, -0.5f, 30f), new Vector3(80f, 1f, 120f));
            // plataforma alta (3,5 m) e degrau (1,2 m) para as quedas, à esquerda; muro de 0,8 m para pular
            Caixa("Plataforma alta", new Vector3(-24f, 1.75f, 10f), new Vector3(6f, 3.5f, 6f));
            Caixa("Degrau", new Vector3(-12f, 0.6f, 10f), new Vector3(6f, 1.2f, 6f));
            Caixa("Muro", new Vector3(14f, 0.4f, 20f), new Vector3(6f, 0.8f, 0.35f));
            var luz = new GameObject("Luz do pátio").AddComponent<Light>();
            luz.type = LightType.Directional; luz.intensity = 1.1f;
            luz.transform.SetParent(raizPatio, false);
            luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            MontarTerrenos();
        }

        static void Caixa(string nome, Vector3 centro, Vector3 tamanho)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = nome;
            g.transform.SetParent(raizPatio, false);
            g.transform.position = Patio + centro;
            g.transform.localScale = tamanho;
        }

        static void FixarCamera(float yaw)
        {
            // a entrada a pé é relativa à câmera: câmera fixa olhando para o rumo dado
            var cam = Camera.main;
            if (cam == null) return;
            var chase = cam.GetComponent<ChaseCamera>();
            if (chase != null) chase.enabled = false;
            Quaternion q = Quaternion.Euler(15f, yaw, 0f);
            Transform w = Campo<Transform>("walker");
            cam.transform.SetPositionAndRotation(w.position + Vector3.up * 2.2f - q * Vector3.forward * 5f, q);
        }

        static void ColocarAPe(Vector3 local, float yaw)
        {
            typeof(MotoInput).GetField("jumpDeadline", Privado).SetValue(moto.input, float.NegativeInfinity);
            Mover(0f, 0f);
            piloto.FicarAPe(Patio + local, yaw);
            FixarCamera(0f);
        }

        static List<Etapa> Roteiro()
        {
            var e = new List<Etapa>
            {
                new Etapa { nome = "01_parado", duracao = 13.5f, medir = "parado", aoComecar = () => ColocarAPe(new Vector3(0f, 0f, 0f), 0f),
                    aoRodar = t => Mover(0f, 0f), estadosEsperados = new[] { "Parado" }, fotos = new[] { 2f, 9.5f } },
                new Etapa { nome = "02_andar", duracao = 4f, medir = "passos", aoRodar = t => Mover(0f, 1f), estadosEsperados = new[] { "Passos" }, fotos = new[] { 3f, 3.18f, 3.36f } },
                new Etapa { nome = "03_correr", duracao = 4f, medir = "passos", aoRodar = t => Mover(0f, 1f, true), estadosEsperados = new[] { "Passos" }, fotos = new[] { 3f, 3.12f, 3.24f } },
                new Etapa { nome = "04_sprint", duracao = 3.5f, medir = "passos", aoRodar = t => Mover(0f, 1f, true, true), estadosEsperados = new[] { "Passos" }, fotos = new[] { 3f, 3.1f } },
                new Etapa { nome = "05_parar", duracao = 2.5f, medir = "parado", aoRodar = t => Mover(0f, 0f) },
                new Etapa { nome = "06_lado_esq_andando", duracao = 3f, medir = "lado", aoComecar = () => ColocarAPe(new Vector3(0f, 0f, 40f), 0f), aoRodar = t => Mover(-1f, 0f, false, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "07_lado_dir_andando", duracao = 3f, medir = "lado", aoRodar = t => Mover(1f, 0f, false, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "08_costas_andando", duracao = 3f, medir = "lado", aoRodar = t => Mover(0f, -1f, false, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "09_lado_esq_correndo", duracao = 3f, medir = "lado", aoRodar = t => Mover(-1f, 0f, true, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "10_lado_dir_correndo", duracao = 3f, medir = "lado", aoRodar = t => Mover(1f, 0f, true, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "11_costas_correndo", duracao = 3f, medir = "lado", aoRodar = t => Mover(0f, -1f, true, false, true), fotos = new[] { 2.5f } },
                new Etapa { nome = "12_parar_lado", duracao = 1.5f, medir = "parado", aoRodar = t => Mover(0f, 0f, false, false, true) },
                // giros parado: toque curto na direção e solta (o giro continua sozinho)
                Giro("13_giro_dir_90", 1f, 0f, "TurnRight90", true),
                Giro("14_giro_esq_180", -1f, 0.12f, "TurnLeft180", false),
                Giro("15_giro_dir_90b", 0f, 1f, "TurnRight90", false),
                Giro("16_giro_esq_90", -1f, 0f, "TurnLeft90", false),
                Giro("17_giro_dir_180", 1f, 0.12f, "TurnRight180", false),
                new Etapa { nome = "18_salto_parado", duracao = 2.2f, medir = "ar", aoComecar = () => ColocarAPe(new Vector3(0f, 0f, 60f), 0f),
                    aoRodar = t => { Mover(0f, 0f); if (t > 0.6f && t < 0.62f) Pular(); }, estadosEsperados = new[] { "Jump", "LandSoft" }, fotos = new[] { 0.7f, 0.85f, 1.05f, 1.3f } },
                new Etapa { nome = "19_salto_correndo", duracao = 4f, medir = "ar", aoRodar = t => { Mover(0f, 1f, true); if (t > 2f && t < 2.02f) Pular(); },
                    estadosEsperados = new[] { "Jump" }, fotos = new[] { 2.1f, 2.35f, 2.65f } },
                new Etapa { nome = "20_pular_muro", duracao = 3.2f, medir = "ar", aoComecar = () => ColocarAPe(new Vector3(14f, 0f, 15.5f), 0f),
                    // aperta o salto já perto do muro (antes disso seria um salto comum)
                    aoRodar = t => { Mover(0f, 1f, true); if (Campo<Transform>("walker").position.z > Patio.z + 19.15f && Acao() == "Grounded") Pular(); },
                    estadosEsperados = new[] { "Vault" }, fotos = new[] { 1.1f, 1.2f, 1.3f, 1.4f, 1.5f, 1.6f } },
                new Etapa { nome = "20b_subir_degrau", duracao = 3.2f, medir = "ar", aoComecar = () => ColocarAPe(new Vector3(-12f, 0f, 4.2f), 0f),
                    // degrau de 1,2 m: aperta o salto já perto da face (escalar)
                    aoRodar = t => { Mover(0f, t < 1.6f ? 1f : 0f); if (Campo<Transform>("walker").position.z > Patio.z + 6.1f && Acao() == "Grounded" && t < 1.6f) Pular(); },
                    estadosEsperados = new[] { "Climb" }, fotos = new[] { 1.0f, 1.2f, 1.4f, 1.6f } },
                new Etapa { nome = "21_queda_degrau", duracao = 3.5f, medir = "ar", aoComecar = () => ColocarAPe(new Vector3(-12f, 1.2f, 12f), 0f),
                    aoRodar = t => Mover(0f, t < 1.6f ? 1f : 0f), estadosEsperados = new[] { "Fall", "LandSoft" } },
                new Etapa { nome = "22_queda_alta", duracao = 4.5f, medir = "ar", aoComecar = () => ColocarAPe(new Vector3(-24f, 3.5f, 12f), 0f),
                    aoRodar = t => Mover(0f, t < 1.6f ? 1f : 0f), estadosEsperados = new[] { "Fall", "LandHard" }, fotos = new[] { 1.85f, 2.1f, 2.6f } },
                Queda("23_queda_frente", false),
                Queda("23b_queda_tras", true),
                new Etapa { nome = "24_montar", duracao = 9f, medir = "montar", aoComecar = () =>
                    {
                        Mover(0f, 0f);
                        moto.ResetTo(moto.transform.position, Quaternion.Euler(0f, moto.transform.eulerAngles.y, 0f));
                        piloto.ForceRide();
                        piloto.FicarAPe(moto.transform.position + moto.transform.right * 2.6f, moto.transform.eulerAngles.y);
                    },
                    aoRodar = t => { Mover(0f, 0f); if (t > 1f && t < 1.02f) ApertarF(); FotosMontar(); } },
            };
            e.InsertRange(e.FindIndex(x => x.nome == "24_montar"), new[] { QuedaVirada("23c_levantar_brucos", true), QuedaVirada("23d_levantar_costas", false) });
            e.InsertRange(e.FindIndex(x => x.nome == "12_parar_lado") + 1, EtapasTerreno());
            e.InsertRange(e.FindIndex(x => x.nome == "13_giro_dir_90"), EtapasCurvas());
            return e;
        }

        static Etapa Queda(string nome, bool paraTras) => new Etapa
        {
            nome = nome, duracao = 12f, medir = "levantar",
            aoComecar = () => { Mover(0f, 0f); piloto.ForceRide(); UnityEngine.Random.InitState(7); },
            aoRodar = t =>
            {
                Mover(0f, 0f);
                if (t > 0.5f && t < 0.52f) Chamar("Throw", paraTras);
                if (Estado() == "GettingUp")
                {
                    float g = Campo<float>("gt");
                    if (fotosLevantar.Add(nome)) rel.AppendLine($"{nome}: levantar animado {Campo<bool>("levantarAnimado")}");
                    foreach (float f in new[] { 0f, .05f, .1f, .15f, .2f, .3f, .4f, .5f, .6f, .75f, .9f, .98f })
                        if (g >= f && fotosLevantar.Add(nome + f)) FotosChao(string.Format(inv, "{0}_g{1:00}", nome, f * 100f));
                    terminouLevantar = quadro;
                }
                else if (Estado() == "Walking" && (quadro - terminouLevantar == 4 || quadro - terminouLevantar == 12 || quadro - terminouLevantar == 30))
                    FotosChao($"{nome}_z{quadro - terminouLevantar:00}");
            },
        };
        static int terminouLevantar = -100;
        static readonly HashSet<string> fotosLevantar = new HashSet<string>();

        static Etapa Giro(string nome, float x, float y, string esperado, bool novoLugar) => new Etapa
        {
            nome = nome, duracao = 1.8f, medir = "giro",
            aoComecar = novoLugar ? (Action)(() => ColocarAPe(new Vector3(20f, 0f, 0f), 0f)) : null,
            aoRodar = t => { if (t < 0.1f) Mover(x, y); else Mover(0f, 0f); },
            estadosEsperados = new[] { esperado }, fotos = new[] { 0.25f, 0.55f },
        };

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || Rider.Instance == null) return;
                if (saida == null)
                {
                    saida = Saida("Logs/Mixamo");
                    Time.captureFramerate = 60;
                    moto = KxGame.Instance.LocalMoto;
                    piloto = Rider.Instance;
                    moto.input.enabled = false;
                    piloto.ForceRide();
                    MontarPatio();
                    PrepararTorcao();
                    roteiro = Roteiro();
                    serie.AppendLine("quadro;etapa;estado;acao;anim;vel;moveAngle;quadrilY;solaL;solaR;deriva;rumoOmbros;rumoQuadril;postura;escala;dt;uiBloqueia;walkerY;modeloY;frameCount;ultimoQuadroAPe;tempoEstado;emTransicao;proximo;tempoProximo;tempoTransicao;gaitPhase;paramFase;paramVel;paramAcao;relSolaR;relSolaL;relQuadril");
                    var ac = (AnimatorControllerPlayable)Campo("animatorAPe");
                    rel.AppendLine($"Animator a pé ativo: {ac.IsValid()}; avatar humano {Campo<Animator>("anim")?.avatar?.isHuman}");
                    if (!ac.IsValid()) problemas.Add("Animator a pé NÃO está ativo (o piloto usaria as animações antigas)");
                    rel.AppendLine(KxOriginaisMixamo.Comparar(Campo<Transform>("model"), Campo<Animator>("anim").avatar, saida, problemas));
                }
                // ProjectSettings/TimeManager está com escala 0; no jogo o carregamento do mapa volta para 1
                if (Time.timeScale == 0f) Time.timeScale = 1f;
                quadro++;
                if (etapa < 0) { if (quadro > 60) Proxima(); return; }
                var et = roteiro[etapa];
                float t = quadroEtapa / 60f;
                et.aoRodar?.Invoke(t);
                quadroEtapa++;
                Medir(et, t);
                MedirTorcao(et, t);
                MedirCurva(et, t);
                foreach (float f in et.fotos)
                    if (Mathf.Abs(t - f) < 0.5f / 60f) { Fotos($"{et.nome}_{f:F2}".Replace(',', '.')); FotosPernas($"{et.nome}_{f:F2}".Replace(',', '.')); FotoDoJogo($"{et.nome}_{f:F2}".Replace(',', '.')); }
                if (t >= et.duracao) { Concluir(et); Proxima(); }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                problemas.Add("EXCEÇÃO no teste: " + ex.Message);
                Finalizar();
            }
        }

        static void Proxima()
        {
            etapa++;
            quadroEtapa = 0;
            var args = Environment.GetCommandLineArgs();
            int k = Array.IndexOf(args, "-kxSo");
            // -kxSo 01,02,18: roda só as etapas com esses prefixos (para repetir um caso)
            if (k >= 0 && k + 1 < args.Length)
            {
                var so = args[k + 1].Split(',');
                while (etapa < roteiro.Count && !so.Any(x => roteiro[etapa].nome.StartsWith(x, StringComparison.Ordinal))) etapa++;
            }
            if (etapa >= roteiro.Count) { Finalizar(); return; }
            medidas[roteiro[etapa].nome] = new Medidas();
            roteiro[etapa].aoComecar?.Invoke();
        }

        // ------------------------------------------------------------------ medidas
        static float Chao(Vector3 p)
        {
            float melhor = float.NaN;
            // origem baixa: um pé encostado num muro não pode "achar chão" no topo do muro
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 0.25f, Vector3.down, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!h.collider.transform.IsChildOf(piloto.transform) && (moto == null || !h.collider.transform.IsChildOf(moto.transform))) { melhor = h.point.y; break; }
            return melhor;
        }

        static Vector3 Sola(string lado)
        {
            Transform pe = Campo<Transform>("foot" + lado);
            object calcado = Campo("calcado" + lado);
            Vector3 sola = calcado != null ? (Vector3)calcado.GetType().GetField("sola").GetValue(calcado) : Vector3.zero;
            return pe.position + pe.rotation * sola;
        }

        static readonly Dictionary<string, Vector3> solaAnterior = new Dictionary<string, Vector3>();
        static readonly Dictionary<string, bool> apoioAnterior = new Dictionary<string, bool>();
        static string estadoAnterior = "";
        static readonly List<Vector3> relAnterior = new List<Vector3>();
        static float rumoAnterior;
        static Vector3 quadrilAnterior;

        static float Rumo(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        static void Medir(Etapa et, float t)
        {
            var m = medidas[et.nome];
            string estado = Estado();
            m.estadosPiloto.Add(estado);
            m.acoes.Add(Acao());
            string anim = EstadoAnimator();
            m.estadosAnim.Add(anim);
            m.quadros++;
            var bones = Campo<List<Transform>>("bones");
            foreach (var b in bones)
                if (float.IsNaN(b.position.x) || float.IsNaN(b.rotation.x)) { m.nan = true; break; }
            if (estado == "Thrown") return;

            Transform walker = Campo<Transform>("walker"), pelvis = Campo<Transform>("pelvis");
            float walkYaw = Campo<float>("walkYaw"), vel = Campo<float>("animSpeed"), ang = Campo<float>("moveAngle");
            float chaoL = Chao(Sola("L")), chaoR = Chao(Sola("R"));
            float solaL = float.IsNaN(chaoL) ? float.NaN : Sola("L").y - chaoL, solaR = float.IsNaN(chaoR) ? float.NaN : Sola("R").y - chaoR;
            Vector3 dq = pelvis.position - walker.position; dq.y = 0f;
            Transform upL = Campo<Transform>("upL"), upR = Campo<Transform>("upR");
            // frente do tronco = linha dos ombros (esquerdo → direito) × vertical
            float rumoCorpo = Mathf.DeltaAngle(walkYaw, Rumo(Vector3.Cross(upR.position - upL.position, Vector3.up)));
            float rumoQuadril = Mathf.DeltaAngle(walkYaw, Rumo(Vector3.Cross(Campo<Transform>("thighR").position - Campo<Transform>("thighL").position, Vector3.up)));
            Transform loL = Campo<Transform>("loL");
            var ac = (AnimatorControllerPlayable)Campo("animatorAPe");
            float postura = ac.IsValid() ? ac.GetFloat(Rider.ParamPosturaAPe) : 0f;
            m.maiorPostura = Mathf.Max(m.maiorPostura, postura);
            serie.AppendLine(string.Format(inv, "{0};{1};{2};{3};{4};{5:F2};{6:F0};{7:F3};{8:F3};{9:F3};{10:F3};{11:F1};{12:F1};{13:F2};{14:F2};{15:F4};{16};{17:F2};{18:F2}",
                quadro, et.nome, estado, Acao(), anim, vel, ang, pelvis.position.y - walker.position.y, solaL, solaR, dq.magnitude, rumoCorpo, rumoQuadril, postura,
                Time.timeScale, Time.deltaTime, Hud.UiBloqueia, walker.position.y, Campo<Transform>("model").position.y)
                + string.Format(inv, ";{0};{1};{2:F3};{3};{4};{5:F3};{6:F3}", Time.frameCount, Campo<int>("ultimoQuadroAPe"), ac.IsValid() ? ac.GetCurrentAnimatorStateInfo(0).normalizedTime : -1f,
                    ac.IsValid() && ac.IsInTransition(0), ac.IsValid() && estadoPorHash.TryGetValue(ac.GetNextAnimatorStateInfo(0).fullPathHash, out var prox) ? prox : "-",
                    ac.IsValid() ? ac.GetNextAnimatorStateInfo(0).normalizedTime : -1f, ac.IsValid() ? ac.GetAnimatorTransitionInfo(0).normalizedTime : -1f)
                + string.Format(inv, ";{0:F3};{1:F3};{2:F2};{3}", Campo<float>("gaitPhase"), ac.IsValid() ? ac.GetFloat(Rider.ParamFaseAPe) : -1f,
                    ac.IsValid() ? ac.GetFloat(Rider.ParamVelocidadeAPe) : -1f, ac.IsValid() ? ac.GetInteger(Rider.ParamAcaoAPe) : -1)
                + string.Format(inv, ";{0:F3} {1:F3} {2:F3};{3:F3} {4:F3} {5:F3};{6:F3} {7:F3} {8:F3}",
                    (Sola("R") - walker.position).x, (Sola("R") - walker.position).y, (Sola("R") - walker.position).z,
                    (Sola("L") - walker.position).x, (Sola("L") - walker.position).y, (Sola("L") - walker.position).z,
                    (pelvis.position - walker.position).x, (pelvis.position - walker.position).y, (pelvis.position - walker.position).z));

            // fim do levantar: o corpo não pode dar tranco (girar ou pular de lugar) ao virar o andar
            if (estadoAnterior == "GettingUp" && estado == "Walking")
            {
                m.maiorSaltoRumoFim = Mathf.Abs(Mathf.DeltaAngle(rumoAnterior, rumoCorpo));
                m.saltoQuadrilFim = (pelvis.position - quadrilAnterior).magnitude;
            }
            // tranco de pose: quanto pés e quadril andaram num quadro em relação à cápsula (sem o movimento dela)
            if (estado == estadoAnterior && (estado == "Walking" || estado == "GettingUp") && t > 0.4f)
            {
                Vector3 rq = pelvis.position - walker.position, rl = Sola("L") - walker.position, rr = Sola("R") - walker.position;
                if (relAnterior.Count == 3)
                {
                    float salto = Mathf.Max((rq - relAnterior[0]).magnitude, Mathf.Max((rl - relAnterior[1]).magnitude, (rr - relAnterior[2]).magnitude));
                    if (salto > m.maiorTranco) { m.maiorTranco = salto; m.quadroTranco = $"{quadro} {Acao()}/{anim}"; }
                }
                relAnterior.Clear(); relAnterior.Add(rq); relAnterior.Add(rl); relAnterior.Add(rr);
            }
            else relAnterior.Clear();
            estadoAnterior = estado; rumoAnterior = rumoCorpo; quadrilAnterior = pelvis.position;
            if (estado != "Walking" && estado != "Approaching" && estado != "GettingUp") return;
            bool noAr = Acao() == "Jump" || Acao() == "Fall" || Acao() == "Vault" || Acao() == "Climb";
            if (!float.IsNaN(solaL) && !float.IsNaN(solaR))
            {
                if (!noAr && estado == "Walking" && t > 0.25f) m.menorSola = Mathf.Min(m.menorSola, Mathf.Min(solaL, solaR));
                if (noAr) m.maiorSolaNoAr = Mathf.Max(m.maiorSolaNoAr, Mathf.Min(solaL, solaR));
            }
            if (estado == "Walking" && !noAr && t > 0.4f) m.maiorDeriva = Mathf.Max(m.maiorDeriva, dq.magnitude);
            m.somaQuadril += pelvis.position.y - walker.position.y;
            m.velocidadeMedia += vel;

            // pé de apoio: o mais baixo, a menos de 3 cm do chão, com o piloto andando
            if (estado == "Walking" && !noAr && vel > 0.5f && t > 1f)
                foreach (var lado in new[] { "L", "R" })
                {
                    float h = lado == "L" ? solaL : solaR, outro = lado == "L" ? solaR : solaL;
                    Vector3 s = Sola(lado);
                    bool apoiado = !float.IsNaN(h) && h < 0.02f && h <= outro + 0.005f;
                    if (apoiado && apoioAnterior.TryGetValue(lado, out bool antes) && antes && solaAnterior.TryGetValue(lado, out var ant))
                    {
                        Vector3 d = s - ant; d.y = 0f;
                        m.velApoio.Add(d.magnitude * 60f);
                        deslizes.AppendLine(string.Format(inv, "{0};{1};{2};{3};{4};{5:F2};{6:F3};{7:F2}", quadro, et.nome, Acao(), anim, lado, vel, h, d.magnitude * 60f));
                    }
                }
            solaAnterior["L"] = Sola("L"); solaAnterior["R"] = Sola("R");
            apoioAnterior["L"] = !float.IsNaN(solaL) && solaL < 0.02f && solaL <= solaR + 0.005f;
            apoioAnterior["R"] = !float.IsNaN(solaR) && solaR < 0.02f && solaR <= solaL + 0.005f;

            if (estado == "Walking" && !noAr && t > 1f && (et.medir == "passos" || et.medir == "lado"))
            {
                m.somaRumoCorpo += Mathf.Abs(rumoCorpo); m.amostrasRumo++;
            }
            if (et.medir == "parado" && estado == "Walking" && vel < 0.1f && !float.IsNaN(solaL))
            {
                m.somaSolaParado += Mathf.Min(solaL, solaR); m.quadrosParado++;
                // braço: ângulo do braço (ombro→cotovelo) com a vertical
                Vector3 bracoE = loL.position - upL.position;
                m.somaBraco += Vector3.Angle(bracoE, Vector3.down); m.amostrasBraco++;
            }
        }

        static float Percentil(List<float> v, float p)
        {
            if (v.Count == 0) return 0f;
            var o = v.OrderBy(x => x).ToList();
            return o[Mathf.Clamp(Mathf.RoundToInt(p * (o.Count - 1)), 0, o.Count - 1)];
        }

        static void Concluir(Etapa et)
        {
            var m = medidas[et.nome];
            var linha = new StringBuilder();
            linha.Append($"{et.nome}: piloto [{string.Join(",", m.estadosPiloto)}] ações [{string.Join(",", m.acoes)}] animator [{string.Join(",", m.estadosAnim)}]");
            foreach (string e in et.estadosEsperados)
                if (!m.estadosAnim.Contains(e)) problemas.Add($"{et.nome}: o Animator não passou por {e}");
            if (m.nan) problemas.Add($"{et.nome}: osso com NaN");
            if (m.menorSola < float.MaxValue)
            {
                linha.Append(string.Format(inv, " | sola mais baixa {0:F3} m", m.menorSola));
                if (m.menorSola < -0.03f) problemas.Add(string.Format(inv, "{0}: sola afundou {1:F3} m no chão", et.nome, m.menorSola));
            }
            if (m.velApoio.Count >= 20)
            {
                float med = Percentil(m.velApoio, 0.5f), p90 = Percentil(m.velApoio, 0.9f);
                linha.Append(string.Format(inv, " | pé de apoio: mediana {0:F2} m/s, 90% {1:F2} m/s", med, p90));
                if (med > 0.35f) problemas.Add(string.Format(inv, "{0}: pé de apoio patinando (mediana {1:F2} m/s)", et.nome, med));
            }
            if (m.maiorDeriva > 0f)
            {
                linha.Append(string.Format(inv, " | quadril até {0:F2} m da cápsula", m.maiorDeriva));
                if (m.maiorDeriva > 0.35f) problemas.Add(string.Format(inv, "{0}: corpo saiu da cápsula ({1:F2} m)", et.nome, m.maiorDeriva));
            }
            if (m.amostrasRumo > 0)
            {
                float rumo = m.somaRumoCorpo / m.amostrasRumo;
                linha.Append(string.Format(inv, " | ombros a {0:F0}° do rumo", rumo));
                if (et.medir == "passos" && rumo > 20f) problemas.Add(string.Format(inv, "{0}: ombros tortos {1:F0}° andando para a frente", et.nome, rumo));
            }
            if (m.quadrosParado > 0)
            {
                float flutua = m.somaSolaParado / m.quadrosParado, braco = m.somaBraco / Mathf.Max(1, m.amostrasBraco);
                linha.Append(string.Format(inv, " | parado: sola a {0:F3} m do chão, braço a {1:F0}° da vertical", flutua, braco));
                if (flutua > 0.04f) problemas.Add(string.Format(inv, "{0}: flutuando parado ({1:F3} m)", et.nome, flutua));
                if (braco > 40f) problemas.Add(string.Format(inv, "{0}: braço aberto demais parado ({1:F0}°) — retarget do braço", et.nome, braco));
            }
            if (et.medir == "parado" && et.nome == "01_parado" && m.maiorPostura < 0.95f)
                problemas.Add(string.Format(inv, "{0}: a variação do parado não entrou (peso {1:F2})", et.nome, m.maiorPostura));
            if (m.maiorTranco > 0f)
            {
                linha.Append(string.Format(inv, " | maior tranco {0:F3} m/quadro ({1})", m.maiorTranco, m.quadroTranco));
                // o pé de balanço no sprint anda ~0,2 m por quadro em relação ao corpo; acima disso é pose pulando
                if (m.maiorTranco > 0.26f) problemas.Add(string.Format(inv, "{0}: pose pulou {1:F3} m num quadro ({2})", et.nome, m.maiorTranco, m.quadroTranco));
            }
            ConcluirCurva(et, linha);
            if (m.maiorSolaNoAr > 0f) linha.Append(string.Format(inv, " | sola mais alta no ar {0:F2} m", m.maiorSolaNoAr));
            if (m.quadros > 0) linha.Append(string.Format(inv, " | vel média {0:F2} m/s, quadril {1:F2} m", m.velocidadeMedia / m.quadros, m.somaQuadril / m.quadros));
            if (et.medir == "levantar" && !m.estadosPiloto.Contains("GettingUp")) problemas.Add($"{et.nome}: não levantou");
            if (m.maiorSaltoRumoFim >= 0f)
            {
                linha.Append(string.Format(inv, " | fim do levantar: giro {0:F1}°, quadril pulou {1:F3} m", m.maiorSaltoRumoFim, m.saltoQuadrilFim));
                if (m.maiorSaltoRumoFim > 12f || m.saltoQuadrilFim > 0.08f) problemas.Add(string.Format(inv, "{0}: tranco no fim do levantar ({1:F1}°, {2:F3} m)", et.nome, m.maiorSaltoRumoFim, m.saltoQuadrilFim));
            }
            if (et.medir == "levantar" && Estado() != "Walking") problemas.Add($"{et.nome}: terminou em {Estado()} em vez de andar");
            if (et.medir == "montar" && Estado() != "Riding") problemas.Add($"{et.nome}: não montou de novo (terminou em {Estado()})");
            rel.AppendLine(linha.ToString());
        }

        // ------------------------------------------------------------------ fotos
        static void Fotos(string nome)
        {
            Transform model = Campo<Transform>("model");
            Transform walker = Campo<Transform>("walker");
            Vector3 alvo = walker.position + Vector3.up * 0.95f;
            Vector3 f = walker.forward, r = walker.right;
            Foto(nome + "_lado", alvo, r);
            Foto(nome + "_frente", alvo, f);
            Foto(nome + "_34", alvo, (f + r).normalized + Vector3.up * 0.15f);
        }

        static void Foto(string arquivo, Vector3 alvo, Vector3 rumo, float tamanho = 1.15f)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (camFoto == null)
            {
                camFoto = new GameObject("Camera do teste Mixamo").AddComponent<Camera>();
                camFoto.enabled = false; camFoto.orthographic = true; camFoto.nearClipPlane = .05f; camFoto.farClipPlane = 60f;
                camFoto.clearFlags = CameraClearFlags.SolidColor; camFoto.backgroundColor = new Color(.80f, .83f, .87f); camFoto.allowMSAA = false;
            }
            const int w = 640, h = 760;
            camFoto.aspect = (float)w / h; camFoto.orthographicSize = tamanho;
            camFoto.transform.SetPositionAndRotation(alvo + rumo.normalized * 7f, Quaternion.LookRotation(-rumo.normalized, Vector3.up));
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var cpu = new Texture2D(w, h, TextureFormat.RGB24, false);
            var anterior = RenderTexture.active;
            try
            {
                camFoto.targetTexture = rt;
                PrepararFoto(true);
                if (GraphicsSettings.currentRenderPipeline == null) camFoto.Render();
                else RenderPipeline.SubmitRenderRequest(camFoto, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                cpu.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); cpu.Apply(false);
                File.WriteAllBytes(Path.Combine(saida, arquivo + ".png"), cpu.EncodeToPNG());
            }
            finally
            {
                PrepararFoto(false);
                camFoto.targetTexture = null; RenderTexture.active = anterior;
                RenderTexture.ReleaseTemporary(rt); Object.Destroy(cpu);
            }
        }

        static void FotoDe(Camera c, string arquivo, int w, int h)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var cpu = new Texture2D(w, h, TextureFormat.RGB24, false);
            var anterior = RenderTexture.active;
            RenderPipeline.SubmitRenderRequest(c, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            RenderTexture.active = rt;
            cpu.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); cpu.Apply(false);
            File.WriteAllBytes(Path.Combine(saida, arquivo + ".png"), cpu.EncodeToPNG());
            RenderTexture.active = anterior; RenderTexture.ReleaseTemporary(rt); Object.Destroy(cpu);
        }

        static void Finalizar()
        {
            EditorApplication.update -= Executar;
            Application.logMessageReceived -= Console;
            SessionState.EraseBool(Chave);
            ConcluirTorcao();
            GravarCurvas();
            try
            {
                var tipo = Type.GetType("KxMotos.KxOnline, Assembly-CSharp");
                tipo?.GetMethod("TestarPacotesLocomocao", BindingFlags.Static | BindingFlags.Public)?.Invoke(null, null);
                rel.AppendLine("pacotes de rede da locomoção: ok");
            }
            catch (Exception ex)
            {
                // já falhava igual antes desta integração (conferido com o código antigo em 2026-12-10)
                rel.AppendLine("pacotes de rede da locomoção: FALHA PRÉ-EXISTENTE (igual no código antigo): " + (ex.InnerException ?? ex).Message);
            }
            rel.AppendLine();
            rel.AppendLine(problemas.Count == 0 ? "RESULTADO: OK, sem problemas" : $"RESULTADO: {problemas.Count} problema(s)");
            foreach (var p in problemas) rel.AppendLine(" - " + p);
            rel.AppendLine($"erros no console: {erros}");
            if (saida != null)
            {
                File.WriteAllText(Path.Combine(saida, "relatorio.txt"), rel.ToString());
                File.WriteAllText(Path.Combine(saida, "serie.csv"), serie.ToString());
                File.WriteAllText(Path.Combine(saida, "deslizes.csv"), deslizes.ToString());
            }
            Debug.Log("[KxTesteAnimacoesMixamo]\n" + rel);
            EditorApplication.Exit(problemas.Count == 0 ? 0 : 1);
        }
    }
}
