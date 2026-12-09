#if UNITY_EDITOR
// KxMotos - exporta a frente das 6 motos EXATAMENTE como o jogo monta (KxGame.MontarMoto), para a
// varredura de direção no Blender (ArtSources/KxBlender/kx_direcao_unity.py).
//
// Para cada moto grava Logs/direcao/<tipo>.bin com todas as malhas sob o leanPivot (sem o piloto),
// no espaço do leanPivot, já com o esqueleto avaliado (BakeMesh), e por vértice o peso dos ossos que
// estão dentro do conjunto de direção (0 = preso no quadro, 1 = vira 100% com o guidão).
// Também grava a coluna (posição/eixo do steerPivot) e o batente visual que o jogo aplica.
//
// Uso (cópia de QA, fora do projeto de trabalho):
//   Unity -batchmode -projectPath <copia> -executeMethod KxExportarDirecao.Batch -logFile <log>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class KxExportarDirecao : MonoBehaviour
{
    const string Flag = "kx_exportar_direcao";
    const BindingFlags B = BindingFlags.NonPublic | BindingFlags.Instance;

    public static void Batch()
    {
        PlayerSettings.companyName = "kx-validacao-local"; PlayerSettings.productName = "KxMotos-Direcao";
        KxGame.ModoCidade = false; KxGame.MotoEscolhida = 0;
        SessionState.SetBool(Flag, true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Inicio() { if (SessionState.GetBool(Flag, false)) new GameObject("Exportar direção").AddComponent<KxExportarDirecao>(); }

    static void Str(BinaryWriter w, string s) { var b = Encoding.UTF8.GetBytes(s ?? ""); w.Write(b.Length); w.Write(b); }

    static string Caminho(Transform t, Transform raiz)
    {
        var sb = new StringBuilder(t.name);
        for (var p = t.parent; p != null && p != raiz; p = p.parent) sb.Insert(0, p.name + "/");
        return sb.ToString();
    }

    IEnumerator Start()
    {
        float limite = Time.realtimeSinceStartup + 180f;
        while (KxGame.Instance == null || KxGame.Instance.LocalMoto == null)
        {
            if (Time.realtimeSinceStartup > limite) { Debug.LogError("[KxExportarDirecao] o jogo não montou a moto inicial"); SessionState.EraseBool(Flag); EditorApplication.Exit(2); yield break; }
            yield return null;
        }
        Directory.CreateDirectory("Logs/direcao");
        var resumo = new StringBuilder();
        for (int tipo = 0; tipo < 6; tipo++)
        {
            try { typeof(KxGame).GetMethod("MontarMoto", B).Invoke(KxGame.Instance, new object[] { tipo }); }
            catch (Exception e) { resumo.AppendLine(tipo + " FALHOU ao montar: " + (e.InnerException ?? e).Message); continue; }
            yield return null;
            var m = KxGame.Instance.LocalMoto;
            m.enabled = false; if (m.input != null) m.input.enabled = false;
            var rb = m.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
            m.ResetTo(Vector3.up * .05f, Quaternion.identity);
            yield return null;
            var pivot = m.leanPivot; var steer = m.steerPivot;
            if (steer != null) steer.localRotation = Quaternion.identity;
            // suspensão e balança na posição de montagem (o teste é só da direção)
            Transform fa = m.wheelVisuals != null && m.wheelVisuals.Length > 0 ? m.wheelVisuals[0] : null;
            Transform ra = m.wheelVisuals != null && m.wheelVisuals.Length > 1 ? m.wheelVisuals[1] : null;
            var lista = new List<Renderer>();
            foreach (var r in pivot.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
                if (r.GetComponentInParent<Rider>() != null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                lista.Add(r);
            }
            var f = new BinaryWriter(File.Open("Logs/direcao/" + tipo + ".bin", FileMode.Create));
            f.Write(0x4B584452); // "KXDR"
            Str(f, KxGame.MotoNomes[tipo]);
            Vector3 sp = steer != null ? steer.localPosition : Vector3.zero, sa = m.steerAxis.normalized;
            f.Write(sp.x); f.Write(sp.y); f.Write(sp.z); f.Write(sa.x); f.Write(sa.y); f.Write(sa.z);
            f.Write(m.batenteDirecao);
            f.Write(lista.Count);
            int totalV = 0, mov = 0;
            foreach (var r in lista)
            {
                Mesh mesh = null; bool baked = false; float[] w = null;
                var M = pivot.worldToLocalMatrix * r.transform.localToWorldMatrix;
                if (r is SkinnedMeshRenderer sk)
                {
                    mesh = new Mesh(); sk.BakeMesh(mesh, true); baked = true;
                    var src = sk.sharedMesh; var bones = sk.bones;
                    var dentro = new bool[bones.Length];
                    for (int i = 0; i < bones.Length; i++) dentro[i] = steer != null && bones[i] != null && bones[i].IsChildOf(steer);
                    w = new float[mesh.vertexCount];
                    var bpv = src.GetBonesPerVertex(); var bw = src.GetAllBoneWeights();
                    if (bpv.Length == w.Length)
                    {
                        int k = 0;
                        for (int v = 0; v < w.Length; v++)
                        {
                            float s = 0f;
                            for (int j = 0; j < bpv[v]; j++, k++) { var b = bw[k]; if (b.boneIndex < dentro.Length && dentro[b.boneIndex]) s += b.weight; }
                            w[v] = s;
                        }
                    }
                    else { bool d = steer != null && r.transform.IsChildOf(steer); for (int v = 0; v < w.Length; v++) w[v] = d ? 1f : 0f; }
                    // BakeMesh devolve no espaço do próprio renderer, sem a escala dele (useScale=true já aplica)
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>(); if (mf != null) mesh = mf.sharedMesh;
                    if (mesh != null)
                    {
                        w = new float[mesh.vertexCount];
                        bool d = steer != null && r.transform.IsChildOf(steer);
                        for (int v = 0; v < w.Length; v++) w[v] = d ? 1f : 0f;
                    }
                }
                int cls = fa != null && r.transform.IsChildOf(fa) ? 2 : ra != null && r.transform.IsChildOf(ra) ? 3 : 0;
                Str(f, r.name); Str(f, Caminho(r.transform, pivot));
                var mats = new List<string>(); foreach (var mt in r.sharedMaterials) mats.Add(mt != null ? mt.name : "");
                Str(f, string.Join("|", mats));
                f.Write(cls);
                if (mesh == null || !mesh.isReadable) { f.Write(0); f.Write(0); if (baked) Destroy(mesh); continue; }
                var vs = mesh.vertices;
                f.Write(vs.Length);
                for (int i = 0; i < vs.Length; i++) { var p = M.MultiplyPoint3x4(vs[i]); f.Write(p.x); f.Write(p.y); f.Write(p.z); }
                for (int i = 0; i < vs.Length; i++) { f.Write(w[i]); if (w[i] > .5f) mov++; }
                var tris = new List<int>();
                for (int s = 0; s < mesh.subMeshCount; s++) tris.AddRange(mesh.GetTriangles(s));
                f.Write(tris.Count / 3);
                foreach (var t in tris) f.Write(t);
                totalV += vs.Length;
                if (baked) Destroy(mesh);
            }
            f.Close();
            resumo.AppendLine(tipo + " " + KxGame.MotoNomes[tipo] + " renderers=" + lista.Count + " vertices=" + totalV + " moveis=" + mov +
                              " coluna=" + sp.ToString("F4") + " eixo=" + sa.ToString("F4") + " batente=" + m.batenteDirecao);
        }
        File.WriteAllText("Logs/direcao/resumo.txt", resumo.ToString());
        Debug.Log("[KxExportarDirecao]\n" + resumo);
        SessionState.EraseBool(Flag);
        EditorApplication.Exit(0);
    }
}
#endif
