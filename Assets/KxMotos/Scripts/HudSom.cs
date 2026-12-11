using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Menu SOM da pausa: volume por categoria (KxSomMix), qualidade do áudio, som espacial e mudo geral.
    /// Tudo fica salvo no aparelho e é restaurado ao abrir o jogo.
    /// </summary>
    public partial class Hud
    {
        GameObject somPanel;
        readonly Text[] somTextos = new Text[9];
        Text somQualidadeText, somEspacialText, somMudoText;

        bool SomOpen => somPanel != null && somPanel.activeSelf;

        void BuildSom(Transform canvas)
        {
            KxSomMix.Aplicar();
            var c = new Vector2(0.5f, 0.5f);
            var p = Rect(canvas, "Som", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            somPanel = p.gameObject;
            somPanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.94f);

            var card = Rect(p, "Cartao", c, c, new Vector2(0f, 0f), new Vector2(920f, 950f));
            var cbg = card.gameObject.AddComponent<Image>(); Sliced(cbg, 0.8f); cbg.color = new Color(0.06f, 0.08f, 0.11f, 0.98f);
            Txt(card, "SOM", fontBold, 52, new Vector2(0f, 420f), TextAnchor.MiddleCenter, Color.white, 860f);
            var line = Rect(card, "Linha", c, c, new Vector2(0f, 384f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            float y = 330f; const float gap = 60f;
            somMudoText = VozRow(card, "Som", ref y, gap, _ => { KxSomMix.Mudo = !KxSomMix.Mudo; RefreshSom(); });
            for (int i = 0; i < KxSomMix.Nomes.Length; i++)
            {
                var canal = (KxSomMix.Canal)i;
                somTextos[i] = VozRow(card, KxSomMix.Nomes[i], ref y, gap, d => { KxSomMix.Definir(canal, KxSomMix.Volume(canal) + d * 0.1f); RefreshSom(); });
            }
            somQualidadeText = VozRow(card, "Qualidade do áudio", ref y, gap, d => { KxSomMix.NivelQualidade = (KxSomMix.Qualidade)Mathf.Clamp((int)KxSomMix.NivelQualidade + d, 0, 3); RefreshSom(); });
            somEspacialText = VozRow(card, "Áudio espacial", ref y, gap, _ => { KxSomMix.Espacial = !KxSomMix.Espacial; RefreshSom(); });

            MakeButton(card, "VOLTAR", c, new Vector2(0f, -425f), new Vector2(320f, 70f), 28).onClick.AddListener(CloseSom);
            somPanel.SetActive(false);
        }

        void OpenSom() => AbrirConfig(CatAudio);
        void CloseSom() { if (somPanel != null) somPanel.SetActive(false); RefreshPauseTexts(); }

        void RefreshSom()
        {
            if (somMudoText != null) somMudoText.text = KxSomMix.Mudo ? "Desligado" : "Ligado";
            for (int i = 0; i < somTextos.Length; i++)
                if (somTextos[i] != null) somTextos[i].text = Mathf.RoundToInt(KxSomMix.Volume((KxSomMix.Canal)i) * 100f) + "%";
            if (somQualidadeText != null) somQualidadeText.text = KxSomMix.Rotulo(KxSomMix.NivelQualidade);
            if (somEspacialText != null) somEspacialText.text = KxSomMix.Espacial ? "Ligado" : "Desligado";
            KxVoice.Instance?.AplicarVolume();
        }
    }
}
