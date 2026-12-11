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
    /// Mede a face frontal da carcaça do painel de cada moto, com o JOGO rodando, e gera a malha do display OLED
    /// borda a borda (Resources/PainelOLED/tela_MM_K.asset + telas.json).
    ///
    /// Como: da câmera em primeira pessoa, um raio no pixel do visor acha o triângulo da peça; a partir dele a face é
    /// "crescida" pelos triângulos vizinhos (vértices soldados pela posição) que continuam no mesmo plano (ou numa
    /// curva suave). Essa região é a superfície inteira que o display ocupa — moldura impressa na textura incluída.
    /// A malha nova copia esses triângulos 0,6 mm à frente da face, com UV em milímetros (origem no centro, x para a
    /// direita do piloto, y para cima): o shader do OLED desenha em milímetros reais.
    ///
    /// Uso (cópia de QA em batchmode, nunca no projeto aberto):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxPainelOLEDMedir.Batch
    ///             [-kxMotos 0,3] [-kxSementes "7:967,617;967,578"] -logFile &lt;log&gt;
    /// Saída: Logs/Visual/painel_oled/medidas/ (relatório, contornos, fotos com a região em magenta).
    /// </summary>
    [InitializeOnLoad]
    public static class KxPainelOLEDMedir
    {
        const string Chave = "kx.painel.oled.medir", ChaveFim = "kx.painel.oled.medir.fim";
        const string PastaRes = "Assets/KxMotos/Resources/PainelOLED";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;
        const int Largura = 1920, Altura = 1080;
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8 };

        // pixels (primeira pessoa 1920×1080, parado) em cada visor; vários = vários displays
        static readonly Dictionary<int, Vector2[]> sementes = new Dictionary<int, Vector2[]>
        {
            { 0, new[] { new Vector2(910, 746), new Vector2(1014, 760) } },
            { 3, new[] { new Vector2(946, 631) } },
            { 4, new[] { new Vector2(960, 831) } },
            { 5, new[] { new Vector2(960, 696) } },
            { 6, new[] { new Vector2(953, 846) } },
            { 7, new[] { new Vector2(967, 617), new Vector2(967, 578) } },
            { 8, new[] { new Vector2(953, 810) } },
        };
        // peças que o raio atravessa (vidros, telas vazias do modelo original): "moto:nome,nome"
        static readonly Dictionary<int, string[]> ignorar = new Dictionary<int, string[]>();

        static string saida;
        static int motoIdx, ultimoQuadro = -1, espera, etapa;
        static float t0;
        static RenderTexture rt;
        static Camera cam;
        static ChaseCamera chase;
        static Vector3 pontoMoto, rumoMoto;
        static readonly StringBuilder rel = new StringBuilder();
        static readonly List<string> telasJson = new List<string>();

        static KxPainelOLEDMedir()
        {
            if (SessionState.GetInt(ChaveFim, -1) >= 0) { EditorApplication.delayCall += Encerrar; return; }
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = true;
            KxPainelOLED.Desligado = true;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = true;
            KxPainelOLED.Desligado = true;
            Args();
            Directory.CreateDirectory("Logs/Visual");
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

        static string ArquivoPrefs() => Path.GetFullPath("Logs/Visual/prefs_salvos_painel_oled.txt");

        static void Args()
        {
            var a = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(a, "-kxMotos");
            if (i >= 0 && i + 1 < a.Length) motos = a[i + 1].Split(',').Select(s => int.Parse(s, inv)).ToArray();
            i = Array.IndexOf(a, "-kxSementes");      // "7:967,617;967,578|0:910,746"
            if (i >= 0 && i + 1 < a.Length)
                foreach (var grupo in a[i + 1].Split('|'))
                {
                    var p = grupo.Split(':'); int m = int.Parse(p[0], inv);
                    sementes[m] = p[1].Split(';').Select(xy => { var v = xy.Split(','); return new Vector2(float.Parse(v[0], inv), float.Parse(v[1], inv)); }).ToArray();
                }
            i = Array.IndexOf(a, "-kxIgnorar");       // "6:Object_80,Object_208|5:xx"
            if (i >= 0 && i + 1 < a.Length)
                foreach (var grupo in a[i + 1].Split('|'))
                {
                    var p = grupo.Split(':'); ignorar[int.Parse(p[0], inv)] = p[1].Split(',');
                }
        }

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null) Iniciar();
                if (++espera < 90 && motoIdx == 0 && etapa == 0) return;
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
            Args();
            saida = Path.GetFullPath("Logs/Visual/painel_oled/medidas");
            Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Texture.streamingTextureForceLoadAll = true;
            cam = Camera.main;
            chase = cam.GetComponent<ChaseCamera>();
            rt = new RenderTexture(Largura, Altura, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1, name = "MedirPainel" };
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
            rel.AppendLine($"Medição do painel OLED — {DateTime.Now:yyyy-MM-dd HH:mm}");
        }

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
            if (etapa <= 0)
            {
                m.GetComponent<Rigidbody>().isKinematic = false;
                m.ResetTo(pontoMoto + Vector3.up * .035f, Quaternion.LookRotation(rumoMoto));
                m.input.enabled = false;
                Rider.Instance?.ForceRide();
                while (!chase.FirstPerson) chase.CycleView();
                etapa = 1; t0 = Time.time;
                return;
            }
            foreach (var c in new[] { "orbitYaw", "orbitPitch", "pendYaw", "pendPitch" }) Definir(chase, c, 0f);
            if (Time.time - t0 < 2.5f) return;
            Medir(m, alvo);
            motoIdx++; etapa = 0;
        }

        // ------------------------------------------------------------------ medição
        sealed class Peca { public MeshCollider col; public Renderer r; public Mesh mesh; public Matrix4x4 mundo; }

        static void Medir(MotoController m, int alvo)
        {
            Foto($"moto{alvo:00}_pp");
            if (!sementes.TryGetValue(alvo, out var pixels)) return;
            Transform lp = m.leanPivot != null ? m.leanPivot : m.transform;
            var pecas = new List<Peca>();
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (Rider.Instance != null && r.transform.IsChildOf(Rider.Instance.transform)) continue;
                Mesh mesh = null; Matrix4x4 mundo;
                if (r is MeshRenderer) { mesh = r.GetComponent<MeshFilter>()?.sharedMesh; mundo = r.transform.localToWorldMatrix; }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    // malha assada: o transform inteiro (com escala) leva ao mundo — confere com o que aparece na tela
                    mesh = new Mesh(); smr.BakeMesh(mesh, true);
                    mundo = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale);
                }
                else continue;
                if (mesh == null) continue;
                var go = new GameObject("_sonda"); go.layer = 31;
                go.transform.SetPositionAndRotation(mundo.GetColumn(3), mundo.rotation); go.transform.localScale = mundo.lossyScale;
                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh;
                pecas.Add(new Peca { col = mc, r = r, mesh = mesh, mundo = mundo });
            }
            Physics.SyncTransforms();
            ignorar.TryGetValue(alvo, out var pular);
            var magenta = new Material(Shader.Find("Universal Render Pipeline/Unlit")); magenta.SetColor("_BaseColor", new Color(1f, 0f, 1f));
            var criados = new List<GameObject>();
            for (int k = 0; k < pixels.Length; k++)
            {
                var ray = cam.ScreenPointToRay(new Vector3(pixels[k].x, Altura - pixels[k].y, 0f));
                var hits = Physics.RaycastAll(ray, 3f, 1 << 31, QueryTriggerInteraction.Collide).OrderBy(x => x.distance).ToList();
                RaycastHit h = default; Peca p = null;
                foreach (var hh in hits)
                {
                    var pp = pecas.Find(x => x.col == hh.collider);
                    int sub = SubDe(pp.mesh, hh.triangleIndex);
                    var mats = pp.r.sharedMaterials; var mt = sub >= 0 && sub < mats.Length ? mats[sub] : null;
                    string nm = mt != null ? mt.name.ToLowerInvariant() : "";
                    string desc = $"  acerto {hh.distance:0.000} m: {Caminho(pp.r.transform, m.transform)} sub={sub} mat={mt?.name} fila={mt?.renderQueue} normal={pp.r.transform.InverseTransformDirection(hh.normal):F2}";
                    bool vidro = mt != null && (mt.renderQueue >= 2500 || nm.Contains("glass") || nm.Contains("vidro") || nm.Contains("lente"));
                    bool pulado = pular != null && Array.IndexOf(pular, pp.r.name) >= 0;
                    rel.AppendLine(desc + (vidro ? " [vidro]" : "") + (pulado ? " [ignorado]" : ""));
                    if (p == null && !vidro && !pulado) { h = hh; p = pp; }
                }
                if (p == null) { rel.AppendLine($"moto{alvo:00} semente {k}: nada"); continue; }
                var args = Environment.GetCommandLineArgs();
                if (k == 0 && (args.Contains("-kxAchatar") || args.Contains("-kxAchatarSimular")) && achatar.TryGetValue(alvo, out var cfg))
                    Achatar(lp, p, h.point, h.normal, ray.direction, cfg, args.Contains("-kxAchatar"), alvo);
                var tela = Crescer(m, lp, pecas, p, h.point, h.normal, ray.direction, alvo, k);
                if (tela == null) continue;
                var go = new GameObject("_regiao"); go.transform.SetParent(p.r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = tela; go.AddComponent<MeshRenderer>().sharedMaterial = magenta;
                criados.Add(go);
            }
            foreach (var p in pecas) Object.DestroyImmediate(p.col.gameObject);
            // fotos: primeira pessoa com a região marcada e de frente para cada display
            Foto($"moto{alvo:00}_pp_regiao");
            foreach (var go in criados) go.SetActive(false);
            for (int k = 0; k < criados.Count; k++)
            {
                var b = criados[k].GetComponent<MeshFilter>().sharedMesh;
                FotoDeFrente(criados[k].transform, b, $"moto{alvo:00}_tela{k}_frente_sem");
                criados[k].SetActive(true);
                FotoDeFrente(criados[k].transform, b, $"moto{alvo:00}_tela{k}_frente_regiao");
                criados[k].SetActive(false);
            }
            foreach (var go in criados) Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ face frontal da carcaça
        // Todas as superfícies (de qualquer peça) no plano da semente — a tela original, a moldura impressa na
        // textura, a face preta da carcaça e as espias — são juntas num mapa 2D de 0,25 mm; a mancha ligada à
        // semente (com os furos preenchidos) vira o contorno do display, simplificado e triangulado numa placa única.
        const float PassoMapa = .00025f, AnguloMax = 8f, EspessuraMax = .004f, RaioMax = .16f;

        static Mesh Crescer(MotoController m, Transform lp, List<Peca> pecas, Peca p, Vector3 ponto, Vector3 nHit, Vector3 dirRaio, int alvo, int k)
        {
            var tr = p.r.transform;
            Vector3 n0 = Vector3.Dot(nHit, -dirRaio) < 0f ? -nHit : nHit;
            Vector3 up = Vector3.ProjectOnPlane(lp.up, n0);
            if (up.magnitude < .3f) up = Vector3.ProjectOnPlane(lp.forward, n0);
            up.Normalize();
            Vector3 dir = Vector3.Cross(n0, up).normalized;
            if (Vector3.Dot(dir, lp.right) < 0f) dir = -dir;

            // triângulos candidatos (2D no plano + altura ao longo da normal)
            var cand = new List<(Vector2 a, Vector2 b, Vector2 c, float h, string dono)>();
            foreach (var pc in pecas)
            {
                var mats = pc.r.sharedMaterials;
                var vl = pc.mesh.vertices;
                var vw = new Vector3[vl.Length];
                for (int i = 0; i < vl.Length; i++) vw[i] = pc.mundo.MultiplyPoint3x4(vl[i]);
                for (int sm = 0; sm < pc.mesh.subMeshCount; sm++)
                {
                    var mt = sm < mats.Length ? mats[sm] : null;
                    string nm = mt != null ? mt.name.ToLowerInvariant() : "";
                    if (mt != null && (mt.renderQueue >= 2500 || nm.Contains("glass") || nm.Contains("vidro") || nm.Contains("lente") || nm.Contains("bolha"))) continue;
                    var t = pc.mesh.GetTriangles(sm);
                    for (int j = 0; j < t.Length; j += 3)
                    {
                        Vector3 A = vw[t[j]], B = vw[t[j + 1]], C = vw[t[j + 2]];
                        var cr = Vector3.Cross(B - A, C - A); if (cr.sqrMagnitude < 1e-14f) continue;
                        if (Vector3.Angle(cr, n0) > AnguloMax && Vector3.Angle(-cr, n0) > AnguloMax) continue;
                        Vector3 cen = (A + B + C) / 3f;
                        float h = Vector3.Dot(cen - ponto, n0);
                        if (Mathf.Abs(h) > EspessuraMax) continue;
                        Vector2 P(Vector3 v) => new Vector2(Vector3.Dot(v - ponto, dir), Vector3.Dot(v - ponto, up));
                        Vector2 pa = P(A), pb = P(B), pcc = P(C);
                        if (pa.magnitude > RaioMax && pb.magnitude > RaioMax && pcc.magnitude > RaioMax) continue;
                        cand.Add((pa, pb, pcc, h, pc.r.name + "/" + (mt != null ? mt.name : "-")));
                    }
                }
            }
            if (Environment.GetCommandLineArgs().Contains("-kxDespejo")) Despejar(pecas, ponto, n0, dir, up, $"moto{alvo:00}_tela{k}_vizinhanca.csv");
            // rasteriza (0,25 mm, com 0,3 mm de folga para fechar as costuras entre peças)
            int N = Mathf.CeilToInt(2f * RaioMax / PassoMapa) + 4;
            var cheio = new bool[N * N]; var altura = new float[N * N]; var dono = new int[N * N];
            for (int i = 0; i < altura.Length; i++) { altura[i] = float.MinValue; dono[i] = -1; }
            int Ix(float x) => Mathf.FloorToInt((x + RaioMax) / PassoMapa) + 2;
            float Cx(int i) => (i - 2 + .5f) * PassoMapa - RaioMax;
            const float folga = .0003f;
            for (int ci = 0; ci < cand.Count; ci++)
            {
                var (a, b, c, h, _) = cand[ci];
                int x0 = Mathf.Max(0, Ix(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - folga)), x1 = Mathf.Min(N - 1, Ix(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + folga));
                int y0 = Mathf.Max(0, Ix(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - folga)), y1 = Mathf.Min(N - 1, Ix(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + folga));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var q = new Vector2(Cx(x), Cx(y));
                        if (DistTri(q, a, b, c) > folga) continue;
                        int id = y * N + x; cheio[id] = true;
                        if (h > altura[id]) { altura[id] = h; dono[id] = ci; }
                    }
            }
            // mancha ligada à semente
            int sx = Ix(0f), sy = Ix(0f);
            if (!cheio[sy * N + sx]) { rel.AppendLine($"moto{alvo:00} tela{k}: semente fora da face"); return null; }
            var marca = new bool[N * N]; var pilha = new Stack<int>(); pilha.Push(sy * N + sx); marca[sy * N + sx] = true;
            while (pilha.Count > 0)
            {
                int id = pilha.Pop(); int x = id % N, y = id / N;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= N || ny >= N) continue;
                    int nid = ny * N + nx; if (marca[nid] || !cheio[nid]) continue;
                    marca[nid] = true; pilha.Push(nid);
                }
            }
            // furos: o que não é alcançado de fora também é display
            var fora = new bool[N * N];
            for (int i = 0; i < N; i++) foreach (int id in new[] { i, (N - 1) * N + i, i * N, i * N + N - 1 }) if (!marca[id] && !fora[id]) { fora[id] = true; pilha.Push(id); }
            while (pilha.Count > 0)
            {
                int id = pilha.Pop(); int x = id % N, y = id / N;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= N || ny >= N) continue;
                    int nid = ny * N + nx; if (fora[nid] || marca[nid]) continue;
                    fora[nid] = true; pilha.Push(nid);
                }
            }
            float hMax = float.MinValue; var donos = new Dictionary<string, int>();
            for (int i = 0; i < marca.Length; i++)
            {
                if (!marca[i] && !fora[i]) marca[i] = true;   // furo preenchido
                if (!marca[i] || dono[i] < 0) continue;
                hMax = Mathf.Max(hMax, altura[i]);
                string d = cand[dono[i]].dono; donos[d] = donos.TryGetValue(d, out int c) ? c + 1 : 1;
            }
            // contorno (Moore) e simplificação
            var contorno = Contorno(marca, N);
            var pts = contorno.Select(id => new Vector2(Cx(id % N), Cx(id / N))).ToList();
            pts = Simplificar(pts, .00035f);
            if (Area(pts) < 0f) pts.Reverse();   // anti-horário no plano (x direita, y cima)
            var tri = Orelhas(pts);
            if (tri.Count == 0) { rel.AppendLine($"moto{alvo:00} tela{k}: triangulação falhou ({pts.Count} pontos)"); return null; }
            float xMin = pts.Min(v => v.x), xMax = pts.Max(v => v.x), yMin = pts.Min(v => v.y), yMax = pts.Max(v => v.y);
            var cen2 = new Vector2((xMin + xMax) * .5f, (yMin + yMax) * .5f);
            float W = (xMax - xMin) * 1000f, H = (yMax - yMin) * 1000f;
            Vector3 frente = n0 * (hMax + .0006f);
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var nor = new List<Vector3>();
            Vector3 nLocal = tr.InverseTransformDirection(n0).normalized;
            foreach (var v in pts)
            {
                var w = ponto + dir * v.x + up * v.y + frente;
                pos.Add(tr.InverseTransformPoint(w)); uv.Add((v - cen2) * 1000f); nor.Add(nLocal);
            }
            // anti-horário visto da frente no plano (x, y) → no Unity a face da frente é horária: inverte
            var idx = new List<int>(); for (int i = 0; i < tri.Count; i += 3) { idx.Add(tri[i]); idx.Add(tri[i + 2]); idx.Add(tri[i + 1]); }
            var tela = new Mesh { name = $"tela_{alvo:00}_{k}" };
            tela.SetVertices(pos); tela.SetUVs(0, uv); tela.SetNormals(nor); tela.SetTriangles(idx, 0);
            tela.RecalculateTangents(); tela.RecalculateBounds();
            // conferência: a face da frente precisa olhar para o piloto
            var w0 = tr.TransformPoint(pos[idx[0]]); var w1 = tr.TransformPoint(pos[idx[1]]); var w2 = tr.TransformPoint(pos[idx[2]]);
            if (Vector3.Dot(Vector3.Cross(w1 - w0, w2 - w0), n0) < 0f) rel.AppendLine("  AVISO: giro dos triângulos invertido");

            var borda = new StringBuilder("x;y\n");
            foreach (var v in pts) borda.AppendLine($"{F((v.x - cen2.x) * 1000f)};{F((v.y - cen2.y) * 1000f)}");
            File.WriteAllText(Path.Combine(saida, $"moto{alvo:00}_tela{k}_borda.csv"), borda.ToString());
            string caminho = Caminho(tr, m.transform);
            rel.AppendLine($"moto{alvo:00} tela{k}: peça={caminho} contorno={pts.Count} pontos tamanho={W:0.0}×{H:0.0} mm frente={(hMax + .0006f) * 1000f:0.0} mm normalLocal={nLocal:F3} centroLP={lp.InverseTransformPoint(ponto + dir * cen2.x + up * cen2.y):F4}");
            foreach (var kv in donos.OrderByDescending(x => x.Value)) rel.AppendLine($"    cobre {kv.Key}: {kv.Value * PassoMapa * PassoMapa * 1e6f:0} mm²");

            Directory.CreateDirectory(PastaRes);
            string arq = $"{PastaRes}/tela_{alvo:00}_{k}.asset";
            var copia = Object.Instantiate(tela); copia.name = tela.name;
            AssetDatabase.DeleteAsset(arq);
            AssetDatabase.CreateAsset(copia, arq);
            telasJson.Add($"{{\"moto\":{alvo},\"indice\":{k},\"caminho\":\"{caminho}\",\"peca\":\"{tr.name}\",\"malha\":\"tela_{alvo:00}_{k}\",\"largura\":{F(W)},\"altura\":{F(H)}}}");
            return tela;
        }

        // triângulos voltados para o piloto perto do display: x;y;h (mm no quadro do display) por vértice, ângulo e material
        static void Despejar(List<Peca> pecas, Vector3 ponto, Vector3 n0, Vector3 dir, Vector3 up, string arquivo)
        {
            var sb = new StringBuilder();
            sb.AppendLine("peca;material;ang;ax;ay;ah;bx;by;bh;cx;cy;ch");
            foreach (var pc in pecas)
            {
                var mats = pc.r.sharedMaterials; var vl = pc.mesh.vertices;
                var vw = new Vector3[vl.Length];
                for (int i = 0; i < vl.Length; i++) vw[i] = pc.mundo.MultiplyPoint3x4(vl[i]);
                for (int sm = 0; sm < pc.mesh.subMeshCount; sm++)
                {
                    var mt = sm < mats.Length ? mats[sm] : null; var t = pc.mesh.GetTriangles(sm);
                    for (int j = 0; j < t.Length; j += 3)
                    {
                        Vector3 A = vw[t[j]], B = vw[t[j + 1]], C = vw[t[j + 2]];
                        var cr = Vector3.Cross(B - A, C - A); if (cr.sqrMagnitude < 1e-14f) continue;
                        Vector3 cen = (A + B + C) / 3f; var d = cen - ponto;
                        if (Mathf.Abs(Vector3.Dot(d, dir)) > .14f || Mathf.Abs(Vector3.Dot(d, up)) > .11f || Mathf.Abs(Vector3.Dot(d, n0)) > .06f) continue;
                        float ang = Mathf.Min(Vector3.Angle(cr, n0), Vector3.Angle(-cr, n0));
                        if (Vector3.Angle(cr, n0) > 90f && Vector3.Angle(-cr, n0) > 90f) continue;
                        string V(Vector3 v) { var q = v - ponto; return $"{F(Vector3.Dot(q, dir) * 1000f)};{F(Vector3.Dot(q, up) * 1000f)};{F(Vector3.Dot(q, n0) * 1000f)}"; }
                        sb.AppendLine($"{pc.r.name};{(mt != null ? mt.name : "-")};{F(Vector3.Angle(cr, n0))};{V(A)};{V(B)};{V(C)}");
                    }
                }
            }
            File.WriteAllText(Path.Combine(saida, arquivo), sb.ToString());
        }

        // ------------------------------------------------------------------ remodelagem da carcaça
        // Motos cuja moldura é um bisel em relevo (facetas inclinadas em volta da tela): as facetas da frente da
        // carcaça são achatadas no plano da tela, direto no asset da malha (com cópia de segurança). A frente vira uma
        // face plana única e o display passa a ocupar o octógono inteiro. Retângulo em mm no quadro da semente.
        sealed class Achate { public string[] materiais; public float xMax, yMin, yMax, hMax, anguloMax; }
        static readonly Dictionary<int, Achate> achatar = new Dictionary<int, Achate>
        {
            // BMW S1000 RR: bisel octogonal "PARTE PRETA" (12° nas laterais, 27° em cima/embaixo) em volta do PAINEL
            [5] = new Achate { materiais = new[] { "PARTE PRETA (", "PARTE PRETA", "PAINEL" }, xMax = .101f, yMin = -.040f, yMax = .080f, hMax = .012f, anguloMax = 35f },
        };

        static void Achatar(Transform lp, Peca p, Vector3 ponto, Vector3 nHit, Vector3 dirRaio, Achate cfg, bool gravar, int alvo)
        {
            var mf = p.r.GetComponent<MeshFilter>();
            var mesh = mf != null ? mf.sharedMesh : null;
            string caminho = mesh != null ? AssetDatabase.GetAssetPath(mesh) : "";
            rel.AppendLine($"achatar moto{alvo:00}: malha={mesh?.name} asset={caminho}");
            if (mesh == null || string.IsNullOrEmpty(caminho) || !caminho.EndsWith(".asset")) { rel.AppendLine("  sem asset de malha editável"); return; }
            Vector3 n0 = Vector3.Dot(nHit, -dirRaio) < 0f ? -nHit : nHit;
            Vector3 up = Vector3.ProjectOnPlane(lp.up, n0).normalized, dir = Vector3.Cross(n0, up).normalized;
            if (Vector3.Dot(dir, lp.right) < 0f) dir = -dir;
            var M = p.mundo; var Mi = M.inverse;
            var vl = mesh.vertices; var nl = mesh.normals;
            var vw = vl.Select(v => M.MultiplyPoint3x4(v)).ToArray();
            Vector3Int Q(Vector3 w) => new Vector3Int(Mathf.RoundToInt(w.x * 20000f), Mathf.RoundToInt(w.y * 20000f), Mathf.RoundToInt(w.z * 20000f));
            var marcados = new HashSet<Vector3Int>(); var daFrente = new HashSet<int>();
            var mats = p.r.sharedMaterials; int nTri = 0;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                string nm = sm < mats.Length && mats[sm] != null ? mats[sm].name : "";
                bool ok = nm == "PAINEL" || nm.StartsWith("PAINEL ") || (nm.StartsWith("PARTE PRETA") && !nm.StartsWith("PARTE PRETA 2"));
                if (!ok) continue;
                var t = mesh.GetTriangles(sm);
                for (int j = 0; j < t.Length; j += 3)
                {
                    Vector3 A = vw[t[j]], B = vw[t[j + 1]], C = vw[t[j + 2]];
                    var cr = Vector3.Cross(B - A, C - A); if (cr.sqrMagnitude < 1e-14f) continue;
                    if (Mathf.Min(Vector3.Angle(cr, n0), Vector3.Angle(-cr, n0)) > cfg.anguloMax) continue;
                    bool dentro = true;
                    foreach (var v in new[] { A, B, C })
                    {
                        var d = v - ponto; float x = Vector3.Dot(d, dir), y = Vector3.Dot(d, up), hh = Vector3.Dot(d, n0);
                        if (Mathf.Abs(x) > cfg.xMax || y < cfg.yMin || y > cfg.yMax || Mathf.Abs(hh) > cfg.hMax) dentro = false;
                    }
                    if (!dentro) continue;
                    nTri++;
                    foreach (int i in new[] { t[j], t[j + 1], t[j + 2] }) { marcados.Add(Q(vw[i])); daFrente.Add(i); }
                }
            }
            int movidos = 0; float maior = 0f;
            var novo = (Vector3[])vl.Clone(); var novaN = nl != null && nl.Length == vl.Length ? (Vector3[])nl.Clone() : null;
            Vector3 nLocal = Mi.MultiplyVector(n0); // direção (normal precisa da inversa transposta)
            Vector3 nNormal = M.transpose.MultiplyVector(n0).normalized;
            for (int i = 0; i < vl.Length; i++)
            {
                if (!marcados.Contains(Q(vw[i]))) continue;
                float hh = Vector3.Dot(vw[i] - ponto, n0);
                maior = Mathf.Max(maior, Mathf.Abs(hh));
                novo[i] = Mi.MultiplyPoint3x4(vw[i] - n0 * hh);
                if (novaN != null && daFrente.Contains(i)) novaN[i] = Vector3.Dot(novaN[i], nNormal) < 0f ? -nNormal : nNormal;
                movidos++;
            }
            rel.AppendLine($"  {nTri} triângulos da frente, {marcados.Count} posições, {movidos} vértices movidos (maior deslocamento {maior * 1000f:0.0} mm){(gravar ? "" : " — simulação")}");
            if (!gravar) return;
            string bk = Path.GetFullPath($"ArtSources/PainelOLED/backup/{Path.GetFileName(caminho)}");
            Directory.CreateDirectory(Path.GetDirectoryName(bk));
            if (!File.Exists(bk)) File.Copy(Path.GetFullPath(caminho), bk);
            mesh.vertices = novo; if (novaN != null) mesh.normals = novaN;
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets();
            rel.AppendLine($"  gravado em {caminho} (original em {bk})");
        }

        static float DistTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = Cruz(b - a, p - a), s2 = Cruz(c - b, p - b), s3 = Cruz(a - c, p - c);
            bool dentro = (s1 >= 0 && s2 >= 0 && s3 >= 0) || (s1 <= 0 && s2 <= 0 && s3 <= 0);
            if (dentro) return 0f;
            return Mathf.Min(DistSeg(p, a, b), Mathf.Min(DistSeg(p, b, c), DistSeg(p, c, a)));
        }
        static float Cruz(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f));
            return (p - (a + ab * t)).magnitude;
        }
        static float Area(List<Vector2> p) { float s = 0; for (int i = 0; i < p.Count; i++) s += Cruz(p[i], p[(i + 1) % p.Count]); return s * .5f; }

        // contorno externo (vizinhança de Moore) da mancha
        static List<int> Contorno(bool[] m, int N)
        {
            int ini = -1;
            for (int i = 0; i < m.Length && ini < 0; i++) if (m[i]) ini = i;
            var res = new List<int>();
            int[] dx = { 1, 1, 0, -1, -1, -1, 0, 1 }, dy = { 0, 1, 1, 1, 0, -1, -1, -1 };
            int atual = ini, d = 6; // começou varrendo linha a linha: veio "de cima"
            bool Em(int x, int y) => x >= 0 && y >= 0 && x < N && y < N && m[y * N + x];
            do
            {
                res.Add(atual);
                int x = atual % N, y = atual / N, achou = -1;
                for (int j = 0; j < 8; j++)
                {
                    int dd = (d + 6 + j) % 8;   // começa à esquerda da direção anterior
                    if (Em(x + dx[dd], y + dy[dd])) { achou = dd; break; }
                }
                if (achou < 0) break;
                atual = (y + dy[achou]) * N + x + dx[achou]; d = achou;
            } while (atual != ini && res.Count < 200000);
            return res;
        }

        static List<Vector2> Simplificar(List<Vector2> p, float eps)
        {
            if (p.Count < 4) return p;
            // ponto mais distante do primeiro divide o anel em dois trechos abertos
            int far = 0; float dm = 0;
            for (int i = 1; i < p.Count; i++) { float d = (p[i] - p[0]).sqrMagnitude; if (d > dm) { dm = d; far = i; } }
            var a = DP(p.GetRange(0, far + 1), eps); var b = DP(p.GetRange(far, p.Count - far).Concat(new[] { p[0] }).ToList(), eps);
            a.RemoveAt(a.Count - 1); b.RemoveAt(b.Count - 1);
            return a.Concat(b).ToList();
        }
        static List<Vector2> DP(List<Vector2> p, float eps)
        {
            if (p.Count < 3) return new List<Vector2>(p);
            int idx = 0; float dm = 0;
            for (int i = 1; i < p.Count - 1; i++) { float d = DistSeg(p[i], p[0], p[p.Count - 1]); if (d > dm) { dm = d; idx = i; } }
            if (dm <= eps) return new List<Vector2> { p[0], p[p.Count - 1] };
            var a = DP(p.GetRange(0, idx + 1), eps); var b = DP(p.GetRange(idx, p.Count - idx), eps);
            a.RemoveAt(a.Count - 1); a.AddRange(b); return a;
        }

        // triangulação por orelhas (polígono simples anti-horário)
        static List<int> Orelhas(List<Vector2> p)
        {
            var res = new List<int>(); var v = Enumerable.Range(0, p.Count).ToList();
            int guarda = 0;
            while (v.Count > 3 && guarda++ < 100000)
            {
                bool cortou = false;
                for (int i = 0; i < v.Count; i++)
                {
                    int ia = v[(i + v.Count - 1) % v.Count], ib = v[i], ic = v[(i + 1) % v.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if (Cruz(b - a, c - b) <= 1e-12f) continue;   // reflexo
                    bool vazio = true;
                    foreach (int j in v)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (Cruz(b - a, p[j] - a) > 0 && Cruz(c - b, p[j] - b) > 0 && Cruz(a - c, p[j] - c) > 0) { vazio = false; break; }
                    }
                    if (!vazio) continue;
                    res.Add(ia); res.Add(ib); res.Add(ic); v.RemoveAt(i); cortou = true; break;
                }
                if (!cortou) break;
            }
            if (v.Count == 3) { res.Add(v[0]); res.Add(v[1]); res.Add(v[2]); }
            return res;
        }

        static string Caminho(Transform t, Transform raiz) => AnimationUtility.CalculateTransformPath(t, raiz);
        static string F(float v) => v.ToString("0.###", inv);

        static int SubDe(Mesh mesh, int triangulo)
        {
            int tri = triangulo * 3, acc = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) { int n = (int)mesh.GetIndexCount(s); if (tri >= acc && tri < acc + n) return s; acc += n; }
            return -1;
        }

        static void FotoDeFrente(Transform tr, Mesh tela, string nome)
        {
            var pos = cam.transform.position; var rot = cam.transform.rotation; float fov = cam.fieldOfView; float near = cam.nearClipPlane;
            var b = tela.bounds;
            Vector3 c = tr.TransformPoint(b.center);
            Vector3 n = tr.TransformDirection(tela.normals[0]).normalized;
            float tam = Mathf.Max(tr.TransformVector(b.size).magnitude, .05f);
            float dist = .35f;
            var moto = KxGame.Instance.LocalMoto; Transform lp = moto.leanPivot != null ? moto.leanPivot : moto.transform;
            cam.transform.SetPositionAndRotation(c + n * dist, Quaternion.LookRotation(-n, Vector3.ProjectOnPlane(lp.up, n)));
            cam.nearClipPlane = .02f;
            cam.fieldOfView = 2f * Mathf.Atan(tam * .62f / dist) * Mathf.Rad2Deg;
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
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), tex.EncodeToJPG(92));
            Object.DestroyImmediate(tex);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try { if (cam != null) cam.targetTexture = null; if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); } } catch (Exception) { }
            try
            {
                if (telasJson.Count > 0)
                {
                    File.WriteAllText($"{PastaRes}/telas_medidas.json", "{\"telas\":[\n" + string.Join(",\n", telasJson) + "\n]}");
                    AssetDatabase.Refresh();
                }
                AssetDatabase.SaveAssets();
            }
            catch (Exception e) { rel.AppendLine("ERRO ao salvar: " + e); }
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "relatorio.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxPainelOLEDMedir]\n" + rel);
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
