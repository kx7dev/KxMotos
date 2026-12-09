using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Travadas ao mexer a câmera: com o jogo rodando no mapa Projeto Grau 2, a câmera anda pelas ruas (25 m/s) girando
    /// em volta (90°/s), como alguém olhando em volta com o mouse. Mede o tempo de cada quadro e, nos quadros lentos
    /// (mais que o dobro da mediana e acima de 20 ms), lista os marcadores do profiler que mais pesaram.
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteTravadas.Batch
    ///   [-kxTag nome] [-kxPreset 0..3] [-kxSegundos 40] [-kxSemVisual] -logFile &lt;log&gt;  → Logs/Visual/travadas_&lt;tag&gt;.txt
    /// PlayerPrefs do jogo guardados e devolvidos (mesmo esquema do KxFotoCiclo).
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteTravadas
    {
        const string Chave = "kx.teste.travadas", ChaveFim = "kx.teste.travadas.fim";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        static string tag = "teste"; static int preset = 0; static float segundos = 40f;
        static int ultimoQuadro = -1, quadros;
        static float t0 = -1f;
        static readonly List<Vector3> caminho = new List<Vector3>();
        static float distancia;
        static readonly List<(ProfilerRecorder r, string nome)> rec = new List<(ProfilerRecorder, string)>();
        static readonly List<float> dts = new List<float>();
        static readonly List<string> picos = new List<string>();
        static readonly Dictionary<string, double> somaPicos = new Dictionary<string, double>();
        static readonly Dictionary<string, double> somaTodos = new Dictionary<string, double>();
        static readonly StringBuilder rel = new StringBuilder();
        static Camera cam;
        static float fotoACada = -1f, proximaFoto; static int nFoto;

        static KxTesteTravadas()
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
            KxFotoCicloPrefs.Guardar("Logs/Visual/prefs_salvos_travadas.txt");
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kxMoto"); if (i >= 0) PlayerPrefs.SetInt("kx_moto", int.Parse(a[i + 1], inv)); }
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (t0 < 0f) { Iniciar(); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            tag = Arg("-kxTag") ?? tag;
            if (Arg("-kxPreset") is string p) preset = int.Parse(p, inv);
            if (Arg("-kxSegundos") is string s) segundos = float.Parse(s, inv);
            if (preset >= 0) Gfx.ApplyPreset(preset);   // -kxPreset -1: as opções salvas do jogador
            if (Arg("-kxGrama") is string g) KxVegetacao.GramaNivel = int.Parse(g, inv);
            if (Arg("-kxArvores") is string av) KxVegetacao.ArvoresReais = av == "1";
            // -kxHora h: hora fixa do ciclo; -kxFotos s: salva um quadro a cada s segundos (Logs/Visual/travadas_<tag>/)
            if (Arg("-kxHora") is string hh && KxCicloDia.Instance != null) { KxCicloDia.HoraFixa = float.Parse(hh, inv); KxCicloDia.Hora = KxCicloDia.HoraFixa; KxCicloDia.Instance.ForcarAtualizacao(); }
            if (Arg("-kxFotos") is string fs) { fotoACada = float.Parse(fs, inv); proximaFoto = 3f; Directory.CreateDirectory($"Logs/Visual/travadas_{tag}"); }
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            cam = Camera.main;
            var chase = cam.GetComponent<ChaseCamera>(); if (chase != null) chase.enabled = false;
            // em batchmode a câmera só desenha com uma textura de destino (1920x1080, como a tela cheia)
            cam.targetTexture = new RenderTexture(1920, 1080, 24) { name = "TesteTravadas", antiAliasing = Mathf.Max(1, (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)?.msaaSampleCount ?? 1) };
            var m = KxGame.Instance.LocalMoto;
            m.GetComponent<Rigidbody>().isKinematic = true;
            if (m.input != null) m.input.enabled = false;
            // caminho: os pontos de rua do mapa, na ordem (faixas de 6 em 6 m)
            var ta = Resources.Load<TextAsset>("Mapas/ProjetoGrau2_ruas");
            var txt = ta.text; int a = txt.IndexOf("\"ruas\":[", StringComparison.Ordinal) + 8, b = txt.IndexOf(']', a);
            var n = txt.Substring(a, b - a).Split(',').Select(x => float.Parse(x, inv)).ToArray();
            for (int i = 5; i + 4 < n.Length && caminho.Count < 4000; i += 5) caminho.Add(new Vector3(n[i], n[i + 1] + 1.6f, n[i + 2]));
            // marcadores do profiler (todos os disponíveis das categorias que rodam no quadro)
            var hs = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(hs);
            var cats = new HashSet<string> { "Render", "Scripts", "Memory", "Physics", "Lighting", "Loading", "Internal", "GUI", "Animation", "AI", "Audio",
                                             "Video", "Particles", "Network", "Virtual Texturing", "Gui", "VirtualTexturing", "Shader", "Rendering" };
            foreach (var h in hs)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (!cats.Contains(d.Category.Name) || d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if (((int)d.Flags & 128) != 0) continue;   // MarkerFlags.Counter
                var r = ProfilerRecorder.StartNew(d.Category, d.Name, 2, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                rec.Add((r, d.Name));
            }
            rel.AppendLine($"[{tag}] {DateTime.Now:yyyy-MM-dd HH:mm} preset={preset} grama={KxVegetacao.GramaNivel} msaa={cam.targetTexture.antiAliasing} ({QualitySettings.names[QualitySettings.GetQualityLevel()]}) {segundos}s; marcadores gravados: {rec.Count}; caminho {caminho.Count} pontos");
            t0 = Time.realtimeSinceStartup + 2f;   // começa a contar 2 s depois (o primeiro quadro pode compilar shaders)
        }

        static void Passo()
        {
            float t = Time.realtimeSinceStartup - t0;
            if (t < 0f) return;
            float dt = Time.unscaledDeltaTime;
            // câmera: anda pela rua e gira em volta
            distancia += 25f * dt;
            int i = Mathf.Min((int)(distancia / 6f), caminho.Count - 2);
            float f = distancia / 6f - i;
            Vector3 alvo = Vector3.Lerp(caminho[i], caminho[i + 1], (caminho[i + 1] - caminho[i]).sqrMagnitude > 900f ? 0f : f);
            float ang = t * 90f;
            Vector3 off = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 1.2f, -4.5f);
            cam.transform.SetPositionAndRotation(alvo + off, Quaternion.LookRotation(alvo - (alvo + off) + Vector3.up * .3f));
            KxGame.Instance.LocalMoto.transform.position = alvo - Vector3.up * 1.6f;

            if (fotoACada > 0f && t >= proximaFoto)
            {
                proximaFoto += fotoACada;
                var rt = cam.targetTexture; var prev = RenderTexture.active; RenderTexture.active = rt;
                var tx = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tx.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes($"Logs/Visual/travadas_{tag}/{nFoto++:000}_t{t:00.0}_x{alvo.x:0}_z{alvo.z:0}.png".Replace(',', '.'), tx.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tx);
            }
            if (t < 3f) return;   // aquecimento (primeiros quadros)
            quadros++;
            dts.Add(dt * 1000f);
            // marcadores do quadro anterior (o que acabou de ser medido)
            var deste = new List<(double ms, string n)>();
            foreach (var (r, nome) in rec)
            {
                if (!r.Valid || r.Count == 0) continue;
                double ms = r.LastValue / 1e6;
                if (ms <= 0 || ms > 60000) continue;   // marcadores que não são tempo de verdade
                somaTodos.TryGetValue(nome, out var st); somaTodos[nome] = st + ms;
                if (ms > .5) deste.Add((ms, nome));
            }
            if (dts.Count > 30)
            {
                var ord = dts.OrderBy(x => x).ToList(); float med = ord[ord.Count / 2];
                if (dt * 1000f > Mathf.Max(20f, med * 2f))
                {
                    var top = deste.OrderByDescending(x => x.ms).Take(14).ToList();
                    picos.Add($"t={t:0.0}s quadro {dt * 1000f:0.0} ms (mediana {med:0.0}) pos={cam.transform.position:F0}: " + string.Join(" | ", top.Select(x => $"{x.n} {x.ms:0.0}")));
                    foreach (var x in deste) { somaPicos.TryGetValue(x.n, out var sp); somaPicos[x.n] = sp + x.ms; }
                }
            }
            if (t >= segundos + 3f || distancia / 6f >= caminho.Count - 2) Finalizar(0);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f;
            if (dts.Count > 0)
            {
                var ord = dts.OrderBy(x => x).ToList();
                float P(float q) => ord[Mathf.Clamp((int)(q * (ord.Count - 1)), 0, ord.Count - 1)];
                rel.AppendLine($"quadros={dts.Count} média={dts.Average():0.00} ms ({1000f / dts.Average():0} FPS) mediana={P(.5f):0.00} p95={P(.95f):0.00} p99={P(.99f):0.00} máx={ord[ord.Count - 1]:0.0} ms");
                rel.AppendLine($"quadros > 33 ms: {dts.Count(x => x > 33f)}; > 50 ms: {dts.Count(x => x > 50f)}; > 100 ms: {dts.Count(x => x > 100f)}; picos (2x mediana e > 20 ms): {picos.Count}");
                rel.AppendLine("\nsoma nos picos (ms), top 30:");
                foreach (var kv in somaPicos.OrderByDescending(k => k.Value).Take(30)) rel.AppendLine($"  {kv.Value,9:0.0}  {kv.Key}");
                rel.AppendLine("\nmédia por quadro (ms), top 40:");
                foreach (var kv in somaTodos.OrderByDescending(k => k.Value).Take(40)) rel.AppendLine($"  {kv.Value / dts.Count,7:0.000}  {kv.Key}");
                rel.AppendLine("\npicos:");
                foreach (var p in picos.Take(80)) rel.AppendLine("  " + p);
            }
            foreach (var (r, _) in rec) r.Dispose();
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText($"Logs/Visual/travadas_{tag}.txt", rel.ToString());
            Debug.Log("[KxTesteTravadas]\n" + rel);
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
            KxFotoCicloPrefs.Devolver("Logs/Visual/prefs_salvos_travadas.txt");
            EditorApplication.Exit(codigo);
        }
    }
}
