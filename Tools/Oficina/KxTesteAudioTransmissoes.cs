#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEngine;

/// <summary>Casos que a mera contagem de combustões não verifica.</summary>
public static class KxTesteAudioTransmissoes
{
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly StringBuilder csv=new StringBuilder("taxa;moto;cenario;resultado;detalhe\n");static int falhas,checks;
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static void Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,B).Invoke(o,v);
    static void Check(int hz,int tipo,string c,bool ok,string obs=""){checks++;if(!ok)falhas++;csv.AppendLine(hz+";"+tipo+";"+c+";"+(ok?"PASSOU":"FALHOU")+";"+obs);}
    public static void Batch()
    {
        try
        {
            foreach(int hz in new[]{44100,48000})for(int tipo=0;tipo<MotoSomPerfis.Quantidade;tipo++)
            {
                var go=new GameObject("QA transições de áudio");go.AddComponent<Rigidbody>();var m=go.AddComponent<MotoController>();m.enabled=false;Call(m,"Awake");var a=go.AddComponent<EngineAudio>();m.engineAudio=a;var f=MotoFisica.Para(tipo);m.Configurar(f);a.PrepararRenderOffline(hz);
                Set(m,"engineOn",true);Set(m,"grounded",true);Set(m,"manual",true);Set(m,"neutral",false);Set(m,"gear",1);Set(m,"rpm",f.Corte*.5f);Set(m,"throttle",1f);Set(m,"clutch",1f);
                if(!f.Cvt)
                {
                    Call(m,"Shift",1);Call(m,"AtualizarEstadoAudio");Check(hz,tipo,"subida_embreagem_puxada",!a.ignicaoCortada);
                    Set(m,"clutch",0f);Call(m,"Shift",-1);Call(m,"AtualizarEstadoAudio");Check(hz,tipo,"reduzida_sem_corte_falso",!a.ignicaoCortada);
                    Set(m,"gear",f.Marchas.Length-1);Set(m,"shiftTimer",0f);Call(m,"Shift",1);Check(hz,tipo,"subir_ultima_nao_reinicia_troca",(float)typeof(MotoController).GetField("shiftTimer",B).GetValue(m)==0f);
                }
                a.rpm=f.Idle;a.throttle=.2f;a.carga=.5f;var bloco=new float[1024];for(int i=0;i<20;i++)a.RenderOffline(bloco,2);
                long inicio=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<50;i++)a.RenderOffline(bloco,2);long alocado=GC.GetAllocatedBytesForCurrentThread()-inicio;
                bool stereo=true;for(int i=0;i<bloco.Length;i+=2)stereo&=float.IsFinite(bloco[i])&&bloco[i]==bloco[i+1];Check(hz,tipo,"stereo_sem_alocacao_DSP",stereo&&alocado==0,"bytes="+alocado);
                for(int i=0;i<200;i++)a.QueuePop(.9f);Check(hz,tipo,"fila_limitada",a.EstalosPendentes<=4);
                int antes=a.EstalosExecutados;int proximo=(tipo+1)%MotoSomPerfis.Quantidade;a.ConfigurarMotor(MotoFisica.Para(proximo));a.RenderOffline(bloco,2);
                Check(hz,tipo,"troca_descarta_estalos_anteriores",a.EstalosPendentes==0&&a.EstalosExecutados==antes&&a.TipoMotor==proximo);
                a.master=0f;a.combustao=false;for(int i=0;i<80;i++)a.RenderOffline(bloco,2);float peak=0;foreach(float v in bloco)peak=Mathf.Max(peak,Mathf.Abs(v));Check(hz,tipo,"motor_guardado_silencia",peak<.00001f,"pico="+peak);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
        catch(Exception e){falhas++;Debug.LogException(e);csv.AppendLine(e.ToString());}
        Directory.CreateDirectory("Logs/jogabilidade/audio");File.WriteAllText("Logs/jogabilidade/audio/transmissoes_dsp.csv",csv.ToString());Debug.Log("TRANSICOES_DSP "+checks+" verificações; "+falhas+" falhas");EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
