using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Opções do chat de voz (Amigos > CHAT DE VOZ): ligar/desligar a voz, microfone aberto ou
    /// "apertar para falar" (push-to-talk), a tecla de falar no PC (regravável), volume do microfone,
    /// silenciar os outros e escolher o microfone usado. As escolhas ficam salvas no aparelho (KxVoice).
    /// No celular a voz é sempre aberta (sem teclado para o push-to-talk); muta pelo botão de mic do HUD.
    /// </summary>
    public partial class Hud
    {
        GameObject vozPanel;
        Text vozOnText, vozModoText, vozVolText, vozMudoText, vozMicText, vozTeclaText;
        bool vozRebind;        // esperando o jogador apertar a nova tecla de falar (PC)
        int vozMicIndex;

        bool VozOpen => vozPanel != null && vozPanel.activeSelf;

        void BuildVoz(Transform canvas)
        {
            var c = new Vector2(0.5f, 0.5f);
            var p = Rect(canvas, "Voz", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            vozPanel = p.gameObject;
            vozPanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.94f);

            var card = Rect(p, "Cartao", c, c, new Vector2(0f, 20f), new Vector2(920f, 720f));
            var cbg = card.gameObject.AddComponent<Image>(); Sliced(cbg, 0.8f); cbg.color = new Color(0.06f, 0.08f, 0.11f, 0.98f);

            Txt(card, "CHAT DE VOZ", fontBold, 52, new Vector2(0f, 300f), TextAnchor.MiddleCenter, Color.white, 860f);
            var line = Rect(card, "Linha", c, c, new Vector2(0f, 262f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            float y = 190f; const float gap = 76f;
            vozOnText = VozRow(card, "Chat de voz", ref y, gap, _ => { if (KxVoice.Suportado) { KxVoice.VozLigada = !KxVoice.VozLigada; RefreshVoz(); } });
            // push-to-talk e tecla de falar só no PC (o celular não tem teclado; muta pelo botão de mic)
            if (!Plataforma.Toque)
            {
                vozModoText = VozRow(card, "Microfone", ref y, gap, _ => { KxVoice.PushToTalk = !KxVoice.PushToTalk; RefreshVoz(); });
                vozTeclaText = VozRowButton(card, "Tecla para falar", ref y, gap, () => { vozRebind = true; RefreshVoz(); });
            }
            vozVolText = VozRow(card, "Volume do microfone", ref y, gap, d => { KxVoice.VolumeEntrada += d * 10; RefreshVoz(); });
            vozMudoText = VozRow(card, "Silenciar os outros", ref y, gap, _ => { KxVoice.SilenciarOutros = !KxVoice.SilenciarOutros; RefreshVoz(); });
            vozMicText = VozRow(card, "Microfone usado", ref y, gap, CycleMic);

            Txt(card, "As escolhas ficam salvas. A lista de microfones aparece depois de entrar numa sala.",
                fontSemi, 19, new Vector2(0f, -268f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 840f);
            MakeButton(card, "VOLTAR", c, new Vector2(0f, -318f), new Vector2(320f, 70f), 28).onClick.AddListener(CloseVoz);

            vozPanel.SetActive(false);
        }

        /// <summary>Linha com rótulo à esquerda e &lt; valor &gt; à direita (mouse ou dedo).</summary>
        Text VozRow(Transform card, string label, ref float y, float gap, System.Action<int> change)
        {
            var row = Rect(card, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(840f, 62f));
            var bg = row.gameObject.AddComponent<Image>(); Sliced(bg, 0.5f); bg.color = new Color(1f, 1f, 1f, 0.05f); bg.raycastTarget = false;
            var l = Txt(row, label, fontSemi, 26, new Vector2(-392f, 0f), TextAnchor.MiddleLeft, Color.white, 430f);
            l.rectTransform.pivot = new Vector2(0f, 0.5f);
            const float cx = 258f;
            MakeButton(row, "<", new Vector2(0.5f, 0.5f), new Vector2(cx - 150f, 0f), new Vector2(60f, 50f), 30).onClick.AddListener(() => change(-1));
            MakeButton(row, ">", new Vector2(0.5f, 0.5f), new Vector2(cx + 150f, 0f), new Vector2(60f, 50f), 30).onClick.AddListener(() => change(+1));
            var v = Txt(row, "", fontBold, 26, new Vector2(cx, 0f), TextAnchor.MiddleCenter, new Color(0.78f, 0.9f, 1f), 250f);
            y -= gap;
            return v;
        }

        /// <summary>Linha com rótulo à esquerda e um único botão à direita (para regravar a tecla de falar).</summary>
        Text VozRowButton(Transform card, string label, ref float y, float gap, System.Action click)
        {
            var row = Rect(card, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(840f, 62f));
            var bg = row.gameObject.AddComponent<Image>(); Sliced(bg, 0.5f); bg.color = new Color(1f, 1f, 1f, 0.05f); bg.raycastTarget = false;
            var l = Txt(row, label, fontSemi, 26, new Vector2(-392f, 0f), TextAnchor.MiddleLeft, Color.white, 430f);
            l.rectTransform.pivot = new Vector2(0f, 0.5f);
            var b = MakeButton(row, "", new Vector2(0.5f, 0.5f), new Vector2(258f, 0f), new Vector2(300f, 50f), 26);
            b.onClick.AddListener(() => click());
            return b.GetComponentInChildren<Text>();
        }

        void CycleMic(int dir)
        {
            var m = Mics();
            if (m.Length == 0) return;
            vozMicIndex = (vozMicIndex + dir + m.Length) % m.Length;
            KxVoice.Instance?.EscolherMicrofone(vozMicIndex);
            RefreshVoz();
        }

        string[] Mics() => KxVoice.Instance != null ? KxVoice.Instance.Microfones() : new string[0];

        void OpenVoz()
        {
            vozRebind = false;
            if (OnlineOpen) CloseOnlinePanel();
            AbrirConfig(CatVoz);   // Configurações > Chat de voz (HudConfig.cs)
        }

        void CloseVoz()
        {
            vozRebind = false;
            if (vozPanel != null) vozPanel.SetActive(false);
        }

        void RefreshVoz()
        {
            bool sup = KxVoice.Suportado;
            if (vozOnText != null) vozOnText.text = !sup ? "Indisponível" : (KxVoice.VozLigada ? "Ligado" : "Desligado");
            if (vozModoText != null) vozModoText.text = KxVoice.PushToTalk ? "Apertar p/ falar" : "Aberto";
            if (vozVolText != null) vozVolText.text = (KxVoice.VolumeEntrada > 0 ? "+" : "") + KxVoice.VolumeEntrada;
            if (vozMudoText != null) vozMudoText.text = KxVoice.SilenciarOutros ? "Sim" : "Não";
            if (vozMicText != null)
            {
                var m = Mics();
                vozMicText.text = m.Length == 0 ? "Padrão" : m[Mathf.Clamp(vozMicIndex, 0, m.Length - 1)];
            }
            if (vozTeclaText != null) vozTeclaText.text = vozRebind ? "Aperte uma tecla..." : KxVoice.TeclaFalar.ToString();
        }

        /// <summary>Captura a nova tecla de falar quando o jogador clica em "Tecla para falar" (PC).</summary>
        void UpdateVoz()
        {
            if (!vozRebind) return;
            var kb = Keyboard.current;
            if (kb == null) { vozRebind = false; return; }
            foreach (var kc in kb.allKeys)
            {
                if (kc == kb.escapeKey) continue;   // Esc cancela/fecha, não vira a tecla de falar
                if (kc.wasPressedThisFrame)
                {
                    KxVoice.TeclaFalar = kc.keyCode;
                    vozRebind = false;
                    RefreshVoz();
                    break;
                }
            }
        }
    }
}
