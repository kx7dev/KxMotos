#if UNITY_EDITOR
using System;
using System.IO;
using KxMotos;
using UnityEditor;
using UnityEngine;
public static class KxInstalarApoios
{
    [Serializable]class Nivel{public Vector3[] vertices;public int[] metal,borracha;}
    [Serializable]class Dados{public Nivel[] niveis;public Vector3[] contatos;}
    public static void Batch()
    {
        try{
        const string pasta="Assets/KxMotos/Resources/Pecas/Apoios";Directory.CreateDirectory(pasta);AssetDatabase.Refresh();var mats=new Material[2];for(int i=0;i<2;i++){string path=pasta+"/"+i+".mat";mats[i]=AssetDatabase.LoadAssetAtPath<Material>(path);if(mats[i]==null){mats[i]=new Material(KxShaders.Lit);AssetDatabase.CreateAsset(mats[i],path);}mats[i].SetColor("_BaseColor",i==0?new Color(.09f,.10f,.11f):new Color(.025f,.026f,.028f));mats[i].SetFloat("_Metallic",i==0?.8f:.05f);mats[i].SetFloat("_Smoothness",.3f);EditorUtility.SetDirty(mats[i]);}
        Vector3[] piloto={new Vector3(.31f,.347f,-.30f),new Vector3(.20f,.237f,-.21f),new Vector3(.15f,.167f,.20f),new Vector3(.264f,.355f,-.283f),new Vector3(.237f,.288f,-.179f),new Vector3(.264f,.379f,-.305f)};float[] esquerda={.347f,.237f,.167f,.355f,.317f,.381f};Vector3[] garupa={new Vector3(.21f,.453f,-.645f),new Vector3(.255f,.40f,-.52f),new Vector3(.25f,.345f,-.29f),new Vector3(.275f,.54f,-.50f),new Vector3(.27f,.55f,-.40f),new Vector3(.27f,.56f,-.40f)};
        for(int tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            var args=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(args,"-tiposAutoria");if(tipos>=0&&tipos+1<args.Length&&!(","+args[tipos+1]+",").Contains(","+tipo+","))continue;
            var p=MotoOficinaPerfil.Para(tipo);
            if(tipo>=6){var novo=JsonUtility.FromJson<Dados>(File.ReadAllText("ArtSources/OficinaBR/Apoios/apoios_"+tipo+".json"));if(novo.contatos?.Length!=4)throw new InvalidDataException("Contatos de apoio ausentes: "+tipo);p.contatosIndividuais=novo.contatos;p.contatoPiloto=novo.contatos[1];p.contatoGarupa=novo.contatos[3];}
            else {p.contatoPiloto=piloto[tipo];p.contatoGarupa=garupa[tipo];var pl=piloto[tipo];pl.x=-pl.x;pl.y=esquerda[tipo];var gl=garupa[tipo];gl.x=-gl.x;p.contatosIndividuais=new[]{pl,piloto[tipo],gl,garupa[tipo]};}
            if(tipo!=0){var d=JsonUtility.FromJson<Dados>(File.ReadAllText("ArtSources/OficinaBR/Apoios/apoios_"+tipo+".json"));var root=new GameObject("Apoios "+tipo);var ll=new LOD[3];for(int i=0;i<3;i++){string path=pasta+"/"+tipo+"_"+i+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}mesh.Clear();mesh.vertices=d.niveis[i].vertices;mesh.subMeshCount=2;mesh.SetTriangles(d.niveis[i].metal,0);mesh.SetTriangles(d.niveis[i].borracha,1);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);var go=new GameObject("LOD"+i);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=mats;ll[i]=new LOD(i==0?.22f:i==1?.08f:.015f,new Renderer[]{r});}var lod=root.AddComponent<LODGroup>();lod.SetLODs(ll);lod.RecalculateBounds();string prefab=pasta+"/apoios_"+tipo+".prefab";p.suportesPes=PrefabUtility.SaveAsPrefabAsset(root,prefab);UnityEngine.Object.DestroyImmediate(root);}EditorUtility.SetDirty(p);
        }
        AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
