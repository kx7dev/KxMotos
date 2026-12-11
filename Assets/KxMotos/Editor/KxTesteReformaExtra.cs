using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public static partial class KxTesteReforma
    {
        static partial void ExtraModo(string modo, MotoController m, int k, ref IEnumerator it)
        {
            if (modo == "raspagem") it = Raspagem(m, k); if (modo == "esterco") it = Esterco(m, k); if (modo == "garupa") it = Garupa(m, k); if (modo == "fps") it = Fps(m, k); if (modo == "sala") it = SalaCheia(m, k); if (modo == "hud") it = Telas(m, k); if (modo == "pintura") it = Pintura(m, k); if (modo == "galeria") it = Galeria(m, k); if (modo == "salvar") it = Salvar(m, k); if (modo == "fotosraspagem") it = FotosRaspagem(m, k); if (modo == "cg160") it = FuncoesCG160(m, k);
            if (modo == "exportar") rel.AppendLine("exportada " + k);
            if (modo == "importar") { bool tem = importados.TryGetValue(k, out var t); Conferir("importada " + k, tem); rel.AppendLine(t); }
        }
        /// <summary>Geometria montada antes da partição fina, no espaço do LeanPivot, para análise e autoria: Logs/Reforma/geo_N.bin.</summary>
        static readonly bool ligouExportacao = LigarExportacao();
        static readonly Dictionary<int, string> importados = new Dictionary<int, string>();
        static bool LigarExportacao() { string modo = Arg("-kxModo"); if ((modo == "exportar" || modo == "importar") && SessionState.GetBool(Chave, false)) { MotoParticao.Desligada = true; MotoMontagem.AntesDaParticao = (m, k, g) => { if (m.remote) return; if (modo == "exportar") Exportar(m, k, g); else importados[k] = KxReformaImportar.Importar(m, k); }; } return true; }
        static void Exportar(MotoController m, int k, Dictionary<MotoSlot, List<Renderer>> grupos)
        {
            Directory.CreateDirectory(Path.GetFullPath("Logs/Reforma"));
            using (var w = new BinaryWriter(File.Create(Path.GetFullPath("Logs/Reforma/geo_" + k + ".bin"))))
            {
                var rs = Visiveis(m).Where(r => MalhaDe(r).isReadable && MalhaDe(r).vertexCount > 0 && !r.name.StartsWith("LOD1") && !r.name.StartsWith("LOD2")).ToList(); w.Write(rs.Count);
                foreach (var r in rs)
                {
                    string dono = ""; foreach (var g in grupos) if (g.Value.Contains(r)) dono = g.Key.ToString();
                    w.Write(MotoOficinaPerfil.Caminho(r.transform, m.leanPivot)); w.Write(dono); w.Write(m.steerPivot != null && r.transform.IsChildOf(m.steerPivot)); w.Write(r is SkinnedMeshRenderer);
                    var v = VerticesLocais(r, m.leanPivot); w.Write(v.Length); foreach (var p in v) { w.Write(p.x); w.Write(p.y); w.Write(p.z); }
                    var me = MalhaDe(r); var uv = me.uv; w.Write(uv.Length == v.Length); if (uv.Length == v.Length) foreach (var p in uv) { w.Write(p.x); w.Write(p.y); }
                    w.Write(me.subMeshCount); var ms = r.sharedMaterials;
                    for (int s = 0; s < me.subMeshCount; s++) { w.Write(s < ms.Length && ms[s] != null ? ms[s].name : ""); var t = me.GetTopology(s) == MeshTopology.Triangles ? me.GetTriangles(s) : new int[0]; w.Write(t.Length); foreach (int i in t) w.Write(i); }
                }
                var pontos = new (string, Vector3)[] { ("steer", m.steerPivot.localPosition), ("steerAxis", m.steerAxis), ("tail", m.tailPoint), ("peg", m.pegPoint), ("barEnd", m.barEnd), ("hip", m.riderHip), ("garupaHip", m.GarupaHip), ("garupaPeg", m.GarupaPeg), ("contatos", new Vector3(m.frontContactZ, m.rearContactZ, m.wheelRadius)) };
                w.Write(pontos.Length); foreach (var (n, p) in pontos) { w.Write(n); w.Write(p.x); w.Write(p.y); w.Write(p.z); }
            }
        }
    }
}
