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
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Confere o MotocaLoko no jogo rodando depois da mudança de proporção: Avatar Humanoid montado pelo Rider, ciclos a
    /// pé (parado, andar, correr, strafe e de costas) amostrados quadro a quadro, e a queda com ragdoll até levantar.
    /// Mede pés no chão, joelhos dobrando para a frente e juntas do ragdoll sem esticar; tira fotos.
    /// Uso (cópia de QA, com placa de vídeo):
    ///   Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxTesteProporcaoVivo.Batch
    ///             -kxSaida &lt;pasta&gt; -kxTag antes|depois -logFile &lt;log&gt;
    /// </summary>
    [InitializeOnLoad]
    public static class KxTesteProporcaoVivo
    {
        const string Chave = "kx.teste.proporcao.vivo";
        const BindingFlags Privado = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly CultureInfo inv = CultureInfo.InvariantCulture;

        static int fase, quadro, ultimoQuadro = -1;
        static string saida, tag;
        static Rider piloto;
        static MotoController moto;
        static Camera cam;
        static readonly StringBuilder rel = new StringBuilder();
        static float inicioQueda, maiorEstiramento, menorAlturaQuadril = float.MaxValue;
        static bool levantou, temNaN;
        static readonly List<(Transform a, Transform b, float L)> pares = new List<(Transform, Transform, float)>();

        static KxTesteProporcaoVivo()
        {
            if (!SessionState.GetBool(Chave, false)) return;
            KxGame.ModoCidade = false;
            EditorApplication.update += Executar;
        }

        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Execute em uma cópia de QA em batchmode.");
            KxGame.ModoCidade = false;
            SessionState.SetBool(Chave, true);
            EditorApplication.update -= Executar;
            EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        static T Campo<T>(string nome) => (T)typeof(Rider).GetField(nome, Privado).GetValue(piloto);
        static void Chamar(string nome, params object[] args) => typeof(Rider).GetMethod(nome, Privado).Invoke(piloto, args);
        static string Estado() => typeof(Rider).GetField("state", Privado).GetValue(piloto).ToString();

        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimoQuadro) return;
            ultimoQuadro = Time.frameCount;
            try
            {
                if (KxGame.Instance == null || KxGame.Instance.LocalMoto == null || Rider.Instance == null) return;
                if (saida == null)
                {
                    var args = Environment.GetCommandLineArgs();
                    int i = Array.IndexOf(args, "-kxSaida"), j = Array.IndexOf(args, "-kxTag");
                    saida = Path.GetFullPath(i >= 0 && i + 1 < args.Length ? args[i + 1] : "Logs/Proporcao");
                    tag = j >= 0 && j + 1 < args.Length ? args[j + 1] : "teste";
                    Directory.CreateDirectory(saida);
                    Time.captureFramerate = 60;
                    moto = KxGame.Instance.LocalMoto;
                    piloto = Rider.Instance;
                    piloto.ForceRide();
                }
                quadro++;
                switch (fase)
                {
                    case 0:   // montado, assentando
                        if (quadro < 40) return;
                        Locomocao();
                        // grava já a parte a pé: o relatório não depende de a queda terminar
                        try { File.WriteAllText(Path.Combine(saida, $"vivo_{tag}.txt"), rel.ToString()); } catch (IOException) { }
                        fase = 1; quadro = 0;
                        piloto.enabled = true;
                        piloto.ForceRide();
                        return;
                    case 1:   // de volta na moto, depois a queda
                        if (quadro < 40) return;
                        PrepararQueda();
                        Chamar("Throw", false);
                        inicioQueda = Time.time;
                        fase = 2; quadro = 0;
                        return;
                    case 2:
                        AcompanharQueda();
                        return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Finalizar(1);
            }
        }

        // ------------------------------------------------------------------ a pé (Avatar Humanoid)
        static void Locomocao()
        {
            var avatar = Campo<Animator>("anim");
            rel.AppendLine($"[{tag}] Avatar: {(avatar != null && avatar.avatar != null ? avatar.avatar.name : "nenhum")}, humano {avatar?.avatar?.isHuman}, válido {avatar?.avatar?.isValid}, animações {Campo<bool>("hasAnim")}");
            piloto.FicarAPe(moto.transform.position + moto.transform.right * 3f, moto.transform.eulerAngles.y);
            // o teste dirige o mixer sozinho (o Rider fica parado enquanto isso)
            piloto.enabled = false;
            var anim = Campo<Animator>("anim");
            anim.enabled = true;
            var graph = Campo<PlayableGraph>("graph");
            var mixer = Campo<AnimationMixerPlayable>("mixer");
            var clips = Campo<AnimationClipPlayable[]>("clipPlay");
            var loco = Campo<AnimationClip[]>("locoClips");
            Transform model = Campo<Transform>("model");
            float origemSola = Campo<float>("originToSole");
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh != null);
            Transform thighL = Campo<Transform>("thighL"), calfL = Campo<Transform>("calfL"), footL = Campo<Transform>("footL");
            Transform thighR = Campo<Transform>("thighR"), calfR = Campo<Transform>("calfR"), footR = Campo<Transform>("footR");
            Transform upL = Campo<Transform>("upL"), loL = Campo<Transform>("loL"), handL = Campo<Transform>("handL");
            model.SetPositionAndRotation(new Vector3(0f, 50f, 0f), Quaternion.identity);   // longe de tudo
            float chao = model.position.y - origemSola;

            var nomes = new[] { ("parado", 0), ("andar", 1), ("correr", 2), ("strafe_esq", 3), ("strafe_dir", 5), ("andar_tras", 7), ("correr_tras", 8) };
            rel.AppendLine("ciclo;clipe;pe_mais_baixo_mm(min/max);joelho_flexao_graus(min/max);joelho_para_tras;cotovelo_flexao(min/max)");
            foreach (var (nome, slot) in nomes)
            {
                for (int i = 0; i < clips.Length; i++) mixer.SetInputWeight(i, i == slot ? 1f : 0f);
                var clip = loco[slot];
                float peMin = float.MaxValue, peMax = float.MinValue, jMin = 999f, jMax = -999f, cMin = 999f, cMax = -999f;
                int paraTras = 0;
                const int N = 24;
                for (int k = 0; k < N; k++)
                {
                    clips[slot].SetTime(clip.length * k / N);
                    graph.Evaluate(0f);
                    float sola = Sola(skin) - chao;
                    peMin = Mathf.Min(peMin, sola); peMax = Mathf.Max(peMax, sola);
                    foreach (var (th, ca, ft) in new[] { (thighL, calfL, footL), (thighR, calfR, footR) })
                    {
                        float flex = Vector3.Angle(ca.position - th.position, ft.position - ca.position);
                        jMin = Mathf.Min(jMin, flex); jMax = Mathf.Max(jMax, flex);
                        // joelho dobrado tem de apontar para a frente do corpo
                        Vector3 meio = (th.position + ft.position) * .5f;
                        if (flex > 15f && Vector3.Dot(ca.position - meio, model.forward) < 0f) paraTras++;
                    }
                    float cot = Vector3.Angle(loL.position - upL.position, handL.position - loL.position);
                    cMin = Mathf.Min(cMin, cot); cMax = Mathf.Max(cMax, cot);
                    if (k == N / 4 && nome != "parado") Fotos($"ape_{nome}", model.position + Vector3.up * .9f, .95f, model);
                    if (k == 0 && nome == "parado") Fotos("ape_parado", model.position + Vector3.up * .9f, .95f, model);
                }
                rel.AppendLine(string.Format(inv, "{0};{1};{2:F0}/{3:F0};{4:F0}/{5:F0};{6};{7:F0}/{8:F0}",
                    nome, clip.name, peMin * 1000f, peMax * 1000f, jMin, jMax, paraTras, cMin, cMax));
            }
            for (int i = 0; i < clips.Length; i++) mixer.SetInputWeight(i, i == 0 ? 1f : 0f);
        }

        static float Sola(SkinnedMeshRenderer skin)
        {
            var m = skin.sharedMesh; var v = m.vertices; var bp = m.bindposes; var bs = skin.bones;
            var porV = m.GetBonesPerVertex(); var pesos = m.GetAllBoneWeights();
            var mat = new Matrix4x4[bs.Length];
            for (int i = 0; i < bs.Length; i++) mat[i] = bs[i].localToWorldMatrix * bp[i];
            float min = float.MaxValue; int k = 0;
            for (int i = 0; i < v.Length; i++)
            {
                float y = 0f;
                for (int j = 0; j < porV[i]; j++, k++) y += pesos[k].weight * mat[pesos[k].boneIndex].MultiplyPoint3x4(v[i]).y;
                if (y < min) min = y;
            }
            return min;
        }

        // ------------------------------------------------------------------ queda
        static void PrepararQueda()
        {
            pares.Clear();
            var nomes = new[] { ("upL", "loL"), ("loL", "handL"), ("upR", "loR"), ("loR", "handR"), ("thighL", "calfL"), ("calfL", "footL"),
                                ("thighR", "calfR"), ("calfR", "footR"), ("pelvis", "spine1"), ("spine1", "head") };
            foreach (var (a, b) in nomes)
            {
                Transform ta = Campo<Transform>(a), tb = Campo<Transform>(b);
                pares.Add((ta, tb, (ta.position - tb.position).magnitude));
            }
            rel.AppendLine(string.Format(inv, "[{0}] queda: corpos do ragdoll {1}", tag, piloto.GetComponentsInChildren<Rigidbody>(true).Length));
        }

        static void AcompanharQueda()
        {
            float t = Time.time - inicioQueda;
            foreach (var (a, b, L) in pares)
            {
                float d = (a.position - b.position).magnitude;
                if (float.IsNaN(d) || float.IsInfinity(d)) temNaN = true;
                else if (Estado() == "Thrown") maiorEstiramento = Mathf.Max(maiorEstiramento, Mathf.Abs(d / L - 1f));
            }
            Transform pelvis = Campo<Transform>("pelvis");
            if (Estado() == "Thrown")
            {
                // chão: o primeiro acerto abaixo da pelve que não seja do próprio piloto (colisores do ragdoll)
                float chao = float.NaN;
                foreach (var h in Physics.RaycastAll(pelvis.position + Vector3.up, Vector3.down, 6f).OrderBy(x => x.distance))
                    if (!h.collider.transform.IsChildOf(piloto.transform)) { chao = h.point.y; break; }
                if (!float.IsNaN(chao)) menorAlturaQuadril = Mathf.Min(menorAlturaQuadril, pelvis.position.y - chao);
            }
            if (quadro == 150) Fotos("queda", pelvis.position, 1.0f, null);   // 2,5 s depois do arremesso
            if (Estado() == "Walking" && !levantou) { levantou = true; quadroLevantou = quadro; }
            if (levantou && quadro == quadroLevantou + 30)
                Fotos("levantou", Campo<Transform>("model").position + Vector3.up * .9f, .95f, Campo<Transform>("model"));
            if (levantou && quadro > quadroLevantou + 30 || t > 14f)
            {
                rel.AppendLine(string.Format(inv,
                    "[{0}] queda: maior estiramento das juntas durante o ragdoll {1:P1}; NaN {2}; quadril chegou a {3:F2} m do chão; levantou e voltou a andar: {4} ({5:F1} s)",
                    tag, maiorEstiramento, temNaN, menorAlturaQuadril, levantou, quadroLevantou / 60f));
                Finalizar(temNaN || !levantou ? 1 : 0);
            }
        }
        static int quadroLevantou;

        // ------------------------------------------------------------------ fotos
        static void Fotos(string nome, Vector3 alvo, float tamanho, Transform frente)
        {
            Vector3 f = frente != null ? frente.forward : Vector3.forward, r = frente != null ? frente.right : Vector3.right;
            Foto($"{tag}_{nome}_lado", alvo, -r, tamanho);
            Foto($"{tag}_{nome}_frente", alvo, f, tamanho);
        }

        static void Foto(string arquivo, Vector3 alvo, Vector3 rumo, float tamanho)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (cam == null)
            {
                cam = new GameObject("Camera da proporção").AddComponent<Camera>();
                cam.enabled = false; cam.orthographic = true; cam.nearClipPlane = .05f; cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.82f, .84f, .87f); cam.allowMSAA = false;
            }
            const int w = 800, h = 900;
            cam.aspect = (float)w / h; cam.orthographicSize = tamanho;
            cam.transform.SetPositionAndRotation(alvo + rumo.normalized * 6f, Quaternion.LookRotation(-rumo.normalized, Vector3.up));
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var cpu = new Texture2D(w, h, TextureFormat.RGB24, false);
            var anterior = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                if (GraphicsSettings.currentRenderPipeline == null) cam.Render();
                else RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                cpu.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); cpu.Apply(false);
                File.WriteAllBytes(Path.Combine(saida, arquivo + ".png"), cpu.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = null; RenderTexture.active = anterior;
                RenderTexture.ReleaseTemporary(rt); Object.Destroy(cpu);
            }
        }

        static void Finalizar(int codigo)
        {
            EditorApplication.update -= Executar;
            SessionState.EraseBool(Chave);
            try { File.WriteAllText(Path.Combine(saida, $"vivo_{tag}.txt"), rel.ToString()); } catch (IOException) { }
            Debug.Log(rel.ToString());
            EditorApplication.Exit(codigo);
        }
    }
}
