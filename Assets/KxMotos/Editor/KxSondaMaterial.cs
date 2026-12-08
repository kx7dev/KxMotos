using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Diagnóstico: que objeto e que material aparecem num ponto do mapa (raio da câmera até a superfície).
    /// Lote: -executeMethod KxMotos.EditorTools.KxSondaMaterial.Batch -kxRaios "px,py,pz,ax,ay,az;..."
    /// Saída: Logs/Visual/sonda.txt. Só lê a cena (não salva nada).
    /// </summary>
    public static class KxSondaMaterial
    {
        public static void Batch()
        {
            var sb = new StringBuilder();
            try
            {
                EditorSceneManager.OpenScene(KxInventarioVisual.CenaMapa, OpenSceneMode.Single);
                Physics.SyncTransforms();
                var args = Environment.GetCommandLineArgs();
                int i = Array.IndexOf(args, "-kxRaios");
                foreach (var raio in args[i + 1].Split(';'))
                {
                    var v = raio.Split(',').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    var o = new Vector3(v[0], v[1], v[2]); var alvo = new Vector3(v[3], v[4], v[5]);
                    sb.Append(raio).Append(" -> ");
                    // o colisor pode não ser a malha desenhada: procura o renderer mais próximo do ponto atingido
                    if (!Physics.Raycast(o, (alvo - o).normalized, out var h, 2000f)) { sb.AppendLine("nada"); continue; }
                    sb.Append($"colisor {h.collider.name} em {h.point} | ");
                    // submalha atingida (quando o colisor usa a mesma malha do desenho)
                    var mc = h.collider as MeshCollider; var mr = h.collider.GetComponent<MeshRenderer>(); var mf = h.collider.GetComponent<MeshFilter>();
                    if (mc != null && mr != null && mf != null && mc.sharedMesh != null && h.triangleIndex >= 0)
                    {
                        var mesh = mc.sharedMesh; int tri = h.triangleIndex * 3, acc = 0;
                        for (int s = 0; s < mesh.subMeshCount; s++)
                        {
                            int n = (int)mesh.GetIndexCount(s);
                            if (tri < acc + n) { var m = s < mr.sharedMaterials.Length ? mr.sharedMaterials[s] : null; sb.Append($"SUBMALHA {s}: {(m != null ? m.name : "?")} (malha do colisor {(mc.sharedMesh == mf.sharedMesh ? "=" : "≠")} desenho) | "); break; }
                            acc += n;
                        }
                    }
                    var rs = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                        .Where(r => r.bounds.SqrDistance(h.point) < 0.05f).Take(6);
                    foreach (var r in rs)
                        sb.Append(r.name).Append(" [").Append(string.Join(", ", r.sharedMaterials.Where(m => m != null).Select(m => m.name + "/" + m.shader.name.Split('/').Last()))).Append("]  ");
                    sb.AppendLine();
                }
            }
            catch (Exception e) { sb.AppendLine("ERRO " + e); }
            Directory.CreateDirectory("Logs/Visual");
            File.WriteAllText("Logs/Visual/sonda.txt", sb.ToString());
            EditorApplication.Exit(0);
        }
    }
}
