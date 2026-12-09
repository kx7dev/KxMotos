#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using KxMotos;
using UnityEditor;
using UnityEngine;
public static class KxFrentesBlender
{
    [Serializable]public class Sub{public int[] indices;}
    [Serializable]public class Item{public string asset,nome;public Vector3[] vertices,normais;public Vector2[] uv;public Sub[] submalhas;public float ancora,minY,maxY;public bool comEspessura;}
    [Serializable]public class Arquivo{public int versao=2;public List<Item> malhas=new List<Item>();}
    [Serializable]class Registro{public string asset;public int vertices;public long indices;}
    [Serializable]class Tratadas{public Registro[] malhas;}
    static Tratadas tratadas;
    static bool ComEspessura(Mesh mesh)
    {
        if(mesh.name.EndsWith("_parede2mm",StringComparison.Ordinal))return true;
        if(tratadas==null){const string caminho="ArtSources/OficinaBR/Frentes/tratadas.json";tratadas=File.Exists(caminho)?JsonUtility.FromJson<Tratadas>(File.ReadAllText(caminho)):new Tratadas();}
        long indices=0;for(int i=0;i<mesh.subMeshCount;i++)indices+=(long)mesh.GetIndexCount(i);string asset=AssetDatabase.GetAssetPath(mesh);if(tratadas?.malhas!=null)foreach(var r in tratadas.malhas)if(r.asset==asset&&r.vertices==mesh.vertexCount&&r.indices==indices)return true;return false;
    }
    public static void Exportar()
    {
        var a=new Arquivo();for(int t=0;t<6;t++){var p=MotoOficinaPerfil.Para(t);var e=p.EncaixePara(MotoSlot.Frente,"compacta");if(e==null)continue;var g=Resources.Load<GameObject>(e.recurso);var filtros=g.GetComponentsInChildren<MeshFilter>();float minZ=float.MaxValue,minY=float.MaxValue,maxY=float.MinValue;foreach(var f in filtros){minZ=Mathf.Min(minZ,f.sharedMesh.bounds.min.z);minY=Mathf.Min(minY,f.sharedMesh.bounds.min.y);maxY=Mathf.Max(maxY,f.sharedMesh.bounds.max.y);}foreach(var f in filtros){var m=f.sharedMesh;var subs=new Sub[m.subMeshCount];for(int s=0;s<subs.Length;s++)subs[s]=new Sub{indices=m.GetTriangles(s)};a.malhas.Add(new Item{asset=AssetDatabase.GetAssetPath(m),nome="moto_"+t+"_"+f.name,comEspessura=ComEspessura(m),vertices=m.vertices,normais=m.normals,uv=m.uv,submalhas=subs,ancora=minZ,minY=minY,maxY=maxY});}}Directory.CreateDirectory("ArtSources/OficinaBR/Frentes");File.WriteAllText("ArtSources/OficinaBR/Frentes/entrada.json",JsonUtility.ToJson(a));EditorApplication.Exit(0);
    }
    public static void Importar()
    {
        var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText("Builds/OficinaAutorias/Frentes/saida.json"));foreach(var item in a.malhas){var m=AssetDatabase.LoadAssetAtPath<Mesh>(item.asset);m.Clear();m.indexFormat=item.vertices.Length>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;m.vertices=item.vertices;if(item.uv!=null&&item.uv.Length==item.vertices.Length)m.uv=item.uv;m.subMeshCount=item.submalhas.Length;for(int i=0;i<m.subMeshCount;i++)m.SetTriangles(item.submalhas[i].indices,i);if(item.normais!=null&&item.normais.Length==item.vertices.Length)m.normals=item.normais;else m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();m.name=item.nome+"_parede2mm";EditorUtility.SetDirty(m);}AssetDatabase.SaveAssets();EditorApplication.Exit(0);
    }
}
#endif
