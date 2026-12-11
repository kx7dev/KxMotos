using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    /// <summary>
    /// Bancada da reforma da oficina (só editor, cópia de QA em batchmode). Saída: Logs/Reforma.
    /// -executeMethod KxMotos.KxTesteReforma.Batch -kxModo inventario|fotos|soltas|vistas [-kxMotos 0,5] [-kxSlots Frente,Placa]
    /// </summary>
    [InitializeOnLoad]
    public static partial class KxTesteReforma
    {
        const string Chave = "kx_teste_reforma", Fim = "kx_teste_reforma_fim";
        static int W = 620, H = 420, ultimo = -1, falhas; static string saida; static Camera cam; static RenderTexture rt; static Light luz, luz2;
        static readonly StringBuilder rel = new StringBuilder(); static readonly Stack<IEnumerator> pilha = new Stack<IEnumerator>(); static readonly List<Color32[]> quadros = new List<Color32[]>();
        const System.Reflection.BindingFlags BF = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static KxTesteReforma()
        {
            if (SessionState.GetInt(Fim, -1) >= 0) { EditorApplication.delayCall += () => EditorApplication.Exit(SessionState.GetInt(Fim, 0)); return; }
            if (SessionState.GetBool(Chave, false)) { KxGame.ModoCidade = true; EditorApplication.update -= Passo; EditorApplication.update += Passo; }
        }
        static string Arg(string n, string p = null) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : p; }
        static int[] Motos => (Arg("-kxMotos") ?? "0,3,4,5,6,7,8").Split(',').Select(int.Parse).ToArray();
        public static void Batch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Só em cópia de QA, batchmode.");
            if (!PlayerSettings.productName.EndsWith("-QA")) throw new InvalidOperationException("Preferências não isoladas.");
            KxGame.ModoCidade = true; if (Arg("-kxManter") == null) PlayerPrefs.DeleteAll(); PlayerPrefs.SetString("kx_mapa", KxMapas.ProjetoGrau2); PlayerPrefs.SetInt("kx_moto", Motos[0]); PlayerPrefs.Save();
            SessionState.SetBool(Chave, true); LigarExportacao(); EditorApplication.update -= Passo; EditorApplication.update += Passo; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode();
        }
        static void Passo()
        {
            if (!Application.isPlaying || Time.frameCount == ultimo) return; ultimo = Time.frameCount;
            try
            {
                if (pilha.Count == 0) { var g = KxGame.Instance; if (g == null || g.LocalMoto == null || !KxMapas.Pronto) return; Preparar(); pilha.Push(Roteiro()); }
                var it = pilha.Peek(); if (it.MoveNext()) { if (it.Current is IEnumerator n) pilha.Push(n); } else { pilha.Pop(); if (pilha.Count == 0) Acabar(falhas > 0 ? 2 : 0); }
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO " + e); Acabar(1); }
        }
        static void Preparar()
        {
            saida = Path.GetFullPath("Logs/Reforma"); Directory.CreateDirectory(saida); Gfx.ApplyPreset(3); Time.captureDeltaTime = 1f / 60f;
            cam = Camera.main; var ch = cam.GetComponent<ChaseCamera>(); if (ch != null) ch.enabled = false; rt = new RenderTexture(W, H, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 1 }; cam.targetTexture = rt; cam.nearClipPlane = .02f; KxCicloDia.HoraFixa = float.Parse(Arg("-kxHora", "14"), Inv);
            luz = new GameObject("luz da bancada").AddComponent<Light>(); luz.type = LightType.Point; luz.range = 9f; luz.intensity = float.Parse(Arg("-kxLuz", "2.5"), Inv);
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception || t == LogType.Error) { falhas++; if (falhas < 30) rel.AppendLine("LOG " + m + (t == LogType.Exception ? "\n" + s : "")); } };
        }
        static IEnumerator Espera(int n) { for (int i = 0; i < n; i++) yield return null; }
        static void Ver(MotoController m, Vector3 olho, Vector3 alvo, float f) { var o = m.leanPivot.TransformPoint(olho); var a = m.leanPivot.TransformPoint(alvo); cam.transform.SetPositionAndRotation(o, Quaternion.LookRotation(a - o, Mathf.Abs(Vector3.Dot((a - o).normalized, Vector3.up)) > .97f ? m.leanPivot.forward : Vector3.up)); cam.fieldOfView = f; luz.transform.position = o + Vector3.up * .5f; }
        static void Pegar()
        {
            var ldr = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(rt, ldr); RenderTexture.active = ldr; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(ldr); quadros.Add(t.GetPixels32()); Object.DestroyImmediate(t);
        }
        static void Folha(string nome, int col)
        {
            if (quadros.Count == 0) return; int lin = (quadros.Count + col - 1) / col; var t = new Texture2D(W * col, H * lin, TextureFormat.RGB24, false); for (int i = 0; i < quadros.Count; i++) t.SetPixels32(i % col * W, (lin - 1 - i / col) * H, W, H, quadros[i]); File.WriteAllBytes(Path.Combine(saida, nome + ".jpg"), t.EncodeToJPG(88)); Object.DestroyImmediate(t); quadros.Clear();
        }
        static IEnumerator Trocar(int k)
        {
            var g = KxGame.Instance; if (KxGame.MotoAtual != k) { g.TrocarMoto(k); for (int i = 0; i < 1500 && (KxGame.MotoAtual != k || g.TrocandoMoto); i++) yield return null; } yield return Espera(40);
            var m = g.LocalMoto; if (m.GetComponent<MotoMontagem>().Tipo != k) { falhas++; rel.AppendLine("FALHA não trocou para " + k); }
            m.input.enabled = false; m.GetComponent<Rigidbody>().isKinematic = true; Piloto(false);
        }
        static void Piloto(bool ver) { if (Rider.Instance != null) foreach (var r in Rider.Instance.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = !ver; }
        static void Conferir(string nome, bool ok) { if (!ok) { falhas++; rel.AppendLine("FALHA " + nome); } else if (Arg("-kxOk") != null) rel.AppendLine("ok    " + nome); }
        static bool SlotPedido(MotoMontagem.Slot s) { var f = Arg("-kxSlots"); return f == null || f.Split(',').Contains(s.tipo.ToString()); }

        static IEnumerator Roteiro()
        {
            yield return Espera(60); string modo = Arg("-kxModo", "inventario");
            foreach (int k in Motos)
            {
                yield return Trocar(k); var m = KxGame.Instance.LocalMoto; rel.AppendLine("======== moto " + k + " " + KxGame.MotoNomes[k]);
                if (modo == "inventario") Inventario(m, k); else if (modo == "fotos") yield return Fotos(m, k); else if (modo == "soltas") yield return Soltas(m, k); else if (modo == "vistas") yield return Vistas(m, k);
                else { var it = Extra(modo, m, k); if (it != null) yield return it; }
            }
        }
        static partial void ExtraModo(string modo, MotoController m, int k, ref IEnumerator it);
        static IEnumerator Extra(string modo, MotoController m, int k) { IEnumerator it = null; ExtraModo(modo, m, k, ref it); return it; }

        // ------------------------------------------------------------------ inventário
        static Mesh MalhaDe(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
        static IEnumerable<Renderer> Visiveis(MotoController m) => m.leanPivot.GetComponentsInChildren<Renderer>().Where(r => (r is MeshRenderer || r is SkinnedMeshRenderer) && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy && r.GetComponentInParent<Rider>() == null && MalhaDe(r) != null);
        static void Inventario(MotoController m, int k)
        {
            var mo = m.GetComponent<MotoMontagem>();
            foreach (var s in mo.Slots) rel.AppendLine($"SLOT {s.tipo} vol {s.volume.min:F2} {s.volume.max:F2} peças {s.originais.Count}: {string.Join(", ", s.variantes.Select(v => v.id))}");
            foreach (var r in Visiveis(m))
            {
                var b = MotoMontagem.VolumeLocal(r, m.leanPivot); string dono = "-"; foreach (var s in mo.Slots) if (s.originais.Contains(r)) dono = s.tipo.ToString();
                int tri = 0; var me = MalhaDe(r); for (int i = 0; i < me.subMeshCount; i++) tri += (int)me.GetIndexCount(i) / 3;
                rel.AppendLine($"{dono,-12} {b.min:F2} {b.max:F2} tri {tri,6} {(r is SkinnedMeshRenderer ? "SK" : "  ")} {(r.transform.IsChildOf(m.steerPivot ?? m.transform) && m.steerPivot != null ? "DIR" : "   ")} {MotoPecasSlots.Texto(r, m.leanPivot)} [{string.Join("|", r.sharedMaterials.Select(x => x ? x.name : "null"))}]");
            }
        }

        // ------------------------------------------------------------------ fotos: uma linha por variante
        static readonly (Vector3 o, Vector3 a, float f)[] Angulos =
        {
            (new Vector3(1.75f, 1.15f, 1.75f), new Vector3(0, .62f, 0), 40f), (new Vector3(2.5f, .75f, 0f), new Vector3(0, .62f, 0), 46f),
            (new Vector3(1.5f, 1.2f, -2.0f), new Vector3(0, .62f, -.05f), 40f), (new Vector3(-1.2f, .12f, -1.6f), new Vector3(0, .6f, -.2f), 46f)
        };
        static readonly (Vector3 o, Vector3 a, float f)[] AngFrente =
        {
            (new Vector3(1.0f, 1.15f, 1.7f), new Vector3(0, .88f, .45f), 36f), (new Vector3(-1.7f, .95f, .7f), new Vector3(0, .85f, .45f), 36f),
            (new Vector3(0f, 1.0f, 2.1f), new Vector3(0, .85f, .4f), 34f), (new Vector3(.25f, 1.55f, -.55f), new Vector3(0, .95f, .45f), 48f), (new Vector3(.5f, .25f, 1.6f), new Vector3(0, .8f, .4f), 42f)
        };
        static readonly (Vector3 o, Vector3 a, float f)[] AngTras =
        {
            (new Vector3(1.0f, 1.2f, -2.0f), new Vector3(0, .8f, -.75f), 34f), (new Vector3(-1.7f, .85f, -.75f), new Vector3(0, .78f, -.75f), 36f),
            (new Vector3(0f, 1.0f, -2.2f), new Vector3(0, .75f, -.7f), 32f), (new Vector3(.45f, .15f, -1.75f), new Vector3(0, .8f, -.7f), 40f), (new Vector3(.35f, 1.75f, -1.0f), new Vector3(0, .85f, -.75f), 46f)
        };
        static (Vector3 o, Vector3 a, float f)[] AngulosDe(MotoSlot t) => t == MotoSlot.Frente || t == MotoSlot.Bolha || t == MotoSlot.Retrovisores || t == MotoSlot.Paralama ? AngFrente : t == MotoSlot.Rabeta || t == MotoSlot.Placa ? AngTras : t.ToString().StartsWith("Seta") || t.ToString() == "Painel" ? AngFrente : t.ToString().StartsWith("Bau") || t.ToString().StartsWith("Baga") ? AngTras : Angulos;
        static IEnumerator Tirar((Vector3 o, Vector3 a, float f)[] angs, MotoController m) { foreach (var g in angs) { Ver(m, g.o, g.a, g.f); yield return Espera(3); Pegar(); } }
        static IEnumerator Fotos(MotoController m, int k)
        {
            var mo = m.GetComponent<MotoMontagem>(); yield return Tirar(Angulos, m);
            foreach (var s in mo.Slots) if (s.variantes.Exists(v => v.id == "nenhuma") && s.tipo != MotoSlot.Escape) mo.Instalar(s, "nenhuma"); yield return Espera(8); yield return Tirar(Angulos, m); Folha("moto_" + k, 4); mo.RestaurarTudo(); yield return Espera(6);
            foreach (var s in mo.Slots.Where(SlotPedido).ToList())
            {
                if (s.tipo == MotoSlot.Escape && Arg("-kxSlots") == null) continue;
                var angs = AngulosDe(s.tipo); foreach (var v in s.variantes.ToList()) { mo.Instalar(s, v.id); yield return Espera(8); yield return Tirar(angs, m); rel.AppendLine($"foto {s.tipo} linha {v.id}"); }
                Folha("moto_" + k + "_" + s.tipo, angs.Length); mo.RestaurarTudo(); yield return Espera(6);
            }
        }
        /// <summary>-kxVistas "x,y,z,ax,ay,az,fov[,esterco];..." -kxMontar "Frente:nenhuma;Placa:nenhuma"</summary>
        static IEnumerator Vistas(MotoController m, int k)
        {
            var mo = m.GetComponent<MotoMontagem>(); var lista = (Arg("-kxMontar") ?? "Escape:original").Split('|'); var vistas = Arg("-kxVistas").Split(';');
            foreach (var conf in lista)
            {
                mo.RestaurarTudo(); foreach (var par in conf.Split(';')) { var z = par.Split(':'); var s = mo.Slots.Find(x => x.tipo.ToString() == z[0]); if (s != null) mo.Instalar(s, z[1]); }
                yield return Espera(10);
                foreach (var q in vistas) { var n = q.Split(',').Select(x => float.Parse(x, Inv)).ToArray(); Ver(m, new Vector3(n[0], n[1], n[2]), new Vector3(n[3], n[4], n[5]), n[6]); yield return Espera(3); Pegar(); }
            }
            Folha("vistas_" + k + Arg("-kxNome", ""), vistas.Length); mo.RestaurarTudo();
        }

        // ------------------------------------------------------------------ peças soltas no ar
        const float Vox = .007f;
        static Vector3[] VerticesLocais(Renderer r, Transform raiz)
        {
            var me = MalhaDe(r); if (!me.isReadable) return Array.Empty<Vector3>(); var v = r is SkinnedMeshRenderer s ? MotoPecasSlots.PoseSkin(s) : me.vertices; var M = raiz.worldToLocalMatrix * r.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) v[i] = M.MultiplyPoint3x4(v[i]); return v;
        }
        struct Grupo { public Bounds b; public int n; public string donos; }
        /// <summary>Voxeliza tudo o que está visível e separa em ilhas que não se tocam (folga acima de ~1 voxel).</summary>
        static List<Grupo> Ilhas(MotoController m)
        {
            var mapa = new Dictionary<Vector3Int, int>(); var nomes = new List<string>(); var pos = new List<Vector3Int>(); var dono = new List<int>();
            foreach (var r in Visiveis(m))
            {
                int id = nomes.Count; nomes.Add(r.transform.parent.name + "/" + r.name); var v = VerticesLocais(r, m.leanPivot); var me = MalhaDe(r); if (v.Length == 0) continue;
                void Por(Vector3 p) { var c = new Vector3Int(Mathf.FloorToInt(p.x / Vox), Mathf.FloorToInt(p.y / Vox), Mathf.FloorToInt(p.z / Vox)); if (!mapa.ContainsKey(c)) { mapa[c] = pos.Count; pos.Add(c); dono.Add(id); } }
                for (int s = 0; s < me.subMeshCount; s++)
                {
                    if (me.GetTopology(s) != MeshTopology.Triangles) continue; var t = me.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; float l = Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude); int n = Mathf.Min(220, Mathf.CeilToInt(l / (Vox * .8f)));
                        if (n <= 1) { Por(a); Por(b); Por(c); continue; } for (int x = 0; x <= n; x++) for (int y = 0; y <= n - x; y++) Por(a + (b - a) * x / n + (c - a) * y / n);
                    }
                }
            }
            var pai = new int[pos.Count]; for (int i = 0; i < pai.Length; i++) pai[i] = i; int Raiz(int i) { while (pai[i] != i) i = pai[i] = pai[pai[i]]; return i; }
            for (int i = 0; i < pos.Count; i++) for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) if ((x | y | z) != 0 && mapa.TryGetValue(pos[i] + new Vector3Int(x, y, z), out int j)) { int a = Raiz(i), b = Raiz(j); if (a != b) pai[a] = b; }
            var gs = new Dictionary<int, (Bounds b, int n, Dictionary<int, int> d)>();
            for (int i = 0; i < pos.Count; i++) { int q = Raiz(i); var p = (Vector3)pos[i] * Vox; if (!gs.TryGetValue(q, out var g)) g = (new Bounds(p, Vector3.zero), 0, new Dictionary<int, int>()); g.b.Encapsulate(p); g.n++; g.d.TryGetValue(dono[i], out int c); g.d[dono[i]] = c + 1; gs[q] = g; }
            return gs.Values.OrderByDescending(g => g.n).Select(g => new Grupo { b = g.b, n = g.n, donos = string.Join(" + ", g.d.OrderByDescending(x => x.Value).Take(3).Select(x => nomes[x.Key])) }).ToList();
        }
        static string ChaveIlha(Grupo g) => $"{Mathf.RoundToInt(g.b.center.x * 50)}_{Mathf.RoundToInt(g.b.center.y * 50)}_{Mathf.RoundToInt(g.b.center.z * 50)}";
        static IEnumerator Soltas(MotoController m, int k)
        {
            var mo = m.GetComponent<MotoMontagem>(); var fabrica = Ilhas(m); var conhecidas = new HashSet<string>(fabrica.Skip(1).Select(ChaveIlha)); rel.AppendLine($"original: corpo {fabrica[0].n} voxels, {fabrica.Count - 1} ilhas"); foreach (var g in fabrica.Skip(1).Where(g => g.n > 4)) rel.AppendLine($"   fábrica n{g.n} {g.b.min:F3} {g.b.max:F3} {g.donos}");
            void Novas(string nome) { foreach (var g in Ilhas(m).Skip(1)) if (g.n > 4 && !conhecidas.Contains(ChaveIlha(g))) { rel.AppendLine($"SOLTA {nome}: n{g.n} {g.b.min:F3} {g.b.max:F3} {g.donos}"); falhas++; } }
            foreach (var s in mo.Slots.Where(SlotPedido).ToList()) { foreach (var v in s.variantes.Where(v => v.id != "original").ToList()) { mo.Instalar(s, v.id); yield return Espera(5); Novas(s.tipo + ":" + v.id); } mo.RestaurarTudo(); yield return Espera(4); }
            foreach (var s in mo.Slots) if (s.variantes.Exists(v => v.id == "nenhuma")) mo.Instalar(s, "nenhuma"); yield return Espera(6); Novas("tudo retirado"); mo.RestaurarTudo(); yield return Espera(4);
        }

        static void Acabar(int c)
        {
            EditorApplication.update -= Passo; SessionState.EraseBool(Chave); rel.AppendLine("falhas " + falhas); File.WriteAllText(Path.Combine(saida, Arg("-kxModo", "inventario") + Arg("-kxNome", "") + ".txt"), rel.ToString()); Debug.Log("RESULTADO reforma, código " + c + " falhas " + falhas);
            SessionState.SetInt(Fim, c); if (cam != null) cam.targetTexture = null; Time.captureDeltaTime = 0f; EditorApplication.playModeStateChanged += x => { if (x == PlayModeStateChange.EnteredEditMode) EditorApplication.Exit(SessionState.GetInt(Fim, 0)); }; EditorApplication.ExitPlaymode();
        }
    }
}
