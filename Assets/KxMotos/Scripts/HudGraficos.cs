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
            var p = Rect(canvas, "Graficos", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            gfxPanel = p.gameObject;
            gfxPanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.94f);

            Txt(p, "GRÁFICOS", fontBold, 72, new Vector2(-620f, 455f), TextAnchor.MiddleLeft, Color.white, 600f).rectTransform.pivot = new Vector2(0f, 0.5f);
            var line = Rect(p, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-620f, 405f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            MakeButton(p, "PERSONALIZAR HUD", new Vector2(0.5f, 0.5f), new Vector2(-110f, 450f), new Vector2(330f, 64f), 26).onClick.AddListener(() => BeginLayoutEdit(true));
            MakeButton(p, "RESTAURAR PADRÃO", new Vector2(0.5f, 0.5f), new Vector2(250f, 450f), new Vector2(330f, 64f), 26).onClick.AddListener(() => { Gfx.ResetDefaults(); RefreshGraphics(); });
            MakeButton(p, "VOLTAR", new Vector2(0.5f, 0.5f), new Vector2(530f, 450f), new Vector2(200f, 64f), 26).onClick.AddListener(CloseGraphics);

            // lista com rolagem
            const float W = 1240f, RowH = 56f, HeadH = 62f;
            var view = Rect(p, "Lista", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -45f), new Vector2(W + 20f, 840f));
            view.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.025f);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Rect(view, "Conteudo", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(W, 100f));
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.content = content; sr.viewport = view;
            sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 45f;
            sr.inertia = true; sr.decelerationRate = 0.12f;

            float y = 10f;
            // predefinição (muda tudo de uma vez)
            y = Row(content, y, RowH, "Predefinição", true, out presetText, dir =>
            {
                int cur = Gfx.CurrentPreset();
                int next = cur < 0 ? (dir > 0 ? 0 : 3) : (cur + dir + 4) % 4;
                Gfx.ApplyPreset(next);
                RefreshGraphics();
            });
            y += 12f;

            string group = null;
            gfxRows.Clear();
            foreach (var o in Gfx.Opts)
            {
                if (o.group != group)
                {
                    group = o.group;
                    var h = Txt(content, group, fontBold, 28, Vector2.zero, TextAnchor.MiddleLeft, Accent, 600f);
                    var hr = h.rectTransform;
                    hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 1f); hr.pivot = new Vector2(0f, 0.5f);
                    hr.anchoredPosition = new Vector2(-W * 0.5f + 24f, -(y + HeadH * 0.6f));
                    y += HeadH;
                }
                var opt = o;
                y = Row(content, y, RowH, o.label, false, out Text vt, dir =>
                {
                    int n = opt.names.Length;
                    Gfx.Set(opt, (opt.value + dir + n) % n);
                    RefreshGraphics();
                });
                gfxRows.Add((o, vt));
            }
            content.sizeDelta = new Vector2(W, y + 20f);

            Txt(p, "As escolhas ficam salvas. Role a lista com a roda do mouse ou arrastando.", fontSemi, 20, new Vector2(0f, -492f),
                TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 1200f);

            // FPS no canto da tela
            fpsText = Txt(canvas, "", fontBold, 26, Vector2.zero, TextAnchor.UpperLeft, new Color(0.6f, 1f, 0.6f), 300f);
            var fr = fpsText.rectTransform;
            fr.anchorMin = fr.anchorMax = new Vector2(0f, 1f); fr.pivot = new Vector2(0f, 1f);
            fr.anchoredPosition = new Vector2(24f, -20f);
            fpsText.gameObject.SetActive(false);

            RefreshGraphics();
            gfxPanel.SetActive(false);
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

        void OpenGraphics()
        {
            if (gfxPanel == null) return;
            RefreshGraphics();
            gfxPanel.SetActive(true);
        }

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
