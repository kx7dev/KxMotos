using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Botão Amigos: painel do modo online (seu nome, criar sala, entrar com o código do amigo, sair),
    /// número de jogadores no botão e os amigos no minimapa e no mapa grande.
    /// </summary>
    public partial class Hud
    {
        GameObject onlinePanel, onlineOffline, onlineRoom;
        InputField nameField, codeField;
        Text onlineInfo, roomTitle, roomCode, roomPlayers, createBtnText, joinBtnText;
        Button createBtn, joinBtn;
        RectTransform friendsButton;
        Image friendsBadge;
        Text friendsBadgeText;
        readonly List<RectTransform> miniDots = new List<RectTransform>(), bigDots = new List<RectTransform>();
        static readonly Color FriendColor = new Color(1f, 0.66f, 0.1f);

        bool OnlineOpen => onlinePanel != null && onlinePanel.activeSelf;

        void ToggleOnlinePanel()
        {
            if (onlinePanel == null) return;
            if (OnlineOpen) CloseOnlinePanel();
            else
            {
                if (pausePanel != null && pausePanel.activeSelf) TogglePause();
                if (nameField != null) nameField.text = KxOnline.PlayerName;
                onlinePanel.SetActive(true);
                UpdateOnlinePanel();
            }
        }

        void CloseOnlinePanel()
        {
            if (onlinePanel == null) return;
            if (nameField != null) KxOnline.PlayerName = nameField.text;
            onlinePanel.SetActive(false);
        }

        void CopyRoomCode()
        {
            var o = KxOnline.Instance;
            if (o == null || string.IsNullOrEmpty(o.Code)) return;
            GUIUtility.systemCopyBuffer = o.Code;
            Toast("Código copiado: " + o.Code);
        }

        InputField MakeInput(Transform parent, Vector2 pos, Vector2 size, string placeholder, int fontSize)
        {
            var rt = Rect(parent, "Campo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var bg = rt.gameObject.AddComponent<Image>();
            Sliced(bg, 0.4f);
            bg.color = new Color(1f, 1f, 1f, 0.12f);
            var text = Txt(rt, "", fontBold, fontSize, Vector2.zero, TextAnchor.MiddleCenter, Color.white, size.x - 36f);
            text.rectTransform.sizeDelta = new Vector2(size.x - 36f, size.y);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            var ph = Txt(rt, placeholder, fontSemi, fontSize - 4, Vector2.zero, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.35f), size.x - 36f);
            ph.rectTransform.sizeDelta = new Vector2(size.x - 36f, size.y);
            var f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = bg;
            f.textComponent = text;
            f.placeholder = ph;
            f.lineType = InputField.LineType.SingleLine;
            f.customCaretColor = true;
            f.caretColor = Accent;
            f.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.45f);
            return f;
        }

        void BuildOnlinePanel(Transform canvas)
        {
            var c = new Vector2(0.5f, 0.5f);
            var dim = new Color(1f, 1f, 1f, 0.6f);
            var p = Rect(canvas, "Online", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            onlinePanel = p.gameObject;
            onlinePanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.8f);

            var card = Rect(p, "Cartao", c, c, new Vector2(0f, 30f), new Vector2(1000f, 740f));
            var cbg = card.gameObject.AddComponent<Image>();
            Sliced(cbg, 0.8f);
            cbg.color = new Color(0.06f, 0.08f, 0.11f, 0.97f);

            Txt(card, "JOGAR COM AMIGOS", fontBold, 56, new Vector2(0f, 312f), TextAnchor.MiddleCenter, Color.white, 940f);
            var line = Rect(card, "Linha", c, c, new Vector2(0f, 274f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            // nome que aparece em cima da sua moto para o amigo
            var nl = Txt(card, "SEU NOME", fontBold, 26, new Vector2(-150f, 210f), TextAnchor.MiddleRight, dim, 220f);
            nl.rectTransform.pivot = new Vector2(1f, 0.5f);
            nameField = MakeInput(card, new Vector2(110f, 210f), new Vector2(460f, 68f), "Seu nome", 32);
            nameField.characterLimit = 14;
            nameField.text = KxOnline.PlayerName;
            nameField.onEndEdit.AddListener(s => { KxOnline.PlayerName = s; nameField.text = KxOnline.PlayerName; });

            // ---------- fora de uma sala: criar / entrar
            var offRt = Rect(card, "SemSala", c, c, new Vector2(0f, 10f), new Vector2(960f, 300f));
            onlineOffline = offRt.gameObject;
            Txt(offRt, "CRIAR UMA SALA", fontBold, 28, new Vector2(-240f, 110f), TextAnchor.MiddleCenter, Accent, 440f);
            createBtn = MakeButton(offRt, "CRIAR SALA", c, new Vector2(-240f, 30f), new Vector2(410f, 84f), 32);
            createBtnText = createBtn.GetComponentInChildren<Text>();
            createBtn.onClick.AddListener(() => { SaveNameField(); KxOnline.Instance?.CreateRoom(); });
            Txt(offRt, "Você cria a sala e passa\no código para o seu amigo", fontSemi, 23, new Vector2(-240f, -62f), TextAnchor.MiddleCenter, dim, 440f);

            var div = Rect(offRt, "Divisor", c, c, new Vector2(0f, 10f), new Vector2(2f, 230f));
            div.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);

            Txt(offRt, "ENTRAR NA SALA DO AMIGO", fontBold, 28, new Vector2(240f, 110f), TextAnchor.MiddleCenter, Accent, 440f);
            codeField = MakeInput(offRt, new Vector2(240f, 30f), new Vector2(410f, 84f), "CÓDIGO", 42);
            codeField.characterLimit = 12;
            codeField.keyboardType = TouchScreenKeyboardType.ASCIICapable;
            codeField.onValidateInput = (text, index, ch) => char.IsLetterOrDigit(ch) && ch < 128 ? char.ToUpperInvariant(ch) : '\0';
            joinBtn = MakeButton(offRt, "ENTRAR", c, new Vector2(240f, -64f), new Vector2(410f, 76f), 30);
            joinBtnText = joinBtn.GetComponentInChildren<Text>();
            joinBtn.onClick.AddListener(() => { SaveNameField(); KxOnline.Instance?.JoinRoom(codeField.text); });

            // ---------- dentro de uma sala: código, copiar, sair, quem está
            var roomRt = Rect(card, "NaSala", c, c, new Vector2(0f, 10f), new Vector2(960f, 300f));
            onlineRoom = roomRt.gameObject;
            roomTitle = Txt(roomRt, "CÓDIGO DA SALA", fontBold, 26, new Vector2(0f, 120f), TextAnchor.MiddleCenter, dim, 900f);
            roomCode = Txt(roomRt, "", fontBold, 112, new Vector2(0f, 40f), TextAnchor.MiddleCenter, Accent, 900f);
            MakeButton(roomRt, "COPIAR CÓDIGO", c, new Vector2(-230f, -66f), new Vector2(410f, 76f), 28).onClick.AddListener(CopyRoomCode);
            MakeButton(roomRt, "SAIR DA SALA", c, new Vector2(230f, -66f), new Vector2(410f, 76f), 28).onClick.AddListener(() => KxOnline.Instance?.Leave());
            roomPlayers = Txt(roomRt, "", fontSemi, 26, new Vector2(0f, -140f), TextAnchor.MiddleCenter, Color.white, 940f);
            onlineRoom.SetActive(false);

            onlineInfo = Txt(card, "", fontSemi, 25, new Vector2(0f, -210f), TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f), 940f);
            Txt(card, "Os dois precisam estar com a mesma versão do jogo e com internet.", fontSemi, 20, new Vector2(0f, -250f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.4f), 940f);
            MakeButton(card, "FECHAR", c, new Vector2(0f, -318f), new Vector2(320f, 70f), 28).onClick.AddListener(CloseOnlinePanel);
            onlinePanel.SetActive(false);

            // número de jogadores no botão Amigos
            if (friendsButton != null)
            {
                friendsBadge = Img(friendsButton, sCircle, new Vector2(34f, 24f), new Vector2(30f, 30f), new Color(0.15f, 0.8f, 0.35f));
                friendsBadgeText = Txt(friendsBadge.transform, "", fontBold, 20, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 30f);
                friendsBadge.gameObject.SetActive(false);
            }

            if (KxOnline.Instance != null) KxOnline.Instance.Notice += Toast;
        }

        void SaveNameField()
        {
            if (nameField == null) return;
            KxOnline.PlayerName = nameField.text;
            nameField.text = KxOnline.PlayerName;
        }

        void UpdateOnlinePanel()
        {
            var o = KxOnline.Instance;
            var st = o != null ? o.State : KxOnline.Status.Offline;
            bool inRoom = st == KxOnline.Status.Host || st == KxOnline.Status.Client;
            if (onlineOffline.activeSelf == inRoom) onlineOffline.SetActive(!inRoom);
            if (onlineRoom.activeSelf != inRoom) onlineRoom.SetActive(inRoom);

            bool busy = o == null || o.Busy || st == KxOnline.Status.Connecting;
            createBtn.interactable = !busy;
            joinBtn.interactable = !busy;
            createBtnText.text = busy && st == KxOnline.Status.Connecting ? "AGUARDE..." : "CRIAR SALA";
            joinBtnText.text = busy && st == KxOnline.Status.Connecting ? "AGUARDE..." : "ENTRAR";

            string info = o != null ? o.Info : "Modo online indisponível.";
            if (onlineInfo.text != info) onlineInfo.text = info;
            if (inRoom)
            {
                roomTitle.text = st == KxOnline.Status.Host ? "CÓDIGO DA SALA  ·  passe para o seu amigo" : "VOCÊ ESTÁ NA SALA";
                if (roomCode.text != o.Code) roomCode.text = o.Code;
                string pl = o.PlayersText;
                if (roomPlayers.text != pl) roomPlayers.text = pl;
            }
        }

        // ------------------------------------------------------------------ a cada quadro
        void UpdateOnlineHud()
        {
            if (OnlineOpen) UpdateOnlinePanel();
            var o = KxOnline.Instance;

            if (friendsBadge != null)
            {
                int n = o != null ? o.PlayerCount : 0;
                bool show = n > 0;
                if (friendsBadge.gameObject.activeSelf != show) friendsBadge.gameObject.SetActive(show);
                if (show)
                {
                    string s = n.ToString();
                    if (friendsBadgeText.text != s) friendsBadgeText.text = s;
                }
            }
            UpdateFriendMarkers(o);
        }

        RectTransform FriendDot(Transform parent, float size)
        {
            var back = Img(parent, sCircle, Vector2.zero, new Vector2(size, size), new Color(0f, 0f, 0f, 0.75f));
            Img(back.transform, sCircle, Vector2.zero, new Vector2(size - 7f, size - 7f), FriendColor);
            return back.rectTransform;
        }

        /// <summary>Amigos no minimapa (na borda, se estiverem longe) e no mapa grande.</summary>
        void UpdateFriendMarkers(KxOnline o)
        {
            int n = o != null ? o.Friends.Count : 0;
            if (miniRotator == null || moto == null) n = 0;

            Transform miniParent = miniRotator != null ? miniRotator.parent : null;
            Transform bigParent = bigMarker != null ? bigMarker.parent : null;
            while (miniParent != null && miniDots.Count < n) miniDots.Add(FriendDot(miniParent, 22f));
            while (bigParent != null && bigDots.Count < n) bigDots.Add(FriendDot(bigParent, 28f));

            Vector3 me = Vector3.zero; float yaw = 0f;
            if (n > 0)
            {
                Transform who = Rider.Instance != null && Rider.Instance.OnFoot && Rider.Instance.Walker != null ? Rider.Instance.Walker : moto.transform;
                me = who.position; yaw = who.eulerAngles.y;
            }
            float ppm = MiniSize / MiniMeters;
            float edge = MiniSize * 0.5f - 14f;
            bool bigOn = bigPanel != null && bigPanel.gameObject.activeSelf;

            for (int i = 0; i < miniDots.Count; i++)
            {
                bool on = i < n;
                if (miniDots[i].gameObject.activeSelf != on) miniDots[i].gameObject.SetActive(on);
                if (!on) continue;
                var f = o.Friends[i];
                // mesma conta do mapa: distância em metros vira pixels e gira junto com o minimapa
                Vector3 d = new Vector3(f.pos.x - me.x, f.pos.z - me.z, 0f) * ppm;
                d = Quaternion.Euler(0f, 0f, yaw) * d;
                bool far = d.magnitude > edge;
                if (far) d = d.normalized * edge;
                miniDots[i].anchoredPosition = d;
                miniDots[i].localScale = far ? Vector3.one * 0.8f : Vector3.one;
            }
            for (int i = 0; i < bigDots.Count; i++)
            {
                bool on = bigOn && i < n;
                if (bigDots[i].gameObject.activeSelf != on) bigDots[i].gameObject.SetActive(on);
                if (!on) continue;
                var f = o.Friends[i];
                Vector2 rel = (new Vector2(f.pos.x, f.pos.z) - mapCenter) / mapSize;
                bigDots[i].anchoredPosition = rel * 880f;
            }
        }
    }
}
