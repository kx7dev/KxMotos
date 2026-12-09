using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos.EditorTools
{
    public static class KxAuditarImportacaoPG2
    {
        static readonly string[] pastas =
        {
            "Assets/KxMotos/PG2Veiculos/Catalogo", "Assets/KxMotos/Resources/PG2Veiculos"
        };

        [MenuItem("KxMotos/Projeto Grau 2/Auditar prefabs importados")]
        public static void Auditar()
        {
            var erros = new List<string>();
            int motos = 0, estaticos = 0, personagens = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", pastas))
            {
                string caminho = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
                var bancada = new GameObject("Auditoria PG2");
                bancada.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    var moto = bancada.AddComponent<MotoController>();
                    moto.leanPivot = bancada.transform;
                    var modelo = Object.Instantiate(prefab, bancada.transform, false);
                    modelo.name = prefab.name;
                    var renderers = modelo.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) erros.Add(prefab.name + " sem renderers ativos.");
                    foreach (var r in renderers)
                    {
                        var mesh = r is SkinnedMeshRenderer pele ? pele.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                        if (mesh == null || mesh.vertexCount == 0) erros.Add(prefab.name + "/" + r.name + " sem malha.");
                        foreach (var mat in r.sharedMaterials)
                            if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                                erros.Add(prefab.name + "/" + r.name + " com material inválido.");
                    }

                    if (prefab.name == "MotocaLoko")
                    {
                        personagens++;
                        var pele = modelo.GetComponentInChildren<SkinnedMeshRenderer>();
                        if (pele == null || pele.bones.Length < 70 || Array.Exists(pele.bones, osso => osso == null))
                            erros.Add("MotocaLoko com referência de osso ausente.");
                        else
                        {
                            var bind = pele.sharedMesh != null ? pele.sharedMesh.bindposes : Array.Empty<Matrix4x4>();
                            if (bind.Length != pele.bones.Length) erros.Add("MotocaLoko com contagem de bind poses divergente.");
                            else for (int i = 0; i < bind.Length; i++)
                            {
                                var osso = pele.bones[i];
                                var delta = pele.transform.worldToLocalMatrix * osso.localToWorldMatrix * bind[i];
                                if (delta.MultiplyPoint3x4(Vector3.zero).sqrMagnitude > 1e-6f ||
                                    Quaternion.Angle(delta.rotation, Quaternion.identity) > .2f)
                                    erros.Add("Pose de vínculo divergente no osso " + osso.name);
                            }
                        }
                        continue;
                    }
                    if (prefab.name == "Twiter") { estaticos++; continue; }

                    Vector3 boca = Vector3.zero, rumo = Vector3.back;
                    var eixos = MotoImportadaPG2.Encaixar(modelo, moto, ref boca, ref rumo);
                    if (eixos == null)
                    {
                        erros.Add(prefab.name + " sem encaixe válido.");
                        foreach (var r in renderers)
                            if (r.name.IndexOf("roda", StringComparison.OrdinalIgnoreCase) >= 0)
                                Debug.Log($"PG2 {prefab.name}/{r.name} {MotoMontagem.VolumeLocal(r, bancada.transform)}");
                        continue;
                    }
                    motos++;
                    if (eixos[0].parent != moto.steerPivot || eixos[1].IsChildOf(moto.steerPivot)
                        || moto.frontContactZ <= moto.rearContactZ || moto.riderGripLeft.x >= moto.riderGrip.x)
                        erros.Add(prefab.name + " com direção, eixos ou alvos inconsistentes.");
                    Debug.Log($"PG2 {prefab.name} | {renderers.Length} renderers | entre-eixos {moto.wheelbase:F3} m."
                        + $" Quadril {moto.riderHip:F3} | mão direita {moto.riderGrip:F3} | tornozelo direito {moto.riderPeg:F3}.");
                }
                finally { Object.DestroyImmediate(bancada); }
            }
            Debug.Log($"PG2: {motos} motos articuladas, {estaticos} modelos estáticos, {personagens} personagens, {erros.Count} falhas.");
            if (motos != 12 || estaticos != 1 || personagens != 1 || erros.Count > 0)
                throw new InvalidOperationException("Catálogo PG2 incompleto. " + string.Join(" | ", erros));
        }
    }
}
