using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Vegetação real do mapa Projeto Grau 2 (montada no editor pelo KxNaturezaFerramentas): fica no objeto "KxNatureza"
    /// da cena do mapa, que guarda as árvores e arbustos novos (modelos reais da Poly Haven, CC0) e a lista das peças
    /// originais que eles substituem. A cena é salva com os originais ligados e "KxNatureza" desligado; no jogo, o
    /// KxVegetacao chama Aplicar com a opção "Árvores" do menu de gráficos (realistas no PC, simples no celular).
    /// Os colisores das árvores originais continuam valendo nos dois modos.
    /// </summary>
    public class KxNaturezaTroca : MonoBehaviour
    {
        [Tooltip("Renderers das árvores e arbustos originais que os modelos novos substituem.")]
        public Renderer[] originais = new Renderer[0];
        [Tooltip("LODGroups das peças originais (desligados junto, para não trocarem de nível à toa).")]
        public LODGroup[] gruposOriginais = new LODGroup[0];
        [Tooltip("Colisores de peças originais com outro formato (pedras antigas): só valem no modo simples; os rochedos novos têm o deles.")]
        public Collider[] colisoresOriginais = new Collider[0];
        [Tooltip("Raiz com os modelos novos.")]
        public GameObject novos;

        public bool Realista { get; private set; }

        public void Aplicar(bool realista)
        {
            Realista = realista;
            if (novos != null) novos.SetActive(realista);
            foreach (var g in gruposOriginais) if (g != null) g.enabled = !realista;
            foreach (var r in originais) if (r != null) r.enabled = !realista;
            foreach (var c in colisoresOriginais) if (c != null) c.enabled = !realista;
        }
    }
}
