using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// HUDCustomizationController (Configurações > Interface e HUD > Personalizar HUD):
    ///  - abas Pilotando / A pé / Garupa: cada uma mostra só os controles daquele estado;
    ///  - arrastar move, tocar seleciona; tamanho por item (ou do HUD inteiro) e opacidade dos controles;
    ///  - Salvar grava, Cancelar volta ao que estava antes de abrir, Restaurar volta ao desenho original.
    /// Posições são guardadas em relação ao canto em que cada item está preso, dentro da área segura
    /// (independem da resolução); ao abrir o jogo, girar o aparelho ou trocar de tela, todo item é
    /// trazido de volta para dentro da área usável. O botão de pausa nunca pode sumir (opacidade mínima
    /// de 30% e tamanho mínimo de 50%), então o menu e o "Restaurar" continuam sempre ao alcance.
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
        GameObject layoutBar, layoutDim, layoutLimite;
        Text layoutSelText, layoutSizeText, layoutAlphaText;
        Image[] layoutAbas; Text[] layoutAbasTexto;
        CanvasGroup hudGroup;
        float hudUserScale = 1f, hudAlpha = 1f;
        // estado de antes de abrir o editor (Cancelar)
        readonly Dictionary<string, (Vector2 pos, float esc)> layoutAntes = new Dictionary<string, (Vector2, float)>();
        float escalaAntes, alfaAntes;

        // chaves salvas (v2: o HUD 2026 mudou o desenho; layouts antigos não se aplicam a ele)
        static string LayoutPrefix => Plataforma.Toque ? "kx_hud2_" : "kx_hud2_pc_";
        // tamanho inicial do HUD: 100% no celular; 90% no PC (monitor 16:9 visto de mais longe, mira com mouse)
        static float DefaultHudScale => Plataforma.Toque ? 1f : 0.9f;
        const float MinItemScale = 0.5f, MaxItemScale = 2f;
        const float MinHudScale = 0.7f, MaxHudScale = 1.3f;
        const float MinHudAlpha = 0.3f;
        static readonly (string nome, VisHud vis)[] AbasEdicao = { ("Pilotando", VisHud.Pilotando), ("A pé", VisHud.APe), ("Garupa", VisHud.Garupa) };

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

        bool TemPosicaoSalva(string id) => PlayerPrefs.HasKey(LayoutPrefix + id + "_x");
        float EscalaSalva(string id) => Mathf.Clamp(PlayerPrefs.GetFloat(LayoutPrefix + id + "_s", 1f), MinItemScale, MaxItemScale);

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
                bool padrao = (it.rt.anchoredPosition - it.defPos).sqrMagnitude < 0.25f;
                if (padrao) { PlayerPrefs.DeleteKey(k + "_x"); PlayerPrefs.DeleteKey(k + "_y"); }
                else { PlayerPrefs.SetFloat(k + "_x", it.rt.anchoredPosition.x); PlayerPrefs.SetFloat(k + "_y", it.rt.anchoredPosition.y); }
                if (Mathf.Approximately(it.rt.localScale.x, 1f)) PlayerPrefs.DeleteKey(k + "_s"); else PlayerPrefs.SetFloat(k + "_s", it.rt.localScale.x);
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
                if (it.rt.TryGetComponent(out HudToque toque)) toque.NovaBase();
                string k = LayoutPrefix + it.id;
                PlayerPrefs.DeleteKey(k + "_x"); PlayerPrefs.DeleteKey(k + "_y"); PlayerPrefs.DeleteKey(k + "_s");
            }
            hudUserScale = DefaultHudScale; hudAlpha = 1f;
            PlayerPrefs.DeleteKey(LayoutPrefix + "escala"); PlayerPrefs.DeleteKey(LayoutPrefix + "opacidade");
            PlayerPrefs.Save();
            UpdateHudSafeArea(true);
            if (layoutEditing) RefazerAlcas();
            RefreshLayoutBar();
        }

        /// <summary>Traz de volta para dentro da área segura qualquer item que tenha ficado fora (layout salvo em outra tela).</summary>
        void PrenderItensNaTela()
        {
            if (hudRoot == null) return;
            foreach (var it in layoutItems) Prender(it, it.rt);
        }

        void Prender(HudItem it, RectTransform medida)
        {
            if (medida == null || hudRoot == null) return;
            var corners = new Vector3[4];
            medida.GetWorldCorners(corners);
            Vector2 min = hudRoot.InverseTransformPoint(corners[0]), max = hudRoot.InverseTransformPoint(corners[2]);
            Rect area = hudRoot.rect;
            Vector2 fix = Vector2.zero;
            if (max.x - min.x < area.width) { if (min.x < area.xMin) fix.x = area.xMin - min.x; else if (max.x > area.xMax) fix.x = area.xMax - max.x; }
            if (max.y - min.y < area.height) { if (min.y < area.yMin) fix.y = area.yMin - min.y; else if (max.y > area.yMax) fix.y = area.yMax - max.y; }
            if (fix.sqrMagnitude < 0.01f) return;
            // a correção está no espaço do hudRoot; o item pode estar dentro de outro pai com escala
            var pai = it.rt.parent as RectTransform;
            float k = pai != null && pai != hudRoot ? 1f / Mathf.Max(0.01f, pai.lossyScale.x / hudRoot.lossyScale.x) : 1f;
            it.rt.anchoredPosition += fix * k;
        }

        // ------------------------------------------------------------------ barra de edição
        void BuildLayoutEditor(Transform canvas)
        {
            // escurece o jogo por baixo do HUD (fica atrás de tudo)
            var dim = Rect(canvas, "HUD_Edicao_Fundo", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Esticar(dim);
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = KxTema.ComAlfa(KxTema.Preto, 0.55f);
            dimImg.raycastTarget = false;
            dim.SetAsFirstSibling();
            layoutDim = dim.gameObject;
            layoutDim.SetActive(false);

            // contorno da área usável (área segura do aparelho): nada pode sair dele
            var lim = Rect(hudRoot, "Limite", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Esticar(lim); lim.offsetMin = new Vector2(4f, 4f); lim.offsetMax = new Vector2(-4f, -4f);
            var limImg = lim.gameObject.AddComponent<Image>(); KxTema.Fatiar(limImg, KxTema.RRBorda, 24f);
            limImg.color = KxTema.ComAlfa(KxTema.Azul, 0.55f); limImg.raycastTarget = false;
            lim.SetAsFirstSibling();
            layoutLimite = lim.gameObject; layoutLimite.SetActive(false);

            // barra flutuante no meio da tela (o meio quase nunca tem botão)
            const float W = 1000f, H = 268f;
            var bar = Rect(canvas, "HUD_Edicao", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(W, H));
            var bg = bar.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 26f); bg.color = KxTema.ComAlfa(KxTema.Grafite, 0.96f);
            var bd = Img(bar, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Azul, 0.7f), Image.Type.Sliced); KxTema.Fatiar(bd, KxTema.RRBorda, 26f); Esticar(bd.rectTransform);
            bar.gameObject.AddComponent<CanvasGroup>();
            layoutBar = bar.gameObject;

            var ic = Icon(bar, '', 34, Vector2.zero, KxTema.Azul2); ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0f, 1f); ic.rectTransform.anchoredPosition = new Vector2(44f, -38f);
            var t = TxtEsqCfg(bar, "Personalizar HUD", fontBold, 32, Vector2.zero, KxTema.Branco, 420f);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f); t.rectTransform.anchoredPosition = new Vector2(76f, -38f);
            var dica = TxtEsqCfg(bar, "Arraste para mover · toque para escolher um item", fontSemi, 19, Vector2.zero, KxTema.Cinza, 460f);
            dica.rectTransform.anchorMin = dica.rectTransform.anchorMax = new Vector2(0f, 1f); dica.rectTransform.anchoredPosition = new Vector2(78f, -70f);

            // abas por estado
            layoutAbas = new Image[AbasEdicao.Length]; layoutAbasTexto = new Text[AbasEdicao.Length];
            const float abaW = 150f;
            for (int i = 0; i < AbasEdicao.Length; i++)
            {
                int k = i;
                var a = Rect(bar, "Aba" + i, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-28f - abaW * 0.5f - (AbasEdicao.Length - 1 - i) * (abaW + 6f), -46f), new Vector2(abaW, 50f));
                var ab = a.gameObject.AddComponent<Image>(); KxTema.Fatiar(ab, KxTema.RR, 12f);
                ab.raycastPadding = new Vector4(-3f, -10f, -3f, -10f);
                layoutAbas[i] = ab;
                layoutAbasTexto[i] = Txt(a, AbasEdicao[i].nome, fontBold, 21, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, abaW);
                Click(a, () => TrocarAbaEdicao(AbasEdicao[k].vis));
            }

            // linha 2: item selecionado e tamanho; opacidade
            layoutSelText = Txt(bar, "", fontBold, 22, new Vector2(-370f, -4f), TextAnchor.MiddleCenter, KxTema.Azul2, 220f);
            BotaoEd(bar, "TUDO", new Vector2(-195f, -4f), 110f, () => SelectItem(null));
            BotaoEd(bar, "–", new Vector2(-100f, -4f), 64f, () => ChangeSize(-1));
            layoutSizeText = Txt(bar, "", fontBold, 22, new Vector2(20f, -4f), TextAnchor.MiddleCenter, KxTema.Branco, 170f);
            BotaoEd(bar, "+", new Vector2(140f, -4f), 64f, () => ChangeSize(+1));
            BotaoEd(bar, "–", new Vector2(230f, -4f), 64f, () => ChangeAlpha(-1));
            layoutAlphaText = Txt(bar, "", fontBold, 22, new Vector2(340f, -4f), TextAnchor.MiddleCenter, KxTema.Branco, 150f);
            BotaoEd(bar, "+", new Vector2(450f, -4f), 64f, () => ChangeAlpha(+1));

            // linha 3: restaurar / cancelar / salvar
            BotaoCfg(bar, "Restaurar padrão", new Vector2(0.5f, 0f), new Vector2(-300f, 52f), new Vector2(290f, 64f), false, '', ResetLayout);
            BotaoCfg(bar, "Cancelar", new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(270f, 64f), false, '', CancelarLayoutEdit);
            BotaoCfg(bar, "Salvar", new Vector2(0.5f, 0f), new Vector2(300f, 52f), new Vector2(290f, 64f), true, '', EndLayoutEdit);

            layoutBar.SetActive(false);
        }

        void BotaoEd(Transform bar, string s, Vector2 pos, float w, System.Action a)
        {
            var rt = BotaoCfg(bar, s, new Vector2(0.5f, 0.5f), pos, new Vector2(w, 54f), false, '\0', a);
            var tx = rt.GetComponentInChildren<Text>(); if (tx != null) tx.fontSize = s.Length > 1 ? 20 : 30;
        }

        void BeginLayoutEdit(bool fromGraphics)
        {
            if (layoutBar == null || layoutEditing) return;
            layoutEditing = true;
            layoutFromGraphics = fromGraphics;
            CloseGraphics();
            if (pausePanel != null) pausePanel.SetActive(false);   // o menu continua "aberto" (jogo pausado) por trás
            if (hintBadge != null) hintBadge.gameObject.SetActive(true);
            // guarda tudo para o Cancelar
            layoutAntes.Clear();
            foreach (var it in layoutItems) layoutAntes[it.id] = (it.rt.anchoredPosition, it.rt.localScale.x);
            escalaAntes = hudUserScale; alfaAntes = hudAlpha;
            var r = Rider.Instance;
            visEdicao = r != null && r.IsPillion ? VisHud.Garupa : r != null && r.OnFoot ? VisHud.APe : VisHud.Pilotando;
            layoutDim.SetActive(true);
            layoutLimite.SetActive(true);
            layoutBar.SetActive(true);
            layoutBar.transform.SetAsLastSibling();
            TrocarAbaEdicao(visEdicao);
        }

        /// <summary>Mostra os controles de um estado na hora e refaz as alças de arraste.</summary>
        void TrocarAbaEdicao(VisHud vis)
        {
            visEdicao = vis;
            for (int i = 0; i < AbasEdicao.Length; i++)
            {
                bool sel = AbasEdicao[i].vis == vis;
                layoutAbas[i].color = sel ? KxTema.Azul : KxTema.ComAlfa(KxTema.CinzaEscuro, 0.9f);
                layoutAbasTexto[i].color = sel ? KxTema.Branco : KxTema.Cinza;
            }
            // aplica a visibilidade sem esmaecer (o editor precisa medir os itens já)
            Estado = EstadoHud.Personalizando; visAtual = vis;
            foreach (var it in itensEstado)
            {
                bool ver = (it.vis & vis) != 0;
                it.visivel = ver;
                if (!it.proprio) it.rt.gameObject.SetActive(ver);
                it.cg.alpha = ver ? 1f : 0f;
                it.cg.blocksRaycasts = it.cg.interactable = ver;
            }
            UpdateNewHud();                 // garupa/microfone/aviso aparecem com o exemplo
            Canvas.ForceUpdateCanvases();
            RefazerAlcas();
            SelectItem(null);
        }

        void RefazerAlcas()
        {
            foreach (var it in layoutItems)
            {
                if (it.handle != null) Destroy(it.handle.gameObject);
                it.handle = null; it.outline = null;
            }
            foreach (var it in layoutItems)
                if ((VisDe(it.rt) & visEdicao) != 0) MakeHandle(it);
        }

        void SairDoEditor()
        {
            foreach (var it in layoutItems)
            {
                if (it.handle != null) Destroy(it.handle.gameObject);
                it.handle = null; it.outline = null;
                if (it.rt.TryGetComponent(out HudToque toque)) toque.NovaBase();
            }
            layoutEditing = false;
            layoutDim.SetActive(false);
            layoutLimite.SetActive(false);
            layoutBar.SetActive(false);
            if (hudGroup != null) hudGroup.alpha = hudAlpha;
            if (pausePanel != null && cfgAberto) { pausePanel.SetActive(true); SelecionarCategoria(cfgCat, true); }   // volta para o menu
        }

        void EndLayoutEdit()
        {
            if (!layoutEditing) return;
            SaveLayout();
            SairDoEditor();
            Toast("HUD salvo");
        }

        void CancelarLayoutEdit()
        {
            if (!layoutEditing) return;
            foreach (var it in layoutItems)
                if (layoutAntes.TryGetValue(it.id, out var a)) { it.rt.anchoredPosition = a.pos; it.rt.localScale = new Vector3(a.esc, a.esc, 1f); }
            hudUserScale = escalaAntes; hudAlpha = alfaAntes;
            UpdateHudSafeArea(true);
            SairDoEditor();
            Toast("Alterações descartadas");
        }

        /// <summary>Área de toque por cima do item: recebe o arrasto e bloqueia o botão enquanto edita.</summary>
        void MakeHandle(HudItem it)
        {
            if (!it.rt.gameObject.activeInHierarchy) return;
            // o retângulo do próprio item (os textos têm caixas largas que não são o botão)
            var rr = it.rt.rect;
            Vector2 size = new Vector2(Mathf.Max(rr.width, 60f), Mathf.Max(rr.height, 60f)) + new Vector2(12f, 12f);
            var h = Rect(it.rt, "Mover", it.rt.pivot, new Vector2(0.5f, 0.5f), rr.center, size);
            var hit = h.gameObject.AddComponent<Image>();
            hit.color = KxTema.ComAlfa(KxTema.Azul, 0.10f);
            hit.raycastTarget = true;
            var ol = Img(h, KxTema.RRBorda, Vector2.zero, size, Color.white, Image.Type.Sliced);
            KxTema.Fatiar(ol, KxTema.RRBorda, 14f);
            Esticar(ol.rectTransform);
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

        /// <summary>Não deixa o item sair da área segura.</summary>
        void KeepInside(HudItem it) => Prender(it, it.handle != null ? it.handle : it.rt);

        void SelectItem(HudItem it)
        {
            selectedItem = it;
            foreach (var x in layoutItems)
                if (x.outline != null) x.outline.color = x == it ? KxTema.Azul2 : KxTema.ComAlfa(KxTema.Branco, it == null ? 0.7f : 0.3f);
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
                RefazerAlcas();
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
            layoutAlphaText.text = "OPAC. " + Mathf.RoundToInt(hudAlpha * 100f) + "%";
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
