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

[DefaultExecutionOrder(300)]
public class KxCapturaMolejoLocal : MonoBehaviour
{
    const string Flag="kx_molejo_captura";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Ler(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
    static void Def(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Molejo";
        bool soS1000=Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteS1000")>=0;
        SessionState.SetInt(Flag+"_inicio",soS1000?5:0);
        KxMotos.KxGame.ModoCidade=false;KxMotos.KxGame.MotoEscolhida=soS1000?5:0;
        SessionState.SetBool(Flag,true);
        EditorApplication.playModeStateChanged+=Estado;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorApplication.EnterPlaymode();
    }
    static void Estado(PlayModeStateChange s) { if(s==PlayModeStateChange.EnteredPlayMode)Iniciar(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        if(SessionState.GetBool(Flag,false)&&FindAnyObjectByType<KxCapturaMolejoLocal>()==null)
            new GameObject("ConferenciaMolejo").AddComponent<KxCapturaMolejoLocal>();
    }
    KxMotos.MotoController m;KxMotos.Rider rider;Camera camera;
    Transform handL,handR,footL,footR,spine;
    Vector3 baseFootL,baseFootR; Quaternion spineAntes;
    int kind,frame=-1, video, falhas;float maxMao,maxPe,maxPasso,pitchAntes;bool basePronta;
    string pasta;StringBuilder log=new StringBuilder("Ensaio visual: modelos reais, comandos de curva/grau controlados, 30 FPS.\n");
    double inicio;RenderTexture rt;Texture2D tex;
    void Awake()
    {
        Time.captureFramerate=30;kind=SessionState.GetInt(Flag+"_inicio",0);
        pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs","molejo_visual"));
        Directory.CreateDirectory(Path.Combine(pasta,"frames"));inicio=EditorApplication.timeSinceStartup;
    }
    void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-inicio>300)throw new Exception("Timeout da conferência visual");
            if(KxMotos.KxGame.Instance==null||KxMotos.Rider.Instance==null)return;
            if(m==null)
            {
                m=FindAnyObjectByType<KxMotos.MotoController>();camera=Camera.main;
                if(m==null||camera==null){m=null;return;}
                Preparar();
            }
            if(frame<0)return;
            float steer=0f,lean=0f,wh=0f;
            if(frame>=60&&frame<120){float t=(frame-60)/59f;steer=Mathf.Sin(t*Mathf.PI*0.5f);lean=31f*steer;}
            if(frame>=120&&frame<180){float t=(frame-120)/59f;steer=Mathf.Cos(t*Mathf.PI);lean=31f*steer;}
            if(frame>=180){float t=(frame-180)/59f;wh=55f*Mathf.Clamp01(t*4f);steer=-Mathf.Cos(t*Mathf.PI*2f);lean=Mathf.Lerp(-31f,12f*steer,Mathf.SmoothStep(0f,1f,Mathf.Clamp01(t*3f)));}
            var s=new KxMotos.MotoNet{pos=m.transform.position,rot=m.transform.rotation,vel=new Vector3(steer*1.2f,0,10f),lean=lean,wheelie=wh,speed=10f,steer=steer,rpm=4000f,flags=5};
            m.ReadNet(in s);Def(m,"brake",1f);Def(m,"clutch",1f);Call(m,"Update");
        }
        catch(Exception e){Falha(e);}
    }
    void Preparar()
    {
        m.enabled=false;m.remote=true;m.input.enabled=false;
        var body=m.GetComponent<Rigidbody>();body.linearVelocity=Vector3.zero;body.angularVelocity=Vector3.zero;body.isKinematic=true;
        m.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        var c=camera.GetComponent<KxMotos.ChaseCamera>();if(c!=null)c.enabled=false;
        rider=KxMotos.Rider.Instance;
        handL=(Transform)Ler(rider,"handL");handR=(Transform)Ler(rider,"handR");
        footL=(Transform)Ler(rider,"footL");footR=(Transform)Ler(rider,"footR");spine=(Transform)Ler(rider,"spine3");
        if(spine==null)spine=(Transform)Ler(rider,"spine1");
        frame=0;basePronta=false;maxMao=maxPe=maxPasso=0;
    }
    void LateUpdate()
    {
        if(m==null||frame<0)return;
        try
        {
            var p=m.leanPivot;
            Vector3 fl=p.InverseTransformPoint(footL.position),fr=p.InverseTransformPoint(footR.position);
            Quaternion orientacao=Quaternion.Inverse(p.rotation)*spine.rotation;
            if(frame==45){baseFootL=fl;baseFootR=fr;basePronta=true;spineAntes=orientacao;}
            if(basePronta)
            {
                maxMao=Mathf.Max(maxMao,Vector3.Distance(handL.position,(Vector3)Ler(rider,"alvoPulsoL")),Vector3.Distance(handR.position,(Vector3)Ler(rider,"alvoPulsoR")));
                maxPe=Mathf.Max(maxPe,Vector3.Distance(fl,baseFootL),Vector3.Distance(fr,baseFootR));
                float passo=Quaternion.Angle(orientacao,spineAntes);
                float pitchAtual=(float)Ler(rider,"lastRideSpine");
                if(passo>9f)log.AppendLine($"TRANSICAO moto={kind}, quadro={frame}, coluna={passo:0.00}°, lean={m.Lean:0.00}°, grau={m.Wheelie:0.00}°, pitch {pitchAntes:0.00} -> {pitchAtual:0.00}, quadrilRoll={Ler(rider,"quadrilRoll")}, troncoRoll={Ler(rider,"troncoRoll")}");
                pitchAntes=pitchAtual;
                maxPasso=Mathf.Max(maxPasso,passo);spineAntes=orientacao;
            }
            if(frame==115||frame==175||frame==230)Foto(Path.Combine(pasta,$"moto{kind}_{frame}.png"));
            if(kind==5&&frame>=45)Foto(Path.Combine(pasta,"frames",$"frame_{video++:D4}.png"));
            if(++frame<240)return;
            log.AppendLine($"{KxMotos.KxGame.MotoNomes[kind]}: desvio mão={maxMao*100f:0.000} cm; pé={maxPe*100f:0.000} cm; maior passo coluna={maxPasso:0.00}°/quadro");
            if(maxMao>0.002f||maxPe>0.002f||maxPasso>12f){falhas++;log.AppendLine("FALHOU: apoio mudou mais de 2 mm ou coluna saltou mais de 12 graus/quadro");}
            File.WriteAllText(Path.Combine(pasta,"medidas.txt"),log.ToString());
            if(++kind==6)
            {
                log.AppendLine($"RESULTADO: {6-SessionState.GetInt(Flag+"_inicio",0)-falhas} motos passaram; {falhas} falharam.");
                File.WriteAllText(Path.Combine(pasta,"medidas.txt"),log.ToString());
                SessionState.EraseBool(Flag);Time.captureFramerate=0;EditorApplication.Exit(falhas==0?0:1);return;
            }
            frame=-1;Call(KxMotos.KxGame.Instance,"MontarMoto",kind);Preparar();
        }
        catch(Exception e){Falha(e);}
    }
    void Foto(string path)
    {
        if(rt==null){rt=new RenderTexture(960,720,24,RenderTextureFormat.ARGB32);rt.Create();tex=new Texture2D(960,720,TextureFormat.RGB24,false);}
        Vector3 alvo=m.leanPivot.TransformPoint(new Vector3(0f,0.7f,0f));
        camera.transform.SetPositionAndRotation(alvo+new Vector3(2.4f,1.0f,2.6f),Quaternion.LookRotation(-new Vector3(2.4f,1.0f,2.6f)));
        camera.fieldOfView=44f;camera.nearClipPlane=0.02f;camera.aspect=960f/720f;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
        RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,960,720),0,0);tex.Apply();RenderTexture.active=null;
        File.WriteAllBytes(path,tex.EncodeToPNG());
    }
    void Falha(Exception e){Debug.LogException(e);log.AppendLine(e.ToString());File.WriteAllText(Path.Combine(pasta,"medidas.txt"),log.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(1);}
}
#endif
