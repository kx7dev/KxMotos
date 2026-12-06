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

public class KxMedirEscapeLocal:MonoBehaviour
{
    const string Flag="kx_medir_escape";
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Escape";
        KxMotos.KxGame.ModoCidade=false;KxMotos.KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode)Begin();};
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false)&&FindAnyObjectByType<KxMedirEscapeLocal>()==null)new GameObject("MedirEscape").AddComponent<KxMedirEscapeLocal>();}
    static bool Escape(string nome)
    {nome=nome.ToLowerInvariant();return nome.Contains("escap")||nome.Contains("exhaust")||nome.Contains("muffler")||nome.Contains("silenc");}
    int kind,frame;string pasta;readonly StringBuilder log=new StringBuilder();
    void Update()
    {
        try
        {
            var game=KxMotos.KxGame.Instance;if(game==null||game.LocalMoto==null)return;if(++frame<10)return;
            var m=game.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;
            m.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);m.leanPivot.localPosition=Vector3.zero;m.leanPivot.localRotation=Quaternion.identity;
            pasta=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Logs","escape_medidas"));Directory.CreateDirectory(pasta);
            log.AppendLine($"{kind} {KxMotos.KxGame.MotoNomes[kind]}: emissor={m.exhaust.transform.localPosition:F4}, direção={m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward):F4}");
            Vector3 hint=m.exhaust.transform.localPosition,dir=m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward);
            if(kind>=2)
            {
                var ficha=KxMotos.KxGame.Ficha(kind);
                hint=ficha.Escape;dir=ficha.EscapeDir.normalized;
            }
            Foto(m,hint,dir);
            var modelo=m.leanPivot.Find("Modelo");
            foreach(var t in modelo.GetComponentsInChildren<Transform>(true))
                if(Escape(t.name))log.AppendLine($"  nó {t.name} pos={m.leanPivot.InverseTransformPoint(t.position):F4}, renderers={t.GetComponentsInChildren<Renderer>(true).Length}");
            int part=0;
            foreach(var r in modelo.GetComponentsInChildren<Renderer>())
            {
                bool hit=Escape(r.name);foreach(var mat in r.sharedMaterials)if(mat!=null&&Escape(mat.name))hit=true;
                for(var t=r.transform.parent;t!=null&&t!=modelo;t=t.parent)if(Escape(t.name))hit=true;
                if(!hit||!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                log.AppendLine($"  malha {r.name} ativa={r.enabled} min={m.leanPivot.InverseTransformPoint(r.bounds.min):F4} max={m.leanPivot.InverseTransformPoint(r.bounds.max):F4}");
                if(!r.enabled)continue;
                Mesh mesh=null;bool own=false;var mf=r.GetComponent<MeshFilter>();if(mf!=null)mesh=mf.sharedMesh;
                if(r is SkinnedMeshRenderer sk){mesh=new Mesh();sk.BakeMesh(mesh);own=true;}
                if(mesh==null||!mesh.isReadable)continue;
                Matrix4x4 matrix=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                var sb=new StringBuilder();foreach(var p in mesh.vertices){var q=matrix.MultiplyPoint3x4(p);sb.AppendLine(FormattableString.Invariant($"v {q.x} {q.y} {q.z}"));}
                foreach(var n in mesh.normals){var q=matrix.inverse.transpose.MultiplyVector(n).normalized;sb.AppendLine(FormattableString.Invariant($"vn {q.x} {q.y} {q.z}"));}
                for(int s=0;s<mesh.subMeshCount;s++)if(mesh.GetTopology(s)==MeshTopology.Triangles)
                {var idx=mesh.GetTriangles(s);for(int i=0;i<idx.Length;i+=3)sb.AppendLine($"f {idx[i]+1}//{idx[i]+1} {idx[i+1]+1}//{idx[i+1]+1} {idx[i+2]+1}//{idx[i+2]+1}");}
                File.WriteAllText(Path.Combine(pasta,$"moto{kind}_{part++}.obj"),sb.ToString());if(own)Destroy(mesh);
            }
            File.WriteAllText(Path.Combine(pasta,"medidas.txt"),log.ToString());
            if(++kind==6){SessionState.EraseBool(Flag);EditorApplication.Exit(0);return;}
            frame=0;typeof(KxMotos.KxGame).GetMethod("MontarMoto",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,new object[]{kind});
        }catch(Exception e){Debug.LogException(e);SessionState.EraseBool(Flag);EditorApplication.Exit(1);}
    }
    void Foto(KxMotos.MotoController m,Vector3 ponto,Vector3 direcao)
    {
        var camera=Camera.main;var chase=camera.GetComponent<KxMotos.ChaseCamera>();if(chase!=null)chase.enabled=false;
        var marcador=GameObject.CreatePrimitive(PrimitiveType.Sphere);marcador.transform.position=m.leanPivot.TransformPoint(ponto);marcador.transform.localScale=Vector3.one*.009f;
        var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.SetColor("_BaseColor",Color.green);marcador.GetComponent<Renderer>().sharedMaterial=mat;
        var rt=new RenderTexture(800,600,24);rt.Create();var tex=new Texture2D(800,600,TextureFormat.RGB24,false);
        for(int angulo=0;angulo<2;angulo++)
        {
            Vector3 offset=angulo==0?direcao*.6f+Vector3.up*.1f+Vector3.right*.15f:Vector3.right*.65f+Vector3.up*.08f-Vector3.forward*.1f;
            camera.transform.SetPositionAndRotation(marcador.transform.position+offset,Quaternion.LookRotation(-offset));camera.fieldOfView=40;camera.aspect=800f/600f;camera.nearClipPlane=.01f;
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,800,600),0,0);tex.Apply();RenderTexture.active=null;
            File.WriteAllBytes(Path.Combine(pasta,$"moto{kind}_ponteira{angulo}.png"),tex.EncodeToPNG());
        }
        Destroy(marcador);Destroy(mat);Destroy(rt);Destroy(tex);
    }
}
#endif
