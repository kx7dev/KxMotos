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

public sealed class KxAutoriaFolgas:MonoBehaviour
{
    const string Flag="kx_autoria_folgas";
    [Serializable]public class Arquivo{public int moto;public Vector3 dianteira,traseira;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>();}
    public static void Exportar(){Iniciar(1);}public static void Importar(){Iniciar(2);}
    static void Iniciar(int modo)
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-Folgas";
        SessionState.SetInt(Flag,modo);KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetInt(Flag,0)>0)new GameObject("Autoria folgas pneus").AddComponent<KxAutoriaFolgas>();}
    static bool Selecionada(int tipo,string n)=>tipo==2?(n=="Object_100"||n=="Object_212"||n=="Object_53"||n=="Object_83"):(n=="Object_566"||n=="Object_534"||n=="Object_554");
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int erros=0;
        foreach(int tipo in new[]{2,4})
        {
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            try
            {
                var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);m.GetComponent<MotoMontagem>().RestaurarTudo();
                string dir="Builds/AutoriaFolgas/"+tipo;Directory.CreateDirectory(dir);
                if(SessionState.GetInt(Flag,0)==1)
                {
                    var a=new Arquivo{moto=tipo,dianteira=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position),traseira=m.leanPivot.InverseTransformPoint(m.wheelVisuals[1].position)};
                    foreach(var f in m.leanPivot.GetComponentsInChildren<MeshFilter>())
                    {
                        if(!Selecionada(tipo,f.name)||f.GetComponent<MeshRenderer>()?.enabled!=true)continue;var mesh=f.sharedMesh;var v=mesh.vertices;var pontos=new Vector3[v.Length];var M=m.leanPivot.worldToLocalMatrix*f.transform.localToWorldMatrix;
                        for(int i=0;i<v.Length;i++)pontos[i]=M.MultiplyPoint3x4(v[i]);var subs=new KxAutoriaFrenteXJ.Sub[mesh.subMeshCount];for(int i=0;i<subs.Length;i++)subs[i]=new KxAutoriaFrenteXJ.Sub{indices=mesh.GetTriangles(i)};
                        a.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=f.name,caminho=MotoOficinaPerfil.Caminho(f.transform,m.leanPivot),vertices=v,pontos=pontos,normais=mesh.normals,uv=mesh.uv,submalhas=subs,matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});
                    }
                    File.WriteAllText(dir+"/entrada.json",JsonUtility.ToJson(a));
                }
                else
                {
                    var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText(dir+"/saida.json"));var perfil=MotoOficinaPerfil.Para(tipo);var originais=new List<MotoOficinaPerfil.Original>(perfil.originais);string pasta="Assets/KxMotos/Resources/Pecas/Folgas/moto_"+tipo;Directory.CreateDirectory(pasta);AssetDatabase.Refresh();
                    foreach(var p in a.pecas)
                    {
                        var t=MotoOficinaPerfil.Resolver(m.leanPivot,p.caminho);if(t==null)throw new InvalidDataException(p.caminho);var mf=t.GetComponent<MeshFilter>();var mesh=Instantiate(mf.sharedMesh);mesh.name=p.nome+"_folga_revisada";
                        if(mesh.vertexCount!=p.vertices.Length)throw new InvalidDataException("Fonte mudou durante autoria: "+p.caminho);
                        mesh.vertices=p.vertices;if(p.normais?.Length==p.vertices.Length)mesh.normals=p.normais;else mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
                        string path=pasta+"/"+p.nome+".asset";mesh=KxMeshAutoria.Guardar(mesh,path);
                        var o=originais.Find(x=>x.caminho==p.caminho);if(o==null){o=new MotoOficinaPerfil.Original{caminho=p.caminho};originais.Add(o);}o.fixa=mesh;o.revisadoBlender=true;
                    }
                    perfil.originais=originais.ToArray();EditorUtility.SetDirty(perfil);AssetDatabase.SaveAssets();File.WriteAllText(dir+"/importacao.txt",a.pecas.Count+" malhas revisadas no Blender e importadas sem mudar os pivôs.");
                }
            }
            catch(Exception e){erros++;Debug.LogException(e);}
        }
        SessionState.EraseInt(Flag);EditorApplication.Exit(erros==0?0:1);
    }
}
#endif
