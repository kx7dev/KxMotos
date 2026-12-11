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
    /// Teste da iluminação das motos com o JOGO rodando (mapa Projeto Grau 2), moto por moto. Em cada cena fotografa os
    /// conjuntos ópticos e confere em número se os canais (baixo, alto, posição, setas, lanterna, freio) batem com o estado
    /// da moto. Saída: Logs/Visual/iluminacao/teste (fotos, relatorio.txt).
    /// Uso (cópia de QA em batchmode): -executeMethod KxMotos.EditorTools.KxTesteIluminacao.Batch [-kxMotos 5,8]
    ///   [-kxCenas dia_apagado,noite_baixo...] [-kxVariante Frente=compacta]
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteIluminacao
    {
        const string Chave = "kx.luz.teste", ChaveFim = "kx.luz.teste.fim";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1280, Altura = 800;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static string[] filtro; static string varArg;

        static string saida;
        static int motoIdx, cena = -2, ultimoQuadro = -1, espera, falhas, quadros, clones;
        static float t0; static bool entrou;
        static RenderTexture rt; static Camera cam; static ChaseCamera chase;
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder();
        static float vmaxBaixo, vmaxSeta, vminSeta, vmaxFreio, vminFreio; static bool viuEmergencia, viuPisca;

        // nome, hora, motor, farol, duração, o que faz por quadro, o que se espera
        sealed class Cena
        {
            public string nome; public float hora = 13f, dur = 1.6f; public bool motor = true, farol = true, neblina, primeira; public int gfx = 3;
            public Action<MotoController, KxMotoEletronica, float> aoEntrar, porQuadro; public Func<MotoController, KxIluminacaoMoto, string> conferir; public string fotos = "perto";
            public Func<int, bool> so;
        }
        static KxMotoEletronica E(MotoController m) => m.GetComponent<KxMotoEletronica>();
        static readonly Cena[] Cenas =
        {
            new Cena { nome = "dia_apagado", motor = false, dur = 2.2f, conferir = (m, l) => l.CanaisFarol.magnitude + l.CanaisTras.magnitude < .02f ? null : "deveria estar tudo apagado" },
            new Cena { nome = "dia_ligado", dur = 2f, conferir = (m, l) => l.CanaisFarol.z > .3f && l.CanaisTras.x > .9f && (l.CanaisFarol.x > .9f) == !KxIluminacaoMoto.FichaDe(KxGame.MotoAtual).DrlAutomatico ? null : "posição/DRL de dia" },
            new Cena { nome = "dia_seta_freio", aoEntrar = (m, e, t) => KxMotoEletronica.Pedir(2), porQuadro = (m, e, t) => Entrada(m, "Brake", .5f), dur = 2f, conferir = (m, l) => vmaxSeta > .8f && vminSeta < .25f && l.CanaisTras.y > .9f ? null : "alerta + freio" },
            new Cena { nome = "noite_baixo", hora = 22.5f, dur = 2f, fotos = "perto,longe", conferir = (m, l) => l.CanaisFarol.x > .9f && l.CanaisFarol.y < .05f && l.LuzesAcesas() >= 2 ? null : "farol baixo" },
            new Cena { nome = "noite_alto", hora = 22.5f, aoEntrar = (m, e, t) => KxMotoEletronica.Pedir(3), fotos = "frente,longe", conferir = (m, l) => l.CanaisFarol.y > .9f && l.CanaisFarol.x > .9f ? null : "farol alto" },
            new Cena { nome = "noite_lampejo", hora = 22.5f, farol = false, porQuadro = (m, e, t) => KxMotoEletronica.LampejoTela = t > .4f, fotos = "longe", conferir = (m, l) => l.CanaisFarol.y > .9f && l.CanaisFarol.x < .05f ? null : "lampejador com farol desligado" },
            new Cena { nome = "noite_seta_esq", hora = 22.5f, aoEntrar = (m, e, t) => KxMotoEletronica.Pedir(-1), dur = 2f, conferir = (m, l) => vmaxSeta > .8f && l.CanaisSeta.y < .02f ? null : "seta esquerda" },
            new Cena { nome = "noite_seta_dir_freio", hora = 22.5f, aoEntrar = (m, e, t) => KxMotoEletronica.Pedir(1), porQuadro = (m, e, t) => Entrada(m, "RearBrake", .6f), dur = 2f, fotos = "perto,longetras", conferir = (m, l) => vmaxSeta > .8f && l.CanaisSeta.x < .02f && l.CanaisTras.y > .9f ? null : "seta direita + freio traseiro" },
            new Cena { nome = "noite_neblina", hora = 22.5f, neblina = true, fotos = "longe" },
            new Cena { nome = "noite_grau", hora = 22.5f, dur = 2.4f, porQuadro = (m, e, t) => { Entrada(m, "Throttle", m.SpeedKmh < 30f ? .7f : .35f); if (t > 1.2f) { Definir(m, "wheelie", 26f); Definir(m, "wheelieVel", 0f); } }, fotos = "longe" },
            new Cena { nome = "noite_curva", hora = 22.5f, dur = 3.7f, porQuadro = (m, e, t) => { Entrada(m, "Throttle", m.SpeedKmh < 42f ? .7f : .2f); if (t > 2.9f) Entrada(m, "Steer", .35f); }, fotos = "longe",
                conferir = (m, l) => { rel.AppendLine($"   inclinação {m.InclinacaoCurva:0.0}°, facho virado {Vector3.SignedAngle(m.leanPivot.forward, l.GetComponentsInChildren<Light>().First(x => x.type == LightType.Spot && x.cookie != null).transform.forward, m.leanPivot.up):0.0}° em relação à moto, guidão {m.Steering:0.00}"); return null; } },
            new Cena { nome = "noite_emergencia", hora = 22.5f, dur = 5.6f, porQuadro = Emergencia, fotos = "", so = t => t == 3 || t == 5 || t == 7, conferir = (m, l) => viuEmergencia && (KxGame.MotoAtual != 5 || viuPisca) ? null : "parada de emergência não atuou" },
            new Cena { nome = "noite_primeira_pessoa", hora = 22.5f, primeira = true, fotos = "jogo" },
            new Cena { nome = "noite_grafico_baixo", hora = 22.5f, gfx = 0, fotos = "longe,perto" },
        };

        static void Emergencia(MotoController m, KxMotoEletronica e, float t)
        {
            // acelera até passar de 60 km/h e freia no fim
            if (t < 4f && m.SpeedKmh < 72f) { Entrada(m, "Throttle", 1f); if (m.Rpm > m.RedlineRpm * .85f && !m.TrocandoMarcha) typeof(MotoInput).GetField("upReq", Privado)?.SetValue(m.input, true); }
            else { Entrada(m, "Throttle", 0f); Entrada(m, "Brake", 1f); Entrada(m, "RearBrake", .6f); }
            viuEmergencia |= e.Emergencia;
        }

        static KxTesteIluminacao()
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
            Args();
            KxFotoPrimeiraPessoa.GuardarPrefs(ArquivoPrefs());
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            PlayerPrefs.SetInt("kx_moto", motos[0]);
            for (int k = 0; k < 12; k++) PlayerPrefs.SetFloat("kx_rabeta_gasta_" + k, 0f);
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_teste_luz.txt");
        static string Arg(string nome) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, nome); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static void Args()
        {
            if (Arg("-kxMotos") != null) motos = Arg("-kxMotos").Split(',').Select(s => int.Parse(s, inv)).ToArray();
            filtro = Arg("-kxCenas")?.Split(','); varArg = Arg("-kxVariante");
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                if (++espera < 90 && motoIdx == 0 && cena == -2) return;
                if (motoIdx >= motos.Length && Arg("-kxMulti") != null && !Multi()) return;
                if (motoIdx >= motos.Length) { Finalizar(falhas > 0 ? 2 : 0); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        /// <summary>Prepara câmera e pasta para outra ferramenta (KxTesteLuzKits) fotografar com o mesmo enquadramento.</summary>
        internal static string IniciarExterno(string pasta) { pastaSaida = pasta; Iniciar(); return saida; }
        static string pastaSaida = "Logs/Visual/iluminacao/teste";
        static void Iniciar()
        {
            Args();
            saida = Path.GetFullPath(pastaSaida); Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3); QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main; chase = cam.GetComponent<ChaseCamera>();
            // HDR como na tela do jogo: com ARGB32 a URP renderiza em 8 bits e o brilho acima de 1 (e o bloom) se perde
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 1, name = "TesteLuz" };
            cam.targetTexture = rt;
            var rs = RenderSetup.Instance;
            rel.AppendLine($"HDR câmera={cam.allowHDR} pipeline={UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.supportsHDR} bloom={(rs?.bloom != null ? rs.bloom.active + " " + rs.bloom.intensity.value + " limiar " + rs.bloom.threshold.value : "-")} pós={cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()?.renderPostProcessing}");
            pontoMoto = KxGame.Instance.LocalMoto.transform.position; rumoMoto = KxGame.Instance.LocalMoto.transform.forward;
            rel.AppendLine($"Teste da iluminação — {DateTime.Now:yyyy-MM-dd HH:mm} — {Largura}x{Altura}");
        }

        internal static void Entrada(MotoController m, string prop, float v) => typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado)?.SetValue(m.input, v);
        internal static void Definir(object o, string campo, float v) { var f = o.GetType().GetField(campo, Privado | BindingFlags.Public); if (f != null) f.SetValue(o, v); }

        static void Passo()
        {
            int alvo = motos[motoIdx]; var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo)
            {
                if (cena != -1) { g.TrocarMoto(alvo); cena = -1; t0 = Time.time; }
                if (Time.time - t0 > 20f) { rel.AppendLine($"{alvo}: não trocou"); falhas++; motoIdx++; cena = -2; }
                return;
            }
            var m = g.LocalMoto;
            if (cena < 0)
            {
                m.input.enabled = false; Rider.Instance?.ForceRide();
                var mont = m.GetComponent<MotoMontagem>();
                if (mont != null)
                {
                    foreach (var sl in new[] { MotoSlot.Frente, MotoSlot.Rabeta, MotoSlot.Placa }) { var s = mont.Encontrar(sl); if (s != null) mont.Prever(s, "original"); }
                    if (varArg != null) foreach (var v in varArg.Split(',')) { var kv = v.Split('='); var s = mont.Encontrar((MotoSlot)Enum.Parse(typeof(MotoSlot), kv[0])); if (s != null) mont.Prever(s, kv[1]); }
                }
                cena = 0; entrou = false; rel.AppendLine($"=== moto {alvo} {KxGame.MotoNomes[alvo]}");
                return;
            }
            while (cena < Cenas.Length && (filtro != null && !filtro.Contains(Cenas[cena].nome) || Cenas[cena].so != null && !Cenas[cena].so(alvo))) cena++;
            if (cena >= Cenas.Length) { Gfx.ApplyPreset(3); motoIdx++; cena = -2; return; }
            var c = Cenas[cena]; var e = E(m); var luz = m.GetComponent<KxIluminacaoMoto>();
            if (!entrou)
            {
                entrou = true; t0 = Time.time; quadros = 0;
                vmaxBaixo = vmaxSeta = vmaxFreio = 0f; vminSeta = vminFreio = 9f; viuEmergencia = viuPisca = false;
                m.GetComponent<Rigidbody>().isKinematic = false;
                m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
                foreach (var p in new[] { "Throttle", "Brake", "RearBrake", "Steer", "Clutch" }) Entrada(m, p, 0f);
                if (c.motor && !m.EngineOn) m.LigarMotor(); if (!c.motor && m.EngineOn) m.DesligarMotor();
                if (MotoVisual.HeadlightOn != c.farol) MotoVisual.SetHeadlight(c.farol);
                e.ApagarSetas(); if (e.FarolAlto) KxMotoEletronica.Pedir(3);
                KxMotoEletronica.LampejoTela = false;
                KxCicloDia.HoraFixa = c.hora;
                Gfx.ApplyPreset(c.gfx); RenderSettings.fog = c.neblina;
                while (chase.FirstPerson != c.primeira) chase.CycleView();
                return;
            }
            float t = Time.time - t0; quadros++;
            if (quadros == 3 && e.FarolAlto) KxMotoEletronica.Pedir(3);
            if (quadros == 6) c.aoEntrar?.Invoke(m, e, t);
            c.porQuadro?.Invoke(m, e, t);
            if (luz == null) { if (t > 3f) { rel.AppendLine(c.nome + ": SEM KxIluminacaoMoto"); falhas++; cena++; entrou = false; } return; }
            if (quadros > 8)
            {
                float s = Mathf.Max(luz.CanaisSeta.x, luz.CanaisSeta.y);
                vmaxSeta = Mathf.Max(vmaxSeta, s); vminSeta = Mathf.Min(vminSeta, s);
                if (m.FrontBrake > .5f && m.SpeedKmh > 20f && luz.CanaisTras.y < .1f) viuPisca = true;
            }
            if (t < c.dur || quadros < 20) return;
            // com seta ligada, espera a fase acesa para fotografar
            if (e.Seta != 0 && Mathf.Max(luz.CanaisSeta.x, luz.CanaisSeta.y) < .9f && t < c.dur + 2f) return;
            string erro = luz.Conjuntos().Count() < 4 ? "faltam conjuntos ópticos" : c.conferir?.Invoke(m, luz);
            if (erro != null) falhas++;
            rel.AppendLine($"{c.nome}: {(erro == null ? "ok" : "FALHOU (" + erro + ")")} — {luz.EstadoTexto()} luzes={luz.LuzesAcesas()} {m.SpeedKmh:0} km/h");
            if (Arg("-kxBloom") != null && RenderSetup.Instance?.bloom != null) RenderSetup.Instance.bloom.intensity.Override(float.Parse(Arg("-kxBloom"), inv));
            if (c.nome == "noite_baixo") { var pb = UnityEngine.Rendering.VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>(); rel.AppendLine($"   bloom na pilha: {pb.intensity.value} limiar {pb.threshold.value} ativo {pb.IsActive()} camadas {cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().volumeLayerMask.value}"); }
            if (c.nome == "noite_baixo")
                foreach (var l in m.GetComponentsInChildren<Light>()) if (l.enabled) rel.AppendLine($"   luz {l.transform.parent.name} {l.type} pos {m.leanPivot.InverseTransformPoint(l.transform.position):F2} rumo {m.leanPivot.InverseTransformDirection(l.transform.forward):F2} cima {m.leanPivot.InverseTransformDirection(l.transform.up):F2} int {l.intensity:0.0} alc {l.range} ang {l.spotAngle} cookie {(l.cookie != null ? l.cookie.name : "-")} sombra {l.shadows}");
            foreach (var f in c.fotos.Split(',')) Fotografar(m, luz, f, $"moto{alvo:00}_{c.nome}");
            cena++; entrou = false;
        }

        // ------------------------------------------------------------------ sala cheia: 14 motos de amigos com tudo aceso
        static int multi; static readonly List<MotoController> amigos = new List<MotoController>(); static float tMulti;
        static bool Multi()
        {
            var g = KxGame.Instance; var m = g.LocalMoto;
            if (multi == 0)
            {
                KxOnline.TestarPacotesErgonomia(); rel.AppendLine("=== sala cheia"); rel.AppendLine("pacote de rede (luzes incluídas): ok");
                m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
                if (!m.EngineOn) m.LigarMotor(); if (!MotoVisual.HeadlightOn) MotoVisual.SetHeadlight(true);
                KxCicloDia.HoraFixa = 22.5f; RenderSettings.fog = false; Gfx.ApplyPreset(3);
                while (chase.FirstPerson) chase.CycleView();
                var tipos = new[] { 0, 3, 4, 5, 6, 7, 8 }; var d = Vector3.Cross(Vector3.up, rumoMoto).normalized;
                for (int i = 0; i < 14; i++)
                {
                    var a = g.BuildRemoteBike(tipos[i % 7], out _, out _, out _);
                    a.transform.SetPositionAndRotation(pontoMoto + rumoMoto.normalized * (5f + i / 3 * 4.2f) + d * ((i % 3 - 1) * 2.1f), Quaternion.LookRotation(i % 2 == 0 ? -rumoMoto : rumoMoto));
                    amigos.Add(a);
                }
                multi = 1; tMulti = Time.time; return false;
            }
            foreach (var a in amigos)
            {
                var s = default(MotoNet); m.WriteNet(ref s);
                s.pos = a.transform.position; s.rot = a.transform.rotation; s.flags = 1 | 4; s.frente = .6f; s.temErgonomia = true; s.wheelie = 0f;
                a.ReadNet(s); KxMotoEletronica.Garantir(a).ReceberLuzes(0x17); KxIluminacaoMoto.Garantir(a);
            }
            if (Time.time - tMulti < 5f) return false;
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView;
            var olho = pontoMoto - rumoMoto.normalized * 5f + Vector3.up * 2.4f; var alvo = pontoMoto + rumoMoto.normalized * 10f + Vector3.up * .4f;
            cam.transform.SetPositionAndRotation(olho, Quaternion.LookRotation(alvo - olho)); cam.fieldOfView = 60f;
            var sis = amigos.Select(a => a.GetComponent<KxIluminacaoMoto>()).Append(m.GetComponent<KxIluminacaoMoto>()).ToList();
            int ok = amigos.Count(a => { var l = a.GetComponent<KxIluminacaoMoto>(); return l != null && l.Conjuntos().Count() >= 4 && l.CanaisTras.y > .9f && l.CanaisFarol.y > .9f; });
            rel.AppendLine($"estado recebido pela rede aplicado em {ok}/14 motos; com luz real: {sis.Count(s => s.NivelLuz > 0)}, luzes acesas: {sis.Sum(s => s.LuzesAcesas())}");
            if (ok < 14) falhas++;
            Foto("sala_cheia_baixo");
            foreach (int preset in new[] { 3, 1, 0 })
            {
                Gfx.ApplyPreset(preset); cam.Render();
                var rs = sis.SelectMany(s => s.Conjuntos().Select(c => c.r)).ToList(); var ls = sis.SelectMany(s => s.GetComponentsInChildren<Light>()).Where(l => l.enabled).ToList();
                // rodadas alternadas e o menor tempo de cada caso: o resto da máquina só atrapalha para mais
                double com = 1e9, semLente = 1e9, sem = 1e9;
                for (int v = 0; v < 6; v++)
                {
                    com = Math.Min(com, Medir());
                    foreach (var r in rs) r.enabled = false; semLente = Math.Min(semLente, Medir());
                    foreach (var l in ls) l.enabled = false; sem = Math.Min(sem, Medir());
                    foreach (var r in rs) r.enabled = true; foreach (var l in ls) l.enabled = true;
                }
                rel.AppendLine($"qualidade {preset}: quadro {com:0.00} ms com tudo aceso; lentes custam {com - semLente:0.00} ms; luzes reais {semLente - sem:0.00} ms ({ls.Count} luzes, {rs.Count} lentes)");
            }
            Gfx.ApplyPreset(3); cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov;
            return true;
        }

        // tempo médio de um quadro (CPU + GPU): o ReadPixels de 1 pixel obriga a esperar a GPU
        static double Medir()
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBAHalf, false); var w = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 50; i++)
            {
                if (i == 10) w.Start();
                cam.Render(); var prev = RenderTexture.active; RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = prev;
            }
            w.Stop(); Object.DestroyImmediate(tex); return w.Elapsed.TotalMilliseconds / 40.0;
        }

        internal static void Fotografar(MotoController m, KxIluminacaoMoto luz, string tipo, string nome)
        {
            if (tipo == "") return;
            Transform lp = m.leanPivot;
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView, near = cam.nearClipPlane;
            void De(Vector3 olho, Vector3 alvo, float f, string suf, bool local = true)
            {
                var o = local ? lp.TransformPoint(olho) : olho; var a = local ? lp.TransformPoint(alvo) : alvo;
                cam.transform.SetPositionAndRotation(o, Quaternion.LookRotation(a - o, Vector3.up)); cam.fieldOfView = f; cam.nearClipPlane = .03f;
                // a lente só atualiza quando visível: roda o LateUpdate com a câmera no lugar
                cam.Render(); luz.SendMessage("LateUpdate"); Foto(nome + "_" + suf);
            }
            var cj = luz.Conjuntos().ToList();
            if (tipo == "perto" || tipo == "frente")
            {
                var fr = cj.Where(x => x.l.nome.StartsWith("farol")).Select(x => x.l.centro).ToList();
                var tr = cj.Where(x => x.l.sentido < 0 && !x.l.nome.StartsWith("seta")).Select(x => x.l.centro).ToList();
                var c1 = fr.Count > 0 ? fr.Aggregate(Vector3.zero, (a, b) => a + b) / fr.Count : new Vector3(0, .9f, .7f);
                var c2 = tr.Count > 0 ? tr.Aggregate(Vector3.zero, (a, b) => a + b) / tr.Count : new Vector3(0, .85f, -.8f);
                De(c1 + new Vector3(.18f, .10f, .80f), c1 + Vector3.up * .02f, 38f, "frente");
                if (tipo == "perto")
                {
                    De(c2 + new Vector3(-.16f, .12f, -.75f), c2, 38f, "tras");
                    if (nome.Contains("dia_apagado") || nome.Contains("noite_baixo") || nome.Contains("dia_ligado"))
                    {
                        De(c1 + new Vector3(.04f, .02f, .42f), c1, 34f, "farolmacro");
                        De(c2 + new Vector3(-.04f, .05f, -.40f), c2, 34f, "lantmacro");
                    }
                    if (nome.Contains("seta") || nome.Contains("dia_apagado"))
                    {
                        var s = cj.Where(x => x.l.nome == "seta_fd").Select(x => x.l.centro).DefaultIfEmpty(Vector3.zero).First();
                        if (s != Vector3.zero) De(s + new Vector3(.03f, .03f, .22f), s, 30f, "setamacro");
                        s = cj.Where(x => x.l.nome == "seta_td").Select(x => x.l.centro).DefaultIfEmpty(Vector3.zero).First();
                        if (s != Vector3.zero) De(s + new Vector3(.03f, .03f, -.22f), s, 30f, "setatrasmacro");
                    }
                }
            }
            else if (tipo == "longe")
            {
                var p = m.transform.position; var f = Vector3.ProjectOnPlane(m.transform.forward, Vector3.up).normalized; var d = Vector3.Cross(Vector3.up, f);
                De(p - f * 4.2f + Vector3.up * 2.1f + d * .5f, p + f * 12f + Vector3.up * .4f, 58f, "facho", false);
                De(p + f * 7f + d * 4.5f + Vector3.up * 1.3f, p + f * 1.5f + Vector3.up * .7f, 50f, "lado", false);
            }
            else if (tipo == "longetras") { var p = m.transform.position; var f = Vector3.ProjectOnPlane(m.transform.forward, Vector3.up).normalized; var d = Vector3.Cross(Vector3.up, f); De(p - f * 4f + Vector3.up * 1.2f - d * 1.2f, p + Vector3.up * .7f, 40f, "longetras", false); }
            // o material de cada lente tem de ter recebido o estado atual (já fotografada = visível)
            if (tipo == "perto")
                foreach (var (l, r) in cj)
                {
                    var vb = r.sharedMaterial.GetVector("_KxB"); bool frente = l.sentido > 0;
                    var va = r.sharedMaterial.GetVector("_KxA"); bool certo = r.enabled && (frente ? !l.nome.StartsWith("farol") || Mathf.Abs(va.x - luz.CanaisFarol.x) < .06f && Mathf.Abs(va.z - luz.CanaisFarol.z) < .06f : Mathf.Abs(vb.x - luz.CanaisTras.x) < .06f && Mathf.Abs(vb.y - luz.CanaisTras.y) < .06f);
                    if (!certo) { falhas++; rel.AppendLine($"   FALHOU lente {r.name}: ligada={r.enabled} visível={r.isVisible} _KxB={vb:F2} tris={l.tris} {luz.Depurar(l)}"); }
                }
            cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov; cam.nearClipPlane = near;
            if (tipo == "jogo") Foto(nome + "_jogo");
        }

        static void Foto(string nome)
        {
            cam.Render();
            var ldr = RenderTexture.GetTemporary(Largura, Altura, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(rt, ldr);
            var prev = RenderTexture.active; RenderTexture.active = ldr;
            var tex = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0); tex.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(ldr);
            File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), tex.EncodeToJPG(92));
            Object.DestroyImmediate(tex);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f; KxMotoEletronica.LampejoTela = false;
            try { if (cam != null) cam.targetTexture = null; if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); } } catch (Exception) { }
            rel.AppendLine(falhas == 0 ? "RESULTADO: todas as conferências passaram" : $"RESULTADO: {falhas} falha(s)");
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxTesteIluminacao]\n" + rel);
            SessionState.SetInt(ChaveFim, codigo);
            EditorApplication.playModeStateChanged += AoMudarPlay;
            EditorApplication.ExitPlaymode();
        }
        static void AoMudarPlay(PlayModeStateChange e) { if (e == PlayModeStateChange.EnteredEditMode) Encerrar(); }
        static void Encerrar()
        {
            int codigo = SessionState.GetInt(ChaveFim, -1);
            if (codigo < 0) return;
            SessionState.EraseInt(ChaveFim);
            EditorApplication.playModeStateChanged -= AoMudarPlay;
            KxFotoPrimeiraPessoa.DevolverPrefs(ArquivoPrefs());
            EditorApplication.Exit(codigo);
        }
    }
}
