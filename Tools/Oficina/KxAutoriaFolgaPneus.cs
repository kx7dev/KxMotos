#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Autoria de folgas pneu/peça e dos amortecedores articulados. Executar SOMENTE na cópia de QA.
///
/// Folgas (-executeMethod KxAutoriaFolgaPneus.Folgas -tiposFolga 1,2,7 [-folga 0.008]):
/// monta cada moto nas poses reais do jogo (curso comprimido/neutro/estendido, arfagem de
/// aceleração e frenagem, esterço de batente a batente), mede o perfil real de cada pneu
/// (raio externo por posição lateral e largura por raio) e, para cada vértice de peça presa ao
/// quadro que entra no pneu ou fica a menos de "folga" dele, aplica o menor deslocamento que
/// devolve a folga: radial (para fora do pneu) ou lateral (para o lado). Repete até nenhuma
/// pose violar. Só mexe em vértices; índices, UVs, pesos de osso e pivôs ficam intactos.
/// As malhas novas vão para Resources/Pecas/Folgas/moto_N e o perfil passa a apontar para elas.
///
/// Amortecedores (-executeMethod KxAutoriaFolgaPneus.Amortecedores, CG): separa mola e haste
/// dos amortecedores traseiros da geometria fixa e grava no perfil como Amortecedor
/// (olhal superior no quadro, inferior na balança), ver AmortecedorArticulado.
/// </summary>
public sealed class KxAutoriaFolgaPneus : MonoBehaviour
{
    const string Flag = "kx_autoria_folga_pneus";
    const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly StringBuilder log = new StringBuilder();

    public static void Folgas() => Iniciar(1);
    public static void Amortecedores() => Iniciar(2);
    static void Iniciar(int modo)
    {
        PlayerSettings.companyName = "kx-validacao-local"; PlayerSettings.productName = "KxMotos-Autoria-FolgaPneus";
        KxGame.ModoCidade = false; KxGame.MotoEscolhida = 0;
        SessionState.SetInt(Flag, modo);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Inicio() { if (SessionState.GetInt(Flag, 0) > 0) new GameObject("Autoria folga pneus").AddComponent<KxAutoriaFolgaPneus>(); }

    static string Arg(string nome, string padrao)
    {
        var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, nome);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : padrao;
    }
    static object Call(object o, string metodo, params object[] args) => o.GetType().GetMethod(metodo, B).Invoke(o, args);
    static void Set(object o, string campo, object valor) => o.GetType().GetField(campo, B).SetValue(o, valor);
    static string F(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

    IEnumerator Start()
    {
        float prazo = Time.realtimeSinceStartup + 180f;
        while (KxGame.Instance == null || KxGame.Instance.LocalMoto == null)
        {
            if (Time.realtimeSinceStartup > prazo) { EditorApplication.Exit(2); yield break; }
            yield return null;
        }
        int modo = SessionState.GetInt(Flag, 0), erros = 0;
        var e = modo == 1 ? RodarFolgas() : RodarAmortecedores();
        while (true)
        {
            bool continua = false; object atual = null;
            try { continua = e.MoveNext(); if (continua) atual = e.Current; }
            catch (Exception ex) { Debug.LogException(ex); log.AppendLine("EXCECAO " + ex.Message); erros++; }
            if (!continua) break;
            yield return atual;
        }
        Directory.CreateDirectory("Builds/AutoriaFolgaPneus");
        File.WriteAllText("Builds/AutoriaFolgaPneus/" + (modo == 1 ? "folgas" : "amortecedores") + ".txt", log.ToString());
        Debug.Log("FOLGA_PNEUS_FIM modo=" + modo + " erros=" + erros + "\n" + log);
        SessionState.EraseInt(Flag); EditorApplication.Exit(erros == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ montagem e poses
    static MotoController Montar(int tipo)
    {
        Call(KxGame.Instance, "MontarMoto", tipo);
        var m = KxGame.Instance.LocalMoto;
        m.enabled = false; m.input.enabled = false; m.GetComponent<Rigidbody>().isKinematic = true;
        m.ResetTo(Vector3.zero, Quaternion.identity); m.SetParked(false);
        m.GetComponent<MotoMontagem>().RestaurarTudo();
        if (m.Rabeta != null) m.Rabeta.Restaurar();
        return m;
    }
    static void Pose(MotoController m, float curso, float arfagem, float esterco)
    {
        m.remote = true;
        Set(m, "heave", curso); Set(m, "suspArf", arfagem); Set(m, "forwardSpeed", 0f); Set(m, "wheelie", 0f);
        Call(m, "Update");
        m.steerPivot.localRotation = Quaternion.AngleAxis(esterco * m.batenteDirecao, m.steerAxis.normalized);
        Call(m, "AtualizarEixosSuspensao"); Call(m, "AtualizarBalanca");
        foreach (var c in m.GetComponentsInChildren<MotoCursoVisual>()) Call(c, "LateUpdate");
        foreach (var c in m.GetComponentsInChildren<MotoGarfoFlexivel>()) Call(c, "LateUpdate");
        foreach (var c in m.leanPivot.GetComponentsInChildren<PecaArticulada>()) Call(c, "LateUpdate");
        foreach (var c in m.leanPivot.GetComponentsInChildren<AmortecedorArticulado>()) Call(c, "LateUpdate");
    }
    static void Neutra(MotoController m) => Pose(m, 0f, 0f, 0f);

    /// <summary>Peça presa ao quadro: fora das rodas, da balança, da direção e das peças articuladas.</summary>
    static bool Movel(Transform t, MotoController m)
    {
        if (t == null) return false;
        if (t.IsChildOf(m.wheelVisuals[0]) || t.IsChildOf(m.wheelVisuals[1]) || t.IsChildOf(m.steerPivot)) return true;
        if (m.BalancaTras != null && t.IsChildOf(m.BalancaTras)) return true;
        if (t.GetComponentInParent<PecaArticulada>() != null || t.GetComponentInParent<AmortecedorArticulado>() != null) return true;
        if (t.GetComponentInParent<Rider>() != null) return true;
        return false;
    }
    static bool Fixa(Renderer r, MotoController m)
    {
        if (Movel(r.transform, m)) return false;
        if (r is SkinnedMeshRenderer sk)
        {
            var mesh = sk.sharedMesh; if (mesh == null) return false;
            var bones = sk.bones; var usados = new HashSet<int>();
            foreach (var w in mesh.boneWeights)
            {
                if (w.weight0 > 0f) usados.Add(w.boneIndex0); if (w.weight1 > 0f) usados.Add(w.boneIndex1);
                if (w.weight2 > 0f) usados.Add(w.boneIndex2); if (w.weight3 > 0f) usados.Add(w.boneIndex3);
            }
            foreach (int b in usados) if (b < 0 || b >= bones.Length || bones[b] == null || Movel(bones[b], m)) return false;
        }
        return true;
    }
    static Mesh MalhaDe(Renderer r) => r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;

    /// <summary>Matriz malha->LeanPivot de cada vértice (skinning linear explícito para SkinnedMeshRenderer).</summary>
    static Matrix4x4[] Matrizes(Renderer r, Mesh mesh, Transform lp)
    {
        var res = new Matrix4x4[mesh.vertexCount]; var w2l = lp.worldToLocalMatrix;
        if (r is SkinnedMeshRenderer sk && mesh.boneWeights.Length == mesh.vertexCount && mesh.bindposes.Length > 0)
        {
            var bones = sk.bones; var binds = mesh.bindposes; var pesos = mesh.boneWeights;
            var cache = new Matrix4x4[bones.Length];
            for (int b = 0; b < bones.Length; b++) cache[b] = bones[b] != null && b < binds.Length ? w2l * bones[b].localToWorldMatrix * binds[b] : Matrix4x4.zero;
            for (int i = 0; i < res.Length; i++)
            {
                var w = pesos[i]; var acc = new Matrix4x4();
                void Soma(int b, float p) { if (p <= 0f || b < 0 || b >= cache.Length) return; for (int k = 0; k < 16; k++) acc[k] += cache[b][k] * p; }
                Soma(w.boneIndex0, w.weight0); Soma(w.boneIndex1, w.weight1); Soma(w.boneIndex2, w.weight2); Soma(w.boneIndex3, w.weight3);
                res[i] = acc;
            }
        }
        else { var M = w2l * r.transform.localToWorldMatrix; for (int i = 0; i < res.Length; i++) res[i] = M; }
        return res;
    }

    // ------------------------------------------------------------------ perfil
    static bool TrocarNoPerfil(MotoController m, List<MotoOficinaPerfil.Original> originais, Renderer r, Mesh antiga, Mesh nova)
    {
        bool achou = false;
        foreach (var o in originais)
        {
            if (o.fixa == antiga) { o.fixa = nova; achou = true; }
            foreach (var f in o.fragmentos) if (f.malha == antiga) { f.malha = nova; achou = true; }
        }
        if (achou) return true;
        string caminho = MotoOficinaPerfil.Caminho(r.transform, m.leanPivot);
        if (!caminho.StartsWith("Modelo[0]/", StringComparison.Ordinal)) return false;   // encaixe/acessório: não é peça do modelo
        var orig = originais.Find(x => x.caminho == caminho);
        if (orig == null) { orig = new MotoOficinaPerfil.Original { caminho = caminho }; originais.Add(orig); }
        if (orig.inteiro < 0 && orig.fragmentos.Length > 0) throw new InvalidDataException("Malha fora do perfil, mas a peça já é particionada: " + caminho);
        orig.fixa = nova; return true;
    }
    static bool ReferenciadaOuModelo(MotoController m, List<MotoOficinaPerfil.Original> originais, Renderer r, Mesh mesh)
    {
        foreach (var o in originais) { if (o.fixa == mesh) return true; foreach (var f in o.fragmentos) if (f.malha == mesh) return true; }
        return MotoOficinaPerfil.Caminho(r.transform, m.leanPivot).StartsWith("Modelo[0]/", StringComparison.Ordinal);
    }
    /// <summary>A rabeta (desgaste/corte) troca a malha por uma cópia em tempo de execução: volta ao asset do perfil,
    /// conferindo que a cópia ainda tem a mesma estrutura (mesmos vértices e índices).</summary>
    static Mesh MalhaFonte(List<MotoOficinaPerfil.Original> originais, Mesh mesh)
    {
        if (mesh == null) return null; if (AssetDatabase.Contains(mesh)) return mesh;
        string nome = mesh.name.Replace("(Clone)", "").Trim();
        foreach (var o in originais)
        {
            var lista = new List<Mesh> { o.fixa }; foreach (var f in o.fragmentos) lista.Add(f.malha);
            foreach (var c in lista)
            {
                if (c == null || c.name != nome || c.vertexCount != mesh.vertexCount || c.subMeshCount != mesh.subMeshCount) continue;
                bool igual = true; for (int s = 0; s < c.subMeshCount && igual; s++) igual = c.GetIndexCount(s) == mesh.GetIndexCount(s);
                var a = c.vertices; var b = mesh.vertices; for (int i = 0; i < a.Length && igual; i += 7) igual = (a[i] - b[i]).sqrMagnitude < 1e-10f;
                if (igual) return c;
            }
        }
        return null;
    }
    static string Nome(string s) { var sb = new StringBuilder(); foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_'); return sb.ToString(); }

    // ------------------------------------------------------------------ perfil do pneu
    /// <summary>Seção transversal do pneu no plano (|lateral|, raio): casco convexo dos vértices da
    /// borracha (acima do aro). A malha costuma ter poucas posições laterais, então o perfil é
    /// interpolado pelas arestas do casco, não amostrado em faixas.</summary>
    sealed class PerfilPneu
    {
        public float raioMax, raioMin, xMax;
        public List<Vector2> casco = new List<Vector2>();   // (|x|, r), anti-horário
        static float Cruz(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
        public void Montar(List<Vector2> pts)
        {
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            foreach (var p in pts) { while (h.Count >= 2 && Cruz(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1); h.Add(p); }
            int baixo = h.Count + 1;
            for (int i = pts.Count - 2; i >= 0; i--) { var p = pts[i]; while (h.Count >= baixo && Cruz(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1); h.Add(p); }
            if (h.Count > 1) h.RemoveAt(h.Count - 1);
            casco = h; xMax = 0f; raioMin = float.MaxValue; foreach (var p in casco) { xMax = Mathf.Max(xMax, p.x); raioMin = Mathf.Min(raioMin, p.y); }
        }
        /// <summary>Raio externo do pneu na posição lateral x (-1 fora do pneu); com folga, o maior raio a até "folga" de x.</summary>
        public float RaioExterno(float x, float folga)
        {
            float ax = Mathf.Max(0f, Mathf.Abs(x) - folga); if (ax > xMax) return -1f;
            float best = -1f;
            for (int i = 0; i < casco.Count; i++)
            {
                Vector2 a = casco[i], b = casco[(i + 1) % casco.Count];
                if ((a.x - ax) * (b.x - ax) > 0f) continue;
                float y = Mathf.Abs(b.x - a.x) < 1e-7f ? Mathf.Max(a.y, b.y) : Mathf.Lerp(a.y, b.y, (ax - a.x) / (b.x - a.x));
                best = Mathf.Max(best, y);
            }
            return best;
        }
        /// <summary>Menor deslocamento (no plano |lateral|, raio) que deixa o ponto a "folga" da seção do pneu.
        /// Ignora a borda de baixo (corte acima do aro) e a de x=0 (plano central espelhado).</summary>
        public bool Afastar(Vector2 p, float folga, out Vector2 mov)
        {
            mov = Vector2.zero; if (casco.Count < 3) return false;
            bool dentro = true; float melhor = float.MaxValue; Vector2 perto = p, normal = Vector2.zero;
            for (int i = 0; i < casco.Count; i++)
            {
                Vector2 a = casco[i], b = casco[(i + 1) % casco.Count];
                if (Cruz(a, b, p) < 0f) dentro = false;
                bool baseCorte = a.y < raioMin + .004f && b.y < raioMin + .004f, centro = a.x < 1e-6f && b.x < 1e-6f;
                if (baseCorte || centro) continue;
                Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-12f)); Vector2 c = a + ab * t;
                float dist = (p - c).magnitude; if (dist < melhor) { melhor = dist; perto = c; normal = new Vector2(ab.y, -ab.x).normalized; }
            }
            if (melhor == float.MaxValue) return false;
            if (dentro) { mov = perto - p + normal * (folga + 1e-4f); return true; }   // casco anti-horário: (dy,-dx) aponta para fora
            if (melhor >= folga) return false;
            mov = (p - perto) / Mathf.Max(melhor, 1e-7f) * (folga - melhor + 1e-4f); return true;
        }
        /// <summary>Meia largura do pneu no raio r (-1 se r está acima ou abaixo da borracha).</summary>
        public float Largura(float r)
        {
            if (r < raioMin || r > raioMax + .02f) return -1f; r = Mathf.Min(r, raioMax - 1e-5f);   // acima da banda: largura do topo (folga radial)
            float best = -1f;
            for (int i = 0; i < casco.Count; i++)
            {
                Vector2 a = casco[i], b = casco[(i + 1) % casco.Count];
                if ((a.y - r) * (b.y - r) > 0f) continue;
                float x = Mathf.Abs(b.y - a.y) < 1e-7f ? Mathf.Max(a.x, b.x) : Mathf.Lerp(a.x, b.x, (r - a.y) / (b.y - a.y));
                best = Mathf.Max(best, x);
            }
            return best;
        }
    }
    static bool EhPneu(Renderer r)
    {
        foreach (var mat in r.sharedMaterials)
        {
            if (mat == null) continue; string n = mat.name.ToLowerInvariant();
            if (n.Contains("pneu") || n.Contains("tire") || n.Contains("tyre") || n.Contains("rubber") || n.Contains("borracha")) return true;
        }
        return false;
    }
    static PerfilPneu MedirPneu(MotoController m, int roda)
    {
        var lp = m.leanPivot; Vector3 c = lp.InverseTransformPoint(m.wheelVisuals[roda].position), ax = lp.InverseTransformDirection(m.wheelVisuals[roda].right).normalized;
        var pontos = new List<Vector2>(); var candidatos = new List<List<Vector2>>();
        foreach (var r in m.leanPivot.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || MotoRodas.Indice(r, m) != roda || !EhPneu(r)) continue;
            var mesh = MalhaDe(r); if (mesh == null || !mesh.isReadable) continue;
            var v = mesh.vertices; var M = Matrizes(r, mesh, lp); var lista = new List<Vector2>(v.Length);
            for (int i = 0; i < v.Length; i++) { Vector3 q = M[i].MultiplyPoint3x4(v[i]) - c; float x = Vector3.Dot(q, ax); lista.Add(new Vector2(x, (q - ax * x).magnitude)); }
            candidatos.Add(lista);
        }
        float maior = 0f; foreach (var l in candidatos) foreach (var p in l) maior = Mathf.Max(maior, p.y);
        if (maior < .15f) throw new InvalidDataException("Pneu " + roda + " não encontrado na moto " + KxGame.MotoNomes[KxGame.MotoEscolhida]);
        foreach (var l in candidatos) { float rl = 0f; foreach (var p in l) rl = Mathf.Max(rl, p.y); if (rl > maior * .75f) pontos.AddRange(l); }
        var perfil = new PerfilPneu { raioMax = maior };
        var corte = new List<Vector2>(); foreach (var p in pontos) if (p.y >= maior * .55f) corte.Add(new Vector2(Mathf.Abs(p.x), p.y));   // borracha, sem cubo/aro
        // espelha no plano central para o casco cobrir x=0 mesmo em pneu assimétrico
        int n0 = corte.Count; for (int i = 0; i < n0; i++) corte.Add(new Vector2(0f, corte[i].y));
        perfil.Montar(corte);
        return perfil;
    }

    // ------------------------------------------------------------------ folgas
    struct PoseRoda { public Vector3 c, ax; }
    IEnumerator RodarFolgas()
    {
        float folga = float.Parse(Arg("-folga", "0.008"), CultureInfo.InvariantCulture);
        foreach (string s in Arg("-tiposFolga", "1,2,7").Split(','))
        {
            int tipo = int.Parse(s); KxGame.MotoEscolhida = tipo;
            var m = Montar(tipo); yield return null; Neutra(m); yield return null;
            var lp = m.leanPivot; var perfil = MotoOficinaPerfil.Para(tipo);
            var pneus = new[] { MedirPneu(m, 0), MedirPneu(m, 1) };
            log.AppendLine($"moto {tipo} {KxGame.MotoNomes[tipo]}: pneu dianteiro r={F(pneus[0].raioMax)} traseiro r={F(pneus[1].raioMax)} folga={F(folga)}");

            // poses reais das duas rodas
            var poses = new List<PoseRoda>[2] { new List<PoseRoda>(), new List<PoseRoda>() };
            float comp = m.CompressaoVisualMaxima, ext = m.ExtensaoVisualMaxima;
            foreach (float curso in new[] { 0f, -comp * .5f, -comp, ext })
            foreach (float arf in new[] { 0f, -5f, 4f })
            foreach (float est in new[] { 0f, -1f, -.66f, -.33f, .33f, .66f, 1f })
            {
                Pose(m, curso, arf, est);
                for (int w = 0; w < 2; w++) poses[w].Add(new PoseRoda { c = lp.InverseTransformPoint(m.wheelVisuals[w].position), ax = lp.InverseTransformDirection(m.wheelVisuals[w].right).normalized });
            }
            Neutra(m);
            for (int w = 0; w < 2; w++)
            {
                float yMin = float.MaxValue, yMax = float.MinValue; foreach (var po in poses[w]) { yMin = Mathf.Min(yMin, po.c.y); yMax = Mathf.Max(yMax, po.c.y); }
                var pp = pneus[w]; log.AppendLine($"  roda {w}: centro y {F(yMin)}..{F(yMax)}; rOut(0)={F(pp.RaioExterno(0f, 0f))} rOut(-0,034)={F(pp.RaioExterno(-.034f, 0f))} meia largura r=0,26: {F(pp.Largura(.26f))} r=0,30: {F(pp.Largura(.30f))} raioMin={F(pp.raioMin)} xMax={F(pp.xMax)} casco={pp.casco.Count}");
            }
            var originais = new List<MotoOficinaPerfil.Original>(perfil.originais);
            string pasta = "Assets/KxMotos/Resources/Pecas/Folgas/moto_" + tipo; Directory.CreateDirectory(pasta); AssetDatabase.Refresh();
            int alteradas = 0;
            var zona = new Bounds?[2];
            for (int w = 0; w < 2; w++) foreach (var po in poses[w]) { var bb = new Bounds(po.c, Vector3.one * 2f * (pneus[w].raioMax + folga)); if (zona[w] == null) zona[w] = bb; else { var z = zona[w].Value; z.Encapsulate(bb); zona[w] = z; } }
            var teste = new Clearance { pneus = pneus, poses = poses, folga = folga, zona = zona };
            foreach (var r in lp.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || !Fixa(r, m)) continue;
                var mesh = MalhaDe(r); if (mesh == null || !mesh.isReadable) continue;
                var ed = MalhaEditavel.De(mesh, Matrizes(r, mesh, lp));
                if (!ed.Perto(teste)) continue;
                int antesV = ed.pos.Count, antesT = ed.Triangulos;
                // subdivide e empurra em ciclos: depois de afastar, arestas entre vértices empurrados
                // em direções diferentes (radial x lateral) podem voltar a cortar o ombro do pneu
                int divisoes = 0, movidos = 0, resto = 0; float maior = 0f;
                for (int ciclo = 0; ciclo < 4; ciclo++)
                {
                    divisoes += ed.Subdividir(teste, .006f, 8);
                    maior = Mathf.Max(maior, ed.Empurrar(teste, out int mv)); movidos += mv;
                    resto = ed.Restantes(teste); if (resto == 0 || mv == 0) break;
                }
                if (movidos == 0 && divisoes == 0) continue;
                var fonte = MalhaFonte(originais, mesh); if (fonte != null && fonte != mesh) mesh = fonte;
                string caminho = MotoOficinaPerfil.Caminho(r.transform, lp);
                if (!AssetDatabase.Contains(mesh)) { log.AppendLine("  IGNORADA (malha gerada em tempo de execução) " + caminho); continue; }
                if (!ReferenciadaOuModelo(m, originais, r, mesh)) { log.AppendLine("  IGNORADA (acessório fora do perfil) " + caminho); continue; }
                if (mesh.blendShapeCount > 0) { log.AppendLine("  IGNORADA (blend shapes) " + caminho); continue; }
                var nova = ed.Gerar(mesh); nova.name = mesh.name.Replace("_folga_pneu", "") + "_folga_pneu";
                string path = pasta + "/" + Nome(r.name) + "_" + Nome(mesh.name.Replace("_folga_pneu", "")) + "_folga_pneu.asset";
                var salva = KxMeshAutoria.Guardar(nova, path);
                TrocarNoPerfil(m, originais, r, mesh, salva);
                log.AppendLine($"  {caminho}: {antesT}->{ed.Triangulos} triângulos ({divisoes} passadas de subdivisão), {antesV}->{ed.pos.Count} vértices, {movidos} deslocados, máximo {F(maior * 1000f)} mm, amostras ainda dentro da folga: {resto} -> {path}");
                alteradas++;
                yield return null;
            }
            perfil.originais = originais.ToArray(); EditorUtility.SetDirty(perfil); AssetDatabase.SaveAssets();
            log.AppendLine($"  moto {tipo}: {alteradas} malhas revisadas, {poses[0].Count} poses");
        }
    }

    // ------------------------------------------------------------------ folga: teste e malha editável
    sealed class Clearance
    {
        public PerfilPneu[] pneus; public List<PoseRoda>[] poses; public float folga; public Bounds?[] zona;
        public bool Deslocamento(int w, PoseRoda po, Vector3 p, out Vector3 d)
        {
            d = Vector3.zero; var pp = pneus[w];
            Vector3 q = p - po.c; float x = Vector3.Dot(q, po.ax); Vector3 rad = q - po.ax * x; float rr = rad.magnitude;
            if (rr < pp.raioMax * .6f || rr > pp.raioMax + folga + .01f || Mathf.Abs(x) > pp.xMax + folga) return false;
            if (!pp.Afastar(new Vector2(Mathf.Abs(x), rr), folga, out Vector2 m)) return false;
            d = po.ax * ((x < 0f ? -1f : 1f) * m.x) + rad / Mathf.Max(rr, 1e-6f) * m.y;
            return true;
        }
        public bool Viola(Vector3 p)
        {
            for (int w = 0; w < 2; w++)
            {
                if (zona[w] == null || !zona[w].Value.Contains(p)) continue;
                foreach (var po in poses[w]) if (Deslocamento(w, po, p, out _)) return true;
            }
            return false;
        }
        public bool Perto(Bounds b) { for (int w = 0; w < 2; w++) if (zona[w] != null && zona[w].Value.Intersects(b)) return true; return false; }
    }

    /// <summary>Cópia editável de uma malha: posições no espaço da malha e no do LeanPivot, atributos
    /// por vértice e submalhas. Subdivide só triângulos que cruzam a folga do pneu (sem rachaduras:
    /// arestas são casadas pela posição soldada, inclusive nas costuras de UV) e desloca vértices.</summary>
    sealed class MalhaEditavel
    {
        public List<Vector3> pos = new List<Vector3>(), P = new List<Vector3>(), nor = new List<Vector3>();
        public List<Vector4> tan = new List<Vector4>(); public List<Color> col = new List<Color>(); public List<BoneWeight> bw = new List<BoneWeight>();
        public List<Vector4>[] uv = new List<Vector4>[8]; public List<Matrix4x4> M = new List<Matrix4x4>(); public List<int>[] sub;
        List<Vector3> P0; readonly HashSet<int> alterados = new HashSet<int>(); int originais;
        public int Triangulos { get { int n = 0; foreach (var s in sub) n += s.Count / 3; return n; } }
        public static MalhaEditavel De(Mesh mesh, Matrix4x4[] M)
        {
            var e = new MalhaEditavel(); mesh.GetVertices(e.pos); mesh.GetNormals(e.nor); mesh.GetTangents(e.tan); mesh.GetColors(e.col);
            e.bw.AddRange(mesh.boneWeights);
            for (int c = 0; c < 8; c++) { var l = new List<Vector4>(); mesh.GetUVs(c, l); if (l.Count == e.pos.Count) e.uv[c] = l; }
            e.M.AddRange(M); for (int i = 0; i < e.pos.Count; i++) e.P.Add(M[i].MultiplyPoint3x4(e.pos[i]));
            e.sub = new List<int>[mesh.subMeshCount]; for (int s = 0; s < e.sub.Length; s++) { e.sub[s] = new List<int>(); mesh.GetTriangles(e.sub[s], s); }
            e.originais = e.pos.Count; e.P0 = new List<Vector3>(e.P); return e;
        }
        public bool Perto(Clearance t)
        {
            if (P.Count == 0) return false; var b = new Bounds(P[0], Vector3.zero); foreach (var p in P) b.Encapsulate(p); return t.Perto(b);
        }
        int Meio(int a, int b, Dictionary<long, int> cache)
        {
            long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(k, out int i)) return i;
            i = pos.Count; cache[k] = i;
            pos.Add((pos[a] + pos[b]) * .5f); P.Add((P[a] + P[b]) * .5f); P0.Add((P0[a] + P0[b]) * .5f); M.Add(M[a]);
            if (nor.Count > 0) nor.Add((nor[a] + nor[b]).normalized);
            if (tan.Count > 0) { var tt = (tan[a] + tan[b]) * .5f; var t3 = new Vector3(tt.x, tt.y, tt.z).normalized; tan.Add(new Vector4(t3.x, t3.y, t3.z, tan[a].w)); }
            if (col.Count > 0) col.Add((col[a] + col[b]) * .5f);
            if (bw.Count > 0) bw.Add(bw[a]);
            for (int c = 0; c < 8; c++) if (uv[c] != null) uv[c].Add((uv[c][a] + uv[c][b]) * .5f);
            alterados.Add(i); return i;
        }
        Dictionary<Vector3Int, int> Solda()
        {
            var d = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < P.Count; i++) { var k = Chave(P[i]); if (!d.ContainsKey(k)) d[k] = i; }
            return d;
        }
        static Vector3Int Chave(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1e5f), Mathf.RoundToInt(p.y * 1e5f), Mathf.RoundToInt(p.z * 1e5f));
        bool TriViola(Clearance t, int a, int b, int c)
        {
            Vector3 A = P[a], Bv = P[b], C = P[c];
            var bb = new Bounds(A, Vector3.zero); bb.Encapsulate(Bv); bb.Encapsulate(C); if (!t.Perto(bb)) return false;
            float maior = Mathf.Max((A - Bv).magnitude, Mathf.Max((Bv - C).magnitude, (C - A).magnitude));
            int n = Mathf.Clamp(Mathf.CeilToInt(maior / .004f), 1, 24);
            for (int i = 0; i <= n; i++) for (int j = 0; j <= n - i; j++) if (t.Viola(A + (Bv - A) * ((float)i / n) + (C - A) * ((float)j / n))) return true;
            return false;
        }
        public int Subdividir(Clearance t, float arestaMin, int maxPassadas)
        {
            int passadas = 0;
            for (; passadas < maxPassadas; passadas++)
            {
                var solda = Solda(); var dividir = new HashSet<(int, int)>();
                (int, int) Aresta(int i, int j) { int a = solda[Chave(P[i])], b = solda[Chave(P[j])]; return a < b ? (a, b) : (b, a); }
                foreach (var s in sub)
                    for (int k = 0; k < s.Count; k += 3)
                    {
                        int a = s[k], b = s[k + 1], c = s[k + 2];
                        if (!TriViola(t, a, b, c)) continue;
                        if ((P[a] - P[b]).magnitude > arestaMin) dividir.Add(Aresta(a, b));
                        if ((P[b] - P[c]).magnitude > arestaMin) dividir.Add(Aresta(b, c));
                        if ((P[c] - P[a]).magnitude > arestaMin) dividir.Add(Aresta(c, a));
                    }
                if (dividir.Count == 0) break;
                var cache = new Dictionary<long, int>();
                for (int si = 0; si < sub.Length; si++)
                {
                    var s = sub[si]; var novo = new List<int>(s.Count * 2);
                    for (int k = 0; k < s.Count; k += 3)
                    {
                        int[] v = { s[k], s[k + 1], s[k + 2] };
                        bool[] e = { dividir.Contains(Aresta(v[0], v[1])), dividir.Contains(Aresta(v[1], v[2])), dividir.Contains(Aresta(v[2], v[0])) };
                        int n = (e[0] ? 1 : 0) + (e[1] ? 1 : 0) + (e[2] ? 1 : 0);
                        if (n == 0) { novo.Add(v[0]); novo.Add(v[1]); novo.Add(v[2]); continue; }
                        // gira para o caso canônico: n==1 -> aresta dividida é 0-1; n==2 -> aresta inteira é 2-0
                        int r = 0;
                        if (n == 1) r = e[0] ? 0 : e[1] ? 1 : 2;
                        else if (n == 2) r = !e[2] ? 0 : !e[0] ? 1 : 2;
                        int A = v[r], B = v[(r + 1) % 3], C = v[(r + 2) % 3];
                        if (n == 3)
                        {
                            int ab = Meio(A, B, cache), bc = Meio(B, C, cache), ca = Meio(C, A, cache);
                            novo.AddRange(new[] { A, ab, ca, ab, B, bc, ca, bc, C, ab, bc, ca });
                        }
                        else if (n == 1) { int ab = Meio(A, B, cache); novo.AddRange(new[] { A, ab, C, ab, B, C }); }
                        else { int ab = Meio(A, B, cache), bc = Meio(B, C, cache); novo.AddRange(new[] { ab, B, bc, A, ab, bc, A, bc, C }); }
                    }
                    sub[si] = novo;
                }
            }
            return passadas;
        }
        public float Empurrar(Clearance t, out int movidos)
        {
            for (int it = 0; it < 8; it++)
            {
                bool mexeu = false;
                for (int i = 0; i < P.Count; i++)
                    for (int w = 0; w < 2; w++)
                    {
                        if (t.zona[w] == null || !t.zona[w].Value.Contains(P[i])) continue;
                        foreach (var po in t.poses[w]) if (t.Deslocamento(w, po, P[i], out var d)) { P[i] += d; mexeu = true; }
                    }
                if (!mexeu) break;
            }
            float maior = 0f; movidos = 0;
            for (int i = 0; i < P.Count; i++)
            {
                var d = P[i] - P0[i]; if (d.sqrMagnitude < 1e-12f) continue;
                pos[i] += M[i].inverse.MultiplyVector(d); alterados.Add(i); movidos++; maior = Mathf.Max(maior, d.magnitude); P0[i] = P[i];
            }
            return maior;
        }
        public int Restantes(Clearance t) { int n = 0; foreach (var s in sub) for (int k = 0; k < s.Count; k += 3) if (TriViola(t, s[k], s[k + 1], s[k + 2])) n++; return n; }
        public Mesh Gerar(Mesh fonte)
        {
            var m = new Mesh(); if (pos.Count > 65535 || fonte.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(pos);
            for (int c = 0; c < 8; c++) if (uv[c] != null) m.SetUVs(c, uv[c]);
            if (col.Count == pos.Count) m.SetColors(col);
            if (bw.Count == pos.Count) { m.boneWeights = bw.ToArray(); m.bindposes = fonte.bindposes; }
            m.subMeshCount = sub.Length; for (int s = 0; s < sub.Length; s++) m.SetTriangles(sub[s], s, false);
            if (nor.Count == pos.Count)
            {
                var calc = UnityEngine.Object.Instantiate(m); calc.RecalculateNormals(); var nn = calc.normals; UnityEngine.Object.DestroyImmediate(calc);
                var ns = nor.ToArray(); foreach (int i in alterados) ns[i] = nn[i]; m.normals = ns;
            }
            else m.RecalculateNormals();
            if (tan.Count == pos.Count) m.RecalculateTangents();
            m.RecalculateBounds(); return m;
        }
    }

    // ------------------------------------------------------------------ amortecedores (CG)
    sealed class Ilha { public List<int> tris = new List<int>(); public Bounds b; public HashSet<int> verts = new HashSet<int>(); }
    static List<Ilha> Ilhas(Mesh mesh, Vector3[] p)
    {
        int nv = p.Length; var pai = new int[nv]; for (int i = 0; i < nv; i++) pai[i] = i;
        int Achar(int i) { while (pai[i] != i) { pai[i] = pai[pai[i]]; i = pai[i]; } return i; }
        void Unir(int a, int b) { a = Achar(a); b = Achar(b); if (a != b) pai[b] = a; }
        var solda = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < nv; i++) { var k = new Vector3Int(Mathf.RoundToInt(p[i].x * 1e5f), Mathf.RoundToInt(p[i].y * 1e5f), Mathf.RoundToInt(p[i].z * 1e5f)); if (solda.TryGetValue(k, out int j)) Unir(j, i); else solda[k] = i; }
        var tris = new List<int>();
        for (int s = 0; s < mesh.subMeshCount; s++) { var t = mesh.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { Unir(t[i], t[i + 1]); Unir(t[i], t[i + 2]); } }
        var mapa = new Dictionary<int, Ilha>(); int global = 0;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var t = mesh.GetTriangles(s);
            for (int i = 0; i < t.Length; i += 3, global++)
            {
                int raiz = Achar(t[i]);
                if (!mapa.TryGetValue(raiz, out var il)) { il = new Ilha { b = new Bounds(p[t[i]], Vector3.zero) }; mapa[raiz] = il; }
                il.tris.Add(global); for (int k = 0; k < 3; k++) { il.verts.Add(t[i + k]); il.b.Encapsulate(p[t[i + k]]); }
            }
        }
        return new List<Ilha>(mapa.Values);
    }
    static bool CorpoAmortecedor(Bounds b)
    {
        Vector3 c = b.center, s = b.size; float ax = Mathf.Abs(c.x);
        return ax > .06f && ax < .17f && c.y > .40f && c.y < .57f && c.z > -.72f && c.z < -.54f && s.y > .12f && s.y < .26f && s.x < .08f && s.z < .14f;
    }
    static bool TampaAmortecedor(Bounds b)
    {
        Vector3 c = b.center, s = b.size; float ax = Mathf.Abs(c.x);
        return ax > .06f && ax < .17f && c.y > .57f && c.y < .65f && c.z > -.64f && c.z < -.55f && s.x < .08f && s.y < .09f && s.z < .08f;
    }
    IEnumerator RodarAmortecedores()
    {
        const int tipo = 1; KxGame.MotoEscolhida = tipo;
        var m = Montar(tipo); yield return null; Neutra(m); yield return null;
        var lp = m.leanPivot; var perfil = MotoOficinaPerfil.Para(tipo);
        if (perfil.amortecedores.Length > 0) throw new InvalidDataException("Perfil da CG já tem amortecedores autorados; restaure o perfil antes de repetir.");
        var originais = new List<MotoOficinaPerfil.Original>(perfil.originais);
        string pasta = "Assets/KxMotos/Resources/Pecas/Amortecedores/moto_" + tipo; Directory.CreateDirectory(pasta); AssetDatabase.Refresh();
        var corpoLado = new[] { new List<Vector3>(), new List<Vector3>() }; var tampaLado = new Bounds?[2];
        var novos = new List<MotoOficinaPerfil.Amortecedor>[2] { new List<MotoOficinaPerfil.Amortecedor>(), new List<MotoOficinaPerfil.Amortecedor>() };
        // 1ª passada: ilhas de todas as peças fixas; as que têm a forma de mola/haste definem a região
        // de cada amortecedor. 2ª passada: qualquer ilha inteira dentro dessa região (pedaços da mola
        // que o particionamento deixou em outro fragmento, p.ex. Original_Rabeta) também sai.
        var registros = new List<(Renderer r, Mesh mesh, Vector3[] v, Matrix4x4[] M, Vector3[] p, List<Ilha> ilhas)>();
        var regiao = new Bounds?[2];
        foreach (var r in lp.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer || !Fixa(r, m)) continue;
            var mesh = MalhaDe(r); if (mesh == null || !mesh.isReadable) continue;
            var v = mesh.vertices; var M = Matrizes(r, mesh, lp); var p = new Vector3[v.Length]; for (int i = 0; i < v.Length; i++) p[i] = M[i].MultiplyPoint3x4(v[i]);
            var ilhas = Ilhas(mesh, p); registros.Add((r, mesh, v, M, p, ilhas));
            foreach (var il in ilhas)
            {
                if (!CorpoAmortecedor(il.b)) continue; int lado = il.b.center.x >= 0f ? 1 : 0;
                if (regiao[lado] == null) regiao[lado] = il.b; else { var bb = regiao[lado].Value; bb.Encapsulate(il.b); regiao[lado] = bb; }
            }
        }
        for (int lado = 0; lado < 2; lado++) if (regiao[lado] != null) { var bb = regiao[lado].Value; bb.Expand(.03f);   /* Expand soma ao tamanho: 15 mm de cada lado */ bb.max += new Vector3(0f, .04f, 0f); regiao[lado] = bb; }   // a mola sobe até a tampa do olhal
        bool Dentro(Bounds b, int lado) => regiao[lado] != null && regiao[lado].Value.Contains(b.min) && regiao[lado].Value.Contains(b.max);
        foreach (var reg in registros)
        {
            var r = reg.r; var mesh = reg.mesh; var v = reg.v; var M = reg.M; var p = reg.p;
            var remover = new HashSet<int>(); var trisLado = new[] { new List<int>(), new List<int>() };
            foreach (var il in reg.ilhas)
            {
                int lado = il.b.center.x >= 0f ? 1 : 0;
                // tampa do olhal superior (só para achar o ponto de fixação; fica no quadro)
                if (TampaAmortecedor(il.b) && il.b.size.x < .06f) { if (tampaLado[lado] == null) tampaLado[lado] = il.b; else { var bb = tampaLado[lado].Value; bb.Encapsulate(il.b); tampaLado[lado] = bb; } }
                if (!CorpoAmortecedor(il.b) && !Dentro(il.b, lado)) continue;
                foreach (int t in il.tris) { remover.Add(t); trisLado[lado].Add(t); }
                foreach (int i in il.verts) corpoLado[lado].Add(p[i]);
                log.AppendLine($"  ilha do amortecedor em {r.name}: {il.tris.Count} triângulos, centro {il.b.center.ToString("F3")} tamanho {il.b.size.ToString("F3")}");
            }
            if (remover.Count == 0) continue;
            mesh = MalhaFonte(originais, mesh); if (mesh == null) throw new InvalidDataException("Malha do amortecedor gerada em tempo de execução sem fonte no perfil: " + r.name);
            // malha fixa sem o amortecedor (mesmos vértices; só os triângulos saem)
            var sem = Instantiate(mesh); sem.name = mesh.name + "_sem_amortecedor"; int g = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s); var fica = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3, g++) if (!remover.Contains(g)) { fica.Add(t[i]); fica.Add(t[i + 1]); fica.Add(t[i + 2]); }
                sem.SetTriangles(fica, s, false);
            }
            sem.RecalculateBounds();
            var salva = KxMeshAutoria.Guardar(sem, pasta + "/" + Nome(r.name) + "_" + Nome(mesh.name) + "_sem_amortecedor.asset");
            if (!TrocarNoPerfil(m, originais, r, mesh, salva)) throw new InvalidDataException("Amortecedor em peça fora do modelo: " + r.name);
            // malha do amortecedor no espaço do LeanPivot, mesmas submalhas/materiais
            var ns = mesh.normals; var uv = mesh.uv;
            for (int lado = 0; lado < 2; lado++)
            {
                if (trisLado[lado].Count == 0) continue;
                var conjunto = new HashSet<int>(trisLado[lado]); var mapa = new Dictionary<int, int>(); var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pu = new List<Vector2>();
                var subs = new List<int>[mesh.subMeshCount]; g = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    subs[s] = new List<int>(); var t = mesh.GetTriangles(s);
                    for (int i = 0; i < t.Length; i += 3, g++)
                    {
                        if (!conjunto.Contains(g)) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            int a = t[i + k];
                            if (!mapa.TryGetValue(a, out int idx))
                            {
                                idx = pv.Count; mapa[a] = idx; pv.Add(p[a]);
                                pn.Add(ns.Length == v.Length ? M[a].inverse.transpose.MultiplyVector(ns[a]).normalized : Vector3.up);
                                pu.Add(uv.Length == v.Length ? uv[a] : Vector2.zero);
                            }
                            subs[s].Add(idx);
                        }
                    }
                }
                var am = new Mesh { name = "Amortecedor_" + (lado == 1 ? "dir_" : "esq_") + Nome(r.name) };
                if (pv.Count > 65000) am.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                am.SetVertices(pv); am.SetNormals(pn); am.SetUVs(0, pu); am.subMeshCount = mesh.subMeshCount;
                for (int s = 0; s < subs.Length; s++) am.SetTriangles(subs[s], s, false);
                am.RecalculateBounds(); if (mesh.tangents.Length == v.Length) am.RecalculateTangents();
                var amSalva = KxMeshAutoria.Guardar(am, pasta + "/" + am.name + ".asset");
                novos[lado].Add(new MotoOficinaPerfil.Amortecedor { malha = amSalva, materiais = r.sharedMaterials, origem = MotoOficinaPerfil.Caminho(r.transform, lp) });
            }
            yield return null;
        }
        var lista = new List<MotoOficinaPerfil.Amortecedor>();
        for (int lado = 0; lado < 2; lado++)
        {
            if (novos[lado].Count == 0) throw new InvalidDataException("Amortecedor " + (lado == 1 ? "direito" : "esquerdo") + " não encontrado");
            // eixo principal da mola/haste (potência sobre a covariância)
            var pts = corpoLado[lado]; Vector3 c = Vector3.zero; foreach (var q in pts) c += q; c /= pts.Count;
            float xx = 0, xy = 0, xz = 0, yy = 0, yz = 0, zz = 0;
            foreach (var q in pts) { var d = q - c; xx += d.x * d.x; xy += d.x * d.y; xz += d.x * d.z; yy += d.y * d.y; yz += d.y * d.z; zz += d.z * d.z; }
            Vector3 eixo = Vector3.down;
            for (int k = 0; k < 64; k++) eixo = new Vector3(xx * eixo.x + xy * eixo.y + xz * eixo.z, xy * eixo.x + yy * eixo.y + yz * eixo.z, xz * eixo.x + yz * eixo.y + zz * eixo.z).normalized;
            if (eixo.y > 0f) eixo = -eixo;
            float tMin = float.MaxValue, tMax = float.MinValue; foreach (var q in pts) { float t = Vector3.Dot(q - c, eixo); tMin = Mathf.Min(tMin, t); tMax = Mathf.Max(tMax, t); }
            Vector3 baseInf = c + eixo * tMax;
            // olhal superior: ponto do eixo mais próximo do centro da tampa (ou o topo da mola, sem tampa)
            Vector3 topo = tampaLado[lado] != null ? c + eixo * Vector3.Dot(tampaLado[lado].Value.center - c, eixo) : c + eixo * tMin;
            // olhal inferior tem de cair na balança: distância até a geometria dela
            float dist = float.MaxValue;
            if (m.BalancaTras != null)
                foreach (var br in m.BalancaTras.GetComponentsInChildren<Renderer>())
                {
                    var bm = MalhaDe(br); if (bm == null || !bm.isReadable) continue; var bv = bm.vertices; var BM = Matrizes(br, bm, lp);
                    for (int i = 0; i < bv.Length; i += 2) dist = Mathf.Min(dist, Vector3.Distance(BM[i].MultiplyPoint3x4(bv[i]), baseInf));
                }
            log.AppendLine($"  lado {(lado == 1 ? "direito" : "esquerdo")}: topo {topo.ToString("F4")} base {baseInf.ToString("F4")} eixo {eixo.ToString("F3")} comprimento {F((baseInf - topo).magnitude)} m; olhal inferior a {F(dist * 1000f)} mm da balança");
            if (m.BalancaTras == null || dist > .04f) throw new InvalidDataException("Olhal inferior longe da balança: " + F(dist) + " m");
            foreach (var a in novos[lado]) { a.topo = topo; a.baseInferior = baseInf; lista.Add(a); }
        }
        perfil.originais = originais.ToArray(); perfil.amortecedores = lista.ToArray();
        EditorUtility.SetDirty(perfil); AssetDatabase.SaveAssets();
        log.AppendLine($"  CG: {lista.Count} malhas de amortecedor gravadas no perfil");
    }
}
#endif
