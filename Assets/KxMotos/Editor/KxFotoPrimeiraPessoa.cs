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
    /// Fotos da câmera em primeira pessoa ("no peito") com o JOGO rodando no mapa Projeto Grau 2, em cada moto ativa:
    /// parada, em reta a ~50 km/h, em curva (inclinada) e empinando (grau forçado a 28°). Serve para conferir que o
    /// tanque, o painel, os braços e as mãos aparecem e que o tronco do piloto não entra na imagem.
    /// Também grava, a cada quadro, a distância da câmera ao osso do peito (o ponto precisa andar junto com o tronco).
    ///
    /// Uso (cópia de QA, nunca no projeto aberto do usuário):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxFotoPrimeiraPessoa.Batch
    ///             [-kxTag nome] [-kxMotos 0,3,4] -logFile &lt;log&gt;
    /// Saída: Logs/Visual/primeira_pessoa/&lt;tag&gt;/*.png e relatorio.txt.
    /// PlayerPrefs (divididos com o projeto do usuário): guarda moto, mapa, combustível, desgaste da rabeta e todas as
    /// opções de gráfico antes do Play e devolve DEPOIS de sair do Play (o jogo grava o combustível ao fechar).
    /// </summary>
    [InitializeOnLoad]
    public static class KxFotoPrimeiraPessoa
    {
        const string Chave = "kx.fotos.primeirapessoa";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1920, Altura = 1080;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8 };

        static string saida, tag;
        static int motoIdx, ultimoQuadro = -1, espera;
        static float t0;
        static int etapa;
        static RenderTexture rt;
        static Camera cam;
        static ChaseCamera chase;
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder();
        static float distMin, distMax;

        const string ChaveFim = "kx.fotos.primeirapessoa.fim";

        static KxFotoPrimeiraPessoa()
        {
            // depois de sair do Play (com recarga de domínio): devolve os PlayerPrefs e fecha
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
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            PlayerPrefs.SetInt("kx_moto", Motos()[0]);
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static int[] Motos()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-kxMotos");
            if (i >= 0 && i + 1 < args.Length) motos = args[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
            return motos;
        }

        // ------------------------------------------------------------------ PlayerPrefs (divididos com o projeto)
        static IEnumerable<string> ChavesPrefs()
        {
            yield return "kx_moto"; yield return "kx_mapa"; yield return "kx_gfx_versao"; yield return "kx_gfx_res";
            for (int k = 0; k < 12; k++) { yield return "kx_combustivel_" + k; yield return "kx_rabeta_gasta_" + k; }
            foreach (var k in new[] { "mode", "vsync", "fps", "showfps", "scale", "aa", "msaa", "hdr", "fov", "shadows", "sdist", "cascades", "softshadows",
                                       "lights", "tex", "aniso", "lod", "view", "fog", "refl", "post", "bloom", "tone", "bright", "contrast", "sat", "temp",
                                       "vig", "mblur", "dof", "grain", "chroma" })
                yield return "kx_gfx_" + k;
        }

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_primeira_pessoa.txt");

        static void GuardarPrefs()
        {
            var linhas = new List<string>();
            foreach (var k in ChavesPrefs())
            {
                if (!PlayerPrefs.HasKey(k)) { linhas.Add("x|" + k + "|"); continue; }
                string s = PlayerPrefs.GetString(k, "\u0001");
                if (s != "\u0001" && s.Length > 0) { linhas.Add("s|" + k + "|" + s); continue; }
                float f = PlayerPrefs.GetFloat(k, float.NaN);
                if (!float.IsNaN(f)) { linhas.Add("f|" + k + "|" + f.ToString("R", inv)); continue; }
                linhas.Add("i|" + k + "|" + PlayerPrefs.GetInt(k, 0));
            }
            File.WriteAllText(ArquivoPrefs(), string.Join("\n", linhas));
        }

        static void DevolverPrefs()
        {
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

        // ------------------------------------------------------------------ laço
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                if (++espera < 90 && motoIdx == 0 && etapa == 0) return;   // mapa assenta
                if (motoIdx >= motos.Length) { Finalizar(0); return; }
                Passo();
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
            int j = Array.IndexOf(args, "-kxTag");
            tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
            Motos();
            saida = Path.GetFullPath(Path.Combine("Logs/Visual/primeira_pessoa", tag));
            Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main;
            chase = cam.GetComponent<ChaseCamera>();
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "FotoPrimeiraPessoa" };
            cam.targetTexture = rt;
            // mesmo ponto de rua das fotos do visual (Logs/Visual/pontos_camera.txt)
            pontoMoto = KxGame.Instance.LocalMoto.transform.position; rumoMoto = KxGame.Instance.LocalMoto.transform.forward;
            string poses = "Logs/Visual/pontos_camera.txt";
            if (File.Exists(poses))
                foreach (var l in File.ReadAllLines(poses))
                    if (l.StartsWith("_moto;", StringComparison.Ordinal))
                    {
                        var v = l.Split(';').Skip(1).Take(6).Select(x => float.Parse(x, inv)).ToArray();
                        pontoMoto = new Vector3(v[0], v[1], v[2]); rumoMoto = new Vector3(v[3], v[4], v[5]);
                    }
            rel.AppendLine($"[{tag}] {DateTime.Now:yyyy-MM-dd HH:mm} — primeira pessoa no peito, {Largura}x{Altura}, Ultra");
            rel.AppendLine("moto;etapa;kmh;inclinacao;grau;dist_cam_peito_min_cm;dist_cam_peito_max_cm;estado");
        }

        static void Entrada(MotoController m, string prop, float v) =>
            typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado).SetValue(m.input, v);

        static void Definir(object o, string campo, float v)
        {
            var f = o.GetType().GetField(campo, Privado | BindingFlags.Public);
            if (f != null) f.SetValue(o, v);
        }

        static void Passo()
        {
            int alvo = motos[motoIdx];
            var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo)
            {
                if (etapa != -1) { g.TrocarMoto(alvo); etapa = -1; t0 = Time.time; }
                if (Time.time - t0 > 20f) { rel.AppendLine($"{alvo};não trocou"); motoIdx++; etapa = 0; }
                return;
            }
            var m = g.LocalMoto;
            var rb = m.GetComponent<Rigidbody>();
            if (etapa <= 0)
            {
                rb.isKinematic = false;
                if (m.Tanque != null) m.Tanque.litros = m.Tanque.capacidade;
                m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
                m.input.enabled = false;
                Rider.Instance?.ForceRide();
                while (!chase.FirstPerson) chase.CycleView();
                etapa = 1; t0 = Time.time; distMin = float.MaxValue; distMax = 0f;
                return;
            }
            float t = Time.time - t0;
            // o editor em lote manda um movimento de mouse no início: o olhar livre fica zerado nas fotos
            foreach (var c in new[] { "orbitYaw", "orbitPitch", "pendYaw", "pendPitch" }) Definir(chase, c, 0f);
            float kmh = m.SpeedKmh;
            float rumo = Vector3.SignedAngle(rumoMoto, Vector3.ProjectOnPlane(m.transform.forward, Vector3.up), Vector3.up);
            // piloto automático simples
            float alvoKmh = etapa == 1 ? 0f : etapa == 4 ? 30f : 50f;
            float erro = alvoKmh - kmh;
            Entrada(m, "Throttle", alvoKmh <= 0f ? 0f : Mathf.Clamp01(.25f + erro * .12f));
            Entrada(m, "Brake", alvoKmh <= 0f ? 1f : erro < -6f ? Mathf.Clamp01(-erro * .05f) : 0f);
            Entrada(m, "Steer", etapa == 3 ? (t < 1.2f ? -.22f : .1f) : Mathf.Clamp(-.04f * rumo, -.4f, .4f));
            if (etapa == 4 && t > 2.2f) { Definir(m, "wheelie", 28f); Definir(m, "wheelieVel", 0f); }

            // a câmera precisa andar junto com o peito (distância quase constante)
            var head = Rider.Instance != null ? Rider.Instance.Head : null;
            var peito = head != null && head.parent != null ? head.parent.parent : null;
            if (peito != null && chase.FirstPerson && t > .5f)
            {
                float d = Vector3.Distance(cam.transform.position, peito.position) * 100f;
                distMin = Mathf.Min(distMin, d); distMax = Mathf.Max(distMax, d);
            }

            float[] duracao = { 0f, 2.5f, 4f, 1.1f, 2.8f };
            string[] nomes = { "", "a_parado", "b_reta", "c_curva", "d_grau" };
            if (t < duracao[etapa]) return;
            string nome = $"moto{alvo:00}_{nomes[etapa]}";
            Foto(nome);
            if (etapa == 1) FotoLado(m, $"moto{alvo:00}_lado");
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            float lean = Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(lp.up, lp.forward), lp.forward);
            rel.AppendLine(string.Join(";", alvo, nomes[etapa], kmh.ToString("0", inv), lean.ToString("0", inv), m.Wheelie.ToString("0", inv),
                distMin.ToString("0.0", inv), distMax.ToString("0.0", inv), chase.FirstPerson ? (m.Crashed ? "caiu" : "ok") : "sem primeira pessoa"));
            distMin = float.MaxValue; distMax = 0f;
            etapa++; t0 = Time.time;
            if (etapa == 4) m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));   // grau de novo no ponto inicial
            if (etapa > 4 || m.Crashed || m.Fallen) { motoIdx++; etapa = 0; }
        }

        // vista de lado com uma bolinha no ponto da câmera em primeira pessoa (conferência)
        static void FotoLado(MotoController m, string nome)
        {
            var bola = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bola.GetComponent<Collider>());
            bola.transform.position = cam.transform.position; bola.transform.localScale = Vector3.one * .06f;
            var seta = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(seta.GetComponent<Collider>());
            seta.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * .25f, cam.transform.rotation);
            seta.transform.localScale = new Vector3(.01f, .01f, .5f);
            var go = new GameObject("FotoLado"); var c = go.AddComponent<Camera>();
            c.CopyFrom(cam); c.targetTexture = rt; c.fieldOfView = 30f; c.nearClipPlane = .05f;
            var centro = m.transform.position + Vector3.up * .9f;
            go.transform.position = centro + m.transform.right * 4.5f + Vector3.up * .3f;
            go.transform.LookAt(centro);
            c.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); Object.DestroyImmediate(go); Object.DestroyImmediate(bola); Object.DestroyImmediate(seta);
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            rel.AppendLine($"{nome};lp={lp.name} escala={lp.lossyScale} rotRel={(Quaternion.Inverse(m.transform.rotation) * lp.rotation).eulerAngles} camLocalMoto={m.transform.InverseTransformPoint(cam.transform.position)} cabecaLocal={(Rider.Instance != null && Rider.Instance.Head != null ? m.transform.InverseTransformPoint(Rider.Instance.Head.position).ToString() : "-")}");
        }

        static void Foto(string nome)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try { if (cam != null) cam.targetTexture = null; if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); } } catch (Exception) { }
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxPrimeiraPessoa]\n" + rel);
            // sai do Play primeiro: o jogo grava combustível e opções ao fechar, e isso não pode ficar por cima
            SessionState.SetInt(ChaveFim, codigo);
            EditorApplication.playModeStateChanged += AoMudarPlay;
            EditorApplication.ExitPlaymode();
        }

        static void AoMudarPlay(PlayModeStateChange e)
        {
            if (e == PlayModeStateChange.EnteredEditMode) Encerrar();
        }

        static void Encerrar()
        {
            int codigo = SessionState.GetInt(ChaveFim, -1);
            if (codigo < 0) return;
            SessionState.EraseInt(ChaveFim);
            EditorApplication.playModeStateChanged -= AoMudarPlay;
            DevolverPrefs();
            EditorApplication.Exit(codigo);
        }
    }
}
