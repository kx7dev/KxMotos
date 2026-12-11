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
    /// Teste de freio e de marcha à ré com o MotoController real, numa pista plana montada longe do mapa
    /// (um passo de física por quadro, como o KxTesteSuspensao):
    ///   - frenagens: dianteiro a 60 e 100 km/h, dianteiro + traseiro a 100 km/h e só traseiro a 60 km/h, como o
    ///     jogador faz (solta o acelerador e segura o botão). Mede distância, tempo, desaceleração média e máxima,
    ///     tempo até 90 % da desaceleração, quanto a traseira levanta (RL) e se caiu;
    ///   - ré: parada, segurando FREIO; mede quanto demora para começar a andar para trás, a velocidade, os trancos
    ///     (variação da velocidade) e a ré esterçando. Fotos de lado do piloto empurrando com os pés.
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteFreioRe.Batch
    ///   [-kxTag nome] [-kxMotos 0,3,5] -logFile &lt;log&gt;   → Logs/Visual/freio_re/&lt;tag&gt;/
    /// PlayerPrefs do jogo (moto, mapa, combustível, rabeta, montagem) são guardados e devolvidos depois de sair do Play.
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteFreioRe
    {
        const string Chave = "kx.teste.freiore", ChaveFim = "kx.teste.freiore.fim";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static readonly Vector3 Origem = new Vector3(5000f, 0f, 0f);

        static string saida, tag;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static int indiceMoto, quadro, ultimoQuadro = -1, etapa;
        static MotoController moto; static Rigidbody rb; static Rider piloto;
        static readonly StringBuilder rel = new StringBuilder();
        static StringBuilder serie;
        static RenderTexture rt; static Camera camFoto;

        // cenário em andamento
        sealed class Cenario { public string nome; public float kmh, freio, traseiro, esterco, duracao, corpo; public bool re; }
        static readonly Cenario[] Roteiro =
        {
            new Cenario { nome = "freio_60", kmh = 60, freio = 1, duracao = 12 },
            new Cenario { nome = "freio_100", kmh = 100, freio = 1, duracao = 15 },
            new Cenario { nome = "freio_100_ambos", kmh = 100, freio = 1, traseiro = 1, duracao = 15 },
            new Cenario { nome = "traseiro_60", kmh = 60, traseiro = 1, duracao = 15 },
            new Cenario { nome = "rl_corpo_60", kmh = 60, freio = 1, corpo = -1, duracao = 12 },   // RL pedido: corpo à frente + freio
            new Cenario { nome = "re_reta", re = true, freio = 1, duracao = 9 },
            new Cenario { nome = "re_esterco", re = true, freio = 1, esterco = .7f, duracao = 9 },
        };
        static Cenario atual; static float t, x0Dist, vIni, maxDecel, tempo90, minWheelie, distancia, inicioRe = -1f, primeiroMov = -1f;
        static Vector3 pos0; static float yaw0; static readonly List<float> velRe = new List<float>(); static bool caiu;
        static readonly List<(float t, float d)> decels = new List<(float, float)>();

        static KxTesteFreioRe()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = false;
            Directory.CreateDirectory("Logs/Visual");
            GuardarPrefs();
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kxMotos");
            if (i >= 0 && i + 1 < args.Length) motos = args[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
            PlayerPrefs.SetInt("kx_moto", motos[0]); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        // ------------------------------------------------------------------ PlayerPrefs
        static IEnumerable<string> ChavesPrefs()
        {
            yield return "kx_moto"; yield return "kx_mapa";
            for (int k = 0; k < 12; k++) { yield return "kx_combustivel_" + k; yield return "kx_rabeta_gasta_" + k; yield return "kx_pg2_montagem_" + k; }
        }
        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_freio_re.txt");
        static void GuardarPrefs()
        {
            var linhas = new List<string>();
            foreach (var k in ChavesPrefs())
            {
                if (!PlayerPrefs.HasKey(k)) { linhas.Add("x|" + k + "|"); continue; }
                string s = PlayerPrefs.GetString(k, "\u0001");
                if (s != "\u0001" && s.Length > 0) { linhas.Add("s|" + k + "|" + s.Replace("\n", "\\n")); continue; }
                float f = PlayerPrefs.GetFloat(k, float.NaN);
                if (!float.IsNaN(f)) { linhas.Add("f|" + k + "|" + f.ToString("R", inv)); continue; }
                linhas.Add("i|" + k + "|" + PlayerPrefs.GetInt(k, 0));
            }
            File.WriteAllText(ArquivoPrefs(), string.Join("\n", linhas));
        }
        static void DevolverPrefs()
        {
            string arq = ArquivoPrefs(); if (!File.Exists(arq)) return;
            foreach (var linha in File.ReadAllLines(arq))
            {
                var p = linha.Split(new[] { '|' }, 3); if (p.Length < 3) continue;
                switch (p[0])
                {
                    case "s": PlayerPrefs.SetString(p[1], p[2].Replace("\\n", "\n")); break;
                    case "f": PlayerPrefs.SetFloat(p[1], float.Parse(p[2], inv)); break;
                    case "i": PlayerPrefs.SetInt(p[1], int.Parse(p[2], inv)); break;
                    case "x": PlayerPrefs.DeleteKey(p[1]); break;
                }
            }
            PlayerPrefs.Save(); File.Delete(arq);
        }

        // ------------------------------------------------------------------ laço
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null) return;
                if (saida == null) Iniciar();
                quadro++;
                if (indiceMoto >= motos.Length) { Finalizar(0); return; }
                if (etapa == 0) { Trocar(); return; }
                Rodar();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            int j = Array.IndexOf(args, "-kxTag");
            tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
            saida = Path.GetFullPath(Path.Combine("Logs/Visual/freio_re", tag));
            Directory.CreateDirectory(saida);
            Time.captureFramerate = Mathf.RoundToInt(1f / Time.fixedDeltaTime);
            var raiz = new GameObject("PistaFreioRe").transform;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Piso"; g.transform.SetParent(raiz, false);
            g.transform.position = Origem + new Vector3(0f, -.5f, 380f); g.transform.localScale = new Vector3(60f, 1f, 800f);
            rt = new RenderTexture(1280, 720, 24) { name = "FotoFreioRe" };
            camFoto = new GameObject("CamFotoFreioRe").AddComponent<Camera>();
            camFoto.CopyFrom(Camera.main); camFoto.targetTexture = rt; camFoto.enabled = false; camFoto.fieldOfView = 28f;
            rel.AppendLine($"[{tag}] {DateTime.Now:yyyy-MM-dd HH:mm} — passo de física {Time.fixedDeltaTime * 1000f:F0} ms");
            rel.AppendLine("moto;cenario;v_inicial_kmh;distancia_m;tempo_s;decel_media_g;decel_max_g;t90_s;traseira_levantou_graus;re_inicio_s;re_primeiro_mov_s;re_vel_media_ms;re_vel_max_ms;re_variacao_ms;re_distancia_m;re_giro_graus;caiu");
        }

        static void Entrada(string prop, float v) =>
            typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado).SetValue(moto.input, v);
        static void Definir(object o, string campo, object v) => o.GetType().GetField(campo, Privado)?.SetValue(o, v);

        static void Trocar()
        {
            int alvo = motos[indiceMoto];
            var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo) { if (quadro % 60 == 1) g.TrocarMoto(alvo); return; }
            if (quadro < 30) return;
            moto = g.LocalMoto; rb = moto.GetComponent<Rigidbody>(); piloto = Rider.Instance;
            moto.input.enabled = false;
            etapa = 1; Comecar(0);
        }

        static int indiceCenario;
        static void Comecar(int i)
        {
            indiceCenario = i; atual = Roteiro[i];
            if (moto.Tanque != null) moto.Tanque.litros = moto.Tanque.capacidade;
            moto.ResetTo(Origem + Vector3.up * .035f, Quaternion.identity);
            piloto?.ForceRide();
            float v = atual.kmh / 3.6f;
            Definir(moto, "forwardSpeed", v);
            rb.linearVelocity = Vector3.forward * v;
            t = 0f; maxDecel = 0f; tempo90 = -1f; minWheelie = 0f; distancia = 0f; inicioRe = primeiroMov = -1f; caiu = false;
            vIni = atual.kmh; pos0 = rb.position; yaw0 = moto.transform.eulerAngles.y; velRe.Clear(); decels.Clear();
            serie = new StringBuilder("t;kmh;decel_g;wheelie;freio;traseiro;reversing;preparando;apoio_re\n");
        }

        static float vAnt;
        static void Rodar()
        {
            float dt = Time.fixedDeltaTime;
            t += dt;
            float kmh = moto.ForwardSpeed * 3.6f;
            // o jogador solta o acelerador e segura o botão; mantém a moto engatada (marcha) — sem embreagem
            Entrada("Throttle", 0f);
            Entrada("Steer", atual.esterco);
            Entrada("Brake", atual.freio);
            Entrada("RearBrake", atual.traseiro);
            Entrada("Clutch", 0f);
            Entrada("Body", atual.corpo);
            float decel = t > dt * 1.5f ? (vAnt - moto.ForwardSpeed) / dt / 9.81f : 0f;
            vAnt = moto.ForwardSpeed;
            if (!atual.re)
            {
                if (moto.ForwardSpeed > .3f)
                {
                    maxDecel = Mathf.Max(maxDecel, decel);
                    decels.Add((t, decel));
                    distancia = Vector3.Dot(rb.position - pos0, Vector3.forward);
                }
                minWheelie = Mathf.Min(minWheelie, moto.Wheelie);
            }
            else
            {
                if (inicioRe < 0f && moto.Reversing) inicioRe = t;
                if (primeiroMov < 0f && moto.ForwardSpeed < -.05f) primeiroMov = t;
                if (primeiroMov >= 0f && t > primeiroMov + .5f) velRe.Add(-moto.ForwardSpeed);
                if (Mathf.Abs(t - 3f) < dt * .5f) FotoLado("re_3s"); if (Mathf.Abs(t - 6f) < dt * .5f) FotoLado("re_6s");
            }
            caiu |= moto.Crashed || moto.Fallen;
            float apoio = piloto != null ? piloto.ForcaApoioRe(moto) : 0f;
            string dbg = "";
            if (atual.re && piloto != null)
            {
                object Cp(string n) => typeof(Rider).GetField(n, Privado)?.GetValue(piloto);
                var foot = Cp("footL") as Transform; var thigh = Cp("thighL") as Transform;
                dbg = $";{F((float)Cp("reverseU"))};{F((float)Cp("revStanceL"))};{F((float)Cp("revStanceR"))};{Cp("revPlantL")};{(foot != null ? F(foot.position.y - rb.position.y) : "-")};{(thigh != null ? F(thigh.position.y - rb.position.y) : "-")};{Cp("state")}";
            }
            serie.AppendLine(string.Join(";", F(t), F(kmh), F(decel), F(moto.Wheelie), F(atual.freio), F(atual.traseiro), moto.Reversing ? 1 : 0, moto.PreparandoRe ? 1 : 0, F(apoio)) + dbg);

            bool acabou = t >= atual.duracao || caiu || (!atual.re && moto.ForwardSpeed <= .3f && t > .5f);
            if (!acabou) return;
            float tParada = t;
            if (!atual.re) { var ok = decels.FirstOrDefault(x => x.d >= .9f * maxDecel); tempo90 = ok.t; }   // tempo até 90 % da freada máxima
            string linha;
            if (!atual.re)
            {
                float vms = vIni / 3.6f;
                float media = distancia > .1f ? vms * vms / (2f * distancia) / 9.81f : 0f;
                linha = string.Join(";", KxGame.MotoAtual, atual.nome, F(vIni), F(distancia), F(tParada), F(media), F(maxDecel), F(tempo90), F(-minWheelie), "", "", "", "", "", "", "", caiu ? "sim" : "nao");
            }
            else
            {
                float med = velRe.Count > 0 ? velRe.Average() : 0f, mx = velRe.Count > 0 ? velRe.Max() : 0f;
                float varia = velRe.Count > 1 ? Mathf.Sqrt(velRe.Select(x => (x - med) * (x - med)).Average()) : 0f;
                float dist = -Vector3.Dot(rb.position - pos0, moto.transform.forward);
                float giro = Mathf.DeltaAngle(yaw0, moto.transform.eulerAngles.y);
                linha = string.Join(";", KxGame.MotoAtual, atual.nome, "0", "", "", "", "", "", "", F(inicioRe), F(primeiroMov), F(med), F(mx), F(varia), F(Vector3.Distance(rb.position, pos0)), F(giro), caiu ? "sim" : "nao");
            }
            rel.AppendLine(linha);
            File.WriteAllText(Path.Combine(saida, $"serie_m{KxGame.MotoAtual}_{atual.nome}.csv"), serie.ToString());
            if (indiceCenario + 1 < Roteiro.Length) Comecar(indiceCenario + 1);
            else { indiceMoto++; etapa = 0; quadro = 0; }
        }

        static void FotoLado(string nome)
        {
            var c = moto.transform.position + Vector3.up * .7f;
            camFoto.transform.position = c + moto.transform.right * 4.2f + Vector3.up * .4f - moto.transform.forward * .3f;
            camFoto.transform.LookAt(c);
            camFoto.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, $"moto{KxGame.MotoAtual:00}_{atual.nome}_{nome}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static string F(float v) => v.ToString("0.###", inv);

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            Time.captureFramerate = 0;
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.csv"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxTesteFreioRe]\n" + rel);
            SessionState.SetInt(ChaveFim, codigo);
            EditorApplication.playModeStateChanged += AoMudarPlay;
            EditorApplication.ExitPlaymode();
        }
        static void AoMudarPlay(PlayModeStateChange e) { if (e == PlayModeStateChange.EnteredEditMode) Encerrar(); }
        static void Encerrar()
        {
            int codigo = SessionState.GetInt(ChaveFim, -1); if (codigo < 0) return;
            SessionState.EraseInt(ChaveFim);
            EditorApplication.playModeStateChanged -= AoMudarPlay;
            DevolverPrefs();
            EditorApplication.Exit(codigo);
        }
    }
}
