#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Diagnostics;
using KxMotos;
using UnityEditor;
using UnityEngine;

public static class KxDiagnosticoAudio
{
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static object Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,B).Invoke(o,v);
    public static void Batch()
    {
        int falhas=0,casos=0;var csv=new StringBuilder("moto;athlon;cortes;peak;rms_retomada;nao_finitos;pendentes;cpu_ms_9s;resultado\n");Directory.CreateDirectory("Logs/jogabilidade/audio");
        try
        {
            for(int tipo=0;tipo<MotoSomPerfis.Quantidade;tipo++)for(int athlon=0;athlon<2;athlon++)
            {
                casos++;var go=new GameObject("Teste de transições");go.AddComponent<Rigidbody>();var m=go.AddComponent<MotoController>();m.enabled=false;Call(m,"Awake");var a=go.AddComponent<EngineAudio>();m.engineAudio=a;var f=MotoFisica.Para(tipo);m.Configurar(f);a.PrepararRenderOffline(48000);m.AplicarMods(new MotoMods{athlon=athlon==1});
                Set(m,"engineOn",true);Set(m,"neutral",true);Set(m,"grounded",true);Set(m,"clutch",1f);
                var estalos=new EstalosEscape();var pcm=new float[48000*9];var bloco=new float[480];int cortes=0,invalidos=0;float pico=0;double energiaRetomada=0;int nRetomada=0;var tempo=Stopwatch.StartNew();
                for(int tick=0;tick<900;tick++)
                {
                    float t=tick*.01f;float gas=t<.6f?.03f:t<1.5f?(t-.6f)/.9f:t<3.8f?1f:t<4f?0:t<6.3f?.9f:t<7.1f?((tick/9)%2==0?1f:0f):1f;
                    Set(m,"throttle",gas);if(tick==150||tick==710)Set(m,"rpm",f.Corte+5f);Call(m,"UpdateEngine",.01f);Call(m,"AtualizarEstadoAudio");
                    if(a.ignicaoCortada)cortes++;float pop=estalos.Passo(.01f,true,false,false,gas,a.rpm/f.Corte,false,athlon==1,a.ignicaoCortada,.45f,false);if(pop>0&&estalos.UltimoAthlon)a.QueuePop(pop);
                    a.RenderOffline(bloco,1);for(int i=0;i<bloco.Length;i++){float v=bloco[i];if(!float.IsFinite(v))invalidos++;else {pico=Mathf.Max(pico,Mathf.Abs(v));if(t>=4.15f&&t<5.3f){energiaRetomada+=v*v;nRetomada++;}}pcm[tick*bloco.Length+i]=float.IsFinite(v)?v:0;}
                }
                tempo.Stop();double rms=Math.Sqrt(energiaRetomada/Math.Max(1,nRetomada));
                for(int i=0;i<200;i++)a.QueuePop(.95f);bool limitada=a.EstalosPendentes<=4;for(int i=0;i<60;i++)a.RenderOffline(bloco,1);bool drenou=a.EstalosPendentes==0;
                Set(m,"limiterCut",true);Set(m,"throttle",.8f);var estado=new MotoNet();m.WriteNet(ref estado);bool rede=Mathf.Abs(estado.throttle-.8f)<.0001f&&(estado.flags&128)!=0;
                m.SetGuardada(true);for(int i=0;i<30;i++)a.RenderOffline(bloco,1);double silencio=0;foreach(var v in bloco)silencio+=v*v;bool guardou=a.master==0&&Math.Sqrt(silencio/bloco.Length)<.0001;m.SetGuardada(false);m.DesligarMotor();bool desligou=!a.combustao;bool ligou=m.LigarMotor()&&a.combustao;
                bool ok=cortes>0&&invalidos==0&&pico<.9999f&&rms>.003&&limitada&&drenou&&rede&&guardou&&desligou&&ligou;if(!ok)falhas++;
                csv.AppendLine(FormattableString.Invariant($"{tipo};{athlon};{cortes};{pico:F6};{rms:F6};{invalidos};{a.EstalosPendentes};{tempo.Elapsed.TotalMilliseconds:F3};{(ok?"PASSOU":"FALHOU")}"));Wav("Logs/jogabilidade/audio/moto_"+tipo+"_athlon_"+athlon+".wav",pcm);UnityEngine.Object.DestroyImmediate(go);
            }
        }
        catch(Exception e){falhas++;UnityEngine.Debug.LogException(e);csv.AppendLine(e.ToString());}
        File.WriteAllText("Logs/jogabilidade/audio/transicoes.csv",csv.ToString());File.WriteAllText("Logs/jogabilidade/audio/resumo.txt",casos+" cenários motor/corte/retomada; "+falhas+" falhas.\nDSP offline de 48 kHz, controlador real, Athlon desligado/ligado, limite da fila e borboleta da rede. Não é escuta humana nem execução no iPhone.\n");EditorApplication.Exit(falhas==0?0:1);
    }
    static void Wav(string path,float[] pcm){using(var w=new BinaryWriter(File.Create(path))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length*2);foreach(var v in pcm)w.Write((short)(Mathf.Clamp(v,-1,1)*32767));}}
}
#endif
