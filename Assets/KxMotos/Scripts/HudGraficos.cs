using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Painel de gráficos (Esc > GRÁFICOS): todas as opções de Gfx em uma lista com rolagem,
    /// cada uma com &lt; e &gt; para trocar o valor (funciona com mouse e com o dedo).
    /// </summary>
    public partial class Hud
    {
        GameObject gfxPanel;
        readonly List<(Gfx.Opt opt, Text value)> gfxRows = new List<(Gfx.Opt, Text)>();
        Text presetText, fpsText;
        float fpsTimer, fpsFrames;

        void BuildGraphics(Transform canvas)
        {
            // as opções de gráfico ficam em Configurações > Gráficos (HudConfig.cs); aqui só o FPS no topo
            fpsText = Txt(canvas, "", fontBold, 22, Vector2.zero, TextAnchor.UpperCenter, KxTema.Verde, 300f);
            var fr = fpsText.rectTransform;
            fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 1f); fr.pivot = new Vector2(0.5f, 1f);
            fr.anchoredPosition = new Vector2(0f, -8f);
            fpsText.gameObject.SetActive(false);
        }

        float Row(RectTransform content, float y, float h, string label, bool highlight, out Text valueText, System.Action<int> change)
        {
            var row = Rect(content, "Linha", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(content.sizeDelta.x - 20f, h - 6f));
            var bg = row.gameObject.AddComponent<Image>();
            Sliced(bg, 0.5f);
            bg.color = highlight ? new Color(Accent.r, Accent.g, Accent.b, 0.22f) : new Color(1f, 1f, 1f, 0.05f);
            bg.raycastTarget = false;

            var l = Txt(row, label, highlight ? fontBold : fontSemi, highlight ? 28 : 25, new Vector2(-row.sizeDelta.x * 0.5f + 28f, 0f), TextAnchor.MiddleLeft, Color.white, 620f);
            l.rectTransform.pivot = new Vector2(0f, 0.5f);

            float cx = row.sizeDelta.x * 0.5f - 240f;
            MakeButton(row, "<", new Vector2(0.5f, 0.5f), new Vector2(cx - 180f, 0f), new Vector2(64f, h - 14f), 30).onClick.AddListener(() => change(-1));
            MakeButton(row, ">", new Vector2(0.5f, 0.5f), new Vector2(cx + 180f, 0f), new Vector2(64f, h - 14f), 30).onClick.AddListener(() => change(+1));
            valueText = Txt(row, "", fontBold, 26, new Vector2(cx, 0f), TextAnchor.MiddleCenter, highlight ? Color.white : new Color(0.75f, 0.88f, 1f), 290f);
            return y + h;
        }

        void RefreshGraphics()
        {
            foreach (var (opt, value) in gfxRows)
                if (value != null) value.text = opt.names[Mathf.Clamp(opt.value, 0, opt.names.Length - 1)];
            if (presetText != null)
            {
                int p = Gfx.CurrentPreset();
                presetText.text = p < 0 ? "Personalizado" : Gfx.PresetNames[p];
            }
        }

        void OpenGraphics() => AbrirConfig(CatGraficos);

        void CloseGraphics()
        {
            if (gfxPanel != null) gfxPanel.SetActive(false);
        }

        bool GraphicsOpen => gfxPanel != null && gfxPanel.activeSelf;

        void UpdateFps()
        {
            if (fpsText == null) return;
            if (fpsText.gameObject.activeSelf != Gfx.ShowFps) fpsText.gameObject.SetActive(Gfx.ShowFps);
            if (!Gfx.ShowFps) return;
            fpsFrames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f)
            {
                fpsText.text = Mathf.RoundToInt(fpsFrames / fpsTimer) + " FPS";
                fpsFrames = 0f; fpsTimer = 0f;
            }
        }
    }
}
