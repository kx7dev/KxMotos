using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Levantamento dos escapamentos como o jogo monta (cópia de QA, batchmode): fotos de cada saída e a geometria de toda a
    /// moto no espaço do LeanPivot, com renderer, material e caminho, para o Blender medir trajeto, bocas e folgas.
    /// Saída: Logs/Escape/levantamento. Uso: -executeMethod KxMotos.KxEscapeLevantar.Batch [-kxMotos 0,3] [-kxVariantes 1] [-kxMalha 0]
    /// </summary>
    [InitializeOnLoad]
    public static class KxEscapeLevantar
    {
        const string Chave = "kx_escape_levantar", Fim = "kx_escape_levantar_fim";
        static int[] motos = { 0, 3, 4, 5, 6, 7, 8, 9 };
        static int idx, espera, ultimo = -1, variante; static bool pediu; static float t0;
        static string saida; static Camera cam; static RenderTexture rt;
        static readonly System.Text.StringBuilder rel = new System.Text.StringBuilder();

        static KxEscapeLevantar()
        {
            if (SessionState.GetInt(Fim, -1) >= 0) { EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetInt(Fim, 0)); return; }
            if (SessionState.GetBool(Chave, false)) { KxGame.ModoCidade = true; EditorApplication.update -= Executar; EditorApplication.update += Executar; }
        }
        static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Só em cópia de QA, batchmode.");
            if (PlayerSettings.productName != "KxMotos-Escape-QA") throw new InvalidOperationException("Preferências não isoladas.");
            KxGame.ModoCidade = true; PlayerPrefs.DeleteAll(); PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2);
            PlayerPrefs.SetInt("kx_moto", int.Parse((Arg("-kxMotos") ?? "0").Split(',')[0])); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true); EditorApplication.update -= Executar; EditorApplication.update += Executar;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
        }
        static void Executar()
        {
            if (!Application.isPlaying || Time.frameCount == ultimo) return; ultimo = Time.frameCount;
            try
            {
                var g = KxGame.Instance; if (g == null || g.LocalMoto == null || !KxMapas.Pronto) return;
                if (saida == null)
                {
                    if (Arg("-kxMotos") != null) motos = Arg("-kxMotos").Split(',').Select(int.Parse).ToArray();
                    saida = Path.GetFullPath("Logs/Escape/levantamento"); Directory.CreateDirectory(saida); Gfx.ApplyPreset(3);
                    cam = Camera.main; var ch = cam.GetComponent<ChaseCamera>(); if (ch != null) ch.enabled = false;
                    rt = new RenderTexture(1100, 800, 24, RenderTextureFormat.DefaultHDR); cam.targetTexture = rt; KxCicloDia.HoraFixa = 15f;
                }
                if (++espera < 60) return;
                if (idx >= motos.Length) { Acabar(0); return; }
                if (g.TrocandoMoto) return;
                if (KxGame.MotoAtual != motos[idx]) { if (!pediu) { pediu = true; t0 = Time.time; g.TrocarMoto(motos[idx]); } else if (Time.time - t0 > 30) { rel.AppendLine("não trocou " + motos[idx]); idx++; pediu = false; } espera = 40; return; }
                var m = g.LocalMoto; m.input.enabled = false; m.GetComponent<Rigidbody>().isKinematic = true;
                foreach (var r in Rider.Instance != null ? Rider.Instance.GetComponentsInChildren<Renderer>() : new Renderer[0]) r.enabled = false;
                if (Arg("-kxVariantes") != null)
                {
                    var mont = m.GetComponent<MotoMontagem>(); var s = mont.Encontrar(MotoSlot.Escape);
                    if (s == null || variante >= s.variantes.Count) { variante = 0; idx++; pediu = false; espera = 40; return; }
                    var v = s.variantes[variante]; if (s.exibida != v.id) { mont.Prever(s, v.id); espera = 50; return; }
                    rel.AppendLine($"moto {motos[idx]} variante {v.id}: boca {m.leanPivot.InverseTransformPoint(m.exhaust.transform.position):F4} dir {m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward):F3}");
                    Fotos(m, $"m{motos[idx]}_{v.id}", false); variante++; return;
                }
                Registrar(m, motos[idx]); Fotos(m, "m" + motos[idx], true); if (Arg("-kxMalha") != "0") Exportar(m, motos[idx]);
                idx++; pediu = false; espera = 40;
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO " + e); Acabar(1); }
        }
        static void Registrar(MotoController m, int k)
        {
            rel.AppendLine($"=== {k} {KxGame.MotoNomes[k]} pg2={MotoImportadaPG2.Modelo(k) != null} emissor {m.leanPivot.InverseTransformPoint(m.exhaust.transform.position):F4} dir {m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward):F4} raio {m.exhaust.raioBoca:F4} quadril {m.riderHip:F3} pe {m.riderPeg:F3}");
            foreach (var s in m.GetComponent<MotoMontagem>().Slots) { rel.AppendLine($"  slot {s.tipo}: {s.originais.Count} originais; variantes {string.Join(",", s.variantes.Select(v => v.id))}"); if (s.tipo == MotoSlot.Escape) foreach (var r in s.originais) rel.AppendLine("     " + MotoPecasSlots.Texto(r, m.leanPivot) + " | " + string.Join(";", r.sharedMaterials.Select(x => x?.name))); }
        }
        static void Fotos(MotoController m, string nome, bool completo)
        {
            var lp = m.leanPivot; var b = lp.InverseTransformPoint(m.exhaust.transform.position); var d = lp.InverseTransformDirection(m.exhaust.transform.forward);
            float lado = Mathf.Sign(b.x + .001f);
            void De(Vector3 olho, Vector3 alvo, float f, string suf)
            {
                var o = lp.TransformPoint(olho); var a = lp.TransformPoint(alvo); cam.transform.SetPositionAndRotation(o, Quaternion.LookRotation(a - o, Vector3.up)); cam.fieldOfView = f; cam.nearClipPlane = .02f; cam.Render();
                var ldr = RenderTexture.GetTemporary(1100, 800, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(rt, ldr); RenderTexture.active = ldr;
                var t = new Texture2D(1100, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1100, 800), 0, 0); t.Apply(); RenderTexture.active = null; RenderTexture.ReleaseTemporary(ldr);
                File.WriteAllBytes(Path.Combine(saida, nome + "_" + suf + ".jpg"), t.EncodeToJPG(88)); Object.DestroyImmediate(t);
            }
            if (completo) { De(new Vector3(3f, .75f, -.1f), new Vector3(0, .55f, 0), 36, "lado_d"); De(new Vector3(-3f, .75f, -.1f), new Vector3(0, .55f, 0), 36, "lado_e"); De(new Vector3(.5f, .9f, -2.4f), new Vector3(0, .5f, 0), 36, "tras"); De(new Vector3(1.1f, .12f, .2f), new Vector3(0, .3f, 0), 46, "baixo"); }
            De(b + d * .45f + new Vector3(.10f * lado, .06f, 0), b, 34, "boca"); De(b + d * .16f + new Vector3(.03f * lado, .02f, 0), b, 46, "dentro"); De(b + new Vector3(.75f * lado, .12f, -.25f), b + new Vector3(0, 0, .15f), 44, "perfil");
        }
        static void Exportar(MotoController m, int k)
        {
            using var w = new BinaryWriter(File.Create(Path.Combine(saida, $"m{k}.bin"))); var lista = new List<string>();
            foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Rider>() != null) continue;
                var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (mesh == null || !mesh.isReadable) { rel.AppendLine("  ilegível " + r.name); continue; }
                var v = r is SkinnedMeshRenderer s2 ? MotoPecasSlots.PoseSkin(s2) : mesh.vertices; var mat = m.leanPivot.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) continue; var tri = mesh.GetTriangles(s); if (tri.Length == 0) continue;
                    var map = new Dictionary<int, int>(); var vs = new List<Vector3>(); var ix = new int[tri.Length];
                    for (int i = 0; i < tri.Length; i++) { if (!map.TryGetValue(tri[i], out int id)) { id = vs.Count; map[tri[i]] = id; vs.Add(mat.MultiplyPoint3x4(v[tri[i]])); } ix[i] = id; }
                    var M = s < r.sharedMaterials.Length ? r.sharedMaterials[s] : null; string cam2 = MotoPecasSlots.Texto(r, m.leanPivot);
                    w.Write(cam2 + "|" + s + "|" + (M != null ? M.name : "-") + "|" + (M != null ? M.shader.name : "-")); w.Write(vs.Count); foreach (var p in vs) { w.Write(p.x); w.Write(p.y); w.Write(p.z); } w.Write(ix.Length); foreach (int i in ix) w.Write(i);
                }
            }
        }
        static void Acabar(int c)
        {
            EditorApplication.update -= Executar; SessionState.EraseBool(Chave); File.WriteAllText(Path.Combine(saida, Arg("-kxVariantes") != null ? "variantes.txt" : "relatorio.txt"), rel.ToString()); Debug.Log(rel);
            SessionState.SetInt(Fim, c); cam.targetTexture = null; EditorApplication.playModeStateChanged += x => { if (x == PlayModeStateChange.EnteredEditMode) EditorApplication.Exit(SessionState.GetInt(Fim, 0)); }; EditorApplication.ExitPlaymode();
        }
    }
}
