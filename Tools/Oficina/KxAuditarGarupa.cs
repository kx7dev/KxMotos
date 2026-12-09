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
public sealed class KxAuditarGarupa:MonoBehaviour
{
    const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    const string F="kx_maos_garupa";
    static object Get(object r,string s)=>r.GetType().GetField(s,B).GetValue(r);
    static void Set(object r,string s,object v)=>r.GetType().GetField(s,B).SetValue(r,v);
    static void Call(object r,string s,params object[] a)=>r.GetType().GetMethod(s,B).Invoke(r,a);
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Garupa";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(F,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Inicio(){if(SessionState.GetBool(F,false))new GameObject("Auditar mãos garupa").AddComponent<KxAuditarGarupa>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var csv=new StringBuilder("moto;estado;lado;erro_m;alcance_m;distancia_m;coluna_graus;resultado\n");int casos=0,falhas=0;
        for(int tipo=0;tipo<6;tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;var r=Rider.Instance;r.ForceRide();r.enabled=false;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);var g=Rider.CreateRemote(m.leanPivot,m);g.SetPillion(m);g.enabled=false;
            foreach(string estado in new[]{"parada","curva_esquerda","curva_direita","grau","rl","alta_velocidade","virada90","virada_menos90"})
            {
                float wh=estado=="grau"?75:estado=="rl"?-35:0,lean=estado=="curva_esquerda"?-35:estado=="curva_direita"?35:0;
                m.transform.rotation=Quaternion.Euler(0,estado=="virada90"?90:estado=="virada_menos90"?-90:0,0);m.leanPivot.localRotation=Quaternion.Euler(-wh,0,-lean);Set(m,"wheelie",wh);Set(m,"lean",lean);Set(m,"forwardSpeed",estado=="alta_velocidade"?55f:0f);
                float ate=Time.time+1.2f;for(int k=0;k<90||Time.time<ate;k++){Call(r,"LateUpdate");Call(g,"LateUpdate");yield return null;}
                foreach(string lado in new[]{"L","R"})
                {
                    var mao=(Transform)Get(g,"hand"+lado);var alvo=(Transform)Get(g,"pillionGrab"+lado);var a=(Transform)Get(g,"up"+lado);var b=(Transform)Get(g,"lo"+lado);float erro=Vector3.Distance(mao.position,alvo.position),alcance=Vector3.Distance(a.position,b.position)+Vector3.Distance(b.position,mao.position),dist=Vector3.Distance(a.position,alvo.position);
                    bool ok=Get(g,"pilotoDaGarupa")==r&&erro<.012f&&dist<alcance-.002f&&Quaternion.Angle(g.transform.rotation,m.leanPivot.rotation)<.1f;casos++;if(!ok)falhas++;csv.AppendLine(FormattableString.Invariant($"{tipo};{estado};{lado};{erro:F6};{alcance:F6};{dist:F6};{Quaternion.Angle((Quaternion)Get(g,"ajusteTroncoGarupa"),Quaternion.identity):F3};{(ok?"PASSOU":"FALHOU")}"));
                }
            }
            Destroy(g.gameObject);
        }
        Directory.CreateDirectory("Logs/realismo");File.WriteAllText("Logs/realismo/maos_garupa.csv",csv.ToString());File.WriteAllText("Logs/realismo/maos_garupa_resumo.txt",casos+" mãos/estados, "+falhas+" falhas. Cintura anatômica, alcance e orientação; não é detector de interseção da roupa.\n");SessionState.EraseBool(F);EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
