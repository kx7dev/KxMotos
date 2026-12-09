#if UNITY_EDITOR
using System;
using System.IO;
using KxMotos;
using UnityEditor;
using UnityEngine;
public static class KxInstalarRealismo
{
    [Serializable]class Geometria{public Vector3[] vertices;public int[] indices;}
    public static void Batch()
    {
        try
        {
            const string pasta="Assets/KxMotos/Resources/Pecas/Interiores";Directory.CreateDirectory(pasta);AssetDatabase.Refresh();string matPath=pasta+"/aco_interno.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(mat==null){mat=new Material(KxShaders.Lit);AssetDatabase.CreateAsset(mat,matPath);}mat.SetColor("_BaseColor",new Color(.018f,.02f,.024f,1));mat.SetFloat("_Metallic",.25f);mat.SetFloat("_Smoothness",.18f);mat.SetFloat("_Cull",2);EditorUtility.SetDirty(mat);
            Vector3[] piloto={new Vector3(.31f,.338f,-.30f),new Vector3(.20f,.218f,-.21f),new Vector3(.185f,.158f,.20f),new Vector3(.264f,.318f,-.283f),new Vector3(.237f,.284f,-.179f),new Vector3(.264f,.36f,-.305f)};
            Vector3[] garupa={new Vector3(.29f,.55f,-.43f),new Vector3(.245f,.49f,-.26f),new Vector3(.25f,.345f,-.29f),new Vector3(.275f,.54f,-.50f),new Vector3(.27f,.55f,-.40f),new Vector3(.27f,.56f,-.40f)};
            for(int tipo=0;tipo<6;tipo++)
            {
                var d=JsonUtility.FromJson<Geometria>(File.ReadAllText("ArtSources/OficinaBR/Interiores/original_"+tipo+".json"));string path=pasta+"/original_"+tipo+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh==null){mesh=new Mesh{name="Duto interno original "+tipo};AssetDatabase.CreateAsset(mesh,path);}mesh.Clear();mesh.vertices=d.vertices;mesh.triangles=d.indices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);var p=MotoOficinaPerfil.Para(tipo);p.interiorEscape=mesh;p.materialInteriorEscape=mat;p.contatoPiloto=piloto[tipo];p.contatoGarupa=garupa[tipo];EditorUtility.SetDirty(p);
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
