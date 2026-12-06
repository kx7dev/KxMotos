#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Copiar apenas para uma cópia isolada. Controla a pose/RPM; o Athlon usa UpdateEngine real.</summary>
[DefaultExecutionOrder(1000)]
public class KxConferenciaEfeitosLocal:MonoBehaviour
{
    const string Flag="kx_conferir_efeitos";const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,B).SetValue(o,v);
    static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-FxConferencia";
        KxMotos.KxGame.ModoCidade=false;KxMotos.KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode)Begin();};
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false)&&FindAnyObjectByType<KxConferenciaEfeitosLocal>()==null)new GameObject("ConferirEfeitos").AddComponent<KxConferenciaEfeitosLocal>();}
    KxMotos.MotoController m;Camera camera;int kind,frame=-1,erros,popsPB,popsCorte,maxSpark,video,basePops;
    bool fotoPB,fotoCut,fotoSpark;string dir;readonly StringBuilder log=new StringBuilder("Conferência de FX: modelos reais, 60 FPS, pose controlada; corte do Athlon integra o motor.\n");
    RenderTexture rt;Texture2D tex;double inicio;
    KxMotos.EngineAudio audioOffline;readonly List<float> audioPCM=new List<float>();readonly List<int> vozPos=new List<int>();readonly List<float[]> vozes=new List<float[]>();
    readonly List<float> vozAmp=new List<float>();int ultimoPopAudio;GameObject goAudio;
    void Awake(){Time.captureFramerate=60;inicio=EditorApplication.timeSinceStartup;dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs","efeitos_visual"));Directory.CreateDirectory(Path.Combine(dir,"frames"));}
    void Preparar()
    {
        m=KxMotos.KxGame.Instance.LocalMoto;camera=Camera.main;if(m==null||camera==null)return;
        m.enabled=false;m.input.enabled=false;m.remote=true;m.GetComponent<Rigidbody>().isKinematic=true;
        m.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);m.leanPivot.localPosition=Vector3.zero;m.leanPivot.localRotation=Quaternion.identity;
        Set(m,"engineOn",true);Set(m,"parked",false);Set(m,"fallen",false);Set(m,"grounded",true);
        m.AplicarMods(new KxMotos.MotoMods{propsBangs=true});var chase=camera.GetComponent<KxMotos.ChaseCamera>();if(chase!=null)chase.enabled=false;
        fotoPB=fotoCut=fotoSpark=false;maxSpark=popsPB=popsCorte=0;frame=0;
        basePops=m.exhaust.popCount;m.scrapeFx.moto=m;
        if(kind==1)
        {
            goAudio=new GameObject("AudioOffline");goAudio.SetActive(false);audioOffline=goAudio.AddComponent<KxMotos.EngineAudio>();Set(audioOffline,"sampleRate",48000);
            foreach(string campo in new[]{"firesPerRev","cylAmp","combTubeSec","combMix","screamAmount","intakeAmount","lumpiness","idleRpm","redline"})
                typeof(KxMotos.EngineAudio).GetField(campo).SetValue(audioOffline,typeof(KxMotos.EngineAudio).GetField(campo).GetValue(m.engineAudio));
            ultimoPopAudio=m.exhaust.popCount;
        }
        log.AppendLine($"{kind}: ponteira={m.exhaust.transform.localPosition:F4} direção={m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward):F4}");
        Exigir(m.exhaust.GetComponentsInChildren<Light>().Length==1&&m.scrapeFx.GetComponentsInChildren<Light>().Length==0,"brilho fora da ponteira");
    }
    void Update()
    {
        try
        {
            if(EditorApplication.timeSinceStartup-inicio>480)throw new Exception("Timeout");
            if(KxMotos.KxGame.Instance==null||KxMotos.Rider.Instance==null)return;if(frame<0){Preparar();return;}
            int phase=frame/2;float dt=Time.deltaTime;
            m.transform.position=Vector3.forward*(phase>=220?(frame-440)/60f*10f:0f);
            Set(m,"grounded",true);Set(m,"engineOn",true);Set(m,"wheelie",0f);Set(m,"lean",0f);Set(m,"tailContact",false);Set(m,"remoteVel",Vector3.forward*10f);
            if(phase<110)
            {
                float throttle=phase<30?.7f:Mathf.Clamp01(1f-(phase-30)/10f)*.7f;
                Set(m,"throttle",throttle);Set(m,"rpm",m.RedlineRpm*.7f);Set(m,"limiterCut",false);Set(m,"forwardSpeed",10f);Call(m,"UpdatePops",dt);
            }
            else if(phase<220)
            {
                if(frame==220){popsPB=m.exhaust.popCount-basePops;m.AplicarMods(new KxMotos.MotoMods{athlon=true});Set(m,"rpm",m.RedlineRpm*.55f);}
                Set(m,"throttle",phase<200?1f:0f);Set(m,"clutch",1f);Set(m,"forwardSpeed",0f);
                if(m.Automatica)Set(m,"rpm",m.RedlineRpm+10f);
                Call(m,"UpdateEngine",dt);Call(m,"UpdatePops",dt);
            }
            else
            {
                if(frame==440)popsCorte=m.exhaust.popCount-basePops-popsPB;
                Set(m,"throttle",0f);Set(m,"rpm",m.IdleRpmValue);Set(m,"limiterCut",false);Set(m,"forwardSpeed",10f);
                if(phase<255)Set(m,"lean",(float)Get(m,"pegLean")+.6f);
                else
                {
                    if(frame==510)m.Rabeta.Receber(.65f);
                    Set(m,"wheelie",m.TailAngle);Set(m,"tailContact",true);
                }
            }
            Call(m,"Update");
        }catch(Exception e){Falha(e);}
    }
    void LateUpdate()
    {
        if(frame<0)return;
        try
        {
            int phase=frame/2;var flame=(ParticleSystem)Get(m.exhaust,"flame");var sparks=(ParticleSystem)Get(m.scrapeFx,"sparks");
            if(phase>=220)maxSpark=Mathf.Max(maxSpark,sparks.particleCount);
            if(phase>=225&&phase<255&&!fotoSpark&&sparks.particleCount>0)
            {FotoContato(Path.Combine(dir,$"moto{kind}_faisca_detalhe.png"));fotoSpark=true;}
            if(!fotoPB&&phase>30&&phase<110&&flame.particleCount>0){Foto(Path.Combine(dir,$"moto{kind}_props.png"),true);fotoPB=true;}
            if(!fotoCut&&phase>120&&phase<200&&flame.particleCount>0){Foto(Path.Combine(dir,$"moto{kind}_athlon.png"),true);fotoCut=true;}
            if(phase==250&&frame%2==0)Foto(Path.Combine(dir,$"moto{kind}_pedaleira.png"),false);
            if(phase==285&&frame%2==0)Foto(Path.Combine(dir,$"moto{kind}_rabeta.png"),false);
            if(kind==1&&phase>=20)Foto(Path.Combine(dir,"frames",$"frame_{video++:D4}.png"),phase<220);
            if(kind==1&&phase>=20)Audio();
            if(++frame<600)return;
            log.AppendLine($"  props={popsPB}; Athlon={popsCorte}; max partículas metal={maxSpark}; fotos={fotoPB}/{fotoCut}; material rabeta={m.Rabeta.MetalNoApoio:F2}");
            Exigir(popsPB>=3&&popsPB<=4,"props fora da rajada suave");Exigir(popsCorte>3&&popsCorte<70,"Athlon sem corte ou excessivo");Exigir(maxSpark>0&&maxSpark<20,"faíscas ausentes ou acumulando demais");Exigir(fotoPB&&fotoCut,"chama não renderizou");
            File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());
            if(kind==1){SalvarWav(Path.Combine(dir,"previa_som.wav"),audioPCM);Destroy(goAudio);audioOffline=null;}
            if(++kind==6){log.AppendLine($"RESULTADO: {erros} falhas.");File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());SessionState.EraseBool(Flag);Time.captureFramerate=0;EditorApplication.Exit(erros==0?0:1);return;}
            frame=-1;Call(KxMotos.KxGame.Instance,"MontarMoto",kind);
        }catch(Exception e){Falha(e);}
    }
    void Foto(string path,bool detalhe)
    {
        if(rt==null){rt=new RenderTexture(800,600,24);rt.Create();tex=new Texture2D(800,600,TextureFormat.RGB24,false);}
        Vector3 alvo=detalhe?m.exhaust.transform.position:m.leanPivot.TransformPoint(new Vector3(0,.65f,0));
        Vector3 offset=detalhe?m.exhaust.transform.forward*.65f+Vector3.right*.20f+Vector3.up*.12f:new Vector3(2.5f,.65f,-1.4f);
        camera.transform.SetPositionAndRotation(alvo+offset,Quaternion.LookRotation(-offset));camera.fieldOfView=detalhe?42:48;camera.aspect=800f/600;camera.nearClipPlane=.01f;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,800,600),0,0);tex.Apply();RenderTexture.active=null;File.WriteAllBytes(path,tex.EncodeToPNG());
    }
    void FotoContato(string path)
    {
        if(rt==null){rt=new RenderTexture(800,600,24);rt.Create();tex=new Texture2D(800,600,TextureFormat.RGB24,false);}
        Vector3 alvo=m.leanPivot.TransformPoint(m.pegPoint),offset=new Vector3(.85f,.33f,.25f);
        camera.transform.SetPositionAndRotation(alvo+offset,Quaternion.LookRotation(-offset));camera.fieldOfView=44;camera.aspect=800f/600;camera.nearClipPlane=.01f;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,800,600),0,0);tex.Apply();RenderTexture.active=null;File.WriteAllBytes(path,tex.EncodeToPNG());
    }
    void Exigir(bool ok,string msg){if(!ok){erros++;log.AppendLine("FALHOU "+kind+": "+msg);}}
    void Audio()
    {
        audioOffline.rpm=m.Rpm;audioOffline.throttle=(bool)Get(m,"limiterCut")?0f:m.Throttle;audioOffline.scrape=m.engineAudio.scrape;
        if(m.exhaust.popCount!=ultimoPopAudio)
        {
            ultimoPopAudio=m.exhaust.popCount;float k=m.exhaust.lastPop;
            if(m.exhaust.lastAthlon)audioOffline.QueuePop(k);
            else
            {
                vozes.Add(KxMotos.SomPonteira.Gerar(48000,(uint)(1729+(m.exhaust.popCount%5)*271)));vozPos.Add(0);
                float atenuacao=Mathf.Clamp01(4f/Mathf.Max(4f,Vector3.Distance(camera.transform.position,m.exhaust.transform.position)));
                vozAmp.Add(.8f*Mathf.Lerp(.35f,.85f,k)*atenuacao);
            }
        }
        var dados=new float[800];Call(audioOffline,"OnAudioFilterRead",dados,1);
        for(int i=0;i<dados.Length;i++)
        {
            float s=dados[i]*.9f;for(int v=0;v<vozes.Count;v++){int p=vozPos[v];if(p<vozes[v].Length){s+=vozes[v][p]*vozAmp[v];vozPos[v]=p+1;}}
            audioPCM.Add(Mathf.Clamp(s,-1f,1f));
        }
        for(int i=vozes.Count-1;i>=0;i--)if(vozPos[i]>=vozes[i].Length){vozes.RemoveAt(i);vozPos.RemoveAt(i);vozAmp.RemoveAt(i);}
    }
    static void SalvarWav(string path,List<float> samples)
    {
        using(var writer=new BinaryWriter(File.Create(path)))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+samples.Count*2);writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);
            writer.Write(48000);writer.Write(96000);writer.Write((short)2);writer.Write((short)16);writer.Write(Encoding.ASCII.GetBytes("data"));writer.Write(samples.Count*2);
            foreach(float s in samples)writer.Write((short)Mathf.RoundToInt(s*32767f));
        }
    }
    void Falha(Exception e){log.AppendLine(e.ToString());Debug.LogException(e);File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(1);}
}
#endif
