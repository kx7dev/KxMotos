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
            /// <summary>Parte de cada renderer de fábrica ("esq", "dir", "placa"...), usada pelas variantes que mantêm só um pedaço.</summary>
            internal readonly Dictionary<Renderer,string> partes=new Dictionary<Renderer,string>();
            internal HashSet<string> mantidas;
            /// <summary>Esta peça de fábrica está montada agora?</summary>
            public bool Montada(Renderer r)=>!suprimida&&(exibida=="original"||mantidas!=null&&partes.TryGetValue(r,out var p)&&mantidas.Contains(p));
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
        bool atualizarRabeta;EscapePeca pecaOriginal;
        MotoErgonomia ergonomia;
        public MotoParticao Particao {get;private set;}
        readonly Dictionary<Renderer,List<Renderer>> fragmentos=new Dictionary<Renderer,List<Renderer>>();
#if UNITY_EDITOR
        /// <summary>Autoria: chamado com as peças já separadas pelo perfil e antes da partição fina.</summary>
        public static Action<MotoController,int,Dictionary<MotoSlot,List<Renderer>>> AntesDaParticao;
#endif
        public int Revisao {get;private set;}
        public bool EmPrevia {get {foreach(var s in Slots)if(s.instalada!=s.exibida)return true;return false;}}
        public int Tipo=>tipo;
        internal void Recolher(Mesh malha) => malhas.Add(malha);
        string chaveMontagem;
        static readonly string[] Nomes={"Escapamento","Bolha","Frente","Rabeta","Placa e suporte","Retrovisores","Paralama","Painel","Setas dianteiras","Setas traseiras","Bagagem","Carenagem","Farol (óptica)","Luz das setas","Lanterna","Ao ligar a moto"};

        public void Configurar(MotoController m,int kind)
        {
            GravarAgora();foreach(var mesh in malhas)if(mesh!=null)Destroy(mesh);malhas.Clear();Slots.Clear();donos.Clear();movidos.Clear();foreach(var g in apoios.Values)if(g!=null)Destroy(g);apoios.Clear();atualizarRabeta=false;
            moto=m;tipo=kind;m.engineAudio?.ConfigurarEscape("original");m.exhaust.ConfigurarSom(kind,"original");   // a moto nova não herda o som da anterior
            bocaOriginal=m.leanPivot.InverseTransformPoint(m.exhaust.transform.position);dirOriginal=m.leanPivot.InverseTransformDirection(m.exhaust.transform.forward).normalized;raioOriginal=m.exhaust.raioBoca;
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
            pecaOriginal=MotoOficinaPerfil.Preparando?null:EscapeModelos.Substituir(m,kind,grupos);
#if UNITY_EDITOR
            AntesDaParticao?.Invoke(m,kind,grupos);
#endif
            fragmentos.Clear();partesDe.Clear();
            Particao=MotoOficinaPerfil.Preparando?null:MotoParticao.Para(kind);
            triangulos.Clear();Particao?.Aplicar(m,grupos,partesDe,fragmentos,triangulos);
            foreach(var r in m.leanPivot.GetComponentsInChildren<Renderer>())if(r is MeshRenderer||r is SkinnedMeshRenderer)materiaisOriginais[MotoOficinaPerfil.Caminho(r.transform,m.leanPivot)]=r.sharedMaterials;
            var retrovisoresPG2=m.modeloPG2?MotoImportadaPG2.RetrovisoresDaOrigem(m):null;
            foreach(MotoSlot t in Enum.GetValues(typeof(MotoSlot)))
            {
                if(KxKitsLuz.EhLuz(t))continue;
                var nativas=t==MotoSlot.Retrovisores?retrovisoresPG2:null;
                var lista=grupos[t];if(lista.Count==0&&(nativas==null||nativas.Count==0))continue;
                var s=new Slot{tipo=t,nome=Particao?.NomeDe(t)??Nomes[(int)t]};s.originais.AddRange(lista);bool primeiro=true;
                foreach(var r in lista)if(partesDe.TryGetValue(r,out var parte))s.partes[r]=parte;
                s.variantesNativas=nativas;
                foreach(var r in lista)
                {
                    donos[r]=s;Bounds b=VolumeLocal(r,m.leanPivot);if(primeiro){s.volume=b;primeiro=false;}else s.volume.Encapsulate(b);
                }
                s.variantes.Add(new Variante("original","Original","Peça de fábrica desta moto"));
                if(lista.Count==0)s.variantes[0]=new Variante("original","Sem "+s.nome.ToLowerInvariant(),"Como o modelo vem de fábrica");
                else s.variantes.Add(t==MotoSlot.Escape&&EscapeModelos.TemCano(kind)?new Variante("nenhuma","Só o cano",EscapeModelos.TextoCano(kind)):new Variante("nenhuma","Sem "+s.nome.ToLowerInvariant(),"Retira a peça; mantém a estrutura e os comandos"));
                if(t==MotoSlot.Escape)
                {
                    foreach(var p in OficinaCatalogo.Escapes)if(p.Aceita(kind)&&!(p.id=="br_cano"&&EscapeModelos.TemCano(kind)))Adicionar(s,p.id,p.nome,"Geometria autoral · encaixe para "+KxGame.MotoNomes[kind]);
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
                if(t==MotoSlot.Escape&&!MotoOficinaPerfil.Preparando)EscapeModelos.Variantes(s,kind);
                if(Particao!=null)AplicarOpcoes(s);
                Slots.Add(s);
            }
            if(!MotoOficinaPerfil.Preparando)CriarSlotsDeLuz();
            if(pecaOriginal!=null)m.exhaust.FixarPeca(pecaOriginal);
            ergonomia = GetComponent<MotoErgonomia>() ?? gameObject.AddComponent<MotoErgonomia>();
            ergonomia.Vincular(moto, this);
            Revisao++;
        }
        /// <summary>Conjuntos de luz (KxIluminacaoMoto): não trocam malha, só a óptica; usam a mesma prévia, gravação e rede das peças.</summary>
        void CriarSlotsDeLuz()
        {
            var perfil=KxPerfilLuz.Para(tipo);
            for(var t=MotoSlot.LuzFarol;t<=MotoSlot.LuzPartida;t++)
            {
                var ids=perfil.Kits(t);if(ids.Length==0)continue;
                var s=new Slot{tipo=t,nome=Nomes[(int)t],volume=KxIluminacaoMoto.Regiao(tipo,t)};
                s.variantes.Add(new Variante("original","Original",KxKitsLuz.NomeOriginal(t,perfil)));
                foreach(var k in KxKitsLuz.Todos)if(k.slot==t&&Array.IndexOf(ids,k.id)>=0)s.variantes.Add(new Variante(k.id,k.nome,k.descricao));
                Slots.Add(s);
            }
        }
        /// <summary>Opções da partição: trocam o texto de "original" e "nenhuma", acrescentam variantes e tiram as que não valem mais.</summary>
        void AplicarOpcoes(Slot s)
        {
            s.variantes.RemoveAll(v=>Particao.Migrar(s.tipo,v.id)!=v.id);
            foreach(var o in Particao.opcoes)
            {
                if(o.slot!=(int)s.tipo)continue;
                var nova=new Variante(o.id,o.nome,o.descricao);int i=s.variantes.FindIndex(v=>v.id==o.id);
                if(i>=0)s.variantes[i]=nova;else s.variantes.Add(nova);
            }
        }
        /// <summary>Renderer que ficou com este pedaço depois da partição (lentes e telas medidas na malha inteira).</summary>
        public Renderer FonteDe(Renderer r,int submalha,Vector3 centro)
        {
            if(r==null||!fragmentos.TryGetValue(r,out var lista))return r;
            Renderer melhor=r;float menor=float.MaxValue;
            void Testar(Renderer c)
            {
                Mesh me=c is SkinnedMeshRenderer s?s.sharedMesh:c.GetComponent<MeshFilter>()?.sharedMesh;
                if(me==null||submalha>=me.subMeshCount||me.GetIndexCount(submalha)==0)return;
                var b=me.GetSubMesh(submalha).bounds;float d;
                if(c is SkinnedMeshRenderer)d=(VolumeLocal(c,moto.leanPivot).center-centro).sqrMagnitude;
                else d=((moto.leanPivot.worldToLocalMatrix*c.transform.localToWorldMatrix).MultiplyPoint3x4(b.center)-centro).sqrMagnitude;
                if(d<menor){menor=d;melhor=c;}
            }
            Testar(r);foreach(var f in lista)if(f!=null)Testar(f);return melhor;
        }
        readonly Dictionary<Renderer,string> partesDe=new Dictionary<Renderer,string>();
        public string ParteDe(Renderer r)=>r!=null&&partesDe.TryGetValue(r,out var p)?p:"";
        /// <summary>Renderers de uma parte com nome ("pedaleira_esq"), de qualquer slot.</summary>
        public List<Renderer> ComParte(string parte){var l=new List<Renderer>();foreach(var par in partesDe)if(par.Key!=null&&par.Value==parte)l.Add(par.Key);return l;}
        /// <summary>O renderer deste slot que saiu da peça indicada (ou ela mesma).</summary>
        public Renderer FragmentoDe(Renderer r,MotoSlot t)
        {
            if(r!=null&&fragmentos.TryGetValue(r,out var lista))foreach(var f in lista)if(f!=null&&donos.TryGetValue(f,out var s)&&s.tipo==t)return f;
            return r;
        }
        readonly Dictionary<Renderer,int[]> triangulos=new Dictionary<Renderer,int[]>();
        /// <summary>Triângulos que a submalha tinha inteira (a raspagem corta), limitado ao que foi medido na peça de origem.</summary>
        public int TrisInteiros(Renderer r,int submalha,int medidos)=>r!=null&&triangulos.TryGetValue(r,out var t)&&submalha<t.Length?Mathf.Min(medidos,t[submalha]):medidos;
        /// <summary>Há placa montada? A luz da placa só existe com ela.</summary>
        public bool TemPlaca {get{var s=Encontrar(MotoSlot.Placa);return s==null||!s.suprimida&&(s.exibida=="original"||s.exibida=="eliminador");}}
        static void Adicionar(Slot s,string id,string nome,string descricao){if(Resources.Load<GameObject>("Pecas/Modelos/"+id)!=null)s.variantes.Add(new Variante(id,nome,descricao));}
        public Slot Encontrar(MotoSlot t)=>Slots.Find(s=>s.tipo==t);
        public bool Escondido(Renderer r)=>donos.TryGetValue(r,out var s)&&!s.Montada(r);
        public bool Pertence(Renderer r,MotoSlot t)=>donos.TryGetValue(r,out var s)&&s.tipo==t;
        public bool Valida(Slot s,string id)=>s!=null&&s.variantes.Exists(v=>v.id==id);
        bool FrenteSuportaAcessorios()
        {
            var frente=Encontrar(MotoSlot.Frente);
            return frente==null||frente.exibida=="original"||frente.exibida=="compacta";
        }
        /// <summary>Peça de que esta variante depende e que não está montada (texto para a oficina), ou nulo.</summary>
        public string Falta(Slot s,string id)
        {
            if(KxKitsLuz.EhLuz(s.tipo))
            {
                // o conjunto óptico vai no farol ou na lanterna originais: sem eles não há onde montar
                var onde=id=="original"?null:s.tipo==MotoSlot.LuzFarol&&tipo!=4?Encontrar(MotoSlot.Frente):s.tipo==MotoSlot.LuzLanterna?Encontrar(MotoSlot.Rabeta):null;
                return onde!=null&&(onde.suprimida||onde.exibida!="original"&&onde.exibida!="compacta")?onde.nome:null;
            }
            if(Particao==null||id=="nenhuma")return null;
            foreach(var d in Particao.dependencias)
            {
                if(d.slot!=(int)s.tipo||d.variantes.Length>0&&Array.IndexOf(d.variantes,id)<0)continue;
                var q=Encontrar((MotoSlot)d.requer);if(q==null)continue;
                if(q.suprimida||Array.IndexOf(d.aceita,q.exibida)<0)return q.nome;
            }
            return null;
        }
        /// <summary>Peças montadas que saem junto se este slot for para a variante indicada.</summary>
        public List<string> SaemJunto(Slot s,string id)
        {
            var nomes=new List<string>();if(Particao==null||s==null)return nomes;
            var saindo=new List<MotoSlot>();
            void Ver(MotoSlot base_,string variante)
            {
                foreach(var d in Particao.dependencias)
                {
                    if(d.requer!=(int)base_||variante!=null&&Array.IndexOf(d.aceita,variante)>=0)continue;
                    var q=Encontrar((MotoSlot)d.slot);if(q==null||q.exibida=="nenhuma"||saindo.Contains(q.tipo)||d.variantes.Length>0&&Array.IndexOf(d.variantes,q.exibida)<0)continue;
                    saindo.Add(q.tipo);nomes.Add(q.nome);Ver(q.tipo,null);
                }
            }
            Ver(s.tipo,id);return nomes;
        }
        public bool Compativel(Slot s,string id)=>Valida(s,id)&&Falta(s,id)==null&&
            !(Particao==null&&s.tipo==MotoSlot.Bolha&&id!="nenhuma"&&Perfil!=null&&Perfil.bolhaDependeFrente&&!FrenteSuportaAcessorios())&&
            !(Particao==null&&s.tipo==MotoSlot.Retrovisores&&id=="original"&&Perfil!=null&&Perfil.retrovisoresOriginaisDependemFrente&&!FrenteSuportaAcessorios());
        public void Carregar()
        {
            if(moto.remote)return;
            bool legado=!moto.modeloPG2&&!PlayerPrefs.HasKey(chaveMontagem);
            try
            {
                var a=JsonUtility.FromJson<Arquivo>(PlayerPrefs.GetString(chaveMontagem,"{}"));
                if(a?.montagens!=null&&a.versao==1)foreach(var e in a.montagens){var s=Encontrar((MotoSlot)e.slot);string id=e.slot==(int)MotoSlot.Escape?OficinaCatalogo.MigrarEscape(e.variante,tipo):Migrar((MotoSlot)e.slot,e.variante);if(s!=null&&Valida(s,id)){s.instalada=id;Mostrar(s,id);}}
            }catch(ArgumentException){}
            if(legado)
            {
                var cor=moto.GetComponent<MotoPersonalizacao>();
                foreach(var t in new[]{MotoSlot.Escape,MotoSlot.Placa}){var s=Encontrar(t);if(s!=null&&cor!=null&&cor.GrupoRetiradoLegado(t==MotoSlot.Escape)){Mostrar(s,"nenhuma");s.instalada="nenhuma";sujo=true;}}
            }
            NormalizarDependencias();
            FinalizarMudanca(false);
        }
        string Migrar(MotoSlot t,string id)=>Particao!=null&&id!=null?Particao.Migrar(t,id):id;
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
            bool mudou=false;foreach(var s in Slots){var e=escolhas?.Find(x=>x.slot==(int)s.tipo);string v=e==null?null:s.tipo==MotoSlot.Escape?OficinaCatalogo.MigrarEscape(e.variante,tipo):Migrar(s.tipo,e.variante);string id=v!=null&&Valida(s,v)?v:"original";if(s.exibida!=id){Mostrar(s,id);mudou=true;}s.instalada=id;}
            NormalizarDependencias();if(mudou){Revisao++;FinalizarMudanca(false);}
        }
        void NormalizarDependencias()
        {
            bool semApoio=!FrenteSuportaAcessorios();
            // Dependências em cadeia (setas no suporte da placa, suporte na rabeta...): repete até estabilizar.
            var fora=new HashSet<MotoSlot>();
            if(Particao!=null)
                for(bool mais=true;mais;)
                {
                    mais=false;
                    foreach(var d in Particao.dependencias)
                    {
                        var s=Encontrar((MotoSlot)d.slot);var q=Encontrar((MotoSlot)d.requer);
                        if(s==null||q==null||s.exibida=="nenhuma"||fora.Contains(s.tipo)||d.variantes.Length>0&&Array.IndexOf(d.variantes,s.exibida)<0)continue;
                        if(fora.Contains(q.tipo)||Array.IndexOf(d.aceita,q.exibida)<0){fora.Add(s.tipo);mais=true;}
                    }
                }
            foreach(var s in Slots)
            {
                bool ocultar=fora.Contains(s.tipo)||semApoio&&Perfil!=null&&Particao==null&&
                    ((s.tipo==MotoSlot.Bolha&&Perfil.bolhaDependeFrente)||
                     (s.tipo==MotoSlot.Retrovisores&&s.exibida=="original"&&Perfil.retrovisoresOriginaisDependemFrente));
                bool mudou=s.suprimida!=ocultar;s.suprimida=ocultar;
                if(ocultar||mudou)foreach(var r in s.originais)if(r!=null)r.enabled=s.Montada(r);
                if(s.objeto!=null&&s.objeto.activeSelf==ocultar)s.objeto.SetActive(!ocultar);
            }
            AtualizarApoios();
        }
        readonly Dictionary<string,GameObject> apoios=new Dictionary<string,GameObject>();
        struct PoseFabrica{public Transform pai;public Vector3 pos,escala;public Quaternion rot;}
        readonly Dictionary<Renderer,PoseFabrica> movidos=new Dictionary<Renderer,PoseFabrica>();
        GameObject Montar(GameObject modelo,bool naDirecao,string nome,MotoSlot slot,string variante)
        {
            var pai=naDirecao&&moto.steerPivot!=null?moto.steerPivot:moto.leanPivot;var g=Instantiate(modelo,pai,false);g.name=nome;
            g.transform.localPosition=pai==moto.steerPivot?-moto.steerPivot.localPosition:Vector3.zero;g.transform.localRotation=Quaternion.identity;
            var tag=g.AddComponent<PecaInstalada>();tag.slot=slot;tag.variante=variante;foreach(var t in g.GetComponentsInChildren<Transform>())t.gameObject.layer=2;return g;
        }
        void AtualizarApoios()
        {
            if(Particao==null)return;
            foreach(var a in Particao.apoios)
            {
                bool vale=true;foreach(var c in a.quando){var s=Encontrar((MotoSlot)c.slot);if(s==null||s.suprimida||Array.IndexOf(c.variantes,s.exibida)<0){vale=false;break;}}
                bool tem=apoios.TryGetValue(a.nome,out var g)&&g!=null;if(vale==tem)continue;
                if(vale)apoios[a.nome]=Montar(a.modelo,a.naDirecao,"Apoio_"+a.nome,(MotoSlot)a.quando[0].slot,a.nome);
                else{g.SetActive(false);Destroy(g);apoios.Remove(a.nome);}
                if(a.mover>=0)Mover(Encontrar((MotoSlot)a.mover),vale);
            }
        }
        /// <summary>Passa as peças de fábrica do quadro para a direção (painel preso na mesa quando a frente sai) e de volta.</summary>
        void Mover(Slot s,bool paraDirecao)
        {
            if(s==null||moto.steerPivot==null)return;
            var giro=moto.steerPivot.localRotation;moto.steerPivot.localRotation=Quaternion.identity;
            foreach(var r in s.originais)
            {
                if(r==null||r is SkinnedMeshRenderer)continue;var t=r.transform;
                if(paraDirecao){if(movidos.ContainsKey(r)||t.IsChildOf(moto.steerPivot))continue;movidos[r]=new PoseFabrica{pai=t.parent,pos=t.localPosition,escala=t.localScale,rot=t.localRotation};t.SetParent(moto.steerPivot,true);}
                else if(movidos.TryGetValue(r,out var f)){if(f.pai!=null){t.SetParent(f.pai,false);t.localPosition=f.pos;t.localRotation=f.rot;t.localScale=f.escala;}movidos.Remove(r);}
            }
            moto.steerPivot.localRotation=giro;
        }
        void FinalizarMudanca(bool gravar)
        {
            NormalizarDependencias();
            KxAcabamentoMoto.Aplicar(moto.gameObject);
            ergonomia?.AtualizarPecas();
            moto.GetComponent<MotoPersonalizacao>()?.AtualizarVariantes();
            EscapeSistema.Garantir(moto)?.Atualizar();
            if(atualizarRabeta){moto.Rabeta?.AtualizarPecas();moto.Raspagem?.Parar();moto.scrapeFx?.Limpar();atualizarRabeta=false;}
            if(gravar&&sujo)salvarEm=Time.unscaledTime+.2f;
        }
        void Mostrar(Slot s,string id)
        {
            // Só peças da região traseira invalidam a geometria de desgaste.
            // Trocar bolha, frente, espelhos ou paralama dianteiro não precisa
            // percorrer novamente todos os vértices da moto e reconstruir a rabeta.
            if(s.exibida!=id&&(s.tipo==MotoSlot.Rabeta||s.tipo==MotoSlot.Placa||s.tipo==MotoSlot.Escape||s.tipo==MotoSlot.SetasTras||s.tipo==MotoSlot.Bagagem))
            {moto.Rabeta?.PrepararTroca();atualizarRabeta=true;}
            if(KxKitsLuz.EhLuz(s.tipo)){s.exibida=id;return;}   // a KxIluminacaoMoto lê a escolha
            if(s.objeto!=null){s.objeto.SetActive(false);Destroy(s.objeto);s.objeto=null;}
            var opcao=id!="original"?Particao?.OpcaoDe(s.tipo,id):null;
            s.exibida=id;s.mantidas=opcao!=null&&opcao.mantem.Length>0?new HashSet<string>(opcao.mantem):null;foreach(var r in s.originais)if(r!=null)r.enabled=s.Montada(r);
            bool nativa = false;
            if(s.variantesNativas!=null)
                foreach(var entrada in s.variantesNativas)
                {
                    bool ativa=entrada.Key==id;
                    foreach(var peca in entrada.Value)peca.SetActive(ativa);
                    nativa|=ativa;
                }
            int inicioMalhas=malhas.Count;
            bool modelado=s.tipo==MotoSlot.Escape&&EscapeModelos.Tem(tipo,id);
            if(opcao!=null&&!modelado&&(opcao.modelo!=null||Perfil?.EncaixePara(s.tipo,id)==null))
            {
                if(opcao.modelo!=null)
                    s.objeto=Montar(opcao.modelo,opcao.naDirecao,"Montada_"+s.tipo+"_"+id,s.tipo,id);
            }
            else if(modelado)
            {
                var peca=EscapeModelos.Criar(moto,tipo,id);s.objeto=peca.gameObject;var tag=s.objeto.AddComponent<PecaInstalada>();tag.slot=s.tipo;tag.variante=id;
            }
            else if(id!="original"&&id!="nenhuma"&&!nativa)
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
                var ex=moto.exhaust;ex.gameObject.SetActive(true);
                if(modelado)ex.FixarPeca(s.objeto.GetComponent<EscapePeca>());
                else if(id=="nenhuma")EscapeModelos.BocaDoColetor(moto,tipo,ex);
                if(id=="original")
                {
                    ex.FixarBoca(moto.leanPivot,bocaOriginal,dirOriginal,raioOriginal,tipo==3);
                    ex.Encaixar(moto,tipo);
                    if(pecaOriginal!=null)ex.FixarPeca(pecaOriginal);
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
        void LateUpdate(){foreach(var s in Slots)if(s.exibida!="original"||s.suprimida)foreach(var r in s.originais)if(r!=null&&r.enabled&&!s.Montada(r))r.enabled=false;if(sujo&&Time.unscaledTime>=salvarEm)GravarAgora();}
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
