#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using KxMotos;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class KxDiagnosticoJogabilidade:MonoBehaviour
{
    const string Flag="kx_diagnostico_jogabilidade";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(object x,string n,params object[] args)=>x.GetType().GetMethod(n,B).Invoke(x,args);
    static void Set(object x,string n,object v)=>x.GetType().GetField(n,B).SetValue(x,v);
    public static void Batch(){PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Estabilidade";KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("Telemetria da jogabilidade").AddComponent<KxDiagnosticoJogabilidade>();}
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;yield return null;
        var csv=new StringBuilder("moto;quadro;y_fisica;y_visual;y_camera;orbita\n");var resultado=new StringBuilder();var custos=new StringBuilder("moto;media_corte_ms;pico_corte_ms;alocacao_media_bytes\n");int falhas=0;
        bool verificar=Array.IndexOf(Environment.GetCommandLineArgs(),"-verificarEstabilidade")>=0;
        for(int tipo=0;tipo<(Array.IndexOf(Environment.GetCommandLineArgs(),"-somenteMoto0")>=0?1:6);tipo++)
        {
            Call(KxGame.Instance,"MontarMoto",tipo);yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;var rb=m.GetComponent<Rigidbody>();rb.isKinematic=true;m.ResetTo(Vector3.up*.05f,Quaternion.identity);m.SetParked(false);
            var camera=Camera.main.GetComponent<ChaseCamera>();camera.enabled=false;camera.moto=m;camera.walker=null;Set(m,"grounded",true);camera.Snap();
            float minCam=float.MaxValue,maxCam=float.MinValue,maxPasso=0,anterior=m.leanPivot.position.y;uint resets=m.ResetSequence;
            for(int i=0;i<180;i++)
            {
                float y=.05f+Mathf.Max(0,Mathf.Sin(i/179f*Mathf.PI))*1.7f;rb.position=Vector3.up*y;m.transform.position=rb.position;Set(m,"grounded",y<.12f);Physics.SyncTransforms();Call(m,"UpdateGroundVisual",1f/60f);Call(camera,"BikeChase",1f/60f);
                float visual=m.leanPivot.position.y;maxPasso=Mathf.Max(maxPasso,Mathf.Abs(visual-anterior));anterior=visual;minCam=Mathf.Min(minCam,camera.transform.position.y);maxCam=Mathf.Max(maxCam,camera.transform.position.y);
                csv.AppendLine(FormattableString.Invariant($"{tipo};{i};{y:F5};{visual:F5};{camera.transform.position.y:F5};0"));
            }
            Set(camera,"orbitYaw",60f);Set(camera,"orbitPitch",12f);for(int i=0;i<240;i++)Call(camera,"BikeChase",1f/60f);float orbita=(float)camera.GetType().GetField("orbitYaw",B).GetValue(camera);
            bool ok=maxCam-minCam<.025f&&maxPasso<.12f&&Mathf.Abs(orbita-60)<.01f&&m.ResetSequence==resets;if(!ok)falhas++;
            resultado.AppendLine(FormattableString.Invariant($"Moto {tipo}: amplitude câmera={maxCam-minCam:F5}m, maior salto visual={maxPasso:F5}m/quadro, órbita final={orbita:F3}°, resets={m.ResetSequence-resets}; {(ok?"PASSOU":"FALHOU")}"));
            if(verificar)
            {
                Set(camera,"orbitPitch",60f);Set(camera,"zoom",2.5f);Call(camera,"BikeChase",1f/60f);float alturaOrbita=camera.transform.position.y-m.transform.position.y;bool topo=(float)camera.GetType().GetField("orbitPitch",B).GetValue(camera)<=24f&&alturaOrbita<4.6f;if(!topo)falhas++;resultado.AppendLine(FormattableString.Invariant($"Moto {tipo}: recuperar órbita alta: altura relativa={alturaOrbita:F3}m; {(topo?"PASSOU":"FALHOU")}"));Set(camera,"orbitPitch",0f);Set(camera,"zoom",1f);
                foreach(bool primeira in new[]{false,true})
                {
                    m.ResetTo(Vector3.up*.05f,Quaternion.identity);Set(m,"grounded",true);Set(camera,"view",primeira?3:0);camera.Snap();Vector3 anteriorPos=Vector3.zero;Quaternion anteriorRot=Quaternion.identity;float saltoPos=0,saltoRot=0;
                    for(int quadro=0;quadro<122;quadro++)
                    {
                        bool chao=quadro==0||quadro>=120;Set(m,"grounded",chao);m.transform.SetPositionAndRotation(Vector3.up*(chao?.05f:1.2f),Quaternion.Euler(0,Mathf.Min(quadro,119)*.6f,0));rb.position=m.transform.position;Physics.SyncTransforms();
                        if(primeira)Call(camera,"FirstPersonBike",1f/60f,Rider.Instance.Head);else Call(camera,"BikeChase",1f/60f);
                        if(quadro==120){saltoPos=Vector3.Distance(anteriorPos,camera.transform.position);saltoRot=Quaternion.Angle(anteriorRot,camera.transform.rotation);}anteriorPos=camera.transform.position;anteriorRot=camera.transform.rotation;
                    }
                    bool pouso=saltoPos<.02f&&saltoRot<.1f;if(!pouso)falhas++;resultado.AppendLine(FormattableString.Invariant($"Moto {tipo}: pouso {(primeira?"FP":"terceira")} após yaw no ar: {saltoPos:F6}m / {saltoRot:F4}graus; {(pouso?"PASSOU":"FALHOU")}"));Call(camera,"ShowHead");Set(camera,"view",0);
                }
                m.ResetTo(Vector3.up*.2f,Quaternion.identity);Set(m,"grounded",false);Call(m,"AmostrarSuspensao",.01f,~(1<<2));bool apoio=!m.Grounded;if(!apoio)falhas++;resultado.AppendLine("Moto "+tipo+": pneu sem contato não é apoio; "+(apoio?"PASSOU":"FALHOU"));
                m.Rabeta.Restaurar();m.Rabeta.enabled=false;double total=0,pico=0;long aloc=0;
                for(int n=0;n<20;n++)
                {
                    m.Rabeta.AcumularContato(3f);Set(m.Rabeta,"proximoCorte",0f);float limite=Time.realtimeSinceStartup+10f;
                    do {long antes=GC.GetAllocatedBytesForCurrentThread();var sw=System.Diagnostics.Stopwatch.StartNew();Call(m.Rabeta,"LateUpdate");sw.Stop();total+=sw.Elapsed.TotalMilliseconds;pico=Math.Max(pico,sw.Elapsed.TotalMilliseconds);aloc+=GC.GetAllocatedBytesForCurrentThread()-antes;if(m.Rabeta.Calculando)yield return null;}while(m.Rabeta.Calculando&&Time.realtimeSinceStartup<limite);
                    if(m.Rabeta.Calculando){falhas++;resultado.AppendLine("FALHOU: cálculo não terminou para moto "+tipo);break;}
                }
                custos.AppendLine(FormattableString.Invariant($"{tipo};{total/20:F3};{pico:F3};{aloc/20}"));
                m.Rabeta.enabled=true;m.Rabeta.AcumularContato(3f);Set(m.Rabeta,"proximoCorte",0f);Set(m.Rabeta,"ultimoAngulo",-100f);Call(m.Rabeta,"LateUpdate");bool iniciou=m.Rabeta.Calculando;m.Rabeta.enabled=false;bool cancelou=!m.Rabeta.Calculando;uint revisao=m.Rabeta.RevisaoVisual;m.Rabeta.enabled=true;Call(m.Rabeta,"LateUpdate");float prazo=Time.realtimeSinceStartup+10f;while(m.Rabeta.Calculando&&Time.realtimeSinceStartup<prazo)yield return null;bool retomou=m.Rabeta.RevisaoVisual>revisao;if(!iniciou||!cancelou||!retomou)falhas++;resultado.AppendLine("Moto "+tipo+": cancelar e reativar desgaste; "+(iniciou&&cancelou&&retomou?"PASSOU":"FALHOU")+" cancelou="+cancelou+" retomou="+retomou+" antes="+revisao+" depois="+m.Rabeta.RevisaoVisual+" calculando="+m.Rabeta.Calculando+" gasto="+m.Rabeta.Gasto);m.Rabeta.Restaurar();
            }
        }
        Directory.CreateDirectory("Logs/jogabilidade");string modo=verificar?"depois":"antes";File.WriteAllText("Logs/jogabilidade/"+modo+".csv",csv.ToString());File.WriteAllText("Logs/jogabilidade/"+modo+".txt",resultado.ToString());if(verificar)File.WriteAllText("Logs/jogabilidade/custos_desgaste.csv",custos.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(verificar&&falhas>0?1:0);
    }
}
#endif
