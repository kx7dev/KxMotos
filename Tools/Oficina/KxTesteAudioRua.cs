#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEngine;

/// <summary>Render PCM offline da síntese efetivamente utilizada no jogo; sem gravações de terceiros.</summary>
public static class KxTesteAudioRua
{
    static int Taxa=48000;
    public static void Batch()
    {
        var args=Environment.GetCommandLineArgs();int k=Array.IndexOf(args,"-taxaAudio");if(k>=0&&k+1<args.Length)Taxa=int.Parse(args[k+1]);
        try{int falhas=Rodar();EditorApplication.Exit(falhas==0?0:1);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static int Rodar()
    {
        string pasta="Logs/oficina_auditoria/audio_"+Taxa;Directory.CreateDirectory(pasta);var csv=new StringBuilder("moto;escape;cilindros;eventos_3000rpm;esperado;peak;rms;dc;nao_finitos;resultado\n");int falhas=0,combos=0;
        for(int tipo=0;tipo<MotoSomPerfis.Quantidade;tipo++)
        {
            var ids=new System.Collections.Generic.List<string>{"original","nenhuma"};foreach(var p in OficinaCatalogo.Escapes)if(p.Aceita(tipo))ids.Add(p.id);
            foreach(string id in ids)
            {
                combos++;var go=new GameObject("Render de áudio");var a=go.AddComponent<EngineAudio>();var f=MotoFisica.Para(tipo);
                a.PrepararRenderOffline(Taxa);a.ConfigurarIdentidade(f.Nome);a.ConfigurarEscape(id);a.idleRpm=f.Idle;a.redline=f.Corte;a.firesPerRev=f.ExplosoesPorVolta;a.cylAmp=f.CilAmp;a.combTubeSec=f.ColetorSeg;a.combMix=f.ColetorMix;a.screamAmount=f.Grito;a.intakeAmount=f.Admissao;a.lumpiness=f.Aspereza;
                a.rpm=3000;a.throttle=.5f;a.RenderOffline(new float[Taxa/2],1);int antes=a.EventosGerados;a.RenderOffline(new float[Taxa],1);int eventos=a.EventosGerados-antes;int esperado=Mathf.RoundToInt(3000/60f*f.ExplosoesPorVolta);
                var pcm=new float[Taxa*4];var bloco=new float[Taxa/100];int deslocamento=0;
                while(deslocamento<pcm.Length)
                {
                    float t=(float)deslocamento/Taxa;
                    a.combustao=t>=.15f;a.master=t<.15f?0f:1f;a.ignicaoCortada=t>2.35f&&t<2.75f&&((int)(t*28)%2==0);
                    a.rpm=t<.5f?f.Idle:t<2.4f?Mathf.Lerp(f.Idle,f.Corte,(t-.5f)/1.9f):t<3.3f?Mathf.Lerp(f.Corte,f.Idle,(t-2.4f)/.9f):f.Corte*.7f;
                    a.throttle=t<.5f?.03f:t<2.4f?.85f:t<3.3f?0f:.75f;a.carga=t<1f?.2f:1f;a.RenderOffline(bloco,1);Array.Copy(bloco,0,pcm,deslocamento,bloco.Length);deslocamento+=bloco.Length;
                }
                float peak=0;double energia=0,media=0;int invalidos=0;
                foreach(float v in pcm){if(!float.IsFinite(v)){invalidos++;continue;}peak=Mathf.Max(peak,Mathf.Abs(v));energia+=v*v;media+=v;}
                double rms=Math.Sqrt(energia/pcm.Length),dc=media/pcm.Length;bool ok=eventos>=esperado-1&&eventos<=esperado+1&&a.TipoMotor==tipo&&invalidos==0&&peak<.9999f&&rms>.002&&Math.Abs(dc)<.025;
                if(!ok)falhas++;csv.AppendLine(FormattableString.Invariant($"{tipo};{id};{MotoSomPerfis.Para(tipo).cilindros};{eventos};{esperado};{peak:F6};{rms:F6};{dc:F6};{invalidos};{(ok?"DSP_OK":"FALHOU")}"));
                Wav(Path.Combine(pasta,"moto_"+tipo+"_"+id+".wav"),pcm);UnityEngine.Object.DestroyImmediate(go);
            }
        }
        File.WriteAllText(Path.Combine(pasta,"matriz_audio.csv"),csv.ToString());File.WriteAllText(Path.Combine(pasta,"resumo.txt"),combos+" perfis moto/escape renderizados; "+falhas+" falhas.\nSíntese autoral; análise de sinal/cadência, não escuta humana ou equivalência acústica medida em fábrica.\n");return falhas;
    }
    static void Wav(string path,float[] pcm)
    {
        using(var w=new BinaryWriter(File.Create(path))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(Taxa);w.Write(Taxa*2);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length*2);foreach(float v in pcm)w.Write((short)Mathf.RoundToInt(Mathf.Clamp(float.IsFinite(v)?v:0,-1,1)*32767));}
    }
}
#endif
