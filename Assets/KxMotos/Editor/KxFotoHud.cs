using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Fotos do HUD e dos menus (pausa, gráficos, mapa, garagem, créditos) em vários formatos de tela, com o jogo
    /// rodando: PC (16:9, 21:9, 16:10, janela pequena) ou toque (iPhone com notch, iPhone SE, iPad), com a área segura
    /// do aparelho simulada (Hud.TesteTela/TesteAreaSegura). Também confere, por formato, se algum elemento do HUD
    /// sai da área segura ou se dois botões se sobrepõem. Saída: Logs/Visual/hud/&lt;tag&gt;/ + relatorio.txt.
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxFotoHud.Batch
    ///   -kxToque 0|1 [-kxTag nome] -logFile &lt;log&gt;
    /// As fotos passam pelo pós-processamento da câmera (o canvas vira "Screen Space - Camera"): cores do HUD
    /// ficam um pouco diferentes do jogo, a posição é a mesma.
    /// </summary>
    [InitializeOnLoad]
    public static class KxFotoHud
    {
        const string Chave = "kx.foto.hud", ChaveFim = "kx.foto.hud.fim", ChaveToque = "kx.foto.hud.toque", ChaveTag = "kx.foto.hud.tag";
        const string ArqPrefs = "Logs/Visual/prefs_salvos_hud.txt";
        const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        struct Tela { public string nome; public int w, h; public Rect seg; }

        static readonly Tela[] TelasPc =
        {
            new Tela { nome = "pc_1920x1080", w = 1920, h = 1080 },
            new Tela { nome = "pc_2560x1080", w = 2560, h = 1080 },
            new Tela { nome = "pc_1680x1050", w = 1680, h = 1050 },
            new Tela { nome = "pc_1280x720", w = 1280, h = 720 },
        };
        // iPhone 15 Pro deitado: 59 pt de cada lado (ilha) e 21 pt embaixo (barra de início), escala 3.
        // iPad Pro 11": 20 pt embaixo, escala 2. iPhone SE: sem recortes.
        static readonly Tela[] TelasToque =
        {
            new Tela { nome = "iphone15pro_2556x1179", w = 2556, h = 1179, seg = new Rect(177, 63, 2556 - 354, 1179 - 63) },
            new Tela { nome = "iphoneSE_1334x750", w = 1334, h = 750 },
            new Tela { nome = "ipad11_2388x1668", w = 2388, h = 1668, seg = new Rect(0, 40, 2388, 1668 - 40) },
        };
        static readonly string[] Estados = { "hud", "pausa", "graficos", "mapa", "garagem" };

        static int ultimoQuadro = -1, espera, falhas, passo = -1;
        static readonly List<(Action acao, int quadros)> fila = new List<(Action, int)>();
        static readonly StringBuilder rel = new StringBuilder();
        static Camera cam, camUi; static RenderTexture rt, rtUi; static Hud hud; static string pasta;
        const int CamadaUi = 5;

        static KxFotoHud()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = true;
            Plataforma.TesteToque = SessionState.GetBool(ChaveToque, false);
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            var args = Environment.GetCommandLineArgs();
            string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            bool toque = Arg("-kxToque") == "1";
            SessionState.SetBool(ChaveToque, toque);
            SessionState.SetString(ChaveTag, Arg("-kxTag") ?? (toque ? "toque" : "pc"));
            KxGame.ModoCidade = true;
            Plataforma.TesteToque = toque;
            KxFotoCicloPrefs.Guardar(ArqPrefs);
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static void Call(string metodo, params object[] a)
        {
            var m = typeof(Hud).GetMethods(B).FirstOrDefault(x => x.Name == metodo && x.GetParameters().Length == a.Length);
            if (m == null) throw new MissingMethodException("Hud." + metodo);
            m.Invoke(hud, a);
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                var jogo = KxGame.Instance;
                if (jogo == null || jogo.LocalMoto == null || !KxMapas.Pronto) return;
                if (passo < 0)
                {
                    if (++espera < 90) return;   // HUD montado e minimapa/velocímetro estáveis
                    hud = UnityEngine.Object.FindAnyObjectByType<Hud>();
                    cam = Camera.main;
                    pasta = Path.Combine("Logs/Visual/hud", SessionState.GetString(ChaveTag, "hud"));
                    Directory.CreateDirectory(pasta);
                    foreach (var f in Directory.GetFiles(pasta, "*.png")) File.Delete(f);
                    rel.AppendLine($"[{SessionState.GetString(ChaveTag, "")}] {DateTime.Now:yyyy-MM-dd HH:mm} toque={Plataforma.Toque}");
                    // a interface vai para uma câmera só dela, sem pós-processamento (como no jogo, em que ela fica por cima de tudo)
                    camUi = new GameObject("KxFotoHud_CameraUI").AddComponent<Camera>();
                    camUi.clearFlags = CameraClearFlags.SolidColor; camUi.cullingMask = 1 << CamadaUi; camUi.allowHDR = false; camUi.allowMSAA = false;
                    camUi.nearClipPlane = .1f; camUi.farClipPlane = 10f; camUi.transform.position = new Vector3(0, -5000, 0);
                    var dados = camUi.GetUniversalAdditionalCameraData(); dados.renderPostProcessing = false; dados.renderShadows = false; dados.antialiasing = AntialiasingMode.None;
                    cam.cullingMask &= ~(1 << CamadaUi);
                    foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                        if (c.renderMode != RenderMode.WorldSpace && c.isRootCanvas)
                        {
                            c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camUi; c.planeDistance = 1f;
                            foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CamadaUi;
                        }
                    Montar(Plataforma.Toque ? TelasToque : TelasPc);
                    passo = 0; espera = 0; return;
                }
                if (passo >= fila.Count) { Finalizar(); return; }
                if (espera == 0) fila[passo].acao();
                if (++espera > fila[passo].quadros) { passo++; espera = 0; }
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); falhas++; Finalizar(); }
        }

        static void Montar(Tela[] telas)
        {
            var garagem = Locais.Todos.FirstOrDefault(l => l.tipo == Locais.Tipo.Garagem);
            foreach (var t in telas)
            {
                var tela = t;
                fila.Add((() => Formato(tela), 6));
                fila.Add((() => Conferir(tela), 0));
                foreach (var e in Estados)
                {
                    string estado = e;
                    if (estado == "garagem" && garagem == null) continue;
                    fila.Add((() => Abrir(estado, garagem), 20));   // o HUD some com um esmaecer rápido
                    fila.Add((() => Foto($"{tela.nome}_{estado}", tela.w, tela.h), 0));
                    fila.Add((() => Fechar(estado), 2));
                }
            }
        }

        static void Formato(Tela t)
        {
            if (rt != null) { cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (rtUi != null) { camUi.targetTexture = null; rtUi.Release(); UnityEngine.Object.DestroyImmediate(rtUi); }
            rt = new RenderTexture(t.w, t.h, 24); rt.Create();
            rtUi = new RenderTexture(t.w, t.h, 24, RenderTextureFormat.ARGB32); rtUi.Create();
            cam.targetTexture = rt; cam.aspect = (float)t.w / t.h;
            camUi.targetTexture = rtUi; camUi.aspect = cam.aspect;
            Hud.TesteTela = new Vector2Int(t.w, t.h);
            Hud.TesteAreaSegura = t.seg.width > 0 ? t.seg : new Rect(0, 0, t.w, t.h);
            Canvas.ForceUpdateCanvases();
            typeof(Hud).GetField("pauseFitFor", B)?.SetValue(hud, new Vector2(-1f, -1f));
            Call("UpdateHudSafeArea", true);
        }

        static void Abrir(string estado, Locais.Local garagem)
        {
            Canvas.ForceUpdateCanvases();
            Call("UpdateHudSafeArea", true);
            switch (estado)
            {
                case "pausa": Call("TogglePause"); break;
                case "graficos": Call("TogglePause"); Call("OpenGraphics"); break;
                case "creditos": Call("TogglePause"); Call("OpenCreditos"); break;
                case "mapa": Call("OpenBigMap"); break;
                case "garagem": Call("OpenLocalPanel", garagem); break;
            }
        }

        static void Fechar(string estado)
        {
            switch (estado)
            {
                case "pausa": case "graficos": case "creditos": Call("TogglePause"); break;
                case "mapa": Call("CloseBigMap"); break;
                case "garagem": Call("CloseLocalPanel"); break;
            }
        }

        static void Foto(string nome, int w, int h)
        {
            Canvas.ForceUpdateCanvases();
            var cena = Ler(cam, rt, w, h);
            // interface sobre preto e sobre branco: a diferença dá a transparência de cada pixel (1 - a = branco - preto)
            camUi.backgroundColor = new Color(0, 0, 0, 0); var preto = Ler(camUi, rtUi, w, h);
            camUi.backgroundColor = Color.white; var branco = Ler(camUi, rtUi, w, h);
            var px = new Color32[cena.Length];
            for (int i = 0; i < px.Length; i++)
            {
                Color32 k = preto[i], b = branco[i], c = cena[i];
                px[i] = new Color32(Mix(k.r, b.r, c.r), Mix(k.g, b.g, c.g), Mix(k.b, b.b, c.b), 255);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(Path.Combine(pasta, nome + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        // a interface mistura em espaço linear (como no jogo): converte, mistura e volta para sRGB
        static float[] lin;
        static byte Mix(byte k, byte b, byte c)
        {
            if (lin == null) { lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = Mathf.GammaToLinearSpace(i / 255f); }
            return (byte)Mathf.Clamp(Mathf.LinearToGammaSpace(lin[k] + (lin[b] - lin[k]) * lin[c]) * 255f, 0f, 255f);
        }

        static Color32[] Ler(Camera c, RenderTexture alvo, int w, int h)
        {
            RenderPipeline.SubmitRenderRequest(c, new UniversalRenderPipeline.SingleCameraRequest { destination = alvo });
            var prev = RenderTexture.active; RenderTexture.active = alvo;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            var px = tex.GetPixels32(); UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        /// <summary>Elementos do HUD (filhos diretos de KxHUD) fora da área segura ou sobrepostos, em pixels da tela.</summary>
        static void Conferir(Tela t)
        {
            var raiz = hud.transform.Find("KxHUD_AreaSegura/KxHUD") as RectTransform;
            if (raiz == null) { rel.AppendLine($"{t.nome}: KxHUD não encontrado"); falhas++; return; }
            var seg = t.seg.width > 0 ? t.seg : new Rect(0, 0, t.w, t.h);
            var itens = new List<(string nome, Rect r)>();
            var cantos = new Vector3[4];
            foreach (RectTransform f in raiz)
            {
                if (!f.gameObject.activeInHierarchy) continue;
                if (f.GetComponentsInChildren<Graphic>(false).All(g => !g.enabled || g.color.a < .02f)) continue;
                f.GetWorldCorners(cantos);
                Vector2 a = RectTransformUtility.WorldToScreenPoint(camUi, cantos[0]), b = RectTransformUtility.WorldToScreenPoint(camUi, cantos[2]);
                var r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                if (r.width < 2 || r.height < 2) continue;
                itens.Add((f.name, r));
            }
            int fora = 0, sobre = 0;
            var sb = new StringBuilder();
            foreach (var i in itens)
            {
                var r = i.r;
                if (r.xMin < seg.xMin - 1 || r.yMin < seg.yMin - 1 || r.xMax > seg.xMax + 1 || r.yMax > seg.yMax + 1)
                { fora++; sb.AppendLine($"   FORA da área segura: {i.nome} {Fmt(r)}"); }
            }
            for (int x = 0; x < itens.Count; x++)
                for (int y = x + 1; y < itens.Count; y++)
                {
                    var a = itens[x].r; var b = itens[y].r;
                    float ix = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), iy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (ix <= 2 || iy <= 2) continue;
                    float frac = ix * iy / Mathf.Min(a.width * a.height, b.width * b.height);
                    if (frac < .08f) continue;
                    sobre++; sb.AppendLine($"   sobrepõe {frac:P0}: {itens[x].nome} {Fmt(a)} × {itens[y].nome} {Fmt(b)}");
                }
            rel.AppendLine($"{t.nome}: {itens.Count} elementos, {fora} fora da área segura, {sobre} sobreposições (área segura {Fmt(seg)})");
            rel.Append(sb);
            var lista = new StringBuilder();
            foreach (var i in itens.OrderBy(i => -i.r.yMax)) lista.AppendLine($"{i.nome};{Fmt(i.r)}");
            File.WriteAllText(Path.Combine(pasta, t.nome + "_elementos.txt"), lista.ToString());
        }

        static string Fmt(Rect r) => $"[{r.xMin:0},{r.yMin:0}–{r.xMax:0},{r.yMax:0}]";

        static void Finalizar()
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            Hud.TesteTela = default;
            try { if (cam != null) cam.targetTexture = null; if (camUi != null) camUi.targetTexture = null; } catch { }
            rel.Insert(0, (falhas == 0 ? "CONCLUÍDO" : $"FALHOU ({falhas})") + "\n");
            Directory.CreateDirectory(pasta ?? "Logs/Visual/hud");
            File.WriteAllText(Path.Combine(pasta ?? "Logs/Visual/hud", "relatorio.txt"), rel.ToString());
            Debug.Log("[KxFotoHud]\n" + rel);
            SessionState.SetInt(ChaveFim, falhas == 0 ? 0 : 1);
            EditorApplication.playModeStateChanged += AoMudarPlay;
            EditorApplication.ExitPlaymode();
        }
        static void AoMudarPlay(PlayModeStateChange e) { if (e == PlayModeStateChange.EnteredEditMode) Encerrar(); }
        static void Encerrar()
        {
            int codigo = SessionState.GetInt(ChaveFim, -1); if (codigo < 0) return;
            SessionState.EraseInt(ChaveFim);
            EditorApplication.playModeStateChanged -= AoMudarPlay;
            Plataforma.TesteToque = null;
            KxFotoCicloPrefs.Devolver(ArqPrefs);
            EditorApplication.Exit(codigo);
        }
    }
}
