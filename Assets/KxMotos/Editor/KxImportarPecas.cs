using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    /// <summary>Converte apenas os recursos selecionados. Não instancia scripts do projeto de origem.</summary>
    public static class KxImportarPecas
    {
        [Serializable] class Manifesto { public Variante[] variants; }
        [Serializable] class Variante { public string id, category, source; public No[] nodes; }
        [Serializable] class No { public string mesh; public string[] materials; public Pose[] transforms; }
        [Serializable] class Pose { public float[] pos,rot,scale; }
        const string Base = "Assets/KxMotos/Resources/Pecas/";
        const string Origem = "Assets/KxMotos/Art/OficinaReferencias/Origem/";
        static readonly Dictionary<string,Material> materiais = new Dictionary<string,Material>();
        [MenuItem("KxMotos/Oficina/Preparar peças importadas")]
        public static void Batch()
        {
            try { Importar(); if(Application.isBatchMode) EditorApplication.Exit(0); }
            catch(Exception e) { Debug.LogException(e); if(Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }
        static void Importar()
        {
            Directory.CreateDirectory(Base+"Modelos"); Directory.CreateDirectory(Base+"Malhas"); Directory.CreateDirectory(Base+"Materiais");
            AssetDatabase.Refresh(); materiais.Clear();
            var dados=JsonUtility.FromJson<Manifesto>(File.ReadAllText("Assets/KxMotos/Art/OficinaReferencias/origem.json"));
            var relatorio=new System.Text.StringBuilder();
            foreach(var v in dados.variants)
            {
                if(v.category=="escape"||v.id=="rabeta_sa300"||v.id=="bolha_spedy")continue;
                var g=new GameObject(v.id); var info=g.AddComponent<MotoPecaModelo>();info.id=v.id;info.categoria=v.category;info.origem=v.source;
                foreach(var no in v.nodes)
                {
                    var src=AssetDatabase.LoadAssetAtPath<Mesh>(Origem+no.mesh+".asset");
                    if(src==null)throw new InvalidDataException(no.mesh);
                    var mesh=UnityEngine.Object.Instantiate(src);mesh.name=v.id;
                    var mat=Matrix4x4.identity;
                    foreach(var t in no.transforms) mat*=Matrix4x4.TRS(new Vector3(t.pos[0],t.pos[1],t.pos[2]),new Quaternion(t.rot[0],t.rot[1],t.rot[2],t.rot[3]),new Vector3(t.scale[0],t.scale[1],t.scale[2]));
                    var vertices=mesh.vertices;
                    for(int i=0;i<vertices.Length;i++)vertices[i]=mat.MultiplyPoint3x4(vertices[i]);
                    // A ponteira tem o eixo longitudinal próprio; extremidades são calculadas na geometria.
                    Vector3 eixo=Vector3.back,centro=Vector3.zero;
                    foreach(var p in vertices)centro+=p;centro/=vertices.Length;
                    if(v.category=="escape")
                    {
                        eixo=new Vector3(.1f,.5f,-.8f).normalized;
                        for(int it=0;it<32;it++){Vector3 q=Vector3.zero;foreach(var p in vertices){var d=p-centro;q+=d*Vector3.Dot(d,eixo);}if(q.sqrMagnitude>1e-15f)eixo=q.normalized;}
                        // Todos os doadores são motos orientadas para +Z no prefab, conferido no inventário.
                        if(eixo.z>0f)eixo=-eixo;
                    }
                    var rot=v.category=="escape"?Quaternion.Inverse(Quaternion.LookRotation(eixo,Vector3.up)):Quaternion.identity;
                    var b=new Bounds(rot*(vertices[0]-centro),Vector3.zero);
                    for(int i=0;i<vertices.Length;i++){vertices[i]=rot*(vertices[i]-centro);b.Encapsulate(vertices[i]);}
                    Vector3 entrada=Vector3.zero,saida=Vector3.zero;int ni=0,ns=0;
                    if(v.category=="escape")
                    {
                        float curso=b.size.z;
                        foreach(var p in vertices){if(p.z<b.min.z+curso*.035f){entrada+=p;ni++;}if(p.z>b.max.z-curso*.025f){saida+=p;ns++;}}
                        entrada/=Mathf.Max(1,ni);saida/=Mathf.Max(1,ns);
                    }
                    else {entrada=new Vector3(0,b.min.y,0);saida=b.center;}
                    for(int i=0;i<vertices.Length;i++)vertices[i]-=entrada;
                    mesh.vertices=vertices;
                    var normals=mesh.normals;var normalMat=mat.inverse.transpose;
                    for(int i=0;i<normals.Length;i++)normals[i]=(rot*normalMat.MultiplyVector(normals[i])).normalized;
                    mesh.normals=normals;
                    if(mat.determinant<0)for(int s=0;s<mesh.subMeshCount;s++){var ii=mesh.GetIndices(s);for(int j=0;j+2<ii.Length;j+=3)(ii[j+1],ii[j+2])=(ii[j+2],ii[j+1]);mesh.SetIndices(ii,MeshTopology.Triangles,s);}
                    mesh.RecalculateBounds();mesh.RecalculateTangents();
                    string mp=Base+"Malhas/"+v.id+".asset";var antigo=AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                    KxImportarRua.Salvar(mesh,mp);mesh=AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                    var filho=new GameObject("Geometria");filho.transform.SetParent(g.transform,false);filho.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=filho.AddComponent<MeshRenderer>();var mats=new Material[no.materials.Length];
                    for(int i=0;i<mats.Length;i++)mats[i]=MaterialPara(no.materials[i]);r.sharedMaterials=mats;
                    info.volume=mesh.bounds;info.entrada=Vector3.zero;info.saida=saida-entrada;
                    info.raioSaida=Mathf.Clamp(Mathf.Min(b.size.x,b.size.y)*.16f,.008f,.028f);
                }
                PrefabUtility.SaveAsPrefabAsset(g,Base+"Modelos/"+v.id+".prefab");
                relatorio.AppendLine(v.id+" | "+info.volume+" entrada="+info.entrada+" saída="+info.saida+" | "+v.source);
                UnityEngine.Object.DestroyImmediate(g);
            }
            AssetDatabase.SaveAssets();Directory.CreateDirectory("Logs/oficina_modular");File.WriteAllText("Logs/oficina_modular/importacao.txt",relatorio.ToString());
            Debug.Log("[Oficina] "+dados.variants.Length+" modelos importados.");
        }
        static Material MaterialPara(string guid)
        {
            if(materiais.TryGetValue(guid,out var existente))return existente;
            var src=AssetDatabase.LoadAssetAtPath<Material>(Origem+guid+".mat");if(src==null)throw new InvalidDataException(guid);
            var so=new SerializedObject(src);var novo=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=src.name};
            var colors=so.FindProperty("m_SavedProperties.m_Colors");Color cor=Color.white;
            for(int i=0;i<colors.arraySize;i++){var e=colors.GetArrayElementAtIndex(i);if(e.FindPropertyRelative("first").stringValue=="_Color"||e.FindPropertyRelative("first").stringValue=="_BaseColor")cor=e.FindPropertyRelative("second").colorValue;}
            novo.SetColor("_BaseColor",cor);var tex=so.FindProperty("m_SavedProperties.m_TexEnvs");
            for(int i=0;i<tex.arraySize;i++){var e=tex.GetArrayElementAtIndex(i);string n=e.FindPropertyRelative("first").stringValue;if(n!="_BaseMap"&&n!="_MainTex")continue;var t=e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;if(t!=null)novo.SetTexture("_BaseMap",t);}
            var floats=so.FindProperty("m_SavedProperties.m_Floats");
            for(int i=0;i<floats.arraySize;i++){var e=floats.GetArrayElementAtIndex(i);string n=e.FindPropertyRelative("first").stringValue;if(n=="_Metallic"||n=="_Smoothness")novo.SetFloat(n,e.FindPropertyRelative("second").floatValue);}
            if(src.name.Contains("Vidro")){novo.SetFloat("_Surface",1);novo.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);novo.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);novo.SetFloat("_ZWrite",0);novo.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");novo.renderQueue=3000;}
            novo.SetFloat("_Cull",0);
            string p=Base+"Materiais/"+guid+".mat";var antiga=AssetDatabase.LoadAssetAtPath<Material>(p);
            if(antiga!=null){EditorUtility.CopySerialized(novo,antiga);UnityEngine.Object.DestroyImmediate(novo);novo=antiga;}else AssetDatabase.CreateAsset(novo,p);
            materiais[guid]=novo;return novo;
        }
    }
}
