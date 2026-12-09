#if UNITY_EDITOR
using System;using System.Collections;using System.IO;using System.Reflection;using System.Text;using KxMotos;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
public sealed class KxTesteLombadas:MonoBehaviour
{
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;const string Flag="kx_lombadas";
 static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
 public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Lombadas";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Banco de lombadas").AddComponent<KxTesteLombadas>();}
 static float Piso(float z){float h=0;foreach(float centro in new[]{0f,12f,24f}){float d=Mathf.Abs(z-centro);if(d<1.8f)h=Mathf.Max(h,.05f*(1+Mathf.Cos(d/1.8f*Mathf.PI)));}return 100+h;}
 IEnumerator Start()
 {
  while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;var modo=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
  var go=new GameObject("Três lombadas senoidais 10cm x 3,6m");var col=go.AddComponent<MeshCollider>();var mesh=new Mesh();var vs=new Vector3[3202];var ii=new int[9600];for(int i=0;i<=1600;i++){float z=-20+i*.05f;vs[i*2]=new Vector3(996,Piso(z),2000+z);vs[i*2+1]=new Vector3(1004,Piso(z),2000+z);if(i<1600){int k=i*6,j=i*2;ii[k]=j;ii[k+1]=j+2;ii[k+2]=j+1;ii[k+3]=j+1;ii[k+4]=j+2;ii[k+5]=j+3;}}mesh.vertices=vs;mesh.triangles=ii;mesh.RecalculateNormals();col.sharedMesh=mesh;
  var csv=new StringBuilder("moto;velocidade_kmh;passo;z;y_fisica;vy;y_visual;comp_frente;comp_tras;contato\n");var res=new StringBuilder("moto;velocidade_kmh;salto_inicial;max_vy;max_altura;oscilacao_final;trocas_contato;resultado\n");int falhas=0,casos=0;bool verificar=Array.IndexOf(Environment.GetCommandLineArgs(),"-verificarLombadas")>=0;
  for(int tipo=0;tipo<6;tipo++)
  {
   Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;var rb=m.GetComponent<Rigidbody>();m.enabled=false;m.input.enabled=false;Rider.Instance.ForceRide();Rider.Instance.enabled=false;rb.isKinematic=false;
   foreach(float kmh in new[]{6f,20f,50f})
   {
    float sag=(float)Get(m,"sagBase");m.ResetTo(new Vector3(1000,100-sag,1990),Quaternion.identity);m.SetParked(false);Set(m,"neutral",true);Set(m.input,"<Clutch>k__BackingField",1f);Set(m.input,"<Throttle>k__BackingField",0f);Physics.SyncTransforms();float v=kmh/3.6f,inicial=-100,maxVy=0,maxY=-100,minFim=1000,maxFim=-1000;int trocas=0;bool contato=false;int passos=Mathf.CeilToInt((45f/v+3f)/Time.fixedDeltaTime);
    for(int k=0;k<passos;k++)
    {
     var vel=rb.linearVelocity;vel.x=0;vel.z=k*Time.fixedDeltaTime<45f/v?v:0;rb.linearVelocity=vel;Call(m,"FixedUpdate");Physics.Simulate(Time.fixedDeltaTime);Call(m,"UpdateGroundVisual",Time.fixedDeltaTime);float z=rb.position.z-2000,y=rb.position.y-100;maxVy=Mathf.Max(maxVy,Mathf.Abs(rb.linearVelocity.y));maxY=Mathf.Max(maxY,y);if(k*Time.fixedDeltaTime<Mathf.Min(1f,6f/v))inicial=Mathf.Max(inicial,y+sag);if(k*Time.fixedDeltaTime>45f/v+1){minFim=Mathf.Min(minFim,y);maxFim=Mathf.Max(maxFim,y);}if(contato!=m.Grounded)trocas++;contato=m.Grounded;if(k%5==0)csv.AppendLine(FormattableString.Invariant($"{tipo};{kmh};{k};{z:F5};{y:F6};{rb.linearVelocity.y:F6};{m.leanPivot.position.y-100:F6};{m.CompressaoFrente:F6};{m.CompressaoTras:F6};{m.Grounded}"));if(k%100==0)yield return null;
    }
    bool ok=inicial<.01f&&maxFim-minFim<.012f&&float.IsFinite(maxVy);casos++;if(!ok)falhas++;res.AppendLine(FormattableString.Invariant($"{tipo};{kmh};{inicial:F6};{maxVy:F6};{maxY:F6};{maxFim-minFim:F6};{trocas};{(ok?"PASSOU":"FALHOU")}"));
   }
  }
  Physics.simulationMode=modo;Destroy(go);Destroy(mesh);Directory.CreateDirectory("Logs/lombadas");string nome=verificar?"depois":"antes";File.WriteAllText("Logs/lombadas/"+nome+".csv",csv.ToString());File.WriteAllText("Logs/lombadas/"+nome+"_resumo.csv",res.ToString());File.WriteAllText("Logs/lombadas/"+nome+".txt",$"{casos} percursos em 6 motos e 3 velocidades, 3 lombadas por percurso; {falhas} falhas nos critérios de ausência de impulso em equilíbrio e acomodação final. PhysX real, velocidade longitudinal imposta; não é pilotagem humana.\n");SessionState.EraseBool(Flag);EditorApplication.Exit(verificar&&falhas>0?1:0);
 }
}
#endif
