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

/// <summary>Exercita o caminho visual real, incluindo grau/RL. Não substitui a inspeção de folgas no Blender.</summary>
public sealed class KxTesteFixacaoGarfo:MonoBehaviour
{
    const string Flag="kx_qa_fixacao_garfo";
    const BindingFlags B=BindingFlags.Instance|BindingFlags.NonPublic;
    static object Call(object o,string n)=>o.GetType().GetMethod(n,B).Invoke(o,null);
    static void Set(object o,string n,float v)=>o.GetType().GetField(n,B).SetValue(o,v);
    sealed class Amostra {public Renderer r;public int indice;public Vector3 local,referencia;public BoneWeight peso;public Matrix4x4[] binds;public Transform[] bones;}
    readonly List<Amostra> amostras=new List<Amostra>();
    readonly StringBuilder csv=new StringBuilder("moto;grau;inclinacao;heave;esterco;erro_axial_m;erro_mesa_m;amostras;resultado\n");
    int falhas,checks;
    public static void Batch()
    {
        PlayerSettings.companyName="kx-validacao-local";PlayerSettings.productName="KxMotos-Fixacao-Garfo";
        KxGame.ModoCidade=false;KxGame.MotoEscolhida=0;SessionState.SetBool(Flag,true);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin(){if(SessionState.GetBool(Flag,false))new GameObject("QA fixação garfo").AddComponent<KxTesteFixacaoGarfo>();}
    static bool Superior(Transform t,Transform steer)
    {
        if(t==null||!t.IsChildOf(steer))return false;
        for(var p=t;p!=null&&p!=steer;p=p.parent){string n=p.name.ToLowerInvariant();if(n.Contains("forks_l")||n.Contains("fork_l")||n.Contains("wheel")||n.Contains("inferior")||p.GetComponent<PecaArticulada>()!=null)return false;}
        return true;
    }
    static Vector3 Ponto(Amostra a)
    {
        if(a.bones==null)return a.r.transform.TransformPoint(a.local);
        Vector3 p=Vector3.zero;void Add(int i,float w){if(w>0)p+=(a.bones[i].localToWorldMatrix*a.binds[i]).MultiplyPoint3x4(a.local)*w;}
        Add(a.peso.boneIndex0,a.peso.weight0);Add(a.peso.boneIndex1,a.peso.weight1);Add(a.peso.boneIndex2,a.peso.weight2);Add(a.peso.boneIndex3,a.peso.weight3);return p;
    }
    void Medir(MotoController m)
    {
        amostras.Clear();
        foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
        {
            if(!(r is MeshRenderer||r is SkinnedMeshRenderer)||!r.enabled||r.forceRenderingOff||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<PecaArticulada>()!=null||r.GetComponent<MotoGarfoFlexivel>()!=null||MotoRodas.Indice(r,m)>=0)continue;
            var sk=r as SkinnedMeshRenderer;var mf=r.GetComponent<MeshFilter>();var mesh=sk!=null?sk.sharedMesh:mf!=null?mf.sharedMesh:null;if(mesh==null||!mesh.isReadable)continue;
            var vs=mesh.vertices;var pesos=sk!=null?mesh.boneWeights:null;var bones=sk!=null?sk.bones:null;var binds=sk!=null?mesh.bindposes:null;
            if(sk==null&&!Superior(r.transform,m.steerPivot))continue;
            for(int i=0;i<vs.Length;i+=Mathf.Max(1,vs.Length/48))
            {
                BoneWeight w=default;
                if(sk!=null)
                {
                    if(pesos.Length!=vs.Length)continue;w=pesos[i];
                    bool Ok(int b,float a)=>a==0||(b<bones.Length&&Superior(bones[b],m.steerPivot));
                    if(!Ok(w.boneIndex0,w.weight0)||!Ok(w.boneIndex1,w.weight1)||!Ok(w.boneIndex2,w.weight2)||!Ok(w.boneIndex3,w.weight3))continue;
                }
                var a=new Amostra{r=r,indice=i,local=vs[i],peso=w,bones=bones,binds=binds};var p=Ponto(a);
                // Plano da mesa inferior: não incluir pinças/slider em renderers agregados.
                if(m.leanPivot.InverseTransformPoint(p).y<m.steerPivot.localPosition.y-.05f)continue;
                a.referencia=m.steerPivot.InverseTransformPoint(p);amostras.Add(a);
            }
        }
    }
    IEnumerator Start()
    {
        while(KxGame.Instance==null||KxGame.Instance.LocalMoto==null)yield return null;
        var e=Rodar();while(true){bool next=false;object value=null;try{next=e.MoveNext();if(next)value=e.Current;}catch(Exception ex){Debug.LogException(ex);falhas++;}if(!next)break;yield return value;}
        Directory.CreateDirectory("Logs/mecanica");File.WriteAllText("Logs/mecanica/fixacao_garfo.csv",csv.ToString());
        Debug.Log("FIXACAO_GARFO "+checks+" poses; "+falhas+" falhas");SessionState.EraseBool(Flag);EditorApplication.Exit(falhas==0?0:1);
    }
    IEnumerator Rodar()
    {
        for(int tipo=0;tipo<KxGame.MotoNomes.Length;tipo++)
        {
            typeof(KxGame).GetMethod("MontarMoto",B).Invoke(KxGame.Instance,new object[]{tipo});yield return null;
            var m=KxGame.Instance.LocalMoto;m.enabled=false;m.input.enabled=false;m.GetComponent<Rigidbody>().isKinematic=true;
            m.ResetTo(Vector3.zero,Quaternion.identity);m.SetParked(false);m.GetComponent<MotoMontagem>().RestaurarTudo();yield return null;
            m.remote=true;Call(m,"Update");Medir(m);bool pneus=MotoRodas.PneuVisivel(m,0)&&MotoRodas.PneuVisivel(m,1);
            foreach(float grau in new[]{-30f,0f,70f,120f,148f})foreach(float lean in new[]{-25f,0f,25f})
            foreach(float heave in new[]{-m.CompressaoVisualMaxima,0f,m.ExtensaoVisualMaxima})foreach(float lockDir in new[]{-1f,0f,1f})
            {
                Set(m,"wheelie",grau);Set(m,"wheelieVel",0);Set(m,"lean",lean);Set(m,"heave",heave);Set(m,"suspArf",grau==0?-5:0);Call(m,"Update");
                m.steerPivot.localRotation=Quaternion.AngleAxis(lockDir*m.batenteDirecao,m.steerAxis.normalized);Call(m,"AtualizarEixosSuspensao");Call(m,"AtualizarBalanca");
                foreach(var c in m.GetComponentsInChildren<MotoCursoVisual>())Call(c,"LateUpdate");foreach(var c in m.GetComponentsInChildren<MotoGarfoFlexivel>())Call(c,"LateUpdate");foreach(var c in m.leanPivot.GetComponentsInChildren<PecaArticulada>())Call(c,"LateUpdate");
                var axis=m.leanPivot.InverseTransformDirection(m.steerPivot.TransformDirection(m.steerAxis)).normalized;float axial=Vector3.Cross(m.DeltaSuspensaoFrente,axis).magnitude,erro=0;
                foreach(var a in amostras)erro=Mathf.Max(erro,Vector3.Distance(a.referencia,m.steerPivot.InverseTransformPoint(Ponto(a))));
                bool ok=axial<.00002f&&erro<.0001f&&amostras.Count>0&&pneus;checks++;if(!ok)falhas++;
                csv.AppendLine(FormattableString.Invariant($"{tipo};{grau};{lean};{heave:F6};{lockDir};{axial:F7};{erro:F7};{amostras.Count};{(ok?"PASSOU":"FALHOU")}"));
            }
            m.remote=false;yield return null;
        }
    }
}
#endif
