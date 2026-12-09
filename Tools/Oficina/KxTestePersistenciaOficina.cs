#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEngine;

/// <summary>Dois processos reais: um grava e encerra; o seguinte recarrega os seis modelos.</summary>
public sealed class KxTestePersistenciaOficina:MonoBehaviour
{
    static bool Ativo=>Array.IndexOf(Environment.GetCommandLineArgs(),"-persistenciaOficina")>=0;
    static bool Leitura=>Array.IndexOf(Environment.GetCommandLineArgs(),"-lerOficina")>=0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Antes(){if(Ativo){KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;}}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Depois(){if(Ativo)new GameObject("Persistência entre processos").AddComponent<KxTestePersistenciaOficina>();}
    StringBuilder log=new StringBuilder();int testes;bool falhou;
    void Check(bool v,string nome){testes++;log.AppendLine((v?"OK ":"FALHOU ")+nome);falhou|=!v;}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        for(int tipo=0;tipo<6;tipo++)
        {
            typeof(KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;
            var montagem=m.GetComponent<MotoMontagem>();var cor=m.GetComponent<MotoPersonalizacao>();
            if(!Leitura)
            {
                cor.RestaurarTudo();montagem.Instalar(montagem.Encontrar(MotoSlot.Escape),"br_coyote");var p=cor.Pecas.Find(x=>!x.escape&&!x.placa);cor.Pintar(p,new Color32((byte)(30+tipo),170,90,255),1);
                var a=m.ajusteRemap.Copia();a.mapaTorque[10]=tipo+5;a.mapaAvanco[17]=-2;a.afrDelta=-.3f;RemapAjuste.Salvar(tipo,a);MotoMods.Salvar(tipo,new MotoMods{athlon=true,remap=2});
                montagem.GravarAgora();cor.GravarAgora();Check(true,"Grava moto "+tipo);
            }
            else
            {
                Check(montagem.Encontrar(MotoSlot.Escape).instalada=="br_coyote","Escape após reiniciar "+tipo);
                Check(cor.CapturarCores().Exists(c=>c.cor.r==30+tipo&&c.cor.g==170&&c.acabamento==1),"Pintura após reiniciar "+tipo);
                Check(m.ajusteRemap.mapaTorque[10]==tipo+5&&m.ajusteRemap.mapaAvanco[17]==-2,"Mapas após reiniciar "+tipo);
                Check(m.mods.athlon&&m.mods.remap==2,"Módulo após reiniciar "+tipo);
                Check(m.engineAudio.TipoMotor==tipo&&m.engineAudio.PerfilEscape=="br_coyote","Áudio após reiniciar "+tipo);
            }
        }
        var pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Logs/oficina_auditoria"));Directory.CreateDirectory(pasta);log.AppendLine("RESULTADO: "+testes+" verificações; "+(falhou?"FALHOU":"PASSOU"));File.WriteAllText(Path.Combine(pasta,Leitura?"persistencia_leitura.txt":"persistencia_gravacao.txt"),log.ToString());Application.Quit(falhou?1:0);
    }
}
#endif
