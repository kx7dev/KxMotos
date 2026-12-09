using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>Separa ilhas de geometria do escape da CG que vieram agrupadas com peças fixas.</summary>
    public sealed class MotoPecasSeparadas : MonoBehaviour
    {
        readonly List<Mesh> geradas = new List<Mesh>();
        public static void Preparar(MotoController moto, int tipo)
        {
            if(!MotoOficinaPerfil.Preparando&&MotoOficinaPerfil.Para(tipo)!=null)return;
            if (tipo != 1 || moto.leanPivot == null || moto.exhaust == null) return;
            foreach (var f in moto.leanPivot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!f.gameObject.activeInHierarchy || !(f.name == "Rest_MetalBase_0" || f.name == "Rest_DarkerEngineMetal_0" || f.name == "Rest_Plastic_0")) continue;
                var r = f.GetComponent<MeshRenderer>(); var mesh = f.sharedMesh;
                if (r == null || !r.enabled || mesh == null || !mesh.isReadable || mesh.subMeshCount != 1) continue;
                Separar(moto, f, r);
            }
        }
        static void Separar(MotoController moto, MeshFilter filtro, MeshRenderer renderer)
        {
            Mesh src = filtro.sharedMesh; var v = src.vertices; var tri = src.GetTriangles(0);
            var pai = new int[v.Length]; var pos = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                pai[i] = i;
                var key = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
                if (pos.TryGetValue(key, out int outro)) Unir(pai, i, outro); else pos.Add(key, i);
            }
            for (int i = 0; i < tri.Length; i += 3) { Unir(pai, tri[i], tri[i + 1]); Unir(pai, tri[i], tri[i + 2]); }
            var ilhas = new Dictionary<int, List<int>>();
            for (int i = 0; i < tri.Length; i += 3)
            {
                int raiz = Raiz(pai, tri[i]); if (!ilhas.TryGetValue(raiz, out var lista)) { lista = new List<int>(); ilhas.Add(raiz, lista); }
                lista.Add(tri[i]); lista.Add(tri[i + 1]); lista.Add(tri[i + 2]);
            }
            var escape = new List<int>(); var fixo = new List<int>();
            foreach (var lista in ilhas.Values)
            {
                bool perto = false; Bounds b = new Bounds(); bool primeiro = true;
                foreach (int i in lista)
                {
                    Vector3 mundo = filtro.transform.TransformPoint(v[i]); Vector3 p = moto.leanPivot.InverseTransformPoint(mundo);
                    if (primeiro) { b = new Bounds(p, Vector3.zero); primeiro = false; } else b.Encapsulate(p);
                    if ((mundo - moto.exhaust.transform.position).sqrMagnitude < 0.18f * 0.18f) perto = true;
                }
                bool lateral = b.min.x > 0.065f && b.max.x < 0.38f && b.max.y < 0.68f && b.center.z < -0.22f;
                bool cano = lateral && b.size.z > 0.35f && b.size.x < 0.25f;
                if ((perto && lateral) || cano) escape.AddRange(lista); else fixo.AddRange(lista);
            }
            if (escape.Count == 0 || fixo.Count == 0) return;
            var dono = filtro.GetComponent<MotoPecasSeparadas>() ?? filtro.gameObject.AddComponent<MotoPecasSeparadas>();
            Mesh restante = Compactar(src, fixo, "Geometria fixa"); Mesh solto = Compactar(src, escape, "Escapamento separado");
            dono.geradas.Add(restante); dono.geradas.Add(solto); filtro.sharedMesh = restante;
            var g = new GameObject("Escape removível"); g.layer = filtro.gameObject.layer; g.transform.SetParent(filtro.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = solto; var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterials = renderer.sharedMaterials; r.shadowCastingMode = renderer.shadowCastingMode; r.receiveShadows = renderer.receiveShadows;
        }
        static int Raiz(int[] pai, int i) { while (pai[i] != i) { pai[i] = pai[pai[i]]; i = pai[i]; } return i; }
        static void Unir(int[] pai, int a, int b) { a = Raiz(pai, a); b = Raiz(pai, b); if (a != b) pai[a] = b; }
        static Mesh Compactar(Mesh src, List<int> indices, string nome)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var tg = src.tangents; var cr = src.colors;
            var mapa = new Dictionary<int, int>(); var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uvs = new List<Vector2>(); var tgs = new List<Vector4>(); var cs = new List<Color>();
            var tris = new int[indices.Count];
            for (int j = 0; j < indices.Count; j++)
            {
                int i = indices[j];
                if (!mapa.TryGetValue(i, out int id))
                {
                    id = vs.Count; mapa.Add(i, id); vs.Add(v[i]); if (n.Length == v.Length) ns.Add(n[i]);
                    if (uv.Length == v.Length) uvs.Add(uv[i]); if (tg.Length == v.Length) tgs.Add(tg[i]); if (cr.Length == v.Length) cs.Add(cr[i]);
                }
                tris[j] = id;
            }
            var m = new Mesh { name = nome, indexFormat = vs.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(vs); m.SetTriangles(tris, 0); if (ns.Count > 0) m.SetNormals(ns); else m.RecalculateNormals();
            if (uvs.Count > 0) m.SetUVs(0, uvs); if (tgs.Count > 0) m.SetTangents(tgs); if (cs.Count > 0) m.SetColors(cs); m.RecalculateBounds(); return m;
        }
        void OnDestroy() { foreach (var m in geradas) if (m != null) Destroy(m); }
    }
}
