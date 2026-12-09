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

public sealed class KxTesteIntegracaoAudio:MonoBehaviour
{
    const string Flag="kx_teste_integracao_audio";const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(object x,string n,params object[] v)=>x.GetType().GetMethod(n,B).Invoke(x,v);
    static void Set(object x,string n,object v)=>x.GetType().GetField(n,B).SetValue(x,v);
    static void Entrada(MotoInput i,string n,float v)=>Set(i,"<"+n+">k__BackingField",v);
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Audio-Integracao";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Comecar(){if(SessionState.GetBool(Flag,false))new GameObject("Teste áudio gameplay").AddComponent<KxTesteIntegracaoAudio>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;Time.timeScale=5;int falhas=0,casos=0;var csv=new StringBuilder("moto;athlon;marcha;subida;reduzida;cortes;eventos_ponteira;peak;resultado\n");
        for(int tipo=0;tipo<6;tipo++)for(int athlon=0;athlon<2;athlon++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;var f=MotoFisica.Para(tipo);m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.up*.1f,Quaternion.identity);m.SetParked(false);Set(m,"manual",true);Set(m,"grounded",true);m.AplicarMods(new MotoMods{propsBangs=true,athlon=athlon==1});m.engineAudio.PrepararRenderOffline(48000);var bloco=new float[480];
            for(int g=0;g<(f.Cvt?1:f.Marchas.Length);g++)
            {
                casos++;Set(m,"gear",g);Set(m,"neutral",false);Set(m,"rpm",f.Corte*.7f);int pops=m.exhaust.popCount,cortes=0;float peak=0;bool finito=true,subiu=true,desceu=true;
                float rel=f.Cvt?f.CvtRelacaoTopo:f.Marchas[g]*f.Primaria*f.Final;
                for(int t=0;t<180;t++)
                {
                    Entrada(m.input,"Throttle",t<100?1:t<125?0:1);Entrada(m.input,"Clutch",!f.Cvt&&t<45?1:0);
                    Set(m,"forwardSpeed",f.Corte*(t<100?1.01f:.68f)/rel*(2*Mathf.PI*m.wheelRadius)/60f);
                    if(t==45)Set(m,"rpm",f.Corte+5);
                    if(t==135&&!f.Cvt&&g<f.Marchas.Length-1)Set(m.input,"upReq",true);
                    if(t==150&&!f.Cvt&&g>0){Set(m,"gear",g);Set(m.input,"downReq",true);}
                    Call(m,"ReadInput",.01f);Call(m,"UpdateEngine",.01f);Call(m,"UpdatePops",.01f);Call(m,"AtualizarEstadoAudio");
                    int atual=(int)m.GetType().GetField("gear",B).GetValue(m);if(t==135&&!f.Cvt&&g<f.Marchas.Length-1)subiu=atual==g+1;if(t==150&&!f.Cvt&&g>0)desceu=atual==g-1;
                    if(m.engineAudio.ignicaoCortada)cortes++;m.engineAudio.RenderOffline(bloco,1);foreach(float v in bloco){finito&=float.IsFinite(v);peak=Mathf.Max(peak,Mathf.Abs(v));}
                    yield return new WaitForFixedUpdate();
                }
                bool clips=true;var sons=(AudioClip[])m.exhaust.GetType().GetField("clips",B).GetValue(m.exhaust);foreach(var clip in sons)clips&=clip!=null&&clip.samples>0;
                bool ok=subiu&&desceu&&finito&&clips&&cortes>0&&peak<.9999f&&m.exhaust.popCount>pops;if(!ok)falhas++;
                csv.AppendLine(FormattableString.Invariant($"{tipo};{athlon};{(f.Cvt?"CVT":(g+1).ToString())};{subiu};{desceu};{cortes};{m.exhaust.popCount-pops};{peak:F6};{(ok?"PASSOU":"FALHOU")}"));
            }
        }
        Time.timeScale=1;Directory.CreateDirectory("Logs/jogabilidade/audio_integracao");File.WriteAllText("Logs/jogabilidade/audio_integracao/matriz.csv",csv.ToString());File.WriteAllText("Logs/jogabilidade/audio_integracao/resumo.txt",casos+" sequências reais de entrada/motor/ponteira; "+falhas+" falhas.\nPlay Mode, seis modelos reais, MotoInput + ReadInput/UpdateEngine/UpdatePops + ExhaustFx e DSP; velocidade da roda imposta. PCM mede o sintetizador, não a saída acústica do dispositivo nem o mix de PlayOneShot.\n");SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
