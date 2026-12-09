#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using KxMotos;
using UnityEditor;
using UnityEngine;
public static class KxReposicionarEscapes
{
    [Serializable]class Dado{public Vector3[] vertices;public int[] indices;public Vector3 entrada,eixo;}
    public static void Batch()
    {
        try{
        const string pasta="Assets/KxMotos/Resources/Pecas/Adaptadores";Directory.CreateDirectory(pasta);AssetDatabase.Refresh();string matPath=pasta+"/inox.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(mat==null){mat=new Material(KxShaders.Lit);AssetDatabase.CreateAsset(mat,matPath);}mat.SetColor("_BaseColor",new Color(.24f,.26f,.28f));mat.SetFloat("_Metallic",.9f);mat.SetFloat("_Smoothness",.65f);EditorUtility.SetDirty(mat);
        for(int tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            var args=Environment.GetCommandLineArgs();int tipos=Array.IndexOf(args,"-tiposAutoria");if(tipos>=0&&tipos+1<args.Length&&!(","+args[tipos+1]+",").Contains(","+tipo+","))continue;
            var d=JsonUtility.FromJson<Dado>(File.ReadAllText("ArtSources/OficinaBR/Adaptadores/coletor_"+tipo+".json"));var p=MotoOficinaPerfil.Para(tipo);var rot=Quaternion.LookRotation(d.eixo,Vector3.up);var inverse=Matrix4x4.TRS(d.entrada,rot,Vector3.one).inverse;var vs=new Vector3[d.vertices.Length];for(int i=0;i<vs.Length;i++)vs[i]=inverse.MultiplyPoint3x4(d.vertices[i]);string path=pasta+"/coletor_"+tipo+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh==null){mesh=new Mesh();AssetDatabase.CreateAsset(mesh,path);}mesh.Clear();mesh.vertices=vs;mesh.triangles=d.indices;mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            foreach(var e in p.encaixes)
            {
                if(e.slot!=MotoSlot.Escape)continue;e.posicao=d.entrada;e.rotacao=rot;e.escala=Vector3.one;string prefab="Assets/KxMotos/Resources/"+e.recurso+".prefab";var root=PrefabUtility.LoadPrefabContents(prefab);
                foreach(var t in root.GetComponentsInChildren<Transform>())if(t.name=="Conexão do coletor")UnityEngine.Object.DestroyImmediate(t.gameObject);
                var go=new GameObject("Conexão do coletor");go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
                var lod=root.GetComponent<LODGroup>();if(lod!=null){var ll=lod.GetLODs();for(int i=0;i<ll.Length;i++){var rs=new List<Renderer>();foreach(var r in ll[i].renderers)if(r!=null)rs.Add(r);rs.Add(renderer);ll[i].renderers=rs.ToArray();}lod.SetLODs(ll);lod.RecalculateBounds();}
                var info=root.GetComponent<MotoPecaModelo>();bool primeiro=true;foreach(var mf in root.GetComponentsInChildren<MeshFilter>()){var b=mf.sharedMesh.bounds;for(int i=0;i<8;i++){var v=root.transform.InverseTransformPoint(mf.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));if(primeiro){info.volume=new Bounds(v,Vector3.zero);primeiro=false;}else info.volume.Encapsulate(v);}}
                PrefabUtility.SaveAsPrefabAsset(root,prefab);PrefabUtility.UnloadPrefabContents(root);
            }
            EditorUtility.SetDirty(p);
        }
        AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
#endif
