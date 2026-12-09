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

/// <summary>Integração com os controladores reais e PhysX. Relata cenários controlados, não pilotagem humana.</summary>
public sealed class KxTesteGameplayOficina:MonoBehaviour
{
    const string Flag="kx_qa_gameplay_oficina";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Set(object o,string f,object v)=>o.GetType().GetField(f,B).SetValue(o,v);
    static object Call(object o,string f,params object[] a)=>o.GetType().GetMethod(f,B).Invoke(o,a);
    static object Get(object o,string f)=>o.GetType().GetField(f,B).GetValue(o);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Gameplay-Oficina";
        SessionState.SetBool(Flag,true);KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("QA gameplay da oficina").AddComponent<KxTesteGameplayOficina>();}
    readonly StringBuilder csv=new StringBuilder("moto;categoria;peca;cenario;resultado;observacao\n");
    int falhas,combos,checks;MotoController m;Rigidbody rb;SimulationMode modoAnterior;int tipo;string categoria,peca;
    void Registrar(bool ok,string cenario,string obs=""){checks++;if(!ok)falhas++;csv.AppendLine(tipo+";"+categoria+";"+peca+";"+cenario+";"+(ok?"PASSOU":"FALHOU")+";"+obs.Replace(';',',').Replace('\n',' '));}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;yield return new WaitForSeconds(.2f);
        modoAnterior=Physics.simulationMode;Physics.simulationMode=SimulationMode.Script;
        var rodar=Rodar();while(true){bool segue;object espera=null;try{segue=rodar.MoveNext();if(segue)espera=rodar.Current;}catch(Exception e){Registrar(false,"excecao",e.ToString());Debug.LogException(e);break;}if(!segue)break;yield return espera;}
        Physics.simulationMode=modoAnterior;Directory.CreateDirectory("Logs/oficina_auditoria");File.WriteAllText("Logs/oficina_auditoria/gameplay.csv",csv.ToString());File.WriteAllText("Logs/oficina_auditoria/gameplay_resumo.txt",combos+" combinações individuais; "+checks+" verificações; "+falhas+" falhas.\nPhysX e controladores reais em cenários automatizados/controlados. Não é pilotagem manual, nem teste em iPhone.\n");SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
    void Preparar()
    {
        m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;rb=m.GetComponent<Rigidbody>();rb.isKinematic=false;
        m.Tanque.Abastecer(50);m.ResetTo(Vector3.up*.05f,Quaternion.identity);Rider.Instance?.ForceRide();Entradas(0,0,0);Set(m,"forwardSpeed",0f);rb.linearVelocity=Vector3.zero;
    }
    void Entradas(float gas,float freio,float esterco,float corpo=-.5f)
    {
        foreach(var item in new[]{("Throttle",gas),("Brake",freio),("Steer",esterco),("Body",corpo),("Clutch",0f),("RearBrake",0f)})
            typeof(MotoInput).GetProperty(item.Item1).GetSetMethod(true).Invoke(m.input,new object[]{item.Item2});
    }
    void Passos(int n)
    {
        for(int i=0;i<n;i++){Call(m,"FixedUpdate");Physics.Simulate(Time.fixedDeltaTime);}
        Call(m,"Update");
    }
    bool Finito()
    {
        foreach(var t in m.leanPivot.GetComponentsInChildren<Transform>())if(!Finite(t.position)||!Finite(t.lossyScale)||!float.IsFinite(t.rotation.w))return false;
        return Finite(rb.linearVelocity)&&float.IsFinite(m.SpeedKmh);
    }
    static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
    bool Encaixes()
    {
        var montagem=m.GetComponent<MotoMontagem>();var usados=new HashSet<MotoSlot>();
        if(!MotoRodas.PneuVisivel(m,0)||!MotoRodas.PneuVisivel(m,1))return false;
        foreach(var t in m.leanPivot.GetComponentsInChildren<PecaInstalada>())if(!usados.Add(t.slot))return false;
        foreach(var s in montagem.Slots)
        {
            if(s.exibida!="original")foreach(var r in s.originais)if(r!=null&&r.enabled)return false;
            if(s.objeto==null)continue;var e=montagem.Perfil.EncaixePara(s.tipo,s.exibida);if(e==null)return false;
            var pai=MotoOficinaPerfil.Resolver(m.leanPivot,e.pai);if(pai==null)return false;var pos=pai.TransformPoint(e.posicao);var rot=pai.rotation*e.rotacao;
            if(e.articulacao==1)pos+=m.leanPivot.TransformVector(m.DeltaSuspensaoFrente);
            if(e.articulacao==2)
            {
                // O eixo fica atrás do pivô: rotação positiva em X sobe a traseira.
                float l=Mathf.Max(.1f,Mathf.Abs(m.rearContactZ-e.pivo.z));var q=Quaternion.AngleAxis(Mathf.Atan2(m.DeltaSuspensaoTras.y,l)*Mathf.Rad2Deg,m.leanPivot.right);var pivot=m.leanPivot.TransformPoint(e.pivo);pos=pivot+q*(pos-pivot);rot=q*rot;
            }
            if(Vector3.Distance(pos,s.objeto.transform.position)>.005f||Quaternion.Angle(rot,s.objeto.transform.rotation)>.5f)return false;
        }
        return Finito();
    }
    int IntersecoesPneu(MotoMontagem.Slot slot)
    {
        if(slot.objeto==null||m.wheelVisuals==null)return 0;int problemas=0;
        foreach(var f in slot.objeto.GetComponentsInChildren<MeshFilter>())
        {
            if(f.sharedMesh==null)continue;var vertices=f.sharedMesh.vertices;
            int passo=Mathf.Max(1,vertices.Length/700);
            for(int i=0;i<vertices.Length;i+=passo)
            {
                Vector3 p=f.transform.TransformPoint(vertices[i]);foreach(var w in m.wheelVisuals)
                {
                    var q=w.InverseTransformPoint(p);float r=new Vector2(q.y,q.z).magnitude;
                    // Volume de borracha (anel), não o espaço vazio dentro do aro. Margem evita falso contato da fixação.
                    if(Mathf.Abs(q.x)<.042f&&r>m.wheelRadius*.69f&&r<m.wheelRadius-.012f)problemas++;
                }
            }
        }
        return problemas;
    }
    IEnumerator Rodar()
    {
        for(tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;Preparar();var montagem=m.GetComponent<MotoMontagem>();
            var remoto=KxGame.Instance.BuildRemoteBike(tipo,out var pilotoRemoto,out var tintaRemota,out var farolRemoto);remoto.transform.position=Vector3.right*8;
            var casos=new List<(MotoSlot,string)>();foreach(var s in montagem.Slots)foreach(var v in s.variantes)casos.Add((s.tipo,v.id));
            foreach(var caso in casos)
            {
                combos++;Preparar();m.GetComponent<MotoPersonalizacao>().RestaurarTudo();m.Rabeta.Restaurar();var slot=montagem.Encontrar(caso.Item1);categoria=slot.tipo.ToString();peca=caso.Item2;
                montagem.Instalar(slot,peca);Call(m,"Update");yield return null;yield return null;
                var bytes=ConfiguracaoMoto.Capturar(m,tipo).Serializar();bool leu=ConfiguracaoMoto.TentarLer(bytes,out var recebida);if(leu)recebida.Aplicar(remoto);
                var slotRemoto=remoto.GetComponent<MotoMontagem>().Encontrar(slot.tipo);Registrar(leu&&slotRemoto!=null&&slotRemoto.instalada==peca&&((peca=="original"||peca=="nenhuma")||slotRemoto.objeto!=null),"snapshot_aplicado_na_moto_remota","Serialização e aplicação em clone remoto; transporte validado separadamente em três processos");
                Registrar(Encaixes(),"parada");int contato=IntersecoesPneu(slot);Registrar(contato==0,"volume_dos_pneus","Amostras de vértices dentro da borracha: "+contato);
                m.SetParked(false);m.LigarMotor();Entradas(.65f,0,0,-1);Passos(100);yield return null;
                Registrar(Finito()&&Encaixes(),"aceleracao");float antes=m.SpeedKmh;Entradas(0,1,0,-1);Passos(100);yield return null;
                Registrar(Finito()&&Encaixes()&&m.SpeedKmh<=antes+1,"frenagem",FormattableString.Invariant($"antes={antes:F2} depois={m.SpeedKmh:F2}"));
                foreach(float direcao in new[]{-1f,1f})
                {
                    m.ResetTo(Vector3.up*.05f,Quaternion.identity);rb.linearVelocity=Vector3.forward*12;Entradas(.2f,0,direcao,0);Passos(35);yield return null;
                    Registrar(Encaixes(),direcao<0?"curva_esquerda":"curva_direita");
                }
                foreach(float angulo in new[]{70f,120f,-30f})
                {
                    m.ResetTo(Vector3.up*.05f,Quaternion.identity);rb.linearVelocity=Vector3.zero;Set(m,"wheelie",angulo);Set(m,"wheelieVel",0f);Set(m,"lean",angulo==120?20f:0f);for(int n=0;n<8;n++)Call(m,"Update");yield return null;yield return null;
                    Registrar(Encaixes(),angulo<0?"rl":angulo>100?"grau_arrastada":"grau");
                }
                m.ResetTo(Vector3.up*.05f,Quaternion.identity);var ficha=MotoFisica.Para(tipo);float rel=ficha.Cvt?1f:ficha.Marchas[ficha.Marchas.Length-1]*ficha.Primaria*ficha.Final;
                float max=ficha.Cvt?50:ficha.Corte/60f*Mathf.PI*2*m.wheelRadius/Mathf.Max(1,rel);rb.linearVelocity=Vector3.forward*max;Set(m,"forwardSpeed",max);Call(m,"Update");yield return null;
                Registrar(Encaixes(),"velocidade_maxima_configurada",FormattableString.Invariant($"velocidade={max*3.6f:F2} km/h; estado controlado"));
                foreach(float susp in new[]{-.10f,.04f})
                {
                    Set(m,"heave",susp);Set(m,"suspArf",susp<0?-2f:2f);Call(m,"Update");yield return null;yield return null;
                    Registrar(Encaixes(),susp<0?"suspensao_comprimida":"suspensao_estendida");
                }
                Entradas(1,0,0);Set(m,"throttle",1f);Set(m,"limiterCut",false);Set(m,"rpm",ficha.Corte+5f);Passos(1);yield return null;Registrar(Encaixes()&&m.engineAudio.ignicaoCortada,"corte_de_giro");
                m.ResetTo(new Vector3(0,.05f,-3),Quaternion.identity);Entradas(0,0,0);rb.linearVelocity=Vector3.forward*12;
                var detector=m.GetComponent<ContatoQAOficina>()??m.gameObject.AddComponent<ContatoQAOficina>();detector.contato=false;
                var parede=GameObject.CreatePrimitive(PrimitiveType.Cube);parede.name="Parede de QA";parede.transform.position=new Vector3(0,1,0);parede.transform.localScale=new Vector3(4,2,.25f);Physics.SyncTransforms();Passos(45);yield return null;
                Registrar(detector.contato&&Encaixes(),"colisao_physx");Destroy(parede);
                m.ResetTo(Vector3.up*.05f,Quaternion.identity);Call(m,"Crash",true);Call(m,"Update");yield return null;Registrar(m.Fallen&&Encaixes(),"queda");
                m.ResetTo(Vector3.up*.05f,Quaternion.identity);Rider.Instance?.ForceRide();Call(m,"Update");yield return null;Registrar(!m.Fallen&&Encaixes()&&slot.instalada==peca,"recuperacao_respawn");
                var extra=Rider.CreateRemote(m.leanPivot,m);if(extra!=null){extra.SetPillion(m);yield return null;yield return null;Registrar(extra.IsPillion&&Encaixes(),"piloto_e_garupa");Destroy(extra.gameObject);}else Registrar(false,"piloto_e_garupa","Personagem não carregado");
                var garagem=new Locais.Local{tipo=Locais.Tipo.Garagem,porta=m.transform.position,centro=m.transform.position,dentro=m.transform.position+Vector3.forward,saida=m.transform.position};
                rb.linearVelocity=Vector3.zero;Set(m,"forwardSpeed",0f);string erro=KxGame.Instance.GuardarMoto(garagem);bool guardou=erro==null&&m.Guardada;
                erro=KxGame.Instance.PuxarMoto(garagem,tipo);yield return null;Registrar(guardou&&erro==null&&!m.Guardada&&slot.instalada==peca,"guardar_e_puxar",erro??"");
                montagem.GravarAgora();m.GetComponent<MotoPersonalizacao>().GravarAgora();
            }
            if(tintaRemota!=null)Destroy(tintaRemota);if(farolRemoto!=null)Destroy(farolRemoto);Destroy(remoto.gameObject);if(pilotoRemoto!=null)Destroy(pilotoRemoto.gameObject);
        }
    }
}
public sealed class ContatoQAOficina:MonoBehaviour
{
    public bool contato;void OnCollisionEnter(Collision c){if(c.collider.name=="Parede de QA")contato=true;}
}
#endif
