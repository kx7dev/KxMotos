#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Fonte de autoria: geometria ANTES da divisão da oficina, na montagem real.
public sealed class KxAutoriaFrenteXJ : MonoBehaviour
{
    const string Flag="kx_autoria_frente_xj";
    [Serializable] public class Sub { public int[] indices,slots; }
    [Serializable] public class Grupo { public int slot; public Sub[] submalhas; public Vector3[] vertices,normais; public Vector2[] uv;public float[] pesos; }
    [Serializable] public class Peca { public string nome,caminho,fonte,fontePose,materiais; public Vector3[] vertices,pontos,normais; public Vector2[] uv; public float[] matriz,direcao; public Sub[] submalhas; public Grupo[] grupos; }
    [Serializable] public class Arquivo { public List<Peca> pecas=new List<Peca>(); }
    public static void Exportar(){Iniciar(false);}
    public static void Importar(){Iniciar(true);}
    static void Iniciar(bool importar)
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-XJ";
        SessionState.SetInt(Flag,importar?2:1);KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Inicio(){if(SessionState.GetInt(Flag,0)>0)new GameObject("Autoria frente XJ").AddComponent<KxAutoriaFrenteXJ>();}
    static bool Selecionada(string n)=>n.StartsWith("carenagem",StringComparison.Ordinal)||n.StartsWith("suporte retrovisor",StringComparison.Ordinal)||n=="dials"||n.StartsWith("extralight_1",StringComparison.Ordinal)||n.StartsWith("indicator_lf",StringComparison.Ordinal)||n.StartsWith("indicator_rf",StringComparison.Ordinal);
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        int erro=0;var perfil=MotoOficinaPerfil.Para(0);var antigos=perfil.originais;
        try
        {
            perfil.originais=Array.Empty<MotoOficinaPerfil.Original>();
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{0});
        }
        finally{perfil.originais=antigos;}
        yield return null;
        try
        {
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;
            m.ResetTo(Vector3.zero,Quaternion.identity);m.steerPivot.localRotation=Quaternion.identity;
            const string dir="Builds/AutoriaFrenteXJ";Directory.CreateDirectory(dir);
            if(SessionState.GetInt(Flag,0)==1)
            {
                var a=new Arquivo();
                foreach(var f in m.leanPivot.GetComponentsInChildren<MeshFilter>())
                {
                    if(!Selecionada(f.name))continue;var mesh=f.sharedMesh;var v=mesh.vertices;
                    var pontos=new Vector3[v.Length];var M=m.leanPivot.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    for(int i=0;i<v.Length;i++)pontos[i]=M.MultiplyPoint3x4(v[i]);
                    var subs=new Sub[mesh.subMeshCount];for(int i=0;i<subs.Length;i++)subs[i]=new Sub{indices=mesh.GetTriangles(i)};
                    a.pecas.Add(new Peca{nome=f.name,caminho=MotoOficinaPerfil.Caminho(f.transform,m.leanPivot),vertices=v,pontos=pontos,normais=mesh.normals,uv=mesh.uv,submalhas=subs,matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});
                }
                File.WriteAllText(dir+"/entrada.json",JsonUtility.ToJson(a));
            }
            else
            {
                var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText(dir+"/saida.json"));
                const string destino="Assets/KxMotos/Resources/Pecas/FrenteRevisada";
                Directory.CreateDirectory(destino);AssetDatabase.Refresh();
                var lista=new List<MotoOficinaPerfil.Original>(antigos);
                foreach(var p in a.pecas)
                {
                    var t=MotoOficinaPerfil.Resolver(m.leanPivot,p.caminho);if(t==null)throw new InvalidDataException(p.caminho);
                    var src=t.GetComponent<MeshFilter>().sharedMesh;var novo=new MotoOficinaPerfil.Original{caminho=p.caminho,revisadoBlender=true};
                    var frags=new List<MotoOficinaPerfil.Fragmento>();
                    foreach(var g in p.grupos)
                    {
                        var sub=new List<int>[g.submalhas.Length];for(int i=0;i<sub.Length;i++)sub[i]=new List<int>(g.submalhas[i].indices);
                        Mesh mesh;
                        if(g.vertices!=null&&g.vertices.Length>0)
                        {
                            mesh=new Mesh{name=p.nome+"_rev_"+g.slot,indexFormat=g.vertices.Length>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
                            mesh.vertices=g.vertices;mesh.normals=g.normais;mesh.uv=g.uv;mesh.subMeshCount=sub.Length;
                            for(int i=0;i<sub.Length;i++)mesh.SetTriangles(sub[i],i,false);
                            mesh.RecalculateBounds();mesh.RecalculateTangents();
                        }
                        else mesh=(Mesh)typeof(MotoPecasSlots).GetMethod("Recortar",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{src,sub,p.nome+"_rev_"+g.slot});
                        string path=destino+"/"+p.nome.Replace(' ','_')+"_"+g.slot+".asset";
                        mesh=KxMeshAutoria.Guardar(mesh,path);
                        if(g.slot<0)novo.fixa=mesh;else frags.Add(new MotoOficinaPerfil.Fragmento{slot=(MotoSlot)g.slot,malha=mesh,nome="Original_"+(MotoSlot)g.slot});
                    }
                    novo.fragmentos=frags.ToArray();int indice=lista.FindIndex(x=>x.caminho==p.caminho);
                    if(indice>=0)lista[indice]=novo;else lista.Add(novo);
                }
                perfil.originais=lista.ToArray();EditorUtility.SetDirty(perfil);AssetDatabase.SaveAssets();
                File.WriteAllText(dir+"/importacao.txt",a.pecas.Count+" componentes revisados no Blender; GUIDs existentes preservados.");
            }
        }
        catch(Exception e){Debug.LogException(e);erro=1;}
        SessionState.EraseInt(Flag);EditorApplication.Exit(erro);
    }
}
#endif
