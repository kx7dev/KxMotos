using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Personalizar o HUD (Pausa > PERSONALIZAR HUD, ou Gráficos > PERSONALIZAR HUD):
    /// arraste qualquer botão/painel para outro lugar, mude o tamanho de cada um (ou de tudo)
    /// e a transparência do HUD. Fica salvo no aparelho; "PADRÃO" volta ao desenho original.
    /// PC e celular guardam o layout em chaves separadas (o PC não tem os botões de toque).
    /// </summary>
    public partial class Hud
    {
        class HudItem
        {
            public string id, label;
            public RectTransform rt;
            public Vector2 defPos;
            public RectTransform handle;
            public Image outline;
        }

        readonly List<HudItem> layoutItems = new List<HudItem>();
        HudItem selectedItem;               // null = tudo
        bool layoutEditing, layoutFromGraphics;
        GameObject layoutBar, layoutDim;
        Text layoutSelText, layoutSizeText, layoutAlphaText;
        CanvasGroup hudGroup;
        float hudUserScale = 1f, hudAlpha = 1f;

        // chaves salvas: o celular mantém as antigas ("kx_hud_"); o PC usa as suas ("kx_hud_pc_")
        static string LayoutPrefix => Plataforma.Toque ? "kx_hud_" : "kx_hud_pc_";
        // tamanho inicial do HUD: 100% no celular; 90% no PC (monitor 16:9 visto de mais longe, mira com mouse)
        static float DefaultHudScale => Plataforma.Toque ? 1f : 0.9f;
        const float MinItemScale = 0.5f, MaxItemScale = 2f;
        const float MinHudScale = 0.7f, MaxHudScale = 1.3f;
        const float MinHudAlpha = 0.3f;

        // ------------------------------------------------------------------ registro e preferências
        /// <summary>Marca um elemento do HUD como móvel e aplica a posição/tamanho salvos.</summary>
        void Reg(RectTransform rt, string id, string label)
        {
            if (rt == null) return;
            rt.name = id;
            var it = new HudItem { id = id, label = label, rt = rt, defPos = rt.anchoredPosition };
            layoutItems.Add(it);
            string k = LayoutPrefix + id;
            if (PlayerPrefs.HasKey(k + "_x"))
                rt.anchoredPosition = new Vector2(PlayerPrefs.GetFloat(k + "_x"), PlayerPrefs.GetFloat(k + "_y"));
            float sc = Mathf.Clamp(PlayerPrefs.GetFloat(k + "_s", 1f), MinItemScale, MaxItemScale);
            rt.localScale = new Vector3(sc, sc, 1f);
        }

        void LoadHudPrefs()
        {
            hudUserScale = Mathf.Clamp(PlayerPrefs.GetFloat(LayoutPrefix + "escala", DefaultHudScale), MinHudScale, MaxHudScale);
            hudAlpha = Mathf.Clamp(PlayerPrefs.GetFloat(LayoutPrefix + "opacidade", 1f), MinHudAlpha, 1f);
        }

        void SaveLayout()
        {
            foreach (var it in layoutItems)
            {
                string k = LayoutPrefix + it.id;
                PlayerPrefs.SetFloat(k + "_x", it.rt.anchoredPosition.x);
                PlayerPrefs.SetFloat(k + "_y", it.rt.anchoredPosition.y);
                PlayerPrefs.SetFloat(k + "_s", it.rt.localScale.x);
            }
            PlayerPrefs.SetFloat(LayoutPrefix + "escala", hudUserScale);
            PlayerPrefs.SetFloat(LayoutPrefix + "opacidade", hudAlpha);
            PlayerPrefs.Save();
        }

        void ResetLayout()
        {
            foreach (var it in layoutItems)
            {
                it.rt.anchoredPosition = it.defPos;
                it.rt.localScale = Vector3.one;
                string k = LayoutPrefix + it.id;
                PlayerPrefs.DeleteKey(k + "_x"); PlayerPrefs.DeleteKey(k + "_y"); PlayerPrefs.DeleteKey(k + "_s");
            }
            hudUserScale = DefaultHudScale; hudAlpha = 1f;
            PlayerPrefs.DeleteKey(LayoutPrefix + "escala"); PlayerPrefs.DeleteKey(LayoutPrefix + "opacidade");
            PlayerPrefs.Save();
            UpdateHudSafeArea(true);
            RefreshLayoutBar();
        }

        // ------------------------------------------------------------------ barra de edição
        void BuildLayoutEditor(Transform canvas)
        {
            // escurece o jogo por baixo do HUD (fica atrás de tudo)
            var dim = Rect(canvas, "HUD_Edicao_Fundo", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0.01f, 0.02f, 0.04f, 0.55f);
            dimImg.raycastTarget = false;
            dim.SetAsFirstSibling();
            layoutDim = dim.gameObject;
            layoutDim.SetActive(false);

            // barra no meio da tela (o meio quase nunca tem botão)
            var bar = Rect(canvas, "HUD_Edicao", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1060f, 250f));
            var bg = bar.gameObject.AddComponent<Image>(); Sliced(bg, 0.5f); bg.color = new Color(0.02f, 0.03f, 0.05f, 0.92f);
            var bd = Img(bar, sBorder9, Vector2.zero, new Vector2(1060f, 250f), new Color(Accent.r, Accent.g, Accent.b, 0.9f), Image.Type.Sliced);
            bd.pixelsPerUnitMultiplier = 1f / 0.5f;
            layoutBar = bar.gameObject;

            Txt(bar, "PERSONALIZAR HUD", fontBold, 34, new Vector2(0f, 96f), TextAnchor.MiddleCenter, Color.white, 900f);
            Txt(bar, "Arraste os botões para mudar de lugar. Toque em um para mudar só o tamanho dele.", fontSemi, 21,
                new Vector2(0f, 62f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f), 1000f);

            // linha 1: seleção e tamanho
            layoutSelText = Txt(bar, "", fontBold, 24, new Vector2(-330f, 8f), TextAnchor.MiddleCenter, new Color(0.75f, 0.88f, 1f), 330f);
            MakeButton(bar, "TUDO", new Vector2(0.5f, 0.5f), new Vector2(-95f, 8f), new Vector2(130f, 58f), 24).onClick.AddListener(() => SelectItem(null));
            MakeButton(bar, "–", new Vector2(0.5f, 0.5f), new Vector2(60f, 8f), new Vector2(70f, 58f), 34).onClick.AddListener(() => ChangeSize(-1));
            layoutSizeText = Txt(bar, "", fontBold, 24, new Vector2(210f, 8f), TextAnchor.MiddleCenter, Color.white, 220f);
            MakeButton(bar, "+", new Vector2(0.5f, 0.5f), new Vector2(360f, 8f), new Vector2(70f, 58f), 34).onClick.AddListener(() => ChangeSize(+1));

            // linha 2: transparência, padrão e pronto
            MakeButton(bar, "–", new Vector2(0.5f, 0.5f), new Vector2(-440f, -72f), new Vector2(70f, 58f), 34).onClick.AddListener(() => ChangeAlpha(-1));
            layoutAlphaText = Txt(bar, "", fontBold, 24, new Vector2(-290f, -72f), TextAnchor.MiddleCenter, Color.white, 220f);
            MakeButton(bar, "+", new Vector2(0.5f, 0.5f), new Vector2(-140f, -72f), new Vector2(70f, 58f), 34).onClick.AddListener(() => ChangeAlpha(+1));
            MakeButton(bar, "PADRÃO", new Vector2(0.5f, 0.5f), new Vector2(110f, -72f), new Vector2(190f, 58f), 24).onClick.AddListener(ResetLayout);
            MakeButton(bar, "PRONTO", new Vector2(0.5f, 0.5f), new Vector2(350f, -72f), new Vector2(230f, 58f), 26).onClick.AddListener(EndLayoutEdit);

            layoutBar.SetActive(false);
        }

        void BeginLayoutEdit(bool fromGraphics)
        {
            if (layoutBar == null || layoutEditing) return;
            layoutEditing = true;
            layoutFromGraphics = fromGraphics;
            CloseGraphics();
            if (pausePanel != null) pausePanel.SetActive(false);
            if (bigPanel != null) bigPanel.gameObject.SetActive(false);
            if (hintBadge != null) hintBadge.gameObject.SetActive(true);   // aparece só durante a edição
            UpdateNewHud();                                                // já com o texto de exemplo
            Canvas.ForceUpdateCanvases();

            foreach (var it in layoutItems) MakeHandle(it);
            layoutDim.SetActive(true);
            layoutBar.SetActive(true);
            layoutBar.transform.SetAsLastSibling();
            SelectItem(null);
        }

        void EndLayoutEdit()
        {
            if (!layoutEditing) return;
            SaveLayout();
            foreach (var it in layoutItems)
            {
                if (it.handle != null) Destroy(it.handle.gameObject);
                it.handle = null; it.outline = null;
            }
            layoutEditing = false;
            layoutDim.SetActive(false);
            layoutBar.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);   // volta para a pausa (o jogo continua parado)
            if (layoutFromGraphics) OpenGraphics();
            Toast("HUD salvo");
        }

        /// <summary>Área de toque por cima do item: recebe o arrasto e bloqueia o botão enquanto edita.</summary>
        void MakeHandle(HudItem it)
        {
            if (!it.rt.gameObject.activeInHierarchy) return;
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(it.rt);
            Vector2 size = new Vector2(Mathf.Max(b.size.x, 60f), Mathf.Max(b.size.y, 60f)) + new Vector2(12f, 12f);
            var h = Rect(it.rt, "Mover", it.rt.pivot, new Vector2(0.5f, 0.5f), b.center, size);
            var hit = h.gameObject.AddComponent<Image>();
            hit.color = new Color(Accent.r, Accent.g, Accent.b, 0.1f);
            hit.raycastTarget = true;
            var ol = Img(h, sBorder9, Vector2.zero, size, Color.white, Image.Type.Sliced);
            ol.rectTransform.anchorMin = Vector2.zero; ol.rectTransform.anchorMax = Vector2.one; ol.rectTransform.sizeDelta = Vector2.zero;
            ol.pixelsPerUnitMultiplier = 1f / 0.3f;
            var drag = h.gameObject.AddComponent<HudDragHandle>();
            drag.hud = this;
            drag.id = it.id;
            it.handle = h;
            it.outline = ol;
        }

        HudItem FindItem(string id)
        {
            foreach (var it in layoutItems) if (it.id == id) return it;
            return null;
        }

        internal void OnHandleDown(string id) => SelectItem(FindItem(id));

        internal void OnHandleDrag(string id, Vector2 screenDelta)
        {
            var it = FindItem(id);
            if (it == null || hudRoot == null) return;
            float f = (rootCanvas != null ? rootCanvas.scaleFactor : 1f) * Mathf.Max(0.01f, hudRoot.localScale.x);
            it.rt.anchoredPosition += screenDelta / f;
            KeepInside(it);
        }

        /// <summary>Não deixa o item sair da tela (área segura).</summary>
        void KeepInside(HudItem it)
        {
            if (it.handle == null) return;
            var corners = new Vector3[4];
            it.handle.GetWorldCorners(corners);
            Vector2 min = hudRoot.InverseTransformPoint(corners[0]), max = hudRoot.InverseTransformPoint(corners[2]);
            Rect area = hudRoot.rect;
            Vector2 fix = Vector2.zero;
            if (max.x - min.x < area.width) { if (min.x < area.xMin) fix.x = area.xMin - min.x; else if (max.x > area.xMax) fix.x = area.xMax - max.x; }
            if (max.y - min.y < area.height) { if (min.y < area.yMin) fix.y = area.yMin - min.y; else if (max.y > area.yMax) fix.y = area.yMax - max.y; }
            it.rt.anchoredPosition += fix;
        }

        void SelectItem(HudItem it)
        {
            selectedItem = it;
            foreach (var x in layoutItems)
                if (x.outline != null) x.outline.color = x == it ? Accent : new Color(1f, 1f, 1f, it == null ? 0.75f : 0.35f);
            RefreshLayoutBar();
        }

        void ChangeSize(int dir)
        {
            if (selectedItem != null)
            {
                float sc = Mathf.Clamp(Mathf.Round((selectedItem.rt.localScale.x + dir * 0.1f) * 10f) / 10f, MinItemScale, MaxItemScale);
                selectedItem.rt.localScale = new Vector3(sc, sc, 1f);
                KeepInside(selectedItem);
            }
            else
            {
                hudUserScale = Mathf.Clamp(Mathf.Round((hudUserScale + dir * 0.05f) * 20f) / 20f, MinHudScale, MaxHudScale);
                UpdateHudSafeArea(true);
            }
            RefreshLayoutBar();
        }

        void ChangeAlpha(int dir)
        {
            hudAlpha = Mathf.Clamp(Mathf.Round((hudAlpha + dir * 0.1f) * 10f) / 10f, MinHudAlpha, 1f);
            if (hudGroup != null) hudGroup.alpha = hudAlpha;
            RefreshLayoutBar();
        }

        void RefreshLayoutBar()
        {
            if (layoutSelText == null) return;
            layoutSelText.text = selectedItem != null ? selectedItem.label.ToUpperInvariant() : "HUD INTEIRO";
            float sc = selectedItem != null ? selectedItem.rt.localScale.x : hudUserScale;
            layoutSizeText.text = "TAMANHO " + Mathf.RoundToInt(sc * 100f) + "%";
            layoutAlphaText.text = "OPACIDADE " + Mathf.RoundToInt(hudAlpha * 100f) + "%";
        }
    }

    /// <summary>Arrasta um item do HUD no modo "Personalizar HUD" (mouse ou dedo).</summary>
    public class HudDragHandle : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public Hud hud;
        public string id;

        public void OnPointerDown(PointerEventData e) { if (hud != null) hud.OnHandleDown(id); }
        public void OnPointerUp(PointerEventData e) { }
        public void OnPointerClick(PointerEventData e) { }
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) { if (hud != null) hud.OnHandleDrag(id, e.delta); }
        public void OnEndDrag(PointerEventData e) { }
    }
}
