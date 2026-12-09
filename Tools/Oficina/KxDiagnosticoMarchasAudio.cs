#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEngine;

// Banco controlado de transmissão: velocidade da roda imposta, controlador e DSP reais.
// Não substitui rodagem manual nem avaliação auditiva. Não atribui marchas fictícias à PCX.
public static class KxDiagnosticoMarchasAudio
{
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static object Call(object o,string n,params object[] v)=>o.GetType().GetMethod(n,B).Invoke(o,v);
    static float Get(object o,string n)=>(float)o.GetType().GetField(n,B).GetValue(o);
    static readonly StringBuilder csv=new StringBuilder("moto;escape;athlon;relacao;fase;segundos;rpm_inicial;rpm_final;peak;rms;max_silencio_ms;maior_salto_amostra;maior_corte_ms;resultado\n");
    static int casos,falhas;static bool verificar;
    sealed class Banco:IDisposable
    {
        public MotoController m;public EngineAudio a;public MotoFisica f;public int tipo,athlon;public string escape;public List<float> pcm=new List<float>();
        readonly float[] bloco=new float[480];readonly EstalosEscape estalos=new EstalosEscape();
        public Banco(int tipo,int athlon,string escape)
        {
            this.tipo=tipo;this.athlon=athlon;this.escape=escape;var go=new GameObject("Banco de transmissão");go.AddComponent<Rigidbody>();m=go.AddComponent<MotoController>();m.enabled=false;Call(m,"Awake");a=go.AddComponent<EngineAudio>();m.engineAudio=a;f=MotoFisica.Para(tipo);m.Configurar(f);m.AplicarMods(new MotoMods{athlon=athlon==1});a.ConfigurarEscape(escape);a.PrepararRenderOffline(48000);
            Set(m,"engineOn",true);Set(m,"neutral",false);Set(m,"grounded",true);Set(m,"manual",true);Set(m,"tEmbreagemSolta",9f);
        }
        public float Vel(float rn,int g)=>rn*f.Corte/(f.Marchas[g]*f.Primaria*f.Final)*(2f*Mathf.PI*m.wheelRadius)/60f;
        public void Estado(int g,float rn){Set(m,"gear",g);Set(m,"rpm",rn*f.Corte);Set(m,"shiftTimer",0f);Set(m,"limiterCut",false);Set(m,"limiterTimer",0f);Set(m,"clutch",0f);Set(m,"forwardSpeed",f.Cvt?0f:Vel(rn,g));}
        public void Fase(string rel,string nome,int ticks,Func<float,float> velocidade,Func<float,float> gas,float embreagem=0,bool exigirSom=true,bool limitarCorte=false)
        {
            casos++;float inicial=Get(m,"rpm"),peak=0,salto=0,ultimo=pcm.Count>0?pcm[pcm.Count-1]:0;double energia=0;int silencios=0,maxSil=0,corte=0,maxCorte=0;bool finito=true;
            for(int t=0;t<ticks;t++)
            {
                float u=ticks<2?1:t/(float)(ticks-1);Set(m,"forwardSpeed",velocidade(u));Set(m,"throttle",gas(u));Set(m,"clutch",embreagem);Call(m,"UpdateEngine",.01f);Call(m,"AtualizarEstadoAudio");
                corte=a.ignicaoCortada?corte+1:0;maxCorte=Math.Max(maxCorte,corte);float p=estalos.Passo(.01f,true,false,false,a.throttle,a.rpm/f.Corte,false,athlon==1,a.ignicaoCortada,.45f,false);if(p>0&&estalos.UltimoAthlon)a.QueuePop(p);
                a.RenderOffline(bloco,1);double e=0;
                foreach(float v in bloco){if(!float.IsFinite(v)){finito=false;pcm.Add(0);continue;}peak=Math.Max(peak,Math.Abs(v));salto=Math.Max(salto,Math.Abs(v-ultimo));ultimo=v;energia+=v*v;e+=v*v;pcm.Add(v);}
                silencios=Math.Sqrt(e/bloco.Length)<.001?silencios+1:0;maxSil=Math.Max(maxSil,silencios);finito&=float.IsFinite(a.rpm)&&a.rpm>0&&a.TipoMotor==tipo;
            }
            double rms=Math.Sqrt(energia/(ticks*bloco.Length));bool ok=finito&&peak<.9999&&(!exigirSom||rms>.003&&maxSil<25)&&(!limitarCorte||maxCorte<=10);if(!ok)falhas++;
            csv.AppendLine(FormattableString.Invariant($"{tipo};{escape};{athlon};{rel};{nome};{ticks*.01f:F2};{inicial:F1};{Get(m,"rpm"):F1};{peak:F6};{rms:F6};{maxSil*10};{salto:F6};{maxCorte*10};{(ok?"PASSOU":"FALHOU")}"));
        }
        public void Dispose(){if(escape=="original")Wav("Logs/jogabilidade/marchas/moto_"+tipo+"_athlon_"+athlon+".wav",pcm);UnityEngine.Object.DestroyImmediate(m.gameObject);}
    }
    public static void Batch()
    {
        verificar=Array.IndexOf(Environment.GetCommandLineArgs(),"-verificarMarchas")>=0;Directory.CreateDirectory("Logs/jogabilidade/marchas");
        try
        {
            for(int tipo=0;tipo<MotoSomPerfis.Quantidade;tipo++)
            {
            var escapes=new List<string>{"original"};if(Array.IndexOf(Environment.GetCommandLineArgs(),"-escapesCompletos")>=0){escapes.Add("nenhuma");foreach(var p in OficinaCatalogo.Escapes)if(p.Aceita(tipo))escapes.Add(p.id);}
            foreach(string escape in escapes)for(int athlon=0;athlon<2;athlon++)using(var b=new Banco(tipo,athlon,escape))
            {
                var m=b.m;var f=b.f;
                if(f.Cvt)
                {
                    b.Estado(0,.2f);b.Fase("CVT","saida",200,u=>u*8,u=>u);b.Fase("CVT","aceleracao",200,u=>Mathf.Lerp(8,30,u),u=>1);b.Fase("CVT","desaceleracao",180,u=>Mathf.Lerp(30,3,u),u=>0);b.Fase("CVT","retomada",160,u=>Mathf.Lerp(3,24,u),u=>.9f);
                    Set(m,"rpm",f.Corte+5);b.Fase("CVT-topo","corte_sustentado",200,u=>f.Corte/f.CvtRelacaoTopo*(2*Mathf.PI*m.wheelRadius)/60f*1.03f,u=>1,0,true,true);
                    b.Fase("CVT","sair_do_corte",120,u=>15,u=>.75f);continue;
                }
                for(int g=0;g<f.Marchas.Length;g++)
                {
                    string rel=(g+1).ToString();b.Estado(g,.32f);b.Fase(rel,"aceleracao_carga",150,u=>b.Vel(Mathf.Lerp(.32f,.90f,u),g),u=>1);
                    b.Fase(rel,"freio_motor",100,u=>b.Vel(Mathf.Lerp(.9f,.42f,u),g),u=>0);
                    b.Fase(rel,"retomada",100,u=>b.Vel(Mathf.Lerp(.42f,.8f,u),g),u=>.9f);
                    b.Fase(rel,"embreagem_puxada",100,u=>b.Vel(.5f,g),u=>1,1);
                    b.Fase(rel,"embreagem_solta",100,u=>b.Vel(.58f,g),u=>.7f);
                    Set(m,"rpm",f.Corte+5);b.Fase(rel,"corte_acoplado",150,u=>b.Vel(1.01f,g),u=>1,0,true,true);
                    b.Fase(rel,"soltar_e_reacelerar",120,u=>b.Vel(.7f,g),u=>u<.2f?0:1);
                    if(g<f.Marchas.Length-1){b.Estado(g,.85f);float v=b.Vel(.85f,g);Call(m,"Shift",1);b.Fase(rel+">"+(g+2),"subida",100,u=>v,u=>.9f,0,true);}
                    if(g>0){b.Estado(g,.45f);float v=b.Vel(.45f,g);Call(m,"Shift",-1);b.Fase(rel+">"+g,"reduzida",100,u=>v,u=>.15f,0,true);}
                }
            }
            }
        }
        catch(Exception e){falhas++;csv.AppendLine(e.ToString());UnityEngine.Debug.LogException(e);}
        File.WriteAllText("Logs/jogabilidade/marchas/matriz_"+(verificar?"depois":"antes")+".csv",csv.ToString());File.WriteAllText("Logs/jogabilidade/marchas/resumo_"+(verificar?"depois":"antes")+".txt",casos+" fases; "+falhas+" falhas.\nControlador real + DSP offline 48kHz, todas as marchas das cinco motos manuais, faixas contínuas da PCX; Athlon ligado/desligado. Velocidade de roda imposta no banco de transmissão. Não é escuta humana nem teste de rua físico.\n");EditorApplication.Exit(verificar&&falhas>0?1:0);
    }
    static void Wav(string path,List<float> pcm){using(var w=new BinaryWriter(File.Create(path))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Count*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Count*2);foreach(var v in pcm)w.Write((short)(Mathf.Clamp(v,-1,1)*32767));}}
}
#endif
