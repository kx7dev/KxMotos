using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        [Serializable]sealed class Calcado
        {
            public Quaternion baseLocal;public Vector3 sola,frente;public float comprimento;[NonSerialized]public Vector3[] amostras;
        }
        [Serializable]sealed class MedidasCalcado{public int versao=1;public string personagem="Mozo_x";public Calcado esquerdo,direito;public float tornozelo,bola,quadril,origem;}
        Calcado calcadoL,calcadoR;
        bool rigPG2;
        static MedidasCalcado calcadoPG2;
        readonly ApoioCache[] apoioPes={new ApoioCache(),new ApoioCache(),new ApoioCache(),new ApoioCache()};
#if UNITY_EDITOR
        public static bool CalibrandoApoios;
        public Vector3 ApoioCalculado(int indice)=>new Vector3(apoioPes[indice].yaw,apoioPes[indice].offset,apoioPes[indice].pitch);
        public string ExportarMedidasCalcado()=>JsonUtility.ToJson(new MedidasCalcado{esquerdo=calcadoL,direito=calcadoR,tornozelo=ankleH,bola=ballH,quadril=hipH,origem=originToSole},true);

        public bool ApoioSolaMontadaEditor(bool direita, out Vector3 sola, out Vector3 apoio)
        {
            float lado = direita ? 1f : -1f;
            var calcado = direita ? calcadoR : calcadoL;
            Transform pe = direita ? footR : footL;
            AlvoPe(moto, false, lado, out var tornozelo, out var orientacao);
            Vector3 pontoLocal = calcado.sola - calcado.frente * ArcoPePilotoMotocaLoko(moto);
            sola = pe.position + pe.rotation * pontoLocal;
            apoio = tornozelo + orientacao * pontoLocal;
            return state == State.Riding && reverseU < .001f
                && (direita ? footDrag < .001f : apoioParado < .001f);
        }
#endif
        sealed class ApoioCache {public MotoController moto;public string variante;public int revisao;public float yaw,offset,pitch;}
        void MedirCalcados()
        {
            bool refazer=false;
#if UNITY_EDITOR
            refazer=CalibrandoApoios;
#endif
            var recurso=rigPG2?null:Resources.Load<TextAsset>("Piloto/contatos_mozo");
            var dados=rigPG2?calcadoPG2:recurso!=null?JsonUtility.FromJson<MedidasCalcado>(recurso.text):null;
            if(!refazer&&dados!=null&&dados.versao==1&&dados.esquerdo!=null&&dados.direito!=null)
            {
                calcadoL=dados.esquerdo;calcadoR=dados.direito;ankleH=dados.tornozelo;ballH=dados.bola;hipH=dados.quadril;originToSole=dados.origem;return;
            }
#if !UNITY_EDITOR
            if (!rigPG2) throw new InvalidOperationException("Calibração do calçado Mozo_x ausente ou inválida no build.");
#endif
            Calcado Medir(Transform foot,Transform ball)
            {
                Quaternion inv=Quaternion.Inverse(foot.rotation);Vector3 frente=Vector3.ProjectOnPlane(ball.position-foot.position,pivot.up).normalized;
                var pontos=new List<Vector3>();
                foreach(var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (skin.sharedMesh == null || !skin.sharedMesh.isReadable) continue;
                    var mesh=new Mesh();skin.BakeMesh(mesh);var vs=mesh.vertices;var pesos=skin.sharedMesh.boneWeights;var bs=skin.bones;
                    // No prefab PG2 a escala de estatura do pai já entra na malha
                    // avaliada. A reaplicação deslocaria a sola medida.
                    var paraMundo = rigPG2 ? Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one)
                        : skin.transform.localToWorldMatrix;
                    for(int i=0;i<vs.Length;i++){var w=pesos[i];int id=w.boneIndex0;if(w.weight0>.65f&&id<bs.Length&&bs[id]!=null&&(bs[id]==foot||bs[id].IsChildOf(foot)))pontos.Add(inv*(paraMundo.MultiplyPoint3x4(vs[i])-foot.position));}Destroy(mesh);
                }
                var amostras=new List<Vector3>();
                // Extremos do calçado real em 26 direções, mais amostras internas da malha.
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){if(x==0&&y==0&&z==0)continue;var dir=new Vector3(x,y,z);float best=float.MinValue;Vector3 p=Vector3.zero;foreach(var v in pontos){float d=Vector3.Dot(v,dir);if(d>best){best=d;p=v;}}amostras.Add(p);}
                amostras.AddRange(pontos);
                Vector3 eixoCima=inv*pivot.up,bola=inv*(ball.position-foot.position);float fundo=float.MaxValue;foreach(var p in pontos)fundo=Mathf.Min(fundo,Vector3.Dot(p,eixoCima));if(pontos.Count==0)fundo=Vector3.Dot(bola,eixoCima)-ballH;
                Vector3 sola=bola+eixoCima*(fundo-Vector3.Dot(bola,eixoCima));
                return new Calcado{baseLocal=Quaternion.LookRotation(inv*frente,inv*pivot.up),sola=sola,frente=inv*frente,comprimento=footLen,amostras=amostras.ToArray()};
            }
            calcadoL=Medir(footL,ballL);calcadoR=Medir(footR,ballR);
            Vector3 solaReal=(footL.position+footL.rotation*calcadoL.sola+footR.position+footR.rotation*calcadoR.sola)*.5f;
            ankleH=Vector3.Dot((footL.position+footR.position)*.5f-solaReal,pivot.up);ballH=Vector3.Dot((ballL.position+ballR.position)*.5f-solaReal,pivot.up);hipH=Vector3.Dot(pelvis.position-solaReal,pivot.up);originToSole=Vector3.Dot(model.position-solaReal,pivot.up);
            if (rigPG2 && !refazer)
                calcadoPG2 = new MedidasCalcado { personagem = "MotocaLoko", esquerdo = calcadoL, direito = calcadoR,
                    tornozelo = ankleH, bola = ballH, quadril = hipH, origem = originToSole };
        }
        Vector3 ContatoPe(MotoController m,bool garupa,float lado)
        {
            var perfil=ErgonomiaDe(m)?.Perfil;
            if(perfil!=null&&perfil.contatosIndividuais!=null&&perfil.contatosIndividuais.Length==4)return perfil.contatosIndividuais[(garupa?2:0)+(lado>0?1:0)];
            Vector3 ponto=garupa?perfil?.contatoGarupa??Vector3.zero:perfil?.contatoPiloto??Vector3.zero;
            if(ponto==Vector3.zero)ponto=garupa?m.GarupaPeg:new Vector3(m.riderPeg.x,m.pegPoint.y+.008f,m.pegPoint.z);
            ponto.x*=lado;return ponto;
        }

        // Correções em metros medidas no cruzamento da sola deformada com o topo
        // da pedaleira ou plataforma original. X é o deslocamento para fora.
        static Vector3 CorrecaoSolaFabrica(int tipo, float lado)
        {
            return tipo switch
            {
                0 => new Vector3(0f, -.0105f, 0f),
                2 => new Vector3(0f, lado < 0f ? .0165f : .016f, 0f),
                3 => new Vector3(0f, -.001f, 0f),
                4 => new Vector3(-.026f, lado < 0f ? .001f : .029f, .008f),
                5 => new Vector3(0f, -.0065f, 0f),
                6 => new Vector3(-.020f, -.004f, .014f),
                7 => new Vector3(0f, -.0105f, 0f),
                8 => new Vector3(0f, -.0135f, .015f),
                _ => Vector3.zero
            };
        }

        void AlvoPe(MotoController m,bool garupa,float lado,out Vector3 tornozelo,out Quaternion rotacao)
        {
            var c=lado<0?calcadoL:calcadoR;
            if(c==null){MedirCalcados();c=lado<0?calcadoL:calcadoR;}
            var raiz=m.leanPivot;
            int indice = (garupa ? 2 : 0) + (lado > 0 ? 1 : 0);
            var tipo = (TipoContatoErgonomico)((int)TipoContatoErgonomico.PePilotoEsquerdo + indice);
            var ergonomia = ErgonomiaDe(m);
            var marcador = ergonomia?.Marcador(tipo);
            var slot = ergonomia?.Escape;
            var cache = apoioPes[indice];
            int revisao = ergonomia?.Revisao ?? 0;
            if(cache.moto!=m||cache.variante!=slot?.exibida||cache.revisao!=revisao)
            {
                cache.moto=m;cache.variante=slot?.exibida;cache.revisao=revisao;cache.yaw=6f;cache.offset=cache.pitch=0;
                var perfil=ergonomia?.Perfil;
                var cfg=slot?.exibida=="nenhuma"?perfil?.pesSemEscape:slot?.exibida=="original"?perfil?.pesOriginais:perfil?.EncaixePara(MotoSlot.Escape,slot?.exibida)?.pes;
                if(cfg!=null&&cfg.configurado){cache.yaw=Mathf.Clamp(cfg.angulos[indice],-24f,22f);cache.offset=Mathf.Clamp(cfg.deslizes[indice],0,.02f);cache.pitch=Mathf.Clamp(cfg.inclinacoes[indice],0,8f);}
#if UNITY_EDITOR
                if(CalibrandoApoios)
                {
                Vector3 contato = ContatoPe(m, garupa, lado);
                var compartilhado=m.GetComponent<GeometriaPecaPes>();if(compartilhado==null)compartilhado=m.gameObject.AddComponent<GeometriaPecaPes>();var obstaculos=compartilhado.Obter(m,slot);float melhor=float.MaxValue;
                // O apoio da sola permanece na pedaleira; só muda o ângulo do calçado e, no máximo,
                // 2 cm ao longo da área de apoio. Peças que invadem essa área são falha de autoria.
                foreach(float offset in new[]{0f,.012f,.02f})foreach(float pitch in new[]{0f,4f,8f})foreach(float yaw in new[]{6f,0f,14f,-8f,22f,-16f,-24f})
                {
                    if(melhor<.000001f)break;
                    Vector3 apoio=contato+Vector3.right*(lado*offset);Quaternion q=Quaternion.Euler(pitch,lado*yaw,0)*Quaternion.Inverse(c.baseLocal);Vector3 ankle=apoio-q*c.sola;
                    float colisao=0;foreach(var p in c.amostras)colisao+=obstaculos.PenetracaoPonto(ankle+q*p,.020f);
                    float custo=colisao*10000f+Mathf.Abs(yaw-6)*.001f+offset*.8f+pitch*.001f;
                    if(custo<melhor){melhor=custo;cache.yaw=yaw;cache.offset=offset;cache.pitch=pitch;}
                }
                }
#endif
            }
            Quaternion baseApoio = marcador != null ? marcador.transform.rotation : raiz.rotation;
            Vector3 apoioMundo = marcador != null ? marcador.transform.position
                : (ergonomia?.Ponto(tipo) ?? raiz.TransformPoint(ContatoPe(m, garupa, lado))) + raiz.right * (lado * cache.offset);
            if (!garupa) apoioMundo += raiz.right * (lado * DeslizePePilotoMotocaLoko(m));
            if (!garupa && rigPG2 && (marcador == null || marcador.GetComponentInParent<PecaInstalada>() == null))
            {
                Vector3 ajuste = CorrecaoSolaFabrica(m.tipoModelo, lado);
                ajuste.x *= lado;
                apoioMundo += raiz.TransformVector(ajuste);
            }
            float pedal = garupa ? 0f : lado > 0f ? pressaoPedal * 9f : -posicaoCambio * 7f;
            float direcaoApoio = marcador != null ? 0f : lado * cache.yaw;
            if (!garupa) direcaoApoio -= lado * GiroCalcanharPilotoMotocaLoko(m, lado);
            float inclinacaoApoio = marcador != null ? 0f : cache.pitch;
            // Articula em torno do contato da sola. Mantém o ângulo de oficina onde há peça substituída.
            float tornozeloDinamico = marcador == null && slot?.exibida is null or "original"
                ? Mathf.Clamp(AnguloCorporal(MolejoCorporal.Regiao.Tornozelo).x, -1.5f, 1.5f) : 0f;
            rotacao = baseApoio * Quaternion.Euler(inclinacaoApoio + pedal + tornozeloDinamico, direcaoApoio, 0f) * Quaternion.Inverse(c.baseLocal);
            tornozelo = apoioMundo - rotacao * c.sola;
            // pedaleira no arco do pé em vez da bola (só onde a perna precisa vir para a frente)
            if (!garupa) tornozelo += rotacao * c.frente * ArcoPePilotoMotocaLoko(m);
        }
        void PernaApoiada(MotoController m,bool garupa,float lado,Transform thigh,Transform calf,Transform foot,Vector3 joelho)
        {
            AlvoPe(m,garupa,lado,out var alvo,out var rot);TwoBone(thigh,calf,foot,alvo,joelho);foot.rotation=rot;
        }
        // Captura somente o escape ativo, na mudança de peça. Nenhuma malha é lida por quadro.
#if UNITY_EDITOR
        internal sealed class VolumeEscape
        {
            struct Superficie {public Arvore arvore;public Bounds b;}
            sealed class Arvore
            {
                struct Tri {public Vector3 a,b,c,min,max,centro,normal;}
                sealed class No {public Vector3 min,max;public int inicio,quantidade;public No a,b;}
                sealed class Comparar:IComparer<Tri>{readonly int eixo;public Comparar(int e){eixo=e;}public int Compare(Tri a,Tri b)=>a.centro[eixo].CompareTo(b.centro[eixo]);}
                static readonly Comparar[] comparadores={new Comparar(0),new Comparar(1),new Comparar(2)};
                readonly Tri[] triangulos;readonly No raiz;
                public Arvore(Vector3[] v,int[] indices)
                {
                    triangulos=new Tri[indices.Length/3];for(int i=0;i<triangulos.Length;i++){var a=v[indices[i*3]];var b=v[indices[i*3+1]];var c=v[indices[i*3+2]];triangulos[i]=new Tri{a=a,b=b,c=c,min=Vector3.Min(a,Vector3.Min(b,c)),max=Vector3.Max(a,Vector3.Max(b,c)),centro=(a+b+c)/3,normal=Vector3.Cross(b-a,c-a).normalized};}if(triangulos.Length>0)raiz=Construir(0,triangulos.Length);
                }
                No Construir(int inicio,int n)
                {
                    var node=new No{inicio=inicio,quantidade=n,min=triangulos[inicio].min,max=triangulos[inicio].max};for(int i=inicio+1;i<inicio+n;i++){node.min=Vector3.Min(node.min,triangulos[i].min);node.max=Vector3.Max(node.max,triangulos[i].max);}if(n<=8)return node;Vector3 d=node.max-node.min;int eixo=d.x>d.y?(d.x>d.z?0:2):(d.y>d.z?1:2);Array.Sort(triangulos,inicio,n,comparadores[eixo]);int metade=n/2;node.a=Construir(inicio,metade);node.b=Construir(inicio+metade,n-metade);return node;
                }
                static float Caixa(Vector3 p,Vector3 min,Vector3 max){float x=Mathf.Max(0,Mathf.Max(min.x-p.x,p.x-max.x)),y=Mathf.Max(0,Mathf.Max(min.y-p.y,p.y-max.y)),z=Mathf.Max(0,Mathf.Max(min.z-p.z,p.z-max.z));return x*x+y*y+z*z;}
                public float ProximoDaSuperficie(Vector3 p,out Vector3 ponto,out Vector3 normal){float d=float.MaxValue;ponto=normal=Vector3.zero;if(raiz!=null)Consultar(raiz,p,ref d,ref ponto,ref normal);return d;}
                void Consultar(No node,Vector3 p,ref float distancia,ref Vector3 ponto,ref Vector3 normal)
                {
                    if(Caixa(p,node.min,node.max)>distancia)return;
                    if(node.a!=null){float da=Caixa(p,node.a.min,node.a.max),db=Caixa(p,node.b.min,node.b.max);var primeiro=da<db?node.a:node.b;var segundo=da<db?node.b:node.a;Consultar(primeiro,p,ref distancia,ref ponto,ref normal);Consultar(segundo,p,ref distancia,ref ponto,ref normal);return;}
                    for(int i=node.inicio;i<node.inicio+node.quantidade;i++){var t=triangulos[i];if(Caixa(p,t.min,t.max)>distancia)continue;var q=Proximo(p,t.a,t.b,t.c);float d=(p-q).sqrMagnitude;if(d<distancia){distancia=d;ponto=q;normal=t.normal;}}
                }
            }
            readonly List<Superficie> superficies=new List<Superficie>();
            readonly bool oscilante;readonly Quaternion giroA,giroB;readonly Vector3 pivo=new Vector3(0,.35f,-.18f);
            public VolumeEscape(MotoController m,MotoMontagem.Slot slot)
            {
                if(slot==null||slot.exibida=="nenhuma")return;
                oscilante=m.GetComponent<MotoMontagem>()?.Tipo==2;float angulo=Mathf.Atan2(.08f,Mathf.Max(.1f,Mathf.Abs(m.rearContactZ-pivo.z)))*Mathf.Rad2Deg;giroA=Quaternion.Euler(angulo,0,0);giroB=Quaternion.Euler(-angulo,0,0);
                var renderers=slot.objeto!=null?slot.objeto.GetComponentsInChildren<Renderer>():slot.originais.ToArray();
                foreach(var r in renderers)
                {
                    if(!r.enabled)continue;var lod=r.GetComponentInParent<LODGroup>();if(slot.objeto!=null&&lod!=null&&Array.IndexOf(lod.GetLODs()[0].renderers,r)<0)continue;
                    Mesh mesh=null;var filtro=r.GetComponent<MeshFilter>();if(filtro!=null)mesh=filtro.sharedMesh;Mesh bake=null;
                    if(r is SkinnedMeshRenderer skin){bake=new Mesh();skin.BakeMesh(bake);mesh=bake;}
                    if(mesh==null||!mesh.isReadable){if(bake!=null)Destroy(bake);continue;}
                    Vector3[] vs=mesh.vertices;var mundo=r.transform.localToWorldMatrix;var art=r.GetComponentInParent<PecaArticulada>();if(art!=null)mundo=art.MatrizNeutra*art.transform.worldToLocalMatrix*mundo;var mat=m.leanPivot.worldToLocalMatrix*mundo;var b=new Bounds();for(int i=0;i<vs.Length;i++){vs[i]=mat.MultiplyPoint3x4(vs[i]);if(i==0)b=new Bounds(vs[i],Vector3.zero);else b.Encapsulate(vs[i]);}superficies.Add(new Superficie{arvore=new Arvore(vs,mesh.triangles),b=b});if(bake!=null)Destroy(bake);
                }
            }
            public float PenetracaoPonto(Vector3 p,float folga)
            {
                float v=PenetracaoBase(p,folga);if(oscilante)v=Mathf.Max(v,Mathf.Max(PenetracaoBase(pivo+giroA*(p-pivo),folga),PenetracaoBase(pivo+giroB*(p-pivo),folga)));return v;
            }
            float PenetracaoBase(Vector3 p,float folga)
            {
                float pior=0;
                foreach(var s in superficies)
                {
                    if(s.b.SqrDistance(p)>.0016f)continue;float minimo=s.arvore.ProximoDaSuperficie(p,out var proximo,out var normal);
                    float distancia=Mathf.Sqrt(minimo);bool dentro=s.b.Contains(p)&&Vector3.Dot(p-proximo,normal)<-.001f;
                    pior=Mathf.Max(pior,dentro?folga+distancia:Mathf.Max(0,folga-distancia));
                }
                return pior;
            }
            static Vector3 Proximo(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
            {
                var ab=b-a;var ac=c-a;var ap=p-a;float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);if(d1<=0&&d2<=0)return a;
                var bp=p-b;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);if(d3>=0&&d4<=d3)return b;float vc=d1*d4-d3*d2;if(vc<=0&&d1>=0&&d3<=0)return a+ab*(d1/(d1-d3));
                var cp=p-c;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);if(d6>=0&&d5<=d6)return c;float vb=d5*d2-d1*d6;if(vb<=0&&d2>=0&&d6<=0)return a+ac*(d2/(d2-d6));float va=d3*d6-d5*d4;if(va<=0&&d4-d3>=0&&d5-d6>=0)return b+(c-b)*((d4-d3)/(d4-d3+d5-d6));float den=va+vb+vc;if(Mathf.Abs(den)<1e-12f)return a;return a+ab*(vb/den)+ac*(vc/den);
            }
        }
#endif
    }
#if UNITY_EDITOR
    internal sealed class GeometriaPecaPes:MonoBehaviour
    {
        string variante;Rider.VolumeEscape volume;
        internal Rider.VolumeEscape Obter(MotoController m,MotoMontagem.Slot slot){if(volume==null||variante!=slot?.exibida){variante=slot?.exibida;volume=new Rider.VolumeEscape(m,slot);}return volume;}
    }
#endif
}
