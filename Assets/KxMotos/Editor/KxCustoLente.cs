using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Custo das lentes isolado do resto do jogo: cena vazia, uma lente por vez ocupando a tela (pior caso) e do tamanho que tem
    /// a uns 4 m, tudo aceso. Intercala com e sem a lente e fica com o menor tempo de cada caso.
    /// -executeMethod KxMotos.EditorTools.KxCustoLente.Batch → Logs/Visual/custo_lente.txt
    /// </summary>
    public static class KxCustoLente
    {
        public static void Batch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sol = new GameObject("sol").AddComponent<Light>(); sol.type = LightType.Directional; sol.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            var cam = new GameObject("cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.nearClipPlane = .02f; cam.fieldOfView = 30f;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.DefaultHDR); rt.Create(); cam.targetTexture = rt;
            var ls = JsonUtility.FromJson<KxIluminacaoMoto.ListaLampadas>(Resources.Load<TextAsset>("Optica/lampadas").text).lampadas.Where(l => (l.variante == "" || l.variante == "original") && l.parte == 0).ToArray();
            var sb = new StringBuilder(); double somaTela = 0, somaLonge = 0; int n = 0;
            foreach (var l in ls)
            {
                var malha = Resources.Load<Mesh>("Optica/" + l.malha); var mat = KxIluminacaoMoto.CriarMaterial(l); if (malha == null || mat == null) continue;
                mat.SetVector("_KxA", new Vector4(1, 1, 1, 1)); mat.SetVector("_KxTom", Vector4.one);
                var go = new GameObject("lente"); go.AddComponent<MeshFilter>().sharedMesh = malha; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
                var M = new Matrix4x4(); M.SetRow(0, l.m0); M.SetRow(1, l.m1); M.SetRow(2, l.m2); M.SetRow(3, new Vector4(0, 0, 0, 1)); var I = M.inverse;
                // no espaço da peça; a lente pode estar em escala 100 (peça em cm): tudo relativo ao tamanho dela
                Vector3 c = I.MultiplyPoint3x4(Vector3.zero), fora = (I.MultiplyPoint3x4(new Vector3(0, 0, 100)) - c) * 10f, cima = I.MultiplyVector(Vector3.up) * 1000f; float metro = fora.magnitude;
                double Medir(float dist, float passos)
                {
                    mat.SetVector("_KxB", new Vector4(1, 1, 1, passos)); cam.nearClipPlane = .02f * metro; cam.farClipPlane = 20f * metro;
                    cam.transform.SetPositionAndRotation(c + fora * dist, Quaternion.LookRotation(-fora * 1e3f, cima * 1e3f));
                    double com = 1e9, sem = 1e9;
                    for (int v = 0; v < 7; v++) { r.enabled = true; com = Math.Min(com, Tempo(cam, rt)); r.enabled = false; sem = Math.Min(sem, Tempo(cam, rt)); }
                    return com - sem;
                }
                // l.tamanho em mm: enche a tela na menor dimensão
                float perto = Mathf.Clamp(Mathf.Max(l.tamanho.x / 1.78f, l.tamanho.y) / 1000f / (2f * Mathf.Tan(15f * Mathf.Deg2Rad)) * 1.02f, .05f, 2f);
                double a = Medir(perto, 56f), b = Medir(4f, 50f); somaTela += a; somaLonge += b; n++;
                sb.AppendLine($"{l.moto} {l.nome,-10} {l.layout,-14} tela cheia {a:0.000} ms   a 4 m {b:0.000} ms");
                UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(mat);
            }
            sb.Insert(0, $"{n} lentes; média tela cheia {somaTela / n:0.000} ms; soma a 4 m {somaLonge:0.000} ms (1920x1080, {SystemInfo.graphicsDeviceName})\n");
            Directory.CreateDirectory("Logs/Visual"); File.WriteAllText("Logs/Visual/custo_lente.txt", sb.ToString()); UnityEngine.Debug.Log(sb); EditorApplication.Exit(0);
        }
        static double Tempo(Camera cam, RenderTexture rt)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBAHalf, false); var w = new Stopwatch();
            for (int i = 0; i < 24; i++)
            {
                if (i == 6) w.Start(); cam.Render();
                if (i == 5 || i == 23) { RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); RenderTexture.active = null; }
            }
            w.Stop(); UnityEngine.Object.DestroyImmediate(t); return w.Elapsed.TotalMilliseconds / 18.0;
        }
    }
}
