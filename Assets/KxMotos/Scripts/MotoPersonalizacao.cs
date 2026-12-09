using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Catálogo das peças presentes no modelo. Nunca desliga ossos, pivôs ou seus descendentes.</summary>
    [DefaultExecutionOrder(450)]
    public sealed class MotoPersonalizacao : MonoBehaviour
    {
        public sealed class Peca
        {
            public string id, nome, grupo;
            public Renderer renderer;
            public int material, prioridade, ordem;
            public bool escape, placa, podeRetirar;
            public Color original;
            public List<Destino> outros;
        }
        public sealed class Destino {public Renderer renderer;public int material;}
        [Serializable] public sealed class Escolha
        {
            public string id;
            public bool pintada, retirada;
            public Color cor = Color.white;
            public int acabamento = 2;
        }
        [Serializable] sealed class Arquivo { public int versao = 1; public List<Escolha> pecas = new List<Escolha>(); }
        public readonly List<Peca> Pecas = new List<Peca>();
        readonly Dictionary<string, Escolha> escolhas = new Dictionary<string, Escolha>();
        MaterialPropertyBlock bloco;
        MotoController moto;
        int tipo;
        string chavePersonalizacao;
        bool sujo; float gravarEm;
        public int Revisao {get;private set;}
        public int Tipo=>tipo;
        public int Escapes => Pecas.FindAll(p => p.escape && p.podeRetirar).Count;
        public int SuportesPlaca => Pecas.FindAll(p => p.placa && p.podeRetirar).Count;

        public void Configurar(MotoController controlador, int tipoMoto)
        {
            if (bloco == null) bloco = new MaterialPropertyBlock();
            GravarAgora(); moto = controlador; tipo = tipoMoto; Pecas.Clear(); escolhas.Clear();
            if (moto == null || moto.leanPivot == null) return;
            chavePersonalizacao = (moto.modeloPG2 ? "kx_pg2_personalizacao_" : "kx_personalizacao_") + tipo;
            var nomes = new Dictionary<string, int>();
            var montagem=moto.GetComponent<MotoMontagem>();
            foreach (var r in moto.leanPivot.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled || !r.gameObject.activeInHierarchy
                    || r.GetComponentInParent<Rider>() != null || r.GetComponentInParent<ExhaustFx>() != null
                    || r.GetComponentInParent<PecaInstalada>()!=null
                    || r.name.Contains("TampaRabeta") || r.name.Contains("InteriorRabeta") || r.name == "MioloDaRabeta") continue;
                var mats = r.sharedMaterials;
                int originais = moto.Rabeta != null ? moto.Rabeta.MateriaisOriginais(r) : mats.Length;
                string caminho = Caminho(r.transform, moto.leanPivot);
                string semantica = Semantica(r.transform, moto.leanPivot);
                Bounds b = r.bounds;
                Vector3 centro = moto.leanPivot.InverseTransformPoint(b.center);
                bool roda = false;
                if (moto.wheelVisuals != null) foreach (var w in moto.wheelVisuals)
                    if (w != null && (r.transform == w || r.transform.IsChildOf(w))) roda = true;
                for (int i = 0; i < Mathf.Min(originais, mats.Length); i++)
                {
                    var mesh=r is SkinnedMeshRenderer sk?sk.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;if(mesh!=null&&i<mesh.subMeshCount&&mesh.GetIndexCount(i)==0)continue;
                    var m = mats[i]; if (m == null) continue;
                    string texto = (semantica + " " + m.name).ToLowerInvariant();
                    bool luz = Contem(texto, "headlight", "taillight", "farol", "lanterna", "pisca", "glass", "vidro", "decal", "logo", "tire", "pneu", "borracha");
                    if (luz) continue;
                    bool escape = Contem(texto, "escape", "exhaust", "escapamento", "ponteira", "silencer", "muffler");
                    // Alguns arquivos usam Object_N: só admite a geometria compacta junto à ponteira medida.
                    if (!roda && !escape && moto.exhaust != null)
                        escape = b.SqrDistance(moto.exhaust.transform.position) < 0.001f && b.size.magnitude < 0.85f;
                    bool placa = Contem(texto, "placa", "license", "numberplate", "plateholder", "suporte_placa");
                    if(montagem!=null){escape=montagem.Pertence(r,MotoSlot.Escape);placa=montagem.Pertence(r,MotoSlot.Placa);}
                    string grupo = escape ? "Escapamento" : placa ? "Suporte de placa" : roda ? "Rodas" :
                        Contem(texto, "seat", "banco", "couro", "leather", "courino") ? "Banco" :
                        Contem(texto, "motor", "engine", "radiador", "chain", "corrente") ? "Motor e transmissão" :
                        centro.z > 0.4f ? "Dianteira" : centro.z < -0.35f ? "Traseira" : "Tanque e carenagens";
                    nomes.TryGetValue(grupo, out int n); nomes[grupo] = ++n;
                    Pecas.Add(new Peca
                    {
                        id = caminho + "/material:" + i, nome = NomePeca(texto, grupo, centro) + " · " + n, grupo = grupo, renderer = r, material = i,
                        prioridade = texto.Contains("pintura") ? 0 : 1, ordem = n,
                        escape = escape, placa = placa, podeRetirar = (escape || placa) && !roda && originais == 1,
                        original = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.white
                    });
                }
            }
            Pecas.Sort((a, b) => { int c = a.prioridade.CompareTo(b.prioridade); if(c!=0)return c; c = string.Compare(a.grupo, b.grupo, StringComparison.Ordinal); return c != 0 ? c : a.ordem.CompareTo(b.ordem); });
            try
            {
                var a = JsonUtility.FromJson<Arquivo>(moto.remote?"{}":PlayerPrefs.GetString(chavePersonalizacao, "{}"));
                if (a != null && a.versao == 1 && a.pecas != null)
                    foreach (var e in a.pecas) if (e != null && !string.IsNullOrEmpty(e.id)) escolhas[e.id] = e;
            }
            catch (ArgumentException) { }
            foreach(var p in Pecas)
            {
                if(escolhas.ContainsKey(p.id))continue;
                var origem=p.renderer.GetComponent<MaterialOrigemPeca>();var original=origem!=null?MotoOficinaPerfil.Resolver(moto.leanPivot,origem.caminho):null;
                if(original!=null&&escolhas.TryGetValue(Caminho(original,moto.leanPivot)+"/material:"+p.material,out var legado))
                {escolhas[p.id]=new Escolha{id=p.id,pintada=legado.pintada,retirada=legado.retirada,cor=legado.cor,acabamento=legado.acabamento};continue;}
                int inicio=p.id.LastIndexOf("/Original_",StringComparison.Ordinal);if(inicio<0)continue;
                int fim=p.id.IndexOf('/',inicio+1);if(fim<0)continue;string anterior=p.id.Remove(inicio,fim-inicio);
                if(escolhas.TryGetValue(anterior,out var e))escolhas[p.id]=new Escolha{id=p.id,pintada=e.pintada,retirada=e.retirada,cor=e.cor,acabamento=e.acabamento};
            }
            foreach (var p in Pecas) Aplicar(p);
            AtualizarEscape();
            Revisao++;
        }
        public void AtualizarVariantes()
        {
            Pecas.RemoveAll(p=>p.id.StartsWith("montagem/",StringComparison.Ordinal));
            foreach(var tag in moto.leanPivot.GetComponentsInChildren<PecaInstalada>())
            {
                var grupos=new Dictionary<string,Peca>();
                foreach(var r in tag.GetComponentsInChildren<Renderer>())
                {
                    if(!(r is MeshRenderer||r is SkinnedMeshRenderer))continue;
                    var mats=r.sharedMaterials;int originais=moto.Rabeta!=null?moto.Rabeta.MateriaisOriginais(r):mats.Length;
                    for(int i=0;i<Mathf.Min(originais,mats.Length);i++)
                    {
                        var mesh=r is SkinnedMeshRenderer sk?sk.sharedMesh:r.GetComponent<MeshFilter>()?.sharedMesh;if(mesh!=null&&i<mesh.subMeshCount&&mesh.GetIndexCount(i)==0)continue;
                        if(mats[i]==null)continue;
                        string chave=mats[i].name;
                        if(grupos.TryGetValue(chave,out var anterior)){anterior.outros.Add(new Destino{renderer=r,material=i});continue;}
                        var p=new Peca{id="montagem/"+tag.slot+"/"+tag.variante+"/"+chave,nome=tag.slot+" · "+chave,grupo=tag.slot==MotoSlot.Escape?"Escapamento":tag.slot==MotoSlot.Placa?"Suporte de placa":"Peças instaladas",renderer=r,material=i,original=mats[i].HasProperty("_BaseColor")?mats[i].GetColor("_BaseColor"):Color.white,escape=tag.slot==MotoSlot.Escape,placa=tag.slot==MotoSlot.Placa,outros=new List<Destino>()};
                        Pecas.Add(p);grupos.Add(chave,p);
                    }
                }
                foreach(var p in grupos.Values)Aplicar(p);
            }
        }
        static string NomePeca(string texto, string grupo, Vector3 p)
        {
            if(grupo=="Escapamento"||grupo=="Suporte de placa"||grupo=="Banco")return grupo;
            if(Contem(texto,"tanque","tank"))return "Tanque";
            if(Contem(texto,"carenagem","fairing"))return "Carenagem";
            if(Contem(texto,"mudguard","fender","paralama"))return p.z>0f?"Paralama dianteiro":"Paralama traseiro";
            if(Contem(texto,"fork","garfo"))return "Garfo dianteiro";
            if(grupo=="Rodas")return p.z>0f?"Roda dianteira":"Roda traseira";
            if(Contem(texto,"motor","engine"))return "Motor";
            return grupo+" · peça";
        }
        static bool Contem(string s, params string[] termos) { foreach (var t in termos) if (s.Contains(t)) return true; return false; }
        static string Caminho(Transform t, Transform raiz)
        {
            string s = "";
            while (t != null && t != raiz) { s = t.name + "[" + IndiceDoNome(t) + "]/" + s; t = t.parent; }
            return s;
        }
        static int IndiceDoNome(Transform t)
        {
            int i = 0; if (t.parent == null) return 0;
            foreach (Transform irmao in t.parent) { if (irmao == t) break; if (irmao.gameObject.activeSelf && irmao.name == t.name) i++; }
            return i;
        }
        static string Semantica(Transform t, Transform raiz)
        {
            string s = ""; int n = 0;
            while (t != null && t != raiz && n++ < 4) { s += " " + t.name; t = t.parent; }
            return s;
        }
        public Escolha Estado(Peca p)
        {
            if (!escolhas.TryGetValue(p.id, out var e)) { e = new Escolha { id = p.id, cor = p.original }; escolhas.Add(p.id, e); }
            return e;
        }
        public void Pintar(Peca p, Color cor, int acabamento)
        {
            if (p == null || !Pecas.Contains(p)) return;
            var e = Estado(p); e.pintada = true; e.cor = new Color(Mathf.Clamp01(cor.r), Mathf.Clamp01(cor.g), Mathf.Clamp01(cor.b), 1f);
            e.acabamento = Mathf.Clamp(acabamento, 0, 2); Aplicar(p); Salvar();
        }
        public void Retirar(Peca p, bool retirar)
        {
            if (p == null || !p.podeRetirar) return;
            Estado(p).retirada = retirar; Aplicar(p); AtualizarEscape(); moto.Rabeta?.ReverApoio(); Salvar();
        }
        public void MontarGrupo(bool escape, bool montar)
        {
            var montagem=moto.GetComponent<MotoMontagem>();var slot=montagem?.Encontrar(escape?MotoSlot.Escape:MotoSlot.Placa);
            if(slot!=null){montagem.Instalar(slot,montar?"original":"nenhuma");return;}
            foreach (var p in Pecas) if (p.podeRetirar && (escape ? p.escape : p.placa))
            { Estado(p).retirada = !montar; Aplicar(p); }
            AtualizarEscape(); moto.Rabeta?.ReverApoio(); Salvar();
        }
        public bool GrupoMontado(bool escape)
        {
            var slot=moto.GetComponent<MotoMontagem>()?.Encontrar(escape?MotoSlot.Escape:MotoSlot.Placa);
            if(slot!=null)return slot.exibida!="nenhuma";
            foreach (var p in Pecas) if (p.podeRetirar && (escape ? p.escape : p.placa) && !Estado(p).retirada) return true;
            return false;
        }
        public bool GrupoRetiradoLegado(bool escape)
        {
            foreach(var p in Pecas)if((escape?p.escape:p.placa)&&escolhas.TryGetValue(p.id,out var e)&&e.retirada)return true;
            return false;
        }
        public bool Retirado(Renderer renderer)
        {
            if(moto.GetComponent<MotoMontagem>()?.Escondido(renderer)==true)return true;
            foreach(var p in Pecas)if(p.renderer==renderer && p.podeRetirar && escolhas.TryGetValue(p.id,out var e) && e.retirada)return true;
            return false;
        }
        public void Restaurar(Peca p)
        {
            escolhas.Remove(p.id); p.renderer.SetPropertyBlock(null, p.material);
            if(p.outros!=null)foreach(var a in p.outros)if(a.renderer!=null)a.renderer.SetPropertyBlock(null,a.material);
            if (p.podeRetirar) p.renderer.enabled = true;
            AtualizarEscape(); moto.Rabeta?.ReverApoio(); Salvar();
        }
        public void RestaurarTudo()
        {
            moto.GetComponent<MotoMontagem>()?.RestaurarTudo();
            escolhas.Clear();
            foreach (var p in Pecas) { if (p.renderer == null) continue; p.renderer.SetPropertyBlock(null, p.material);if(p.outros!=null)foreach(var a in p.outros)if(a.renderer!=null)a.renderer.SetPropertyBlock(null,a.material); if (p.podeRetirar) p.renderer.enabled = true; }
            AtualizarEscape(); moto.Rabeta?.ReverApoio(); Salvar();
        }
        void Aplicar(Peca p)
        {
            if (p.renderer == null || p.material >= p.renderer.sharedMaterials.Length || !escolhas.TryGetValue(p.id, out var e)) return;
            if (p.podeRetirar) p.renderer.enabled = !e.retirada && moto.GetComponent<MotoMontagem>()?.Escondido(p.renderer)!=true;
            if (!e.pintada) return;
            AplicarCor(p.renderer,p.material,e);
            if(p.outros!=null)foreach(var a in p.outros)if(a.renderer!=null)AplicarCor(a.renderer,a.material,e);
        }
        void AplicarCor(Renderer renderer,int material,Escolha e)
        {
            renderer.GetPropertyBlock(bloco, material);
            bloco.SetColor("_BaseColor", e.cor); bloco.SetColor("_Color", e.cor);
            bloco.SetFloat("_Smoothness", e.acabamento == 0 ? 0.1f : e.acabamento == 1 ? 0.42f : 0.88f);
            bloco.SetFloat("_Glossiness", e.acabamento == 0 ? 0.1f : e.acabamento == 1 ? 0.42f : 0.88f);
            renderer.SetPropertyBlock(bloco, material); bloco.Clear();
        }
        void AtualizarEscape()
        {
            if (moto == null || moto.exhaust == null) return;
            if(moto.GetComponent<MotoMontagem>()?.Encontrar(MotoSlot.Escape)!=null)return;
            bool on = Escapes == 0 || GrupoMontado(true);
            // Sem ponteira montada, não deixa uma chama suspensa na antiga boca invisível.
            moto.exhaust.gameObject.SetActive(on);
        }
        void LateUpdate()
        {
            if (sujo && Time.unscaledTime >= gravarEm) GravarAgora();
            foreach (var p in Pecas) if (p.podeRetirar && p.renderer != null && escolhas.TryGetValue(p.id, out var e)) p.renderer.enabled = !e.retirada && moto.GetComponent<MotoMontagem>()?.Escondido(p.renderer)!=true;
        }
        void Salvar() { Revisao++;if(moto.remote)return;sujo = true; gravarEm = Time.unscaledTime + 0.25f; }
        void OnApplicationPause(bool p) { if (p) GravarAgora(); }
        void OnDestroy() { GravarAgora(); }
        public void GravarAgora()
        {
            if (!sujo || moto==null || moto.remote) return; sujo = false;
            var a = new Arquivo(); foreach (var e in escolhas.Values) if (e.pintada || e.retirada) a.pecas.Add(e);
            PlayerPrefs.SetString(chavePersonalizacao, JsonUtility.ToJson(a)); PlayerPrefs.Save();
        }
        public List<ConfiguracaoMoto.CorPeca> CapturarCores()
        {
            var lista=new List<ConfiguracaoMoto.CorPeca>();
            foreach(var p in Pecas)if(escolhas.TryGetValue(p.id,out var e)&&(e.pintada||e.retirada))
                lista.Add(new ConfiguracaoMoto.CorPeca{chave=ConfiguracaoMoto.Hash(p.id),cor=(Color32)e.cor,acabamento=(byte)e.acabamento,pintada=e.pintada,retirada=e.retirada});
            return lista;
        }
        public void ReceberCores(List<ConfiguracaoMoto.CorPeca> cores)
        {
            if(!moto.remote)return;
            escolhas.Clear();foreach(var p in Pecas){if(p.renderer==null)continue;p.renderer.SetPropertyBlock(null,p.material);if(p.outros!=null)foreach(var a in p.outros)if(a.renderer!=null)a.renderer.SetPropertyBlock(null,a.material);if(p.podeRetirar)p.renderer.enabled=!Retirado(p.renderer);}
            var porChave=new Dictionary<ulong,Peca>();foreach(var p in Pecas)porChave[ConfiguracaoMoto.Hash(p.id)]=p;
            foreach(var e in cores)if(porChave.TryGetValue(e.chave,out var p)){escolhas[p.id]=new Escolha{id=p.id,cor=e.cor,acabamento=e.acabamento,pintada=e.pintada,retirada=e.retirada&&p.podeRetirar};Aplicar(p);}
            AtualizarEscape();Revisao++;
        }
    }
}
