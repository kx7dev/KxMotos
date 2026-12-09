using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Peças móveis identificadas pela geometria já encaixada. Rodas e piloto são independentes.
    /// O garfo acompanha o curso ao longo da coluna; a balança articula no pivô diante do eixo traseiro.</summary>
    [DefaultExecutionOrder(110)]
    public sealed class MotoCursoVisual : MonoBehaviour
    {
        public static bool ModoAutoria;
        struct Peca {public Transform t;public Vector3 pos;public Quaternion rot;public bool frente;}
        readonly List<Peca> pecas=new List<Peca>();MotoController moto;
        sealed class Flexao
        {
            public Transform t;public Mesh malha;public Vector3[] baseVertices,vertices;public float[] pesos;public Vector3 ultimoDelta=Vector3.one*999f;
        }
        readonly List<Flexao> flexoes=new List<Flexao>();
        public int PecasMoveis => pecas.Count;
        public void Configurar(MotoController m)
        {
            moto=m;
            if(ModoAutoria)return;
            var autoradas=new HashSet<Transform>();var perfil=m.GetComponent<MotoMontagem>()?.Perfil;
            if(perfil!=null)foreach(var p in perfil.originais)if(p.cursoAutorado){var t=MotoOficinaPerfil.Resolver(m.leanPivot,p.caminho);if(t!=null)autoradas.Add(t);}
            float raioPneu=.3f,meiaLargura=.055f;
            if(m.wheelVisuals!=null&&m.wheelVisuals.Length>0&&m.wheelVisuals[0]!=null)
            foreach(var r in m.wheelVisuals[0].GetComponentsInChildren<Renderer>())
            {
                bool pneu=false;foreach(var mat in r.sharedMaterials)if(mat!=null)
                {string nome=mat.name.ToLowerInvariant();if(nome.Contains("pneu")||nome.Contains("tyre")||nome.Contains("tire"))pneu=true;}
                if(!pneu)continue;raioPneu=r.bounds.size.y*.5f;meiaLargura=r.bounds.size.x*.5f;break;
            }
            var ossos=new HashSet<Transform>();
            // A BMW conserva os ossos do garfo telescópico e da balança. Move a pose,
            // evitando deslocar só a carenagem externa do amortecedor.
            foreach(var t in m.leanPivot.GetComponentsInChildren<Transform>())
            {
                string nome=t.name.ToLowerInvariant();
                bool frente=nome.StartsWith("forks_l_")||nome.StartsWith("fork_l_");
                bool tras=nome.StartsWith("swingarm_");
                if(!frente&&!tras)continue;
                if(tras&&m.BalancaTras!=null)continue;   // a balança pivota sozinha (MotoBalanca)
                ossos.Add(t);pecas.Add(new Peca{t=t,pos=t.localPosition,rot=t.localRotation,frente=frente});
            }
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(autoradas.Contains(r.transform))continue;
                if(!r.enabled||!(r is MeshRenderer||r is SkinnedMeshRenderer)||r.GetComponentInParent<Rider>()!=null||r.GetComponentInParent<PecaArticulada>()!=null||r.GetComponentInParent<MotoGarfoFlexivel>()!=null||(m.BalancaTras!=null&&r.transform.IsChildOf(m.BalancaTras)))continue;
                bool roda=false;foreach(var w in m.wheelVisuals)if(w!=null&&(r.transform==w||r.transform.IsChildOf(w))){roda=true;break;}
                if(roda)continue;
                // Em rigs a roda pode usar ossos do eixo sem ser filha dele.
                // O skinning já acompanha esses ossos; mover seu renderer soma
                // outro movimento e altera a referência da pose/caixa.
                if(r is SkinnedMeshRenderer rodaSkin)
                {
                    bool ossoRoda=false;
                    foreach(var osso in rodaSkin.bones)
                    {
                        if(osso==null)continue;
                        foreach(var w in m.wheelVisuals)if(w!=null&&osso.IsChildOf(w)){ossoRoda=true;break;}
                        if(ossoRoda)break;
                    }
                    if(ossoRoda)continue;
                }
                // Na XJ o paralama está na mesma malha que cabos e partes altas do garfo.
                // Só mover renderers pequenos deixava o pneu subir sozinho para dentro dele.
                if(r is MeshRenderer&&r.name.StartsWith("forks_l"))
                {
                    var mf=r.GetComponent<MeshFilter>();
                    if(mf!=null&&mf.sharedMesh!=null&&mf.sharedMesh.isReadable)
                    {
                        var malha=Instantiate(mf.sharedMesh);malha.name+="_curso";malha.MarkDynamic();mf.sharedMesh=malha;
                        var vs=malha.vertices;var pesos=new float[vs.Length];var mat=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                        Vector3 centro=m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position);var inversa=mat.inverse;
                        for(int i=0;i<vs.Length;i++)
                        {
                            Vector3 p=mat.MultiplyPoint3x4(vs[i]),q=p-centro;float d=new Vector2(q.y,q.z).magnitude;
                            // Corrige a folga do arco importado, preservando pinças/partes laterais.
                            if(Mathf.Abs(q.x)<meiaLargura*.7f&&q.y>raioPneu*.65f&&Mathf.Abs(q.z)<raioPneu*.95f&&d>raioPneu*.78f&&d<raioPneu+.022f)
                            {float k=(raioPneu+.022f)/d;q.y*=k;q.z*=k;vs[i]=inversa.MultiplyPoint3x4(centro+q);}
                            pesos[i]=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.74f,.92f,p.y));
                        }
                        malha.vertices=vs;malha.RecalculateBounds();
                        flexoes.Add(new Flexao{t=r.transform,malha=malha,baseVertices=vs,vertices=new Vector3[vs.Length],pesos=pesos});continue;
                    }
                }
                if(r is SkinnedMeshRenderer skin&&skin.sharedMesh!=null&&skin.sharedMesh.isReadable&&ossos.Count>0)
                {
                    var bones=skin.bones;var usados=new HashSet<int>();
                    foreach(var peso in skin.sharedMesh.boneWeights)
                    {
                        if(peso.weight0>.001f)usados.Add(peso.boneIndex0);if(peso.weight1>.001f)usados.Add(peso.boneIndex1);
                        if(peso.weight2>.001f)usados.Add(peso.boneIndex2);if(peso.weight3>.001f)usados.Add(peso.boneIndex3);
                    }
                    bool jaMove=false;foreach(int index in usados)if(index<bones.Length&&ossos.Contains(bones[index])){jaMove=true;break;}
                    if(jaMove)continue;
                }
                Bounds b=r.bounds;Vector3 min=m.leanPivot.InverseTransformPoint(b.min),max=m.leanPivot.InverseTransformPoint(b.max);
                string nome="";for(var t=r.transform;t!=null&&t!=m.leanPivot;t=t.parent)nome+=t.name.ToLowerInvariant()+"/";
                // Proximidade da roda sozinha também selecionava peças do
                // motor/quadro da Twister e um suporte fixo da PCX.
                bool frente=MotoParalamaDivisao.OrigemVira(r.transform,m)&&min.z>m.frontContactZ-0.40f&&max.z<m.frontContactZ+0.43f&&min.y<0.57f&&max.y<0.86f&&max.x-min.x<0.66f;
                bool tras=!frente&&min.z<m.rearContactZ+0.2f&&max.z<-0.08f&&max.y<0.63f&&min.y>0.17f&&
                    (nome.Contains("balan")||nome.Contains("swing")||nome.Contains("chain")||nome.Contains("corrente")||nome.Contains("amortec"));
                if(frente||tras)pecas.Add(new Peca{t=r.transform,pos=r.transform.localPosition,rot=r.transform.localRotation,frente=frente});
            }
        }
        void LateUpdate()
        {
            if(moto==null||moto.leanPivot==null)return;
            foreach(var p in pecas)
            {
                if(p.t==null||p.t.parent==null)continue;
                p.t.localPosition=p.pos;p.t.localRotation=p.rot;
                if(p.frente)p.t.position+=moto.leanPivot.TransformVector(moto.DeltaSuspensaoFrente);
                else
                {
                    float comprimento=Mathf.Max(0.35f,-0.12f-moto.rearContactZ);
                    // giro positivo em X sobe o que fica atrás do pivô: o braço acompanha o eixo
                    float a=Mathf.Atan2(moto.DeltaSuspensaoTras.y,comprimento)*Mathf.Rad2Deg;
                    p.t.RotateAround(moto.leanPivot.TransformPoint(new Vector3(0f,moto.wheelRadius+0.10f,-0.12f)),moto.leanPivot.right,a);
                }
            }
            foreach(var f in flexoes)
            {
                if(f.t==null)continue;
                Vector3 delta=f.t.InverseTransformVector(moto.leanPivot.TransformVector(moto.DeltaSuspensaoFrente));
                if((delta-f.ultimoDelta).sqrMagnitude<0.00000001f)continue;
                for(int i=0;i<f.vertices.Length;i++)f.vertices[i]=f.baseVertices[i]+delta*f.pesos[i];
                f.malha.vertices=f.vertices;f.malha.RecalculateBounds();f.ultimoDelta=delta;
            }
        }
        void OnDestroy(){foreach(var f in flexoes)if(f.malha!=null)Destroy(f.malha);}
    }
}
