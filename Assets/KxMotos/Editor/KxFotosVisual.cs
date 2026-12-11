using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Fotos de conferência do visual e medição de FPS, com o JOGO rodando (KxGame real, mapa Projeto Grau 2,
    /// predefinição gráfica Ultra, 1920×1080). Mesmas câmeras sempre: na 1ª execução as poses são calculadas
    /// a partir do mapa e gravadas em Logs/Visual/pontos_camera.txt; as execuções seguintes reusam esse arquivo,
    /// então "antes" e "depois" saem exatamente do mesmo ponto.
    ///
    /// Uso (cópia de QA, com placa de vídeo, nunca no projeto aberto do usuário):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxFotosVisual.Batch
    ///             -kxTag antes|depois [-kxSaida Logs/Visual] [-kxSemMotos] -logFile &lt;log&gt;
    ///
    /// Guarda e devolve no fim os PlayerPrefs que o jogo grava (kx_moto, kx_mapa, kx_combustivel_0..11 e as
    /// opções de gráfico kx_gfx_*), que o editor divide entre o projeto do usuário e a cópia de QA.
    /// O FPS medido aqui é o do editor (Play Mode): serve para comparar antes × depois, não é o FPS do jogo instalado.
    /// </summary>
    [InitializeOnLoad]
    public static class KxFotosVisual
    {
        const string Chave = "kx.fotos.visual";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1920, Altura = 1080;
        static readonly int[] MotosAtivas = { 0, 3, 4, 5, 6, 7, 8, 9 };

        struct Pose { public string nome; public Vector3 pos; public Vector3 alvo; public bool noite, fps; }

        static string saida, tag;
        static bool semMotos;
        static int fase, espera, indice, ultimoQuadro = -1, motoIdx;
        static readonly List<Pose> poses = new List<Pose>();
        static readonly StringBuilder rel = new StringBuilder();
        static RenderTexture rt;
        static Camera cam;
        static RenderTexture rtAntigo;
        static Vector3 pontoMoto, rumoMoto;
        static readonly Dictionary<string, string> prefsTexto = new Dictionary<string, string>();
        static readonly Dictionary<string, float> prefsNum = new Dictionary<string, float>();
        static readonly Dictionary<string, int> prefsInt = new Dictionary<string, int>();
        static readonly List<string> prefsAusentes = new List<string>();
        // medição de FPS
        static readonly List<float> amostrasDt = new List<float>();
        static readonly List<double> amostrasCpu = new List<double>(), amostrasGpu = new List<double>();
        static readonly FrameTiming[] tempos = new FrameTiming[1];
        // estado da "noite" (restaurado depois)
        static float solInt, ambInt, skyExp; static Color solCor;

        static KxFotosVisual()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = true;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = true;
            Directory.CreateDirectory("Logs/Visual");
            GuardarPrefs();
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            PlayerPrefs.SetInt("kx_moto", MotosAtivas[0]);
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        // ------------------------------------------------------------------ PlayerPrefs (divididos com o projeto)
        static IEnumerable<string> ChavesPrefs()
        {
            yield return "kx_moto"; yield return "kx_mapa"; yield return "kx_gfx_versao"; yield return "kx_gfx_res";
            for (int k = 0; k < 12; k++) yield return "kx_combustivel_" + k;
            foreach (var k in new[] { "mode", "vsync", "fps", "showfps", "scale", "aa", "msaa", "hdr", "fov", "shadows", "sdist", "cascades", "softshadows",
                                       "lights", "tex", "aniso", "lod", "view", "fog", "refl", "post", "bloom", "tone", "bright", "contrast", "sat", "temp",
                                       "vig", "mblur", "dof", "grain", "chroma" })
                yield return "kx_gfx_" + k;
        }

        static void GuardarPrefs()
        {
            // o tipo de cada chave não é exposto pelo PlayerPrefs: testa texto, depois float, depois int
            foreach (var k in ChavesPrefs())
            {
                if (!PlayerPrefs.HasKey(k)) { prefsAusentes.Add(k); continue; }
                string s = PlayerPrefs.GetString(k, "\u0001");
                if (s != "\u0001" && s.Length > 0) { prefsTexto[k] = s; continue; }
                float f = PlayerPrefs.GetFloat(k, float.NaN);
                if (!float.IsNaN(f)) { prefsNum[k] = f; continue; }
                prefsInt[k] = PlayerPrefs.GetInt(k, 0);
            }
            File.WriteAllText(ArquivoPrefs(), string.Join("\n",
                prefsTexto.Select(p => "s|" + p.Key + "|" + p.Value)
                .Concat(prefsNum.Select(p => "f|" + p.Key + "|" + p.Value.ToString("R", inv)))
                .Concat(prefsInt.Select(p => "i|" + p.Key + "|" + p.Value))
                .Concat(prefsAusentes.Select(k => "x|" + k + "|"))));
        }

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_fotos.txt");

        static void DevolverPrefs()
        {
            // relido do arquivo: a recarga de domínio do Play apaga os dicionários estáticos
            string arq = ArquivoPrefs();
            if (!File.Exists(arq)) return;
            foreach (var linha in File.ReadAllLines(arq))
            {
                var p = linha.Split(new[] { '|' }, 3);
                if (p.Length < 3) continue;
                switch (p[0])
                {
                    case "s": PlayerPrefs.SetString(p[1], p[2]); break;
                    case "f": PlayerPrefs.SetFloat(p[1], float.Parse(p[2], inv)); break;
                    case "i": PlayerPrefs.SetInt(p[1], int.Parse(p[2], inv)); break;
                    case "x": PlayerPrefs.DeleteKey(p[1]); break;
                }
            }
            PlayerPrefs.Save();
            File.Delete(arq);
        }

        // ------------------------------------------------------------------ laço principal
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                switch (fase)
                {
                    case 0: if (++espera > 90) { fase = 1; espera = 0; } return;   // mapa assenta, texturas carregam
                    case 1: Cenario(); return;
                    case 2: Motos(); return;
                    default: Finalizar(0); return;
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
            int i = Array.IndexOf(args, "-kxSaida"), j = Array.IndexOf(args, "-kxTag");
            saida = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/Visual");
            tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
            semMotos = Array.IndexOf(args, "-kxSemMotos") >= 0;
            Directory.CreateDirectory(Path.Combine(saida, tag));

            // gráficos: predefinição Ultra (as escolhas do jogador voltam no fim pelos PlayerPrefs)
            Gfx.ApplyPreset(3);
            KxCicloDia.HoraFixa = 15.5f;   // fotos sempre à mesma hora (antes × depois); a pose da noite usa 22h30
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Texture.streamingTextureForceLoadAll = true;
            FrameTimingManager.CaptureFrameTimings();

            cam = Camera.main;
            foreach (var mb in cam.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.StartsWith("ChaseCamera", StringComparison.Ordinal)) mb.enabled = false;
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "FotoVisual" };
            rtAntigo = cam.targetTexture;
            cam.targetTexture = rt;
            cam.fieldOfView = 60f;

            CarregarOuCriarPoses();
            // a moto fica parada num ponto fixo de rua (aparece igual em todas as fotos)
            var m = KxGame.Instance.LocalMoto;
            var rb = m.GetComponent<Rigidbody>();
            rb.isKinematic = true;
            m.transform.SetPositionAndRotation(pontoMoto, Quaternion.LookRotation(rumoMoto));
            if (m.input != null) m.input.enabled = false;
            Rider.Instance?.ForceRide();

            rel.AppendLine($"[{tag}] {DateTime.Now:yyyy-MM-dd HH:mm} — {Largura}x{Altura}, predefinição Ultra, editor {Application.unityVersion}, GPU {SystemInfo.graphicsDeviceName}");
            rel.AppendLine("ponto;fps_medio;ms_medio;ms_p95;cpu_ms;gpu_ms");
        }

        // ------------------------------------------------------------------ poses
        static string ArquivoPoses => Path.Combine(saida, "pontos_camera.txt");

        static void CarregarOuCriarPoses()
        {
            poses.Clear();
            if (File.Exists(ArquivoPoses))
            {
                foreach (var l in File.ReadAllLines(ArquivoPoses))
                {
                    var p = l.Split(';');
                    if (p.Length < 9 || l.StartsWith("#")) continue;
                    var v = p.Skip(1).Take(6).Select(x => float.Parse(x, inv)).ToArray();
                    var pose = new Pose { nome = p[0], pos = new Vector3(v[0], v[1], v[2]), alvo = new Vector3(v[3], v[4], v[5]), noite = p[7] == "1", fps = p[8] == "1" };
                    if (pose.nome == "_moto") { pontoMoto = pose.pos; rumoMoto = pose.alvo; continue; }
                    poses.Add(pose);
                }
                if (poses.Count > 0) return;
            }
            CriarPoses();
            var sb = new StringBuilder("# nome;px;py;pz;alvox;alvoy;alvoz;noite;fps (gerado por KxFotosVisual; apague para recalcular)\n");
            sb.AppendLine(Linha(new Pose { nome = "_moto", pos = pontoMoto, alvo = rumoMoto }));
            foreach (var p in poses) sb.AppendLine(Linha(p));
            File.WriteAllText(ArquivoPoses, sb.ToString());
        }

        static string Linha(Pose p) => string.Join(";", p.nome, F(p.pos.x), F(p.pos.y), F(p.pos.z), F(p.alvo.x), F(p.alvo.y), F(p.alvo.z), p.noite ? "1" : "0", p.fps ? "1" : "0");
        static string F(float v) => v.ToString("0.###", inv);

        static float Chao(Vector3 p, float acima = 30f)
        {
            if (Physics.Raycast(p + Vector3.up * acima, Vector3.down, out var h, acima + 60f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return h.point.y;
            return p.y;
        }

        static void CriarPoses()
        {
            var ta = Resources.Load<TextAsset>("Mapas/ProjetoGrau2_ruas");
            var txt = ta.text; int a = txt.IndexOf("\"ruas\":[", StringComparison.Ordinal) + 8, b = txt.IndexOf(']', a);
            var n = txt.Substring(a, b - a).Split(',').Select(x => float.Parse(x, inv)).ToArray();
            var pts = new List<Vector3>(); var dirs = new List<Vector3>();
            for (int i = 0; i + 4 < n.Length; i += 5) { pts.Add(new Vector3(n[i], n[i + 1], n[i + 2])); dirs.Add(new Vector3(n[i + 3], 0f, n[i + 4]).normalized); }

            Vector3 P(int k) { var p = pts[k]; p.y = Chao(p, 4f); return p; }
            Vector3 D(int k) => dirs[k].sqrMagnitude > 0.5f ? dirs[k] : Vector3.forward;
            void Add(string nome, Vector3 pos, Vector3 alvo, bool fps = false, bool noite = false) =>
                poses.Add(new Pose { nome = nome, pos = pos, alvo = alvo, fps = fps, noite = noite });

            // moto: perto da oficina do mapa (rua larga, plana), apontada pela rua
            int km = Mais(pts, new Vector3(107f, 13f, 390f));
            pontoMoto = P(km) + Vector3.up * 0.05f; rumoMoto = D(km);

            // Poses urbanas escolhidas no minimapa (XZ do mundo; alturas medidas a partir do chão)
            void Mao(string nome, float cx, float cz, float ch, float ax, float az, float ah, bool fps = false, bool noite = false)
            {
                var c = new Vector3(cx, 0f, cz); c.y = ChaoBaixo(c) + ch;
                var t = new Vector3(ax, 0f, az); t.y = ChaoBaixo(t) + ah;
                Add(nome, c, t, fps, noite);
            }
            Mao("01_rua", -30f, 200f, 1.6f, 60f, 200f, 1.0f, fps: true);              // avenida leste-oeste
            Mao("02_esquina", -40f, 240f, 1.8f, -30f, 200f, 0.5f, fps: true);          // cruzamento
            Mao("03_calcada", 63f, 120f, 1.4f, 63f, 180f, 0.3f);                        // calçada da praça
            Mao("04_fachada", 190f, 203f, 1.7f, 190f, 232f, 4f, fps: true);             // casas da quadra norte
            Mao("05_telhado", 60f, 230f, 25f, 130f, 300f, 0f);                          // telhados
            Mao("06_praca", 120f, 90f, 2.2f, 160f, 140f, 1f, fps: true);                // praça
            // 7 gramado: terreno aberto perto de uma árvore
            var arvore = Objeto("tree 9");
            Vector3 baseArv = arvore != null ? arvore.bounds.center - Vector3.up * arvore.bounds.extents.y : Vector3.zero;
            var g7 = baseArv + new Vector3(16f, 0f, -12f); g7.y = Chao(g7) + 1.4f;
            Add("07_gramado", g7, baseArv + new Vector3(-6f, 0.5f, 6f));
            // 8 árvore de perto
            if (arvore != null)
            {
                var c8 = arvore.bounds.center; var e8 = arvore.bounds.extents.magnitude;
                var o8 = c8 + new Vector3(e8 * 1.2f, 0f, e8 * 0.6f); o8.y = Chao(o8) + 1.7f;
                Add("08_arvore", o8, c8);
            }
            Mao("09_posto", -100f, 505f, 1.8f, -115f, 450f, 1.5f, fps: true);          // posto (LocaisMapa.cs)
            Mao("10_oficina", 95f, 360f, 1.8f, 105f, 395f, 3f);                         // oficina de motos
            Mao("11_noite", -30f, 200f, 1.6f, 60f, 200f, 1.0f, noite: true);            // a mesma rua, sem sol
            Add("12_aerea", new Vector3(-150f, 95f, 0f), new Vector3(50f, 0f, 250f));    // bairro visto do alto
        }

        /// <summary>Altura do chão: o acerto mais baixo com face para cima (ignora copa de árvore, fio, toldo).</summary>
        static float ChaoBaixo(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, 120f, p.z), Vector3.down, 260f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float y = float.NaN;
            foreach (var h in hits) if (h.normal.y > 0.7f && (float.IsNaN(y) || h.point.y < y)) y = h.point.y;
            return float.IsNaN(y) ? Chao(p) : y;
        }

        static Vector3 Cross(Vector3 d) => Vector3.Cross(Vector3.up, d);

        static int Mais(List<Vector3> pts, Vector3 alvo)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < pts.Count; i++) { float d = (pts[i] - alvo).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        static int Esquina(List<Vector3> pts, List<Vector3> dirs)
        {
            int best = pts.Count / 3; float maior = 0f;
            for (int i = 8; i < pts.Count - 8; i += 3)
            {
                if ((pts[i - 8] - pts[i]).magnitude > 30f || (pts[i + 8] - pts[i]).magnitude > 30f) continue;   // pontos de faixas diferentes
                float ang = Vector3.Angle(dirs[i - 8], dirs[i + 8]);
                if (ang > 60f && ang < 120f && ang > maior) { maior = ang; best = i; if (ang > 85f) break; }
            }
            return best;
        }

        static Renderer Objeto(string prefixo)
        {
            Renderer melhor = null;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                if (r.name.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) && (melhor == null || string.CompareOrdinal(r.name, melhor.name) < 0)) melhor = r;
            return melhor;
        }

        static bool Perto(string prefixo, float distancia, float altura, out (Vector3, Vector3) pose)
        {
            var r = Objeto(prefixo);
            pose = (Vector3.zero, Vector3.zero);
            if (r == null) return false;
            var c = r.bounds.center;
            var o = c + new Vector3(distancia * 0.8f, 0f, -distancia * 0.6f);
            o.y = Chao(o) + altura;
            pose = (o, c);
            return true;
        }

        // ------------------------------------------------------------------ cenário
        static void Cenario()
        {
            if (indice >= poses.Count) { fase = semMotos ? 3 : 2; indice = 0; espera = 0; motoIdx = 0; return; }
            var p = poses[indice];
            if (espera == 0)
            {
                cam.transform.SetPositionAndRotation(p.pos, Quaternion.LookRotation(p.alvo - p.pos));
                Noite(p.noite);
                amostrasDt.Clear(); amostrasCpu.Clear(); amostrasGpu.Clear();
            }
            espera++;
            if (espera < 40) return;                                   // probes, sombras e TAA assentam
            if (p.fps && espera < 40 + 240) { Amostra(); return; }     // 240 quadros de medição
            Foto(p.nome);
            if (p.fps) RegistrarFps(p.nome);
            if (p.noite) Noite(false);
            indice++; espera = 0;
        }

        static void Noite(bool ligar)
        {
            // com o ciclo de dia e noite: 22h30 de verdade (lua, postes, janelas e farol); fora dela, 15h30
            if (KxCicloDia.Instance != null)
            {
                KxCicloDia.HoraFixa = ligar ? 22.5f : 15.5f;
                KxCicloDia.Hora = KxCicloDia.HoraFixa;
                KxCicloDia.Instance.ForcarAtualizacao();
                return;
            }
            var sol = RenderSettings.sun != null ? RenderSettings.sun : Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).FirstOrDefault(l => l.type == LightType.Directional && l.enabled);
            if (ligar)
            {
                solInt = sol != null ? sol.intensity : 1f; solCor = sol != null ? sol.color : Color.white;
                ambInt = RenderSettings.ambientIntensity; skyExp = RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure") ? RenderSettings.skybox.GetFloat("_Exposure") : 1f;
                if (sol != null) { sol.intensity = 0.04f; sol.color = new Color(0.55f, 0.65f, 1f); }
                RenderSettings.ambientIntensity = 0.12f;
                if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", 0.03f);
            }
            else
            {
                if (sol != null && solInt > 0f) { sol.intensity = solInt; sol.color = solCor; }
                RenderSettings.ambientIntensity = ambInt > 0f ? ambInt : 1f;
                if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", skyExp > 0f ? skyExp : 1f);
            }
        }

        static void Amostra()
        {
            amostrasDt.Add(Time.unscaledDeltaTime);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, tempos) > 0)
            {
                if (tempos[0].cpuFrameTime > 0) amostrasCpu.Add(tempos[0].cpuFrameTime);
                if (tempos[0].gpuFrameTime > 0) amostrasGpu.Add(tempos[0].gpuFrameTime);
            }
        }

        static void RegistrarFps(string nome)
        {
            var dt = amostrasDt.Skip(10).OrderBy(x => x).ToList();
            if (dt.Count == 0) return;
            float media = dt.Average();
            float p95 = dt[Mathf.Clamp(Mathf.RoundToInt(dt.Count * 0.95f), 0, dt.Count - 1)];
            string cpu = amostrasCpu.Count > 0 ? amostrasCpu.Average().ToString("0.00", inv) : "n/d";
            string gpu = amostrasGpu.Count > 0 ? amostrasGpu.Average().ToString("0.00", inv) : "n/d";
            rel.AppendLine($"{nome};{(1f / media).ToString("0.0", inv)};{(media * 1000f).ToString("0.00", inv)};{(p95 * 1000f).ToString("0.00", inv)};{cpu};{gpu}");
        }

        // ------------------------------------------------------------------ motos
        static void Motos()
        {
            if (motoIdx >= MotosAtivas.Length) { fase = 3; return; }
            int alvo = MotosAtivas[motoIdx];
            var g = KxGame.Instance;
            if (g.TrocandoMoto) { espera = 0; return; }
            if (KxGame.MotoAtual != alvo)
            {
                if (espera == 0) g.TrocarMoto(alvo);
                espera++;
                if (espera > 600) { rel.AppendLine($"moto {alvo}: não trocou"); motoIdx++; espera = 0; }
                return;
            }
            var m = g.LocalMoto;
            if (espera == 0 || espera == 1)
            {
                var rb = m.GetComponent<Rigidbody>();
                rb.isKinematic = true;
                m.transform.SetPositionAndRotation(pontoMoto, Quaternion.LookRotation(rumoMoto));
                if (m.input != null) m.input.enabled = false;
                Rider.Instance?.ForceRide();
            }
            espera++;
            var f = m.transform.forward; var r = m.transform.right; var c = m.transform.position + Vector3.up * 0.65f;
            string nome = "moto" + alvo.ToString("00") + "_" + Limpar(KxGame.MotoNomes[Mathf.Clamp(alvo, 0, KxGame.MotoNomes.Length - 1)]);
            if (espera == 30) Mirar(c + f * 2.4f + r * 1.9f + Vector3.up * 0.45f, c);                 // 3/4 frente
            else if (espera == 70) Foto("13_" + nome);
            else if (espera == 72 && alvo == MotosAtivas[0]) Mirar(c + f * 0.55f + r * 0.95f - Vector3.up * 0.2f, c + f * 0.62f - Vector3.up * 0.3f);   // pneu dianteiro
            else if (espera == 110 && alvo == MotosAtivas[0]) Foto("14_pneu_" + nome);
            else if (espera == 112 && alvo == MotosAtivas[0]) Mirar(c + r * 0.9f + Vector3.up * 0.55f + f * 0.1f, c + Vector3.up * 0.35f + f * 0.15f);   // pintura do tanque
            else if (espera == 150 && alvo == MotosAtivas[0]) Foto("15_pintura_" + nome);
            else if (espera > 152 || (espera > 72 && alvo != MotosAtivas[0])) { motoIdx++; espera = 0; }
        }

        static void Mirar(Vector3 pos, Vector3 alvo) => cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(alvo - pos));

        static string Limpar(string s) => new string(KxInventarioVisual.Normalizar(s).Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        static void Foto(string nome)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, tag, nome + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // ------------------------------------------------------------------ fim
        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try
            {
                // memória das texturas usadas pelos renderers da cena (mapa + moto), na plataforma do editor (PC)
                var vistas = new HashSet<Texture>();
                long bytes = 0;
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        foreach (var pn in m.GetTexturePropertyNames())
                        {
                            var t = m.GetTexture(pn);
                            if (t != null && vistas.Add(t)) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
                        }
                    }
                rel.AppendLine($"memoria_texturas_cena_mb;{bytes / 1048576};texturas;{vistas.Count}");
                if (cam != null) cam.targetTexture = rtAntigo;
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            }
            catch (Exception e) { rel.AppendLine("aviso no fim: " + e.Message); }
            DevolverPrefs();
            try { File.WriteAllText(Path.Combine(saida, $"fps_{tag}.csv"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxVisual] Fotos e FPS (" + tag + "):\n" + rel);
            EditorApplication.Exit(codigo);
        }
    }
}
