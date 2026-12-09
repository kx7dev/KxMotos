#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public sealed class KxAuditarContato:MonoBehaviour
{
    const string Flag="kx_auditar_contato";const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Call(object x,string n,params object[] v)=>x.GetType().GetMethod(n,B).Invoke(x,v);
    static object Get(object x,string n)=>x.GetType().GetField(n,B).GetValue(x);
    [Serializable]public class Dados{public Vector3 boca,eixo,peg,garupaPeg;public float raio;public List<Objeto> objetos=new List<Objeto>();public List<Pe> pes=new List<Pe>();}
    [Serializable]public class Objeto{public string nome;public Vector3[] vertices;public int[] indices;}
    [Serializable]public class Pe{public string nome;public Vector3 tornozelo,bola;public Vector3[] vertices;}
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Contatos";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(Flag,false))new GameObject("Auditoria contato").AddComponent<KxAuditarContato>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;Directory.CreateDirectory("Logs/realismo/contato");
        for(int tipo=0;tipo<6;tipo++)
        {
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteMoto3")>=0&&tipo!=3)continue;
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);var mont=m.GetComponent<MotoMontagem>();mont.RestaurarTudo();var r=Rider.Instance;r.enabled=false;for(int k=0;k<25;k++){Call(r,"LateUpdate");yield return null;}
            var d=new Dados{boca=m.leanPivot.InverseTransformPoint(m.exhaust.transform.position),eixo=m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward),raio=m.exhaust.raioBoca,peg=m.riderPeg,garupaPeg=m.GarupaPeg};
            foreach(var rend in mont.Encontrar(MotoSlot.Escape).originais){Mesh mesh=rend is SkinnedMeshRenderer sk?new Mesh():rend.GetComponent<MeshFilter>().sharedMesh;if(rend is SkinnedMeshRenderer skin)skin.BakeMesh(mesh);var v=mesh.vertices;for(int i=0;i<v.Length;i++)v[i]=m.leanPivot.InverseTransformPoint(rend.transform.TransformPoint(v[i]));d.objetos.Add(new Objeto{nome=rend.name,vertices=v,indices=mesh.triangles});if(rend is SkinnedMeshRenderer)Destroy(mesh);}
            foreach(bool garupa in new[]{false,true})
            {
                if(garupa){r.SetPillion(m);for(int k=0;k<5;k++){Call(r,"LateUpdate");yield return null;}}
                foreach(string lado in new[]{"L","R"})
                {
                    var ft=(Transform)Get(r,"foot"+lado);var ball=(Transform)Get(r,"ball"+lado);var pts=new List<Vector3>();
                    foreach(var skin in r.GetComponentsInChildren<SkinnedMeshRenderer>()){var tmp=new Mesh();skin.BakeMesh(tmp);var vs=tmp.vertices;var bw=skin.sharedMesh.boneWeights;var bones=skin.bones;for(int i=0;i<vs.Length;i++){int[] ids={bw[i].boneIndex0,bw[i].boneIndex1,bw[i].boneIndex2,bw[i].boneIndex3};float[] ws={bw[i].weight0,bw[i].weight1,bw[i].weight2,bw[i].weight3};float peso=0;for(int j=0;j<4;j++)if(ids[j]<bones.Length&&(bones[ids[j]]==ft||bones[ids[j]].IsChildOf(ft)))peso+=ws[j];if(peso>.65f)pts.Add(m.leanPivot.InverseTransformPoint(skin.transform.TransformPoint(vs[i])));}Destroy(tmp);}
                    d.pes.Add(new Pe{nome=(garupa?"garupa":"piloto")+lado,tornozelo=m.leanPivot.InverseTransformPoint(ft.position),bola=m.leanPivot.InverseTransformPoint(ball.position),vertices=pts.ToArray()});
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-amostras")>=0)
                    {
                        var calc=Get(r,"calcado"+lado);var am=(Vector3[])calc.GetType().GetField("amostras").GetValue(calc);var outPts=new Vector3[am.Length];float max=0;var vol=m.GetComponent<GeometriaPecaPes>().Obter(m,mont.Encontrar(MotoSlot.Escape));for(int j=0;j<am.Length;j++){outPts[j]=m.leanPivot.InverseTransformPoint(ft.position+ft.rotation*am[j]);max=Math.Max(max,vol.PenetracaoPonto(outPts[j],.008f));}d.pes.Add(new Pe{nome="AMOSTRAS_"+(garupa?"garupa":"piloto")+lado,vertices=outPts});Debug.Log("Amostras "+tipo+" "+lado+" garupa="+garupa+" maxPen="+max+" count="+am.Length);
                    }
                }
            }
            r.pillionHost=null;File.WriteAllText("Logs/realismo/contato/moto_"+tipo+".json",JsonUtility.ToJson(d));
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-fotosChassi")>=0)
            {
                var skins=r.GetComponentsInChildren<Renderer>();foreach(var skin in skins)skin.enabled=false;
                var go=new GameObject("Vista ortográfica");var cam=go.AddComponent<Camera>();cam.orthographic=true;cam.orthographicSize=.8f;cam.nearClipPlane=.1f;cam.farClipPlane=100;cam.transform.position=m.transform.position+new Vector3(4,.60f,0);cam.transform.rotation=Quaternion.LookRotation(Vector3.left,Vector3.up);
                var rt=new RenderTexture(1200,800,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var foto=new Texture2D(1200,800,TextureFormat.RGB24,false);foto.ReadPixels(new Rect(0,0,1200,800),0,0);foto.Apply();File.WriteAllBytes("Logs/realismo/contato/chassi_"+tipo+".png",foto.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;Destroy(rt);Destroy(foto);Destroy(go);
            }
        }
        SessionState.EraseBool(Flag);EditorApplication.Exit(0);
    }
}
#endif
