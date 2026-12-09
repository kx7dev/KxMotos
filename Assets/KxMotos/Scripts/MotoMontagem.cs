using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    [DefaultExecutionOrder(470)]
    public sealed class MotoMontagem : MonoBehaviour
    {
        public sealed class Variante { public string id,nome,descricao; public Variante(string i,string n,string d){id=i;nome=n;descricao=d;} }
        public sealed class Slot
        {
            public MotoSlot tipo;public string nome;public Bounds volume;public readonly List<Renderer> originais=new List<Renderer>();
            public readonly List<Variante> variantes=new List<Variante>();
            internal Dictionary<string,GameObject[]> variantesNativas;
            public string instalada="original",exibida="original";public GameObject objeto;
            // A escolha permanece salva quando o conjunto que a suporta é retirado.
            public bool suprimida;
        }
        [Serializable] public class Montagem { public int slot;public string variante; }
        [Serializable] class Arquivo {public int versao=1;public List<Montagem> montagens=new List<Montagem>();}
        public readonly List<Slot> Slots=new List<Slot>();
        public readonly List<MotoOficinaPerfil.Original> Extracao=new List<MotoOficinaPerfil.Original>();
        public MotoOficinaPerfil Perfil {get;private set;}
        readonly Dictionary<string,Material[]> materiaisOriginais=new Dictionary<string,Material[]>();
        readonly List<Mesh> malhas=new List<Mesh>();
        readonly Dictionary<Renderer,Slot> donos=new Dictionary<Renderer,Slot>();
        MotoController moto;int tipo;Vector3 bocaOriginal,dirOriginal;float raioOriginal;bool sujo;float salvarEm;
        Material metalConexao;
        bool atualizarRabeta;
        MotoErgonomia ergonomia;
        public int Revisao {get;private set;}
        public bool EmPrevia {get {foreach(var s in Slots)if(s.instalada!=s.exibida)return true;return false;}}
        public int Tipo=>tipo;
        internal void Recolher(Mesh malha) => malhas.Add(malha);
        string chaveMontagem;
        static readonly string[] Nomes={"Escapamento","Bolha","Frente","Rabeta","Placa e suporte","Retrovisores","Paralama"};

        public void Configurar(MotoController m,int kind)
        {
            GravarAgora();foreach(var mesh in malhas)if(mesh!=null)Destroy(mesh);malhas.Clear();Slots.Clear();donos.Clear();atualizarRabeta=false;
            moto=m;tipo=kind;bocaOriginal=m.leanPivot.InverseTransformPoint(m.exhaust.transform.position);dirOriginal=m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward).normalized;raioOriginal=m.exhaust.raioBoca;
            chaveMontagem=(m.modeloPG2?"kx_pg2_montagem_":"kx_montagem_")+kind;
            if(!m.remote&&m.engineAudio!=null)m.engineAudio.MakeSpatial(2f,130f);
            materiaisOriginais.Clear();foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())if(r is MeshRenderer||r is SkinnedMeshRenderer)materiaisOriginais[MotoOficinaPerfil.Caminho(r.transform,m.leanPivot)]=r.sharedMaterials;
            // As importações novas já têm divisão integral autorada no Blender.
            // A preparação dos encaixes deve usar essas peças, sem recortá-las outra vez.
            Perfil=m.modeloPG2||MotoOficinaPerfil.Preparando&&kind<6?null:MotoOficinaPerfil.Para(kind);Extracao.Clear();
            if(Perfil==null&&!MotoOficinaPerfil.Preparando&&!m.modeloPG2){Debug.LogError("Oficina: perfil individual ausente para "+KxGame.MotoNomes[kind]);return;}
            var grupos=new Dictionary<MotoSlot,List<Renderer>>();
            if(m.modeloPG2)MotoImportadaPG2.GruposOficina(m,grupos);
            else if(Perfil!=null)Perfil.Aplicar(m,grupos);
            else MotoPecasSlots.Separar(m,kind,grupos,malhas,Extracao);
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())if(r is MeshRenderer||r is SkinnedMeshRenderer)materiaisOriginais[MotoOficinaPerfil.Caminho(r.transform,m.leanPivot)]=r.sharedMaterials;
            var retrovisoresPG2=m.modeloPG2?MotoImportadaPG2.RetrovisoresDaOrigem(m):null;
            foreach(MotoSlot t in Enum.GetValues(typeof(MotoSlot)))
            {
                var nativas=t==MotoSlot.Retrovisores?retrovisoresPG2:null;
                var lista=grupos[t];if(lista.Count==0&&(nativas==null||nativas.Count==0))continue;
                var s=new Slot{tipo=t,nome=Nomes[(int)t]};s.originais.AddRange(lista);bool primeiro=true;
                s.variantesNativas=nativas;
                foreach(var r in lista)
                {
                    donos[r]=s;Bounds b=VolumeLocal(r,m.leanPivot);if(primeiro){s.volume=b;primeiro=false;}else s.volume.Encapsulate(b);
                }
                s.variantes.Add(new Variante("original","Original","Peça de fábrica desta moto"));
                s.variantes.Add(new Variante("nenhuma","Sem "+s.nome.ToLowerInvariant(),"Retira a peça; mantém a estrutura e os comandos"));
                if(t==MotoSlot.Escape)
                {
                    foreach(var p in OficinaCatalogo.Escapes)if(p.Aceita(kind))Adicionar(s,p.id,p.nome,"Geometria autoral · encaixe para "+KxGame.MotoNomes[kind]);
                }
                if(t==MotoSlot.Bolha){s.variantes.Add(new Variante("alta","Touring alta","Mesmo encaixe inferior, perfil mais alto"));s.variantes.Add(new Variante("baixa","Racing baixa","Perfil rebaixado com a base original"));}
                if(t==MotoSlot.Frente&&(kind==1||kind==4))
                {Adicionar(s,"frente_bolinha","Farol redondo","Conjunto clássico com suporte de direção");Adicionar(s,"frente_hornet","Máscara esportiva","Farol e carenagem compactos");Adicionar(s,"frente_titan160","Frente 160","Conjunto de farol compacto");Adicionar(s,"frente_spedy","Frente Spedy","Carenagem esportiva com farol");}
                if(t==MotoSlot.Frente&&kind!=1&&kind!=4)
                s.variantes.Add(new Variante("compacta","Frente compacta","Perfil compacto com fixações originais"));
                if(t==MotoSlot.Rabeta)s.variantes.Add(new Variante("compacta","Rabeta compacta","Perfil inferior encurtado, banco e junções preservados"));
                if(t==MotoSlot.Placa){Adicionar(s,"placa_curta","Eliminador curto","Suporte compacto sob a rabeta");Adicionar(s,"placa_longa","Suporte longo","Suporte e acabamento traseiro");}
                if(t==MotoSlot.Retrovisores){Adicionar(s,"retrovisor_01","Clássicos","Par com hastes e fixação original");Adicionar(s,"retrovisor_02","Esportivos","Par compacto com hastes");Adicionar(s,"retrovisor_06","Perfil angular","Par com espelhos angulares");}
                if(t==MotoSlot.Paralama){Adicionar(s,"paralama_curto","Paralama curto","Largura ajustada ao pneu desta moto");Adicionar(s,"paralama_custom","Paralama custom","Perfil alternativo com folga do pneu");}
                bool calibrando=false;
#if UNITY_EDITOR
                calibrando=Rider.CalibrandoApoios;
#endif
                if(m.modeloPG2||!MotoOficinaPerfil.Preparando)s.variantes.RemoveAll(v=>v.id!="original"&&v.id!="nenhuma"&&(Perfil?.EncaixePara(t,v.id)==null||t==MotoSlot.Escape&&!calibrando&&Perfil.EncaixePara(t,v.id).pes?.configurado!=true));
                if(nativas!=null)
                    foreach(var id in nativas.Keys)
                        s.variantes.Add(new Variante(id,"Retrovisor "+char.ToUpperInvariant(id[id.Length-1]),"Par da própria moto no Projeto Grau 2"));
                Slots.Add(s);
            }
            ergonomia = GetComponent<MotoErgonomia>() ?? gameObject.AddComponent<MotoErgonomia>();
            ergonomia.Vincular(moto, this);
            Revisao++;
        }
        static void Adicionar(Slot s,string id,string nome,string descricao){if(Resources.Load<GameObject>("Pecas/Modelos/"+id)!=null)s.variantes.Add(new Variante(id,nome,descricao));}
        public Slot Encontrar(MotoSlot t)=>Slots.Find(s=>s.tipo==t);
        public bool Escondido(Renderer r)=>donos.TryGetValue(r,out var s)&&(s.exibida!="original"||s.suprimida);
        public bool Pertence(Renderer r,MotoSlot t)=>donos.TryGetValue(r,out var s)&&s.tipo==t;
        public bool Valida(Slot s,string id)=>s!=null&&s.variantes.Exists(v=>v.id==id);
        bool FrenteSuportaAcessorios()
        {
            var frente=Encontrar(MotoSlot.Frente);
            return frente==null||frente.exibida=="original"||frente.exibida=="compacta";
        }
        public bool Compativel(Slot s,string id)=>Valida(s,id)&&
            !(s.tipo==MotoSlot.Bolha&&id!="nenhuma"&&Perfil!=null&&Perfil.bolhaDependeFrente&&!FrenteSuportaAcessorios())&&
            !(s.tipo==MotoSlot.Retrovisores&&id=="original"&&Perfil!=null&&Perfil.retrovisoresOriginaisDependemFrente&&!FrenteSuportaAcessorios());
        public void Carregar()
        {
            if(moto.remote)return;
            bool legado=!moto.modeloPG2&&!PlayerPrefs.HasKey(chaveMontagem);
            try
            {
                var a=JsonUtility.FromJson<Arquivo>(PlayerPrefs.GetString(chaveMontagem,"{}"));
                if(a?.montagens!=null&&a.versao==1)foreach(var e in a.montagens){var s=Encontrar((MotoSlot)e.slot);string id=e.slot==(int)MotoSlot.Escape?OficinaCatalogo.MigrarEscape(e.variante,tipo):e.variante;if(Valida(s,id)){s.instalada=id;Mostrar(s,id);}}
            }catch(ArgumentException){}
            if(legado)
            {
                var cor=moto.GetComponent<MotoPersonalizacao>();
                foreach(var t in new[]{MotoSlot.Escape,MotoSlot.Placa}){var s=Encontrar(t);if(s!=null&&cor!=null&&cor.GrupoRetiradoLegado(t==MotoSlot.Escape)){Mostrar(s,"nenhuma");s.instalada="nenhuma";sujo=true;}}
            }
            NormalizarDependencias();
            FinalizarMudanca(false);
        }
        public void Prever(Slot s,string id){if(!Compativel(s,id))return;Mostrar(s,id);FinalizarMudanca(false);}
        public void CancelarPrevia(){bool mudou=false;foreach(var s in Slots)if(s.exibida!=s.instalada){Mostrar(s,s.instalada);mudou=true;}if(mudou)FinalizarMudanca(false);}
        public void Instalar(Slot s,string id)
        {
            if(!Compativel(s,id)||moto.remote)return;
            if(s.exibida!=id)Mostrar(s,id);s.instalada=id;NormalizarDependencias();Revisao++;sujo=true;salvarEm=Time.unscaledTime+.2f;FinalizarMudanca(true);
        }
        public void RestaurarTudo(){CancelarPrevia();foreach(var s in Slots){Mostrar(s,"original");s.instalada="original";}Revisao++;sujo=!moto.remote;FinalizarMudanca(true);}
        public List<Montagem> Capturar(){var a=new List<Montagem>();foreach(var s in Slots)a.Add(new Montagem{slot=(int)s.tipo,variante=s.instalada});return a;}
        public void Receber(List<Montagem> escolhas)
        {
            if(!moto.remote)return;
            bool mudou=false;foreach(var s in Slots){var e=escolhas?.Find(x=>x.slot==(int)s.tipo);string id=e!=null&&Valida(s,e.variante)?e.variante:"original";if(s.exibida!=id){Mostrar(s,id);mudou=true;}s.instalada=id;}
            NormalizarDependencias();if(mudou){Revisao++;FinalizarMudanca(false);}
        }
        void NormalizarDependencias()
        {
            bool semApoio=!FrenteSuportaAcessorios();
            foreach(var s in Slots)
            {
                bool ocultar=semApoio&&Perfil!=null&&
                    ((s.tipo==MotoSlot.Bolha&&Perfil.bolhaDependeFrente)||
                     (s.tipo==MotoSlot.Retrovisores&&s.exibida=="original"&&Perfil.retrovisoresOriginaisDependemFrente));
                bool mudou=s.suprimida!=ocultar;s.suprimida=ocultar;
                if(ocultar||mudou)foreach(var r in s.originais)if(r!=null)r.enabled=!ocultar&&s.exibida=="original";
                if(s.objeto!=null&&s.objeto.activeSelf==ocultar)s.objeto.SetActive(!ocultar);
            }
        }
        void FinalizarMudanca(bool gravar)
        {
            NormalizarDependencias();
            ergonomia?.AtualizarPecas();
            moto.GetComponent<MotoPersonalizacao>()?.AtualizarVariantes();
            if(atualizarRabeta){moto.Rabeta?.AtualizarPecas();atualizarRabeta=false;}
            if(gravar&&sujo)salvarEm=Time.unscaledTime+.2f;
        }
        void Mostrar(Slot s,string id)
        {
            // Só peças da região traseira invalidam a geometria de desgaste.
            // Trocar bolha, frente, espelhos ou paralama dianteiro não precisa
            // percorrer novamente todos os vértices da moto e reconstruir a rabeta.
            if(s.exibida!=id&&(s.tipo==MotoSlot.Rabeta||s.tipo==MotoSlot.Placa||s.tipo==MotoSlot.Escape))
            {moto.Rabeta?.PrepararTroca();atualizarRabeta=true;}
            if(s.objeto!=null){s.objeto.SetActive(false);Destroy(s.objeto);s.objeto=null;}
            s.exibida=id;foreach(var r in s.originais)if(r!=null)r.enabled=id=="original";
            bool nativa = false;
            if(s.variantesNativas!=null)
                foreach(var entrada in s.variantesNativas)
                {
                    bool ativa=entrada.Key==id;
                    foreach(var peca in entrada.Value)peca.SetActive(ativa);
                    nativa|=ativa;
                }
            int inicioMalhas=malhas.Count;
            if(id!="original"&&id!="nenhuma"&&!nativa)
            {
                var encaixe=Perfil?.EncaixePara(s.tipo,id);var fonte=Resources.Load<GameObject>(encaixe!=null?encaixe.recurso:"Pecas/Modelos/"+id);
                if(fonte!=null){s.objeto=Instantiate(fonte,moto.leanPivot,false);s.objeto.name="Montada_"+s.tipo+"_"+id;Encaixar(s,s.objeto.GetComponent<MotoPecaModelo>());}
                else if(MotoOficinaPerfil.Preparando)s.objeto=ModelarOriginal(s,id);
                else throw new InvalidOperationException("Prefab individual ausente: "+tipo+"/"+s.tipo+"/"+id);
                if(s.objeto!=null){var tag=s.objeto.AddComponent<PecaInstalada>();tag.slot=s.tipo;tag.variante=id;tag.Recolher(malhas,inicioMalhas);foreach(var t in s.objeto.GetComponentsInChildren<Transform>())t.gameObject.layer=2;}
            }
            if(s.tipo==MotoSlot.Escape)
            {
                moto.engineAudio?.ConfigurarEscape(id);
                moto.exhaust.ConfigurarSom(tipo,id);
                var ex=moto.exhaust;ex.gameObject.SetActive(id!="nenhuma");
                if(id=="original")
                {
                    ex.FixarBoca(moto.leanPivot,bocaOriginal,dirOriginal,raioOriginal,tipo==3);
                    ex.Encaixar(moto,tipo);
                }
            }
        }
        void Encaixar(Slot s,MotoPecaModelo modelo)
        {
            var t=modelo.transform;var b=modelo.volume;
            var e=Perfil?.EncaixePara(s.tipo,s.exibida);
            if(e!=null)
            {
                var pai=MotoOficinaPerfil.Resolver(moto.leanPivot,e.pai);if(pai==null)throw new InvalidOperationException("Ponto de fixação ausente: "+e.pai);
                t.SetParent(pai,false);t.localPosition=e.posicao;t.localRotation=e.rotacao;t.localScale=e.escala;
                if (s.tipo == MotoSlot.Retrovisores && e.giroAjusteRetrovisores != 0f)
                    foreach (var filtro in t.GetComponentsInChildren<MeshFilter>())
                        MotoOficinaPerfil.AjustarRetrovisores(moto, filtro, e.pivoAjusteRetrovisores, e.giroAjusteRetrovisores);
                foreach(var binding in t.GetComponentsInChildren<MaterialOrigemPeca>())if(materiaisOriginais.TryGetValue(binding.caminho,out var mats))binding.GetComponent<Renderer>().sharedMaterials=mats;
                if(e.articulacao!=0)t.gameObject.AddComponent<PecaArticulada>().Configurar(moto,e.articulacao,e.pivo);
                if(s.tipo==MotoSlot.Escape)moto.exhaust.FixarBoca(t,modelo.saida+Vector3.forward*.004f,Vector3.forward,modelo.raioSaida*t.localScale.x,false);
                return;
            }
            if(!MotoOficinaPerfil.Preparando)throw new InvalidOperationException("Encaixe individual ausente: "+tipo+"/"+s.tipo+"/"+s.exibida);
            if(s.tipo==MotoSlot.Escape)
            {
                // Gabaritos de autoria medidos por modelo. O jogo usa os perfis assados, nunca este ajuste.
                Vector3[] entradas={new Vector3(.29f,.24f,-.57f),new Vector3(.245f,.23f,-.57f),new Vector3(.27f,.24f,-.60f),new Vector3(.30f,.27f,-.60f),new Vector3(.28f,.25f,-.57f),new Vector3(.31f,.30f,-.60f),new Vector3(.27f,.24f,-.48f),new Vector3(.26f,.65f,-.70f),new Vector3(.23f,.21f,-.48f)};
                Vector3[] eixos={new Vector3(.03f,.30f,-.954f),new Vector3(.04f,.19f,-.981f),new Vector3(.02f,.19f,-.981f),new Vector3(.03f,.27f,-.962f),new Vector3(.04f,.24f,-.970f),new Vector3(.04f,.28f,-.959f),new Vector3(.02f,.32f,-.95f),new Vector3(0,.40f,-.916f),new Vector3(.02f,.26f,-.965f)};
                Vector3[] coletores={new Vector3(.14f,.28f,-.03f),new Vector3(.11f,.25f,-.25f),new Vector3(.19f,.25f,-.28f),new Vector3(.17f,.25f,-.20f),new Vector3(.17f,.25f,-.23f),new Vector3(.19f,.29f,-.20f),new Vector3(.12f,.23f,-.20f),new Vector3(.16f,.39f,-.29f),new Vector3(.13f,.18f,-.24f)};
                var entrada=entradas[tipo];var eixo=eixos[tipo].normalized;var q=Quaternion.LookRotation(eixo,Vector3.up);
                t.localRotation=q;t.localScale=Vector3.one;t.localPosition=entrada-q*modelo.entrada;
                Adaptador(t,coletores[tipo],entrada+eixo*.025f,.018f);
                moto.exhaust.FixarBoca(t,modelo.saida+Vector3.forward*.004f,Vector3.forward,modelo.raioSaida,false);
                return;
            }
            Bounds alvo=s.volume;
            if(s.tipo==MotoSlot.Frente)alvo=new Bounds(new Vector3(0,moto.riderGrip.y-.16f,moto.frontContactZ-.17f),new Vector3(.37f,.34f,.25f));
            if(s.tipo==MotoSlot.Placa){Vector3[] suportes={new Vector3(0,.73f,-1.01f),new Vector3(0,.65f,-1.01f),new Vector3(0,.71f,-.96f),new Vector3(0,.82f,-1.02f),new Vector3(0,.77f,-1.02f),new Vector3(0,.78f,-.95f),new Vector3(0,.84f,-.96f),new Vector3(0,.80f,-1.15f),new Vector3(0,.88f,-.94f)};alvo=new Bounds(suportes[tipo],new Vector3(.19f,.18f,.15f));}
            if(s.tipo==MotoSlot.Frente&&tipo==5)alvo=new Bounds(new Vector3(0,1.04f,.57f),new Vector3(.37f,.30f,.24f));
            if(s.tipo==MotoSlot.Rabeta)alvo=new Bounds(s.volume.center,new Vector3(s.volume.size.x,s.volume.size.y*.85f,s.volume.size.z*.85f));
            float sx=alvo.size.x/Mathf.Max(.02f,b.size.x),sy=alvo.size.y/Mathf.Max(.02f,b.size.y),sz=alvo.size.z/Mathf.Max(.02f,b.size.z);
            if(s.tipo==MotoSlot.Retrovisores){sy=sx;sz=sx;}
            t.localScale=new Vector3(sx,sy,sz);t.localPosition=alvo.center-Vector3.Scale(b.center,t.localScale);
            if((s.tipo==MotoSlot.Frente||s.tipo==MotoSlot.Retrovisores||s.tipo==MotoSlot.Paralama)&&moto.steerPivot!=null)t.SetParent(moto.steerPivot,true);
            if(s.tipo==MotoSlot.Paralama)t.gameObject.AddComponent<PecaArticulada>().Configurar(moto,1,Vector3.zero);
        }
        GameObject ModelarOriginal(Slot s,string id)
        {
            var root=new GameObject("Perfil_"+id);root.transform.SetParent(moto.leanPivot,false);
            foreach(var r in s.originais)
            {
                Mesh src=null;var mf=r.GetComponent<MeshFilter>();if(mf!=null)src=mf.sharedMesh;
                var sk=r as SkinnedMeshRenderer;Mesh bake=null;if(sk!=null){bake=Instantiate(sk.sharedMesh);bake.vertices=MotoPecasSlots.PoseSkin(sk);src=bake;}
                if(src==null)continue;var mesh=Instantiate(src);mesh.name="Perfil "+id;var v=mesh.vertices;var mat=moto.leanPivot.worldToLocalMatrix*r.transform.localToWorldMatrix;
                for(int i=0;i<v.Length;i++)
                {
                    var p=mat.MultiplyPoint3x4(v[i]);
                    if(s.tipo==MotoSlot.Bolha){float h=Mathf.Max(.01f,s.volume.size.y);float peso=Mathf.Clamp01((p.y-s.volume.min.y)/h);p.y+=(id=="alta"?.15f:-.10f)*peso*peso;p.z-=(id=="alta"?.035f:0)*peso;}
                    if(s.tipo==MotoSlot.Rabeta){float curso=Mathf.Clamp01((s.volume.max.z-p.z)/Mathf.Max(.05f,s.volume.size.z));float inferior=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(s.volume.max.y-.085f,s.volume.max.y-.015f,p.y));p.z+=.045f*curso*curso*inferior;}
                    if(s.tipo==MotoSlot.Frente){float ancora=s.volume.min.z;float peso=Mathf.SmoothStep(0,1,Mathf.InverseLerp(s.volume.min.y+s.volume.size.y*.55f,s.volume.max.y,p.y));p.z=ancora+(p.z-ancora)*(1f-.08f*peso);}
                    v[i]=p;
                }
                mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();malhas.Add(mesh);
                var g=new GameObject(r.name);g.transform.SetParent(root.transform,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                g.AddComponent<MaterialOrigemPeca>().caminho=MotoOficinaPerfil.Caminho(r.transform,moto.leanPivot);
                if(bake!=null)Destroy(bake);
            }
            var info=root.AddComponent<MotoPecaModelo>();info.id=id;info.categoria=s.tipo.ToString();info.volume=s.volume;info.origem="Perfil do modelo original";return root;
        }
        public static Bounds VolumeLocal(Renderer r,Transform raiz)
        {
            var local=r.localBounds;Mesh baked=null;
            if(r is SkinnedMeshRenderer skin){var vertices=MotoPecasSlots.PoseSkin(skin);if(vertices.Length>0){local=new Bounds(vertices[0],Vector3.zero);foreach(var p in vertices)local.Encapsulate(p);}}
            var matrix=raiz.worldToLocalMatrix*r.transform.localToWorldMatrix;var b=new Bounds(matrix.MultiplyPoint3x4(local.center),Vector3.zero);
            for(int i=0;i<8;i++)b.Encapsulate(matrix.MultiplyPoint3x4(local.center+Vector3.Scale(local.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));if(baked!=null)Destroy(baked);return b;
        }
        void Adaptador(Transform pai,Vector3 inicio,Vector3 fim,float raio)
        {
            var mesh=Resources.Load<Mesh>("Pecas/Adaptadores/coletor_"+tipo);
            var material=Resources.Load<Material>("Pecas/Adaptadores/inox");
            if(mesh==null||material==null)throw new InvalidOperationException("Coletor de autoria ausente para a moto "+tipo);
            var g=new GameObject("Conexão do coletor");g.transform.SetParent(pai,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;
            var lod=pai.GetComponent<LODGroup>();if(lod!=null){var niveis=lod.GetLODs();for(int i=0;i<niveis.Length;i++){var rs=new List<Renderer>(niveis[i].renderers);rs.Add(renderer);niveis[i].renderers=rs.ToArray();}lod.SetLODs(niveis);lod.RecalculateBounds();}
        }
        void LateUpdate(){foreach(var s in Slots)if(s.exibida!="original"||s.suprimida)foreach(var r in s.originais)if(r!=null)r.enabled=false;if(sujo&&Time.unscaledTime>=salvarEm)GravarAgora();}
        void OnApplicationPause(bool p){if(p)GravarAgora();}
        void OnDestroy(){GravarAgora();foreach(var mesh in malhas)if(mesh!=null)Destroy(mesh);if(metalConexao!=null)Destroy(metalConexao);}
        public void GravarAgora()
        {
            if(!sujo||moto==null||moto.remote)return;sujo=false;
            PlayerPrefs.SetString(chaveMontagem,JsonUtility.ToJson(new Arquivo{montagens=Capturar()}));PlayerPrefs.Save();
        }
    }
    public sealed class PecaInstalada:MonoBehaviour
    {
        public MotoSlot slot;public string variante;readonly List<Mesh> malhas=new List<Mesh>();
        public void Recolher(List<Mesh> lista,int inicio){for(int i=inicio;i<lista.Count;i++)malhas.Add(lista[i]);if(lista.Count>inicio)lista.RemoveRange(inicio,lista.Count-inicio);}
        void OnDestroy(){foreach(var m in malhas)if(m!=null)Destroy(m);}
    }
}
