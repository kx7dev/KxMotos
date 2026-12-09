#if UNITY_EDITOR
using System;using System.Collections;using System.IO;using System.Reflection;using System.Text;using KxMotos;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;
public sealed class KxTesteCameraTerreno:MonoBehaviour
{
 const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;const string Flag="kx_camera_terreno";
 static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
 static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
 public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-CameraTerreno";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Teste câmera terreno").AddComponent<KxTesteCameraTerreno>();}
 StringBuilder texto=new StringBuilder();int testes,falhas;
 void Check(bool ok,string n){testes++;if(!ok)falhas++;texto.AppendLine((ok?"PASSOU ":"FALHOU ")+n);}
 static float Chao(float z,float slope)=>100+slope*(z-2000);
 void Apoio(MotoController m,bool g,float rua){Set(m,"grounded",g);Set(m,"<TemApoio>k__BackingField",g);Set(m,"<PlanoApoioY>k__BackingField",rua);}
 IEnumerator Start()
 {
  while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
  var go=new GameObject("Rua inclinada QA");var col=go.AddComponent<MeshCollider>();
  for(int tipo=0;tipo<6;tipo++)
  {
   Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;var rb=m.GetComponent<Rigidbody>();m.enabled=false;m.input.enabled=false;rb.isKinematic=true;Rider.Instance.ForceRide();Rider.Instance.enabled=false;var c=Camera.main.GetComponent<ChaseCamera>();c.enabled=false;c.moto=m;c.walker=null;
   for(int view=0;view<4;view++)
   {
    Set(c,"view",view);Set(c,"zoom",1f);Set(c,"orbitPitch",0f);
    foreach(float slope in new[]{.4f,-.4f,0f})
    {
     var mesh=new Mesh();mesh.vertices=new[]{new Vector3(950,Chao(1950,slope),1950),new Vector3(950,Chao(2100,slope),2100),new Vector3(1050,Chao(2100,slope),2100),new Vector3(1050,Chao(1950,slope),1950)};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateNormals();col.sharedMesh=mesh;
     m.ResetTo(new Vector3(1000,Chao(2000,slope)+.05f,2000),Quaternion.identity);Apoio(m,true,Chao(2000,slope));Physics.SyncTransforms();c.Snap();float min=float.MaxValue,max=float.MinValue,maxAcima=-100,minAcima=100;
     for(int k=0;k<121;k++)
     {
      float z=2000+k*50f/120,rua=Chao(z,slope),salto=slope==0?Mathf.Sin(k/120f*Mathf.PI)*4:0;m.transform.position=rb.position=new Vector3(1000,rua+.05f+salto,z);Apoio(m,slope!=0||k==0||k==120,rua);Physics.SyncTransforms();if(view==3)Call(c,"FirstPersonBike",1f/60f,Rider.Instance.Head);else Call(c,"BikeChase",1f/60f);min=Mathf.Min(min,c.transform.position.y);max=Mathf.Max(max,c.transform.position.y);maxAcima=Mathf.Max(maxAcima,c.transform.position.y-rua);minAcima=Mathf.Min(minAcima,c.transform.position.y-Chao(c.transform.position.z,slope));
     }
     if(slope==0)Check(max-min<.03f,$"moto {tipo} vista {view}: salto não move altura (amplitude={max-min:F3})");else {Check(minAcima>=.18f,$"moto {tipo} vista {view}: fora da terra na rampa {slope} (mínimo={minAcima:F3})");Check(maxAcima<2.1f,$"moto {tipo} vista {view}: sem subir acima do enquadramento {slope} (máximo={maxAcima:F3})");}
     col.sharedMesh=null;Destroy(mesh);
    }
    var plano=new Mesh();plano.vertices=new[]{new Vector3(950,100,1950),new Vector3(950,100,2100),new Vector3(1050,100,2100),new Vector3(1050,100,1950)};plano.triangles=new[]{0,1,2,0,2,3};plano.RecalculateNormals();col.sharedMesh=plano;
    m.ResetTo(new Vector3(1000,92.05f,2000),Quaternion.identity);Apoio(m,false,100);Physics.SyncTransforms();c.Snap();if(view==3)Call(c,"FirstPersonBike",1f/60f,Rider.Instance.Head);else Call(c,"BikeChase",1f/60f);Check(c.transform.position.y>100.24f&&c.transform.position.y<102.1f,$"moto {tipo} vista {view}: recupera corpo/pose sob a terra");
    m.ResetTo(new Vector3(1000,100.05f,2000),Quaternion.identity);Apoio(m,true,100);var ponte=GameObject.CreatePrimitive(PrimitiveType.Cube);ponte.transform.position=new Vector3(1000,106,2000);ponte.transform.localScale=new Vector3(12,.2f,30);Physics.SyncTransforms();c.Snap();if(view==3)Call(c,"FirstPersonBike",1f/60f,Rider.Instance.Head);else Call(c,"BikeChase",1f/60f);Check(c.transform.position.y>100.24f&&c.transform.position.y<102.1f,$"moto {tipo} vista {view}: teto/viaduto não vira piso");ponte.SetActive(false);Destroy(ponte);
    if(view!=3)
    {
     Set(c,"zoom",1.65f);c.Snap();Set(c,"orbitPitch",89f);Call(c,"BikeChase",1f/60f);Check(c.transform.position.y>101.6f&&c.transform.position.y<102.25f,$"moto {tipo} vista {view}: arraste vertical funciona dentro do limite seguro");Set(c,"orbitPitch",-89f);Call(c,"BikeChase",1f/60f);Check(c.transform.position.y>100.24f&&c.transform.position.y<101.32f,$"moto {tipo} vista {view}: ajuste vertical para baixo preserva o solo");
     var parede=GameObject.CreatePrimitive(PrimitiveType.Cube);parede.transform.position=new Vector3(1000,101,1998);parede.transform.localScale=new Vector3(8,4,.3f);Physics.SyncTransforms();Call(c,"BikeChase",1f/60f);Check(c.transform.position.z>1998.33f,$"moto {tipo} vista {view}: colisão recolhe braço imediatamente");parede.SetActive(false);Destroy(parede);
    }
    col.sharedMesh=null;Destroy(plano);
    Call(c,"ShowHead");
   }
   var pisoRecuperacao=new Mesh();pisoRecuperacao.vertices=new[]{new Vector3(950,100,1950),new Vector3(950,100,2100),new Vector3(1050,100,2100),new Vector3(1050,100,1950)};pisoRecuperacao.triangles=new[]{0,1,2,0,2,3};pisoRecuperacao.RecalculateNormals();col.sharedMesh=pisoRecuperacao;
   var andar=new GameObject("Piloto QA sob a rua");andar.transform.position=new Vector3(1000,92,2000);c.walker=andar.transform;
   foreach(int vistaPe in new[]{0,3}){Set(c,"view",vistaPe);Set(c,"wasWalking",false);Set(c,"zoom",1f);Physics.SyncTransforms();if(vistaPe==0)for(int k=0;k<120;k++)Call(c,"WalkerCamera",1f/60f);else Call(c,"FirstPersonWalk",1f/60f,Rider.Instance.Head);Check(c.transform.position.y>101.2f&&c.transform.position.y<102.2f&&Vector3.Dot(c.transform.forward,Vector3.down)<.5f,$"moto {tipo}: recuperação a pé vista {vistaPe} mantém altura e olhar normais");}c.walker=null;andar.SetActive(false);Destroy(andar);
   Set(c,"view",0);m.ResetTo(new Vector3(1000,100.05f,2000),Quaternion.identity);Apoio(m,true,100);Physics.SyncTransforms();c.Snap();col.sharedMesh=null;var vv=pisoRecuperacao.vertices;for(int vtx=0;vtx<vv.Length;vtx++)vv[vtx].y=20;pisoRecuperacao.vertices=vv;col.sharedMesh=pisoRecuperacao;m.transform.position=rb.position=new Vector3(1000,20.05f,2000);Apoio(m,true,20);Physics.SyncTransforms();Call(c,"BikeChase",1f/60f);Check(c.transform.position.y>20.24f&&c.transform.position.y<22.2f,$"moto {tipo}: apoio físico reancora após queda maior que o alcance do raio");col.sharedMesh=null;Destroy(pisoRecuperacao);
  }
  Destroy(go);Directory.CreateDirectory("Logs/camera_terreno");bool verificar=Array.IndexOf(Environment.GetCommandLineArgs(),"-verificarTerreno")>=0;texto.AppendLine($"RESULTADO: {testes} verificações; {falhas} falhas.");File.WriteAllText("Logs/camera_terreno/"+(verificar?"depois":"antes")+".txt",texto.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(verificar&&falhas>0?1:0);
 }
}
#endif
