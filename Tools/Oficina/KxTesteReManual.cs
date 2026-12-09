#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public sealed class KxTesteReManual:MonoBehaviour
{
    const string Flag="kx_re_manual";const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
    static object Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,B).Invoke(o,v);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Re";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Teste ré manual").AddComponent<KxTesteReManual>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;int falhas=0,casos=0;var log=new StringBuilder();var anterior=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
        void Check(bool ok,string nome){casos++;if(!ok)falhas++;log.AppendLine((ok?"PASSOU ":"FALHOU ")+nome);}
        for(int tipo=0;tipo<6;tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;var rb=m.GetComponent<Rigidbody>();rb.isKinematic=false;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);m.Tanque.Abastecer(50);var r=Rider.Instance;r.ForceRide();r.enabled=false;Set(m.input,"<Brake>k__BackingField",1f);Set(m.input,"<Throttle>k__BackingField",0f);int iniciou=-1;float maiorDeslize=0;int plantas=0;
            for(int k=0;k<420;k++)
            {
                Call(m,"FixedUpdate");Physics.Simulate(Time.fixedDeltaTime);Call(r,"LateUpdate");if(m.Reversing&&iniciou<0)iniciou=k;
                if((float)Get(r,"reverseU")>.999f)foreach(string lado in new[]{"L","R"})if((float)Get(r,"revStance"+lado)>.5f){var foot=(Transform)Get(r,"foot"+lado);var plant=(Vector3)Get(r,"revPlant"+lado);maiorDeslize=Mathf.Max(maiorDeslize,Vector3.Distance(foot.position,plant));plantas++;}
                if(k%10==0)yield return null;
            }
            Check(iniciou>=50&&iniciou<160,"moto "+tipo+" apoia antes de iniciar a ré (tick="+iniciou+")");Check(m.ForwardSpeed<-.05f&&m.ForwardSpeed>-.95f,"moto "+tipo+" impulso humano, velocidade="+m.ForwardSpeed);Check(plantas>0&&maiorDeslize<.025f,"moto "+tipo+" apoio fixo no mundo, erro="+maiorDeslize);
            m.ResetTo(new Vector3(5,.05f,0),Quaternion.identity);Call(r,"LateUpdate");Check((float)Get(r,"reverseU")==0&&(Vector3)Get(r,"revPlantL")==Vector3.zero,"moto "+tipo+" reset limpa plantas antigas");
            m.ResetTo(new Vector3(0,30,0),Quaternion.identity);Set(m,"grounded",true);var args=new object[]{.3f,0f,null};bool chao=(bool)r.GetType().GetMethod("ChaoRe",B).Invoke(r,args);Check(!chao,"moto "+tipo+" não inventa chão sem raycast");Set(m,"grounded",false);Set(r,"reverseU",1f);Set(r,"revPlantL",new Vector3(9,0,9));Call(r,"LateUpdate");Check((float)Get(r,"reverseU")==0,"moto "+tipo+" salto retira apoio de ré");
            m.ResetTo(Vector3.up*.05f,Quaternion.identity);Set(m,"grounded",true);Set(m,"forwardSpeed",0f);var remoto=Rider.CreateRemote(m.leanPivot,m);remoto.enabled=false;var s=new RiderNet{state=0,flags=8,phase=.85f};remoto.ReadNet(s);Call(remoto,"RemoteUpdate",.05f);Call(remoto,"LateUpdate");s.phase=.15f;remoto.ReadNet(s);for(int j=0;j<20;j++){Call(remoto,"RemoteUpdate",.05f);Call(remoto,"LateUpdate");}float erro=Mathf.Abs(Mathf.DeltaAngle((float)Get(remoto,"revPhase")*360,.15f*360));Check(erro<2f,"moto "+tipo+" corrige fase remota através de 1→0: "+erro);Destroy(remoto.gameObject);
            var rampa=GameObject.CreatePrimitive(PrimitiveType.Cube);rampa.transform.SetPositionAndRotation(new Vector3(10,9.7f,0),Quaternion.Euler(0,0,15));rampa.transform.localScale=new Vector3(5,.2f,5);m.ResetTo(new Vector3(10,9.85f,0),Quaternion.identity);m.SetParked(false);Set(m,"grounded",true);Set(m,"reverseTimer",1f);Physics.SyncTransforms();for(int j=0;j<120;j++)Call(r,"LateUpdate");var calc=Get(r,"calcadoR");var baseLocal=(Quaternion)calc.GetType().GetField("baseLocal").GetValue(calc);var ft=(Transform)Get(r,"footR");float normal=Vector3.Dot(ft.rotation*(baseLocal*Vector3.up),rampa.transform.up);Check(normal>.995f,"moto "+tipo+" sola acompanha normal da rampa: "+normal);
            Set(r,"revPlantR",ft.position+Vector3.forward);Set(r,"revSwingR",-1f);Call(r,"LateUpdate");Check((float)Get(r,"revStanceR")<.5f,"moto "+tipo+" planta inalcançável deixa de fornecer apoio");Destroy(rampa);
        }
        Physics.simulationMode=anterior;Directory.CreateDirectory("Logs/realismo");File.WriteAllText("Logs/realismo/re_manual.txt",log+"Resultado: "+casos+" verificações, "+falhas+" falhas.\n");SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
