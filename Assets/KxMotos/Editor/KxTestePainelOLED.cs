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
    /// Teste do painel OLED com o JOGO rodando no mapa Projeto Grau 2, moto por moto:
    /// marcha lenta → desligar → ligar (autoteste) → acelerar trocando marchas → frear forte (ABS) → corte de giro
    /// (embreagem puxada) → grau → terceira pessoa → noite → sol a pino → gráficos no mínimo.
    /// Em cada etapa: foto do ponto de vista do piloto, foto de perto da tela e conferência numérica — o que o
    /// material da tela recebeu (_Kx0.._Kx8) contra o estado da física (velocidade, giro, marcha, ignição, corte, ABS).
    ///
    /// Uso (cópia de QA em batchmode, nunca no projeto aberto):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTestePainelOLED.Batch [-kxMotos 5,8] -logFile &lt;log&gt;
    /// Saída: Logs/Visual/painel_oled/teste/ (fotos, relatorio.txt, serie.csv).
    /// </summary>
    [InitializeOnLoad]
    public static class KxTestePainelOLED
    {
        const string Chave = "kx.painel.oled.teste", ChaveFim = "kx.painel.oled.teste.fim";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1920, Altura = 1080;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };

        static string saida;
        static int motoIdx, ultimoQuadro = -1, espera, etapa = -2, falhas, acaoFeita = -9;
        static float t0;
        static RenderTexture rt;
        static Camera cam;
        static ChaseCamera chase;
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder(), serie = new StringBuilder();
        static readonly HashSet<int> marchasVistas = new HashSet<int>();
        static bool viuCorte, viuAbs, viuTc, viuAutoteste, viuApagado;

        static KxTestePainelOLED()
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
            PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_teste_oled.txt");
        static void Args()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-kxMotos");
            if (i >= 0 && i + 1 < a.Length) motos = a[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                if (++espera < 90 && motoIdx == 0 && etapa == -2) return;
                if (motoIdx >= motos.Length) { Finalizar(falhas > 0 ? 2 : 0); return; }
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
            Args();
            saida = Path.GetFullPath("Logs/Visual/painel_oled/teste");
            Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main;
            chase = cam.GetComponent<ChaseCamera>();
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "TestePainelOLED" };
            cam.targetTexture = rt;
            pontoMoto = KxGame.Instance.LocalMoto.transform.position; rumoMoto = KxGame.Instance.LocalMoto.transform.forward;
            string poses = "Logs/Visual/pontos_camera.txt";
            if (File.Exists(poses))
                foreach (var l in File.ReadAllLines(poses))
                    if (l.StartsWith("_moto;", StringComparison.Ordinal))
                    {
                        var v = l.Split(';').Skip(1).Take(6).Select(x => float.Parse(x, inv)).ToArray();
                        pontoMoto = new Vector3(v[0], v[1], v[2]); rumoMoto = new Vector3(v[3], v[4], v[5]);
                    }
            KxCicloDia.HoraFixa = 15.5f;
            rel.AppendLine($"Teste do painel OLED — {DateTime.Now:yyyy-MM-dd HH:mm} — Ultra, {Largura}x{Altura}");
            serie.AppendLine("moto;etapa;t;kmh;kmh_painel;rpm;rpm_painel;marcha;marcha_painel;ligado;energia;tLiga;corte;corte_painel;abs_fisica;abs_painel;tc_razao;tc_painel;temp;comb;grau");
        }

        static void Entrada(MotoController m, string prop, float v) =>
            typeof(MotoInput).GetField($"<{prop}>k__BackingField", Privado).SetValue(m.input, v);
        static void Pedido(MotoController m, string campo) => typeof(MotoInput).GetField(campo, Privado)?.SetValue(m.input, true);
        static void Definir(object o, string campo, float v) { var f = o.GetType().GetField(campo, Privado | BindingFlags.Public); if (f != null) f.SetValue(o, v); }

        static readonly string[] Etapas = { "1_marcha_lenta", "2_desligado", "3_partida_autoteste", "4_pronto", "5_acelerando", "6_frenagem_abs", "7_corte_giro", "8_grau", "9_terceira_pessoa", "10_noite", "11_sol", "12_grafico_baixo" };

        static void Passo()
        {
            int alvo = motos[motoIdx];
            var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo)
            {
                if (etapa != -1) { g.TrocarMoto(alvo); etapa = -1; t0 = Time.time; }
                if (Time.time - t0 > 20f) { rel.AppendLine($"{alvo}: não trocou"); falhas++; motoIdx++; etapa = -2; }
                return;
            }
            var m = g.LocalMoto;
            if (etapa < 0)
            {
                Preparar(m);
                etapa = 0; t0 = Time.time; acaoFeita = -9;
                marchasVistas.Clear(); viuCorte = viuAbs = viuTc = viuAutoteste = viuApagado = false;
                return;
            }
            float t = Time.time - t0;
            foreach (var c in new[] { "orbitYaw", "orbitPitch", "pendYaw", "pendPitch" }) Definir(chase, c, 0f);
            float rumo = Vector3.SignedAngle(rumoMoto, Vector3.ProjectOnPlane(m.transform.forward, Vector3.up), Vector3.up);
            float th = 0f, br = 0f, cl = 0f;
            switch (etapa)
            {
                case 0: break;                                              // marcha lenta, parada
                case 1: if (acaoFeita != 1) { m.DesligarMotor(); acaoFeita = 1; } break;   // desligado
                case 2: if (acaoFeita != 2) { m.LigarMotor(); acaoFeita = 2; } break;      // autoteste
                case 3: break;
                case 4:                                                    // acelera trocando marchas
                    th = 1f;
                    if (m.Rpm > m.RedlineRpm * .86f && !m.TrocandoMarcha) Pedido(m, "upReq");
                    break;
                case 5: br = 1f; break;                                    // freada forte
                case 6: th = 1f; cl = 1f; break;                           // embreagem puxada, acelerador no fim: corte
                case 7:                                                    // grau
                    th = m.SpeedKmh < 30f ? .7f : .35f;
                    if (t > 2.2f) { Definir(m, "wheelie", 28f); Definir(m, "wheelieVel", 0f); }
                    break;
                default: th = m.SpeedKmh < 20f ? .3f : 0f; br = m.SpeedKmh > 25f ? .3f : 0f; break;
            }
            Entrada(m, "Throttle", th); Entrada(m, "Brake", br); Entrada(m, "Clutch", cl);
            Entrada(m, "Steer", Mathf.Clamp(-.04f * rumo, -.4f, .4f));
            Registrar(m, alvo, t);

            float[] dur = { 2.5f, 1.6f, 1.0f, 2.2f, 4.5f, 1.0f, 2.0f, 2.9f, 1.2f, 1.6f, 1.6f, 1.6f };
            if (t < dur[etapa]) return;
            string nome = $"moto{alvo:00}_{Etapas[etapa]}";
            var pv = m.GetComponent<KxPainelOLED>();
            rel.AppendLine($"{nome}: {m.SpeedKmh:0} km/h, {m.Rpm:0} rpm, marcha {m.GearLabel}, ligado={m.EngineOn} — {(pv != null ? pv.Estado() : "SEM PAINEL")}");
            if (pv == null) falhas++;
            if (etapa == 0) NaFrente(m);
            if (etapa == 8) { while (chase.FirstPerson) chase.CycleView(); FotoTela(m, nome + "_perto"); Foto(nome); while (!chase.FirstPerson) chase.CycleView(); }
            else { Foto(nome); FotoPiloto(m, nome + "_piloto"); FotoTela(m, nome + "_perto"); }

            etapa++; t0 = Time.time;
            if (etapa == 7) m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
            if (etapa == 8) m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
            if (etapa == 9) KxCicloDia.HoraFixa = 23f;
            if (etapa == 10) KxCicloDia.HoraFixa = 12.5f;
            if (etapa == 11) Gfx.ApplyPreset(0);
            if (etapa >= Etapas.Length || m.Fallen)
            {
                Gfx.ApplyPreset(3); KxCicloDia.HoraFixa = 15.5f;
                Conferir(alvo);
                motoIdx++; etapa = -2;
            }
        }

        static void Preparar(MotoController m)
        {
            m.GetComponent<Rigidbody>().isKinematic = false;
            if (m.Tanque != null) m.Tanque.litros = m.Tanque.capacidade * .7f;
            m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
            m.input.enabled = false;
            Rider.Instance?.ForceRide();
            while (!chase.FirstPerson) chase.CycleView();
        }

        static void Registrar(MotoController m, int alvo, float t)
        {
            var pv = m.GetComponent<KxPainelOLED>();
            var r = pv != null ? pv.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(x => x.name.StartsWith("KxOLED")) : null;
            if (r == null) return;
            var mat = r.sharedMaterial;
            Vector4 k0 = mat.GetVector("_Kx0"), k1 = mat.GetVector("_Kx1"), k2 = mat.GetVector("_Kx2"), k3 = mat.GetVector("_Kx3"), k4 = mat.GetVector("_Kx4"), k5 = mat.GetVector("_Kx5");
            int marchaF = m.ForwardSpeed < -.2f ? -1 : m.Automatica ? -2 : m.Neutral ? 0 : m.Gear;
            if (marchaF > 0) marchasVistas.Add(marchaF);
            if (k4.y > .5f) viuCorte = true;
            if (k3.w > .5f && m.SpeedKmh > 6f) viuAbs = true;
            if (k4.x > .05f) viuTc = true;
            if (k2.w >= 0f && k2.w < 2f && k2.z > .5f) viuAutoteste = true;
            if (k2.z < .02f) viuApagado = true;
            serie.AppendLine(string.Join(";", alvo, etapa, F(t), F(m.SpeedKmh), F(k0.x), F(m.Rpm), F(k0.y), marchaF, F(k0.w), m.EngineOn ? 1 : 0, F(k2.z), F(k2.w),
                m.CorteInjecao ? 1 : 0, F(k4.y), m.AbsAtuando ? 1 : 0, F(k3.w), F(m.RazaoTracao), F(k4.x), F(k1.y), F(k1.x), F(k5.y)));
        }

        static void Conferir(int alvo)
        {
            // conferência funcional: o painel recebeu os eventos que a física produziu nesta moto?
            string Ok(bool b) => b ? "ok" : "NÃO";
            var marchas = string.Join(",", marchasVistas.OrderBy(x => x));
            rel.AppendLine($"  conferência moto{alvo:00}: marchas vistas [{marchas}] {Ok(marchasVistas.Count >= 2)} | autoteste {Ok(viuAutoteste)} | apagou desligada {Ok(viuApagado)} | corte de giro {Ok(viuCorte)} | ABS na freada {(viuAbs ? "atuou" : "não atuou")} | controle de tração {(viuTc ? "atuou" : "não atuou")}");
            if (marchasVistas.Count < 2 || !viuAutoteste || !viuApagado || !viuCorte) falhas++;
        }

        // peças do modelo na frente de alguma tela (elas cobririam o display)
        static void NaFrente(MotoController m)
        {
            foreach (var tela in Telas(m))
            {
                var mesh = tela.GetComponent<MeshFilter>().sharedMesh;
                Vector3 n = tela.transform.TransformDirection(mesh.normals[0]).normalized, c = tela.bounds.center;
                var b = tela.bounds; b.Expand(.004f);
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    if (r == tela || !r.enabled || r.name.StartsWith("KxOLED") || (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform))) continue;
                    if (!r.bounds.Intersects(b)) continue;
                    float frente = Vector3.Dot(r.bounds.center - c, n);
                    if (frente > .0006f && r.bounds.size.magnitude < .4f)
                        rel.AppendLine($"  na frente de {tela.name}: {r.name} ({(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}, fila {(r.sharedMaterial != null ? r.sharedMaterial.renderQueue : 0)}) {frente * 1000f:0.0} mm, tamanho {r.bounds.size * 1000f:F0} mm");
                }
            }
        }

        static string F(float v) => v.ToString("0.##", inv);

        // ------------------------------------------------------------------ fotos
        static IEnumerable<MeshRenderer> Telas(MotoController m) => m.GetComponentsInChildren<MeshRenderer>().Where(x => x.name.StartsWith("KxOLED"));

        static void FotoPiloto(MotoController m, string nome)
        {
            var telas = Telas(m).ToList(); if (telas.Count == 0) return;
            var b = telas[0].bounds; foreach (var x in telas) b.Encapsulate(x.bounds);
            var rot = cam.transform.rotation; float fov = cam.fieldOfView;
            cam.transform.rotation = Quaternion.LookRotation(b.center - cam.transform.position, cam.transform.up);
            float dist = Vector3.Distance(cam.transform.position, b.center);
            cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(b.extents.magnitude * 1.25f / dist) * Mathf.Rad2Deg, 8f, 40f);
            Foto(nome);
            cam.transform.rotation = rot; cam.fieldOfView = fov;
        }

        static void FotoTela(MotoController m, string nome)
        {
            var telas = Telas(m).ToList(); if (telas.Count == 0) return;
            var r = telas.OrderByDescending(x => x.bounds.size.sqrMagnitude).First();
            var mf = r.GetComponent<MeshFilter>(); var malha = mf.sharedMesh;
            var b = telas[0].bounds; foreach (var x in telas) b.Encapsulate(x.bounds);
            Vector3 n = r.transform.TransformDirection(malha.normals[0]).normalized;
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView, near = cam.nearClipPlane;
            float dist = .4f;
            // levemente de cima (como o piloto vê), olhando o centro das telas
            Vector3 olho = b.center + (n * .92f + lp.up * .25f).normalized * dist;
            cam.transform.SetPositionAndRotation(olho, Quaternion.LookRotation(b.center - olho, Vector3.ProjectOnPlane(lp.up, n)));
            cam.nearClipPlane = .02f;
            cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(b.extents.magnitude * 1.15f / dist) * Mathf.Rad2Deg, 8f, 60f);
            Foto(nome);
            cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov; cam.nearClipPlane = near;
        }

        static void Foto(string nome)
        {
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(Largura, Altura, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Largura, Altura), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), tex.EncodeToJPG(90));
            Object.DestroyImmediate(tex);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f;
            try { if (cam != null) cam.targetTexture = null; if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); } } catch (Exception) { }
            rel.AppendLine(falhas == 0 ? "RESULTADO: todas as conferências passaram" : $"RESULTADO: {falhas} falha(s)");
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "serie.csv"), serie.ToString()); } catch (IOException) { }
            Debug.Log("[KxTestePainelOLED]\n" + rel);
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
