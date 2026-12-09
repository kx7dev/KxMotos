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

// Preserva GLB, esqueleto, nomes, GUIDs e personalizações. A partição Blender
// produz assets individuais a partir das superfícies fixas já preparadas.
public sealed class KxAutoriaBalancaCG : MonoBehaviour
{
    const string Flag="kx_autoria_balanca_cg",Dir="Builds/AutoriaBalancaCG";
    [Serializable] public class Arquivo { public Vector3 eixo,pivo;public float raio;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>(); }
    public static void Exportar(){Iniciar(1);}
    public static void Importar(){Iniciar(2);}
    static void Iniciar(int modo)
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Autoria-Balanca-CG";
        SessionState.SetInt(Flag,modo);KxGame.ModoCidade=false;KxGame.MotoEscolhida=1;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetInt(Flag,0)>0)new GameObject("Autoria balança CG").AddComponent<KxAutoriaBalancaCG>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{1});yield return null;
        int erro=0;
        try
        {
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;
            m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);m.GetComponent<MotoMontagem>().RestaurarTudo();
            var perfil=MotoOficinaPerfil.Para(1);Directory.CreateDirectory(Dir);
            if(SessionState.GetInt(Flag,0)==1)
            {
                foreach(var o in perfil.originais)if(o.balanca!=null)throw new InvalidOperationException("A CG já tem partição autorada. Use o snapshot original para repetir a autoria.");
                var a=new Arquivo{eixo=m.leanPivot.InverseTransformPoint(m.wheelVisuals[1].position),raio=m.wheelRadius};
                foreach(var f in m.leanPivot.GetComponentsInChildren<MeshFilter>())
                {
                    if(!f.name.StartsWith("Rest_",StringComparison.Ordinal)||f.GetComponent<MeshRenderer>()?.enabled!=true)continue;
                    var mesh=f.sharedMesh;var v=mesh.vertices;var pontos=new Vector3[v.Length];var M=m.leanPivot.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    for(int i=0;i<v.Length;i++)pontos[i]=M.MultiplyPoint3x4(v[i]);
                    var subs=new KxAutoriaFrenteXJ.Sub[mesh.subMeshCount];for(int i=0;i<subs.Length;i++)subs[i]=new KxAutoriaFrenteXJ.Sub{indices=mesh.GetTriangles(i)};
                    a.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=f.name,caminho=MotoOficinaPerfil.Caminho(f.transform,m.leanPivot),vertices=v,pontos=pontos,normais=mesh.normals,uv=mesh.uv,submalhas=subs});
                }
                File.WriteAllText(Dir+"/entrada.json",JsonUtility.ToJson(a));
            }
            else
            {
                var a=JsonUtility.FromJson<Arquivo>(File.ReadAllText(Dir+"/saida.json"));var originais=new List<MotoOficinaPerfil.Original>(perfil.originais);
                const string destino="Assets/KxMotos/Resources/Pecas/BalancaCG";Directory.CreateDirectory(destino);AssetDatabase.Refresh();
                int total=0;
                foreach(var p in a.pecas)
                {
                    var o=originais.Find(x=>x.caminho==p.caminho);if(o==null){o=new MotoOficinaPerfil.Original{caminho=p.caminho};originais.Add(o);}
                    foreach(var g in p.grupos)
                    {
                        var mesh=new Mesh{name=p.nome+(g.slot==1?"_balanca":"_fixo"),indexFormat=g.vertices.Length>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16};
                        mesh.vertices=g.vertices;mesh.normals=g.normais;mesh.uv=g.uv;mesh.subMeshCount=g.submalhas.Length;
                        for(int s=0;s<g.submalhas.Length;s++)mesh.SetTriangles(g.submalhas[s].indices,s,false);
                        mesh.RecalculateBounds();if(mesh.uv.Length==mesh.vertexCount)mesh.RecalculateTangents();
                        string caminho=destino+"/"+p.nome.Replace(' ','_')+"_"+g.slot+".asset";mesh=KxMeshAutoria.Guardar(mesh,caminho);
                        if(g.slot==1){o.balanca=mesh;total++;}else o.fixa=mesh;
                    }
                    o.revisadoBlender=true;
                }
                if(total==0||a.pivo.z<.8f||a.pivo.z>2.5f)throw new InvalidDataException("Partição/pivô da balança inválido");
                perfil.originais=originais.ToArray();perfil.pivoBalancaAutorado=a.pivo;EditorUtility.SetDirty(perfil);AssetDatabase.SaveAssets();
                File.WriteAllText(Dir+"/importacao.txt",total+" malhas de balança separadas no Blender; pivô relativo ao cubo em raios="+a.pivo.ToString("F6"));
            }
        }
        catch(Exception e){Debug.LogException(e);erro=1;}
        SessionState.EraseInt(Flag);EditorApplication.Exit(erro);
    }
}
#endif
