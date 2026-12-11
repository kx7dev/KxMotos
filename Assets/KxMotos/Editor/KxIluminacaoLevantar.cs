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
    /// Levantamento dos conjuntos ópticos das motos com o JOGO rodando: lista TODAS as peças (renderer, submalha,
    /// material, textura, posição no LeanPivot), fotografa frente e traseira de perto (dia e noite) e gera um "mapa"
    /// em que cada peça candidata a luz (farol, seta, lanterna, lente, vidro, refletor) ganha uma cor única (legenda em
    /// csv). Serve para projetar a iluminação de cada moto em cima da geometria real.
    /// Uso (cópia de QA): -executeMethod KxMotos.EditorTools.KxIluminacaoLevantar.Batch [-kxMotos 5] [-kxSaida pasta]
    /// </summary>
    [InitializeOnLoad]
    public static class KxIluminacaoLevantar
    {
        const string Chave = "kx.luz.levantar", ChaveFim = "kx.luz.levantar.fim";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1600, Altura = 1000;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static string saida;
        static int motoIdx, ultimoQuadro = -1, espera, etapa = -2;
        static float t0;
        static RenderTexture rt;
        static Camera cam;
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly string[] Palavras = { "farol", "light", "lanter", "pisca", "seta", "led", "lamp", "lente", "lens", "glass", "vidro", "refle", "indic", "blink", "tail", "head", "stop", "brake", "mascara", "cromo", "chrome", "drl", "placa", "plate", "rgb", "smallspec", "fundo", "lights" };

        static KxIluminacaoLevantar()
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
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }
        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_luz.txt");
        static void Args()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-kxMotos");
            if (i >= 0 && i + 1 < a.Length) motos = a[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
            i = Array.IndexOf(a, "-kxSaida");
            saidaArg = i >= 0 && i + 1 < a.Length ? a[i + 1] : "Logs/Visual/iluminacao/levantamento";
        }
        static string saidaArg = "Logs/Visual/iluminacao/levantamento";

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                if (++espera < 90 && motoIdx == 0 && etapa == -2) return;
                if (motoIdx >= motos.Length) { Finalizar(0); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Iniciar()
        {
            Args();
            saida = Path.GetFullPath(saidaArg); Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3); QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main;
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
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
            rel.AppendLine($"Levantamento da iluminação — {DateTime.Now:yyyy-MM-dd HH:mm}");
        }

        static void Passo()
        {
            int alvo = motos[motoIdx];
            var g = KxGame.Instance;
            if (g.TrocandoMoto) return;
            if (KxGame.MotoAtual != alvo)
            {
                if (etapa != -1) { g.TrocarMoto(alvo); etapa = -1; t0 = Time.time; }
                if (Time.time - t0 > 20f) { rel.AppendLine($"{alvo}: não trocou"); motoIdx++; etapa = -2; }
                return;
            }
            var m = g.LocalMoto;
            if (etapa < 0)
            {
                m.GetComponent<Rigidbody>().isKinematic = false;
                m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
                m.input.enabled = false;
                Rider.Instance?.ForceRide();
                KxCicloDia.HoraFixa = 13f;
                etapa = 0; t0 = Time.time; return;
            }
            float t = Time.time - t0;
            if (etapa == 0 && t > 2.5f && Environment.GetCommandLineArgs().Contains("-kxIlhas"))
            { m.GetComponent<Rigidbody>().isKinematic = true; Ilhas(m, alvo); m.GetComponent<Rigidbody>().isKinematic = false; motoIdx++; etapa = -2; return; }
            if (etapa == 0 && t > 2.5f) { m.GetComponent<Rigidbody>().isKinematic = true; Listar(m, alvo); Fotos(m, alvo, "dia"); Mapa(m, alvo); KxCicloDia.HoraFixa = 22.5f; etapa = 1; t0 = Time.time; return; }
            if (etapa == 1 && t > 1.5f) { Fotos(m, alvo, "noite"); KxCicloDia.HoraFixa = 13f; m.GetComponent<Rigidbody>().isKinematic = false; motoIdx++; etapa = -2; }
        }

        static void Listar(MotoController m, int alvo)
        {
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var sb = new StringBuilder("renderer;caminho;sub;material;shader;textura;tex_w;tex_h;fila;cx;cy;cz;sx;sy;sz;emite;cor;emissao;tris\n");
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                var c = lp.InverseTransformPoint(r.bounds.center); var s = r.bounds.size;
                var mesh = r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mt = mats[i];
                    Texture tx = mt != null && mt.HasProperty("_BaseMap") ? mt.GetTexture("_BaseMap") : null;
                    string em = mt != null && mt.IsKeywordEnabled("_EMISSION") ? "sim" : "";
                    string cor = mt != null && mt.HasProperty("_BaseColor") ? ColorUtility.ToHtmlStringRGBA(mt.GetColor("_BaseColor")) : "";
                    string ec = mt != null && mt.HasProperty("_EmissionColor") ? mt.GetColor("_EmissionColor").ToString("F2") : "";
                    int tris = mesh != null && i < mesh.subMeshCount ? (int)mesh.GetIndexCount(i) / 3 : 0;
                    sb.AppendLine(string.Join(";", r.name, AnimationUtility.CalculateTransformPath(r.transform, m.transform), i, mt?.name, mt?.shader.name, tx?.name, tx?.width ?? 0, tx?.height ?? 0, mt?.renderQueue ?? 0,
                        F(c.x), F(c.y), F(c.z), F(s.x), F(s.y), F(s.z), em, cor, ec, tris) + (r.enabled ? "" : ";desligado"));
                }
            }
            File.WriteAllText(Path.Combine(saida, $"moto{alvo:00}_pecas.csv"), sb.ToString());
        }

        // ilhas de geometria (triângulos ligados) de cada material de luz: centro, tamanho, direção e o contorno
        // projetado em mm no espaço do LeanPivot (para escolher cada lente com precisão)
        static readonly string[] Luz = { "farol", "farois", "vidro", "glass", "lente", "pisca", "lanterna", "stoplight", "luzdefreio", "translucido", "fundo_farol", "rgbd40000", "placa", "lights", "chrome_m", "cromo" };
        static void Ilhas(MotoController m, int alvo)
        {
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var csv = new StringBuilder(); csv.AppendLine("ilha;renderer;caminho;sub;material;tris;cx;cy;cz;sx;sy;sz;nx;ny;nz;ligado");
            var tri = new StringBuilder();
            int ilha = 0;
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                Mesh mesh = null; Matrix4x4 mundo;
                if (r is MeshRenderer) { mesh = r.GetComponent<MeshFilter>()?.sharedMesh; mundo = r.transform.localToWorldMatrix; }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null) { mesh = new Mesh(); smr.BakeMesh(mesh, true); mundo = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale); }
                else continue;
                if (mesh == null || !mesh.isReadable && !Application.isEditor) continue;
                var mats = r.sharedMaterials;
                Vector3[] vl; try { vl = mesh.vertices; } catch { continue; }
                var vp = vl.Select(v => lp.InverseTransformPoint(mundo.MultiplyPoint3x4(v)) * 1000f).ToArray();
                for (int sm = 0; sm < mesh.subMeshCount && sm < mats.Length; sm++)
                {
                    string nm = mats[sm] != null ? mats[sm].name.ToLowerInvariant() : "";
                    if (!Luz.Any(k => nm.Contains(k)) || nm.Contains("primary") || nm.Contains("bolha") || nm.Contains("mercosul")) continue;
                    var t = mesh.GetTriangles(sm);
                    // solda por posição e separa em ilhas
                    var chave = new Dictionary<Vector3Int, int>(); var id = new int[vl.Length];
                    for (int i = 0; i < vl.Length; i++) { var q = Vector3Int.RoundToInt(vp[i] * 10f); if (!chave.TryGetValue(q, out int k)) { k = chave.Count; chave[q] = k; } id[i] = k; }
                    var pai = Enumerable.Range(0, chave.Count).ToArray();
                    int Raiz(int x) { while (pai[x] != x) x = pai[x] = pai[pai[x]]; return x; }
                    for (int j = 0; j < t.Length; j += 3) { int a0 = Raiz(id[t[j]]), a1 = Raiz(id[t[j + 1]]), a2 = Raiz(id[t[j + 2]]); pai[a1] = a0; pai[Raiz(a2)] = Raiz(a0); }
                    var grupos = new Dictionary<int, List<int>>();
                    for (int j = 0; j < t.Length; j += 3) { int g = Raiz(id[t[j]]); if (!grupos.TryGetValue(g, out var l)) grupos[g] = l = new List<int>(); l.Add(j); }
                    foreach (var gr in grupos.Values)
                    {
                        var b = new Bounds(vp[t[gr[0]]], Vector3.zero); Vector3 n = Vector3.zero;
                        foreach (int j in gr)
                        {
                            Vector3 A = vp[t[j]], B = vp[t[j + 1]], C = vp[t[j + 2]];
                            b.Encapsulate(A); b.Encapsulate(B); b.Encapsulate(C); n += Vector3.Cross(B - A, C - A);
                            tri.AppendLine($"{ilha};{F(A.x)};{F(A.y)};{F(A.z)};{F(B.x)};{F(B.y)};{F(B.z)};{F(C.x)};{F(C.y)};{F(C.z)}");
                        }
                        n = n.normalized;
                        csv.AppendLine($"{ilha};{r.name};{AnimationUtility.CalculateTransformPath(r.transform, m.transform)};{sm};{mats[sm].name};{gr.Count};{F(b.center.x)};{F(b.center.y)};{F(b.center.z)};{F(b.size.x)};{F(b.size.y)};{F(b.size.z)};{F(n.x)};{F(n.y)};{F(n.z)};{(r.enabled && r.gameObject.activeInHierarchy ? 1 : 0)}");
                        ilha++;
                    }
                }
            }
            File.WriteAllText(Path.Combine(saida, $"moto{alvo:00}_ilhas.csv"), csv.ToString());
            File.WriteAllText(Path.Combine(saida, $"moto{alvo:00}_ilhas_tri.csv"), tri.ToString());
        }

        static bool Candidato(Material mt, Renderer r)
        {
            string n = ((mt != null ? mt.name : "") + " " + r.name).ToLowerInvariant();
            return Palavras.Any(p => n.Contains(p)) || (mt != null && (mt.IsKeywordEnabled("_EMISSION") || mt.renderQueue >= 2500));
        }

        // cada peça candidata ganha uma cor única (o resto fica cinza): legenda em csv
        static void Mapa(MotoController m, int alvo)
        {
            var guardar = new List<(Renderer r, Material[] mats)>();
            var leg = new StringBuilder("cor;renderer;sub;material\n");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var cinza = new Material(unlit); cinza.SetColor("_BaseColor", new Color(.18f, .18f, .19f));
            int k = 0;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                var mats = r.sharedMaterials; guardar.Add((r, mats));
                var novos = new Material[mats.Length];
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!Candidato(mats[i], r)) { novos[i] = cinza; continue; }
                    var c = Color.HSVToRGB((k * .618034f) % 1f, .85f, 1f);
                    var mm = new Material(unlit); mm.SetColor("_BaseColor", c); novos[i] = mm;
                    leg.AppendLine($"{ColorUtility.ToHtmlStringRGB(c)};{r.name};{i};{mats[i]?.name}");
                    k++;
                }
                r.sharedMaterials = novos;
            }
            File.WriteAllText(Path.Combine(saida, $"moto{alvo:00}_mapa_legenda.csv"), leg.ToString());
            Fotos(m, alvo, "mapa");
            foreach (var (r, mats) in guardar) r.sharedMaterials = mats;
        }

        static void Fotos(MotoController m, int alvo, string sufixo)
        {
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView, near = cam.nearClipPlane;
            cam.nearClipPlane = .02f;
            // frente (de frente e 3/4), traseira (de trás e 3/4)
            var vistas = new (string nome, Vector3 alvoLocal, Vector3 olhoLocal, float fov)[]
            {
                ("frente", new Vector3(0, .9f, .6f), new Vector3(0, .95f, 1.75f), 26f),
                ("frente34", new Vector3(0, .9f, .55f), new Vector3(.75f, 1.05f, 1.55f), 30f),
                ("frente_perto", new Vector3(0, .92f, .6f), new Vector3(0, .95f, 1.2f), 30f),
                ("tras", new Vector3(0, .85f, -.75f), new Vector3(0, .95f, -1.95f), 26f),
                ("tras34", new Vector3(0, .85f, -.75f), new Vector3(-.7f, 1.05f, -1.75f), 30f),
                ("tras_perto", new Vector3(0, .85f, -.8f), new Vector3(0, .9f, -1.35f), 30f),
            };
            foreach (var v in vistas)
            {
                var olho = lp.TransformPoint(v.olhoLocal); var al = lp.TransformPoint(v.alvoLocal);
                cam.transform.SetPositionAndRotation(olho, Quaternion.LookRotation(al - olho, Vector3.up));
                cam.fieldOfView = v.fov;
                Foto($"moto{alvo:00}_{v.nome}_{sufixo}");
            }
            cam.transform.SetPositionAndRotation(pos, rot); cam.fieldOfView = fov; cam.nearClipPlane = near;
            Orto(m, alvo, sufixo);
        }

        // vistas ortográficas alinhadas ao LeanPivot, sem o piloto: x de -0,35 a 0,35 m, y de 0,45 a 1,35 m (2 px/mm)
        public const float OrtoX0 = -.35f, OrtoX1 = .35f, OrtoY0 = .45f, OrtoY1 = 1.35f;
        static void Orto(MotoController m, int alvo, string sufixo)
        {
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var piloto = Rider.Instance != null ? Rider.Instance.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList() : new List<Renderer>();
            foreach (var r in piloto) r.enabled = false;
            int W = 1400, H = 1800;
            var rt2 = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("_orto"); var c = go.AddComponent<Camera>(); c.CopyFrom(cam);
            c.orthographic = true; c.orthographicSize = (OrtoY1 - OrtoY0) * .5f; c.aspect = (float)W / H; c.targetTexture = rt2;
            c.nearClipPlane = .01f; c.farClipPlane = 4f;
            foreach (var (nome, z, sentido) in new[] { ("orto_frente", 1.6f, -1f), ("orto_tras", -1.8f, 1f) })
            {
                var centro = lp.TransformPoint(new Vector3((OrtoX0 + OrtoX1) * .5f, (OrtoY0 + OrtoY1) * .5f, z));
                go.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(lp.forward * sentido, lp.up));
                c.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt2;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(saida, $"moto{alvo:00}_{nome}_{sufixo}.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            Object.DestroyImmediate(go); rt2.Release(); Object.DestroyImmediate(rt2);
            foreach (var r in piloto) r.enabled = true;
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
        static string F(float v) => v.ToString("0.###", inv);

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f;
            try { if (cam != null) cam.targetTexture = null; if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); } } catch (Exception) { }
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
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
