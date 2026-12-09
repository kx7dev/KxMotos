using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    internal static class MotoBancoGarupa
    {
        [System.Serializable] sealed class Geometria { public Vector3[] vertices; public int[] triangulos; }
        static readonly Dictionary<TextAsset, Mesh> malhas = new Dictionary<TextAsset, Mesh>();
        static Material revestimento;

        public static void Montar(Transform chassi, TextAsset fonte)
        {
            var existente = chassi.Find("Banco do garupa");
            if (existente != null) return;
            if (!malhas.TryGetValue(fonte, out var mesh))
            {
                var dados = JsonUtility.FromJson<Geometria>(fonte.text);
                if (dados?.vertices == null || dados.triangulos == null) return;
                mesh = new Mesh { name = fonte.name, vertices = dados.vertices, triangles = dados.triangulos };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                malhas[fonte] = mesh;
            }
            if (revestimento == null)
            {
                revestimento = new Material(KxShaders.Lit) { name = "Revestimento do banco traseiro" };
                revestimento.SetColor("_BaseColor", new Color(.085f, .081f, .081f));
                revestimento.SetFloat("_Smoothness", .28f);
            }
            var assento = new GameObject("Banco do garupa");
            assento.layer = chassi.gameObject.layer;
            assento.transform.SetParent(chassi, false);
            assento.AddComponent<MeshFilter>().sharedMesh = mesh;
            assento.AddComponent<MeshRenderer>().sharedMaterial = revestimento;
        }
    }
}
