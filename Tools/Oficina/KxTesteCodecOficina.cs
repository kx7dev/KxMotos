#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using KxMotos;
using UnityEditor;

public static class KxTesteCodecOficina
{
    public static void Batch()
    {
        var log=new StringBuilder();int ok=0,fail=0;
        void Check(bool valor,string n){log.AppendLine((valor?"OK ":"FALHOU ")+n);if(valor)ok++;else fail++;}
        var cfg=new ConfiguracaoMoto{tipo=5,remap=RemapAjuste.Unpack(0)};var bytes=cfg.Serializar();
        Check(ConfiguracaoMoto.TentarLer(bytes,out _),"Snapshot mínimo válido");
        bool todos=true;for(int i=0;i<bytes.Length;i++){var curto=new byte[i];Array.Copy(bytes,curto,i);todos&=!ConfiguracaoMoto.TentarLer(curto,out _);}Check(todos,"Todas as truncagens rejeitadas");
        foreach(int pos in new[]{0,1,2,3}){var b=(byte[])bytes.Clone();b[pos]=255;Check(!ConfiguracaoMoto.TentarLer(b,out _),"Campo inválido rejeitado "+pos);}
        var nan=(byte[])bytes.Clone();Array.Copy(BitConverter.GetBytes(float.NaN),0,nan,8,4);Check(!ConfiguracaoMoto.TentarLer(nan,out _),"NaN rejeitado");
        var extra=new byte[bytes.Length+1];Array.Copy(bytes,extra,bytes.Length);Check(!ConfiguracaoMoto.TentarLer(extra,out _),"Dados excedentes rejeitados");
        cfg.montagens.Add(new MotoMontagem.Montagem{slot=0,variante="br_curto"});cfg.montagens.Add(new MotoMontagem.Montagem{slot=0,variante="original"});Check(!ConfiguracaoMoto.TentarLer(cfg.Serializar(),out _),"Slot duplicado rejeitado");cfg.montagens.Clear();
        cfg.cores.Add(new ConfiguracaoMoto.CorPeca{chave=1});cfg.cores.Add(new ConfiguracaoMoto.CorPeca{chave=1});Check(!ConfiguracaoMoto.TentarLer(cfg.Serializar(),out _),"Cor duplicada rejeitada");cfg.cores.Clear();
        Check(!ConfiguracaoMoto.TentarLer(new byte[ConfiguracaoMoto.MaxBytes+1],out _),"Limite de bytes respeitado");
        log.AppendLine("RESULTADO: "+ok+" passaram; "+fail+" falharam.");Directory.CreateDirectory("Logs/oficina_auditoria");File.WriteAllText("Logs/oficina_auditoria/codec.txt",log.ToString());EditorApplication.Exit(fail==0?0:1);
    }
}
#endif
