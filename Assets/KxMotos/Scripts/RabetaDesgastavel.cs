using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Desgaste cumulativo da traseira por distância de contato, baseado no PG2.
    /// Progressão original 250 m / fator 1..3; corte e fechamento são implementação própria.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class RabetaDesgastavel : MonoBehaviour
    {
        sealed class Peca
        {
            public Renderer renderer; public Mesh fonte;
            public Matrix4x4 paraMoto; public bool[] banco,corpo; public CorteRabeta corte;
            public MeshFilter filtro; public SkinnedMeshRenderer skin;public Vector3[] pose;public Matrix4x4[] pele;
            public Material[] originais,cortados;
        }
        readonly List<Peca> pecas=new List<Peca>();
        readonly List<Vector3> apoio=new List<Vector3>();
        readonly List<float> metalApoio=new List<float>();
        readonly List<Renderer> donosApoio=new List<Renderer>();
        public float MetalNoApoio {get;private set;}=.15f;
        MotoController moto;int tipo;string chave;float inicio,fim,gasto,ultimoAngulo=-100f,ultimoSalvo,tempoSalvar,proximoCorte;
        Vector3 eixo;float limiteZ,minY; Material plastico,espuma;Texture2D poros;
        TampaRabeta tampa;MeshRenderer tampaRenderer;
        bool trocandoPecas;float gastoTroca;
        static readonly SemaphoreSlim vagasCalculo=new SemaphoreSlim(2,2);
        Task calculo;List<Peca> emCalculo;Vector4 planoEmCalculo;CancellationTokenSource cancelarCalculo;
        int quadroPreparo=-1;
        public bool Calculando=>calculo!=null;
        public uint RevisaoVisual {get;private set;}
        public float Gasto => gasto;
        public float Angulo => Mathf.Lerp(inicio,fim,gasto);
        public float AnguloInicial => inicio;
        public float AnguloFinal => fim;
        public int Pecas => pecas.Count;
        public int FacesEspuma {get {int n=tampa!=null?tampa.FacesEspuma:0;foreach(var p in pecas)if(p.corte!=null)n+=p.corte.FacesEspuma;return n;}}
        public int FacesCorte {get {int n=tampa!=null?tampa.Faces:0;foreach(var p in pecas)if(p.corte!=null)n+=p.corte.FacesCorte;return n;}}
        public Vector3 PontoApoio {get;private set;}

        public void Configurar(MotoController m,int kind)
        {
            moto=m;tipo=kind;chave="kx_rabeta_gasta_"+tipo;
            eixo=new Vector3(0f,m.wheelRadius,m.rearContactZ);
            limiteZ=Mathf.Min(-0.18f,m.riderHip.z-0.04f);minY=Mathf.Max(.16f,m.wheelRadius-.08f);
            inicio=155f;float bancoTras=float.MaxValue,bancoAlt=0f;
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Rider>()!=null || MotoRodas.Indice(r,moto)>=0)continue;
                var mf=r.GetComponent<MeshFilter>();Mesh src=mf!=null?mf.sharedMesh:null;Vector3[] pose=null;Matrix4x4[] pele=null;
                // Rejeição conservadora por caixa ANTES de copiar vértices/triângulos.
                // Não usar a caixa em bind pose para malhas com esqueleto.
                if(src!=null&&r is MeshRenderer)
                {
                    var b=src.bounds;var M=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                    float menorZ=float.MaxValue,maiorY=float.MinValue;
                    for(int c=0;c<8;c++)
                    {
                        var p=M.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1)));
                        menorZ=Mathf.Min(menorZ,p.z);maiorY=Mathf.Max(maiorY,p.y);
                    }
                    if(menorZ>=limiteZ||maiorY<=minY)continue;
                }
                var sk=r as SkinnedMeshRenderer;
                if(sk!=null&&sk.sharedMesh!=null&&sk.sharedMesh.isReadable)
                {
                    src=sk.sharedMesh;pose=MotoPecasSlots.PoseSkin(sk);
                    var bones=sk.bones;var binds=src.bindposes;pele=new Matrix4x4[binds.Length];
                    for(int i=0;i<pele.Length;i++)pele[i]=i<bones.Length&&bones[i]!=null?r.transform.worldToLocalMatrix*bones[i].localToWorldMatrix*binds[i]:Matrix4x4.identity;
                }
                if(src==null||!src.isReadable)continue;
                Matrix4x4 mat=m.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                var vertices=pose??src.vertices;bool tem=false;var mats=r.sharedMaterials;var bancos=new bool[src.subMeshCount];var corpos=new bool[src.subMeshCount];var metalVertices=new float[vertices.Length];
                for(int s=0;s<bancos.Length;s++)
                {
                    if(src.GetTopology(s)!=MeshTopology.Triangles)continue;
                    string nome=s<mats.Length&&mats[s]!=null?mats[s].name.ToLowerInvariant():"";
                    bancos[s]=nome.Contains("banco")||nome.Contains("cour")||nome.Contains("seat")||nome.Contains("alcantara");
                    corpos[s]=bancos[s]||nome.Contains("plastic")||nome.Contains("preto")||nome.Contains("pintura")||nome.Contains("carbon")||nome.Contains("metalbody")||nome.Contains("paint");
                    bool macio=bancos[s]||nome.Contains("plastic")||nome.Contains("carbon")||nome.Contains("pintura")||nome.Contains("vidro")||nome.Contains("lanterna")||nome.Contains("borracha");
                    float metal=macio?0f:(nome.Contains("crom")||nome.Contains("metal")||nome.Contains("quadro")||nome.Contains("motor")||nome.Contains("parafuso")||nome.Contains("steel")||nome.Contains("placa"))?1f:.15f;
                    foreach(int index in src.GetTriangles(s))
                    {
                        if(index<0||index>=vertices.Length)throw new System.InvalidOperationException("Malha inválida para desgaste: "+r.name+" / "+src.name+" índice="+index+" vértices="+vertices.Length+" originais="+src.vertexCount);
                        metalVertices[index]=metal;
                        Vector3 p=mat.MultiplyPoint3x4(vertices[index]);
                        if(p.z>=limiteZ||p.y<=minY)continue;
                        tem=true;
                        if(bancos[s]&&p.z<bancoTras){bancoTras=p.z;bancoAlt=p.y;}
                    }
                }
                if(!tem)continue;
                for(int vi=0;vi<vertices.Length;vi++)
                {
                    Vector3 p=mat.MultiplyPoint3x4(vertices[vi]);if(p.z>=limiteZ||p.y<=minY)continue;
                    apoio.Add(p);metalApoio.Add(metalVertices[vi]);donosApoio.Add(r);inicio=Mathf.Min(inicio,DesgasteRua.AnguloContato(p,eixo,m.wheelRadius));
                }
                pecas.Add(new Peca{renderer=r,fonte=src,paraMoto=mat,banco=bancos,corpo=corpos,filtro=mf,originais=mats,skin=sk,pose=pose,pele=pele});
            }
            // Entra 12 cm na parte traseira do banco; a geometria da própria moto define o limite.
            fim=bancoTras<float.MaxValue?DesgasteRua.AnguloContato(new Vector3(0f,bancoAlt,bancoTras+0.12f),eixo,m.wheelRadius):117f;
            inicio=Mathf.Clamp(inicio,45f,145f);fim=Mathf.Clamp(Mathf.Max(inicio+12f,fim),inicio,155f);
            gasto=m.remote?0f:ValorSeguro(PlayerPrefs.GetFloat(chave,0f));ultimoSalvo=gasto;
            AtualizarApoio();if(Application.isPlaying&&gasto>0f){ultimoAngulo=-100f;proximoCorte=0f;}else AtualizarMalhas();
        }
        static float ValorSeguro(float v)=>float.IsNaN(v)||float.IsInfinity(v)?0f:Mathf.Clamp01(v);
        public void Receber(float valor)
        {
            if(moto==null||!moto.remote)return;
            gasto=ValorSeguro(valor);AtualizarApoio();
        }
        public void Restaurar()
        {
            if(moto==null||moto.remote)return;
            ConcluirCalculo(false);
            gasto=0f;AtualizarApoio();AtualizarMalhas();Salvar();PlayerPrefs.Save();
        }
        internal void AcumularContato(float metros)
        {
            if(moto==null||moto.remote||pecas.Count==0)return;
            gasto=DesgasteRua.Avancar(gasto,metros);AtualizarApoio();
        }
        public int MateriaisOriginais(Renderer renderer)
        {
            foreach(var p in pecas)if(p.renderer==renderer)return p.originais.Length;
            return renderer.sharedMaterials.Length;
        }
        public void ReverApoio() { AtualizarApoio(); }
        public void PrepararTroca()
        {
            ConcluirCalculo(false);
            if(trocandoPecas)return;trocandoPecas=true;gastoTroca=gasto;
            foreach(var p in pecas)
            {
                if(p.renderer!=null){if(p.filtro!=null)p.filtro.sharedMesh=p.fonte;if(p.skin!=null)p.skin.sharedMesh=p.fonte;p.renderer.sharedMaterials=p.originais;}
                if(p.corte!=null)Destroy(p.corte.Malha);
            }
            pecas.Clear();apoio.Clear();metalApoio.Clear();donosApoio.Clear();
            if(tampaRenderer!=null){tampaRenderer.gameObject.SetActive(false);Destroy(tampaRenderer.gameObject);}
            if(tampa!=null)Destroy(tampa.Malha);tampa=null;tampaRenderer=null;
        }
        public void AtualizarPecas()
        {
            if(moto==null)return;PrepararTroca();float valor=gastoTroca;Configurar(moto,tipo);
            gasto=valor;trocandoPecas=false;ultimoAngulo=-100f;AtualizarApoio();if(Application.isPlaying&&gasto>0f)proximoCorte=0f;else AtualizarMalhas();
        }
        bool ApoioAtivo(int i) => i<donosApoio.Count && donosApoio[i]!=null && donosApoio[i].enabled && donosApoio[i].gameObject.activeInHierarchy;
        void AtualizarApoio()
        {
            if(apoio.Count==0)return;
            Vector4 plano=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);
            if(gasto<0.00001f)
            {
                float d=float.MaxValue;for(int i=0;i<apoio.Count;i++){if(!ApoioAtivo(i))continue;var p=apoio[i];float x=DesgasteRua.Distancia(plano,p);if(x<d){d=x;PontoApoio=p;MetalNoApoio=metalApoio[i];}}
            }
            else
            {
                // Ponto sobre a seção cortada. X=0 evita raspar no lado errado ao inclinar.
                float melhor=float.MaxValue;Vector3 q=Vector3.zero;
                for(int i=0;i<apoio.Count;i++)
                {
                    if(!ApoioAtivo(i))continue;
                    var p=apoio[i];
                    float d=DesgasteRua.Distancia(plano,p);if(d<0f)continue;
                    float custo=d+Mathf.Abs(p.x)*0.02f;
                    if(custo<melhor){melhor=custo;q=p;MetalNoApoio=metalApoio[i];}
                }
                Vector3 n=new Vector3(plano.x,plano.y,plano.z);
                PontoApoio=q-n*DesgasteRua.Distancia(plano,q);
            }
            moto.DefinirApoioRabeta(Angulo,PontoApoio);
        }
        void FixedUpdate()
        {
            if(moto==null||moto.remote||!moto.Grounded||moto.Crashed||!moto.RabetaNoChao||gasto>=1f)return;
            Vector3 p=moto.leanPivot.TransformPoint(PontoApoio);
            if(!Physics.Raycast(p+Vector3.up*0.18f,Vector3.down,out var hit,0.24f,~(1<<2),QueryTriggerInteraction.Ignore)||hit.normal.y<0.45f||Mathf.Abs(p.y-hit.point.y)>0.035f)return;
            float speed=Vector3.ProjectOnPlane(moto.BodyVelocity,hit.normal).magnitude;
            if(speed<5f/3.6f)return;
            AcumularContato(speed*Time.fixedDeltaTime);
        }
        void LateUpdate()
        {
            if(moto==null)return;
            if(calculo!=null&&calculo.IsCompleted)ConcluirCalculo(true);
            // Prepara apenas a moto local, uma fonte por quadro, antes da primeira raspada.
            if(!moto.remote&&!moto.Guardada&&gasto<=0f&&calculo==null&&quadroPreparo!=Time.frameCount)
                foreach(var p in pecas)if(p.corte==null){PrepararCorte(p);quadroPreparo=Time.frameCount;break;}
            if(apoio.Count>0)moto.DefinirApoioRabeta(Angulo,PontoApoio);
            if(calculo==null&&Time.unscaledTime>=proximoCorte&&(Mathf.Abs(Angulo-ultimoAngulo)>=0.18f||(gasto==0f&&ultimoAngulo!=inicio)||(gasto>=1f&&ultimoAngulo!=fim)))
            {if(gasto>0f)IniciarCalculo();else AtualizarMalhas();proximoCorte=Time.unscaledTime+(moto.remote?.25f:.12f);}
            if(!moto.remote&&Time.unscaledTime>=tempoSalvar&&gasto!=ultimoSalvo){Salvar();tempoSalvar=Time.unscaledTime+3f;}
        }
        Material Interior(string nome,Color cor)
        {
            var mat=new Material(KxShaders.Lit){name=nome};mat.SetColor("_BaseColor",cor);mat.SetFloat("_Smoothness",0.05f);mat.SetFloat("_Cull",0f);
            mat.SetColor("_EmissionColor",cor*.08f);mat.EnableKeyword("_EMISSION");return mat;
        }
        void AtualizarMalhas()
        {
            if(moto==null)return;
            ConcluirCalculo(false);
            ultimoAngulo=Angulo;
            if(tampa!=null)tampa.Secoes.Clear();
            if(tampaRenderer!=null)tampaRenderer.enabled=gasto>0f;
            Vector4 plano=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);
            foreach(var p in pecas)
            {
                if(p.renderer==null)continue;
                var montagem=moto.GetComponent<MotoMontagem>();if(montagem!=null&&montagem.Escondido(p.renderer))continue;
                if(gasto<=0f)
                {
                    if(p.filtro!=null)p.filtro.sharedMesh=p.fonte;
                    if(p.skin!=null)p.skin.sharedMesh=p.fonte;
                    p.renderer.sharedMaterials=p.originais;
                    var custom=moto.GetComponent<MotoPersonalizacao>();
                    p.renderer.enabled=custom==null||!custom.Retirado(p.renderer);continue;
                }
                PrepararCorte(p);
                p.corte.Calcular(plano,true);
                if(p.corte.Modificada)p.corte.AplicarMalha();
                AplicarPeca(p);
                if(tampa==null)CriarMiolo();
                tampa.Secoes.AddRange(p.corte.Secoes);
            }
            if(tampa!=null&&gasto>0f)tampa.Atualizar(plano,Mathf.Max(moto.wheelRadius+.22f,moto.riderHip.y-.27f));
        }
        void PrepararCorte(Peca p)
        {
                if(p.corte==null)
                {
                    p.corte=new CorteRabeta(p.fonte,p.paraMoto,p.banco,limiteZ,minY,p.pose,p.pele,p.corpo);
                    if(plastico==null)
                    {
                        plastico=Interior("Plástico raspado",new Color(0.16f,0.15f,0.14f));espuma=Interior("Espuma do banco",new Color(0.78f,0.57f,0.22f));
                        poros=new Texture2D(64,64,TextureFormat.RGBA32,true){name="Poros da espuma",wrapMode=TextureWrapMode.Repeat};
                        var pixels=new Color32[4096];uint estado=1729;
                        for(int j=0;j<pixels.Length;j++){estado=estado*1664525u+1013904223u;byte x=(byte)(145+(estado>>24)*110/255);pixels[j]=new Color32(x,x,x,255);}
                        poros.SetPixels32(pixels);poros.Apply(true,true);espuma.SetTexture("_BaseMap",poros);plastico.SetTexture("_BaseMap",poros);
                    }
                    var old=p.originais;var mats=new Material[p.fonte.subMeshCount+2];
                    for(int i=0;i<p.fonte.subMeshCount;i++)mats[i]=old[Mathf.Min(i,old.Length-1)];
                    mats[mats.Length-2]=plastico;mats[mats.Length-1]=espuma;
                    p.cortados=mats;
                }
        }
        void AplicarPeca(Peca p)
        {
                if(!p.corte.Modificada){p.renderer.sharedMaterials=p.originais;if(p.filtro!=null)p.filtro.sharedMesh=p.fonte;if(p.skin!=null)p.skin.sharedMesh=p.fonte;return;}
                p.renderer.sharedMaterials=p.cortados;
                if(p.filtro!=null)p.filtro.sharedMesh=p.corte.Malha;
                if(p.skin!=null)p.skin.sharedMesh=p.corte.Malha;
        }
        void CriarMiolo()
        {
            tampa=new TampaRabeta();var go=new GameObject("MioloDaRabeta");go.layer=2;go.transform.SetParent(transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=tampa.Malha;tampaRenderer=go.AddComponent<MeshRenderer>();tampaRenderer.sharedMaterials=new[]{plastico,espuma};
        }
        void IniciarCalculo()
        {
            ultimoAngulo=Angulo;planoEmCalculo=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);emCalculo=new List<Peca>();var montagem=moto.GetComponent<MotoMontagem>();
            foreach(var p in pecas)if(p.renderer!=null&&(montagem==null||!montagem.Escondido(p.renderer))){PrepararCorte(p);emCalculo.Add(p);}
            var trabalhos=new CorteRabeta[emCalculo.Count];for(int i=0;i<trabalhos.Length;i++)trabalhos[i]=emCalculo[i].corte;var plano=planoEmCalculo;
            cancelarCalculo=new CancellationTokenSource();var token=cancelarCalculo.Token;
            calculo=Task.Run(async()=>{await vagasCalculo.WaitAsync(token).ConfigureAwait(false);try{foreach(var c in trabalhos){token.ThrowIfCancellationRequested();c.Calcular(plano,true);}}finally{vagasCalculo.Release();}});
        }
        void ConcluirCalculo(bool aplicar)
        {
            if(calculo==null)return;
            if(!aplicar)
            {
                var tarefa=calculo;var cancelar=cancelarCalculo;cancelar.Cancel();
                // A tarefa só possui arrays/listas privados; descarta-se o resultado sem esperar no gameplay.
                foreach(var p in emCalculo)if(p.corte!=null){if(p.filtro!=null)p.filtro.sharedMesh=p.fonte;if(p.skin!=null)p.skin.sharedMesh=p.fonte;if(p.renderer!=null)p.renderer.sharedMaterials=p.originais;Destroy(p.corte.Malha);p.corte=null;p.cortados=null;}
                calculo=null;emCalculo=null;cancelarCalculo=null;ultimoAngulo=-100f;proximoCorte=0f;
                _=tarefa.ContinueWith(t=>{var falha=t.Exception;cancelar.Dispose();},TaskScheduler.Default);return;
            }
            try{calculo.GetAwaiter().GetResult();}
            catch(System.Exception e){Debug.LogException(e);aplicar=false;ultimoAngulo=-100f;}
            calculo=null;cancelarCalculo.Dispose();cancelarCalculo=null;
            if(aplicar&&moto!=null&&gasto>0f)
            {
                if(tampa==null)CriarMiolo();tampa.Secoes.Clear();tampaRenderer.enabled=true;
                foreach(var p in emCalculo)if(p.renderer!=null){if(p.corte.Modificada)p.corte.AplicarMalha();AplicarPeca(p);tampa.Secoes.AddRange(p.corte.Secoes);}
                tampa.Atualizar(planoEmCalculo,Mathf.Max(moto.wheelRadius+.22f,moto.riderHip.y-.27f));
                RevisaoVisual++;
            }
            emCalculo=null;
        }
        void Salvar(){if(moto!=null&&!moto.remote&&chave!=null){PlayerPrefs.SetFloat(chave,gasto);ultimoSalvo=gasto;}}
        void OnDisable(){ConcluirCalculo(false);Salvar();if(moto!=null&&!moto.remote&&gasto>0f)PlayerPrefs.Save();}
        void OnApplicationPause(bool pause){if(pause){Salvar();if(moto!=null&&!moto.remote)PlayerPrefs.Save();}}
        void OnDestroy()
        {
            ConcluirCalculo(false);
            foreach(var p in pecas)if(p.corte!=null)Destroy(p.corte.Malha);
            if(plastico!=null)Destroy(plastico);if(espuma!=null)Destroy(espuma);
            if(poros!=null)Destroy(poros);
            if(tampa!=null)Destroy(tampa.Malha);
        }
    }
}
