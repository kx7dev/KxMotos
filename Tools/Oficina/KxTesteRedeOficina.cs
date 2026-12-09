#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
#endif

/// <summary>Harness de integração local. Somente editor/build de desenvolvimento; não integra o release.</summary>
public class KxTesteRedeOficina:MonoBehaviour
{
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static bool Ativo=>Array.IndexOf(Environment.GetCommandLineArgs(),"-testeOficinaRede")>=0;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Antes(){if(Ativo){KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;}}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Depois(){if(Ativo)new GameObject("Teste de rede da oficina").AddComponent<KxTesteRedeOficina>();}
#if UNITY_EDITOR
    public static void Build()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Modular-Rede";
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/SampleScene.unity"},locationPathName="build/RedeTeste/KxMotos.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
        EditorApplication.Exit(report.summary.result==BuildResult.Succeeded?0:1);
    }
#endif
    readonly StringBuilder resultado=new StringBuilder();string pasta,modo;bool host,tardio,concluido;float comeco;int testes;
    MotoController local;KxOnline online;
    void Check(bool ok,string nome){if(!ok)throw new Exception(nome);resultado.AppendLine("OK "+nome);testes++;Debug.Log("[REDE-TESTE] "+nome);}
    IEnumerator Start()
    {
        host=Array.IndexOf(Environment.GetCommandLineArgs(),"-hostOficina")>=0;tardio=Array.IndexOf(Environment.GetCommandLineArgs(),"-tardioOficina")>=0;modo=host?"host":tardio?"tardio":"cliente";
        pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"../../Logs/oficina_modular/rede"));Directory.CreateDirectory(pasta);comeco=Time.realtimeSinceStartup;
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;yield return null;
        var tarefa=Rodar();while(true){object espera=null;bool continua;try{continua=tarefa.MoveNext();if(continua)espera=tarefa.Current;}catch(Exception e){Terminar(false,e.ToString());yield break;}if(!continua)break;yield return espera;}
        Terminar(true,"");
    }
    void PrepararLocal(int tipo)
    {
        typeof(KxGame).GetMethod("MontarMoto",B).Invoke(KxGame.Instance,new object[]{tipo});local=KxGame.Instance.LocalMoto;
        local.enabled=false;local.input.enabled=false;local.GetComponent<Rigidbody>().isKinematic=true;local.ResetTo(new Vector3(host?0:3,0.1f,0),Quaternion.identity);local.DesligarMotor();local.Tanque.litros=host?4.25f:3.5f;
        var p=local.GetComponent<MotoPersonalizacao>();p.RestaurarTudo();var montagem=local.GetComponent<MotoMontagem>();var escape=montagem.Encontrar(MotoSlot.Escape);montagem.Instalar(escape,host?"br_curto":"br_coyote");
        var bolha=montagem.Encontrar(MotoSlot.Bolha);if(bolha!=null)montagem.Instalar(bolha,"nenhuma");
        var rabeta=montagem.Encontrar(MotoSlot.Rabeta);if(rabeta!=null)montagem.Instalar(rabeta,"compacta");
        Pintar(local,host?new Color32(15,210,65,255):new Color32(24,125,230,255));
        var a=local.ajusteRemap.Copia();a.mapaTorque[11]=host?13:9;a.mapaAvanco[18]=-3;a.afrDelta=-.4f;a.respostaGas=1.3f;a.pressaoTurbo=.6f;a.largadaRpm=.6f;local.ajusteRemap=a;local.AplicarMods(new MotoMods{remap=2,turbo=1,athlon=true,propsBangs=true});
    }
    static void Pintar(MotoController m,Color32 c){var p=m.GetComponent<MotoPersonalizacao>();var peca=p.Pecas.Find(x=>!x.escape&&!x.placa);p.Pintar(peca,c,1);}
    bool Prazo()=>Time.realtimeSinceStartup-comeco<120f;
    IEnumerator Rodar()
    {
        PrepararLocal(host?0:4);yield return null;online=KxOnline.Instance;Check(online.TesteIniciarLocal(host,24191),"Transporte local iniciado em processo "+modo);
        if(host)
        {
            MotoController amigo=null;while(Prazo()){amigo=online.TesteRemotos().Find(m=>m.GetComponent<MotoMontagem>()?.Tipo==4&&m.ajusteRemap.mapaTorque!=null&&m.ajusteRemap.mapaTorque[11]==9);if(amigo!=null)break;yield return null;}
            Check(amigo!=null,"Host recebe configuração completa do cliente");Conferir(amigo,"br_coyote",9,new Color32(24,125,230,255));
            yield return new WaitForSeconds(3f);
            local.GetComponent<MotoMontagem>().Instalar(local.GetComponent<MotoMontagem>().Encontrar(MotoSlot.Escape),"br_coyote");Pintar(local,new Color32(220,35,145,255));var a=local.ajusteRemap.Copia();a.mapaTorque[11]=17;local.ajusteRemap=a;local.AplicarMods(local.mods);
            while(Prazo()&&online.PlayerCount<3)yield return null;Check(online.PlayerCount==3,"Host e dois clientes simultâneos");yield return new WaitForSeconds(3f);
            PrepararLocal(2);yield return new WaitForSeconds(.5f);
            while(Prazo()&&online.PlayerCount!=2)yield return null;Check(online.PlayerCount==2,"Host remove cliente desconectado");
            while(Prazo()&&online.PlayerCount!=3)yield return null;Check(online.PlayerCount==3,"Host aceita reconexão");yield return new WaitForSeconds(5f);
        }
        else
        {
            MotoController dono=null;while(Prazo()){dono=online.TesteRemotos().Find(m=>m.GetComponent<MotoMontagem>()?.Tipo==0&&m.ajusteRemap.mapaTorque!=null&&m.ajusteRemap.mapaTorque[11]==(tardio?17:13));if(dono!=null)break;yield return null;}
            Check(dono!=null,tardio?"Entrada tardia recebe snapshot atual do host":"Cliente recebe snapshot inicial do host");Conferir(dono,tardio?"br_coyote":"br_curto",tardio?17:13,tardio?new Color32(220,35,145,255):new Color32(15,210,65,255));
            if(!tardio)
            {
                while(Prazo()&&dono.ajusteRemap.mapaTorque[11]!=17)yield return null;Conferir(dono,"br_coyote",17,new Color32(220,35,145,255));Check(dono.ajusteRemap.mapaTorque[11]==17,"Alteração ao vivo chega ao cliente");
                while(Prazo()&&online.PlayerCount<3)yield return null;Check(online.PlayerCount==3,"Cliente vê entrada do terceiro jogador");
            }
            else
            {
                MotoController outro=null;while(Prazo()){outro=online.TesteRemotos().Find(m=>m.GetComponent<MotoMontagem>()?.Tipo==4&&m.ajusteRemap.mapaTorque!=null&&m.ajusteRemap.mapaTorque[11]==9);if(outro!=null)break;yield return null;}
                Check(outro!=null,"Entrada tardia recebe configuração do outro cliente pelo host");Conferir(outro,"br_coyote",9,new Color32(24,125,230,255));
            }
            MotoController nova=null;while(Prazo()){nova=online.TesteRemotos().Find(m=>m.GetComponent<MotoMontagem>()?.Tipo==2&&m.ajusteRemap.mapaTorque?[11]==13);if(nova!=null)break;yield return null;}
            Check(nova!=null,"Troca de moto reconstrói remoto PCX");Conferir(nova,"br_curto",13,new Color32(15,210,65,255));
            if(tardio)
            {
                online.Leave();yield return new WaitForSeconds(3f);Check(online.TesteRemotos().Count==0,"Saída descarrega objetos remotos");
                Check(online.TesteIniciarLocal(false,24191),"Reconexão inicia novo transporte");nova=null;
                while(Prazo()){nova=online.TesteRemotos().Find(m=>m.GetComponent<MotoMontagem>()?.Tipo==2&&m.ajusteRemap.mapaTorque?[11]==13);if(nova!=null)break;yield return null;}
                Check(nova!=null,"Reconexão recupera snapshot atual");Conferir(nova,"br_curto",13,new Color32(15,210,65,255));yield return new WaitForSeconds(2f);
            }
            else yield return new WaitForSeconds(16f);
        }
    }
    void Conferir(MotoController remoto,string escape,int torque,Color32 cor)
    {
        var montagem=remoto.GetComponent<MotoMontagem>();Check(montagem.Encontrar(MotoSlot.Escape).instalada==escape,"Variante remota "+escape);
        Check(remoto.engineAudio.TipoMotor==montagem.Tipo&&remoto.engineAudio.PerfilEscape==escape,"Identidade do motor e timbre do escape sincronizados");
        Check(remoto.ajusteRemap.mapaTorque[11]==torque&&remoto.ajusteRemap.mapaAvanco[18]==-3,"Mapas de torque e avanço sincronizados");
        Check(Mathf.Abs(remoto.ajusteRemap.afrDelta+.4f)<.001f&&Mathf.Abs(remoto.ajusteRemap.PressaoTurbo-.6f)<.001f,"Mistura e pressão sincronizadas");
        Check(remoto.GetComponent<MotoPersonalizacao>().CapturarCores().Exists(c=>c.cor.r==cor.r&&c.cor.g==cor.g&&c.cor.b==cor.b&&c.acabamento==1),"Cor individual e acabamento sincronizados");
        var bolha=montagem.Encontrar(MotoSlot.Bolha);if(bolha!=null)Check(bolha.instalada=="nenhuma","Bolha removida sincronizada");
        var rabeta=montagem.Encontrar(MotoSlot.Rabeta);if(rabeta!=null)Check(rabeta.instalada=="compacta","Rabeta substituída sincronizada");
        Check(remoto.Tanque!=null&&Mathf.Abs(remoto.Tanque.litros-(montagem.Tipo==0||montagem.Tipo==2?4.25f:3.5f))<.01f,"Combustível remoto sincronizado");
    }
    void Terminar(bool ok,string erro)
    {
        if(concluido)return;concluido=true;resultado.AppendLine(erro);resultado.AppendLine("RESULTADO: "+testes+" verificações; "+(ok?"PASSOU":"FALHOU"));File.WriteAllText(Path.Combine(pasta,modo+".txt"),resultado.ToString());Application.Quit(ok?0:1);
    }
}
#endif
