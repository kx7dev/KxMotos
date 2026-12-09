using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    [CreateAssetMenu(menuName="KxMotos/Perfil da oficina")]
    public sealed class MotoOficinaPerfil:ScriptableObject
    {
        [Serializable]public sealed class ApoioPes{public bool configurado;public Vector4 angulos,deslizes,inclinacoes;}
        [Serializable] public class Fragmento {public MotoSlot slot;public Mesh malha;public string nome;public int articulacao;public bool poseDirecao;}
        [Serializable] public class Original {public string caminho;public int inteiro=-1;public Mesh fixa;public Fragmento[] fragmentos=Array.Empty<Fragmento>();public bool revisadoBlender;public Mesh balanca;public bool poseDirecao,cursoAutorado;public Mesh cursoFrente,flexivelFrente;}
        /// <summary>Amortecedor articulado: malha no espaço do LeanPivot, olhal superior (quadro) e inferior (balança).</summary>
        [Serializable] public class Amortecedor {public Mesh malha;public Material[] materiais=Array.Empty<Material>();public string origem;public Vector3 topo,baseInferior;}
        [Serializable] public class Encaixe
        {
            public MotoSlot slot;public string variante,recurso,pai;public Vector3 posicao,escala;public Quaternion rotacao=Quaternion.identity;
            public int articulacao;public Vector3 pivo;public Vector3[] conexao=Array.Empty<Vector3>();
            public ApoioPes pes=new ApoioPes();
        }
        public int moto,versao=1;public string origemModelo;
        public bool bolhaDependeFrente=true;
        public bool retrovisoresOriginaisDependemFrente;
        public Vector3 pivoBalancaAutorado;
        public Vector3 contatoPiloto,contatoGarupa;
        public Vector3[] contatosIndividuais=Array.Empty<Vector3>();public GameObject suportesPes;
        public ApoioPes pesOriginais=new ApoioPes(),pesSemEscape=new ApoioPes();
        public Mesh interiorEscape;public Material materialInteriorEscape;
        public Original[] originais=Array.Empty<Original>();public Encaixe[] encaixes=Array.Empty<Encaixe>();public Amortecedor[] amortecedores=Array.Empty<Amortecedor>();
        public static bool Preparando;
        public static MotoOficinaPerfil Para(int tipo)=>Resources.Load<MotoOficinaPerfil>("Pecas/Perfis/moto_"+tipo);
        public Encaixe EncaixePara(MotoSlot slot,string variante)=>Array.Find(encaixes,e=>e.slot==slot&&e.variante==variante);
        public static string Caminho(Transform t,Transform raiz)
        {
            string s="";
            while(t!=null&&t!=raiz)
            {
                int numero=0;if(t.parent!=null)foreach(Transform irmao in t.parent){if(irmao==t)break;if(irmao.gameObject.activeSelf&&irmao.name==t.name)numero++;}
                s=Uri.EscapeDataString(t.name)+"["+numero+"]"+(s.Length>0?"/"+s:"");t=t.parent;
            }
            return s;
        }
        public static Transform Resolver(Transform raiz,string caminho)
        {
            if(string.IsNullOrEmpty(caminho))return raiz;var atual=raiz;
            var tokens=caminho.Split('/');
            for(int k=0;k<tokens.Length;k++)
            {
                var token=tokens[k];
                int inicio=token.LastIndexOf('[');if(inicio<0||!int.TryParse(token.Substring(inicio+1,token.Length-inicio-2),out int numero))return null;
                string nome=Uri.UnescapeDataString(token.Substring(0,inicio));Transform proximo=null;int n=0;
                foreach(Transform filho in atual)if(filho.gameObject.activeSelf&&filho.name==nome){if(n++==numero){proximo=filho;break;}}
                if(proximo==null)return Reencontrar(atual,tokens[tokens.Length-1]);
                atual=proximo;
            }
            return atual;
        }
        /// <summary>A peça mudou de pai depois que o perfil foi gravado (balança, direção e eixos passam peças
        /// do modelo para os pivôs deles): procura pelo nome final abaixo do último nó que ainda bateu.</summary>
        static Transform Reencontrar(Transform abaixo,string token)
        {
            int inicio=token.LastIndexOf('[');if(inicio<0||!int.TryParse(token.Substring(inicio+1,token.Length-inicio-2),out int numero))return null;
            string nome=Uri.UnescapeDataString(token.Substring(0,inicio));
            for(var raiz=abaixo;raiz!=null;raiz=raiz.parent)
            {
                int n=0;
                foreach(var t in raiz.GetComponentsInChildren<Transform>(false))if(t!=raiz&&t.name==nome){if(n++==numero)return t;}
                if(n>0)return null;                    // achou com esse nome, mas não o n-ésimo: não chuta
                if(raiz.GetComponent<MotoController>()!=null)break;
            }
            return null;
        }
        bool TemFrente()
        {
            foreach(var o in originais){if(o.inteiro==(int)MotoSlot.Frente)return true;foreach(var f in o.fragmentos)if(f.slot==MotoSlot.Frente)return true;}
            return false;
        }
        public void Aplicar(MotoController m,Dictionary<MotoSlot,List<Renderer>> grupos)
        {
            bool temBalancaAutorada=false;
            foreach(MotoSlot s in Enum.GetValues(typeof(MotoSlot)))grupos[s]=new List<Renderer>();
            foreach(var p in originais)
            {
                var t=Resolver(m.leanPivot,p.caminho);var r=t!=null?t.GetComponent<Renderer>():null;
                if(r==null)throw new InvalidOperationException("Perfil da moto "+moto+": renderer ausente "+p.caminho);
                if(p.cursoFrente!=null)CriarCurso(p.cursoFrente,t,r,m,false);
                if(p.flexivelFrente!=null)CriarCurso(p.flexivelFrente,t,r,m,true);
                if(p.balanca!=null)
                {
                    var braco=new GameObject("KX_Balanca_"+t.name);braco.layer=r.gameObject.layer;braco.transform.SetParent(t,false);
                    braco.AddComponent<MeshFilter>().sharedMesh=p.balanca;var rb=braco.AddComponent<MeshRenderer>();
                    rb.sharedMaterials=r.sharedMaterials;rb.shadowCastingMode=r.shadowCastingMode;rb.receiveShadows=r.receiveShadows;
                    braco.AddComponent<MaterialOrigemPeca>().caminho=p.caminho;temBalancaAutorada=true;
                }
                if(p.inteiro>=0){if(p.fixa!=null){var mfi=r.GetComponent<MeshFilter>();if(mfi!=null)mfi.sharedMesh=p.fixa;else if(r is SkinnedMeshRenderer ski)ski.sharedMesh=p.fixa;}grupos[(MotoSlot)p.inteiro].Add(r);continue;}
                var mf=r.GetComponent<MeshFilter>();var sk=r as SkinnedMeshRenderer;
                if(p.poseDirecao)
                {
                    r.enabled=false;
                    if(p.fixa!=null)CriarEstatica(p.fixa,t,r,m,"Estrutura_direcao_"+t.name);
                }
                else if(p.fixa!=null){if(mf!=null)mf.sharedMesh=p.fixa;else sk.sharedMesh=p.fixa;}else r.enabled=false;
                foreach(var frag in p.fragmentos)
                {
                    var malha=frag.malha;
                    // paralama de fábrica: só o que envolve o pneu vira e acompanha o garfo; o resto do recorte
                    // (bico de carenagem, peças da mesa/farol) volta para onde a peça de origem está presa
                    var divisao=frag.articulacao==1&&!frag.poseDirecao?MotoParalamaDivisao.Dividir(frag.malha,t,m):null;
                    if(divisao!=null)
                    {
                        bool vira=MotoParalamaDivisao.OrigemVira(t,m);
                        var gr=new GameObject((string.IsNullOrEmpty(frag.nome)?"Original_"+frag.slot:frag.nome)+"_Carenagem");gr.layer=r.gameObject.layer;gr.transform.SetParent(t,false);
                        gr.AddComponent<MeshFilter>().sharedMesh=divisao.resto;var rr=gr.AddComponent<MeshRenderer>();
                        rr.sharedMaterials=r.sharedMaterials;rr.shadowCastingMode=r.shadowCastingMode;rr.receiveShadows=r.receiveShadows;
                        gr.AddComponent<MaterialOrigemPeca>().caminho=p.caminho;
                        if(vira&&m.steerPivot!=null)gr.transform.SetParent(m.steerPivot,true);
                        // a carenagem que saiu do paralama troca junto com a frente (é parte dela); sem frente, fica sempre
                        if(TemFrente())grupos[MotoSlot.Frente].Add(rr);
                        if(divisao.paralama==null)continue;
                        malha=divisao.paralama;
                    }
                    var g=new GameObject(string.IsNullOrEmpty(frag.nome)?"Original_"+frag.slot:frag.nome);g.layer=r.gameObject.layer;g.transform.SetParent(t,false);Renderer novo;
                    if(sk!=null&&frag.articulacao==0&&!frag.poseDirecao){var s=g.AddComponent<SkinnedMeshRenderer>();s.sharedMesh=malha;s.bones=sk.bones;s.rootBone=sk.rootBone;s.localBounds=sk.localBounds;s.updateWhenOffscreen=true;novo=s;}
                    else {g.AddComponent<MeshFilter>().sharedMesh=malha;novo=g.AddComponent<MeshRenderer>();}
                    novo.sharedMaterials=r.sharedMaterials;novo.shadowCastingMode=r.shadowCastingMode;novo.receiveShadows=r.receiveShadows;grupos[frag.slot].Add(novo);
                    if(frag.poseDirecao){g.AddComponent<MaterialOrigemPeca>().caminho=p.caminho;g.transform.SetParent(m.steerPivot,true);}
                    if(frag.articulacao!=0){if(g.GetComponent<MaterialOrigemPeca>()==null)g.AddComponent<MaterialOrigemPeca>().caminho=p.caminho;g.transform.SetParent(frag.articulacao==1&&m.steerPivot!=null?m.steerPivot:m.leanPivot,true);g.AddComponent<PecaArticulada>().Configurar(m,frag.articulacao,moto==2?new Vector3(0,.35f,-.18f):Vector3.zero);}
                }
            }
            if(interiorEscape!=null&&materialInteriorEscape!=null)
            {
                var g=new GameObject("Duto interno original");g.layer=2;g.transform.SetParent(m.leanPivot,false);g.AddComponent<MeshFilter>().sharedMesh=interiorEscape;var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=materialInteriorEscape;grupos[MotoSlot.Escape].Add(r);
                if(moto==2)g.AddComponent<PecaArticulada>().Configurar(m,2,new Vector3(0,.35f,-.18f));
            }
            foreach(var a in amortecedores){var origem=string.IsNullOrEmpty(a.origem)?null:Resolver(m.leanPivot,a.origem);AmortecedorArticulado.Criar(m,a,origem!=null?origem.gameObject.layer:m.leanPivot.gameObject.layer);}
            if(suportesPes!=null){var suportes=Instantiate(suportesPes,m.leanPivot,false);suportes.name="Apoios dos pés";foreach(var t in suportes.GetComponentsInChildren<Transform>())t.gameObject.layer=2;}
            if(temBalancaAutorada)
                m.MontarBalanca(m.leanPivot,m.wheelVisuals[1],m.leanPivot,new[]{"KX_Balanca_*","RearBrakeHolder*"},pivoBalancaAutorado,m.wheelRadius);
        }
        static GameObject CriarEstatica(Mesh mesh,Transform origem,Renderer material,MotoController m,string nome)
        {
            var g=new GameObject(nome);g.layer=origem.gameObject.layer;g.transform.SetParent(origem,false);g.AddComponent<MeshFilter>().sharedMesh=mesh;var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=material.sharedMaterials;r.shadowCastingMode=material.shadowCastingMode;r.receiveShadows=material.receiveShadows;
            g.AddComponent<MaterialOrigemPeca>().caminho=Caminho(origem,m.leanPivot);g.transform.SetParent(m.steerPivot,true);return g;
        }
        static void CriarCurso(Mesh mesh,Transform origem,Renderer material,MotoController m,bool flexivel)
        {
            var g=CriarEstatica(mesh,origem,material,m,(flexivel?"Sanfona_":"Garfo_inferior_")+origem.name);
            if(flexivel)g.AddComponent<MotoGarfoFlexivel>().Configurar(m,mesh);else g.AddComponent<PecaArticulada>().Configurar(m,1,Vector3.zero);
        }
    }
}
