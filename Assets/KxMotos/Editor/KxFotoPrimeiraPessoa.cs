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
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };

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
            for (int k = 0; k < 12; k++) { yield return "kx_combustivel_" + k; yield return "kx_rabeta_gasta_" + k; yield return "kx_odo_" + k; yield return "kx_modo_" + k; }
            foreach (var k in new[] { "mode", "vsync", "fps", "showfps", "scale", "aa", "msaa", "hdr", "fov", "shadows", "sdist", "cascades", "softshadows",
                                       "lights", "tex", "aniso", "lod", "view", "fog", "refl", "post", "bloom", "tone", "bright", "contrast", "sat", "temp",
                                       "vig", "mblur", "dof", "grain", "chroma" })
                yield return "kx_gfx_" + k;
        }

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_primeira_pessoa.txt");

        static void GuardarPrefs() => GuardarPrefs(ArquivoPrefs());

        /// <summary>Guarda os PlayerPrefs que o jogo mexe (divididos com o projeto do usuário) num arquivo.</summary>
        internal static void GuardarPrefs(string arquivo)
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
            File.WriteAllText(arquivo, string.Join("\n", linhas));
        }

        static void DevolverPrefs() => DevolverPrefs(ArquivoPrefs());

        internal static void DevolverPrefs(string arq)
        {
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
            float alvoKmh = etapa == 1 ? 0f : etapa >= 4 ? 30f : 50f;
            float erro = alvoKmh - kmh;
            Entrada(m, "Throttle", alvoKmh <= 0f ? 0f : Mathf.Clamp01(.25f + erro * .12f));
            Entrada(m, "Brake", alvoKmh <= 0f ? 1f : erro < -6f ? Mathf.Clamp01(-erro * .05f) : 0f);
            Entrada(m, "Steer", etapa == 3 ? (t < 1.2f ? -.22f : .1f) : Mathf.Clamp(-.04f * rumo, -.4f, .4f));
            if (etapa == 4 && t > 2.2f) { Definir(m, "wheelie", 28f); Definir(m, "wheelieVel", 0f); }
            if (etapa == 5 && t > 2.2f) { Definir(m, "wheelie", Mathf.Lerp(28f, 100f, (t - 2.2f) / .5f)); Definir(m, "wheelieVel", 0f); }   // grau alto (passa da vertical)

            // a câmera precisa andar junto com o peito (distância quase constante)
            var head = Rider.Instance != null ? Rider.Instance.Head : null;
            var peito = head != null && head.parent != null ? head.parent.parent : null;
            if (peito != null && chase.FirstPerson && t > .5f)
            {
                float d = Vector3.Distance(cam.transform.position, peito.position) * 100f;
                distMin = Mathf.Min(distMin, d); distMax = Mathf.Max(distMax, d);
            }

            float[] duracao = { 0f, 2.5f, 4f, 1.1f, 2.8f, 2.9f };
            string[] nomes = { "", "a_parado", "b_reta", "c_curva", "d_grau", "e_grau_alto" };
            if (t < duracao[etapa]) return;
            string nome = $"moto{alvo:00}_{nomes[etapa]}";
            Foto(nome);
            FotoPainel(alvo, nome + "_painel");
            if (etapa == 1 || etapa == 2 || etapa == 4) FotoMaos(m, nome);
            {
                var flex = typeof(Rider).GetField("flexaoDedosAnterior", Privado)?.GetValue(Rider.Instance) as Vector3[];
                var r0 = Rider.Instance;
                string Pol(string campo, string maoCampo)
                {
                    var pol = typeof(Rider).GetField(campo, Privado)?.GetValue(r0) as Transform[];
                    var mao = typeof(Rider).GetField(maoCampo, Privado)?.GetValue(r0) as Transform;
                    if (pol == null || mao == null || pol[0] == null) return "-";
                    // ângulo entre a direção do polegar (base -> ponta) e a palma/eixo da manopla, no espaço da mão
                    Vector3 dir = (pol[2].position - pol[0].position).normalized;
                    return $"dirMao={mao.InverseTransformDirection(dir):F2} base={pol[0].localEulerAngles:F0} meio={pol[1].localEulerAngles:F0} ponta={pol[2].localEulerAngles:F0}";
                }
                if (flex != null) rel.AppendLine($"polegar {nome}: esq={flex[4]:F1} dir={flex[9]:F1} | esq {Pol("thumbL", "handL")} | dir {Pol("thumbR", "handR")}");
            }
            var pv = m.GetComponent<KxPainelOLED>(); rel.AppendLine($"painel {nome}: {(pv != null ? pv.Estado() : "sem componente")}");
            if (etapa == 1) FotoLado(m, $"moto{alvo:00}_lado");
            if (etapa == 1) ListarPecas(m, $"moto{alvo:00}_pecas.csv");
            if (etapa == 1) SondarPainel(m, alvo);
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            float lean = Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(lp.up, lp.forward), lp.forward);
            rel.AppendLine(string.Join(";", alvo, nomes[etapa], kmh.ToString("0", inv), lean.ToString("0", inv), m.Wheelie.ToString("0", inv),
                distMin.ToString("0.0", inv), distMax.ToString("0.0", inv), chase.FirstPerson ? (m.Crashed ? "caiu" : "ok") : "sem primeira pessoa"));
            distMin = float.MaxValue; distMax = 0f;
            etapa++; t0 = Time.time;
            if (etapa == 4 || etapa == 5) m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));   // grau de novo no ponto inicial
            if (etapa > 5 || m.Crashed || m.Fallen) { motoIdx++; etapa = 0; }
        }

        // foto de perto do visor (mesmo ponto de vista, campo de visão fechado no pixel do painel)
        static readonly Dictionary<int, Vector3> alvoPainel = new Dictionary<int, Vector3>();
        static void FotoPainel(int alvo, string nome)
        {
            if (!pixelsPainel.TryGetValue(alvo, out var pixels)) return;
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView;
            var moto = KxGame.Instance.LocalMoto; Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;
            // o ponto do visor é marcado na moto parada e seguido nas outras etapas (curva, grau)
            if (etapa == 1 || !alvoPainel.ContainsKey(alvo))
            {
                var px = pixels.Length > 1 ? (pixels[0] + pixels[1]) * .5f : pixels[0];
                var ray = cam.ScreenPointToRay(new Vector3(px.x, Altura - px.y, 0f));
                alvoPainel[alvo] = lp.InverseTransformPoint(ray.GetPoint(.7f));
            }
            cam.transform.rotation = Quaternion.LookRotation(lp.TransformPoint(alvoPainel[alvo]) - pos, cam.transform.up);
            cam.fieldOfView = alvo == 0 || alvo == 7 ? 22f : 15f;
            Foto(nome);
            cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov;
        }

        // mãos de perto: da câmera em primeira pessoa (zoom no polegar) e de fora, ao lado de cada mão
        static void FotoMaos(MotoController m, string nome)
        {
            var r = Rider.Instance; if (r == null) return;
            // a moto some só durante as fotos de fora (punhos e carenagem tapam o polegar)
            var daMoto = m.GetComponentsInChildren<Renderer>().Where(x => !x.transform.IsChildOf(r.transform) && x.enabled).ToList();
            foreach (var (lado, sufixo) in new[] { (-1, "esq"), (1, "dir") })
            {
                var mao = typeof(Rider).GetField(lado < 0 ? "handL" : "handR", Privado)?.GetValue(r) as Transform;
                var pol = typeof(Rider).GetField(lado < 0 ? "thumbL" : "thumbR", Privado)?.GetValue(r) as Transform[];
                if (mao == null) continue;
                Vector3 alvo = pol != null && pol.Length > 1 && pol[1] != null ? (mao.position + pol[1].position) * .5f : mao.position;
                var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView;
                cam.transform.rotation = Quaternion.LookRotation(alvo - pos, cam.transform.up); cam.fieldOfView = 14f;
                Foto($"{nome}_mao_{sufixo}_pp");
                // de fora: pela frente da mão (olhando para trás) e por baixo/de lado (onde fica o polegar)
                var f = m.transform.forward; var d = m.transform.right * lado; var u = Vector3.up;
                foreach (var x in daMoto) x.enabled = false;
                cam.transform.position = alvo + f * .26f + d * .08f + u * .03f;
                cam.transform.rotation = Quaternion.LookRotation(alvo - cam.transform.position, u); cam.fieldOfView = 38f;
                Foto($"{nome}_mao_{sufixo}_frente");
                cam.transform.position = alvo - d * .05f - u * .16f + f * .14f;
                cam.transform.rotation = Quaternion.LookRotation(alvo - cam.transform.position, f); cam.fieldOfView = 42f;
                Foto($"{nome}_mao_{sufixo}_baixo");
                // do lado de dentro (do meio da moto para a mão): é onde o polegar aparece
                cam.transform.position = alvo - d * .2f - u * .03f + f * .07f;
                cam.transform.rotation = Quaternion.LookRotation(alvo - cam.transform.position, u); cam.fieldOfView = 40f;
                Foto($"{nome}_mao_{sufixo}_dentro");
                if (pol != null && pol.Length > 2 && pol[2] != null)
                {
                    // polegar visto de lado (perpendicular ao plano em que ele dobra) e de frente para a palma
                    var palmL = (Vector3)typeof(Rider).GetField(lado < 0 ? "palmLocalL" : "palmLocalR", Privado).GetValue(r);
                    Vector3 palma = mao.TransformDirection(palmL).normalized;
                    Vector3 dirP = (pol[2].position - pol[0].position).normalized;
                    Vector3 eixo = Vector3.Cross(dirP, palma).normalized;
                    Vector3 c = (pol[0].position + pol[2].position) * .5f;
                    if (Vector3.Dot(c + eixo * .1f - mao.position, eixo) < 0) eixo = -eixo;
                    cam.transform.position = c + eixo * .16f;
                    cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position, palma); cam.fieldOfView = 34f;
                    Foto($"{nome}_mao_{sufixo}_polegar_lado");
                    cam.transform.position = c + palma * .16f;
                    cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position, dirP); cam.fieldOfView = 34f;
                    Foto($"{nome}_mao_{sufixo}_polegar_palma");
                }
                foreach (var x in daMoto) x.enabled = true;
                cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov;
            }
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

        // lista as peças desenhadas da moto (renderer, submalha, material, textura e posição no LeanPivot)
        static void ListarPecas(MotoController m, string arquivo)
        {
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var sb = new StringBuilder("renderer;caminho;sub;material;shader;textura;tex_w;tex_h;cx;cy;cz;sx;sy;sz;emissao\n");
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                var c = lp.InverseTransformPoint(r.bounds.center); var s = r.bounds.size;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mt = mats[i];
                    Texture t = mt != null && mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : mt != null && mt.HasProperty("_MainTex") ? mt.GetTexture("_MainTex") : null;
                    string em = mt != null && mt.IsKeywordEnabled("_EMISSION") ? "sim" : "";
                    string caminho = AnimationUtility.CalculateTransformPath(r.transform, m.transform);
                    sb.AppendLine(string.Join(";", r.name, caminho, i, mt != null ? mt.name : "-", mt != null ? mt.shader.name : "-", t != null ? t.name : "-",
                        t != null ? t.width : 0, t != null ? t.height : 0, F(c.x), F(c.y), F(c.z), F(s.x), F(s.y), F(s.z), em));
                }
            }
            File.WriteAllText(Path.Combine(saida, arquivo), sb.ToString());
        }
        static string F(float v) => v.ToString("0.###", inv);

        // pixels (foto 1920×1080 da primeira pessoa, parado) no visor de cada moto
        static readonly Dictionary<int, Vector2[]> pixelsPainel = new Dictionary<int, Vector2[]>
        {
            { 0, new[] { new Vector2(910, 746), new Vector2(1014, 760) } },
            { 3, new[] { new Vector2(946, 631) } },
            { 4, new[] { new Vector2(960, 831) } },
            { 5, new[] { new Vector2(960, 696) } },
            { 6, new[] { new Vector2(953, 846) } },
            { 7, new[] { new Vector2(967, 617), new Vector2(967, 578) } },
            { 8, new[] { new Vector2(953, 810) } },
        };

        // raio da câmera até o visor: qual renderer, submalha, material, textura e coordenada de textura (conferência)
        static void SondarPainel(MotoController m, int alvo)
        {
            if (!pixelsPainel.TryGetValue(alvo, out var pixels)) return;
            var temporarios = new List<(MeshCollider col, Renderer r, Mesh mesh)>();
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                Mesh mesh = null;
                if (r is MeshRenderer) mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                else if (r is SkinnedMeshRenderer smr) { mesh = new Mesh(); smr.BakeMesh(mesh, true); }
                if (mesh == null) continue;
                var go = new GameObject("_sonda"); go.layer = 31;
                // fora da hierarquia da moto: um colisor filho entraria no corpo rígido dela
                go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); go.transform.localScale = r.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh;
                temporarios.Add((mc, r, mesh));
            }
            Physics.SyncTransforms();
            foreach (var px in pixels)
            {
                var ray = cam.ScreenPointToRay(new Vector3(px.x, Altura - px.y, 0f));
                string linha = $"sonda moto{alvo:00} px={px}: nada";
                // o primeiro acerto que não é vidro (os visores ficam atrás de um vidro transparente)
                var hits = Physics.RaycastAll(ray, 3f, 1 << 31, QueryTriggerInteraction.Collide).OrderBy(x => x.distance).ToList();
                RaycastHit h = default; bool achou = false;
                foreach (var hh in hits)
                {
                    var tt = temporarios.Find(x => x.col == hh.collider);
                    int st = SubDe(tt.mesh, hh.triangleIndex); var ms = tt.r.sharedMaterials;
                    var mm = st >= 0 && st < ms.Length ? ms[st] : null;
                    string nm = mm != null ? mm.name.ToLowerInvariant() : "";
                    if (mm != null && (mm.renderQueue >= 2500 || nm.Contains("glass") || nm.Contains("vidro") || nm.Contains("lente"))) continue;
                    h = hh; achou = true; break;
                }
                if (achou)
                {
                    var t = temporarios.Find(x => x.col == h.collider);
                    int sub = -1, tri = h.triangleIndex * 3, acc = 0;
                    for (int s = 0; s < t.mesh.subMeshCount; s++) { int n = (int)t.mesh.GetIndexCount(s); if (tri >= acc && tri < acc + n) { sub = s; break; } acc += n; }
                    var mats = t.r.sharedMaterials; var mt = sub >= 0 && sub < mats.Length ? mats[sub] : null;
                    var tex = mt != null && mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : null;
                    linha = $"sonda moto{alvo:00} px={px}: cor={(mt != null && mt.HasProperty("_BaseColor") ? mt.GetColor("_BaseColor").ToString() : "-")} emissao={(mt != null && mt.HasProperty("_EmissionColor") ? mt.GetColor("_EmissionColor").ToString() : "-")} renderer={AnimationUtility.CalculateTransformPath(t.r.transform, m.transform)} sub={sub} mat={mt?.name} tex={tex?.name} ({(tex != null ? AssetDatabase.GetAssetPath(tex) : "")}) uv={h.textureCoord.x:0.0000},{h.textureCoord.y:0.0000} dist={h.distance:0.000} normalLocal={t.r.transform.InverseTransformDirection(h.normal)}";
                    if (tex is Texture2D t2)
                    {
                        string dest = Path.Combine(saida, $"moto{alvo:00}_tex_{Limpo(tex.name)}.png");
                        if (!File.Exists(dest))
                        {
                            var rtt = RenderTexture.GetTemporary(t2.width, t2.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                            Graphics.Blit(t2, rtt);
                            var prev = RenderTexture.active; RenderTexture.active = rtt;
                            var c = new Texture2D(t2.width, t2.height, TextureFormat.RGB24, false); c.ReadPixels(new Rect(0, 0, t2.width, t2.height), 0, 0); c.Apply();
                            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rtt);
                            File.WriteAllBytes(dest, c.EncodeToPNG()); Object.DestroyImmediate(c);
                        }
                    }
                }
                rel.AppendLine(linha);
            }
            foreach (var t in temporarios) Object.DestroyImmediate(t.col.gameObject);
        }
        static int SubDe(Mesh mesh, int triangulo)
        {
            int tri = triangulo * 3, acc = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) { int n = (int)mesh.GetIndexCount(s); if (tri >= acc && tri < acc + n) return s; acc += n; }
            return -1;
        }
        static string Limpo(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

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
