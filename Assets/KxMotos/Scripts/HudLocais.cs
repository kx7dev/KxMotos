using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Garagens e oficinas no HUD:
    ///  - aviso na porta ("GARAGEM · ABRIR"): no PC mostra a tecla T, no iPhone é um botão de toque;
    ///  - painel da garagem: guardar a moto e puxar qualquer moto do jogo;
    ///  - painel da oficina: remap, turbo, props and bangs, módulo Athlon, pneus e pintura (tudo de graça por enquanto);
    ///  - marcadores no minimapa (G azul = garagem, O laranja = oficina; os nomes aparecem no mapa grande).
    /// A lógica (guardar, puxar, instalar peças) fica no KxGaragem.cs.
    /// </summary>
    public partial class Hud
    {
        const float RaioLocal = 8f;   // distância da porta/galpão para aparecer o aviso
        static readonly Color CorGaragem = new Color(0.1f, 0.45f, 1f), CorOficina = new Color(1f, 0.5f, 0.08f);

        RectTransform localBadge;
        Text localLabel;
        RectTransform localKey;
        GameObject localPanel;
        RectTransform localCard, localContent;
        Locais.Local localAtual, localAberto;
        readonly List<RectTransform> localDots = new List<RectTransform>();

        bool LocalOpen => localPanel != null && localPanel.activeSelf;

        // ------------------------------------------------------------------ aviso na porta
        void BuildLocalBadge(Transform canvas, MotoInput input)
        {
            localBadge = Rect(canvas, "Local", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 302f), new Vector2(420f, 58f));
            var bg = localBadge.gameObject.AddComponent<Image>(); Sliced(bg, 0.45f); bg.color = DarkPanel;
            var bd = Img(localBadge, sBorder9, Vector2.zero, new Vector2(420f, 58f), new Color(1f, 0.6f, 0.15f, 0.7f), Image.Type.Sliced);
            bd.pixelsPerUnitMultiplier = 1f / 0.45f;
            bd.rectTransform.anchorMin = Vector2.zero; bd.rectTransform.anchorMax = Vector2.one; bd.rectTransform.sizeDelta = Vector2.zero;
            localKey = Rect(localBadge, "Tecla", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(46f, 46f));
            var kbg = localKey.gameObject.AddComponent<Image>(); Sliced(kbg, 0.3f); kbg.color = new Color(0.03f, 0.08f, 0.18f, 0.95f); kbg.raycastTarget = false;
            var kbd = Img(localKey, sBorder9, Vector2.zero, new Vector2(46f, 46f), new Color(1f, 0.6f, 0.15f), Image.Type.Sliced);
            kbd.pixelsPerUnitMultiplier = 1f / 0.3f;
            if (touch) Ico(localKey, "toque", '', 34, Vector2.zero, Color.white);   // iPhone: toque no aviso
            else Txt(localKey, "T", fontBold, 30, new Vector2(0f, 1f), TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.2f), 46f);   // PC: tecla T
            localLabel = Txt(localBadge, "", fontBold, 30, new Vector2(26f, 1f), TextAnchor.MiddleCenter, Color.white, 600f);
            if (input != null) input.local = Hold(localBadge);   // clicável também com o mouse
            Reg(localBadge, "Local", "Garagem / oficina");
            localBadge.gameObject.SetActive(false);
        }

        /// <summary>Onde o jogador está agora: o corpo a pé ou a moto.</summary>
        Vector3 PosJogador()
        {
            var r = Rider.Instance;
            if (r != null && r.IsPillion && r.pillionHost != null) return r.pillionHost.transform.position;
            if (r != null && r.OnFoot && r.Walker != null) return r.Walker.position;
            return moto != null ? moto.transform.position : Vector3.zero;
        }

        void UpdateLocais()
        {
            var input = moto != null ? moto.input : null;
            localAtual = Locais.Todos.Count > 0 && moto != null ? Locais.Perto(PosJogador(), RaioLocal) : null;
            bool paused = pausePanel != null && pausePanel.activeSelf;

            // tecla T / botão: abre e fecha o painel do lugar onde está
            bool pedir = input != null && input.ConsumeLocal();
            if (pedir && !paused && !OnlineOpen && !layoutEditing)
            {
                if (LocalOpen) CloseLocalPanel();
                else if (localAtual != null) OpenLocalPanel(localAtual);
            }
            // saiu de perto: fecha sozinho
            if (LocalOpen && localAberto != null && Locais.Distancia(localAberto, PosJogador()) > RaioLocal + 6f) CloseLocalPanel();

            if (localBadge != null)
            {
                bool show = layoutEditing || (localAtual != null && !LocalOpen && !paused && !OnlineOpen);
                if (localBadge.gameObject.activeSelf != show) localBadge.gameObject.SetActive(show);
                if (show)
                {
                    bool of = localAtual != null && localAtual.tipo == Locais.Tipo.Oficina;
                    string s = layoutEditing ? "Garagem / oficina" : of ? "OFICINA  ·  TOQUE PARA ABRIR" : "GARAGEM  ·  TOQUE PARA ABRIR";
                    if (!touch && !layoutEditing) s = of ? "OFICINA  ·  ABRIR" : "GARAGEM  ·  ABRIR";
                    if (localLabel.text != s) localLabel.text = s;
                    localBadge.sizeDelta = new Vector2(Mathf.Min(1100f, localLabel.preferredWidth + 100f), 58f);
                }
            }
            UpdateLocalDots();
        }

        // ------------------------------------------------------------------ minimapa
        void UpdateLocalDots()
        {
            if (miniRotator == null || moto == null) return;
            Transform parent = miniRotator.parent;
            int n = Locais.Todos.Count;
            while (localDots.Count < n)
            {
                var l = Locais.Todos[localDots.Count];
                bool of = l.tipo == Locais.Tipo.Oficina;
                var back = Img(parent, sCircle, Vector2.zero, new Vector2(24f, 24f), new Color(0.02f, 0.03f, 0.05f, 0.95f));
                Img(back.transform, sCircle, Vector2.zero, new Vector2(20f, 20f), of ? CorOficina : CorGaragem);
                Txt(back.transform, of ? "O" : "G", fontBold, 16, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 24f);
                localDots.Add(back.rectTransform);
            }
            Vector3 me = PosJogador();
            var r = Rider.Instance;
            float yaw = (r != null && r.OnFoot && r.Walker != null ? r.Walker : moto.transform).eulerAngles.y;
            float ppm = MiniSize / MiniMeters, edge = MiniSize * 0.5f - 14f;
            // a garagem e a oficina mais perto ficam presas na borda (mostram a direção); as outras só quando cabem
            int nearG = -1, nearO = -1; float dG = float.MaxValue, dO = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float d = (Locais.Todos[i].centro - me).sqrMagnitude;
                if (Locais.Todos[i].tipo == Locais.Tipo.Oficina) { if (d < dO) { dO = d; nearO = i; } }
                else if (d < dG) { dG = d; nearG = i; }
            }
            for (int i = 0; i < n; i++)
            {
                var c = Locais.Todos[i].centro;
                Vector3 d = new Vector3(c.x - me.x, c.z - me.z, 0f) * ppm;
                d = Quaternion.Euler(0f, 0f, yaw) * d;
                bool far = d.magnitude > edge;
                bool on = !far || i == nearG || i == nearO;
                if (localDots[i].gameObject.activeSelf != on) localDots[i].gameObject.SetActive(on);
                if (!on) continue;
                if (far) d = d.normalized * edge;
                localDots[i].anchoredPosition = d;
                localDots[i].localScale = far ? Vector3.one * 0.8f : Vector3.one;
            }
        }

        // ------------------------------------------------------------------ painel
        void BuildLocalPanel(Transform canvas)
        {
            var c = new Vector2(0.5f, 0.5f);
            var p = Rect(canvas, "GaragemOficina", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            localPanel = p.gameObject;
            localPanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.7f);
            localCard = Rect(p, "Cartao", c, c, new Vector2(0f, 10f), new Vector2(1060f, 860f));
            var cbg = localCard.gameObject.AddComponent<Image>();
            Sliced(cbg, 0.8f);
            cbg.color = new Color(0.06f, 0.08f, 0.11f, 0.97f);
            localPanel.SetActive(false);
        }

        void OpenLocalPanel(Locais.Local l)
        {
            if (localPanel == null || l == null) return;
            localAberto = l;
            localPanel.SetActive(true);
            RefreshLocalPanel();
        }

        void CloseLocalPanel()
        {
            if (localPanel != null) localPanel.SetActive(false);
            localAberto = null;
        }

        /// <summary>Monta de novo o conteúdo do painel (depois de cada escolha).</summary>
        void RefreshLocalPanel()
        {
            if (localCard == null || localAberto == null) return;
            if (localContent != null) Destroy(localContent.gameObject);
            var c = new Vector2(0.5f, 0.5f);
            localContent = Rect(localCard, "Conteudo", c, c, Vector2.zero, new Vector2(1060f, 860f));
            if (localAberto.tipo == Locais.Tipo.Garagem) BuildGaragemContent(localContent);
            else BuildOficinaContent(localContent);
        }

        void Cabecalho(RectTransform card, string titulo, string sub, Color cor)
        {
            var c = new Vector2(0.5f, 0.5f);
            Txt(card, titulo, fontBold, 56, new Vector2(0f, 372f), TextAnchor.MiddleCenter, Color.white, 1000f);
            var line = Rect(card, "Linha", c, c, new Vector2(0f, 336f), new Vector2(120f, 5f));
            line.gameObject.AddComponent<Image>().color = cor;
            Txt(card, sub, fontSemi, 24, new Vector2(0f, 304f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f), 1000f);
        }

        void BuildGaragemContent(RectTransform card)
        {
            var c = new Vector2(0.5f, 0.5f);
            var game = KxGame.Instance;
            Cabecalho(card, "GARAGEM", localAberto.nome, CorGaragem);
            string nomeMoto = KxGame.MotoNomes[KxGame.MotoAtual];
            bool guardada = game != null && game.MotoGuardada;
            Txt(card, "SUA MOTO:  <color=#7fb8ff>" + nomeMoto.ToUpperInvariant() + "</color>  ·  " + (guardada ? "GUARDADA" : "NA RUA"),
                fontBold, 28, new Vector2(0f, 240f), TextAnchor.MiddleCenter, Color.white, 1000f);

            // guardar
            string motivo = game != null ? game.PodeGuardar(localAberto) : "Sem moto.";
            var gb = MakeButton(card, "GUARDAR MOTO", c, new Vector2(0f, 168f), new Vector2(520f, 76f), 30);
            if (motivo == null) gb.onClick.AddListener(() =>
            {
                string e = KxGame.Instance != null ? KxGame.Instance.GuardarMoto(localAberto) : "Sem moto.";
                Toast(e ?? "Moto guardada na garagem");
                RefreshLocalPanel();
            });
            else
            {
                gb.interactable = false;
                Txt(card, motivo, fontSemi, 22, new Vector2(0f, 116f), TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f), 1000f);
            }

            // puxar: todas as motos do jogo (a sua sai pela porta com você montado)
            Txt(card, "PUXAR MOTO", fontBold, 28, new Vector2(0f, 66f), TextAnchor.MiddleCenter, CorGaragem, 1000f);
            int n = KxGame.MotoNomes.Length;
            for (int i = 0; i < n; i++)
            {
                int kind = i;
                float x = (i % 2 == 0 ? -1f : 1f) * 250f;
                float y = 0f - (i / 2) * 84f;
                bool atual = kind == KxGame.MotoAtual;
                string label = KxGame.MotoNomes[kind].ToUpperInvariant() + (atual && !guardada ? "  (NA RUA)" : atual ? "  (AQUI)" : "");
                var b = MakeButton(card, label, c, new Vector2(x, y), new Vector2(480f, 70f), 24);
                var txt = b.GetComponentInChildren<Text>();
                b.onClick.AddListener(() =>
                {
                    var g = KxGame.Instance;
                    if (g == null || localAberto == null) return;
                    var local = localAberto;
                    if (txt != null) txt.text = "CARREGANDO...";
                    string e = g.PuxarMoto(local, kind, () =>
                    {
                        colorIndex = KxGame.IndiceCor(KxGame.MotoAtual);
                        RefreshPauseTexts();
                        if (KxGame.MotoAtual != kind)
                            Toast("A " + KxGame.MotoNomes[kind] + " não está no projeto (Resources/" + KxGame.PastaDaMoto(kind) + ")");
                        else Toast(KxGame.MotoNomes[kind] + " na porta da garagem");
                    });
                    if (e != null) { Toast(e); RefreshLocalPanel(); }
                    else CloseLocalPanel();
                });
            }
            MakeButton(card, "FECHAR", c, new Vector2(0f, -372f), new Vector2(320f, 70f), 28).onClick.AddListener(CloseLocalPanel);
        }

        void BuildOficinaContent(RectTransform card)
        {
            var c = new Vector2(0.5f, 0.5f);
            var game = KxGame.Instance;
            Cabecalho(card, "OFICINA", localAberto.nome + "  ·  tudo de graça por enquanto", CorOficina);
            string motivo = game != null ? game.PodeMexer(localAberto) : "Sem moto.";
            if (motivo != null)
            {
                Txt(card, motivo, fontBold, 30, new Vector2(0f, 120f), TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f), 1000f);
                Txt(card, "Venha pilotando (ou estacione a moto na porta) para preparar a moto.", fontSemi, 24, new Vector2(0f, 70f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f), 1000f);
                MakeButton(card, "FECHAR", c, new Vector2(0f, -372f), new Vector2(320f, 70f), 28).onClick.AddListener(CloseLocalPanel);
                return;
            }

            var m = moto.mods;
            Txt(card, "MOTO:  <color=#ffb060>" + KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant() + "</color>   ·   toque em uma peça para trocar",
                fontBold, 26, new Vector2(0f, 246f), TextAnchor.MiddleCenter, Color.white, 1000f);

            float y = 176f;
            Linha(card, ref y, "REMAP DA INJEÇÃO", "Mapa de injeção e ignição: + torque e corte um pouco mais alto",
                MotoMods.RemapNomes[m.remap], () => { var k = moto.mods; k.remap = (byte)((k.remap + 1) % 4); Instalar(k, "Remap: " + MotoMods.RemapNomes[k.remap]); });
            Linha(card, ref y, "TURBO", "Enche com giro e acelerador (tem lag) · \"tssss\" ao aliviar",
                MotoMods.TurboNomes[m.turbo], () => { var k = moto.mods; k.turbo = (byte)((k.turbo + 1) % 3); Instalar(k, MotoMods.TurboNomes[k.turbo]); });
            Linha(card, ref y, "PROPS AND BANGS", "Pipoca e estoura ao soltar o acelerador",
                m.propsBangs ? "LIGADO" : "DESLIGADO", () => { var k = moto.mods; k.propsBangs = !k.propsBangs; Instalar(k, "Props and bangs " + (k.propsBangs ? "ligado" : "desligado")); });
            Linha(card, ref y, "MÓDULO ATHLON", "Pipoco no corte de giro + 2-step (parado, embreagem puxada, acelerador no fundo)",
                m.athlon ? "INSTALADO" : "SEM MÓDULO", () => { var k = moto.mods; k.athlon = !k.athlon; Instalar(k, "Módulo Athlon " + (k.athlon ? "instalado" : "removido")); });
            Linha(card, ref y, "PNEUS", "Esportivos: mais aderência na curva e na freada",
                m.pneus ? "ESPORTIVOS" : "ORIGINAIS", () => { var k = moto.mods; k.pneus = !k.pneus; Instalar(k, "Pneus " + (k.pneus ? "esportivos" : "originais")); });
            Linha(card, ref y, "PINTURA", "Cor da moto (o amigo vê no online)",
                Cores[colorIndex].nome.ToUpperInvariant(), () => { NextColor(); Toast("Pintura: " + Cores[colorIndex].nome); RefreshLocalPanel(); });

            MakeButton(card, "ORIGINAL", c, new Vector2(-330f, -372f), new Vector2(290f, 70f), 26).onClick.AddListener(() =>
            {
                Instalar(default, "Moto de volta ao original");
            });
            MakeButton(card, "REPARAR RABETA", c, new Vector2(0f, -372f), new Vector2(330f, 70f), 24).onClick.AddListener(() =>
            {
                if(KxGame.Instance==null)return;
                string erro=KxGame.Instance.PodeMexer(localAberto);
                if(erro!=null){Toast(erro);return;}
                if(moto.Rabeta!=null)moto.Rabeta.Restaurar();
                Toast("Rabeta e banco restaurados");
            });
            MakeButton(card, "FECHAR", c, new Vector2(330f, -372f), new Vector2(290f, 70f), 28).onClick.AddListener(CloseLocalPanel);
        }

        void Linha(RectTransform card, ref float y, string titulo, string desc, string valor, System.Action trocar)
        {
            var c = new Vector2(0.5f, 0.5f);
            var t = Txt(card, titulo, fontBold, 28, new Vector2(-470f, y + 12f), TextAnchor.MiddleLeft, Color.white, 520f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            var d = Txt(card, desc, fontSemi, 19, new Vector2(-470f, y - 18f), TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.5f), 560f);
            d.rectTransform.pivot = new Vector2(0f, 0.5f);
            d.horizontalOverflow = HorizontalWrapMode.Wrap;
            var b = MakeButton(card, valor, c, new Vector2(300f, y), new Vector2(380f, 66f), 26);
            b.onClick.AddListener(() => trocar());
            y -= 88f;
        }

        void Instalar(MotoMods m, string aviso)
        {
            KxGame.Instance?.InstalarMods(m);
            Toast(aviso);
            RefreshLocalPanel();
        }
    }
}
