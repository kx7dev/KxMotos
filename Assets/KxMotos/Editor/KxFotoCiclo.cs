using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Fotos de conferência do ciclo de dia e noite (KxCicloDia), com o JOGO rodando no mapa Projeto Grau 2:
    /// as mesmas câmeras fixas (Logs/Visual/pontos_camera.txt) em vários horários, mais a primeira pessoa
    /// (farol) e uma vista de rua com postes. Também mede o FPS de cada horário.
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxFotoCiclo.Batch
    ///   [-kxTag nome] [-kxHoras 7,15.5,22.5] -logFile &lt;log&gt;   → Logs/Visual/ciclo/&lt;tag&gt;/
    /// PlayerPrefs do jogo guardados e devolvidos depois de sair do Play.
    /// </summary>
    [InitializeOnLoad]
    public static class KxFotoCiclo
    {
        const string Chave = "kx.fotos.ciclo", ChaveFim = "kx.fotos.ciclo.fim";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static float[] horas = { 7f, 10f, 15.5f, 17.65f, 18.3f, 19f, 22.5f };
        static string[] Poses = { "01_rua", "02_esquina", "04_fachada", "06_praca", "07_gramado", "08_arvore", "09_posto", "12_aerea" };
        static string saida, tag;
        static int ultimoQuadro = -1, indiceHora, indicePose, espera;
        static RenderTexture rt; static Camera cam;
        static readonly Dictionary<string, (Vector3 p, Vector3 a)> poses = new Dictionary<string, (Vector3, Vector3)>();
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly List<float> dts = new List<float>();

        static KxFotoCiclo()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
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
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        internal static IEnumerable<string> ChavesPrefs()
        {
            yield return "kx_moto"; yield return "kx_mapa"; yield return "kx_gfx_versao"; yield return "kx_gfx_res";
            for (int k = 0; k < 12; k++) { yield return "kx_combustivel_" + k; yield return "kx_rabeta_gasta_" + k; }
            foreach (var k in new[] { "mode", "vsync", "fps", "showfps", "scale", "aa", "msaa", "hdr", "fov", "shadows", "sdist", "cascades", "softshadows",
                                       "lights", "tex", "aniso", "lod", "view", "fog", "refl", "post", "bloom", "tone", "bright", "contrast", "sat", "temp",
                                       "vig", "mblur", "dof", "grain", "chroma", "ciclo", "horario", "diaminutos", "grama3d", "vento", "arvores" })
                yield return "kx_gfx_" + k;
        }
        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_ciclo.txt");
        static void GuardarPrefs() => KxFotoCicloPrefs.Guardar(ArquivoPrefs());
        static void DevolverPrefs() => KxFotoCicloPrefs.Devolver(ArquivoPrefs());

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto || KxCicloDia.Instance == null) return;
                if (saida == null) { Iniciar(); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            int j = Array.IndexOf(args, "-kxTag"), h = Array.IndexOf(args, "-kxHoras");
            tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
            if (h >= 0 && h + 1 < args.Length) horas = args[h + 1].Split(',').Select(s => float.Parse(s, inv)).ToArray();
            saida = Path.GetFullPath(Path.Combine("Logs/Visual/ciclo", tag));
            Directory.CreateDirectory(saida);
            // -kxPreset 0..3 (Baixo..Ultra; padrão Ultra) e -kxPoses arquivo (nome;px;py;pz;alvox;alvoy;alvoz por linha)
            int pr = Array.IndexOf(args, "-kxPreset");
            Gfx.ApplyPreset(pr >= 0 && pr + 1 < args.Length ? int.Parse(args[pr + 1], inv) : 3);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24) { name = "FotoCiclo" };
            cam.targetTexture = rt;
            int ap = Array.IndexOf(args, "-kxPoses");
            string arqPoses = ap >= 0 && ap + 1 < args.Length ? args[ap + 1] : "Logs/Visual/pontos_camera.txt";
            if (ap >= 0) Poses = File.ReadAllLines(arqPoses).Where(x => x.Length > 3 && !x.StartsWith("#") && !x.StartsWith("_")).Select(x => x.Split(';')[0]).ToArray();
            foreach (var l in File.ReadAllLines(arqPoses).Concat(ap >= 0 ? File.ReadAllLines("Logs/Visual/pontos_camera.txt").Where(x => x.StartsWith("_moto")) : Enumerable.Empty<string>()))
            {
                if (l.StartsWith("#")) continue;
                var p = l.Split(';'); var v = p.Skip(1).Take(6).Select(x => float.Parse(x, inv)).ToArray();
                if (p[0] == "_moto") { pontoMoto = new Vector3(v[0], v[1], v[2]); rumoMoto = new Vector3(v[3], v[4], v[5]); }
                else poses[p[0]] = (new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
            }
            var m = KxGame.Instance.LocalMoto;
            m.GetComponent<Rigidbody>().isKinematic = true;
            m.transform.SetPositionAndRotation(pontoMoto, Quaternion.LookRotation(rumoMoto));
            if (m.input != null) m.input.enabled = false;
            Rider.Instance?.ForceRide();
            rel.AppendLine($"[{tag}] {DateTime.Now:yyyy-MM-dd HH:mm} — 1920x1080 Ultra; hora;pose;fps");
            espera = 0;
        }

        static void Passo()
        {
            if (indiceHora >= horas.Length) { Finalizar(0); return; }
            float hora = horas[indiceHora];
            var chase = cam.GetComponent<ChaseCamera>();
            if (espera == 0)
            {
                KxCicloDia.HoraFixa = hora; KxCicloDia.Hora = hora;
                KxCicloDia.Instance.ForcarAtualizacao();
            }
            espera++;
            // poses fixas (a câmera do jogo fica desligada durante elas); a última "pose" é a primeira pessoa na moto
            bool primeiraPessoa = indicePose >= Poses.Length;
            if (espera == 1)
            {
                if (chase != null) chase.enabled = primeiraPessoa;
                if (primeiraPessoa) { while (chase != null && !chase.FirstPerson) chase.CycleView(); }
                else
                {
                    var (p, a) = poses[Poses[indicePose]];
                    // pose "lua...": mira direto na Lua com zoom (confere o disco e a fase)
                    bool lua = Poses[indicePose].StartsWith("lua");
                    cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(lua ? KxCicloDia.DirLua : a - p));
                    cam.fieldOfView = lua ? 4f : 60f;
                }
                dts.Clear();
            }
            if (espera > 30 && espera <= 90) dts.Add(Time.unscaledDeltaTime);
            if (espera < 95) return;
            string nome = primeiraPessoa ? "pp_moto" : Poses[indicePose];
            Foto($"{hora:00.00}h_{nome}".Replace(',', '.'));
            cam.fieldOfView = 60f;
            float fps = dts.Count > 0 ? 1f / dts.Average() : 0f;
            rel.AppendLine($"{hora.ToString("0.00", inv)};{nome};{fps.ToString("0.0", inv)};grama {KxVegetacao.BlocosAtivos}/{KxVegetacao.BlocosDesenhados} blocos, {KxVegetacao.TufosDesenhados} tufos");
            indicePose++; espera = 1;
            if (indicePose > Poses.Length)
            {
                if (chase != null) { while (chase.FirstPerson) chase.CycleView(); chase.enabled = false; }
                indicePose = 0; indiceHora++; espera = 0;
            }
            else espera = 0;
        }

        static void Foto(string nome)
        {
            // sem cam.Render(): a imagem é a do último quadro do jogo (com o que é desenhado por instância — grama 3D,
            // brilho das luminárias — que uma renderização avulsa não inclui)
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f;
            try { if (cam != null) cam.targetTexture = null; } catch { }
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxFotoCiclo]\n" + rel);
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

    /// <summary>Guarda e devolve os PlayerPrefs do jogo (o editor divide com o projeto do kx) nos testes de fotos e de travadas.</summary>
    public static class KxFotoCicloPrefs
    {
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        public static void Guardar(string arquivo)
        {
            // se sobrou uma cópia de uma execução que não devolveu (interrompida), ela é a original: não sobrescreve
            if (File.Exists(arquivo)) { Debug.LogWarning("[KxFotoCicloPrefs] cópia anterior mantida: " + arquivo); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo)));
            var linhas = new List<string>();
            foreach (var k in KxFotoCiclo.ChavesPrefs())
            {
                if (!PlayerPrefs.HasKey(k)) { linhas.Add("x|" + k + "|"); continue; }
                string s = PlayerPrefs.GetString(k, "0001");
                if (s != "0001" && s.Length > 0) { linhas.Add("s|" + k + "|" + s); continue; }
                float f = PlayerPrefs.GetFloat(k, float.NaN);
                if (!float.IsNaN(f)) { linhas.Add("f|" + k + "|" + f.ToString("R", inv)); continue; }
                linhas.Add("i|" + k + "|" + PlayerPrefs.GetInt(k, 0));
            }
            File.WriteAllText(arquivo, string.Join("\n", linhas));
        }
        public static void Devolver(string arquivo)
        {
            if (!File.Exists(arquivo)) return;
            foreach (var linha in File.ReadAllLines(arquivo))
            {
                var p = linha.Split(new[] { '|' }, 3); if (p.Length < 3) continue;
                switch (p[0])
                {
                    case "s": PlayerPrefs.SetString(p[1], p[2]); break;
                    case "f": PlayerPrefs.SetFloat(p[1], float.Parse(p[2], inv)); break;
                    case "i": PlayerPrefs.SetInt(p[1], int.Parse(p[2], inv)); break;
                    case "x": PlayerPrefs.DeleteKey(p[1]); break;
                }
            }
            PlayerPrefs.Save(); File.Delete(arquivo);
        }
    }
}
