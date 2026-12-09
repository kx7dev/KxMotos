using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KxMotos
{
    public static class KxImportarRua
    {
        const string Base="Assets/KxMotos/Resources/Pecas/";
        [MenuItem("KxMotos/Oficina/Importar escapes brasileiros autorais")]
        public static void Batch()
        {
            try{Importar();if(Application.isBatchMode)EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        static Transform Nome(Transform raiz,string nome){foreach(var t in raiz.GetComponentsInChildren<Transform>())if(t.name==nome)return t;return null;}
        static void Importar()
        {
            Directory.CreateDirectory(Base+"Modelos");Directory.CreateDirectory(Base+"MalhasRua");Directory.CreateDirectory(Base+"MateriaisRua");AssetDatabase.Refresh();
            foreach(var p in OficinaCatalogo.Escapes)
            {
                var src=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/KxMotos/Art/OficinaRua/"+p.id+".glb");if(src==null)throw new InvalidDataException(p.id);
                var obj=UnityEngine.Object.Instantiate(src);var entrada=Nome(obj.transform,"Entrada");var saida=Nome(obj.transform,"Saida");var cima=Nome(obj.transform,"Cima");
                if(entrada==null||saida==null||cima==null)throw new InvalidDataException("Pontos do modelo "+p.id);
                Vector3 origem=entrada.position;var rot=Quaternion.Inverse(Quaternion.LookRotation(saida.position-origem,cima.position-origem));
                var g=new GameObject(p.id);var info=g.AddComponent<MotoPecaModelo>();info.id=p.id;info.categoria="escape";info.origem="Autoral · Tools/Oficina/gerar_escapes_rua.py";info.entrada=Vector3.zero;info.saida=rot*(saida.position-origem);info.raioSaida=p.tip;
                var lods=new List<LOD>();var niveis=new[]{new List<Renderer>(),new List<Renderer>(),new List<Renderer>()};bool first=true;var materiais=new Dictionary<Material,Material>();int numero=0;
                foreach(var r in obj.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf=r.GetComponent<MeshFilter>();if(mf==null)continue;var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var v=mesh.vertices;var n=mesh.normals;
                    for(int i=0;i<v.Length;i++)v[i]=rot*(r.transform.TransformPoint(v[i])-origem);
                    var normalMat=r.transform.localToWorldMatrix.inverse.transpose;for(int i=0;i<n.Length;i++)n[i]=(rot*normalMat.MultiplyVector(n[i])).normalized;
                    mesh.vertices=v;mesh.normals=n;
                    // glTF pode converter a orientação com escala negativa. A malha gravada não herda essa escala.
                    if(r.transform.localToWorldMatrix.determinant<0)for(int s=0;s<mesh.subMeshCount;s++){var ii=mesh.GetIndices(s);for(int j=0;j+2<ii.Length;j+=3)(ii[j+1],ii[j+2])=(ii[j+2],ii[j+1]);mesh.SetIndices(ii,MeshTopology.Triangles,s);}
                    mesh.RecalculateBounds();mesh.RecalculateTangents();string mp=Base+"MalhasRua/"+p.id+"_"+(numero++)+".asset";Salvar(mesh,mp);mesh=AssetDatabase.LoadAssetAtPath<Mesh>(mp);
                    var filho=new GameObject(r.name);filho.transform.SetParent(g.transform,false);filho.AddComponent<MeshFilter>().sharedMesh=mesh;var nr=filho.AddComponent<MeshRenderer>();
                    var mats=r.sharedMaterials;for(int i=0;i<mats.Length;i++)
                    {
                        var source=mats[i];if(source==null)throw new InvalidDataException("Material da peça "+p.id);
                        if(!materiais.TryGetValue(source,out var mat))
                        {
                            mat=new Material(KxShaders.Lit){name=source.name};Color cor=source.HasProperty("_BaseColor")?source.GetColor("_BaseColor"):source.HasProperty("_BaseColorFactor")?source.GetColor("_BaseColorFactor"):source.color;
                            mat.SetColor("_BaseColor",cor);mat.SetFloat("_Metallic",source.HasProperty("_Metallic")?source.GetFloat("_Metallic"):.5f);mat.SetFloat("_Smoothness",source.HasProperty("_Smoothness")?source.GetFloat("_Smoothness"):.55f);mat.enableInstancing=true;
                            string path=Base+"MateriaisRua/"+p.id+"_"+materiais.Count+".mat";Salvar(mat,path);mat=AssetDatabase.LoadAssetAtPath<Material>(path);materiais.Add(source,mat);
                        }
                        mats[i]=mat;
                    }
                    nr.sharedMaterials=mats;int nivel=0;
                    for(var t=r.transform;t!=null&&t!=obj.transform;t=t.parent)if(t.name.StartsWith("LOD",StringComparison.Ordinal)&&int.TryParse(t.name.Substring(3),out int num)){nivel=Mathf.Clamp(num,0,2);break;}
                    niveis[nivel].Add(nr);
                    if(nivel==0){if(first){info.volume=mesh.bounds;first=false;}else info.volume.Encapsulate(mesh.bounds);}
                }
                for(int i=0;i<3;i++){if(niveis[i].Count==0)throw new InvalidDataException("LOD ausente em "+p.id+" nível "+i);lods.Add(new LOD(i==0?.18f:i==1?.065f:.008f,niveis[i].ToArray()));}
                var grupo=g.AddComponent<LODGroup>();grupo.SetLODs(lods.ToArray());grupo.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(g,Base+"Modelos/"+p.id+".prefab");UnityEngine.Object.DestroyImmediate(g);UnityEngine.Object.DestroyImmediate(obj);
            }
            AssetDatabase.SaveAssets();Debug.Log("[Oficina] 11 escapes autorais brasileiros preparados com LODs.");
        }
        public static void Salvar(UnityEngine.Object objeto,string path)
        {
            var anterior=AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
            if(anterior!=null)
            {
                if(objeto is Mesh src&&anterior is Mesh dest)
                {
                    dest.Clear();dest.indexFormat=src.indexFormat;dest.vertices=src.vertices;dest.normals=src.normals;dest.tangents=src.tangents;dest.colors=src.colors;
                    for(int canal=0;canal<8;canal++){var uv=new List<Vector4>();src.GetUVs(canal,uv);if(uv.Count>0)dest.SetUVs(canal,uv);}
                    dest.boneWeights=src.boneWeights;dest.bindposes=src.bindposes;dest.subMeshCount=src.subMeshCount;for(int i=0;i<src.subMeshCount;i++)dest.SetIndices(src.GetIndices(i),src.GetTopology(i),i,false);dest.bounds=src.bounds;dest.name=src.name;EditorUtility.SetDirty(dest);
                }
                else EditorUtility.CopySerialized(objeto,anterior);
                UnityEngine.Object.DestroyImmediate(objeto);
            }
            else AssetDatabase.CreateAsset(objeto,path);
        }
    }
}
