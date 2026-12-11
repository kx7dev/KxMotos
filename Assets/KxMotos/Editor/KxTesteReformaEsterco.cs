using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Folga real no esterço: o que vira com o guidão contra o que não vira, com a pose do jogo. -kxModo esterco</summary>
    public static partial class KxTesteReforma
    {
        static List<(Vector3 p, string n)> Nuvem(MotoController m, System.Func<Renderer, bool> f, float passo)
        {
            var l = new List<(Vector3, string)>(); foreach (var r in Visiveis(m).Where(f)) { var v = VerticesLocais(r, m.leanPivot); var me = MalhaDe(r); if (v.Length == 0) continue; string n = r.transform.parent.name + "/" + r.name; for (int s = 0; s < me.subMeshCount; s++) { if (me.GetTopology(s) != MeshTopology.Triangles) continue; var t = me.GetTriangles(s); for (int i = 0; i < t.Length; i += 3) { Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; int q = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / passo), 1, 80); for (int x = 0; x <= q; x++) for (int y = 0; y <= q - x; y++) l.Add((a + (b - a) * x / q + (c - a) * y / q, n)); } } } return l;
        }
        static IEnumerator Esterco(MotoController m, int k)
        {
            var pioresEst = new Dictionary<(string, string), float>(); var mo = m.GetComponent<MotoMontagem>(); m.enabled = false; float bat = m.batenteDirecao; var eixo = m.steerAxis.normalized; void Girar(float g) => m.steerPivot.localRotation = Quaternion.AngleAxis(g, eixo);
            foreach (var conf in new[] { "farol_redondo", "nenhuma", "original" })
            {
                mo.Instalar(mo.Encontrar(MotoSlot.Frente), conf); yield return Espera(4); Girar(0f); yield return Espera(2);
                // quem não sai do lugar quando o guidão vira é do quadro
                var antes = Visiveis(m).ToDictionary(r => r, r => VerticesLocais(r, m.leanPivot)); Girar(bat); yield return null; yield return null; var fixos = new HashSet<Renderer>(); var mistos = new List<Renderer>(); foreach (var kv in antes) { if (kv.Key == null || !kv.Key.enabled) continue; var d = VerticesLocais(kv.Key, m.leanPivot); int mov = 0; for (int i = 0; i < d.Length; i++) if ((d[i] - kv.Value[i]).sqrMagnitude > 1e-6f) mov++; if (mov == 0) fixos.Add(kv.Key); else if (mov < d.Length) mistos.Add(kv.Key); }
                var novo = new List<Renderer>(); foreach (var s in mo.Slots) if (s.tipo == MotoSlot.Frente && s.objeto != null) novo.AddRange(s.objeto.GetComponentsInChildren<Renderer>()); foreach (var t in m.steerPivot.GetComponentsInChildren<PecaInstalada>()) if (t.variante == "suporte_painel") novo.AddRange(t.GetComponentsInChildren<Renderer>()); var painel = mo.Encontrar(MotoSlot.Painel).originais.Where(r => r.enabled).ToList();
                fixos.RemoveWhere(x => painel.Contains(x) || novo.Contains(x) || x.name.StartsWith("KxO"));
                Girar(0f); yield return null; if (conf == "farol_redondo") using (var w = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(saida, "fixos_" + k + ".bin")))) { var nv = Nuvem(m, r => fixos.Contains(r) && !mo.Pertence(r, MotoSlot.Carenagem), .005f).Where(x => x.p.z > .05f && x.p.y > .5f).ToList(); w.Write(nv.Count); foreach (var x in nv) { w.Write(x.p.x); w.Write(x.p.y); w.Write(x.p.z); } }
                var grade = new Dictionary<Vector3Int, List<(Vector3 p, string n)>>(); const float C = .02f; Vector3Int Cel(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / C), Mathf.FloorToInt(p.y / C), Mathf.FloorToInt(p.z / C)); foreach (var x in Nuvem(m, r => fixos.Contains(r), .006f)) if (x.p.z > 0f && x.p.y > .5f) { var c = Cel(x.p); if (!grade.TryGetValue(c, out var l)) grade[c] = l = new List<(Vector3, string)>(); l.Add(x); }
                foreach (var (nome, rs) in new[] { ("peças novas", novo), ("painel", painel) })
                {
                    if (rs.Count == 0) continue; float pior = 99f, pg = 0f; string com = ""; Vector3 onde = default; float reto = 99f;
                    for (int i = -4; i <= 4; i++)
                    {
                        Girar(bat * i / 4f); yield return null; yield return null; float menor = 99f; string cn = ""; Vector3 pp = default; foreach (var (p, _) in Nuvem(m, r => rs.Contains(r), .006f)) { var c = Cel(p); for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++) if (grade.TryGetValue(c + new Vector3Int(x, y, z), out var l)) foreach (var q in l) { float d = (q.p - p).sqrMagnitude; if (d < menor) { menor = d; cn = q.n; pp = p; } } } menor = menor > 98f ? .02f : Mathf.Sqrt(menor); if (i == 0) reto = menor; if (menor < pior) { pior = menor; pg = bat * i / 4f; com = cn; onde = pp; }
                    }
                    rel.AppendLine($"  {conf} {nome}: reto {reto * 1000:F0} mm, pior {pior * 1000:F0} mm a {pg:F0} graus com {com} em {onde:F3}"); pioresEst[(conf, nome)] = pior;
                }
                Girar(0f);
            }
            // o painel de fábrica de algumas motos já nasce encostado no suporte: só vale piorar
            foreach (var c in new[] { "farol_redondo", "nenhuma" }) { if (pioresEst.TryGetValue((c, "peças novas"), out var a)) Conferir($"{k} {c}: peças novas com folga no esterço ({a * 1000:F0} mm)", a > .0025f); if (pioresEst.TryGetValue((c, "painel"), out var b) && pioresEst.TryGetValue(("original", "painel"), out var o)) Conferir($"{k} {c}: painel não piora ({b * 1000:F0} x {o * 1000:F0} mm)", b >= Mathf.Min(o, .003f) - .0005f); }
            mo.RestaurarTudo(); m.enabled = true;
        }
    }
}
