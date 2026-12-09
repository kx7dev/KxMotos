using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Garagens do mapa Projeto Grau 2 (LocaisMapa.cs): com o jogo rodando, para cada garagem puxa a moto do jogador,
    /// confere se ela apareceu no ponto "Nasce/Spawna aqui" e no rumo certo, tira uma foto do ícone e guarda a moto
    /// de novo (tem de dar certo trazendo a moto até o ícone). Relatório em Logs/Visual/garagens/relatorio.txt.
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteGaragens.Batch -logFile &lt;log&gt;
    /// PlayerPrefs do jogo guardados e devolvidos (KxFotoCicloPrefs).
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteGaragens
    {
        const string Chave = "kx.teste.garagens", ChaveFim = "kx.teste.garagens.fim";
        const string ArqPrefs = "Logs/Visual/prefs_salvos_garagens.txt";
        static int ultimoQuadro = -1, etapa = -1, espera, indice, falhas;
        static Locais.Local[] garagens;
        static readonly StringBuilder rel = new StringBuilder();
        static Camera cam; static RenderTexture rt;

        static KxTesteGaragens()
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

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                var jogo = KxGame.Instance;
                if (jogo == null || jogo.LocalMoto == null || !KxMapas.Pronto) return;
                if (etapa < 0)
                {
                    garagens = Locais.Todos.Where(l => l.tipo == Locais.Tipo.Garagem).ToArray();
                    rel.AppendLine($"garagens no mapa: {garagens.Length}");
                    if (garagens.Length == 0) { falhas++; Finalizar(); return; }
                    cam = Camera.main; rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt;
                    var chase = cam.GetComponent<ChaseCamera>(); if (chase != null) chase.enabled = false;
                    Directory.CreateDirectory("Logs/Visual/garagens");
                    etapa = 0; espera = 0; return;
                }
                if (indice >= garagens.Length) { Finalizar(); return; }
                var g = garagens[indice];
                var moto = jogo.LocalMoto;
                espera++;
                if (etapa == 0 && espera == 1)
                {
                    string erro = jogo.PuxarMoto(g, KxGame.MotoAtual);
                    if (erro != null) { rel.AppendLine($"{g.nome}: PUXAR falhou: {erro}"); falhas++; }
                }
                if (etapa == 0 && espera == 40)
                {
                    // conferência: posição e rumo da moto puxada (antes de cair/assentar demais)
                    float dist = Vector3.Distance(Flat(moto.transform.position), Flat(g.saida));
                    float rumo = moto.transform.eulerAngles.y;
                    float dRumo = Mathf.Abs(Mathf.DeltaAngle(rumo, g.yaw));
                    bool ok = dist < 1.0f && dRumo < 8f && !moto.Fallen;
                    if (!ok) falhas++;
                    rel.AppendLine($"{g.nome}: puxada {(ok ? "OK" : "FALHOU")} — a {dist:0.00} m do ponto de nascer, rumo {rumo:0} (esperado {g.yaw:0}, dif {dRumo:0.0}°), caída={moto.Fallen}, y={moto.transform.position.y:0.00} (ponto {g.saida.y:0.00})");
                    // foto: de trás da moto, olhando o ícone
                    Vector3 alvo = (g.centro + g.saida) * .5f + Vector3.up * 1.2f;
                    Vector3 dirFoto = (Flat(g.saida) - Flat(g.centro)).sqrMagnitude > .1f ? (Flat(g.saida) - Flat(g.centro)).normalized : Vector3.forward;
                    var olho = alvo + dirFoto * 7f + Quaternion.Euler(0, 90, 0) * dirFoto * 3f + Vector3.up * 1.5f;
                    cam.transform.SetPositionAndRotation(olho, Quaternion.LookRotation(alvo - olho));
                }
                if (etapa == 0 && espera == 44)
                {
                    var prev = RenderTexture.active; RenderTexture.active = rt;
                    var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes($"Logs/Visual/garagens/{indice + 1}_{g.nome.Replace(' ', '_')}.png", t.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(t);
                    // guardar: a moto está no ponto de nascer, ao lado do ícone
                    string erro = jogo.GuardarMoto(g);
                    bool ok = erro == null && moto.Guardada;
                    if (!ok) falhas++;
                    rel.AppendLine($"{g.nome}: guardar {(ok ? "OK" : "FALHOU: " + erro)}");
                    etapa = 1; espera = 0;
                }
                if (etapa == 1 && espera == 20) { indice++; etapa = 0; espera = 0; }
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); falhas++; Finalizar(); }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void Finalizar()
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            rel.Insert(0, (falhas == 0 ? "PASSOU" : $"FALHOU ({falhas})") + "\n");
            Directory.CreateDirectory("Logs/Visual/garagens");
            File.WriteAllText("Logs/Visual/garagens/relatorio.txt", rel.ToString());
            Debug.Log("[KxTesteGaragens]\n" + rel);
            try { if (cam != null) cam.targetTexture = null; } catch { }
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
            KxFotoCicloPrefs.Devolver(ArqPrefs);
            EditorApplication.Exit(codigo);
        }
    }
}
