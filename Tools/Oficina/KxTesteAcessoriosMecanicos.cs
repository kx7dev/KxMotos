#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class KxTesteAcessoriosMecanicos : MonoBehaviour
{
    const string Flag="kx_acessorios_mecanicos";
    const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance;
    readonly StringBuilder csv=new StringBuilder("moto;teste;resultado;observacao\n");
    int tipo,checks,falhas,pares;
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Acessorios-Codex";
        KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Testar acessórios e mecânica").AddComponent<KxTesteAcessoriosMecanicos>();}
    static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    void Check(bool ok,string teste,string obs="")
    {
        checks++;if(!ok)falhas++;csv.AppendLine(tipo+";"+teste+";"+(ok?"PASSOU":"FALHOU")+";"+obs.Replace(';',',').Replace('\n',' '));
    }
    IEnumerator Start()
    {
        float prazo=Time.realtimeSinceStartup+180f;
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null){if(Time.realtimeSinceStartup>prazo){EditorApplication.Exit(2);yield break;}yield return null;}
        var passos=Rodar();
        while(true){bool continua;object espera=null;try{continua=passos.MoveNext();if(continua)espera=passos.Current;}catch(Exception e){Check(false,"excecao",e.ToString());Debug.LogException(e);break;}if(!continua)break;yield return espera;}
        Directory.CreateDirectory("Logs/mecanica");File.WriteAllText("Logs/mecanica/acessorios.csv",csv.ToString());
        File.WriteAllText("Logs/mecanica/acessorios_resumo.txt",checks+" verificações; "+pares+" pares de alternativas montados; "+falhas+" falhas.\nPares cobrem categorias e ordem de montagem, não certificam por si só toda interseção geométrica.\n");
        SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
    static bool TodosOcultos(MotoMontagem.Slot s){if(s==null)return true;foreach(var r in s.originais)if(r!=null&&r.enabled)return false;return s.objeto==null||!s.objeto.activeInHierarchy;}
    static bool TodosVisiveis(MotoMontagem.Slot s){if(s==null)return true;foreach(var r in s.originais)if(r!=null&&!r.enabled)return false;return true;}
    static bool Estrutura(MotoController m,MotoMontagem mont)
    {
        var usados=new HashSet<MotoSlot>();
        foreach(var p in m.leanPivot.GetComponentsInChildren<PecaInstalada>())if(!usados.Add(p.slot))return false;
        foreach(var s in mont.Slots)
        {
            if(s.suprimida&&!TodosOcultos(s))return false;
            if(s.exibida!="original")foreach(var r in s.originais)if(r!=null&&r.enabled)return false;
            if(s.exibida!="original"&&s.exibida!="nenhuma"&&s.objeto==null)return false;
        }
        foreach(var t in m.leanPivot.GetComponentsInChildren<Transform>())
            if(!float.IsFinite(t.position.x)||!float.IsFinite(t.position.y)||!float.IsFinite(t.position.z)||!float.IsFinite(t.rotation.w))return false;
        return true;
    }
    IEnumerator Rodar()
    {
        for(tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;var m=KxGame.Instance.LocalMoto;
            m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);
            var mont=m.GetComponent<MotoMontagem>();m.GetComponent<MotoPersonalizacao>().RestaurarTudo();
            var frente=mont.Encontrar(MotoSlot.Frente);var bolha=mont.Encontrar(MotoSlot.Bolha);var espelhos=mont.Encontrar(MotoSlot.Retrovisores);
            Check(frente!=null,"frente_cadastrada");
            mont.Instalar(frente,"nenhuma");yield return null;
            Check(TodosOcultos(frente),"frente_removida");
            Check(TodosOcultos(bolha),"bolha_sem_suporte_oculta");
            if(mont.Perfil.retrovisoresOriginaisDependemFrente)Check(TodosOcultos(espelhos),"espelhos_de_carenagem_sem_suporte_ocultos");
            Check(bolha==null||bolha.instalada=="original","escolha_bolha_preservada");
            Check(espelhos==null||espelhos.instalada=="original","escolha_espelhos_preservada");
            mont.Instalar(frente,"original");yield return null;
            Check(TodosVisiveis(bolha)&&TodosVisiveis(espelhos),"restaurar_frente_restaura_acessorios");
            mont.Prever(frente,"nenhuma");Check(TodosOcultos(bolha),"previa_remove_dependencias");
            mont.CancelarPrevia();Check(frente.exibida=="original"&&TodosVisiveis(bolha),"cancelar_previa_restaura_dependencias");
            if(bolha!=null&&bolha.variantes.Count>2)
            {
                string id=bolha.variantes[2].id;mont.Instalar(bolha,id);mont.Instalar(frente,"nenhuma");
                Check(TodosOcultos(bolha)&&bolha.instalada==id,"bolha_alternativa_oculta_sem_perder_escolha");
                mont.Instalar(frente,"original");Check(bolha.objeto!=null&&bolha.objeto.activeInHierarchy,"bolha_alternativa_reaparece");
            }
            mont.RestaurarTudo();
            int cabos=m.leanPivot.GetComponentsInChildren<CaboFlexivel>(true).Length;MotoDirecao.Aplicar(m,tipo);
            Check(m.leanPivot.GetComponentsInChildren<CaboFlexivel>(true).Length==cabos,"direcao_idempotente");
            foreach(var cabo in m.leanPivot.GetComponentsInChildren<CaboFlexivel>(true))
            {
                var origem=cabo.transform.parent.GetComponent<MeshRenderer>();var pele=cabo.GetComponent<SkinnedMeshRenderer>();
                var bloco=new MaterialPropertyBlock();bloco.SetColor("_BaseColor",Color.magenta);origem.SetPropertyBlock(bloco,0);
                Call(cabo,"LateUpdate");bloco.Clear();pele.GetPropertyBlock(bloco,0);
                Check(bloco.GetColor("_BaseColor")==Color.magenta,"pintura_do_cabo_flexivel");origem.SetPropertyBlock(null,0);
            }
            // A PCX tem uma unidade motriz oscilante em lugar de uma balança convencional.
            Check(tipo==2||m.BalancaTras!=null,"balanca_presente",m.BalancaTras==null?"ausente":"presente");
            if(m.BalancaTras!=null)
            {
                Set(m,"heave",0f);Call(m,"Update");var baseCubo=m.BalancaTras.InverseTransformPoint(m.wheelVisuals[1].position);
                foreach(float heave in new[]{-.10f,.04f,0f})
                {
                    Set(m,"heave",heave);Call(m,"Update");
                    Check(Vector3.Distance(baseCubo,m.BalancaTras.InverseTransformPoint(m.wheelVisuals[1].position))<.001f,"cubo_no_arco_da_balanca",heave.ToString("F3"));
                }
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-semPares")>=0)continue;
            for(int a=0;a<mont.Slots.Count;a++)for(int b=a+1;b<mont.Slots.Count;b++)
            foreach(var va in mont.Slots[a].variantes)foreach(var vb in mont.Slots[b].variantes)
            foreach(bool inversa in new[]{false,true})
            {
                mont.RestaurarTudo();var sa=mont.Slots[inversa?b:a];var sb=mont.Slots[inversa?a:b];string ia=inversa?vb.id:va.id,ib=inversa?va.id:vb.id;
                if(!mont.Compativel(sa,ia))continue;mont.Instalar(sa,ia);
                if(!mont.Compativel(sb,ib))continue;mont.Instalar(sb,ib);pares++;
                Check(sa.instalada==ia&&sb.instalada==ib&&Estrutura(m,mont),"par_"+sa.tipo+"_"+ia+"__"+sb.tipo+"_"+ib);
                if(pares%24==0)yield return null;
            }
            mont.RestaurarTudo();
            Directory.CreateDirectory("Logs/mecanica");File.WriteAllText("Logs/mecanica/acessorios_parcial_"+tipo+".csv",csv.ToString());
            Debug.Log("[MECANICA] Moto "+tipo+" concluída; "+pares+" pares acumulados; "+falhas+" falhas.");
        }
    }
}
#endif
