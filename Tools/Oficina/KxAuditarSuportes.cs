#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public sealed class KxAuditarSuportes:MonoBehaviour
{
    const string Flag="kx_suportes";const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    [Serializable]class Dados{public Vector3 piloto,garupa;public Vector3[] contatos;public System.Collections.Generic.List<KxAuditarContato.Objeto> objetos=new System.Collections.Generic.List<KxAuditarContato.Objeto>();}
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Suportes";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Auditar apoio físico").AddComponent<KxAuditarSuportes>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;Directory.CreateDirectory("Logs/realismo/suportes");
        for(int tipo=0;tipo<6;tipo++)
        {
            typeof(KxGame).GetMethod("MontarMoto",B).Invoke(KxGame.Instance,new object[]{tipo});yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);var mont=m.GetComponent<MotoMontagem>();mont.RestaurarTudo();var d=new Dados{piloto=mont.Perfil.contatoPiloto,garupa=mont.Perfil.contatoGarupa,contatos=mont.Perfil.contatosIndividuais};
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<ExhaustFx>()!=null||mont.Pertence(r,MotoSlot.Escape))continue;Mesh mesh=null;bool baked=false;if(r is SkinnedMeshRenderer sk){mesh=new Mesh();sk.BakeMesh(mesh);baked=true;}else{var mf=r.GetComponent<MeshFilter>();if(mf!=null)mesh=mf.sharedMesh;}if(mesh==null||!mesh.isReadable)continue;var v=mesh.vertices;var mat=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;for(int i=0;i<v.Length;i++)v[i]=mat.MultiplyPoint3x4(v[i]);var indices=new System.Collections.Generic.List<int>();var ii=mesh.triangles;
                for(int i=0;i<ii.Length;i+=3){var p=(v[ii[i]]+v[ii[i+1]]+v[ii[i+2]])/3;bool perto=false;foreach(var c in d.contatos)if((p-c).sqrMagnitude<.24f*.24f)perto=true;if(perto){indices.Add(ii[i]);indices.Add(ii[i+1]);indices.Add(ii[i+2]);}}if(indices.Count>0)d.objetos.Add(new KxAuditarContato.Objeto{nome=r.name,vertices=v,indices=indices.ToArray()});if(baked)Destroy(mesh);
            }
            File.WriteAllText("Logs/realismo/suportes/"+tipo+".json",JsonUtility.ToJson(d));
        }
        SessionState.EraseBool(Flag);EditorApplication.Exit(0);
    }
}
#endif
