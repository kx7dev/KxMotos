using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Bancada funcional das luzes com o jogo rodando, moto por moto: prioridades (alerta, seta, freio, alto), sequência em
    /// várias taxas de quadros, estágios e histerese da luz de curva, animação de partida, todos os conjuntos da oficina (com
    /// foto), salvamento, pacote da sala, rede com atraso e perda, troca de moto com tudo aceso.
    /// Uso (cópia de QA): -executeMethod KxMotos.EditorTools.KxTesteLuzKits.Batch [-kxMotos 5,8] [-kxSemFotos]
    /// Saída: Logs/Visual/iluminacao/kits.
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteLuzKits
    {
        const string Chave = "kx.luzkits", ChaveFim = "kx.luzkits.fim";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static bool fotos = true; static int ultimo = -1, espera, falhas, ok; static string saida;
        static readonly StringBuilder rel = new StringBuilder(); static string prefixo = "";
        static readonly Stack<IEnumerator> pilha = new Stack<IEnumerator>(); static bool comecou;

        static KxTesteLuzKits()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = true; EditorApplication.update += Executar;
        }
        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_luzkits.txt");
        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            if (!PlayerSettings.productName.EndsWith("-QA")) throw new InvalidOperationException("Este teste grava escolhas da oficina: só em cópia com productName terminando em -QA.");
            KxGame.ModoCidade = true; Directory.CreateDirectory("Logs/Visual"); Args();
            KxFotoPrimeiraPessoa.GuardarPrefs(ArquivoPrefs());
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.SetInt("kx_moto", motos[0]);
            for (int k = 0; k < 12; k++) { PlayerPrefs.SetFloat("kx_rabeta_gasta_" + k, 0f); PlayerPrefs.DeleteKey("kx_montagem_" + k); PlayerPrefs.DeleteKey("kx_pg2_montagem_" + k); }
            PlayerPrefs.DeleteKey("kxTeclaAlerta"); PlayerPrefs.Save(); SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
        }
        static void Args()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-kxMotos"); if (i >= 0) motos = a[i + 1].Split(',').Select(int.Parse).ToArray();
            fotos = Array.IndexOf(a, "-kxSemFotos") < 0;
        }
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimo) return; ultimo = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto || ++espera < 90) return;
                if (!comecou) { comecou = true; Args(); saida = KxTesteIluminacao.IniciarExterno("Logs/Visual/iluminacao/kits"); pilha.Push(Tudo()); }
                while (pilha.Count > 0)
                {
                    var r = pilha.Peek();
                    if (!r.MoveNext()) { pilha.Pop(); continue; }
                    if (r.Current is IEnumerator f) { pilha.Push(f); continue; }
                    return;
                }
                Finalizar();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); falhas++; Finalizar(); }
        }

        // ------------------------------------------------------------------ ajudantes
        static void Conferir(string nome, bool certo, string detalhe = "")
        {
            if (certo) ok++; else falhas++;
            rel.AppendLine($"{(certo ? "ok    " : "FALHOU")} {prefixo}{nome}{(detalhe != "" ? " — " + detalhe : "")}");
        }
        static IEnumerator Quadros(int n) { for (int i = 0; i < n; i++) yield return null; }
        static IEnumerator Esperar(float s) { float t = Time.time + s; while (Time.time < t) yield return null; }
        static IEnumerator Comando(int c) { KxMotoEletronica.Pedir(c); yield return Quadros(2); }
        static MotoController M => KxGame.Instance.LocalMoto;
        static KxMotoEletronica E => M.GetComponent<KxMotoEletronica>();
        static KxIluminacaoMoto L => M.GetComponent<KxIluminacaoMoto>();
        static MotoMontagem Mont => M.GetComponent<MotoMontagem>();
        static Vector3 ponto, rumo;
        static void Parar() { foreach (var p in new[] { "Throttle", "Brake", "RearBrake", "Steer", "Clutch" }) KxTesteIluminacao.Entrada(M, p, 0f); }
        static IEnumerator Vestir(MotoSlot slot, string id) { var s = Mont.Encontrar(slot); if (s != null) Mont.Prever(s, id); yield return Esperar(.45f); }
        static bool DeSeta(KxIluminacaoMoto.Lampada l) => l.nome.StartsWith("seta") || l.nome.StartsWith("tras");

        static IEnumerator Tudo()
        {
            ponto = M.transform.position; rumo = M.transform.forward;
            rel.AppendLine($"Bancada funcional das luzes — {DateTime.Now:yyyy-MM-dd HH:mm}");
            var y = UnityEngine.InputSystem.Key.Y; var u = UnityEngine.InputSystem.Key.U;
            Conferir("tecla padrão do alerta livre", KxMotoEletronica.TeclaAlerta == y && KxMotoEletronica.TeclaLivre(y));
            KxMotoEletronica.TeclaAlerta = UnityEngine.InputSystem.Key.W; Conferir("tecla usada pelo jogo é recusada", KxMotoEletronica.TeclaAlerta == y);
            KxMotoEletronica.TeclaAlerta = u; Conferir("tecla livre é aceita e gravada", KxMotoEletronica.TeclaAlerta == u && PlayerPrefs.GetInt("kxTeclaAlerta") == (int)u); KxMotoEletronica.TeclaAlerta = y;
            foreach (int k in motos)
            {
                prefixo = k + " ";
                if (KxGame.MotoAtual != k)
                {
                    KxGame.Instance.TrocarMoto(k); float lim = Time.time + 25f;
                    while ((KxGame.Instance.TrocandoMoto || KxGame.MotoAtual != k) && Time.time < lim) yield return null;
                    if (KxGame.MotoAtual != k) { Conferir("troca de moto", false); continue; }
                }
                rel.AppendLine("=== " + k + " " + KxGame.MotoNomes[k]); M.input.enabled = false; Rider.Instance?.ForceRide();
                M.GetComponent<Rigidbody>().isKinematic = false; M.ResetTo(ponto + Vector3.up * .035f, Quaternion.LookRotation(rumo)); Parar();
                if (!M.EngineOn) M.LigarMotor(); if (!MotoVisual.HeadlightOn) MotoVisual.SetHeadlight(true);
                KxCicloDia.HoraFixa = 22.5f; RenderSettings.fog = false; yield return Esperar(1.2f);
                yield return Prioridades(); yield return Sequencial(k); yield return Curva(k); yield return Partida(k); yield return Kits(k); yield return Salvar(k);
                Application.targetFrameRate = 60;
            }
            prefixo = ""; yield return TrocaAcesa(); yield return Rede();
        }

        // ------------------------------------------------------------------ prioridades
        static IEnumerator Prioridades()
        {
            E.ApagarSetas(); yield return Quadros(2);
            yield return Comando(-1); Conferir("seta esquerda", E.Seta == -1 && E.SetaAtivaEsq && !E.SetaAtivaDir);
            yield return Comando(2); Conferir("alerta liga por cima da seta", E.Alerta && E.Seta == 2 && E.SetaAtivaEsq && E.SetaAtivaDir);
            yield return Comando(1); Conferir("seta não mexe no alerta", E.Alerta && E.Seta == 2); yield return Esperar(.4f);
            float maxDif = 0f, maxE = 0f, minE = 1f, t = Time.time + 1.5f;
            while (Time.time < t) { var c = L.CanaisSeta; maxDif = Mathf.Max(maxDif, Mathf.Abs(c.x - c.y)); maxE = Mathf.Max(maxE, c.x); minE = Mathf.Min(minE, c.x); yield return null; }
            Conferir("alerta pisca os dois lados juntos", maxDif < .001f && maxE > .85f && minE < .15f, $"diferença {maxDif:0.000}, {minE:0.00} a {maxE:0.00}");
            Conferir("há seta nos quatro cantos", Cantos() == 4, Cantos() + " cantos");
            yield return Comando(3); yield return Esperar(.3f); Conferir("alto com alerta", L.CanaisFarol.y > .9f && L.CanaisFarol.x > .9f && E.Alerta); yield return Comando(3);
            yield return Comando(2); Conferir("ao desligar o alerta volta a seta", !E.Alerta && E.Seta == -1);
            foreach (int lado in new[] { -1, 1, 2 })
            {
                E.ApagarSetas(); yield return Comando(lado); KxTesteIluminacao.Entrada(M, "Brake", .6f); yield return Esperar(.3f);
                float mx = 0f; bool firme = true; t = Time.time + .8f; while (Time.time < t) { mx = Mathf.Max(mx, Mathf.Max(L.CanaisSeta.x, L.CanaisSeta.y)); firme &= L.CanaisTras.y > .9f; yield return null; }
                Conferir($"freio + {(lado == 2 ? "alerta" : lado < 0 ? "esquerda" : "direita")}", mx > .85f && firme);
                Parar(); yield return Esperar(.4f); Conferir("freio apaga ao soltar", L.CanaisTras.y < .05f);
            }
            KxTesteIluminacao.Entrada(M, "RearBrake", .5f); yield return Esperar(.3f); Conferir("freio traseiro acende", L.CanaisTras.y > .9f); Parar();
            E.ApagarSetas(); M.DesligarMotor(); yield return Esperar(.5f);
            yield return Comando(-1); Conferir("sem ignição não há seta", E.Seta == 0);
            yield return Comando(2); float m2 = 0f; t = Time.time + 1f; while (Time.time < t) { m2 = Mathf.Max(m2, L.CanaisSeta.x); yield return null; }
            Conferir("alerta com a moto desligada", m2 > .85f && L.CanaisFarol.magnitude < .02f); yield return Comando(2); Conferir("alerta desligado apaga", E.Seta == 0);
            M.LigarMotor(); yield return Esperar(1.5f);
            yield return Comando(2); yield return Comando(1); yield return Comando(3); yield return Comando(2); yield return Comando(3); Conferir("ordem dos comandos não deixa resto", E.Seta == 0 && !E.FarolAlto);
        }
        static int Cantos()
        {
            var c = new HashSet<int>();
            foreach (var (l, layout, m) in L.Opticas())
            {
                if (!DeSeta(l)) continue;
                if (l.lado == 0) { c.Add(l.sentido * 10 + 1); c.Add(l.sentido * 10 - 1); } else c.Add(l.sentido * 10 + l.lado);
            }
            return c.Count;
        }

        // ------------------------------------------------------------------ sequência
        static IEnumerator Sequencial(int k)
        {
            if (Mont.Encontrar(MotoSlot.LuzSetas) == null) { Conferir("setas na oficina", false); yield break; }
            E.ApagarSetas(); yield return Vestir(MotoSlot.LuzSetas, "original"); yield return Comando(2); yield return Esperar(.3f);
            Conferir("de fábrica não é sequencial", L.Opticas().Where(o => DeSeta(o.l)).All(o => o.m.GetVector("_KxC").w > .999f));
            yield return Vestir(MotoSlot.LuzSetas, "seq"); var p = KxPerfilLuz.Para(k);
            foreach (int fps in new[] { 25, 60, 120 })
            {
                Application.targetFrameRate = fps; yield return Quadros(6);
                float ant = 0f, cicloAnt = 1f, erro = 0f, t = Time.time + 2.2f; int ciclos = 0, voltou = 0, n = 0; bool cheia = true;
                while (Time.time < t)
                {
                    float c = E.CicloSeta, q = E.SequenciaSeta, seg = c / p.FrequenciaSeta;
                    if (c < cicloAnt) { ciclos++; ant = 0f; }
                    if (E.PiscaEsq) { if (q < ant - 1e-4f) voltou++; ant = q; erro = Mathf.Max(erro, Mathf.Abs(q - Mathf.Clamp01(seg / p.DuracaoSequencia))); if (seg > p.DuracaoSequencia + .01f && q < .999f) cheia = false; n++; }
                    cicloAnt = c; yield return null;
                }
                Conferir($"sequência a {fps} quadros/s", voltou == 0 && cheia && ciclos >= 3 && erro < .002f, $"{ciclos} ciclos, {n} amostras, erro {erro:0.0000}");
            }
            Application.targetFrameRate = 60; E.ApagarSetas(); yield return Vestir(MotoSlot.LuzSetas, "original");
        }

        // ------------------------------------------------------------------ luz de curva
        static float empinada;
        static int EstagioD() => (int)typeof(KxIluminacaoMoto).GetField("estagioD", Privado).GetValue(L);
        static IEnumerator Curva(int k)
        {
            var p = KxPerfilLuz.Para(k); bool kit = p.KitsFarol.Contains("curva");
            if (!p.CurvaDeFabrica)
            {
                yield return Inclinar(35f, 45f, .6f); Conferir("sem luz de curva de fábrica", L.CanaisCurva == Vector2.zero && !L.LuzDeCurvaAcesa);
                if (!kit) { yield return Soltar(); yield break; }
                yield return Inclinar(0f, 45f, .1f); yield return Vestir(MotoSlot.LuzFarol, "curva"); Conferir("módulos montados", L.Opticas().Count(o => o.layout == "CURVA") == 2);
            }
            yield return Inclinar(0f, 45f, .5f);
            int n = p.CurvaLiga.Length, ea = 0; var liga = new List<float>(); var desl = new List<float>();
            for (float g = 0f; g <= 34f; g += .10f) { yield return Inclinar(g, 45f, 0f); int e = EstagioD(); if (e > ea) liga.Add(g); ea = e; }
            yield return Inclinar(34f, 45f, .3f); float cheio = L.CanaisCurva.y; bool luz = L.LuzDeCurvaAcesa; if (fotos) FotoCurva($"moto{k:00}_curva_direita", 30f);
            for (float g = 34f; g >= 0f; g -= .10f) { yield return Inclinar(g, 45f, 0f); int e = EstagioD(); if (e < ea) desl.Add(g); ea = e; }
            Conferir("estágios ligam nos ângulos do perfil", liga.Count == n && liga.Zip(p.CurvaLiga, (a, b) => Mathf.Abs(a - b)).All(d => d < 1.2f), string.Join(" / ", liga.Select(x => x.ToString("0.0"))));
            Conferir("desligam com histerese", desl.Count == n && desl.Zip(p.CurvaDesliga.Reverse(), (a, b) => Mathf.Abs(a - b)).All(d => d < 1.2f), string.Join(" / ", desl.Select(x => x.ToString("0.0"))));
            Conferir("acende cheia e ilumina a rua", cheio > .98f && luz);
            yield return Inclinar(p.CurvaLiga[0] + .6f, 45f, .5f); int trocas = 0; ea = EstagioD(); float t = Time.time + 2f;
            while (Time.time < t) { yield return Inclinar(p.CurvaLiga[0] - .4f + Mathf.Sin(Time.time * 22f) * 1.2f, 45f, 0f); int e = EstagioD(); if (e != ea) trocas++; ea = e; }
            Conferir("tremida no limite não pisca", trocas == 0, trocas + " trocas");
            yield return Inclinar(-34f, 45f, .9f); Conferir("esquerda acende só a esquerda", L.CanaisCurva.x > .9f && L.CanaisCurva.y < .01f); if (fotos) FotoCurva($"moto{k:00}_curva_esquerda", -30f);
            empinada = 25f; yield return Inclinar(30f, 45f, .7f); Conferir("empinada não é curva", L.CanaisCurva.magnitude < .01f); empinada = 0f;
            yield return Inclinar(30f, 0f, .7f); Conferir("parada não acende", L.CanaisCurva.magnitude < .01f);
            MotoVisual.SetHeadlight(false); yield return Inclinar(30f, 45f, .7f); Conferir("farol desligado não acende", L.CanaisCurva.magnitude < .01f); MotoVisual.SetHeadlight(true);
            yield return Soltar(); if (kit) yield return Vestir(MotoSlot.LuzFarol, "original");
        }
        /// <summary>Segura a moto na inclinação e velocidade pedidas (controlador parado, campos escritos a cada quadro).</summary>
        static IEnumerator Inclinar(float graus, float kmh, float tempo)
        {
            M.enabled = false; M.GetComponent<Rigidbody>().isKinematic = true; float fim = Time.time + tempo;
            do
            {
                var fd = typeof(MotoController).GetField("inclinacaoDescanso", Privado); float descanso = fd != null ? (float)fd.GetValue(M) : 0f;
                KxTesteIluminacao.Definir(M, "lean", graus + descanso); KxTesteIluminacao.Definir(M, "forwardSpeed", kmh / 3.6f); KxTesteIluminacao.Definir(M, "wheelie", empinada);
                typeof(MotoController).GetField("grounded", Privado)?.SetValue(M, true);
                yield return null;
            } while (Time.time < fim);
        }
        static IEnumerator Soltar() { empinada = 0f; yield return Inclinar(0f, 0f, .3f); M.enabled = true; M.GetComponent<Rigidbody>().isKinematic = false; M.ResetTo(ponto + Vector3.up * .035f, Quaternion.LookRotation(rumo)); yield return Esperar(.5f); }
        static void FotoCurva(string nome, float graus)
        {
            var lp = M.leanPivot; var q = lp.localRotation; lp.localRotation = Quaternion.Euler(0f, 0f, -graus);
            KxTesteIluminacao.Fotografar(M, L, "frente", nome); KxTesteIluminacao.Fotografar(M, L, "longe", nome); lp.localRotation = q;
        }

        // ------------------------------------------------------------------ partida
        static IEnumerator Partida(int k)
        {
            var s = Mont.Encontrar(MotoSlot.LuzPartida); KxCicloDia.HoraFixa = 22.5f;
            M.DesligarMotor(); yield return Esperar(1.2f); M.LigarMotor(); while (!M.EngineOn) yield return null; yield return Quadros(3);
            Conferir("de fábrica acende direto", L.Varredura > .999f && (KxPerfilLuz.Para(k).LampadaTras || L.CanaisTras.x > .99f));
            if (s == null) { yield return Esperar(1f); yield break; }
            foreach (var id in new[] { "varredura", "suave" })
            {
                float Nivel() => id == "suave" ? L.CanaisTras.x : L.Varredura;
                yield return Vestir(MotoSlot.LuzPartida, id); Conferir(id + ": instalar não dispara animação", L.Varredura > .999f && L.CanaisTras.x > .95f);
                M.DesligarMotor(); while (M.EngineOn) yield return null; yield return Esperar(.3f); float meio = Nivel(); yield return Esperar(.8f);
                Conferir(id + ": apaga aos poucos", meio > .1f && meio < .98f && L.CanaisTras.x < .02f, $"no meio {meio:0.00}");
                M.LigarMotor(); while (!M.EngineOn) yield return null; yield return null;
                float ant = -1f, vAntes = 0f, t0 = Time.time, cheio = -1f; int voltou = 0;
                while (Time.time - t0 < 1.6f) { float v = Nivel(); if (v < ant - .001f) voltou++; ant = v; if (Time.time - t0 < .2f) vAntes = v; if (v > .999f && cheio < 0f) cheio = Time.time - t0; yield return null; }
                Conferir(id + ": acende em ordem", voltou == 0 && vAntes < .2f && cheio > .7f && cheio < 1.4f, $"cheia em {cheio:0.00} s");
                float min = 1f; IEnumerator Vigiar(float seg) { float t = Time.time + seg; while (Time.time < t) { min = Mathf.Min(min, Nivel()); yield return null; } }
                var chase = Camera.main.GetComponent<ChaseCamera>(); chase.CycleView(); yield return Vigiar(.4f); for (int i = 0; i < 8 && chase.FirstPerson; i++) { chase.CycleView(); yield return null; }
                Gfx.ApplyPreset(0); yield return Vigiar(.4f); Gfx.ApplyPreset(3); yield return Vigiar(.4f);
                var setas = Mont.Encontrar(MotoSlot.LuzSetas); Mont.Prever(setas, "seq"); yield return Vigiar(.6f); Mont.Prever(setas, "original"); yield return Vigiar(.6f);
                M.ResetTo(ponto + Vector3.up * .035f, Quaternion.LookRotation(rumo)); yield return Vigiar(.5f);
                Conferir(id + ": câmera, gráficos, oficina e respawn não repetem", min > .99f, $"mínimo {min:0.00}");
            }
            yield return Vestir(MotoSlot.LuzPartida, "original");
        }

        // ------------------------------------------------------------------ conjuntos da oficina
        static string Resumo(MotoController m) => string.Join(",", m.GetComponent<KxIluminacaoMoto>().Opticas().Select(o => o.l.nome + ":" + o.layout).OrderBy(x => x));
        static int Materiais() => Resources.FindObjectsOfTypeAll<Material>().Count(x => x.name.StartsWith("Lente Optica"));
        static IEnumerator Kits(int k)
        {
            var p = KxPerfilLuz.Para(k);
            foreach (var s0 in Mont.Slots) if (s0.exibida != "original") Mont.Prever(s0, "original"); yield return Esperar(.5f);
            string fabrica = Resumo(M); int lentes = L.Opticas().Count(), luzes = M.GetComponentsInChildren<Light>(true).Length, mats = Materiais();
            foreach (var slot in new[] { MotoSlot.LuzFarol, MotoSlot.LuzSetas, MotoSlot.LuzLanterna })
            {
                var s = Mont.Encontrar(slot); if (s == null) continue;
                Conferir($"{slot}: só o que o perfil permite", s.variantes.Select(v => v.id).Skip(1).OrderBy(x => x).SequenceEqual(p.Kits(slot).OrderBy(x => x)), string.Join(",", s.variantes.Select(v => v.id)));
                foreach (var v in s.variantes.ToArray())
                {
                    if (v.id == "original") continue;
                    KxCicloDia.HoraFixa = 13f; Mont.Prever(s, v.id); yield return Esperar(fotos ? 2f : .6f);
                    int extra = v.id == "curva" ? 2 : 0, n = L.Opticas().Count(), nomes = L.Opticas().Select(o => o.l.nome + o.l.parte).Distinct().Count();
                    Conferir($"{slot} {v.id}: troca sem duplicar", s.exibida == v.id && n == lentes + extra && nomes == n, $"{n} lentes");
                    string nome = $"moto{k:00}_{slot}_{v.id}";
                    if (slot != MotoSlot.LuzFarol) { yield return Comando(2); KxTesteIluminacao.Entrada(M, "Brake", .5f); yield return Esperar(.2f); }
                    if (fotos)
                    {
                        if (slot == MotoSlot.LuzSetas)
                            foreach (float alvo in new[] { .07f, .17f, .40f, .75f })   // posição no ciclo: começo, meio, cheia, apagada
                            {
                                float lim = Time.time + 2f; while (Mathf.Abs(E.CicloSeta - alvo) > .02f && Time.time < lim) yield return null;
                                yield return null; KxTesteIluminacao.Fotografar(M, L, "perto", $"{nome}_dia_seta_{alvo * 100:00}");
                            }
                        else
                        {
                            float lim = Time.time + 2f; while (slot == MotoSlot.LuzLanterna && Mathf.Abs(E.CicloSeta - .42f) > .03f && Time.time < lim) yield return null;
                            yield return null; KxTesteIluminacao.Fotografar(M, L, "perto", nome + "_dia_ligado");
                        }
                        if (slot != MotoSlot.LuzSetas) { KxCicloDia.HoraFixa = 22.5f; yield return Esperar(2.5f); KxTesteIluminacao.Fotografar(M, L, "perto", nome + "_noite_baixo"); if (slot == MotoSlot.LuzFarol) KxTesteIluminacao.Fotografar(M, L, "longe", nome + "_noite"); }
                    }
                    Parar(); E.ApagarSetas(); Mont.Prever(s, "original"); yield return Esperar(.5f);
                    Conferir($"{slot} {v.id}: volta ao de fábrica", Resumo(M) == fabrica && M.GetComponentsInChildren<Light>(true).Length == luzes, $"{M.GetComponentsInChildren<Light>(true).Length}/{luzes} luzes");
                }
            }
            yield return Quadros(5); int mats2 = Materiais(); Conferir("materiais não acumulam", mats2 <= mats, $"{mats} → {mats2}");
            var frente = Mont.Encontrar(MotoSlot.Frente); var farol = Mont.Encontrar(MotoSlot.LuzFarol);
            if (frente != null && farol != null && k != 4 && Mont.Valida(frente, "nenhuma"))
            {
                Mont.Prever(frente, "nenhuma"); yield return Esperar(.4f);
                Conferir("sem frente, conjunto de farol fica indisponível", !Mont.Compativel(farol, farol.variantes[1].id) && Mont.Falta(farol, farol.variantes[1].id) != null);
                Mont.Prever(frente, "original"); yield return Esperar(.5f);
            }
            KxCicloDia.HoraFixa = 22.5f;
        }

        // ------------------------------------------------------------------ gravar e pacote da sala
        static IEnumerator Salvar(int k)
        {
            var escolha = new Dictionary<MotoSlot, string>();
            for (var t = MotoSlot.LuzFarol; t <= MotoSlot.LuzPartida; t++) { var s = Mont.Encontrar(t); if (s != null) escolha[t] = s.variantes[s.variantes.Count - 1].id; }
            ConfiguracaoMoto.TentarLer(ConfiguracaoMoto.Capturar(M, k).Serializar(), out var cv); Conferir("de fábrica não manda luz no pacote", cv != null && cv.montagens.All(m => !KxKitsLuz.EhLuz((MotoSlot)m.slot)));
            foreach (var e in escolha) Mont.Instalar(Mont.Encontrar(e.Key), e.Value); yield return Esperar(.6f); Mont.GravarAgora();
            foreach (var e in escolha) { var s = Mont.Encontrar(e.Key); Mont.Prever(s, "original"); s.instalada = "original"; }
            Mont.Carregar(); yield return Esperar(.5f);
            Conferir("escolha volta do salvamento", escolha.All(e => Mont.Encontrar(e.Key).instalada == e.Value && Mont.Encontrar(e.Key).exibida == e.Value), string.Join(",", escolha.Select(e => e.Value)));
            var b = ConfiguracaoMoto.Capturar(M, k).Serializar(); bool leu = ConfiguracaoMoto.TentarLer(b, out var c);
            Conferir("pacote da sala leva os conjuntos", leu && escolha.All(e => c.montagens.Any(m => m.slot == (int)e.Key && m.variante == e.Value)), b.Length + " bytes");
            var a = KxGame.Instance.BuildRemoteBike(k, out _, out _, out _); a.transform.position = ponto + rumo * 6f; yield return Quadros(3); c.Aplicar(a); KxIluminacaoMoto.Garantir(a); yield return Esperar(.8f);
            Conferir("moto do amigo fica igual", Resumo(a) == Resumo(M)); UnityEngine.Object.Destroy(a.gameObject);
            foreach (var e in escolha) Mont.Instalar(Mont.Encontrar(e.Key), "original"); yield return Esperar(.5f); Mont.GravarAgora();
        }

        static IEnumerator TrocaAcesa()
        {
            int de = KxGame.MotoAtual, para = motos.Length > 1 ? motos[0] : de == 0 ? 3 : 0; E.ApagarSetas(); yield return Comando(2); yield return Comando(3);
            KxGame.Instance.TrocarMoto(para); float lim = Time.time + 25f; while ((KxGame.Instance.TrocandoMoto || KxGame.MotoAtual != para) && Time.time < lim) yield return null; yield return Esperar(1f);
            Conferir("trocar de moto com tudo aceso começa limpo", E.Seta == 0 && !E.FarolAlto && L.Opticas().All(o => o.l.moto == para), $"{de} → {para}");
            int soltas = UnityEngine.Object.FindObjectsByType<MeshRenderer>().Count(r => r.name.StartsWith("KxOptica_") && r.GetComponentInParent<KxIluminacaoMoto>() == null); Conferir("nenhuma lente órfã", soltas == 0, soltas.ToString());
        }

        // ------------------------------------------------------------------ rede: atraso, oscilação, perda, queda e volta
        static IEnumerator Rede()
        {
            var g = KxGame.Instance; M.input.enabled = false; if (!M.EngineOn) M.LigarMotor(); yield return Esperar(1.2f);
            var rnd = new System.Random(7);
            foreach (var (nome, atraso, oscila, perda) in new[] { ("boa", .04f, .01f, 0f), ("ruim", .15f, .06f, .25f), ("péssima", .30f, .12f, .5f) })
            {
                var a = g.BuildRemoteBike(5, out _, out _, out _); a.transform.position = ponto + rumo * 6f; var ea = KxMotoEletronica.Garantir(a); KxIluminacaoMoto.Garantir(a); yield return Quadros(3);
                E.ApagarSetas(); yield return Comando(2); var fila = new List<(float quando, int n, byte b)>(); float prox = 0f, t0 = Time.time, pior = 0f, chegou = 0f; int n = 0, visto = -1; byte atual = 0; bool tem = false;
                while (Time.time - t0 < 5f)
                {
                    if (Time.time >= prox) { prox = Time.time + 1f / 25f; n++; if (rnd.NextDouble() >= perda) fila.Add((Time.time + atraso + (float)rnd.NextDouble() * oscila, n, E.EmpacotarLuzes())); }
                    foreach (var f in fila) if (f.quando <= Time.time && f.n > visto) { visto = f.n; atual = f.b; tem = true; chegou = Time.time; }
                    fila.RemoveAll(f => f.quando <= Time.time);
                    if (tem)
                    {
                        ea.ReceberLuzes(atual, Time.time - chegou < 2f);
                        if (Time.time - t0 > 1.5f) pior = Mathf.Max(pior, Mathf.Abs(Mathf.DeltaAngle(ea.CicloSeta * 360f, (E.CicloSeta - (atraso + oscila * .5f) * 1.5f) * 360f)) / 360f);
                    }
                    yield return null;
                }
                Conferir($"rede {nome}: alerta no mesmo ritmo", ea.Alerta && pior < .27f, $"maior diferença {pior / 1.5f * 1000f:0} ms com {perda * 100:0}% de perda");
                float q = Time.time + .4f; while (Time.time < q) { ea.ReceberLuzes(atual, false); yield return null; }
                Conferir($"rede {nome}: conexão parada apaga os piscas", ea.Seta == 0 && !ea.PiscaEsq && !ea.PiscaDir);
                ea.ReceberLuzes(E.EmpacotarLuzes()); yield return null; Conferir($"rede {nome}: ao voltar, o estado volta", ea.Alerta);
                yield return Comando(2); ea.ReceberLuzes(E.EmpacotarLuzes()); yield return null; Conferir($"rede {nome}: desligar chega", ea.Seta == 0);
                UnityEngine.Object.Destroy(a.gameObject); yield return Quadros(2);
            }
            yield return Comando(1); yield return Comando(3); var b = g.BuildRemoteBike(8, out _, out _, out _); b.transform.position = ponto + rumo * 6f; yield return Quadros(2); var eb = KxMotoEletronica.Garantir(b); eb.ReceberLuzes(E.EmpacotarLuzes());
            Conferir("entrada tardia recebe o estado", eb.Seta == 1 && eb.FarolAlto && eb.FarolLigado == MotoVisual.HeadlightOn); Conferir("entrar na sala não dispara animação", eb.TempoPartida > 90f); UnityEngine.Object.Destroy(b.gameObject);
            yield return Comando(1); yield return Comando(3); KxOnline.TestarPacotesErgonomia(); Conferir("pacote completo de rede", true);
        }

        static void Finalizar()
        {
            EditorApplication.update -= Executar; SessionState.EraseBool(Chave); KxCicloDia.HoraFixa = -1f;
            rel.AppendLine(falhas == 0 ? $"RESULTADO: {ok} conferências, todas passaram" : $"RESULTADO: {falhas} falha(s) em {ok + falhas} conferências");
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxTesteLuzKits]\n" + rel); SessionState.SetInt(ChaveFim, falhas == 0 ? 0 : 2);
            EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredEditMode) Encerrar(); }; EditorApplication.ExitPlaymode();
        }
        static void Encerrar()
        {
            int c = SessionState.GetInt(ChaveFim, -1); if (c < 0) return; SessionState.EraseInt(ChaveFim); KxFotoPrimeiraPessoa.DevolverPrefs(ArquivoPrefs()); EditorApplication.Exit(c);
        }
    }
}
