#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEngine;
public static class KxAuditarChiado
{
    public static void Batch()
    {
        string etapa=Array.IndexOf(Environment.GetCommandLineArgs(),"-depois")>=0?"depois":"antes",pasta="Logs/realismo/audio_"+etapa;Directory.CreateDirectory(pasta);var csv=new StringBuilder("moto;escape;regime;rms;hf_rms;hf_fracao;peak\n");int falhas=0;
        for(int tipo=0;tipo<6;tipo++)foreach(string escape in new[]{"original","br_cano"})foreach(bool corte in new[]{false,true})
        {
            var go=new GameObject("Isolar ruído");var a=go.AddComponent<EngineAudio>();var f=MotoFisica.Para(tipo);a.PrepararRenderOffline(48000);a.ConfigurarIdentidade(f.Nome);a.ConfigurarEscape(escape);a.idleRpm=f.Idle;a.redline=f.Corte;a.firesPerRev=f.ExplosoesPorVolta;a.cylAmp=f.CilAmp;a.combTubeSec=f.ColetorSeg;a.combMix=f.ColetorMix;a.screamAmount=f.Grito;a.intakeAmount=f.Admissao;a.lumpiness=f.Aspereza;a.rpm=f.Corte*.85f;a.throttle=1;a.carga=1;a.ignicaoCortada=corte;
            a.RenderOffline(new float[24000],1);var pcm=new float[48000];a.RenderOffline(pcm,1);double energia=0,alta=0;float lp=0,peak=0,k=1f-Mathf.Exp(-2*Mathf.PI*4000/48000);
            foreach(float v in pcm){if(!float.IsFinite(v)){falhas++;continue;}lp+=(v-lp)*k;float hp=v-lp;energia+=v*v;alta+=hp*hp;peak=Math.Max(peak,Math.Abs(v));}csv.AppendLine(FormattableString.Invariant($"{tipo};{escape};{(corte?"corte":"carga")};{Math.Sqrt(energia/pcm.Length):F7};{Math.Sqrt(alta/pcm.Length):F7};{alta/Math.Max(energia,1e-12):F7};{peak:F7}"));
            using(var w=new BinaryWriter(File.Create(pasta+"/moto_"+tipo+"_"+escape+"_"+(corte?"corte":"carga")+".wav"))){w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(36+pcm.Length*2);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);w.Write(48000);w.Write(96000);w.Write((short)2);w.Write((short)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(pcm.Length*2);foreach(float v in pcm)w.Write((short)(Mathf.Clamp(v,-1,1)*32767));}UnityEngine.Object.DestroyImmediate(go);
        }
        File.WriteAllText(pasta+"/ruido.csv",csv.ToString());EditorApplication.Exit(falhas==0?0:1);
    }
}
#endif
