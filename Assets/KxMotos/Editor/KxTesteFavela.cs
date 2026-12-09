using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Teste da favela Mineradora com a moto (jogo rodando): a moto sai da garagem e um piloto
    /// automático sobe até a rua próxima da quadra, por um caminho calculado na grade e conferido nas colisões
    /// (terreno.json: "controle"; passos de 2 m com no máximo 1,1 m de desnível, sem escadaria). Registra posição,
    /// velocidade, quedas e perda de progresso, com fotos do percurso. A queda ou a parada prolongada falha o teste.
    /// Relatório: Logs/Visual/favela_teste/relatorio.txt. Uso (cópia de QA):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteFavela.Batch [-kxAlto] -logFile &lt;log&gt;
    /// Com -kxAlto o destino é a praça alta (cota 70,9), pela rua principal e pela rua de cima (KxFavelaFerramentas).
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteFavela
    {
        const string Chave = "kx.teste.favela", ChaveFim = "kx.teste.favela.fim";
        const string ArqPrefs = "Logs/Visual/prefs_salvos_favela.txt", Pasta = "Logs/Visual/favela_teste";
        static int ultimoQuadro = -1, etapa = -1, quadros, alvo, fotos;
        static float favelaEntradaX, alturaMinima = 25f, tempoMaximo = 110f;
        static float tempo, maxY, vel, dist, semProgresso;
        static List<Vector3> caminho;
        static Vector3 ultimaPos;
        static Gamepad controle;
        static readonly StringBuilder rel = new StringBuilder();
        static Camera cam; static RenderTexture rt;

        static KxTesteFavela()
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
            KxFotoCicloPrefs.Guardar(ArqPrefs);
            PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        // Caminho pela grade de piso, priorizando células afastadas de desníveis.
        static List<Vector3> Caminho(Vector3 o, Vector3 inicioMundo, Vector3 fimMundo)
        {
            var js = File.ReadAllText(KxFavelaFerramentas.Pasta + "terreno.json");
            float x0 = Num(js, "x0"), y0 = Num(js, "y0"), P = Num(js, "passo"); int nx = (int)Num(js, "nx"), ny = (int)Num(js, "ny");
            var c = Matriz(js, "controle", nx, ny);
            (int, int) Celula(Vector3 w) => (Mathf.RoundToInt((w.x - o.x - x0) / P), Mathf.RoundToInt((w.z - o.z - y0) / P));
            var (si, sj) = Celula(inicioMundo);
            var (ei, ej) = Celula(fimMundo);
            var piso = new Dictionary<(int, int), Vector3>();
            var obstruido = new HashSet<(int, int)>();

            bool Piso(int i, int j)
            {
                if (i < 0 || j < 0 || i >= nx || j >= ny || float.IsNaN(c[j, i])) return false;
                var celula = (i, j);
                if (piso.ContainsKey(celula)) return true;
                if (obstruido.Contains(celula)) return false;

                var ponto = o + new Vector3(x0 + i * P, c[j, i], y0 + j * P);
                bool chao = Physics.Raycast(ponto + Vector3.up * 1.1f, Vector3.down, out var hit, 1.8f, ~0, QueryTriggerInteraction.Ignore)
                    && hit.normal.y > .6f;
                if (!chao || Physics.CheckCapsule(hit.point + Vector3.up * .76f, hit.point + Vector3.up * 1.35f,
                    .58f, ~0, QueryTriggerInteraction.Ignore))
                {
                    obstruido.Add(celula);
                    return false;
                }
                piso.Add(celula, hit.point);
                return true;
            }
            for (int r = 1; r < 20 && !Piso(si, sj); r++)
            {
                var (i0, j0) = Celula(inicioMundo);
                for (int dj = -r; dj <= r && !Piso(si, sj); dj++)
                    for (int di = -r; di <= r && !Piso(si, sj); di++)
                        if (Piso(i0 + di, j0 + dj)) (si, sj) = (i0 + di, j0 + dj);
            }
            if (!Piso(si, sj)) return new List<Vector3>();

            bool Transicao(int i, int j, int a, int b)
            {
                if (!Piso(a, b)) return false;
                var inicio = piso[(i, j)];
                var fim = piso[(a, b)];
                var delta = fim - inicio;
                return Mathf.Abs(delta.y) <= 1.05f && !Physics.SphereCast(inicio + Vector3.up * .7f, .45f,
                    delta.normalized, out _, delta.magnitude, ~0, QueryTriggerInteraction.Ignore);
            }
            int Bordas(int a, int b)
            {
                return (Transicao(a, b, a - 1, b) ? 0 : 1)
                    + (Transicao(a, b, a + 1, b) ? 0 : 1)
                    + (Transicao(a, b, a, b - 1) ? 0 : 1)
                    + (Transicao(a, b, a, b + 1) ? 0 : 1);
            }
            var g = new Dictionary<int, float> { [sj * nx + si] = 0 }; var de = new Dictionary<int, int>();
            var aberto = new SortedSet<(float, int)> { (0, sj * nx + si) };
            while (aberto.Count > 0)
            {
                var (custoAtual, k) = aberto.Min;
                aberto.Remove(aberto.Min);
                if (custoAtual > g[k]) continue;
                int i = k % nx, j = k / nx;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int a = i + di, b = j + dj;
                        if (!Transicao(i, j, a, b)) continue;
                        float dh = Mathf.Abs(piso[(a, b)].y - piso[(i, j)].y);
                        float custo = custoAtual + P * Mathf.Sqrt(di * di + dj * dj) * (1f + dh + .45f * Bordas(a, b));
                        int kk = b * nx + a;
                        if (g.TryGetValue(kk, out float gv) && gv <= custo) continue;
                        g[kk] = custo; de[kk] = k;
                        aberto.Add((custo, kk));
                    }
            }
            // destino: o ponto alcançável de moto mais perto do alvo (a quadra é cercada)
            int fim = -1; float melhor = float.MaxValue;
            foreach (var kk in g.Keys) { int a = kk % nx, b = kk / nx; float d2 = (a - ei) * (a - ei) + (b - ej) * (b - ej); if (d2 < melhor) { melhor = d2; fim = kk; } }
            var res = new List<Vector3>();
            if (fim < 0 || !de.ContainsKey(fim)) return res;
            for (int k = fim; ; k = de[k]) { int i = k % nx, j = k / nx; res.Add(piso[(i, j)]); if (!de.ContainsKey(k)) break; }
            res.Reverse();
            return res;
        }

        static float Num(string js, string k) { int i = js.IndexOf("\"" + k + "\"", StringComparison.Ordinal); i = js.IndexOf(':', i) + 1; int f = js.IndexOfAny(new[] { ',', '}' }, i); return float.Parse(js.Substring(i, f - i).Trim(), CultureInfo.InvariantCulture); }
        static float[,] Matriz(string js, string chave, int nx, int ny)
        {
            var r = new float[ny, nx]; int i = js.IndexOf("\"" + chave + "\"", StringComparison.Ordinal); i = js.IndexOf('[', i) + 1;
            for (int j = 0; j < ny; j++)
            {
                i = js.IndexOf('[', i) + 1; int f = js.IndexOf(']', i);
                var p = js.Substring(i, f - i).Split(',');
                for (int k = 0; k < nx; k++) { var v = p[k].Trim(); r[j, k] = v == "null" ? float.NaN : float.Parse(v, CultureInfo.InvariantCulture); }
                i = f + 1;
            }
            return r;
        }

        // ------------------------------------------------------------------ jogo
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                var jogo = KxGame.Instance;
                if (jogo == null || jogo.LocalMoto == null || !KxMapas.Pronto) return;
                var moto = jogo.LocalMoto;
                if (etapa < 0)
                {
                    if (++quadros < 60) return;
                    var fav = UnityEngine.Object.FindAnyObjectByType<KxFavelaTeste>();
                    if (fav == null) { rel.AppendLine("ERRO: KxFavela_Mineradora não está na cena"); Finalizar(1); return; }
                    var garagem = Locais.Todos.FirstOrDefault(g => g.tipo == Locais.Tipo.Garagem && g.nome == "Garagem Favela (teste)");
                    if (garagem == null) { rel.AppendLine("Garagem da favela ausente."); Finalizar(1); return; }
                    // -kxAlto: em vez da quadra, segue até o fim da rua principal e sobe a rua de cima até a praça alta
                    bool alto = Environment.GetCommandLineArgs().Contains("-kxAlto");
                    KxFavelaFerramentas.Polilinha cima = alto ? KxFavelaFerramentas.MedirRuaDeCima() : null;
                    var quadra = alto ? fav.transform.TransformPoint(new Vector3(cima.p[0].x, cima.y[0], cima.p[0].y))
                                      : fav.transform.TransformPoint(new Vector3(-53.5f, 38.1f, -7.3f));
                    caminho = Caminho(fav.transform.position, fav.entrada + Vector3.right * 6f, quadra);
                    if (caminho.Count < 2) { rel.AppendLine("Sem caminho pela grade de piso."); Finalizar(1); return; }
                    if (alto)
                    {
                        for (int k = 1; k < cima.p.Length; k++)
                            caminho.Add(fav.transform.TransformPoint(new Vector3(cima.p[k].x, cima.y[k] + .05f, cima.p[k].y)));
                        alturaMinima = fav.transform.TransformPoint(new Vector3(0f, cima.y[cima.y.Length - 1], 0f)).y - 1.5f;
                        tempoMaximo = 240f;
                        rel.AppendLine($"destino: praça alta pela rua de cima ({cima.Comprimento:0} m de rua)");
                    }
                    favelaEntradaX = fav.entrada.x;
                    caminho.Insert(0, fav.entrada);
                    caminho.Insert(0, garagem.saida);
                    foreach (var ponto in caminho) rel.AppendLine($"ponto: {ponto:F2}");
                    rel.AppendLine($"garagem {caminho[0]:F1} -> via junto à quadra {caminho[caminho.Count - 1]:F1} ({Comprimento(caminho):0} m)");
                    string erroGaragem = jogo.PuxarMoto(garagem, KxGame.MotoAtual);
                    if (!string.IsNullOrEmpty(erroGaragem)) { rel.AppendLine(erroGaragem); Finalizar(1); return; }
                    moto = jogo.LocalMoto;
                    if (moto.Tanque != null && moto.Tanque.Vazio) { moto.Tanque.litros = 5f; moto.LigarMotor(); }
                    controle = InputSystem.AddDevice<Gamepad>();
                    cam = Camera.main;
                    Directory.CreateDirectory(Pasta);
                    ultimaPos = moto.transform.position;
                    alvo = 1;
                    etapa = 0;
                    maxY = ultimaPos.y;
                    return;
                }

                float dt = Time.deltaTime;
                tempo += dt;
                var p = moto.transform.position;
                dist += Plano(p - ultimaPos).magnitude;
                ultimaPos = p;
                maxY = Mathf.Max(maxY, p.y);
                vel = Mathf.Max(vel, moto.SpeedKmh);
                if (moto.Fallen) { Concluir(false, "queda", p); return; }
                if (p.y < -10f) { Concluir(false, "fora do piso", p); return; }

                int antes = alvo;
                while (alvo < caminho.Count - 1)
                {
                    var chegada = Plano(caminho[alvo] - p);
                    var segmento = Plano(caminho[alvo] - caminho[alvo - 1]);
                    if (chegada.sqrMagnitude >= 1.0f && Vector3.Dot(chegada, segmento) > 0f) break;
                    alvo++;
                }
                if (antes != alvo) semProgresso = 0f;
                else semProgresso += dt;

                var destino = caminho[alvo];
                if (alvo == caminho.Count - 1 && Plano(destino - p).magnitude < 2.5f)
                {
                    Concluir(maxY > alturaMinima, "fim do percurso", p);
                    return;
                }

                var ateAlvo = Plano(destino - p);
                float adiante = 2.0f - ateAlvo.magnitude;
                for (int i = alvo + 1; adiante > 0f && i < caminho.Count; i++)
                {
                    var segmento = caminho[i] - destino;
                    float metros = Plano(segmento).magnitude;
                    if (metros < .01f) continue;
                    destino += segmento * Mathf.Min(adiante / metros, 1f);
                    adiante -= metros;
                }

                float erro = Vector3.SignedAngle(Plano(moto.transform.forward), Plano(destino - p), Vector3.up);
                float velocidadeAlvo = Mathf.Abs(erro) > 24f ? 8f : 13f;
                if (p.x < favelaEntradaX) velocidadeAlvo = 24f;
                float acelerador = Mathf.Clamp01((velocidadeAlvo - moto.SpeedKmh) * .18f);
                if (moto.SpeedKmh < 3f) acelerador = Mathf.Max(acelerador, .65f);
                InputSystem.QueueStateEvent(controle, new GamepadState
                {
                    leftStick = new Vector2(Mathf.Clamp(erro / 28f, -1f, 1f), 0f),
                    rightTrigger = acelerador,
                    leftTrigger = Mathf.Clamp01((moto.SpeedKmh - velocidadeAlvo - 2f) * .1f)
                });
                if (fotos < 3 && tempo > 6f + fotos * 14f) Foto("rua_" + (++fotos));
                if (semProgresso > 12f || tempo > tempoMaximo) Concluir(false, $"sem progresso rumo a {caminho[alvo]:F1} (ponto {alvo}/{caminho.Count}, erro {erro:0}°)", p);
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static float Comprimento(List<Vector3> c) { float s = 0; for (int i = 1; i < c.Count; i++) s += Vector3.Distance(c[i - 1], c[i]); return s; }
        static Vector3 Plano(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void Concluir(bool chegou, string motivo, Vector3 pos)
        {
            rel.Insert(0, $"{(chegou ? "PASSOU" : "FALHOU")} — {motivo} em {pos:F1}; {tempo:0} s, {dist:0} m rodados, altura máxima {maxY:0.0} m, velocidade máxima {vel:0} km/h.\n");
            Foto("fim");
            Finalizar(chegou ? 0 : 1);
        }

        static void Foto(string nome)
        {
            if (cam == null) return;
            if (rt == null) rt = new RenderTexture(1280, 720, 24);
            var antes = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = antes;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(Pasta, nome + ".png"), t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            if (controle != null && controle.added) InputSystem.RemoveDevice(controle);
            SessionState.EraseBool(Chave);
            Directory.CreateDirectory(Pasta);
            File.WriteAllText(Path.Combine(Pasta, "relatorio.txt"), rel.ToString());
            Debug.Log("[KxTesteFavela]\n" + rel);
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
            KxFotoCicloPrefs.Devolver(ArqPrefs);
            EditorApplication.Exit(codigo);
        }
    }
}
