using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Garagens, oficinas e remap no HUD:
    ///  - aviso na porta ("GARAGEM · ABRIR"): no PC mostra a tecla T, no iPhone é um botão de toque;
    ///  - painel da garagem: guardar a moto e puxar qualquer moto do jogo;
    ///  - painel da oficina (HudOficina.cs): turbo, Athlon, pneus, pintura e funilaria (tudo de graça por enquanto);
    ///  - software de remap (HudRemap.cs): estágio, ignição, mistura, limitador, corte, pops, dinamômetro e gravar;
    ///  - pontos de carro (oficina/remap): só o aviso "em breve";
    ///  - marcadores compartilhados no minimapa e mapa grande (oficina e posto agrupados no Bairro KX).
    /// A lógica (guardar, puxar, instalar peças) fica no KxGaragem.cs.
    /// </summary>
    public partial class Hud
    {
        const float RaioLocal = 8f;   // distância da porta/galpão para aparecer o aviso
        static readonly Color CorGaragem = new Color(0.1f, 0.45f, 1f), CorOficina = new Color(1f, 0.5f, 0.08f);
        static readonly Color CorRemap = new Color(0.72f, 0.32f, 1f), CorCarro = new Color(0.15f, 0.85f, 0.75f);

        RectTransform localBadge;
        Image localBadgeBorda;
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
            localBadge = Rect(canvas, "Local", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 296f), new Vector2(420f, 60f));
            var bg = localBadge.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.Pilula, 30f); bg.color = KxTema.VidroForte;
            bg.raycastPadding = new Vector4(0f, -22f, 0f, -22f);
            var bd = Img(localBadge, KxTema.PilulaBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Ambar, 0.75f), Image.Type.Sliced);
            KxTema.Fatiar(bd, KxTema.PilulaBorda, 30f); Esticar(bd.rectTransform);
            localBadgeBorda = bd;
            localKey = Rect(localBadge, "Tecla", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(7f, 0f), new Vector2(46f, 46f));
            var kbg = localKey.gameObject.AddComponent<Image>(); kbg.sprite = KxTema.Circulo; kbg.color = KxTema.ComAlfa(KxTema.Ambar, 0.95f); kbg.raycastTarget = false;
            localKeyFundo = kbg;
            if (touch) Icon(localKey, '\uf011', 28, Vector2.zero, KxTema.Preto);   // iPhone: toque no aviso
            else Txt(localKey, "T", fontBold, 28, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Preto, 46f);   // PC: tecla T
            localLabel = Txt(localBadge, "", fontBold, 25, new Vector2(26f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 900f);
            if (input != null) input.local = Hold(localBadge);   // clicável também com o mouse
            localBadge.gameObject.AddComponent<HudToque>().escala = 0.96f;
            Reg(localBadge, "Local", "Garagem / oficina"); PorEstado(localBadge, VisHud.Pilotando | VisHud.APe, true);
            localBadge.gameObject.SetActive(false);
        }
        Image localKeyFundo;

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
                    string s;
                    if (layoutEditing || localAtual == null) s = "Garagem / oficina";
                    else if (localAtual.EmBreve) s = NomeDoTipo(localAtual.tipo) + "  ·  EM BREVE";
                    else s = "ABRIR " + NomeDoTipo(localAtual.tipo).ToUpperInvariant();
                    if (localLabel.text != s) localLabel.text = s;
                    localBadge.sizeDelta = new Vector2(Mathf.Min(1100f, localLabel.preferredWidth + 100f), 60f);
                    if (localBadgeBorda != null && localAtual != null)
                    {
                        Color cb = CorDoTipo(localAtual.tipo); cb.a = 0.8f;
                        localBadgeBorda.color = cb;
                        if (localKeyFundo != null) localKeyFundo.color = new Color(cb.r, cb.g, cb.b, 0.95f);
                    }
                }
            }
            // garagem/oficina: um degrau acima do aviso de ação, sem sobrepor (a pé mais baixo, como o aviso)
            if (localBadge != null && !layoutEditing && !TemPosicaoSalva("Local"))
            {
                float y = Estado == EstadoHud.Pilotando ? 296f : 170f;
                var lp = localBadge.anchoredPosition;
                if (Mathf.Abs(lp.y - y) > 0.5f) localBadge.anchoredPosition = new Vector2(lp.x, Mathf.MoveTowards(lp.y, y, Time.unscaledDeltaTime * 900f));
            }
            UpdateLocalDots();
            FxQuadro();      // prévia dos estouros (HudEscape.cs)
            UpdateRemap();   // barra de gravação e luz da ECU (HudRemap.cs)
            UpdatePosto();
        }

        static string NomeDoTipo(Locais.Tipo t)
        {
            switch (t)
            {
                case Locais.Tipo.Garagem: return "GARAGEM";
                case Locais.Tipo.Oficina: return "OFICINA";
                case Locais.Tipo.Posto: return "POSTO · ABASTECER";
                case Locais.Tipo.Remap: return "REMAP  ·  KX TUNE";
                case Locais.Tipo.OficinaCarro: return "OFICINA DE CARROS";
                default: return "REMAP DE CARROS";
            }
        }

        static Color CorDoTipo(Locais.Tipo t) => LocaisMapa.CorDe(t);

        static string LetraDoTipo(Locais.Tipo t) =>
            t == Locais.Tipo.Garagem ? "G" : t == Locais.Tipo.Oficina ? "O" : t == Locais.Tipo.Remap ? "R" : "C";

        // ------------------------------------------------------------------ minimapa
        void UpdateLocalDots()
        {
            if (miniRotator == null || moto == null) return;
            Transform parent = miniRotator.parent;
            var pontos = PontosMapa();
            int n = pontos.Count;
            while (localDots.Count < n)
            {
                var l = pontos[localDots.Count];
                var back = Img(parent, sCircle, Vector2.zero, new Vector2(24f, 24f), new Color(0.02f, 0.03f, 0.05f, 0.95f));
                Color cd = CorDoTipo(l.tipo);
                if (l.EmBreve) cd.a = 0.6f;
                Img(back.transform, sCircle, Vector2.zero, new Vector2(20f, 20f), cd);
                Icon(back.transform, SetaLocal.Icone(l.tipo), 17, Vector2.zero, Color.white);
                localDots.Add(back.rectTransform);
            }
            Vector3 me = PosJogador();
            var r = Rider.Instance;
            float yaw = (r != null && r.OnFoot && r.Walker != null ? r.Walker : moto.transform).eulerAngles.y;
            // a garagem, a oficina e o remap mais perto ficam presos na borda (mostram a direção); os outros só quando cabem
            for (int i = n; i < localDots.Count; i++) localDots[i].gameObject.SetActive(false);
            int nearG = -1, nearO = -1, nearR = -1; float dG = float.MaxValue, dO = float.MaxValue, dR = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                float d = (pontos[i].PontoMapa - me).sqrMagnitude;
                var tp = pontos[i].tipo;
                if (tp == Locais.Tipo.Oficina) { if (d < dO) { dO = d; nearO = i; } }
                else if (tp == Locais.Tipo.Posto) { if (d < dR) { dR = d; nearR = i; } }
                else if (tp == Locais.Tipo.Garagem && d < dG) { dG = d; nearG = i; }
            }
            for (int i = 0; i < n; i++)
            {
                var c = pontos[i].PontoMapa;
                Vector2 d = MiniPos(c.x - me.x, c.z - me.z, 14f, out bool far);
                bool on = !far || i == nearG || i == nearO || i == nearR;
                if (localDots[i].gameObject.activeSelf != on) localDots[i].gameObject.SetActive(on);
                if (!on) continue;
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
            remapPelaOficina = false;
            if (l.tipo == Locais.Tipo.Remap) IniciarRemap();   // começa mostrando o que está gravado na moto
            localPanel.SetActive(true);
            RefreshLocalPanel();
        }

        void CloseLocalPanel()
        {
            FxFechar();
            moto?.GetComponent<MotoMontagem>()?.CancelarPrevia();
            moto?.GetComponent<MotoPersonalizacao>()?.CancelarPrevia();
            moto?.PararAbastecimento();
            if (remapGravando) { remapGravando = false; Toast("Gravação cancelada: nada foi alterado na moto"); }
            if (localPanel != null) localPanel.SetActive(false);
            localAberto = null;
            remapPelaOficina = false;
        }

        /// <summary>Monta de novo o conteúdo do painel (depois de cada escolha).</summary>
        void RefreshLocalPanel()
        {
            if (localCard == null || localAberto == null) return;
            if (listaPecas != null) { rolagemPecas = listaPecas.verticalNormalizedPosition; listaPecas = null; }
            if(listaVariantes!=null){rolagemVariantes=listaVariantes.verticalNormalizedPosition;listaVariantes=null;}
            if (localContent != null) { localContent.gameObject.SetActive(false); Destroy(localContent.gameObject); }
            LimparRefsRemap();
            var c = new Vector2(0.5f, 0.5f);
            bool remap = localAberto.tipo == Locais.Tipo.Remap || remapPelaOficina;
            // cada painel tem o seu tamanho (o canvas é 1920x1080 com Expand: cabe no PC e no iPhone)
            Vector2 tam = localAberto.tipo == Locais.Tipo.Posto ? new Vector2(1050f, 760f)
                        : localAberto.tipo == Locais.Tipo.Garagem ? new Vector2(1060f, 860f)
                        : localAberto.EmBreve ? new Vector2(900f, 560f)
                        : remap ? new Vector2(RemapW, RemapH)
                        : new Vector2(OficinaW, OficinaH);
            localCard.sizeDelta = tam;
            var cbg = localCard.GetComponent<Image>();
            if (cbg != null) cbg.color = remap ? new Color(0.035f, 0.04f, 0.05f, 0.985f) : new Color(0.06f, 0.08f, 0.11f, 0.97f);
            localContent = Rect(localCard, "Conteudo", c, c, Vector2.zero, tam);
            if (localAberto.tipo == Locais.Tipo.Posto) BuildPostoContent(localContent);
            else if (localAberto.tipo == Locais.Tipo.Garagem) BuildGaragemContent(localContent);
            else if (localAberto.EmBreve) BuildEmBreveContent(localContent);
            else if (remap) BuildRemapContent(localContent);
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
            int n = KxGame.MotoNomes.Length, posicao = 0;
            for (int i = 0; i < n; i++)
            {
                if (!KxGame.MotoDisponivel(i)) continue;   // motos retiradas (KxGame.MotosDesativadas) não aparecem
                int kind = i, j = posicao++;
                float x = (j % 2 == 0 ? -1f : 1f) * 250f;
                float y = 0f - (j / 2) * 84f;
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
    }
}
