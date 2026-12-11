using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Bancada dos escapamentos (só editor, cópia de QA em batchmode): fotos de cada escapamento, sequência de chama quadro a
    /// quadro, metal em várias temperaturas e testes automáticos de física, emissores e custo. Saída: Logs/Escape/teste.
    /// Uso: -executeMethod KxMotos.KxTesteEscape.Batch -kxModo pecas|chama|calor|fisica [-kxMotos 0,5] [-kxEscapes id,id]
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteEscape
    {
        const string Chave = "kx_teste_escape", Fim = "kx_teste_escape_fim";
        const int W = 560, H = 420; static int ultimo = -1, falhas; static string saida; static Camera cam; static RenderTexture rt; static Light luz;
        static readonly System.Text.StringBuilder rel = new System.Text.StringBuilder(); static readonly Stack<IEnumerator> pilha = new Stack<IEnumerator>(); static readonly List<Color32[]> quadros = new List<Color32[]>();

        static KxTesteEscape()
        {
            if (SessionState.GetInt(Fim, -1) >= 0) { EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetInt(Fim, 0)); return; }
            if (SessionState.GetBool(Chave, false)) { KxGame.ModoCidade = true; EditorApplication.update -= Passo; EditorApplication.update += Passo; }
        }
        static string Arg(string n, string p = null) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : p; }
        static int[] Motos => (Arg("-kxMotos") ?? "0,3,4,5,6,7,8").Split(',').Select(int.Parse).ToArray();
        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Só em cópia de QA, batchmode.");
            if (!PlayerSettings.productName.EndsWith("-QA")) throw new InvalidOperationException("Preferências não isoladas.");
            KxGame.ModoCidade = true; PlayerPrefs.DeleteAll(); PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.SetInt("kx_moto", Motos[0]); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true); EditorApplication.update -= Passo; EditorApplication.update += Passo; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
        }
        static void Passo()
        {
            if (!Application.isPlaying || Time.frameCount == ultimo) return; ultimo = Time.frameCount;
            try
            {
                if (pilha.Count == 0) { var g = KxGame.Instance; if (g == null || g.LocalMoto == null || !KxMapas.Pronto) return; Preparar(); pilha.Push(Roteiro()); }
                var it = pilha.Peek(); if (it.MoveNext()) { if (it.Current is IEnumerator n) pilha.Push(n); } else { pilha.Pop(); if (pilha.Count == 0) Acabar(falhas > 0 ? 2 : 0); }
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO " + e); Acabar(1); }
        }
        static void Preparar()
        {
            saida = Path.GetFullPath("Logs/Escape/teste"); Directory.CreateDirectory(saida); Gfx.ApplyPreset(3); EscapeQualidade.Nivel = int.Parse(Arg("-kxNivel", "3")); Time.captureDeltaTime = 1f / 60f;
            cam = Camera.main; var ch = cam.GetComponent<ChaseCamera>(); if (ch != null) ch.enabled = false; rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR); cam.targetTexture = rt; cam.nearClipPlane = .02f; KxCicloDia.HoraFixa = float.Parse(Arg("-kxHora", "14"), System.Globalization.CultureInfo.InvariantCulture);
            luz = new GameObject("luz da bancada").AddComponent<Light>(); luz.type = LightType.Point; luz.range = 9f; luz.intensity = 0f;
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception || t == LogType.Error) { falhas++; if (falhas < 12) rel.AppendLine("LOG " + m); } };
        }
        static IEnumerator Espera(int n) { for (int i = 0; i < n; i++) yield return null; }
        static void Ver(MotoController m, Vector3 olho, Vector3 alvo, float f) { var o = m.leanPivot.TransformPoint(olho); var a = m.leanPivot.TransformPoint(alvo); cam.transform.SetPositionAndRotation(o, Quaternion.LookRotation(a - o, Vector3.up)); cam.fieldOfView = f; luz.transform.position = o + Vector3.up * .5f; }
        static void Pegar()
        {
            var ldr = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(rt, ldr); RenderTexture.active = ldr; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(ldr); quadros.Add(t.GetPixels32()); Object.DestroyImmediate(t);
        }
        static void Folha(string nome, int col)
        {
            if (quadros.Count == 0) return; int lin = (quadros.Count + col - 1) / col; var t = new Texture2D(W * col, H * lin, TextureFormat.RGB24, false); for (int i = 0; i < quadros.Count; i++) t.SetPixels32(i % col * W, (lin - 1 - i / col) * H, W, H, quadros[i]); File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), t.EncodeToJPG(90)); Object.DestroyImmediate(t); quadros.Clear();
        }
        static IEnumerator Trocar(int k)
        {
            var g = KxGame.Instance; if (KxGame.MotoAtual != k) { g.TrocarMoto(k); for (int i = 0; i < 1500 && (KxGame.MotoAtual != k || g.TrocandoMoto); i++) yield return null; } yield return Espera(40);
            var m = g.LocalMoto; if (m.GetComponent<MotoMontagem>().Tipo != k) { falhas++; rel.AppendLine("FALHA não trocou para " + k); }
            m.input.enabled = false; m.GetComponent<Rigidbody>().isKinematic = true; if (Rider.Instance != null) foreach (var r in Rider.Instance.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }
        static List<MotoMontagem.Variante> Escapes(MotoController m) { var s = m.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape); var f = Arg("-kxEscapes"); return s.variantes.Where(v => f == null || f.Split(',').Contains(v.id)).ToList(); }
        static IEnumerator Montar(MotoController m, string id) { var mo = m.GetComponent<MotoMontagem>(); var s = mo.Encontrar(MotoSlot.Escape); if (s.exibida != id) mo.Instalar(s, id); yield return Espera(12); }

        static IEnumerator Roteiro()
        {
            yield return Espera(60); string modo = Arg("-kxModo", "pecas");
            if (modo == "sala") { yield return Sala(); yield break; }
            foreach (int k in Motos)
            {
                yield return Trocar(k); var m = KxGame.Instance.LocalMoto;
                if (modo == "pecas") yield return Pecas(m, k); else if (modo == "chama") yield return Chama(m, k); else if (modo == "calor") yield return Calor(m, k); else if (modo == "fisica") yield return Fisica(m, k); else if (modo == "oficina") yield return Oficina(m, k); else if (modo == "vistas") yield return Vistas(m, k); else if (modo == "rodar") yield return Rodar(m, k);
            }
        }
        static Vector3 Boca(MotoController m, int i, out Vector3 d) { m.exhaust.Pose(i, out var p, out var q); d = m.leanPivot.InverseTransformDirection(q * Vector3.forward); return m.leanPivot.InverseTransformPoint(p); }

        static IEnumerator Pecas(MotoController m, int k)
        {
            luz.intensity = 3f;
            foreach (var v in Escapes(m))
            {
                yield return Montar(m, v.id); if (v.id == "nenhuma" && m.exhaust.Bocas.Count == 0) continue; var b = Boca(m, 0, out var d); float l = Mathf.Sign(b.x + .001f); var sis = m.GetComponent<EscapeSistema>();
                rel.AppendLine($"moto {k} {v.id}: {m.exhaust.Bocas.Count} boca(s) {string.Join(" ", Enumerable.Range(0, m.exhaust.Bocas.Count).Select(i => Boca(m, i, out _).ToString("F3") + " r" + m.exhaust.Bocas[i].raio.ToString("F3")))} metal {sis.MetaisDesenhados} som {m.engineAudio.PerfilEscape}");
                foreach (var (o, a, f) in new[] { (new Vector3(2.1f * l, .95f, -1.5f), new Vector3(0, .5f, -.15f), 38f), (new Vector3(1.5f * l, .35f, .35f), new Vector3(0, .38f, .05f), 46f), (b + d * .42f + new Vector3(.16f * l, .10f, 0), b, 34f), (b + d * .15f + new Vector3(.012f * l, .010f, 0), b, 48f) }) { Ver(m, o, a, f); yield return Espera(3); Pegar(); }
            }
            Folha("pecas_" + k, 4); luz.intensity = 0f;
        }
        static EventoEscape Ev(float e, int sem, float riq = .7f) => new EventoEscape { energia = e, tipo = TipoEstouro.EstouroForte, pulsos = 1, riqueza = riq, chama = Mathf.Clamp01((e - .25f) * 1.3f), duracao = .06f + .10f * e, semente = (ushort)sem };

        /// <summary>Fotos livres: -kxVistas "olho x,y,z,alvo x,y,z,abertura;..." no espaço do LeanPivot, uma linha por escapamento.</summary>
        static IEnumerator Vistas(MotoController m, int k)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture; luz.intensity = float.Parse(Arg("-kxLuz", "3"), inv); Priv(m, "engineOn", true); int col = 1;
            foreach (var v in Escapes(m)) { yield return Montar(m, v.id); var l = Arg("-kxVistas").Split(';'); col = l.Length; foreach (var q in l) { var n = q.Split(',').Select(x => float.Parse(x, inv)).ToArray(); Ver(m, new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]), n[6]); float es = n.Length > 7 ? n[7] : 0f; for (int i = 0; i < (es != 0f ? 40 : 4); i++) { Priv(m, "steer", es); Comando(m, "Steer", es); yield return null; } Pegar(); } }
            Folha("vistas_" + k + Arg("-kxNome", ""), Mathf.Min(col, 4)); luz.intensity = 0f;
        }
        static IEnumerator Chama(MotoController m, int k)
        {
            foreach (var v in Escapes(m))
            {
                yield return Montar(m, v.id); var b = Boca(m, 0, out var d); float l = Mathf.Sign(b.x + .001f); var sis = m.GetComponent<EscapeSistema>(); var cores = Arg("-kxCores");
                Ver(m, b + d * .35f + new Vector3(1.0f * l, .18f, -.15f), b + d * .16f, 42f);
                if (cores == null) { foreach (float e in new[] { 1f, .5f }) { m.exhaust.Disparar(Ev(e, 1234 + k * 31), -1, true); for (int i = 0; i < 8; i++) { yield return null; Pegar(); } yield return Espera(30); } }
                else for (int c = 0; c < EfeitoEscape.Cores.Length; c++) { var fx = sis.Efeito; fx.colorida = c > 0; if (c > 0) { fx.corA = EfeitoEscape.Cores[c].a; fx.corB = EfeitoEscape.Cores[c].b; } sis.DefinirEfeito(fx, false); m.exhaust.Disparar(Ev(1f, 1234), -1, true); yield return Espera(4); Pegar(); yield return Espera(30); }
                Folha("chama_" + k + "_" + v.id + (cores != null ? "_cores" : ""), 4);
            }
        }
        static IEnumerator Calor(MotoController m, int k)
        {
            luz.intensity = KxCicloDia.HoraFixa > 18.5f ? .25f : 2f; var sis = m.GetComponent<EscapeSistema>();
            foreach (var v in Escapes(m))
            {
                yield return Montar(m, v.id); var b = Boca(m, 0, out _); float l = Mathf.Sign(b.x + .001f);
                foreach (float pico in new[] { 90f, 480f, 580f, 660f, 760f, 880f })
                {
                    float[] f = { .95f, .92f, .80f, .70f, .97f, .62f, .55f, .34f, .40f, .42f, .25f }; Ver(m, new Vector3(1.25f * l, .34f, .62f), new Vector3(0, .36f, .12f), 46f);
                    for (int i = 0; i < 4; i++) { for (int j = 0; j < f.Length; j++) sis.Termica.T[j] = Mathf.Lerp(25f, pico, f[j]); yield return null; } Pegar();
                }
                Folha("calor_" + k + "_" + v.id, 3);
            }
        }
        // ------------------------------------------------------------------ oficina: a aba de verdade, numa oficina do mapa
        static Camera camUi; static RenderTexture rtUi; const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        static void Ui(Hud h, string met, params object[] a) => typeof(Hud).GetMethods(BF).First(x => x.Name == met && x.GetParameters().Length == a.Length).Invoke(h, a);
        static FieldInfoK Campo(string n) => new FieldInfoK(typeof(Hud).GetField(n, BF)); struct FieldInfoK { readonly System.Reflection.FieldInfo f; public FieldInfoK(System.Reflection.FieldInfo x) { f = x; } public void Por(Hud h, object v) => f.SetValue(h, v); public object De(Hud h) => f.GetValue(h); }
        static void FotoUi(string nome)
        {
            RenderTexture.active = rtUi; var t = new Texture2D(rtUi.width, rtUi.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rtUi.width, rtUi.height), 0, 0); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), t.EncodeToJPG(90)); Object.DestroyImmediate(t);
        }
        static IEnumerator Oficina(MotoController m, int k)
        {
            var h = Object.FindAnyObjectByType<Hud>(); if (camUi == null)
            {
                rtUi = new RenderTexture(1920, 1080, 24); camUi = new GameObject("câmera da interface").AddComponent<Camera>(); camUi.clearFlags = CameraClearFlags.SolidColor; camUi.cullingMask = 1 << 5; camUi.nearClipPlane = .1f; camUi.farClipPlane = 10f; camUi.transform.position = new Vector3(0, -5000, 0); camUi.targetTexture = rtUi; cam.cullingMask &= ~(1 << 5);
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.renderMode != RenderMode.WorldSpace && c.isRootCanvas) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camUi; c.planeDistance = 1f; }
            }
            var of = Locais.Todos.First(l => l.tipo == Locais.Tipo.Oficina && !l.EmBreve); var rb = m.GetComponent<Rigidbody>(); rb.position = m.transform.position = of.porta + Vector3.up * .05f; yield return Espera(20);
            Debug.Log("oficina: " + (KxGame.Instance.PodeMexer(of) ?? "liberada")); if (Arg("-kxEscapes") != null) yield return Montar(m, Escapes(m)[0].id); Campo("oficinaAba").Por(h, 3); Ui(h, "OpenLocalPanel", of); yield return Espera(5); void Camada() { foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (c.worldCamera == camUi) foreach (var t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5; Canvas.ForceUpdateCanvases(); }
            Camada(); yield return Espera(3); Ui(h, "FxTestar", -1); yield return Espera(3); FotoUi("oficina_" + k + "_natural"); var sis = m.GetComponent<EscapeSistema>(); var antes = sis.EfeitoSalvo;
            var e = EfeitoEscape.Padrao; e.perfil = 3; e.colorida = true; e.corA = new Color32(60, 220, 190, 255); e.corB = new Color32(170, 30, 200, 255); Campo("fxEdicao").Por(h, e); Campo("fxCorLivre").Por(h, true); Ui(h, "FxMudar", true, false); yield return Espera(3); Camada(); yield return Espera(2); Ui(h, "FxTestar", -1); yield return Espera(3); FotoUi("oficina_" + k + "_personal");
            Conferir("prévia não grava", sis.EfeitoSalvo.Equals(antes) && !sis.Efeito.Equals(antes)); Ui(h, "FxSequencia"); int som = m.exhaust.SonsTocados; yield return Espera(150); Conferir("sequência toca com o motor desligado", m.exhaust.SonsTocados > som + 2); Conferir("prévia não esquenta", sis.Termica[RegiaoEscape.CurvaInicial] < 60f || m.EngineOn);
            Ui(h, "FxFechar"); Conferir("sair sem salvar devolve", sis.Efeito.Equals(antes)); Ui(h, "FxAbrir"); Campo("fxEdicao").Por(h, e); Ui(h, "FxSalvar"); Conferir("salvar grava", EfeitoEscape.Carregar(k).Equals(e.Limitado()) && sis.EfeitoSalvo.Equals(e.Limitado())); Conferir("mapa de pops acompanha", m.mods.propsBangs);
            e = EfeitoEscape.Padrao; Campo("fxEdicao").Por(h, e); Ui(h, "FxSalvar"); Conferir("original desliga o mapa", !m.mods.propsBangs && EfeitoEscape.Carregar(k).Equals(e)); Ui(h, "CloseLocalPanel"); yield return Espera(5);
            // "só o cano": nunca vazio, igual na prévia, na moto, no som e no que fica gravado; o "somente cano" antigo migra
            var mo = m.GetComponent<MotoMontagem>(); var sl = mo.Encontrar(MotoSlot.Escape); var va = sl.variantes.Find(x => x.id == "nenhuma"); Conferir(k + " opção se chama Só o cano", va != null && va.nome == "Só o cano" && va.descricao.Length > 10); Conferir(k + " sem opção repetida", sl.variantes.Select(x => x.id).Distinct().Count() == sl.variantes.Count && !sl.variantes.Exists(x => x.id == "br_cano") && !sl.variantes.Exists(x => x.nome.StartsWith("Sem "))); Conferir(k + " cano genérico migra", OficinaCatalogo.MigrarEscape("br_cano", k) == "nenhuma");
            mo.Prever(sl, "nenhuma"); yield return Espera(6); Conferir(k + " prévia mostra o cano e toca o cano", sl.objeto != null && sl.objeto.GetComponent<EscapePeca>().variante == "nenhuma" && sl.objeto.GetComponent<EscapePeca>().moto == k && m.engineAudio.PerfilEscape == "nenhuma" && sl.originais.All(r => r == null || !r.enabled)); mo.CancelarPrevia(); yield return Espera(4); Conferir(k + " cancelar volta peça e som", sl.exibida == sl.instalada && m.engineAudio.PerfilEscape == sl.instalada);
            mo.Prever(sl, "nenhuma"); Campo("oficinaAba").Por(h, 1); Campo("focoPeca").Por(h, true); Ui(h, "OpenLocalPanel", of); mo.Prever(sl, "nenhuma"); Ui(h, "RefreshLocalPanel"); yield return Espera(3); Camada(); yield return Espera(5); FotoUi("oficina_" + k + "_cano"); Ui(h, "CloseLocalPanel"); yield return Espera(3);
            mo.Instalar(sl, "nenhuma"); yield return Espera(30); mo.GravarAgora(); Conferir(k + " uma boca por saída", m.exhaust.Bocas.Count == sl.objeto.GetComponent<EscapePeca>().bocas.Length); int outra = k == 0 ? 3 : 0; yield return Trocar(outra); Conferir(k + " a outra moto não herda o cano", KxGame.Instance.LocalMoto.engineAudio.PerfilEscape == KxGame.Instance.LocalMoto.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape).instalada); yield return Trocar(k); var s2 = KxGame.Instance.LocalMoto.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape); Conferir(k + " gravado e reaplicado", s2.instalada == "nenhuma" && s2.exibida == "nenhuma" && s2.objeto != null && KxGame.Instance.LocalMoto.engineAudio.PerfilEscape == "nenhuma");
            KxGame.Instance.LocalMoto.GetComponent<MotoMontagem>().Instalar(s2, "original"); yield return Espera(5); Conferir(k + " original volta inteiro", s2.objeto == null && s2.originais.Any(r => r != null && r.enabled) && KxGame.Instance.LocalMoto.engineAudio.PerfilEscape == "original");
        }
        static void Conferir(string nome, bool ok) { rel.AppendLine((ok ? "ok    " : "FALHA ") + nome); if (!ok) falhas++; }
        static string Pa(float x) => x.ToString("F0").PadLeft(5);
        static IEnumerator Fisica(MotoController m, int k)
        {
            if (k == Motos[0]) rel.AppendLine("moto escape                 | curva °C: 1 s de corte frio, 25 s, 90 s (cat. / silenc. / ponta) | 200 km/h | 1 min e 5 min desligado || estouros (com chama) por ciclo: fabrica, esportivo, pops | frio");
            foreach (var v in Escapes(m))
            {
                yield return Montar(m, v.id); var sis = m.GetComponent<EscapeSistema>(); var f = sis.Ficha; string n = k + " " + v.id; if (f == null) { Conferir(n + " sem ficha", false); continue; }
                // ---------- calor, com a ficha desta moto e deste escape
                var t = new EscapeTermica(); t.Configurar(f.termico); t.Zerar(25f); float corte = m.RedlineRpm; EntradaTermica E(float rpm, float ac, float kmh, bool lig = true) => new EntradaTermica { ligado = lig, rpm = rpm, corte = corte, acelerador = ac, corteIgnicao = lig && rpm >= corte * .98f ? .03f : 0f, velocidade = kmh / 3.6f, vento = 1.5f, ambiente = 25f, motor = 90f };
                float Roda(float s, EntradaTermica e) { float ant = t[RegiaoEscape.CurvaInicial], salto = 0f; for (float x = 0; x < s; x += .1f) { t.Simular(.1f, e); salto = Mathf.Max(salto, Mathf.Abs(t[RegiaoEscape.CurvaInicial] - ant)); ant = t[RegiaoEscape.CurvaInicial]; } maiorSalto = Mathf.Max(maiorSalto, salto); return ant; }
                maiorSalto = 0f; float a1 = Roda(1f, E(corte, 1f, 0f)), a25 = Roda(24f, E(corte, 1f, 0f)), a90 = Roda(65f, E(corte, 1f, 0f)), cat = t[RegiaoEscape.Catalisador], cam1 = t[RegiaoEscape.Camara], pt = t[RegiaoEscape.Ponteira]; bool finito = true; for (int i = 0; i < EscapeTermica.N; i++) finito &= float.IsFinite(t.T[i]) && t.T[i] >= 24f && t.T[i] < 1150f;
                float d1 = Roda(60f, E(0f, 0f, 0f, false)), d5 = Roda(240f, E(0f, 0f, 0f, false)); t.Zerar(25f); float est = Roda(240f, E(corte * .88f, .95f, 200f));
                // ---------- estouros: 20 ciclos acelera 3 s, reduz, desacelera 2,5 s
                int[] ev = new int[3], ch = new int[3]; int frio = 0;
                for (int p = 0; p < 4; p++) { var c = new EscapeCombustao(); c.Semear((uint)(99 + k * 17 + p)); for (int ci = 0; ci < 20; ci++) for (float x = 0; x < 5.5f; x += .01f) { bool ac = x < 3f; float rpm = corte * (ac ? Mathf.Lerp(.45f, .97f, x / 3f) : Mathf.Lerp(.95f, .35f, (x - 3f) / 2.5f)), q = p == 3 ? 40f : 400f; var e = new EntradaCombustao { valido = true, rpm = rpm, corte = corte, acelerador = ac ? 1f : Mathf.Max(0f, 1f - (x - 3f) * 8f), carga = 1f, perfil = p == 3 ? 2 : p, pops = 1f, tColetor = q, tMiolo = q * .9f, tCatalisador = q, troca = Mathf.Abs(x - 3.6f) < .005f ? -1 : 0 }; if (c.Passo(.01f, e, f.combustao, out var z)) { if (p == 3) frio++; else { ev[p]++; if (z.chama > 0f) ch[p]++; } } } }
                rel.AppendLine($"{n.PadRight(22)} |{Pa(a1)}{Pa(a25)}{Pa(a90)} ({Pa(cat)}/{Pa(cam1)}/{Pa(pt)}) |{Pa(est)} |{Pa(d1)}{Pa(d5)} || {ev[0] / 20f:F1} ({ch[0] / 20f:F1})  {ev[1] / 20f:F1} ({ch[1] / 20f:F1})  {ev[2] / 20f:F1} ({ch[2] / 20f:F1}) | {frio}");
                Conferir2(n, "temperatura finita", finito); Conferir2(n, "1 s de corte frio não acende", a1 < 250f); Conferir2(n, "90 s de corte aquece de verdade", a90 > 480f && a90 < 950f); Conferir2(n, "sem salto de temperatura", maiorSalto < 12f); Conferir2(n, "esfria aos poucos", d1 > 60f && d1 < a90 && d5 < d1); Conferir2(n, "frio não estoura", frio == 0); Conferir2(n, "mais pops no mapa de pops", ev[2] > ev[1] && ev[1] >= ev[0]);
                // ---------- emissores: cada saída responde sozinha, na posição da malha, para fora
                int nb = m.exhaust.Bocas.Count; Conferir2(n, "tem saída", nb > 0 || v.id == "nenhuma");
                for (int i = 0; i < nb; i++)
                {
                    m.exhaust.Pose(i, out var pos, out var rot); var e = Ev(.9f, 300 + i * 7); m.exhaust.Disparar(e, i, true); yield return null; yield return null; Conferir2(n, "saída " + i + " acende sozinha", sis.Chamas.UltimaBoca == i && sis.Chamas.Ativas > 0); var lz = sis.Chamas.LuzAtual; Conferir2(n, "luz junto da saída " + i, lz != null && lz.enabled && Vector3.Distance(lz.transform.position, pos) < .15f); var d = m.leanPivot.InverseTransformDirection(rot * Vector3.forward); Conferir2(n, "saída " + i + " aponta para trás ou para fora", d.z < .2f); yield return Espera(16);
                }
                Conferir2(n, "chama acaba", sis.Chamas.Ativas == 0); int antes = m.exhaust.popCount; m.exhaust.Disparar(Ev(.8f, 5), -1, true); Conferir2(n, "prévia não conta para a rede", m.exhaust.popCount == antes); yield return Espera(14);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) foreach (var x in r.sharedMaterials) if (x == null || x.shader == null || x.shader.name.Contains("Error")) Conferir2(n, "material de " + r.name, false);
            }
            rel.AppendLine("custo da simulação: " + m.GetComponent<EscapeSistema>().CustoMs.ToString("F3") + " ms por passo");
        }
        // ------------------------------------------------------------------ sala cheia: 14 amigos desenhados pelo caminho da rede
        static float Mediana(List<float> l) { l.Sort(); return l.Count == 0 ? 0f : l[l.Count / 2]; }
        static IEnumerator Sala()
        {
            var eu = KxGame.Instance.LocalMoto; var am = new List<MotoController>(); int[] tipos = (Arg("-kxSala") ?? "0,3,4,5,6,7,8,9").Split(',').Select(int.Parse).ToArray(); var rg = new System.Random(5);
            for (int i = 0; i < 14; i++) { var m = KxGame.Instance.BuildRemoteBike(tipos[i % tipos.Length], out _, out _, out _); m.transform.position = eu.transform.position + new Vector3(i % 5 * 2.2f - 4.4f, 0f, 3f + i / 5 * 3.2f); am.Add(m); yield return null; }
            void Rede(int q, bool corte) { foreach (var m in am) m.ReadNet(new MotoNet { rot = Quaternion.identity, pos = m.transform.position, rpm = corte ? 9000f : 1500f, throttle = corte ? 1f : 0f, flags = (byte)(1 | 4 | (corte ? 128 : 0)) }); }
            Ver(eu, new Vector3(2.5f, 2.2f, -5.5f), new Vector3(0f, .4f, 5f), 60f); yield return Espera(60); var montagens = am.Select(m => { var s = m.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape); return s.variantes[Mathf.Min(s.variantes.Count - 1, 2 + rg.Next(Mathf.Max(1, s.variantes.Count - 2)))].id; }).ToArray();
            for (int i = 0; i < am.Count; i++) am[i].GetComponent<MotoMontagem>().Receber(new List<MotoMontagem.Montagem> { new MotoMontagem.Montagem { slot = 0, variante = montagens[i] } }); yield return Espera(30);
            Conferir("14 amigos com o escape escolhido", am.Select((m, i) => m.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape).exibida == montagens[i]).All(x => x)); Conferir("15 sistemas ativos", EscapeSistema.Todos.Count == 15);
            for (int niv = 0; niv <= 4; niv++)
            {
                EscapeQualidade.Nivel = niv; var tempos = new List<float>[2]; int draws = 0, luzes = 0, parts = 0; long gc = 0;
                for (int liga = 0; liga < 2; liga++)
                {
                    foreach (var s in am.Select(x => x.GetComponent<EscapeSistema>()).Append(eu.GetComponent<EscapeSistema>())) s.enabled = liga == 1; yield return Espera(20); tempos[liga] = new List<float>(); long g0 = GC.GetTotalMemory(false);
                    for (int q = 0; q < 180; q++)
                    {
                        Rede(q, q % 60 < 40); for (int i = 0; i < am.Count; i++) if ((q + i * 5) % 22 == 0) am[i].exhaust.Disparar(Ev(.3f + .7f * (float)rg.NextDouble(), q * 14 + i), -1, true); float t0 = Time.realtimeSinceStartup; yield return null; tempos[liga].Add((Time.realtimeSinceStartup - t0) * 1000f);
                        if (liga == 1) { draws = Mathf.Max(draws, EscapeSistema.Todos.Sum(x => x.MetaisDesenhados + (x.Chamas?.Ativas ?? 0))); luzes = Mathf.Max(luzes, EscapeSistema.Todos.Count(x => x.Chamas?.LuzAtual != null && x.Chamas.LuzAtual.enabled)); parts = Mathf.Max(parts, EscapeSistema.Todos.Sum(x => x.Particulas)); }
                        if (niv == 3 && liga == 1 && q == 46) Pegar();
                    }
                    gc = GC.GetTotalMemory(false) - g0;
                }
                float a = Mediana(tempos[0]), b = Mediana(tempos[1]); rel.AppendLine($"sala de 15, {EscapeQualidade.Nomes[niv]}: quadro {a:F2} ms sem, {b:F2} ms com (+{b - a:F2}); no pico {draws} desenhos, {luzes} luzes, {parts} partículas; memória {gc / 1024} kB em 180 quadros");
                Conferir("luzes dentro do teto em " + EscapeQualidade.Nomes[niv], luzes <= EscapeQualidade.Luzes);
            }
            var alvo = am[3].GetComponent<EscapeSistema>(); uint quente = eu.GetComponent<EscapeSistema>().EmpacotarCalor(); quente = 150u | 160u << 8 | 130u << 16 | 80u << 24; for (int i = 0; i < 30; i++) { alvo.ReceberCalor(quente); yield return Espera(6); } Conferir("calor do amigo acompanha a rede", Mathf.Abs(alvo.Termica[RegiaoEscape.CurvaInicial] - 675f) < 80f);
            int n0 = am[0].exhaust.popCount; for (int i = 0; i < 200; i++) am[0].exhaust.Disparar(Ev(1f, i)); Conferir("rajada de cliente modificado é contida", am[0].GetComponent<EscapeSistema>().Chamas.Ativas <= EscapeQualidade.ChamasPorMoto); Folha("sala", 1);
        }
        // ------------------------------------------------------------------ moto ligada de verdade, parada e em ponto morto, pelo MotoController
        static void Priv(MotoController m, string n, object v) => typeof(MotoController).GetField(n, BF).SetValue(m, v);
        static void Comando(MotoController m, string n, float v) => typeof(MotoInput).GetField("<" + n + ">k__BackingField", BF).SetValue(m.input, v);
        static IEnumerator Rodar(MotoController m, int k)
        {
            var sis = m.GetComponent<EscapeSistema>(); var lista = Escapes(m); yield return Montar(m, lista[lista.Count - 1].id); var fx = EfeitoEscape.Padrao; fx.perfil = EfeitoEscape.PopsBangs; sis.DefinirEfeito(fx, true); var md = m.mods; md.propsBangs = true; KxGame.Instance.InstalarMods(md); Conferir(k + " perfil e mapa juntos", sis.Efeito.perfil == EfeitoEscape.PopsBangs);
            m.GetComponent<Rigidbody>().isKinematic = false; Priv(m, "engineOn", true); Priv(m, "parked", false); Time.captureDeltaTime = .02f; yield return Espera(100); Conferir(k + " motor ligado", m.EngineOn); int p0 = m.exhaust.popCount; yield return Espera(200); Conferir(k + " lenta não estoura", m.exhaust.popCount == p0);
            var b = Boca(m, 0, out var d); float l = Mathf.Sign(b.x + .001f); int eventos = 0, chamas = 0; var linha = new System.Text.StringBuilder(); bool foto = false;
            for (int ciclo = 0; ciclo < 9; ciclo++)
            {
                int c0 = m.exhaust.popCount, f0 = sis.Chamas.Total; Comando(m, "Clutch", 1f); Comando(m, "Throttle", 1f); for (int i = 0; i < 250; i++) { Comando(m, "Clutch", 1f); Comando(m, "Throttle", 1f); yield return null; } float rp = m.Rpm;
                for (int i = 0; i < 110; i++) { Comando(m, "Clutch", 1f); Comando(m, "Throttle", 0f); if (!foto && ciclo > 4) Ver(m, b + d * .35f + new Vector3(1.0f * l, .18f, -.15f), b + d * .16f, 42f); yield return null; if (!foto && ciclo > 4 && sis.Chamas.Ativas > 0 && sis.Chamas.UltimoAlcance > .12f) { yield return null; yield return null; Pegar(); foto = true; } }
                eventos += m.exhaust.popCount - c0; chamas += sis.Chamas.Total - f0; linha.Append($" {rp:F0}rpm/{sis.Termica[RegiaoEscape.CurvaInicial]:F0}°C/{m.exhaust.popCount - c0}pops");
            }
            rel.AppendLine(k + " " + sis.Ficha.variante + ":" + linha); Conferir(k + " estoura depois de quente", eventos > 3); float quente = sis.Termica[RegiaoEscape.CurvaInicial]; Conferir(k + " curva aqueceu", quente > 250f); Priv(m, "engineOn", false); int p1 = m.exhaust.popCount; yield return Espera(400); Conferir(k + " desligada não estoura e esfria", m.exhaust.popCount == p1 && sis.Termica[RegiaoEscape.CurvaInicial] < quente); Folha("rodando_" + k, 1);
        }
        static float maiorSalto; static void Conferir2(string n, string q, bool ok) { if (ok) return; falhas++; rel.AppendLine("FALHA " + n + ": " + q); }

        static void Acabar(int c)
        {
            EditorApplication.update -= Passo; SessionState.EraseBool(Chave); rel.AppendLine("falhas " + falhas); File.WriteAllText(Path.Combine(saida, Arg("-kxModo", "pecas") + ".txt"), rel.ToString()); Debug.Log("RESULTADO teste de escape, código " + c + "\n" + rel);
            SessionState.SetInt(Fim, c); cam.targetTexture = null; Time.captureDeltaTime = 0f; EditorApplication.playModeStateChanged += x => { if (x == PlayModeStateChange.EnteredEditMode) EditorApplication.Exit(SessionState.GetInt(Fim, 0)); }; EditorApplication.ExitPlaymode();
        }
    }
}
