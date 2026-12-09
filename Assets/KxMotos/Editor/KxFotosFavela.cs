using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Fotos da favela Mineradora nos mesmos pontos dos prints de docs/favela_mineradora_bugs (01 a 09), com o JOGO rodando:
    /// a moto é posta em cada ponto (coordenadas locais da favela, no piso achado por raio) e a câmera de perseguição
    /// enquadra como no jogo. A imagem é o último quadro do jogo (com a grama 3D, que uma renderização avulsa não desenha).
    /// Uso (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxFotosFavela.Batch
    ///   [-kxSaida pasta] [-kxHora 10] -logFile &lt;log&gt;   (padrão: docs/favela_mineradora_bugs/depois, 10 h)
    /// PlayerPrefs do jogo guardados e devolvidos depois de sair do Play.
    /// </summary>
    [InitializeOnLoad]
    public static class KxFotosFavela
    {
        const string Chave = "kx.fotos.favela", ChaveFim = "kx.fotos.favela.fim";
        const string ArqPrefs = "Logs/Visual/prefs_salvos_fotos_favela.txt";
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Pontos dos prints (x, y aproximado do piso, z na favela; rumo em graus, 0 = norte/+z, 90 = leste/+x), lidos dos
        /// minimapas dos prints: rumo pela posição do "N" e posição pelo telhado da quadra (o rumo até a garagem confere);
        /// 06 e 07 pelos murais que aparecem neles ("BOND DO 15" e "QUEBRADA SHOP", qs_graf_10).
        /// </summary>
        public static readonly (string nome, float x, float y, float z, float rumo)[] Poses =
        {
            ("01_entrada_vista_da_rua", -226f, -6.1f, -53.5f, 84f),
            ("02_lado_da_entrada_morro", -193f, -6.1f, -65.5f, 47f),
            ("03_morro_cortando_estrutura", -97.8f, 6.4f, -53.5f, 101f),
            ("04_beco_terminando_no_morro", -14.5f, 31.7f, -92.4f, 146f),
            ("05_morro_dentro_casas_fundo_aberto", -10f, 31.7f, -88f, 113f),
            ("06_beco_morro_quadra", -38.6f, 24.1f, -52.5f, 356f),
            ("07_mural_quebrada_shop_postes", -41f, 24.3f, -68f, 300f),
            ("08_rua_saida_borda_morro", -70.3f, 24.1f, -16.6f, 294f),
            ("09_quadra_concreto_em_volta", -74.3f, 26f, 6.1f, 35f),
        };

        static string saida; static float hora = 10f;
        static int ultimoQuadro = -1, indice, espera;
        static RenderTexture rt; static Camera cam;
        static readonly StringBuilder rel = new StringBuilder();

        static KxFotosFavela()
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
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || !KxMapas.Pronto || KxCicloDia.Instance == null) return;
                if (saida == null) { Iniciar(); return; }
                Passo();
            }
            catch (Exception ex) { Debug.LogException(ex); rel.AppendLine("ERRO: " + ex); Finalizar(1); }
        }

        static void Iniciar()
        {
            var args = Environment.GetCommandLineArgs();
            int s = Array.IndexOf(args, "-kxSaida"), h = Array.IndexOf(args, "-kxHora");
            saida = Path.GetFullPath(s >= 0 && s + 1 < args.Length ? args[s + 1] : "docs/favela_mineradora_bugs/depois");
            if (h >= 0 && h + 1 < args.Length) hora = float.Parse(args[h + 1], inv);
            Directory.CreateDirectory(saida);
            Gfx.ApplyPreset(3);
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            Texture.streamingTextureForceLoadAll = true;
            KxCicloDia.HoraFixa = hora; KxCicloDia.Hora = hora; KxCicloDia.Instance.ForcarAtualizacao();
            cam = Camera.main;
            rt = new RenderTexture(1920, 1080, 24) { name = "FotoFavela" };
            cam.targetTexture = rt;
            rel.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm} — fotos da favela às {hora:0.0} h, 1920x1080 Ultra");
            espera = 0;
        }

        static void Passo()
        {
            if (indice >= Poses.Length) { Finalizar(0); return; }
            var (nome, x, y, z, rumo) = Poses[indice];
            var moto = KxGame.Instance.LocalMoto;
            var rb = moto.GetComponent<Rigidbody>();
            espera++;
            if (espera == 1)
            {
                var fav = Object.FindAnyObjectByType<KxFavelaTeste>();
                if (fav == null) throw new InvalidOperationException("KxFavela_Mineradora não está na cena");
                var p = fav.transform.TransformPoint(new Vector3(x, y, z));
                // piso: o primeiro chão (virado para cima) logo abaixo do ponto
                if (Physics.Raycast(p + Vector3.up * 2.2f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f)
                    p = hit.point;
                else rel.AppendLine($"{nome}: sem piso achado por raio em {p:F1}");
                if (rb != null) rb.isKinematic = false;
                Rider.Instance?.ForceRide();
                moto.ResetTo(p + Vector3.up * .15f, Quaternion.Euler(0f, rumo, 0f));
                if (rb != null) rb.isKinematic = true;
                var chase = cam.GetComponent<ChaseCamera>();
                if (chase != null) { chase.enabled = true; chase.Snap(); }
                rel.AppendLine($"{nome}: moto em {p:F2} (mundo), rumo {rumo:0}°");
            }
            if (espera < 90) return;
            Foto(nome);
            indice++; espera = 0;
        }

        static void Foto(string nome)
        {
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(saida, nome + ".png"), t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            KxCicloDia.HoraFixa = -1f;
            try { if (cam != null) cam.targetTexture = null; } catch { }
            try { File.WriteAllText(Path.Combine(saida ?? "Logs/Visual", "fotos.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log("[KxFotosFavela]\n" + rel);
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
