#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Copiar para Assets somente num projeto isolado. Usa preferências próprias de validação.</summary>
[DefaultExecutionOrder(1000)]
public class KxConferenciaRuaLocal : MonoBehaviour
{
    const string Flag="kx_conferencia_rua";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Def(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Rua";
        SessionState.SetBool(Flag,true);KxMotos.KxGame.ModoCidade=false;KxMotos.KxGame.MotoEscolhida=0;
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode)Iniciar();};
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar(){if(SessionState.GetBool(Flag,false)&&FindAnyObjectByType<KxConferenciaRuaLocal>()==null)new GameObject("ConferenciaRua").AddComponent<KxConferenciaRuaLocal>();}
    KxMotos.MotoController m;Camera camera;int kind,frame,falhas,video;bool pronta;
    string dir;StringBuilder log=new StringBuilder("Modelos reais: suspensão dinâmica, corte de rabeta, banco, reparo e persistência.\n");
    RenderTexture rt;Texture2D tex;float movMin,movMax,pneuErro;readonly float[] raioBase=new float[2];double inicio;
    void Awake(){Time.captureFramerate=30;dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs","rua_visual"));Directory.CreateDirectory(Path.Combine(dir,"frames"));inicio=EditorApplication.timeSinceStartup;}
    void Preparar()
    {
        m=KxMotos.KxGame.Instance.LocalMoto;camera=Camera.main;if(m==null||camera==null)return;
        m.input.enabled=false;var chase=camera.GetComponent<KxMotos.ChaseCamera>();if(chase!=null)chase.enabled=false;
        m.enabled=true;m.remote=false;m.Rabeta.Restaurar();
        var rb=m.GetComponent<Rigidbody>();rb.isKinematic=false;m.ResetTo(new Vector3(0,.03f,0),Quaternion.identity);
        Def(m,"parked",false);Def(m,"engineOn",false);frame=0;movMin=100;movMax=-100;pneuErro=0;pronta=true;
    }
    void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-inicio>480)throw new Exception("Timeout");
            if(KxMotos.KxGame.Instance==null||KxMotos.Rider.Instance==null)return;
            if(!pronta){Preparar();return;}
            if(frame==150)
            {
                for(int i=0;i<2;i++)raioBase[i]=m.wheelVisuals[i].position.y;
                Exigir(m.Grounded&&m.CompressaoFrente>.01f&&m.CompressaoTras>.01f,"molas não sustentam moto");
                log.AppendLine($"{kind}: compF={m.CompressaoFrente:F4} compR={m.CompressaoTras:F4} y={m.transform.position.y:F4} velY={m.BodyVelocity.y:F4}");
                m.GetComponent<Rigidbody>().AddForce(Vector3.up*m.mass*.7f,ForceMode.Impulse);
            }
            if(frame==225)
            {
                Exigir(movMax-movMin>.015f,"chassi sem curso visível");Exigir(pneuErro<.04f,"pneu saiu do chão na suspensão: "+pneuErro);
                log.AppendLine($"  curso visível={movMax-movMin:F4}m erro eixo/piso={pneuErro:F4}m peças móveis={m.leanPivot.GetComponentInChildren<KxMotos.MotoCursoVisual>().PecasMoveis}");
                m.enabled=false;var rb=m.GetComponent<Rigidbody>();rb.linearVelocity=Vector3.zero;rb.isKinematic=true;
                m.ResetTo(Vector3.zero,Quaternion.identity);m.leanPivot.localPosition=Vector3.zero;m.leanPivot.localRotation=Quaternion.identity;
            }
            if(frame>=225)
            {
                Def(m,"grounded",frame<275||frame>=285);Def(m,"wheelie",frame>=275?m.TailAngle:0f);Def(m,"forwardSpeed",frame>=305?10f:0f);
                if(frame==238)m.Rabeta.AcumularContato(125f);
                if(frame==248)m.Rabeta.AcumularContato(240f);
                if(frame==258)
                {
                    float antes=m.Rabeta.Gasto;m.ResetTo(Vector3.zero,Quaternion.identity);Exigir(m.Rabeta.Gasto==antes,"reset reconstruiu rabeta");
                    m.Rabeta.gameObject.SetActive(false);Exigir(PlayerPrefs.GetFloat("kx_rabeta_gasta_"+kind)>0.97f,"desgaste não salvo");m.Rabeta.gameObject.SetActive(true);
                }
                if(frame==265)m.Rabeta.Restaurar();
                if(frame==275)
                {
                    var rb=m.GetComponent<Rigidbody>();rb.isKinematic=false;rb.useGravity=false;rb.linearVelocity=Vector3.forward*10f;Def(m,"tailContact",true);
                }
                if(frame==285){Exigir(m.Rabeta.Gasto==0,"gastou no ar");Def(m,"tailContact",false);}
                if(frame==295){Exigir(m.Rabeta.Gasto==0,"gastou sem contato da rabeta");Def(m,"tailContact",true);m.GetComponent<Rigidbody>().linearVelocity=Vector3.zero;}
                if(frame==305){Exigir(m.Rabeta.Gasto==0,"gastou parado");m.GetComponent<Rigidbody>().linearVelocity=Vector3.forward*10f;}
                Call(m,"Update");
            }
        }
        catch(Exception e){Falha(e);}
    }
    void LateUpdate()
    {
        if(!pronta)return;
        try
        {
            if(frame>=150&&frame<225)
            {
                movMin=Mathf.Min(movMin,m.MovimentoSuspensao);movMax=Mathf.Max(movMax,m.MovimentoSuspensao);
                // Compara eixos visualmente suspensos ao plano sem heave/arfagem (piso plano).
                for(int i=0;i<2;i++)pneuErro=Mathf.Max(pneuErro,Mathf.Abs(m.wheelVisuals[i].position.y-raioBase[i]));
                if(kind==5&&frame<210)Foto(Path.Combine(dir,"frames",$"frame_{video++:D4}.png"),false);
            }
            if(frame==233||frame==243||frame==253)
            {
                Foto(Path.Combine(dir,$"moto{kind}_{(frame==233?"nova":frame==243?"meia":"banco")}.png"),true);
                log.AppendLine($"  g={m.Rabeta.Gasto:F4}, apoio={m.Rabeta.Angulo:F2}°, início={m.Rabeta.AnguloInicial:F2}°, fim={m.Rabeta.AnguloFinal:F2}°, peças={m.Rabeta.Pecas}, faces corte={m.Rabeta.FacesCorte}, espuma={m.Rabeta.FacesEspuma}");
                if(frame==253)Exigir(m.Rabeta.FacesEspuma>0,"banco sem seção de espuma");
            }
            if(frame==270)
            {
                Exigir(m.Rabeta.Gasto==0f&&PlayerPrefs.GetFloat("kx_rabeta_gasta_"+kind)==0f,"reparo não persistiu");
                log.AppendLine("  reset, persistência e reparo: OK");
            }
            if(frame==340)Foto(Path.Combine(dir,$"moto{kind}_raspando.png"),false);
            if(frame==350)
            {
                Exigir(m.Rabeta.Gasto>.035f,"contato em movimento não desgastou");log.AppendLine($"  raspagem 1,5 s a 10 m/s: gasto={m.Rabeta.Gasto:F5}; ar/sem contato/parado: verificados");
                m.Rabeta.Restaurar();m.GetComponent<Rigidbody>().useGravity=true;
                File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());
                if(++kind==6){SessionState.EraseBool(Flag);Time.captureFramerate=0;log.AppendLine($"RESULTADO: {6-falhas} motos passaram; {falhas} falharam.");File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());EditorApplication.Exit(falhas==0?0:1);return;}
                pronta=false;Call(KxMotos.KxGame.Instance,"MontarMoto",kind);return;
            }
            frame++;
        }
        catch(Exception e){Falha(e);}
    }
    void Foto(string path,bool traseira)
    {
        if(rt==null){rt=new RenderTexture(960,720,24,RenderTextureFormat.ARGB32);rt.Create();tex=new Texture2D(960,720,TextureFormat.RGB24,false);}
        Vector3 alvo=traseira?m.transform.TransformPoint(new Vector3(0,.78f,-.57f)):m.leanPivot.TransformPoint(new Vector3(0,.68f,0));
        Vector3 offset=traseira?new Vector3(1.18f,.85f,-1.6f):new Vector3(-2.8f,.55f,.4f);
        camera.transform.SetPositionAndRotation(alvo+offset,Quaternion.LookRotation(-offset));camera.fieldOfView=traseira?42:48;camera.aspect=960f/720f;camera.nearClipPlane=.02f;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;
        tex.ReadPixels(new Rect(0,0,960,720),0,0);tex.Apply();RenderTexture.active=null;File.WriteAllBytes(path,tex.EncodeToPNG());
    }
    void Exigir(bool ok,string msg){if(!ok){falhas++;log.AppendLine("FALHOU: "+msg);}}
    void Falha(Exception e){log.AppendLine(e.ToString());File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());Debug.LogException(e);SessionState.EraseBool(Flag);EditorApplication.Exit(1);}
}
#endif
