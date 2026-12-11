using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Botão "LOCAL" (coluna da direita, logo abaixo do botão de câmera): mostra no meio da tela
    /// um código curto com a posição e a direção do jogador (na moto ou a pé), ex. "X 123.4 Y 0.0 Z -56.7 R 90".
    /// Serve para marcar onde ficam ponto de nascer, garagens, oficinas, remap etc.
    /// O código já vai para a área de transferência (PC e iPhone) e pode ser copiado de novo pelo botão.
    /// X/Y/Z em metros (mundo), R = direção em graus (0 = norte/+Z, 90 = leste/+X).
    /// </summary>
    public partial class Hud
    {
        const char IcLocal = '';   // Material Icons "my_location" (sem PNG: usa a fonte de ícones)

        GameObject codigoPanel;
        Text codigoText, codigoStatus;
        string codigoAtual = "";

        bool CodigoOpen => codigoPanel != null && codigoPanel.activeSelf;

        /// <summary>Botão redondo do HUD (chamado em BuildNewHud, logo abaixo da câmera).</summary>
        void BuildCodigoButton(Transform hud, Vector2 anchor, Vector2 pos)
        {
            var lb = CircleButton(hud, anchor, pos, 84f, out _);
            Icon(lb, '\ue55c', 34, new Vector2(0f, 7f), KxTema.Branco);
            Txt(lb, "LOCAL", fontBold, 15, new Vector2(0f, -26f), TextAnchor.MiddleCenter, KxTema.Cinza, 96f);
            Click(lb, () => { if (CodigoOpen) CloseCodigo(); else OpenCodigo(); });
            Reg(lb, "CodigoLocal", "Código do local"); PorEstado(lb, VisHud.Todos);
        }

        /// <summary>Painel do meio da tela (canvas inteiro, acima do HUD).</summary>
        void BuildCodigoPanel(Transform canvas)
        {
            var c = new Vector2(0.5f, 0.5f);
            var p = Rect(canvas, "CodigoLocal", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            codigoPanel = p.gameObject;
            // fundo escuro clicável: tocar fora do cartão também fecha
            var fundo = codigoPanel.AddComponent<Image>();
            fundo.color = new Color(0.01f, 0.015f, 0.025f, 0.55f);
            codigoPanel.AddComponent<TapHandler>().onTap = CloseCodigo;

            var card = Rect(p, "Cartao", c, c, Vector2.zero, new Vector2(1000f, 400f));
            var cbg = card.gameObject.AddComponent<Image>();
            Sliced(cbg, 0.8f);
            cbg.color = new Color(0.06f, 0.08f, 0.11f, 0.97f);
            card.gameObject.AddComponent<TapHandler>();   // segura o toque no cartão (senão subiria para o fundo e fecharia)

            Txt(card, "CÓDIGO DO LOCAL", fontBold, 40, new Vector2(0f, 150f), TextAnchor.MiddleCenter, Color.white, 960f);
            var line = Rect(card, "Linha", c, c, new Vector2(0f, 122f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            // caixa do código (letras grandes, fáceis de ler e de copiar)
            var box = Rect(card, "Codigo", c, c, new Vector2(0f, 40f), new Vector2(920f, 104f));
            var bbg = box.gameObject.AddComponent<Image>();
            Sliced(bbg, 0.45f);
            bbg.color = new Color(0f, 0f, 0f, 0.45f);
            bbg.raycastTarget = false;
            codigoText = Txt(box, "", fontBold, 52, Vector2.zero, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.3f), 900f);

            codigoStatus = Txt(card, "", fontSemi, 26, new Vector2(0f, -40f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f), 960f);

            MakeButton(card, "COPIAR", c, new Vector2(-170f, -128f), new Vector2(300f, 72f), 28).onClick.AddListener(() => CopiarCodigo());
            MakeButton(card, "FECHAR", c, new Vector2(170f, -128f), new Vector2(300f, 72f), 28).onClick.AddListener(CloseCodigo);

            codigoPanel.SetActive(false);
        }

        void OpenCodigo()
        {
            if (codigoPanel == null) return;
            codigoAtual = CodigoDoLocal();
            codigoText.text = codigoAtual;
            codigoPanel.SetActive(true);
            codigoPanel.transform.SetAsLastSibling();   // por cima de tudo
            CopiarCodigo();
            Debug.Log("[KxMotos] Código do local: " + codigoAtual);
        }

        void CloseCodigo()
        {
            if (codigoPanel != null) codigoPanel.SetActive(false);
        }

        void CopiarCodigo()
        {
            if (string.IsNullOrEmpty(codigoAtual)) return;
            GUIUtility.systemCopyBuffer = codigoAtual;   // área de transferência (Windows, Mac e iOS)
            if (codigoStatus != null) codigoStatus.text = "<color=#40F25A>Copiado!</color>  Cole no chat e diga o que fica neste lugar.";
        }

        /// <summary>Posição e direção atuais: o corpo a pé (ou na garupa) ou a moto, se estiver pilotando.</summary>
        string CodigoDoLocal()
        {
            Transform t = null;
            var r = Rider.Instance;
            if (r != null && r.OnFoot && r.Walker != null) t = r.Walker;
            if (t == null && moto != null) t = moto.transform;
            if (t == null && Camera.main != null) t = Camera.main.transform;
            if (t == null) return "SEM POSIÇÃO";
            Vector3 p = t.position;
            // direção só no plano (ignora a inclinação da moto)
            Vector3 f = t.forward; f.y = 0f;
            float rot = f.sqrMagnitude > 0.0001f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : t.eulerAngles.y;
            int r360 = Mathf.RoundToInt(Mathf.Repeat(rot, 360f)) % 360;
            var ci = CultureInfo.InvariantCulture;   // sempre ponto, nunca vírgula (celular em português usa vírgula)
            return "X " + p.x.ToString("0.0", ci) + "  Y " + p.y.ToString("0.0", ci) + "  Z " + p.z.ToString("0.0", ci) + "  R " + r360.ToString(ci);
        }
    }
}
