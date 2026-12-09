using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Vegetação do mapa Projeto Grau 2 (as árvores e arbustos originais, mais vivos):
    ///  1. Materiais: folhas, galhos, troncos, coqueiros e arbustos passam para o shader KxMotos/Vegetacao (o URP Lit com
    ///     vento: balanço da planta e tremor das folhas; verso da folha certo, variação de tom e sol atravessando a folha).
    ///     Mesmas texturas e cores. Os proxies invisíveis de colisão ("ColisãoArvore", material No Name) não são tocados.
    ///  2. Níveis de detalhe: os LODGroups das árvores trocam de nível com transição suave (cross-fade com pontilhado,
    ///     sem "estalo") e o último nível some só bem longe; os níveis distantes não projetam sombra (economia).
    ///  3. Grama 3D: mede, numa grade de 0,5 m, onde o chão VISÍVEL é gramado (modo Terreno do KxSuperficieRealista,
    ///     plano) — se houver rua, calçada ou piso por cima (até 2,5 m acima), não conta — e grava a altura do chão e o
    ///     material em Resources/Mapas/ProjetoGrau2_grama.bytes (blocos de 16 m, compactado). O jogo (KxVegetacao.cs)
    ///     desenha os tufos perto da câmera a partir disso.
    /// Lote (cópia de QA): Unity.exe -batchmode -projectPath &lt;copia&gt; -executeMethod KxMotos.EditorTools.KxVegetacaoMapa.Batch -logFile &lt;log&gt;
    /// Relatório em Logs/Visual/vegetacao.txt.
    /// </summary>
    public static class KxVegetacaoMapa
    {
        public const string ArquivoGrama = "Assets/KxMotos/Resources/Mapas/ProjetoGrau2_grama.bytes";
        public const string ShaderVegetacao = "KxMotos/Vegetacao";
        public const float Passo = 0.5f;      // grade da grama (m)
        public const int Lado = 32;           // subcélulas por bloco (16 m)
        const int CamadaTemp = 31;
        const float AlturaCobertura = 2.5f;
        static readonly StringBuilder rel = new StringBuilder();

        public static void Batch()
        {
            int code = 0;
            try
            {
                CriarMaterialGrama();
                var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
                ConverterMateriais(cena);
                AjustarLODs(cena);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                ExportarGrama(cena);
                AssetDatabase.SaveAssets();
            }
            catch (Exception e) { Debug.LogException(e); rel.AppendLine("ERRO: " + e); code = 1; }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/vegetacao.txt", rel.ToString());
            Debug.Log("[KxVegetacaoMapa]\n" + rel);
            EditorApplication.Exit(code);
        }

        [MenuItem("KxMotos/Visual/Vegetação (vento, LOD e grama 3D)", priority = 31)]
        public static void Menu()
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            ConverterMateriais(cena); AjustarLODs(cena);
            EditorSceneManager.MarkSceneDirty(cena); EditorSceneManager.SaveScene(cena);
            ExportarGrama(cena); AssetDatabase.SaveAssets();
            Debug.Log(rel.ToString());
        }

        /// <summary>Material-modelo da grama 3D (Resources: entra no build com o shader).</summary>
        static void CriarMaterialGrama()
        {
            const string caminho = "Assets/KxMotos/Resources/Visual/kx_grama_perto.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(caminho) != null) return;
            var sh = Shader.Find("KxMotos/GramaPerto");
            if (sh == null) throw new Exception("shader KxMotos/GramaPerto não encontrado");
            var m = new Material(sh) { name = "kx_grama_perto", enableInstancing = false };
            AssetDatabase.CreateAsset(m, caminho);
            rel.AppendLine("material da grama 3D criado: " + caminho);
        }

        // ------------------------------------------------------------------ 1. materiais
        static bool EhVegetacao(Renderer r)
        {
            string n = (r.name + " " + (r.transform.parent ? r.transform.parent.name : "")).ToLowerInvariant();
            if (n.Contains("colis") || n.Contains("collider")) return false;
            string mn = string.Join("|", r.sharedMaterials.Where(m => m != null).Select(m => m.name)).ToLowerInvariant();
            return n.Contains("tree") || n.Contains("arvore") || n.Contains("árvore") || n.Contains("palm") || n.Contains("coqueiro") || n.Contains("bush")
                || n.Contains("arbusto") || n.Contains("planta") || n.Contains("lodsarvores")
                || mn.Contains("leaf") || mn.Contains("folha") || mn.Contains("tree") || mn.Contains("branch") || mn.Contains("palm") || mn.Contains("bush")
                || mn.Contains("shrub") || mn.Contains("plants") || mn.Contains("pine") || mn.Contains("arvores");
        }

        static bool MaterialDePlanta(Material m)
        {
            string n = m.name.ToLowerInvariant();
            if (n == "no name" || n.Contains("decal") || n.Contains("captura") || n.Contains("chatgpt") || n.Contains("whatsapp") || n.Contains("materiais") || n.Contains("dirt") || n.Contains("ground") || n.Contains("grass") || n.Contains("grama") || n.Contains("calçada")
                || n.Contains("concrete") || n.Contains("road") || n.Contains("asphalt") || n.Contains("pavement")) return false;
            bool clip = m.IsKeywordEnabled("_ALPHATEST_ON") || (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > .5f);
            bool lit = m.shader != null && m.shader.name == "Universal Render Pipeline/Lit";
            bool kxNenhum = m.shader != null && m.shader.name == "KxMotos/SuperficieRealista" && !m.IsKeywordEnabled("_KXMODO_REALCAR")
                            && !m.IsKeywordEnabled("_KXMODO_SUBSTITUIR") && !m.IsKeywordEnabled("_KXMODO_TERRENO");
            bool nomePlanta = n.Contains("trunk") || n.Contains("tree") || n.Contains("branch") || n.Contains("palm") || n.Contains("pine") || n.Contains("shrub")
                || n.Contains("bush") || n.Contains("plant") || n.Contains("arvore") || n.Contains("folha") || n.Contains("leaf") || n.Contains("tronco")
                || n.Contains("winter_park") || n.Contains("madeira-de-tronco");
            return nomePlanta && (clip || lit || kxNenhum);
        }

        static void ConverterMateriais(UnityEngine.SceneManagement.Scene cena)
        {
            var sh = Shader.Find(ShaderVegetacao);
            if (sh == null) throw new Exception("shader " + ShaderVegetacao + " não encontrado");
            var mats = new Dictionary<Material, int>();
            var foraDePlanta = new HashSet<Material>();   // usados também por algo que não é planta (chão, banco, placa...)
            foreach (var r in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                bool veg = EhVegetacao(r);
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (!veg) { foraDePlanta.Add(m); continue; }
                    if (m.shader == sh || MaterialDePlanta(m)) { mats.TryGetValue(m, out int c); mats[m] = c + 1; }
                }
            }
            // prefabs e outras cenas também usam materiais do mapa? (só confere os do próprio mapa: os de fora não são tocados)
            foreach (var m in foraDePlanta) if (mats.Remove(m)) rel.AppendLine($"material {m.name}: usado também fora de plantas → não muda");
            int convertidos = 0;
            foreach (var kv in mats.OrderByDescending(k => k.Value))
            {
                var m = kv.Key;
                if (AssetDatabase.GetAssetPath(m).Length == 0) continue;
                bool clip = m.IsKeywordEnabled("_ALPHATEST_ON") || (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > .5f);
                string antes = m.shader.name;
                if (m.shader != sh)
                {
                    // mesmas propriedades do Lit: trocar o shader mantém texturas, cores, recorte e dupla face
                    int fila = m.renderQueue;
                    m.shader = sh;
                    m.renderQueue = fila;
                    convertidos++;
                }
                string n = m.name.ToLowerInvariant();
                bool tronco = !clip || n.Contains("trunk") || n.Contains("log") || n.Contains("tronco");
                bool arbusto = n.Contains("shrub") || n.Contains("bush") || n.Contains("plants");
                m.SetFloat("_KxVentoForca", arbusto ? .55f : 1f);
                m.SetFloat("_KxVentoFolhas", tronco ? 0f : 1f);
                m.SetFloat("_KxTranslucidez", tronco ? 0f : .4f);
                m.SetFloat("_KxVariacaoCor", tronco ? .15f : .55f);
                m.SetFloat("_KxSaturacao", tronco ? 1f : .88f);
                EditorUtility.SetDirty(m);
                rel.AppendLine($"material {m.name} ({kv.Value} objetos): {antes} → Vegetacao{(tronco ? " [tronco]" : arbusto ? " [arbusto]" : " [folhas]")}");
            }
            rel.AppendLine($"materiais de vegetação: {mats.Count} ({convertidos} trocados agora)");
        }

        // ------------------------------------------------------------------ 2. LODs
        static void AjustarLODs(UnityEngine.SceneManagement.Scene cena)
        {
            int grupos = 0, niveis = 0, semSombra = 0;
            var resumo = new Dictionary<string, int>();
            foreach (var g in cena.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<LODGroup>(true)))
            {
                var lods = g.GetLODs();
                if (lods.Length == 0) continue;
                bool veg = lods.SelectMany(l => l.renderers).Any(r => r != null && EhVegetacao(r));
                if (!veg) continue;
                grupos++; niveis += lods.Length;
                string chave = lods.Length + " níveis: " + string.Join(" / ", lods.Select(l => (l.screenRelativeTransitionHeight * 100f).ToString("0.0") + "%"));
                resumo.TryGetValue(chave, out int c); resumo[chave] = c + 1;
                // a última transição (sumir) mais longe: árvore some só quando ocupa menos de 0,6 % da tela
                lods[lods.Length - 1].screenRelativeTransitionHeight = Mathf.Min(lods[lods.Length - 1].screenRelativeTransitionHeight, .006f);
                for (int i = 0; i < lods.Length; i++)
                {
                    lods[i].fadeTransitionWidth = .25f;
                    if (i > 0)
                        foreach (var r in lods[i].renderers)
                            if (r != null && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; semSombra++; }
                }
                g.fadeMode = LODFadeMode.CrossFade;
                g.animateCrossFading = true;
                g.SetLODs(lods);
                EditorUtility.SetDirty(g);
            }
            rel.AppendLine($"LODGroups de vegetação: {grupos} ({niveis} níveis); renderers de nível distante sem sombra: {semSombra}");
            foreach (var kv in resumo.OrderByDescending(k => k.Value)) rel.AppendLine($"  {kv.Value}× {kv.Key}");
        }

        // ------------------------------------------------------------------ 3. grama 3D
        static bool EhGramado(Material m) => m != null && m.shader != null && m.shader.name == "KxMotos/SuperficieRealista" && m.IsKeywordEnabled("_KXMODO_TERRENO");
        static bool Recortado(Material m) => m != null && (m.IsKeywordEnabled("_ALPHATEST_ON") || (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > .5f));

        internal static void ExportarGrama(UnityEngine.SceneManagement.Scene cena)
        {
            var t0 = DateTime.Now;
            var raiz = new GameObject("tmpGrama");
            var porColisor = new Dictionary<EntityId, (MeshRenderer r, Mesh m)>();
            var gramados = new List<Material>();
            var areaGrama = new List<Bounds>();
            foreach (var r in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mats = r.sharedMaterials;
                if (mats.All(m => m == null || m.renderQueue >= 3000)) continue;   // transparentes (mar, vidro) não cobrem
                var go = new GameObject(r.name) { layer = CamadaTemp };
                go.transform.SetParent(raiz.transform, false);
                go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                go.transform.localScale = r.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                porColisor[mc.GetEntityId()] = (r, mf.sharedMesh);
                bool temGrama = false;
                foreach (var m in mats) if (EhGramado(m)) { temGrama = true; if (!gramados.Contains(m)) gramados.Add(m); }
                if (temGrama) areaGrama.Add(r.bounds);
            }
            Physics.SyncTransforms();
            rel.AppendLine($"grama: {gramados.Count} materiais de gramado ({string.Join(", ", gramados.Select(m => m.name))}); {areaGrama.Count} objetos com gramado; colisores temporários {porColisor.Count} ({(DateTime.Now - t0).TotalSeconds:0} s)");

            // blocos de 16 m que tocam objetos com gramado
            float bloco = Lado * Passo;
            var blocos = new HashSet<(int, int)>();
            foreach (var b in areaGrama)
                for (int bx = Mathf.FloorToInt(b.min.x / bloco); bx <= Mathf.FloorToInt(b.max.x / bloco); bx++)
                    for (int bz = Mathf.FloorToInt(b.min.z / bloco); bz <= Mathf.FloorToInt(b.max.z / bloco); bz++)
                        blocos.Add((bx, bz));
            float yTopo = areaGrama.Max(b => b.max.y) + 60f;
            rel.AppendLine($"grama: {blocos.Count} blocos candidatos");

            const int MaxHits = 8;
            int nCantos = (Lado + 1) * (Lado + 1);
            var lista = blocos.OrderBy(b => b.Item2).ThenBy(b => b.Item1).ToList();
            var saida = new List<(int bx, int bz, float baseY, short[] alt, byte[] mask, byte mat)>();
            long raios = 0, gramaSub = 0;
            var cmds = new NativeArray<RaycastCommand>(nCantos, Allocator.Persistent);
            var hits = new NativeArray<RaycastHit>(nCantos * MaxHits, Allocator.Persistent);
            var qp = new QueryParameters(1 << CamadaTemp, false, QueryTriggerInteraction.Ignore, false);
            var cacheSub = new Dictionary<Mesh, int[]>();
            try
            {
                foreach (var (bx, bz) in lista)
                {
                    for (int j = 0; j <= Lado; j++)
                        for (int i = 0; i <= Lado; i++)
                        {
                            var o = new Vector3(bx * bloco + i * Passo, yTopo, bz * bloco + j * Passo);
                            cmds[j * (Lado + 1) + i] = new RaycastCommand(o, Vector3.down, qp, 2000f);
                        }
                    RaycastCommand.ScheduleBatch(cmds, hits, 64, MaxHits).Complete();
                    raios += nCantos;
                    var altura = new float[nCantos]; var ehGrama = new byte[nCantos]; var temChao = new bool[nCantos];
                    for (int k = 0; k < nCantos; k++)
                    {
                        // acertos do mais alto para o mais baixo (a lista não vem ordenada)
                        var hs = new List<RaycastHit>();
                        for (int h = 0; h < MaxHits; h++) { var hh = hits[k * MaxHits + h]; if (hh.colliderEntityId == default(EntityId)) break; hs.Add(hh); }
                        hs.Sort((a, b) => b.point.y.CompareTo(a.point.y));
                        float topoSolido = float.MaxValue;   // superfície opaca mais baixa já vista (que cobre o que está abaixo)
                        foreach (var hh in hs)
                        {
                            if (!porColisor.TryGetValue(hh.colliderEntityId, out var rm)) continue;
                            var mat = MaterialDoTriangulo(rm.r, rm.m, hh.triangleIndex, cacheSub);
                            // gramado primeiro: o dos canteiros é terreno com recorte (alpha clip) e é chão de verdade
                            if (EhGramado(mat) && hh.normal.y > .72f)
                            {
                                // gramado: vale se nada sólido estiver logo acima (rua, calçada, piso)
                                if (topoSolido - hh.point.y > AlturaCobertura || topoSolido == float.MaxValue)
                                {
                                    altura[k] = hh.point.y; temChao[k] = true;
                                    ehGrama[k] = (byte)(gramados.IndexOf(mat) + 1);
                                }
                                break;
                            }
                            if (Recortado(mat)) continue;        // folhas e cartões de planta não cobrem o chão
                            topoSolido = Mathf.Min(topoSolido, hh.point.y);
                            if (hh.normal.y > .3f && topoSolido < float.MaxValue)
                            {
                                // chão sólido que não é gramado: guarda a altura (vizinhos usam) e para
                                altura[k] = hh.point.y; temChao[k] = true;
                                // continua: pode haver gramado logo abaixo coberto (fica descartado pela regra acima)
                            }
                        }
                    }
                    // subcélula com grama: pelo menos 3 dos 4 cantos gramados
                    var mask = new byte[Lado * Lado]; int nSub = 0;
                    for (int j = 0; j < Lado; j++)
                        for (int i = 0; i < Lado; i++)
                        {
                            int a = j * (Lado + 1) + i;
                            byte[] cs = { ehGrama[a], ehGrama[a + 1], ehGrama[a + Lado + 1], ehGrama[a + Lado + 2] };
                            int n = cs.Count(c => c != 0);
                            if (n < 3) continue;
                            mask[j * Lado + i] = cs.Where(c => c != 0).GroupBy(c => c).OrderByDescending(gq => gq.Count()).First().Key;
                            nSub++;
                        }
                    if (nSub == 0) continue;
                    // cantos que não são gramado (beira de rua/meio-fio) usam a média dos vizinhos gramados: a grama não sobe no meio-fio
                    var alt = (float[])altura.Clone();
                    for (int j = 0; j <= Lado; j++)
                        for (int i = 0; i <= Lado; i++)
                        {
                            int k = j * (Lado + 1) + i;
                            if (ehGrama[k] != 0) continue;
                            float s = 0; int c = 0;
                            for (int dj = -1; dj <= 1; dj++)
                                for (int di = -1; di <= 1; di++)
                                {
                                    int ii = i + di, jj = j + dj;
                                    if (ii < 0 || jj < 0 || ii > Lado || jj > Lado) continue;
                                    int kk = jj * (Lado + 1) + ii;
                                    if (ehGrama[kk] != 0) { s += altura[kk]; c++; }
                                }
                            alt[k] = c > 0 ? s / c : (temChao[k] ? altura[k] : 0f);
                        }
                    float baseY = float.MaxValue;
                    for (int k = 0; k < nCantos; k++) if (ehGrama[k] != 0) baseY = Mathf.Min(baseY, alt[k]);
                    // alturas a cada 1 m (cantos pares) e máscara em bits; o material é o que mais aparece no bloco
                    int l2 = Lado / 2 + 1;
                    var cm = new short[l2 * l2];
                    for (int j = 0; j < l2; j++)
                        for (int i = 0; i < l2; i++)
                            cm[j * l2 + i] = (short)Mathf.Clamp(Mathf.RoundToInt((alt[(j * 2) * (Lado + 1) + i * 2] - baseY) * 100f), -32000, 32000);
                    byte matBloco = mask.Where(c => c != 0).GroupBy(c => c).OrderByDescending(gq => gq.Count()).First().Key;
                    var bits = new byte[Lado * Lado / 8];
                    for (int q = 0; q < mask.Length; q++) if (mask[q] != 0) bits[q >> 3] |= (byte)(1 << (q & 7));
                    saida.Add((bx, bz, baseY, cm, bits, matBloco));
                    gramaSub += nSub;
                }
            }
            finally { cmds.Dispose(); hits.Dispose(); Object.DestroyImmediate(raiz); }

            // arquivo: cabeçalho + blocos (alturas em diferenças por linha: compacta bem)
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                using (var w = new BinaryWriter(gz))
                {
                    w.Write(0x4B584732);   // "KXG2": alturas a cada 1 m ((Lado/2+1)² em cm, diferenças), máscara Lado² em bits, material por bloco
                    w.Write(Passo); w.Write(Lado);
                    w.Write(gramados.Count);
                    foreach (var m in gramados) w.Write(m.name);
                    w.Write(saida.Count);
                    foreach (var (bx, bz, baseY, cm, mask, mat) in saida)
                    {
                        w.Write((short)bx); w.Write((short)bz); w.Write(baseY); w.Write(mat);
                        short ant = 0;
                        for (int k = 0; k < cm.Length; k++) { w.Write((short)(cm[k] - ant)); ant = cm[k]; }
                        w.Write(mask);
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(ArquivoGrama));
                File.WriteAllBytes(ArquivoGrama, ms.ToArray());
            }
            AssetDatabase.ImportAsset(ArquivoGrama);
            rel.AppendLine($"grama: {raios:N0} raios, {saida.Count} blocos com grama, {gramaSub * Passo * Passo:N0} m² de gramado; arquivo {new FileInfo(ArquivoGrama).Length / 1024} KB; {(DateTime.Now - t0).TotalSeconds:0} s");
        }

        static Material MaterialDoTriangulo(MeshRenderer r, Mesh m, int tri, Dictionary<Mesh, int[]> cache)
        {
            var mats = r.sharedMaterials;
            if (mats.Length == 1 || m.subMeshCount == 1 || tri < 0) return mats.Length > 0 ? mats[0] : null;
            if (!cache.TryGetValue(m, out var inicio))
            {
                inicio = new int[m.subMeshCount];
                for (int s = 0; s < m.subMeshCount; s++) inicio[s] = (int)(m.GetSubMesh(s).indexStart / 3);
                cache[m] = inicio;
            }
            int sub = 0;
            for (int s = 0; s < inicio.Length; s++) if (tri >= inicio[s]) sub = s;
            return sub < mats.Length ? mats[sub] : mats[mats.Length - 1];
        }
    }
}
