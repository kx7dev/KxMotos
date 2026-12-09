using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Auditoria do mapa Projeto Grau 2: confere TODA planta ligada (árvores/arbustos/rochedos novos do KxNatureza e
    /// palmeiras/pinheiros/plantas originais) contra a zona de exclusão do KxSoloMapa: tronco fora da pista, a pelo
    /// menos 1,5 m dela, nada por cima (túnel/ponte), e cada volume de colisão de planta ligado tem uma planta perto
    /// (senão é colisão invisível). Relatório: Logs/Visual/auditoria_vegetacao.txt (código de saída 1 se houver erro).
    /// Uso: -executeMethod KxMotos.EditorTools.KxAuditoriaVegetacao.Batch
    /// </summary>
    public static class KxAuditoriaVegetacao
    {
        public static void Batch()
        {
            var cena = EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
            var solo = new KxSoloMapa(cena);
            var raiz = cena.GetRootGameObjects().FirstOrDefault(g => g.name == "KxNatureza");
            var novos = raiz != null ? raiz.transform.Find("Modelos") : null;
            var troca = raiz != null ? raiz.GetComponent<KxNaturezaTroca>() : null;
            var sb = new StringBuilder(); int erros = 0, total = 0;
            var regraAudit = new KxSoloMapa.Regra { raio = .3f, folgaRua = 1.5f, declive = 99f, livreAcima = 6f, calcadaOk = true };
            var pes = new System.Collections.Generic.List<Vector3>();

            void Conferir(string nome, Vector3 pe)
            {
                total++; pes.Add(pe);
                var regra = regraAudit;
                if (nome.StartsWith("Arbusto") || nome.StartsWith("Bush") || nome.StartsWith("Rochedo")) regra.folgaRua = .9f;
                if (solo.Valido(pe, regra, out _, out string m)) return;
                if (m == "sem chão" || m.StartsWith("borda") || m.Contains("Agua") || m.Contains("Construcao") && !m.StartsWith("coberto")) { sb.AppendLine($"aviso {nome} {pe:F1}: {m}"); return; }
                erros++; sb.AppendLine($"ERRO  {nome} {pe:F1}: {m}");
            }

            if (novos != null)
                foreach (Transform t in novos)
                {
                    var rs = t.GetComponentsInChildren<Renderer>(true);
                    var tronco = rs.FirstOrDefault(r => r.sharedMaterials.Any(m => m && m.name.Contains("tronco"))) ?? rs.FirstOrDefault();
                    if (tronco == null) continue;
                    Conferir(t.name, tronco.sharedMaterials.Any(m => m && m.name.Contains("tronco")) ? KxSoloMapa.Pe(tronco, tronco.sharedMaterials.First(m => m && m.name.Contains("tronco")).name) : KxSoloMapa.Pe(tronco));
                }
            var trocados = troca != null ? new System.Collections.Generic.HashSet<Renderer>(troca.originais) : new System.Collections.Generic.HashSet<Renderer>();
            var vistos = new System.Collections.Generic.HashSet<GameObject>();
            foreach (var r in cena.GetRootGameObjects().Where(g => g.name != "KxNatureza").SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
            {
                if (trocados.Contains(r) || r.sharedMaterials.Length == 0 || r.sharedMaterials.Any(m => m == null || KxSoloMapa.Classificar(m) != Solo.Ignorar)) continue;
                var lg = r.GetComponentInParent<LODGroup>(); var dono = lg != null ? lg.gameObject : r.gameObject;
                if (!vistos.Add(dono) || Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 30f) continue;
                Conferir(dono.name, KxSoloMapa.Pe(r));
            }
            // volumes de colisão sem planta perto = colisão invisível
            int soltos = 0;
            foreach (var c in cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Collider>(false)).Where(c => c.name.StartsWith("Colisão")))
            {
                var b = c.bounds;
                if (pes.Any(p => new Vector2(p.x - b.center.x, p.z - b.center.z).magnitude < 3f)) continue;
                // e se estiver na pista é erro
                bool naPista = solo.Em(b.center.x, b.center.z).Any(e => e.s == Solo.Rua && e.y > b.min.y - 2f && e.y < b.max.y);
                soltos++; if (naPista) { erros++; sb.AppendLine($"ERRO  colisão invisível na pista: {c.name} {b.center:F1}"); }
                else sb.AppendLine($"aviso colisão sem planta perto: {c.name} {b.center:F1}");
            }
            sb.Insert(0, $"{(erros == 0 ? "PASSOU" : "FALHOU")} — {total} plantas conferidas, {erros} erros, {soltos} colisões sem planta perto\n");
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/auditoria_vegetacao.txt", sb.ToString());
            Debug.Log("[KxAuditoriaVegetacao] " + sb.ToString().Split('\n')[0]);
            EditorApplication.Exit(erros == 0 ? 0 : 1);
        }
    }
}
