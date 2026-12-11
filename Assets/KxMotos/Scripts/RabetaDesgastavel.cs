using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Desgaste cumulativo da traseira por distância de contato, baseado no PG2. Cada conjunto montado (rabeta, suporte
    /// de placa e setas) tem o seu, salvo em separado. Primeiro vêm as marcas no ponto que encosta (riscos, brilho, tinta e o que
    /// há embaixo, no shader KxMotos/MotoRealista); passados os primeiros metros a malha começa a ser comida de verdade.
    /// Progressão original 250 m / fator 1..3; corte e fechamento são implementação própria.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class RabetaDesgastavel : MonoBehaviour
    {
        sealed class Peca
        {
            public Renderer renderer; public Mesh fonte;
            public Matrix4x4 paraMoto; public bool[] banco,corpo; public CorteRabeta corte;
            public MeshFilter filtro; public SkinnedMeshRenderer skin;public Vector3[] pose;public Matrix4x4[] pele;
            public Material[] originais,cortados;public float metal;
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
        /// <summary>Até aqui a peça só fica marcada; daí em diante perde material.</summary>
        public const float SoMarcas=.04f;
        bool Corta=>gasto>SoMarcas;
        public float Angulo => Mathf.Lerp(inicio,fim,Mathf.InverseLerp(SoMarcas,1f,gasto));
        public string Chave=>chave;
        public float AnguloInicial => inicio;
        public float AnguloFinal => fim;
        public int Pecas => pecas.Count;
        public int FacesEspuma {get {int n=tampa!=null?tampa.FacesEspuma:0;foreach(var p in pecas)if(p.corte!=null)n+=p.corte.FacesEspuma;return n;}}
        public int FacesCorte {get {int n=tampa!=null?tampa.Faces:0;foreach(var p in pecas)if(p.corte!=null)n+=p.corte.FacesCorte;return n;}}
        public Vector3 PontoApoio {get;private set;}

        public void Configurar(MotoController m,int kind)
        {
            moto=m;tipo=kind;chave=ChaveDe(m,kind);
            eixo=new Vector3(0f,m.wheelRadius,m.rearContactZ);
            limiteZ=Mathf.Min(-0.18f,m.riderHip.z-0.04f);minY=Mathf.Max(.16f,m.wheelRadius-.08f);
            inicio=155f;float bancoTras=float.MaxValue,bancoAlt=0f;
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponentInParent<Rider>()!=null || MotoRodas.Indice(r,moto)>=0 || r.name.StartsWith("KxOptica_",System.StringComparison.Ordinal) || r.name.StartsWith("KxOLED_",System.StringComparison.Ordinal))continue;   // lentes e telas são coladas na peça de que fazem parte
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
                float materialDaPeca=MaterialDaPeca(m,r);
                for(int s=0;s<bancos.Length;s++)
                {
                    if(src.GetTopology(s)!=MeshTopology.Triangles)continue;
                    string nome=s<mats.Length&&mats[s]!=null?mats[s].name.ToLowerInvariant():"";
                    bancos[s]=nome.Contains("banco")||nome.Contains("cour")||nome.Contains("seat")||nome.Contains("alcantara");
                    corpos[s]=bancos[s]||nome.Contains("plastic")||nome.Contains("preto")||nome.Contains("pintura")||nome.Contains("carbon")||nome.Contains("metalbody")||nome.Contains("paint");
                    bool macio=bancos[s]||nome.Contains("plastic")||nome.Contains("carbon")||nome.Contains("pintura")||nome.Contains("vidro")||nome.Contains("lanterna")||nome.Contains("borracha");
                    float metal=materialDaPeca>=0f&&!bancos[s]?(nome.Contains("kx_ref_preto")||nome.Contains("kx_ref_metal")?1f:nome.Contains("placa")?.55f:materialDaPeca):macio?0f:(nome.Contains("crom")||nome.Contains("metal")||nome.Contains("quadro")||nome.Contains("motor")||nome.Contains("parafuso")||nome.Contains("steel")||nome.Contains("placa"))?1f:.15f;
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
                float somaMetal=0f;int nMetal=0;for(int vi=0;vi<vertices.Length;vi+=7){somaMetal+=metalVertices[vi];nMetal++;}
                pecas.Add(new Peca{metal=nMetal>0&&somaMetal/nMetal>.5f?1f:0f,renderer=r,fonte=src,paraMoto=mat,banco=bancos,corpo=corpos,filtro=mf,originais=mats,skin=sk,pose=pose,pele=pele});
            }
            // Entra 12 cm na parte traseira do banco; a geometria da própria moto define o limite.
            fim=bancoTras<float.MaxValue?DesgasteRua.AnguloContato(new Vector3(0f,bancoAlt,bancoTras+0.12f),eixo,m.wheelRadius):117f;
            inicio=Mathf.Clamp(inicio,45f,145f);fim=Mathf.Clamp(Mathf.Max(inicio+12f,fim),inicio,155f);
            gasto=m.remote?0f:ValorSeguro(PlayerPrefs.GetFloat(chave,0f));ultimoSalvo=gasto;
            AtualizarApoio();marcado=-1f;if(Application.isPlaying&&Corta){ultimoAngulo=-100f;proximoCorte=0f;}else AtualizarMalhas();
        }
        /// <summary>0 = plástico, 1 = metal, -1 = decidir pelo nome do material. Rabeta, setas e suporte de placa são plásticos; o que
        /// fica no chassi sob eles é estrutura metálica parafusada em bandeja plástica.</summary>
        static float MaterialDaPeca(MotoController m,Renderer r)
        {
            var tag=r.GetComponentInParent<PecaInstalada>();if(tag!=null)return tag.slot==MotoSlot.Rabeta||tag.slot==MotoSlot.Placa?1f:-1f;
            var mo=m.GetComponent<MotoMontagem>();if(mo?.Particao==null)return -1f;
            if(mo.Pertence(r,MotoSlot.Rabeta)||mo.Pertence(r,MotoSlot.Placa)||mo.Pertence(r,MotoSlot.SetasTras))return 0f;
            if(mo.Pertence(r,MotoSlot.Bagagem))return .7f;return mo.Pertence(r,MotoSlot.Escape)?1f:m.modeloPG2?.6f:-1f;
        }
        /// <summary>Uma chave por conjunto traseiro montado: peça nova não herda desgaste e a antiga, ao voltar, volta gasta.</summary>
        static string ChaveDe(MotoController m,int kind)
        {
            string k="kx_rabeta_gasta_"+kind,s="";var mo=m.GetComponent<MotoMontagem>();
            // na Africa Twin o bagageiro encosta antes da rabeta: também é outro conjunto
            if(mo!=null)foreach(var t in kind==7?new[]{MotoSlot.Rabeta,MotoSlot.Placa,MotoSlot.Bagagem}:new[]{MotoSlot.Rabeta,MotoSlot.Placa}){var x=mo.Encontrar(t);if(x!=null&&x.exibida!="original"||x!=null&&x.suprimida)s+="_"+(x.suprimida?"fora":x.exibida);else if(x!=null)s+="_";}
            return s.Trim('_').Length==0?k:k+s;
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
        /// <summary>Metros raspados neste passo, vindos do contato medido (MotoRaspagem). Carga, piso e material da ponta contam.</summary>
        public void Raspou(float metros,float carga,float abrasao)
        {
            if(moto==null||moto.remote||metros<=0f||gasto>=1f)return;
            AcumularContato(metros*Mathf.Lerp(.55f,1.45f,Mathf.Clamp01(carga))*Mathf.Clamp(abrasao,0f,1.5f)*Mathf.Lerp(1.1f,.4f,MetalNoApoio));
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
            if(trocandoPecas)return;trocandoPecas=true;Salvar();gastoTroca=gasto;LimparMarcas();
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
            if(moto==null)return;PrepararTroca();float valor=gastoTroca;Configurar(moto,tipo);   // lê o desgaste do conjunto que entrou
            if(moto.remote)gasto=valor;trocandoPecas=false;ultimoAngulo=-100f;AtualizarApoio();if(Application.isPlaying&&Corta)proximoCorte=0f;else AtualizarMalhas();
        }
        bool ApoioAtivo(int i) => i<donosApoio.Count && donosApoio[i]!=null && donosApoio[i].enabled && donosApoio[i].gameObject.activeInHierarchy;
        void AtualizarApoio()
        {
            if(apoio.Count==0)return;
            Vector4 plano=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);
            if(!Corta)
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
        void LateUpdate()
        {
            if(moto==null)return;
            if(calculo!=null&&calculo.IsCompleted)ConcluirCalculo(true);
            // Prepara apenas a moto local, uma fonte por quadro, antes da primeira raspada.
            if(!moto.remote&&!moto.Guardada&&!Corta&&calculo==null&&quadroPreparo!=Time.frameCount)
                foreach(var p in pecas)if(p.corte==null){PrepararCorte(p);quadroPreparo=Time.frameCount;break;}
            if(apoio.Count>0)moto.DefinirApoioRabeta(Angulo,PontoApoio);
            if(calculo==null&&Time.unscaledTime>=proximoCorte&&(Mathf.Abs(Angulo-ultimoAngulo)>=0.18f||(!Corta&&ultimoAngulo!=inicio)||(gasto>=1f&&ultimoAngulo!=fim)))
            {if(Corta)IniciarCalculo();else AtualizarMalhas();proximoCorte=Time.unscaledTime+(moto.remote?.25f:.12f);}
            Marcar();
            if(!moto.remote&&Time.unscaledTime>=tempoSalvar&&gasto!=ultimoSalvo){Salvar();tempoSalvar=Time.unscaledTime+3f;}
        }
        // ------------------------------------------------------------------ marcas no ponto que encosta
        static readonly int idRaspa=Shader.PropertyToID("_Raspa"),idPlano=Shader.PropertyToID("_RaspaPlano"),idSob=Shader.PropertyToID("_RaspaSob"),idMotos=Shader.PropertyToID("_KxMotosInv");
        static readonly Matrix4x4[] matrizes=new Matrix4x4[16];static readonly RabetaDesgastavel[] vagas=new RabetaDesgastavel[16];static int quadroMatrizes=-1;
        int vaga=-1;float marcado=-1f;int revisaoPintura=-1;Vector4 planoMarcado;MaterialPropertyBlock bloco;
        /// <summary>Avanço das marcas 0..1 (cresce rápido nos primeiros metros).</summary>
        public float AvancoMarcas=>Mathf.Sqrt(gasto);
        public int RenderersMarcados {get;private set;}
        void Marcar()
        {
            var pintura=moto.GetComponent<MotoPersonalizacao>();int rev=pintura!=null?pintura.RevisaoVisual:0;
            if(gasto<=.0002f){if(marcado>0f)LimparMarcas();marcado=0f;revisaoPintura=rev;return;}
            if(vaga<0){for(int i=0;i<vagas.Length;i++)if(vagas[i]==null){vaga=i;vagas[i]=this;break;}if(vaga<0)return;marcado=-1f;}
            matrizes[vaga]=moto.leanPivot.worldToLocalMatrix;
            if(quadroMatrizes!=Time.frameCount){quadroMatrizes=Time.frameCount;for(int i=0;i<vagas.Length;i++)if(vagas[i]!=null&&vagas[i].moto!=null&&vagas[i].moto.leanPivot!=null)matrizes[i]=vagas[i].moto.leanPivot.worldToLocalMatrix;Shader.SetGlobalMatrixArray(idMotos,matrizes);}
            float x=AvancoMarcas;if(rev==revisaoPintura&&Mathf.Abs(x-marcado)<.004f&&marcado>=0f)return;
            marcado=x;revisaoPintura=rev;bloco??=new MaterialPropertyBlock();RenderersMarcados=0;
            // o plano fica preso ao trecho mais gasto: a marca é do ponto de contato, não da peça inteira
            planoMarcado=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);float menor=float.MaxValue;for(int i=0;i<apoio.Count;i++)if(ApoioAtivo(i))menor=Mathf.Min(menor,DesgasteRua.Distancia(planoMarcado,apoio[i]));
            if(!Corta&&menor<float.MaxValue)planoMarcado.w-=menor;float faixa=Mathf.Lerp(.006f,.055f,x);
            foreach(var p in pecas)
            {
                if(p.renderer==null)continue;bool perto=false;for(int i=0;i<apoio.Count&&!perto;i++)perto=donosApoio[i]==p.renderer&&DesgasteRua.Distancia(planoMarcado,apoio[i])<faixa*1.6f;
                int n=p.renderer.sharedMaterials.Length;if(perto)RenderersMarcados++;
                for(int s=0;s<n;s++)
                {
                    bool macia=s<p.banco.Length&&p.banco[s];var m=p.renderer.sharedMaterials[s];if(m==null||!m.HasProperty(idRaspa))continue;
                    p.renderer.GetPropertyBlock(bloco,s);bloco.SetVector(idRaspa,new Vector4(perto?x:0f,faixa,p.metal,vaga));bloco.SetVector(idPlano,planoMarcado);
                    bloco.SetColor(idSob,macia?new Color(.52f,.40f,.19f):p.metal>.5f?new Color(.48f,.47f,.46f):new Color(.175f,.17f,.165f));p.renderer.SetPropertyBlock(bloco,s);
                }
            }
        }
#if UNITY_EDITOR
        public string DiagnosticoMarcas(){float a=float.MaxValue,b=float.MinValue;for(int i=0;i<apoio.Count;i++)if(ApoioAtivo(i)){float d=DesgasteRua.Distancia(planoMarcado,apoio[i]);a=Mathf.Min(a,d);b=Mathf.Max(b,d);}return $"[vaga {vaga} marcado {marcado:F3} peças {pecas.Count} apoio {apoio.Count} dist {a:F3}..{b:F3}]";}
#endif
        void LimparMarcas()
        {
            if(bloco!=null)foreach(var p in pecas)
            {
                if(p.renderer==null)continue;int n=p.renderer.sharedMaterials.Length;
                for(int s=0;s<n;s++){p.renderer.GetPropertyBlock(bloco,s);if(bloco.isEmpty)continue;bloco.SetVector(idRaspa,new Vector4(0f,.01f,0f,0f));p.renderer.SetPropertyBlock(bloco,s);}
            }
            marcado=-1f;RenderersMarcados=0;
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
            if(tampaRenderer!=null)tampaRenderer.enabled=Corta;
            Vector4 plano=DesgasteRua.Plano(Angulo,eixo,moto.wheelRadius);
            foreach(var p in pecas)
            {
                if(p.renderer==null)continue;
                var montagem=moto.GetComponent<MotoMontagem>();if(montagem!=null&&montagem.Escondido(p.renderer))continue;
                if(!Corta)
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
            if(tampa!=null&&Corta)tampa.Atualizar(plano,Mathf.Max(moto.wheelRadius+.22f,moto.riderHip.y-.27f));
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
            if(aplicar&&moto!=null&&Corta)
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
            if(vaga>=0&&vagas[vaga]==this)vagas[vaga]=null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar(){System.Array.Clear(vagas,0,vagas.Length);quadroMatrizes=-1;}
    }
}
