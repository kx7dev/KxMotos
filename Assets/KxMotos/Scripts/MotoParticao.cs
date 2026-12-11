using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Separação fina das peças de uma moto: quem é dono de cada pedaço de malha, quais opções a oficina oferece e o que
    /// depende do quê. É aplicada depois do perfil antigo e vale também para as motos importadas, que não têm perfil.
    /// Gerada por Tools/Oficina/Reforma (motos.py) e Editor/KxReformaImportar; fica em Resources/Pecas/Particoes/moto_N.
    /// </summary>
    public sealed class MotoParticao : ScriptableObject
    {
        /// <summary>Pedaço de uma malha. slot -1 = fica sempre na moto; -2 = também fica, mas como peça própria (pedaleira que dobra).</summary>
        [Serializable] public sealed class Parte { public int slot = -1; public string parte = ""; public Mesh malha; }
        [Serializable] public sealed class Peca { public string caminho; public Parte[] partes = Array.Empty<Parte>(); }
        /// <summary>Variante da oficina: quais partes de fábrica continuam montadas e que geometria nova entra.</summary>
        [Serializable] public sealed class Opcao
        {
            public int slot; public string id, nome, descricao; public string[] mantem = Array.Empty<string>();
            public GameObject modelo; public bool naDirecao;
        }
        /// <summary>O slot (nas variantes listadas; vazio = todas) só fica montado se o outro estiver numa das variantes aceitas.</summary>
        [Serializable] public sealed class Dependencia { public int slot; public string[] variantes = Array.Empty<string>(); public int requer; public string[] aceita = Array.Empty<string>(); }
        [Serializable] public sealed class Condicao { public int slot; public string[] variantes = Array.Empty<string>(); }
        /// <summary>Geometria que só existe enquanto todas as condições valem (ex.: suporte do painel quando a frente sai).
        /// mover: slot que passa a girar com o guidão nesse estado.</summary>
        [Serializable] public sealed class Apoio { public string nome; public GameObject modelo; public bool naDirecao; public int mover = -1; public Condicao[] quando = Array.Empty<Condicao>(); }
        [Serializable] public sealed class NomeSlot { public int slot; public string nome; }

        public int moto, versao = 1;
        public Peca[] pecas = Array.Empty<Peca>();
        public Opcao[] opcoes = Array.Empty<Opcao>();
        public Dependencia[] dependencias = Array.Empty<Dependencia>();
        public Apoio[] apoios = Array.Empty<Apoio>();
        public NomeSlot[] nomes = Array.Empty<NomeSlot>();
        /// <summary>Variantes antigas que saíram ("Frente/compacta=original"): o save antigo cai na substituta.</summary>
        public string[] trocas = Array.Empty<string>();

        public static bool Desligada;   // só a exportação de autoria usa
        public static MotoParticao Para(int tipo) => Desligada ? null : Resources.Load<MotoParticao>("Pecas/Particoes/moto_" + tipo);

        public Opcao OpcaoDe(MotoSlot s, string id) => Array.Find(opcoes, o => o.slot == (int)s && o.id == id);
        public string NomeDe(MotoSlot s) => Array.Find(nomes, n => n.slot == (int)s)?.nome;
        public string Migrar(MotoSlot s, string id)
        {
            string chave = s + "/" + id + "=";
            foreach (var t in trocas) if (t.StartsWith(chave, StringComparison.Ordinal)) return t.Substring(chave.Length);
            return id;
        }

        /// <summary>Redistribui os pedaços entre os slots. Devolve a parte de cada renderer e os fragmentos criados.</summary>
        public void Aplicar(MotoController m, Dictionary<MotoSlot, List<Renderer>> grupos, Dictionary<Renderer, string> partes, Dictionary<Renderer, List<Renderer>> fragmentos, Dictionary<Renderer, int[]> triangulos)
        {
            // resolve tudo antes de criar nós novos: os caminhos foram gravados sem eles
            var alvos = new List<(Renderer r, Peca p)>();
            foreach (var p in pecas)
            {
                var t = MotoOficinaPerfil.Resolver(m.leanPivot, p.caminho); var r = t != null ? t.GetComponent<Renderer>() : null;
                if (r == null) { Debug.LogError("Oficina: peça ausente na partição da moto " + moto + ": " + p.caminho); continue; }
                alvos.Add((r, p));
            }
            foreach (var (r, p) in alvos)
            {
                foreach (var g in grupos.Values) g.Remove(r);
                if (p.partes.Length == 1 && p.partes[0].malha == null)
                {
                    if (p.partes[0].slot >= 0) grupos[(MotoSlot)p.partes[0].slot].Add(r);
                    partes[r] = p.partes[0].parte;
                    continue;
                }
                var mf = r.GetComponent<MeshFilter>(); var sk = r as SkinnedMeshRenderer; var lista = new List<Renderer>(); bool temFixa = false;
                string caminho = MotoOficinaPerfil.Caminho(r.transform, m.leanPivot);
                foreach (var pt in p.partes)
                {
                    if (pt.slot == -1) { temFixa = true; if (mf != null) mf.sharedMesh = pt.malha; else sk.sharedMesh = pt.malha; continue; }
                    var g = new GameObject("Parte_" + (pt.slot >= 0 ? (MotoSlot)pt.slot + "_" : "") + pt.parte); g.layer = r.gameObject.layer; g.transform.SetParent(r.transform, false); Renderer novo;
                    if (sk != null) { var s = g.AddComponent<SkinnedMeshRenderer>(); s.sharedMesh = pt.malha; s.bones = sk.bones; s.rootBone = sk.rootBone; s.localBounds = sk.localBounds; s.updateWhenOffscreen = true; novo = s; }
                    else { g.AddComponent<MeshFilter>().sharedMesh = pt.malha; novo = g.AddComponent<MeshRenderer>(); }
                    novo.sharedMaterials = r.sharedMaterials; novo.shadowCastingMode = r.shadowCastingMode; novo.receiveShadows = r.receiveShadows;
                    var conta = new int[pt.malha.subMeshCount]; for (int i = 0; i < conta.Length; i++) conta[i] = (int)pt.malha.GetIndexCount(i) / 3; triangulos[novo] = conta;
                    g.AddComponent<MaterialOrigemPeca>().caminho = caminho;
                    if (pt.slot >= 0) grupos[(MotoSlot)pt.slot].Add(novo); partes[novo] = pt.parte; lista.Add(novo);
                }
                if (!temFixa) r.enabled = false;
                fragmentos[r] = lista;
            }
        }
    }
}
