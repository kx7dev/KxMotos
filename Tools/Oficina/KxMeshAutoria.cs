#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Atualiza os buffers nativos e o asset mantendo seu GUID. CopySerialized
/// sozinho deixava os índices antigos após mudar a quantidade de vértices.</summary>
public static class KxMeshAutoria
{
    public static Mesh Guardar(Mesh fonte,string path)
    {
        Validar(fonte);var alvo=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(alvo==null){AssetDatabase.CreateAsset(fonte,path);return fonte;}
        if(alvo==fonte)return alvo;
        alvo.Clear(false);alvo.indexFormat=fonte.indexFormat;alvo.vertices=fonte.vertices;
        if(fonte.normals.Length>0)alvo.normals=fonte.normals;if(fonte.tangents.Length>0)alvo.tangents=fonte.tangents;if(fonte.colors.Length>0)alvo.colors=fonte.colors;
        var uv=new List<Vector4>();for(int canal=0;canal<8;canal++){fonte.GetUVs(canal,uv);if(uv.Count>0)alvo.SetUVs(canal,uv);uv.Clear();}
        alvo.bindposes=fonte.bindposes;alvo.boneWeights=fonte.boneWeights;alvo.subMeshCount=fonte.subMeshCount;
        for(int i=0;i<fonte.subMeshCount;i++)alvo.SetIndices(fonte.GetIndices(i),fonte.GetTopology(i),i,false);
        if(fonte.blendShapeCount>0)
        {
            var v=new Vector3[fonte.vertexCount];var n=new Vector3[v.Length];var t=new Vector3[v.Length];
            for(int i=0;i<fonte.blendShapeCount;i++)for(int j=0;j<fonte.GetBlendShapeFrameCount(i);j++){fonte.GetBlendShapeFrameVertices(i,j,v,n,t);alvo.AddBlendShapeFrame(fonte.GetBlendShapeName(i),fonte.GetBlendShapeFrameWeight(i,j),v,n,t);}
        }
        alvo.name=fonte.name;alvo.bounds=fonte.bounds;Validar(alvo);EditorUtility.SetDirty(alvo);if(Application.isPlaying)UnityEngine.Object.Destroy(fonte);else UnityEngine.Object.DestroyImmediate(fonte);return alvo;
    }
    public static void Validar(Mesh mesh)
    {
        int nv=mesh.vertexCount;for(int s=0;s<mesh.subMeshCount;s++)foreach(int i in mesh.GetIndices(s))if(i<0||i>=nv)throw new InvalidDataException(mesh.name+": índice "+i+" fora de "+nv+" vértices");
        foreach(var p in mesh.vertices)if(!float.IsFinite(p.x)||!float.IsFinite(p.y)||!float.IsFinite(p.z))throw new InvalidDataException(mesh.name+": vértice não finito");
    }
    public static void Batch()
    {
        int n=0;try{foreach(string guid in AssetDatabase.FindAssets("t:Mesh",new[]{"Assets/KxMotos/Resources/Pecas"})){var path=AssetDatabase.GUIDToAssetPath(guid);foreach(var o in AssetDatabase.LoadAllAssetsAtPath(path))if(o is Mesh m){Validar(m);n++;}}ValidarPerfis();Directory.CreateDirectory("Logs/mecanica");File.WriteAllText("Logs/mecanica/integridade_malhas.txt",n+" malhas: índices e vértices válidos; referências dos perfis presentes.");EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    public static void ValidarPerfis()
    {
        for(int i=0;i<KxMotos.KxGame.MotoNomes.Length;i++)
        {
            var perfil=KxMotos.MotoOficinaPerfil.Para(i);if(perfil==null)throw new InvalidDataException("Perfil ausente moto "+i);
            foreach(var p in perfil.originais)
            {
                if(p.inteiro<0&&p.fixa==null&&p.balanca==null&&p.cursoFrente==null&&p.flexivelFrente==null&&p.fragmentos.Length==0)throw new InvalidDataException("Perfil sem malha/referência: moto "+i+" "+p.caminho);
                foreach(var f in p.fragmentos)if(f.malha==null)throw new InvalidDataException("Fragmento sem referência: moto "+i+" "+p.caminho+" "+f.slot);
            }
        }
    }
}
#endif
