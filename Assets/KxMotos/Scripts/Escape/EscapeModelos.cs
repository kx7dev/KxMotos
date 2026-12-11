using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Escapamentos modelados no Blender para cada moto (Tools/Escape): originais que substituem a malha do modelo e opções da
    /// oficina. Ficam em Resources/Escape/Modelos, no espaço do LeanPivot; não há escala nem encaixe em tempo de jogo.
    /// </summary>
    public static class EscapeModelos
    {
        public static readonly (int moto, string id, string nome, string descricao)[] Lista =
        {
            (0, "xj_4x1", "Sistema 4x1 em inox", "Completo · coletor 4x1 e ponteira lateral de titânio"), (0, "xj_curto", "Curto em carbono", "Completo · sob a pedaleira, com redutor de ruído"),
            (5, "bmw_titanio", "Sistema em titânio", "Completo · sem a caixa dianteira, ponta em carbono"), (5, "bmw_curto", "Curto em carbono", "Completo · saída baixa, com redutor de ruído"),
            (6, "mv_titanio", "Quatro saídas em titânio", "Do 4x1 para trás · quatro bocas abertas"), (6, "mv_carbono", "Saída dupla em carbono", "Do 4x1 para trás · duas bocas à direita"),
            (7, "africa_titanio", "Sistema em titânio", "Completo · silencioso longo, ponta em carbono"), (7, "africa_curto", "Curto em inox", "Completo · silencioso compacto com redutor de ruído"),
            (8, "ducati_alto", "Saída dupla alta", "Completo em titânio · duas bocas sob a rabeta"), (8, "ducati_direto", "Curtos sob o motor", "Completo em titânio · sem a caixa original"),
            (9, "cg160_estralador", "Estralador cromado", "Completo · tubo reto longo com protetor, miolo perfurado"), (9, "cg160_mini", "Mini cônico cromado", "Completo · cone curto com ponta preta e corte a 45°"), (9, "cg160_curto", "Curto por baixo", "Completo · preto, saída antes da roda traseira")
        };
        /// <summary>"Só o cano" (id "nenhuma", o mesmo dos saves e da rede): sem ponteira, com o tubo de cada moto no lugar.</summary>
        static readonly Dictionary<int, string> Canos = new Dictionary<int, string>
        {
            [0] = "4x1 direto, tubo de 2 pol com corte reto do lado direito", [3] = "Coletor de fábrica e só o toco do tubo na junção", [4] = "Toco fino depois da câmara do catalisador",
            [5] = "Coletor sem catalisador até o encaixe de 60 mm da ponteira", [6] = "As quatro bocas do 4x1x4 sem as capas", [7] = "Coletor 2x1 sem catalisador, cortado na junção", [8] = "Um cano por banco de cilindros, sob o motor",
            [9] = "Coletor de 1 1/4\" inteiro, do cabeçote até atrás da pedaleira, sem silencioso · personalização do jogo"
        };
        static string Recurso(int moto, string id) => "Escape/Modelos/" + (id == "original" ? "orig_" + moto : id == "nenhuma" ? "cano_" + moto : id);
        public static bool TemCano(int moto) => Canos.ContainsKey(moto) && Resources.Load<GameObject>(Recurso(moto, "nenhuma")) != null;
        public static string TextoCano(int moto) => Canos.TryGetValue(moto, out var t) ? t : "";
        public static bool Tem(int moto, string id) { if (id == "nenhuma") return TemCano(moto); foreach (var l in Lista) if (l.moto == moto && l.id == id) return true; return false; }
        public static void Variantes(MotoMontagem.Slot s, int moto)
        {
            foreach (var l in Lista) if (l.moto == moto && !s.variantes.Exists(v => v.id == l.id) && Resources.Load<GameObject>(Recurso(moto, l.id)) != null) s.variantes.Add(new MotoMontagem.Variante(l.id, l.nome, l.descricao));
        }
        public static EscapePeca Criar(MotoController m, int moto, string id)
        {
            var fonte = Resources.Load<GameObject>(Recurso(moto, id)); if (fonte == null) throw new System.InvalidOperationException("Escapamento ausente: " + Recurso(moto, id));
            var g = Object.Instantiate(fonte, m.leanPivot, false); g.name = "Sistema_" + (id == "original" ? "fabrica" : id); foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2; return g.GetComponent<EscapePeca>();
        }

        /// <summary>
        /// Troca a malha antiga do escapamento de fábrica pela remodelada. Na XJ6F isso também resolve os dois escapamentos que o
        /// prefab desenhava um por cima do outro (o original e um esportivo). Na Ducati, só o tampão de cada saída é trocado.
        /// </summary>
        public static EscapePeca Substituir(MotoController m, int moto, Dictionary<MotoSlot, List<Renderer>> grupos)
        {
            bool parcial = moto == 8; if (moto != 0 && moto != 5 && moto != 7 && !parcial || Resources.Load<GameObject>(Recurso(moto, "original")) == null || !grupos.TryGetValue(MotoSlot.Escape, out var lista)) return null;
            if ((moto == 0 || moto == 5 || moto == 7) && MotoImportadaPG2.Modelo(moto) == null) return null;    // o trajeto foi medido no modelo em uso
            for (int i = lista.Count - 1; i >= 0; i--)
            {
                var r = lista[i]; if (parcial && !MotoPecasSlots.Texto(r, m.leanPivot).Contains("/object_106/")) continue;
                r.enabled = false; r.gameObject.SetActive(false); lista.RemoveAt(i);
            }
            var p = Criar(m, moto, "original"); foreach (var r in p.GetComponentsInChildren<Renderer>()) lista.Add(r); return p;
        }

        /// <summary>Sem ponteira: o gás (e a chama) sai no fim do coletor que ficou na moto, não de um ponto antigo no ar.</summary>
        public static void BocaDoColetor(MotoController m, int moto, ExhaustFx ex)
        {
            Vector3 p = default, d = Vector3.back; float raio = .020f, melhor = -1f; foreach (var t in EscapeFichas.Para(moto, "nenhuma").trajeto) if ((t.fixo || moto == 0 || moto == 5 || moto == 7) && t.regiaoFim > melhor && t.regiaoFim < 5.6f) { melhor = t.regiaoFim; var a = t.pontos; p = a[a.Length - 1]; d = (a[a.Length - 1] - a[a.Length - 2]).normalized; raio = Mathf.Min(.03f, t.raio * .85f); }
            if (melhor < 0f) { ex.gameObject.SetActive(false); return; }
            ex.FixarBoca(m.leanPivot, p, d, raio, false);
        }
    }
}
