#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(1000)]
public class KxConferenciaPoseLocal:MonoBehaviour
{
    const string Flag="kx_conferencia_pose";const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Get(object o,string n)=>o.GetType().GetField(n,B).GetValue(o);
    static void Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,B).Invoke(o,a);
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-PoseExtrema";
        KxMotos.KxGame.ModoCidade=false;KxMotos.KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode)Begin();};
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false)&&FindAnyObjectByType<KxConferenciaPoseLocal>()==null)new GameObject("ConferenciaPose").AddComponent<KxConferenciaPoseLocal>();}
    sealed class Sensor{public MeshFilter mf;public SkinnedMeshRenderer skin;public Mesh baked;public int[] indices;}
    readonly List<Sensor> sensores=new List<Sensor>();
    KxMotos.MotoController m;KxMotos.Rider rider;Camera camera;Transform head,neck,handL,handR;
    Quaternion headRest,neckRest,anterior;float maxPasso,maxHead,maxNeck,maxMao,folga,raio,largura;
    string dir;int kind,frame;bool pronta;StringBuilder log=new StringBuilder("Grau 0..155°, curvas ±45°, suspensão ±8 cm; modelos reais, 30 FPS.\n");
    RenderTexture rt;Texture2D tex;
    void Awake(){Time.captureFramerate=30;dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs","pose_extrema"));Directory.CreateDirectory(dir);}
    Mesh Mesh(Renderer r,Mesh destino=null)
    {
        if(r is SkinnedMeshRenderer sk){if(destino==null)destino=new Mesh();sk.BakeMesh(destino);return destino;}
        var mf=r.GetComponent<MeshFilter>();return mf!=null?mf.sharedMesh:null;
    }
    void Preparar()
    {
        m=KxMotos.KxGame.Instance.LocalMoto;camera=Camera.main;if(m==null||camera==null)return;
        rider=KxMotos.Rider.Instance;m.enabled=false;m.input.enabled=false;m.remote=true;m.GetComponent<Rigidbody>().isKinematic=true;m.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        var chase=camera.GetComponent<KxMotos.ChaseCamera>();if(chase!=null)chase.enabled=false;
        head=(Transform)Get(rider,"head");neck=(Transform)Get(rider,"neck");handL=(Transform)Get(rider,"handL");handR=(Transform)Get(rider,"handR");
        var bones=(List<Transform>)Get(rider,"bones");var rest=(List<Quaternion>)Get(rider,"rest");headRest=rest[bones.IndexOf(head)];neckRest=rest[bones.IndexOf(neck)];
        maxPasso=maxHead=maxNeck=maxMao=0;folga=100;raio=largura=0;
        m.leanPivot.localPosition=Vector3.zero;m.leanPivot.localRotation=Quaternion.identity;
        foreach(var r in m.wheelVisuals[0].GetComponentsInChildren<Renderer>())
        {
            bool pneu=false;foreach(var mat in r.sharedMaterials)if(mat!=null){string n=mat.name.ToLowerInvariant();if(n.Contains("pneu")||n.Contains("tyre")||n.Contains("tire"))pneu=true;}
            if(!pneu)continue;Mesh mesh=Mesh(r);if(mesh==null)continue;
            foreach(var p in mesh.vertices){var v=m.wheelVisuals[0].InverseTransformPoint(r.transform.TransformPoint(p));raio=Mathf.Max(raio,new Vector2(v.y,v.z).magnitude);largura=Mathf.Max(largura,Mathf.Abs(v.x));}
            if(r is SkinnedMeshRenderer)Destroy(mesh);
        }
        foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
        {
            if(!r.enabled||r.GetComponentInParent<KxMotos.Rider>()!=null)continue;
            if(r.transform.IsChildOf(m.wheelVisuals[0]))continue;
            string n="";for(var p=r.transform;p!=null&&p!=m.leanPivot;p=p.parent)n+=p.name.ToLowerInvariant();
            if(!n.Contains("forks_l")&&!n.Contains("mudguard")&&!n.Contains("fender")&&!n.Contains("paralama"))continue;
            var mesh=Mesh(r);if(mesh==null||!mesh.isReadable)continue;
            var vs=mesh.vertices;var ids=new List<int>();
            for(int i=0;i<vs.Length;i++)
            {
                Vector3 p=m.wheelVisuals[0].InverseTransformPoint(r.transform.TransformPoint(vs[i]));float d=new Vector2(p.y,p.z).magnitude;
                if(Mathf.Abs(p.x)<largura*.7f&&p.y>raio*.65f&&Mathf.Abs(p.z)<raio*.95f&&d>raio*.78f&&d<raio+.12f)ids.Add(i);
            }
            if(ids.Count>0)sensores.Add(new Sensor{mf=r.GetComponent<MeshFilter>(),skin=r as SkinnedMeshRenderer,baked=r is SkinnedMeshRenderer?mesh:null,indices=ids.ToArray()});
            else if(r is SkinnedMeshRenderer)Destroy(mesh);
        }
        frame=0;pronta=true;
    }
    void Update()
    {
        try
        {
            if(KxMotos.KxGame.Instance==null||KxMotos.Rider.Instance==null)return;if(!pronta){Preparar();return;}
            float t=Mathf.Clamp01((frame-45)/300f),wh=155f*Mathf.Pow(Mathf.Sin(t*Mathf.PI),2f);
            float lean=45f*Mathf.Sin(frame*Mathf.PI/90f)*Mathf.Clamp01(frame/60f),steer=Mathf.Sin(frame*Mathf.PI/90f);
            var net=new KxMotos.MotoNet{pos=Vector3.zero,rot=Quaternion.identity,vel=Vector3.forward*10f,speed=10,lean=lean,wheelie=wh,steer=steer,rpm=4000,flags=5,
                suspensao=-.08f*Mathf.Sin(frame*Mathf.PI/45f),arfagem=3f*Mathf.Sin(frame*Mathf.PI/45f)};
            m.ReadNet(net);Call(m,"Update");
        }catch(Exception e){Falha(e);}
    }
    void LateUpdate()
    {
        if(!pronta)return;
        try
        {
            if(frame>45)
            {
                maxPasso=Mathf.Max(maxPasso,Quaternion.Angle(anterior,head.localRotation));maxHead=Mathf.Max(maxHead,Quaternion.Angle(headRest,head.localRotation));maxNeck=Mathf.Max(maxNeck,Quaternion.Angle(neckRest,neck.localRotation));
                maxMao=Mathf.Max(maxMao,Vector3.Distance(handL.position,(Vector3)Get(rider,"alvoPulsoL")),Vector3.Distance(handR.position,(Vector3)Get(rider,"alvoPulsoR")));
                foreach(var s in sensores)
                {
                    Mesh mesh=s.mf!=null?s.mf.sharedMesh:Mesh(s.skin,s.baked);Vector3[] vs=mesh.vertices;Transform tr=s.mf!=null?s.mf.transform:s.skin.transform;
                    foreach(int i in s.indices){Vector3 p=m.wheelVisuals[0].InverseTransformPoint(tr.TransformPoint(vs[i]));folga=Mathf.Min(folga,new Vector2(p.y,p.z).magnitude-raio);}
                }
            }
            anterior=head.localRotation;
            if(frame==120||frame==160||frame==195||frame==320)Foto(Path.Combine(dir,$"moto{kind}_{frame}.png"));
            if(++frame<390)return;
            string folgaTexto=sensores.Count>0?$"{folga*100:F3}cm":"não amostrada";
            log.AppendLine($"{kind}: cabeça={maxHead:F2}° pescoço={maxNeck:F2}° passo cabeça={maxPasso:F2}° mão={maxMao*100:F3}cm folga paralama={folgaTexto} sensores={sensores.Count}");
            if(maxHead>45||maxNeck>50||maxPasso>12||maxMao>.003f||folga<.003f)log.AppendLine("FALHOU: limite articular, transição, apoio ou folga");
            File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());
            foreach(var s in sensores)if(s.baked!=null)Destroy(s.baked);sensores.Clear();
            if(++kind==6){SessionState.EraseBool(Flag);Time.captureFramerate=0;EditorApplication.Exit(log.ToString().Contains("FALHOU")?1:0);return;}
            pronta=false;Call(KxMotos.KxGame.Instance,"MontarMoto",kind);
        }catch(Exception e){Falha(e);}
    }
    void Foto(string path)
    {
        if(rt==null){rt=new RenderTexture(960,720,24);rt.Create();tex=new Texture2D(960,720,TextureFormat.RGB24,false);}
        Vector3 alvo=m.leanPivot.TransformPoint(new Vector3(0,.7f,0)),offset=new Vector3(3.5f,.6f,0f);
        camera.transform.SetPositionAndRotation(alvo+offset,Quaternion.LookRotation(-offset));camera.fieldOfView=50;camera.aspect=960f/720;camera.nearClipPlane=.02f;
        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,960,720),0,0);tex.Apply();RenderTexture.active=null;File.WriteAllBytes(path,tex.EncodeToPNG());
    }
    void Falha(Exception e){Debug.LogException(e);log.AppendLine(e.ToString());File.WriteAllText(Path.Combine(dir,"medidas.txt"),log.ToString());SessionState.EraseBool(Flag);EditorApplication.Exit(1);}
}
#endif
