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

public sealed class KxAutoriaTraseiras:MonoBehaviour
{
    const string Flag="kx_autoria_traseiras";
    [Serializable]public class Arquivo {public int tipo;public Vector3 centroR;public float raio,largura,compressao;public List<KxAutoriaFrenteXJ.Peca> pecas=new List<KxAutoriaFrenteXJ.Peca>();}
    public static void Exportar()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Traseiras-Autoria";KxGame.ModoCidade=false;KxGame.MotoEscolhida=1;
        SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Autoria traseiras").AddComponent<KxAutoriaTraseiras>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int erros=0;var e=Gerar();while(true){bool next=false;object value=null;try{next=e.MoveNext();if(next)value=e.Current;}catch(Exception ex){Debug.LogException(ex);erros++;}if(!next)break;yield return value;}
        SessionState.EraseBool(Flag);EditorApplication.Exit(erros==0?0:1);
    }
    IEnumerator Gerar()
    {
        foreach(int tipo in new[]{1,2})
        {
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);m.GetComponent<MotoMontagem>().RestaurarTudo();m.Rabeta.Restaurar();yield return null;
            var data=new Arquivo{tipo=tipo,centroR=m.leanPivot.InverseTransformPoint(m.wheelVisuals[1].position),raio=m.wheelRadius,compressao=m.CompressaoVisualMaxima};float lo=float.MaxValue,hi=float.MinValue;
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||MotoRodas.Indice(r,m)!=1)continue;bool pneu=false;foreach(var mat in r.sharedMaterials)if(mat!=null){string n=mat.name.ToLowerInvariant();if(n.Contains("pneu")||n.Contains("rubber")||n.Contains("tyre")||n.Contains("tire")||n.Contains("borracha"))pneu=true;}if(!pneu)continue;
                var mf=r.GetComponent<MeshFilter>();var sk=r as SkinnedMeshRenderer;var mesh=sk!=null?sk.sharedMesh:mf!=null?mf.sharedMesh:null;if(mesh==null)continue;var pts=sk!=null?MotoPecasSlots.PoseSkin(sk):mesh.vertices;
                var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;foreach(var v in pts){float x=M.MultiplyPoint3x4(v).x;lo=Mathf.Min(lo,x);hi=Mathf.Max(hi,x);}
            }
            data.largura=hi-lo;if(!float.IsFinite(data.largura)||data.largura<.04f)throw new InvalidDataException("Pneu traseiro ausente");
            string pasta="Assets/KxMotos/Editor/FontesTraseiras/"+tipo;Directory.CreateDirectory(pasta);Directory.CreateDirectory("Builds/AutoriaTraseiras/"+tipo);AssetDatabase.Refresh();var perfil=MotoOficinaPerfil.Para(tipo);
            var nomes=tipo==1?new HashSet<string>{"Rest_MetalBase_0","Rest_DarkerEngineMetal_0","Rest_Plastic_0","Rest_MetalBody_0","Rest_LEATHER SEAT_0"}:new HashSet<string>{"Object_16","Object_18","Object_28","Object_29","Object_33","Object_57","Object_67","Object_158","Object_174"};
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||!nomes.Contains(r.name))continue;string caminho=MotoOficinaPerfil.Caminho(r.transform,m.leanPivot);var o=Array.Find(perfil.originais,x=>x.caminho==caminho);
                var sk=r as SkinnedMeshRenderer;var mf=r.GetComponent<MeshFilter>();var src=sk!=null?sk.sharedMesh:mf!=null?mf.sharedMesh:null;if(src==null)continue;
                var meshes=new List<Mesh>();var cats=new List<int>();
                if(o==null||o.inteiro>=0){meshes.Add(sk!=null?KxAutoriaGarfoCG.Posar(sk,src,true):Instantiate(src));cats.Add(o!=null?o.inteiro:-1);}
                else
                {
                    if(o.fixa!=null){meshes.Add(sk!=null?KxAutoriaGarfoCG.Posar(sk,o.fixa,true):Instantiate(o.fixa));cats.Add(-1);}
                    foreach(var f in o.fragmentos){meshes.Add(sk!=null?KxAutoriaGarfoCG.Posar(sk,f.malha,f.articulacao==0):Instantiate(f.malha));cats.Add((int)f.slot);}
                }
                if(meshes.Count==0)continue;var original=KxAutoriaComponentes.Unir(meshes,cats,out var subs);string fonte=pasta+"/"+r.name+".asset";var vs=original.vertices;var ns=original.normals;KxMeshAutoria.Guardar(Instantiate(original),fonte);
                var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;var pontos=new Vector3[vs.Length];for(int i=0;i<vs.Length;i++)pontos[i]=M.MultiplyPoint3x4(vs[i]);
                data.pecas.Add(new KxAutoriaFrenteXJ.Peca{nome=r.name,caminho=caminho,fonte=fonte,materiais=string.Join("|",Array.ConvertAll(r.sharedMaterials,x=>x!=null?x.name:"")),vertices=vs,pontos=pontos,normais=ns,uv=original.uv,submalhas=subs,matriz=new[]{M.m00,M.m01,M.m02,M.m03,M.m10,M.m11,M.m12,M.m13,M.m20,M.m21,M.m22,M.m23,M.m30,M.m31,M.m32,M.m33}});
                foreach(var mesh in meshes)Destroy(mesh);Destroy(original);
            }
            File.WriteAllText("Builds/AutoriaTraseiras/"+tipo+"/entrada.json",JsonUtility.ToJson(data));Debug.Log("TRASEIRA_EXPORTADA "+tipo+" "+data.pecas.Count+" peças");AssetDatabase.SaveAssets();
        }
    }
}
#endif
