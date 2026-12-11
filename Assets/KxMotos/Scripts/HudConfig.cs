using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// PauseMenuController + SettingsController: menu de configurações em tela cheia (substitui a pausa antiga).
    ///  - topo: marca Kx Motos, título e fechar;
    ///  - esquerda (~45%): categorias e as opções da categoria (switch, slider, seletor segmentado, listas);
    ///  - direita (~55%): o mapa grande real e interativo (HudMapa.cs), que pode expandir para a área toda.
    /// Toda opção mostrada mexe num parâmetro que existe no jogo e fica salva (PlayerPrefs, Gfx, KxSomMix, KxVoice).
    /// Offline o jogo pausa (Time.timeScale 0, áudio pausado); online o mundo continua e só os comandos locais
    /// ficam bloqueados (Hud.ComandosBloqueados). As animações usam tempo não escalado.
    /// </summary>
    public partial class Hud
    {
        // ------------------------------------------------------------------ categorias
        const int CatGeral = 0, CatGameplay = 1, CatGraficos = 2, CatControles = 3, CatCamera = 4, CatAudio = 5,
            CatHud = 6, CatMultiplayer = 7, CatVoz = 8, CatMoto = 9, CatAcess = 10;
        static readonly (string nome, char ic)[] Categorias =
        {
            ("Visão geral", '\ue88a'), ("Gameplay", '\uea28'), ("Gráficos", '\ue30c'), ("Controles", '\ue913'),
            ("Câmera", '\ue04b'), ("Áudio", '\ue050'), ("Interface e HUD", '\ue3ae'), ("Multiplayer", '\ue63e'),
            ("Chat de voz", '\ue029'), ("Motocicleta", '\ue9f9'), ("Acessibilidade", '\ue84e'),
        };

        // ------------------------------------------------------------------ estrutura
        RectTransform cfgSafe, cfgDesign, cfgNavLista, cfgColuna, cfgConteudo, cfgMapaCard, cfgMapaSlot, cfgMapaVazio;
        ScrollRect cfgScroll;
        CanvasGroup cfgGroup, cfgEsquerda, cfgConteudoGroup;
        Text cfgTituloCat, cfgTituloIcone;
        Text cfgExpandirIcone;
        readonly List<(Image fundo, Text icone, Text nome, Text seta)> cfgNav = new List<(Image, Text, Text, Text)>();
        readonly List<Action> cfgAtualizar = new List<Action>();
        int cfgCat = CatGeral;
        bool cfgMapaExpandido; float cfgExpansao;   // 0 = mapa à direita, 1 = mapa na área toda
        float cfgAbertura; bool cfgAberto;           // fade de abrir/fechar
        float cfgTrocaCat = 1f;                      // 0 → 1: entrada do conteúdo da categoria
        bool cfgPausouTempo;
        const float CfgNavW = 252f, CfgColW = 600f, CfgMargem = 32f, CfgTopo = 128f, CfgRodape = 104f, CfgGap = 18f;
        Text cfgStatusOnline;

        /// <summary>Menu aberto (vale assim que o jogador fecha: o fade de saída não segura os comandos).</summary>
        bool MenuAberto => cfgAberto;
        static bool EmSala => KxOnline.Instance != null && (KxOnline.Instance.State == KxOnline.Status.Host || KxOnline.Instance.State == KxOnline.Status.Client);

        // ================================================================== montagem
        void BuildPause(Transform canvas)
        {
            var p = Rect(canvas, "Configuracoes", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Esticar(p);
            pausePanel = p.gameObject;
            var fundo = p.gameObject.AddComponent<Image>(); fundo.color = KxTema.Preto;   // tela cheia: não é uma película sobre o HUD
            cfgGroup = p.gameObject.AddComponent<CanvasGroup>();
            // brilho azul discreto atrás do título (profundidade sem blur)
            var luz = Img(p, KxTema.Brilho, Vector2.zero, new Vector2(1500f, 900f), KxTema.ComAlfa(KxTema.Azul, 0.10f));
            luz.rectTransform.anchorMin = luz.rectTransform.anchorMax = new Vector2(0f, 1f); luz.raycastTarget = false;
            var luz2 = Img(p, KxTema.Brilho, Vector2.zero, new Vector2(1600f, 1000f), KxTema.ComAlfa(KxTema.Azul, 0.06f));
            luz2.rectTransform.anchorMin = luz2.rectTransform.anchorMax = new Vector2(1f, 0f); luz2.raycastTarget = false;

            cfgSafe = Rect(p, "AreaSegura", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Esticar(cfgSafe);
            cfgDesign = Rect(cfgSafe, "Desenho", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));

            BuildCfgCabecalho();
            BuildCfgNavegacao();
            BuildCfgConteudo();
            BuildCfgMapa();
            BuildCreditos(p);

            pausePanel.SetActive(false);
            AjustarMenuAreaSegura();
        }

        void BuildCfgCabecalho()
        {
            var top = Rect(cfgDesign, "Topo", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, CfgTopo));
            top.anchorMax = new Vector2(1f, 1f); top.offsetMin = new Vector2(0f, -CfgTopo); top.offsetMax = Vector2.zero;
            // marca
            var kx = TxtEsqCfg(top, "<i><color=#398BFF>Kx</color></i><i>Motos</i>", fontBold, 52, new Vector2(CfgMargem + 6f, 12f), KxTema.Branco, 300f);
            kx.supportRichText = true;
            TxtEsqCfg(top, "JOGO DE GRAU BRASILEIRO", fontSemi, 15, new Vector2(CfgMargem + 10f, -24f), KxTema.Cinza, 300f);
            var div = Img(top, KxTema.RR, Vector2.zero, new Vector2(2f, 64f), KxTema.ComAlfa(KxTema.Azul, 0.6f));
            div.rectTransform.anchorMin = div.rectTransform.anchorMax = new Vector2(0f, 0.5f); div.rectTransform.anchoredPosition = new Vector2(CfgMargem + CfgNavW + 6f, 0f);
            // ícone + título
            var ib = Img(top, KxTema.RR, Vector2.zero, new Vector2(64f, 64f), KxTema.ComAlfa(KxTema.CinzaEscuro, 0.9f), Image.Type.Sliced); KxTema.Fatiar(ib, KxTema.RR, 16f);
            ib.rectTransform.anchorMin = ib.rectTransform.anchorMax = new Vector2(0f, 0.5f); ib.rectTransform.anchoredPosition = new Vector2(CfgMargem + CfgNavW + CfgGap + 40f, 0f);
            Icon(ib.transform, '\ue8b8', 38, Vector2.zero, KxTema.Branco);
            TxtEsqCfg(top, "Configurações", fontBold, 46, new Vector2(CfgMargem + CfgNavW + CfgGap + 88f, 14f), KxTema.Branco, 600f);
            TxtEsqCfg(top, "Ajuste o jogo do seu jeito", fontSemi, 21, new Vector2(CfgMargem + CfgNavW + CfgGap + 90f, -24f), KxTema.Cinza, 600f);
            // fechar
            var fx = BotaoCfg(top, "", new Vector2(1f, 0.5f), new Vector2(-CfgMargem - 38f, 0f), new Vector2(76f, 76f), false, '\ue5cd', TogglePause);
            fx.name = "Fechar";
            // linha de base do cabeçalho
            var ln = Img(top, KxTema.RR, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.06f));
            ln.rectTransform.anchorMin = new Vector2(0f, 0f); ln.rectTransform.anchorMax = new Vector2(1f, 0f);
            ln.rectTransform.offsetMin = new Vector2(CfgMargem, 0f); ln.rectTransform.offsetMax = new Vector2(-CfgMargem, 2f);
        }

        void BuildCfgNavegacao()
        {
            var esq = Rect(cfgDesign, "Esquerda", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            esq.anchorMin = Vector2.zero; esq.anchorMax = new Vector2(0f, 1f);
            esq.offsetMin = new Vector2(CfgMargem, 0f); esq.offsetMax = new Vector2(CfgMargem + CfgNavW + CfgGap + CfgColW, -CfgTopo);
            cfgEsquerda = esq.gameObject.AddComponent<CanvasGroup>();

            var nav = Rect(esq, "Categorias", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            nav.anchorMin = new Vector2(0f, 0f); nav.anchorMax = new Vector2(0f, 1f);
            nav.offsetMin = new Vector2(0f, 24f); nav.offsetMax = new Vector2(CfgNavW, -22f);
            nav.gameObject.AddComponent<RectMask2D>();
            var navHit = nav.gameObject.AddComponent<Image>(); navHit.color = new Color(0f, 0f, 0f, 0f);
            cfgNavLista = Rect(nav, "Lista", new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(CfgNavW, 10f));
            cfgNavLista.anchorMax = new Vector2(1f, 1f); cfgNavLista.offsetMin = new Vector2(0f, cfgNavLista.offsetMin.y);
            var sr = nav.gameObject.AddComponent<ScrollRect>();
            sr.content = cfgNavLista; sr.viewport = nav; sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f; sr.decelerationRate = 0.1f;
            const float h = 64f, g = 6f;
            for (int i = 0; i < Categorias.Length; i++)
            {
                int k = i;
                var b = Rect(cfgNavLista, "Cat" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * (h + g)), new Vector2(CfgNavW, h));
                b.anchorMax = new Vector2(1f, 1f); b.sizeDelta = new Vector2(0f, h);
                var bg = b.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 14f); bg.color = KxTema.ComAlfa(KxTema.CinzaEscuro, 0.55f);
                var ic = Icon(b, Categorias[i].ic, 30, Vector2.zero, KxTema.Branco); LeftText(ic, new Vector2(16f, 0f));
                var nm = TxtEsqCfg(b, Categorias[i].nome, fontBold, 24, new Vector2(64f, 1f), KxTema.Branco, 170f);
                var se = Icon(b, '\ue5cc', 30, Vector2.zero, KxTema.Cinza);
                se.rectTransform.anchorMin = se.rectTransform.anchorMax = new Vector2(1f, 0.5f); se.rectTransform.anchoredPosition = new Vector2(-24f, 0f);
                Click(b, () => SelecionarCategoria(k));
                b.GetComponent<HudToque>().escala = 0.97f;
                cfgNav.Add((bg, ic, nm, se));
            }
            cfgNavLista.sizeDelta = new Vector2(0f, Categorias.Length * (h + g));
        }

        void BuildCfgConteudo()
        {
            var esq = cfgEsquerda.transform;
            var col = Rect(esq, "Coluna", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            col.anchorMin = new Vector2(0f, 0f); col.anchorMax = new Vector2(0f, 1f);
            col.offsetMin = new Vector2(CfgNavW + CfgGap, CfgRodape); col.offsetMax = new Vector2(CfgNavW + CfgGap + CfgColW, -22f);
            cfgColuna = col;
            var cbg = col.gameObject.AddComponent<Image>(); KxTema.Fatiar(cbg, KxTema.RR, 22f); cbg.color = KxTema.ComAlfa(KxTema.Grafite, 0.9f); cbg.raycastTarget = false;
            var cbd = Img(col, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.06f), Image.Type.Sliced); KxTema.Fatiar(cbd, KxTema.RRBorda, 22f); Esticar(cbd.rectTransform);

            // título da categoria com sublinhado azul
            cfgTituloIcone = Icon(col, '\ue8b8', 36, Vector2.zero, KxTema.Azul2);
            cfgTituloIcone.rectTransform.anchorMin = cfgTituloIcone.rectTransform.anchorMax = new Vector2(0f, 1f);
            cfgTituloIcone.rectTransform.anchoredPosition = new Vector2(44f, -40f);
            cfgTituloCat = TxtEsqCfg(col, "", fontBold, 34, Vector2.zero, KxTema.Branco, 480f);
            cfgTituloCat.rectTransform.anchorMin = cfgTituloCat.rectTransform.anchorMax = new Vector2(0f, 1f);
            cfgTituloCat.rectTransform.anchoredPosition = new Vector2(78f, -40f);
            var sub = Img(col, KxTema.Pilula, Vector2.zero, new Vector2(CfgColW - 48f, 3f), KxTema.ComAlfa(KxTema.Branco, 0.06f), Image.Type.Sliced);
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 1f); sub.rectTransform.anchoredPosition = new Vector2(0f, -76f); KxTema.Fatiar(sub, KxTema.Pilula, 1.5f);
            var sub2 = Img(col, KxTema.Pilula, Vector2.zero, new Vector2(180f, 3f), KxTema.Azul, Image.Type.Sliced);
            sub2.rectTransform.anchorMin = sub2.rectTransform.anchorMax = new Vector2(0f, 1f); sub2.rectTransform.anchoredPosition = new Vector2(24f + 90f, -76f); KxTema.Fatiar(sub2, KxTema.Pilula, 1.5f);

            // lista com rolagem
            var view = Rect(col, "Lista", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one; view.offsetMin = new Vector2(12f, 12f); view.offsetMax = new Vector2(-12f, -90f);
            var hit = view.gameObject.AddComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f);
            view.gameObject.AddComponent<RectMask2D>();
            cfgConteudo = Rect(view, "Conteudo", new Vector2(0f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 10f));
            cfgConteudo.anchorMax = new Vector2(1f, 1f); cfgConteudo.sizeDelta = new Vector2(0f, 10f);
            cfgConteudoGroup = cfgConteudo.gameObject.AddComponent<CanvasGroup>();
            cfgScroll = view.gameObject.AddComponent<ScrollRect>();
            cfgScroll.content = cfgConteudo; cfgScroll.viewport = view;
            cfgScroll.horizontal = false; cfgScroll.vertical = true;
            cfgScroll.movementType = ScrollRect.MovementType.Clamped;
            cfgScroll.scrollSensitivity = 45f; cfgScroll.inertia = true; cfgScroll.decelerationRate = 0.12f;

            // rodapé: restaurar padrão (da categoria) + continuar jogando
            var rod = Rect(esq, "Rodape", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            rod.anchorMin = new Vector2(0f, 0f); rod.anchorMax = new Vector2(0f, 0f);
            rod.offsetMin = new Vector2(CfgNavW + CfgGap, 18f); rod.offsetMax = new Vector2(CfgNavW + CfgGap + CfgColW, CfgRodape - 14f);
            float bw = (CfgColW - 16f) * 0.5f;
            BotaoCfg(rod, "Restaurar padrão", new Vector2(0f, 0.5f), new Vector2(bw * 0.5f, 0f), new Vector2(bw, 70f), false, '\uf053', RestaurarCategoria);
            BotaoCfg(rod, "Continuar jogando", new Vector2(1f, 0.5f), new Vector2(-bw * 0.5f, 0f), new Vector2(bw, 70f), true, '\ue037', TogglePause);
        }

        void BuildCfgMapa()
        {
            var card = Rect(cfgDesign, "MapaCartao", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            cfgMapaCard = card;
            card.anchorMin = Vector2.zero; card.anchorMax = Vector2.one;
            var bg = card.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 22f); bg.color = KxTema.ComAlfa(KxTema.Grafite, 0.9f); bg.raycastTarget = false;
            var bd = Img(card, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.06f), Image.Type.Sliced); KxTema.Fatiar(bd, KxTema.RRBorda, 22f); Esticar(bd.rectTransform);
            var ic = Icon(card, '\ue55b', 36, Vector2.zero, KxTema.Azul2);
            ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0f, 1f); ic.rectTransform.anchoredPosition = new Vector2(44f, -40f);
            var t = TxtEsqCfg(card, "Mapa", fontBold, 34, Vector2.zero, KxTema.Branco, 400f);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0f, 1f); t.rectTransform.anchoredPosition = new Vector2(78f, -40f);
            var sub2 = Img(card, KxTema.Pilula, Vector2.zero, new Vector2(150f, 3f), KxTema.Azul, Image.Type.Sliced);
            sub2.rectTransform.anchorMin = sub2.rectTransform.anchorMax = new Vector2(0f, 1f); sub2.rectTransform.anchoredPosition = new Vector2(24f + 75f, -76f); KxTema.Fatiar(sub2, KxTema.Pilula, 1.5f);
            var ex = BotaoCfg(card, "", new Vector2(1f, 1f), new Vector2(-48f, -40f), new Vector2(60f, 60f), false, '\ue5d0', () => ExpandirMapa(!cfgMapaExpandido));
            cfgExpandirIcone = ex.GetComponentInChildren<Text>();
            ex.name = "ExpandirMapa";
            cfgMapaSlot = Rect(card, "Mapa", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            cfgMapaSlot.anchorMin = Vector2.zero; cfgMapaSlot.anchorMax = Vector2.one;
            cfgMapaSlot.offsetMin = new Vector2(14f, 14f); cfgMapaSlot.offsetMax = new Vector2(-14f, -90f);
            var mk = cfgMapaSlot.gameObject.AddComponent<Image>(); KxTema.Fatiar(mk, KxTema.RR, 16f); mk.color = CityMap.ForestColor;
            cfgMapaSlot.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            // sem textura de mapa (cena sem cidade): aviso no lugar
            cfgMapaVazio = Rect(cfgMapaSlot, "SemMapa", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 60f));
            Txt(cfgMapaVazio, "Mapa indisponível nesta cena", fontSemi, 24, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Cinza, 600f);
            PosicionarCfgMapa();
        }

        /// <summary>Coloca o mapa grande (HudMapa.cs) dentro do cartão do menu. Chamado depois do BuildBigMap.</summary>
        void EmbutirMapaNoMenu()
        {
            if (bigPanel == null || cfgMapaSlot == null) return;
            bigPanel.SetParent(cfgMapaSlot, false);
            Stretch(bigPanel);
            cfgMapaVazio.gameObject.SetActive(false);
            if (mapCloseBtn != null) mapCloseBtn.SetActive(false);   // o menu tem o próprio fechar
        }

        void PosicionarCfgMapa()
        {
            if (cfgMapaCard == null) return;
            float t = Mathf.SmoothStep(0f, 1f, cfgExpansao);
            float esq = Mathf.Lerp(CfgMargem + CfgNavW + CfgGap + CfgColW + CfgGap, CfgMargem, t);
            float baixo = Mathf.Lerp(18f, 18f, t);
            cfgMapaCard.offsetMin = new Vector2(esq, baixo);
            cfgMapaCard.offsetMax = new Vector2(-CfgMargem, -CfgTopo - 22f);
            if (cfgEsquerda != null)
            {
                cfgEsquerda.alpha = 1f - t;
                bool ativo = t < 0.99f;
                cfgEsquerda.blocksRaycasts = cfgEsquerda.interactable = ativo && !cfgMapaExpandido;
                if (cfgEsquerda.gameObject.activeSelf != ativo) cfgEsquerda.gameObject.SetActive(ativo);
            }
        }

        // ================================================================== abrir / fechar
        void TogglePause()
        {
            if (pausePanel == null) return;
            if (!cfgAberto) AbrirMenu(); else FecharMenu();
        }

        void AbrirMenu()
        {
            if (cfgAberto) return;
            if (LocalOpen) CloseLocalPanel();
            if (OnlineOpen) CloseOnlinePanel();
            if (CodigoOpen) CloseCodigo();
            cfgAberto = true;
            SoltarControles();
            pausePanel.SetActive(true);
            pausePanel.transform.SetAsLastSibling();
            if (onlinePanel != null) onlinePanel.transform.SetAsLastSibling();   // jogadores abre por cima do menu
            if (molejoPanel != null) molejoPanel.transform.SetAsLastSibling();
            if (creditosPanel != null) creditosPanel.transform.SetAsLastSibling();
            cfgAbertura = KxTema.ReduzirAnimacoes ? 1f : 0f;
            cfgGroup.alpha = cfgAbertura;
            cfgGroup.blocksRaycasts = cfgGroup.interactable = true;
            // offline: pausa o mundo. Online: o mundo continua (não congela os outros jogadores)
            cfgPausouTempo = !EmSala;
            if (cfgPausouTempo) { Time.timeScale = 0f; AudioListener.pause = true; }
            hintTimer = 0f;
            AjustarMenuAreaSegura();
            MostrarMapaInterno();
            SelecionarCategoria(cfgCat, true);
        }

        void FecharMenu()
        {
            if (!cfgAberto) return;
            cfgAberto = false;
            cfgGroup.blocksRaycasts = cfgGroup.interactable = false;
            CloseGraphics(); CloseCreditos(); CloseMolejo();
            if (cfgPausouTempo) { Time.timeScale = 1f; AudioListener.pause = false; }
            cfgPausouTempo = false;
            alertaRebind = false; vozRebind = false;
            PlayerPrefs.Save();
            if (KxTema.ReduzirAnimacoes) { pausePanel.SetActive(false); EsconderMapaInterno(); }
        }

        /// <summary>Configurações abertas numa categoria (botão de engrenagem do HUD).</summary>
        void AbrirConfig(int cat)
        {
            cfgCat = Mathf.Clamp(cat, 0, Categorias.Length - 1);
            if (!cfgAberto) AbrirMenu(); else SelecionarCategoria(cfgCat);
            ExpandirMapa(false);
        }

        /// <summary>Toque no minimapa / Tab: menu aberto com o mapa ocupando a área toda.</summary>
        void AbrirMapaGrande()
        {
            if (bigPanel == null) return;
            if (!cfgAberto) AbrirMenu();
            ExpandirMapa(true);
        }

        void ExpandirMapa(bool sim)
        {
            cfgMapaExpandido = sim;
            if (KxTema.ReduzirAnimacoes) cfgExpansao = sim ? 1f : 0f;
            if (cfgExpandirIcone != null) cfgExpandirIcone.text = (sim ? '\ue5d1' : '\ue5d0').ToString();
            mapLaidZoom = -1f;
        }

        /// <summary>Chamado pelo MenusPorCima a cada quadro: anima abrir/fechar, troca de categoria e expansão do mapa.</summary>
        void AtualizarMenuConfig()
        {
            if (pausePanel == null || !pausePanel.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            cfgAbertura = Mathf.MoveTowards(cfgAbertura, cfgAberto ? 1f : 0f, KxTema.ReduzirAnimacoes ? 1f : dt / KxTema.DurLenta);
            cfgGroup.alpha = cfgAbertura;
            if (cfgDesign != null)
            {
                float s = Mathf.Lerp(0.985f, 1f, cfgAbertura);
                cfgDesign.localScale = new Vector3(cfgEscala * s, cfgEscala * s, 1f);
            }
            if (!cfgAberto && cfgAbertura <= 0f) { pausePanel.SetActive(false); EsconderMapaInterno(); return; }

            float alvo = cfgMapaExpandido ? 1f : 0f;
            if (!Mathf.Approximately(cfgExpansao, alvo))
            {
                cfgExpansao = Mathf.MoveTowards(cfgExpansao, alvo, KxTema.ReduzirAnimacoes ? 1f : dt / KxTema.DurLenta);
                PosicionarCfgMapa();
                mapLaidZoom = -1f;   // o mapa refaz o enquadramento ao mudar de tamanho
            }
            if (cfgTrocaCat < 1f)
            {
                cfgTrocaCat = Mathf.MoveTowards(cfgTrocaCat, 1f, KxTema.ReduzirAnimacoes ? 1f : dt / KxTema.DurMedia);
                float e = 1f - (1f - cfgTrocaCat) * (1f - cfgTrocaCat);
                cfgConteudoGroup.alpha = e;
                cfgConteudo.anchoredPosition = new Vector2((1f - e) * 18f, cfgConteudo.anchoredPosition.y);
            }
            // valores vivos (status da sala, rebind de tecla...): poucas linhas, texto só muda quando o valor muda
            cfgTempo -= dt;
            if (cfgTempo <= 0f) { cfgTempo = 0.25f; foreach (var a in cfgAtualizar) a(); }
        }
        float cfgTempo;

        float cfgEscala = 1f;
        /// <summary>O menu ocupa a área segura inteira (notch, Dynamic Island, barra de início) em qualquer tela.</summary>
        void AjustarMenuAreaSegura()
        {
            if (cfgSafe == null || hudSafeRoot == null) return;
            cfgSafe.anchorMin = hudSafeRoot.anchorMin; cfgSafe.anchorMax = hudSafeRoot.anchorMax;
            cfgSafe.offsetMin = cfgSafe.offsetMax = Vector2.zero;
            Vector2 a = hudSafeRoot.rect.size;
            if (a.x < 10f || a.y < 10f) return;
            cfgEscala = Mathf.Min(a.x / 1920f, a.y / 1080f);
            cfgDesign.localScale = new Vector3(cfgEscala, cfgEscala, 1f);
            cfgDesign.sizeDelta = a / cfgEscala;   // ≥ 1920x1080: a coluna do mapa cresce nas telas compridas
            PosicionarCfgMapa();
        }

        // ================================================================== categorias
        void SelecionarCategoria(int cat, bool forcar = false)
        {
            if (cat == cfgCat && !forcar && cfgConteudo.childCount > 0) return;
            cfgCat = cat;
            for (int i = 0; i < cfgNav.Count; i++)
            {
                bool sel = i == cat;
                var (fundo, icone, nome, seta) = cfgNav[i];
                fundo.color = sel ? KxTema.Azul : KxTema.ComAlfa(KxTema.CinzaEscuro, 0.55f);
                icone.color = sel ? KxTema.Branco : KxTema.Azul2;
                nome.color = KxTema.Branco;
                seta.color = sel ? KxTema.Branco : KxTema.Cinza;
            }
            cfgTituloCat.text = Categorias[cat].nome;
            cfgTituloIcone.text = Categorias[cat].ic.ToString();
            ReconstruirConteudo();
            cfgTrocaCat = KxTema.ReduzirAnimacoes ? 1f : 0f;
            if (cfgTrocaCat < 1f) cfgConteudoGroup.alpha = 0f;
        }

        void ReconstruirConteudo()
        {
            for (int i = cfgConteudo.childCount - 1; i >= 0; i--) Destroy(cfgConteudo.GetChild(i).gameObject);
            cfgConteudo.DetachChildren();
            cfgAtualizar.Clear();
            alertaTeclaBtn = null;
            cfgY = 8f;
            switch (cfgCat)
            {
                case CatGeral: ConteudoGeral(); break;
                case CatGameplay: ConteudoGameplay(); break;
                case CatGraficos: ConteudoGraficos(); break;
                case CatControles: ConteudoControles(); break;
                case CatCamera: ConteudoCamera(); break;
                case CatAudio: ConteudoAudio(); break;
                case CatHud: ConteudoHud(); break;
                case CatMultiplayer: ConteudoMultiplayer(); break;
                case CatVoz: ConteudoVoz(); break;
                case CatMoto: ConteudoMoto(); break;
                case CatAcess: ConteudoAcessibilidade(); break;
            }
            cfgConteudo.sizeDelta = new Vector2(0f, cfgY + 12f);
            cfgConteudo.anchoredPosition = Vector2.zero;
            foreach (var a in cfgAtualizar) a();
        }

        void RestaurarCategoria()
        {
            switch (cfgCat)
            {
                case CatGraficos: Gfx.ResetDefaults(); break;
                case CatControles: KxPrefsControles.RestaurarControles(); break;
                case CatCamera: KxPrefsControles.RestaurarCamera(); { var f = OptGfx("fov"); if (f != null) Gfx.Set(f, f.def); } break;
                case CatAudio:
                    for (int i = 0; i < KxSomMix.Nomes.Length; i++) KxSomMix.Definir((KxSomMix.Canal)i, 1f);
                    KxSomMix.Mudo = false; KxSomMix.Espacial = true; KxSomMix.Aplicar(); KxVoice.Instance?.AplicarVolume(); break;
                case CatHud: ResetLayout(); MiniNorteFixo = false; SetFps(false); break;
                case CatVoz: KxVoice.VolumeEntrada = 0; KxVoice.SilenciarOutros = false; KxVoice.PushToTalk = false; break;
                case CatGameplay: KxTema.Milhas = false; MotoInput.WalkMode = false; break;
                case CatAcess: KxTema.ReduzirAnimacoes = false; KxTema.AltoContraste = false; break;
                case CatMoto: if (moto != null) moto.DefinirManual(false); break;
                default: Toast("Nada para restaurar aqui"); return;
            }
            Toast("Padrão restaurado: " + Categorias[cfgCat].nome);
            ReconstruirConteudo();
        }

        // ------------------------------------------------------------------ conteúdo de cada categoria
        void ConteudoGeral()
        {
            Secao("Ações rápidas");
            Blocos(new (string, char, bool, Action)[]
            {
                ("Continuar jogando", '\ue037', true, TogglePause),
                ("Voltar para a rua", '\ue55c', false, () => { TogglePause(); KxGame.Instance?.ResetBikeToTrack(); }),
                ("Garagem mais próxima", '\uf011', false, () => MarcarLocal(Locais.Tipo.Garagem)),
                ("Oficina mais próxima", '\ue869', false, () => MarcarLocal(Locais.Tipo.Oficina)),
                ("Personalizar HUD", '\ue3ae', false, () => BeginLayoutEdit(false)),
                ("Abrir mapa", '\ue55b', false, () => ExpandirMapa(true)),
            });
            if (EmSala) Blocos(new (string, char, bool, Action)[] { ("Sair da sala online", '\ue9ba', false, () => { KxOnline.Instance?.Leave(); Toast("Saindo da sala..."); }) });
            Secao("Sua sessão");
            Info("Moto", () => KxGame.MotoNomes[KxGame.MotoAtual]);
            Info("Saldo", () => "<color=#3DDC84>R$</color> " + Carteira.Formatado);
            Info("Modo", () => EmSala ? "Online · " + KxOnline.Instance.PlayerCount + " na sala" : "Offline (jogo pausado)");
            Info("Mapa", () => KxMapas.NomeDe(KxMapas.Escolhido));
            Linha("Créditos e licenças", '\ue88e', (r, w) => BotaoLinha(r, "VER", OpenCreditos));
        }

        void ConteudoGameplay()
        {
            Secao("Unidades e movimento");
            Linha("Unidade de velocidade", '\ue9e4', (r, w) => Segmentado(r, new[] { "KM/H", "MPH" }, () => KxTema.Milhas ? 1 : 0, i => KxTema.Milhas = i == 1));
            if (Plataforma.Toque)
                Linha("A pé: correr por padrão", '\ue566', (r, w) => Switch(r, () => !MotoInput.WalkMode, v => { MotoInput.WalkMode = !v; MotoInput.RunModeChanged?.Invoke(v); }));
            Secao("Mundo");
            Linha("Mapa do jogo", '\ue55b', (r, w) =>
            {
                var ids = KxMapas.Ids; var nomes = new string[ids.Length];
                for (int i = 0; i < ids.Length; i++) nomes[i] = KxMapas.NomeDe(ids[i]);
                Segmentado(r, nomes, () => Array.IndexOf(ids, KxMapas.Escolhido), i =>
                {
                    if (ids[i] == KxMapas.Escolhido) return;
                    if (EmSala) { Toast("Saia da sala online para trocar de mapa"); return; }
                    FecharMenu(); KxMapas.Trocar(ids[i]);
                });
            });
            Nota("Trocar de mapa recarrega o mundo. Na sala online o mapa é o do anfitrião.");
        }

        void ConteudoGraficos()
        {
            Secao("Predefinição");
            Linha("Qualidade geral", '\ue3ab', (r, w) => Segmentado(r, Gfx.PresetNames, () => Gfx.CurrentPreset(), i => { Gfx.ApplyPreset(i); ReconstruirConteudo(); }));
            Nota(() => Gfx.CurrentPreset() < 0 ? "Personalizado: você mudou opções da predefinição." : "Toque em uma opção abaixo para personalizar.");
            string grupo = null;
            foreach (var o in Gfx.Opts)
            {
                if (o.key == "showfps" || o.key == "fov") continue;            // ficam em Interface e Câmera
                if (o.desktopOnly && Plataforma.Toque) continue;               // só o que funciona no aparelho
                if (o.group != grupo) { grupo = o.group; Secao(Capitalizar(grupo)); }
                var opt = o;
                Linha(o.label, '\0', (r, w) => OpcaoGfx(r, opt));
            }
        }

        void ConteudoControles()
        {
            if (Plataforma.Toque)
            {
                Secao("Joystick");
                Linha("Tipo de joystick", '\ue89f', (r, w) => Segmentado(r, new[] { "Fixo", "Dinâmico" }, () => VirtualStick.Dinamico ? 1 : 0, i => { VirtualStick.Dinamico = i == 1; KxPrefsControles.Salvar(); }));
                Linha("Zona morta", '\ue3ab', (r, w) => Slider(r, 0f, 0.3f, () => VirtualStick.ZonaMorta, v => { VirtualStick.ZonaMorta = v; KxPrefsControles.Salvar(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.01f));
                Linha("Sensibilidade do joystick", '\ue429', (r, w) => Slider(r, 0.5f, 2f, () => VirtualStick.Sensibilidade, v => { VirtualStick.Sensibilidade = v; KxPrefsControles.Salvar(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
                Secao("Pilotagem");
                Linha("Sensibilidade da direção", '\ue9f9', (r, w) => Slider(r, 0.6f, 1.4f, () => MotoInput.SensDirecao, v => { MotoInput.SensDirecao = v; KxPrefsControles.Salvar(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
                Nota("Opacidade, tamanho e posição dos botões: Interface e HUD › Personalizar HUD.");
                Secao("Botões da tela");
                Guia(new[,] { { "Pedal", "Acelerar" }, { "Dianteiro", "Freio dianteiro · parado: ré" }, { "Traseiro", "Freio traseiro (segura o grau)" }, { "Grau", "Jogar o corpo (grau / RL)" }, { "Joystick", "Virar · cima/baixo: corpo · a pé: andar" }, { "Derrapar", "Segurar: a traseira escorrega" }, { "Luzes", "Setas, farol, alto (segurar: lampejo), alerta" }, { "Aviso", "Tocar: subir, descer, levantar, garupa" }, { "Correr / Pular", "A pé" }, { "Tela", "Arrastar a parte de cima: câmera" } });
            }
            else
            {
                Secao("Teclado e mouse");
                Linha("Sensibilidade do mouse", '\ue429', (r, w) => Slider(r, 0.2f, 3f, () => ChaseCamera.MouseSensibilidade, v => { ChaseCamera.MouseSensibilidade = v; KxPrefsControles.Salvar(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
                Linha("Tecla do pisca-alerta", '\ue002', (r, w) =>
                {
                    alertaTeclaBtn = BotaoLinha(r, "", () => { alertaRebind = true; RefreshTeclaAlerta(); });
                    RefreshTeclaAlerta();
                });
                Secao("Teclas");
                Guia(new[,] { { "W / S", "Acelerar / freio dianteiro e ré" }, { "Setas ↑ ↓", "Empinar / corpo para frente" }, { "Espaço", "Freio traseiro" }, { "Shift", "Embreagem" }, { "A / D", "Virar" }, { "Q / E", "Marcha (Q na 1ª = neutro)" }, { "X", "Pé no chão" }, { "F", "Descer / subir · levantar a moto" }, { "G", "Garupa (online)" }, { "Z", "Derrapar" }, { "T", "Garagem / oficina (na porta)" }, { "H", "Buzina" }, { ", / .", "Setas" }, { "J / K", "Farol alto / lampejador" }, { "M", "Câmbio automático / manual" }, { "R", "Voltar para a rua" }, { "Tab", "Mapa" }, { "V", "Trocar câmera" }, { "A pé", "WASD · Shift corre · Espaço pula" } });
            }
        }

        void ConteudoCamera()
        {
            Secao("Câmera");
            Linha("Tipo de câmera", '\ue04b', (r, w) => Segmentado(r, ChaseCamera.NomesVista, () => CameraJogo() != null ? CameraJogo().Vista : 0, i => { var c = CameraJogo(); if (c != null) c.DefinirVista(i); }, 16));
            if (Plataforma.Toque)
                Linha("Sensibilidade da câmera", '\ue429', (r, w) => Slider(r, 0.4f, 2f, () => ChaseCamera.ToqueSensibilidade, v => { ChaseCamera.ToqueSensibilidade = v; KxPrefsControles.Salvar(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
            Linha("Inverter eixo vertical", '\ue8d4', (r, w) => Switch(r, () => ChaseCamera.InverterY, v => { ChaseCamera.InverterY = v; KxPrefsControles.Salvar(); }));
            var fov = OptGfx("fov");
            if (fov != null) Linha("Campo de visão (FOV)", '\ue8f4', (r, w) => OpcaoGfx(r, fov));
            Nota(Plataforma.Toque ? "Arraste a metade de cima da tela para girar a câmera; pinça para aproximar." : "Mouse gira a câmera; roda aproxima. Segure Alt para soltar o cursor.");
        }

        void ConteudoAudio()
        {
            Secao("Geral");
            Linha("Som do jogo", '\ue050', (r, w) => Switch(r, () => !KxSomMix.Mudo, v => { KxSomMix.Mudo = !v; KxSomMix.Aplicar(); }));
            Secao("Volumes");
            for (int i = 0; i < KxSomMix.Nomes.Length; i++)
            {
                var canal = (KxSomMix.Canal)i;
                Linha(KxSomMix.Nomes[i], '\0', (r, w) => Slider(r, 0f, 1f, () => KxSomMix.Volume(canal), v => { KxSomMix.Definir(canal, v); if (canal == KxSomMix.Canal.Geral) KxSomMix.Aplicar(); KxVoice.Instance?.AplicarVolume(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
            }
            Secao("Qualidade");
            Linha("Qualidade do áudio", '\ue1b8', (r, w) =>
            {
                var nomes = new string[4]; for (int i = 0; i < 4; i++) nomes[i] = KxSomMix.Rotulo((KxSomMix.Qualidade)i);
                Segmentado(r, nomes, () => (int)KxSomMix.NivelQualidade, i => KxSomMix.NivelQualidade = (KxSomMix.Qualidade)i, 16);
            });
            Linha("Áudio espacial", '\ue1b8', (r, w) => Switch(r, () => KxSomMix.Espacial, v => KxSomMix.Espacial = v));
            Nota("Cada moto mantém o próprio som de motor e de escapamento; aqui muda só o volume de cada grupo.");
        }

        void ConteudoHud()
        {
            Secao("Layout");
            Linha("Personalizar HUD", '\ue3ae', (r, w) => BotaoLinha(r, "EDITAR", () => BeginLayoutEdit(false)));
            Linha("Tamanho do HUD", '\ue5d0', (r, w) => Slider(r, MinHudScale, MaxHudScale, () => hudUserScale, v => { hudUserScale = v; UpdateHudSafeArea(true); SaveLayout(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
            Linha("Opacidade dos controles", '\ue8f4', (r, w) => Slider(r, MinHudAlpha, 1f, () => hudAlpha, v => { hudAlpha = v; SaveLayout(); }, v => Mathf.RoundToInt(v * 100f) + "%", 0.05f));
            Secao("Informações");
            Linha("Minimapa", '\ue55b', (r, w) => Segmentado(r, new[] { "Gira com você", "Norte fixo" }, () => MiniNorteFixo ? 1 : 0, i => MiniNorteFixo = i == 1));
            Linha("Exibir FPS", '\ue9e4', (r, w) => Switch(r, () => Gfx.ShowFps, SetFps));
        }

        void ConteudoMultiplayer()
        {
            Secao("Sala");
            Info("Status", () => KxOnline.Instance == null ? "Modo online indisponível" : EmSala ? (KxOnline.Instance.State == KxOnline.Status.Host ? "Anfitrião" : "Conectado") : "Fora de uma sala");
            Info("Jogadores", () => EmSala ? KxOnline.Instance.PlayersText : "—");
            Nota(() => KxOnline.Instance != null ? KxOnline.Instance.Info : "");
            Linha("Jogar com amigos", '\ue7ef', (r, w) => BotaoLinha(r, "ABRIR", () => { ToggleOnlinePanel(); }));
            if (EmSala) Linha("Sair da sala", '\ue9ba', (r, w) => BotaoLinha(r, "SAIR", () => { KxOnline.Instance?.Leave(); Toast("Saindo da sala..."); ReconstruirConteudo(); }));
            Nota("No online o menu não pausa o jogo: sua moto fica parada e os outros continuam andando.");
        }

        void ConteudoVoz()
        {
            if (!KxVoice.Suportado) { Secao("Indisponível"); Nota("O chat de voz não está incluído nesta versão do jogo (Vivox desligado)."); return; }
            Secao("Chat de voz por proximidade");
            Linha("Chat de voz", '\ue029', (r, w) => Switch(r, () => KxVoice.VozLigada, v => KxVoice.VozLigada = v));
            if (!Plataforma.Toque)
            {
                Linha("Microfone", '\ue91f', (r, w) => Segmentado(r, new[] { "Aberto", "Apertar p/ falar" }, () => KxVoice.PushToTalk ? 1 : 0, i => KxVoice.PushToTalk = i == 1));
                Linha("Tecla para falar", '\ue312', (r, w) =>
                {
                    var b = BotaoLinha(r, "", () => { vozRebind = true; });
                    var t = b.GetComponentInChildren<Text>();
                    cfgAtualizar.Add(() => { string s = vozRebind ? "APERTE..." : KxVoice.TeclaFalar.ToString().ToUpperInvariant(); if (t.text != s) t.text = s; });
                });
            }
            else Nota("No iPhone o microfone fica aberto; o botão de microfone do HUD liga e desliga (mudo).");
            Linha("Volume do microfone", '\ue029', (r, w) => Slider(r, -50f, 50f, () => KxVoice.VolumeEntrada, v => KxVoice.VolumeEntrada = Mathf.RoundToInt(v), v => (v > 0 ? "+" : "") + Mathf.RoundToInt(v), 5f));
            Linha("Silenciar os outros", '\ue02b', (r, w) => Switch(r, () => KxVoice.SilenciarOutros, v => KxVoice.SilenciarOutros = v));
            Linha("Microfone usado", '\ue029', (r, w) => Ciclo(r, () => { var m = Mics(); return m.Length == 0 ? "Padrão" : m[Mathf.Clamp(vozMicIndex, 0, m.Length - 1)]; }, CycleMic));
            Nota("O volume das vozes dos outros fica em Áudio › Chat de voz.");
        }

        void ConteudoMoto()
        {
            Secao("Sua moto");
            Linha("Moto", '\ue9f9', (r, w) =>
            {
                var b = BotaoLinha(r, "", NextMoto, 300f);
                var t = b.GetComponentInChildren<Text>();
                cfgAtualizar.Add(() => { string s = KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant() + "  ›"; if (t.text != s && t.text != "CARREGANDO...") t.text = s; });
                motoBtnText = t;
            });
            Linha("Cor", '\ue40a', (r, w) => PaletaCores(r));
            if (moto != null && !moto.Automatica)
                Linha("Câmbio", '\ue9e4', (r, w) => Segmentado(r, new[] { "Automático", "Manual" }, () => moto != null && moto.Manual ? 1 : 0, i => moto?.DefinirManual(i == 1)));
            else Nota("Esta moto tem câmbio automático (CVT).");
            Secao("Ajustes");
            Linha("Central de molejo", '\ue429', (r, w) => BotaoLinha(r, "ABRIR", OpenMolejo));
            Nota("Peças, pintura, remap e escape: na oficina (ponto laranja no mapa).");
        }

        void ConteudoAcessibilidade()
        {
            Secao("Visual");
            Linha("Reduzir animações", '\ue84e', (r, w) => Switch(r, () => KxTema.ReduzirAnimacoes, v => KxTema.ReduzirAnimacoes = v));
            Linha("Alto contraste dos botões", '\ue3ab', (r, w) => Switch(r, () => KxTema.AltoContraste, v => KxTema.AltoContraste = v));
            Nota("Para aumentar todos os botões use Interface e HUD › Tamanho do HUD.");
        }

        // ------------------------------------------------------------------ ações
        ChaseCamera CameraJogo() => Camera.main != null && Camera.main.TryGetComponent(out ChaseCamera c) ? c : null;

        static Gfx.Opt OptGfx(string key) { foreach (var o in Gfx.Opts) if (o.key == key) return o; return null; }

        void SetFps(bool v)
        {
            var o = OptGfx("showfps");
            if (o != null) Gfx.Set(o, v ? 1 : 0); else Gfx.ShowFps = v;
        }

        /// <summary>Marca o local mais próximo no GPS e mostra no mapa.</summary>
        void MarcarLocal(Locais.Tipo tipo)
        {
            Vector3 eu = PosJogador(); Locais.Local melhor = null; float d0 = float.MaxValue;
            foreach (var l in Locais.Todos)
            {
                if (l.tipo != tipo || l.EmBreve) continue;
                float d = (l.porta - eu).sqrMagnitude;
                if (d < d0) { d0 = d; melhor = l; }
            }
            if (melhor == null) { Toast("Nenhum local desse tipo neste mapa"); return; }
            SetWaypoint(new Vector2(melhor.porta.x, melhor.porta.z));
            ExpandirMapa(true);
            Toast((tipo == Locais.Tipo.Garagem ? "Garagem" : "Oficina") + " marcada no GPS");
        }

        static string Capitalizar(string s) => string.IsNullOrEmpty(s) ? s : s.Substring(0, 1) + s.Substring(1).ToLowerInvariant();

        // ================================================================== componentes do menu
        float cfgY;
        float LarguraLinha => CfgColW - 48f;

        Text TxtEsqCfg(Transform parent, string s, Font f, int size, Vector2 pos, Color c, float width)
        {
            var t = Txt(parent, s, f, size, pos, TextAnchor.MiddleLeft, c, width);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f); rt.anchoredPosition = pos;
            var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
            return t;
        }

        /// <summary>Botão do menu (primário azul ou secundário grafite), com ícone opcional.</summary>
        RectTransform BotaoCfg(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, bool primario, char icone, Action a)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, size);
            var bg = rt.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 16f);
            bg.color = primario ? KxTema.Azul : KxTema.ComAlfa(KxTema.CinzaEscuro, 0.9f);
            if (!primario)
            {
                var b = Img(rt, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.14f), Image.Type.Sliced); KxTema.Fatiar(b, KxTema.RRBorda, 16f); Esticar(b.rectTransform);
            }
            else
            {
                var gl = Img(rt, KxTema.Sombra, new Vector2(0f, -4f), size + new Vector2(40f, 40f), KxTema.ComAlfa(KxTema.Azul, 0.35f), Image.Type.Sliced);
                gl.transform.SetAsFirstSibling(); gl.raycastTarget = false;
            }
            if (string.IsNullOrEmpty(label))
            {
                if (icone != '\0') Icon(rt, icone, Mathf.RoundToInt(size.y * 0.52f), Vector2.zero, KxTema.Branco);
            }
            else
            {
                var t = Txt(rt, label, fontBold, 26, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Branco, size.x);
                var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
                if (icone != '\0')
                {
                    float w = t.preferredWidth;
                    t.rectTransform.anchoredPosition = new Vector2(20f, 1f);
                    Icon(rt, icone, 30, new Vector2(-w * 0.5f - 4f, 0f), KxTema.Branco);
                }
            }
            Click(rt, a);
            return rt;
        }

        void Secao(string nome)
        {
            cfgY += cfgY > 10f ? 14f : 0f;
            var t = TxtEsqCfg(cfgConteudo, nome.ToUpperInvariant(), fontBold, 17, Vector2.zero, KxTema.Azul2, LarguraLinha);
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(14f, -(cfgY + 16f));
            cfgY += 34f;
        }

        void Nota(string s) { if (!string.IsNullOrEmpty(s)) Nota(() => s); }
        void Nota(Func<string> s)
        {
            var t = TxtEsqCfg(cfgConteudo, "", fontSemi, 19, Vector2.zero, KxTema.Cinza, LarguraLinha - 28f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(14f, -cfgY - 4f);
            t.text = s();
            float h = Mathf.Max(24f, t.preferredHeight);
            rt.sizeDelta = new Vector2(LarguraLinha - 28f, h);
            cfgY += h + 12f;
            cfgAtualizar.Add(() => { string v = s(); if (t.text != v) t.text = v; });
        }

        /// <summary>Linha padrão: fundo, ícone opcional, rótulo à esquerda e o controle montado por "controle" à direita.</summary>
        RectTransform Linha(string rotulo, char icone, Action<RectTransform, float> controle)
        {
            const float h = 66f;
            var row = Rect(cfgConteudo, "Linha", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -cfgY), new Vector2(LarguraLinha, h - 6f));
            var bg = row.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 14f); bg.color = KxTema.ComAlfa(KxTema.CinzaEscuro, 0.55f); bg.raycastTarget = false;
            float x = 18f;
            if (icone != '\0') { var ic = Icon(row, icone, 28, Vector2.zero, KxTema.Azul2); LeftText(ic, new Vector2(12f, 0f)); x = 58f; }
            var l = TxtEsqCfg(row, rotulo, fontSemi, 22, new Vector2(x, 1f), KxTema.Branco, 300f);
            l.horizontalOverflow = HorizontalWrapMode.Wrap; l.verticalOverflow = VerticalWrapMode.Truncate;
            l.rectTransform.sizeDelta = new Vector2(LarguraLinha * 0.5f - x - 2f, h - 10f);   // metade esquerda: o controle fica na direita
            l.resizeTextForBestFit = true; l.resizeTextMinSize = 16; l.resizeTextMaxSize = 22;
            controle(row, LarguraLinha * 0.5f - 12f);
            cfgY += h;
            return row;
        }

        void Info(string rotulo, Func<string> valor)
        {
            Linha(rotulo, '\0', (r, w) =>
            {
                var t = Txt(r, "", fontBold, 22, Vector2.zero, TextAnchor.MiddleRight, KxTema.Branco, w);
                var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f); rt.pivot = new Vector2(1f, 0.5f); rt.anchoredPosition = new Vector2(-18f, 1f);
                cfgAtualizar.Add(() => { string v = valor(); if (t.text != v) t.text = v; });
            });
        }

        /// <summary>Grade de botões grandes (ações rápidas), duas colunas.</summary>
        void Blocos((string nome, char ic, bool primario, Action a)[] itens)
        {
            float w = (LarguraLinha - 12f) * 0.5f, h = 84f;
            for (int i = 0; i < itens.Length; i++)
            {
                int c = i % 2; float y = cfgY + (i / 2) * (h + 12f);
                var (nome, ic, prim, a) = itens[i];
                var b = Rect(cfgConteudo, "Acao", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f + c * (w + 12f), -y), new Vector2(w, h));
                var bg = b.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 16f);
                bg.color = prim ? KxTema.Azul : KxTema.ComAlfa(KxTema.CinzaEscuro, 0.8f);
                var ico = Icon(b, ic, 34, Vector2.zero, prim ? KxTema.Branco : KxTema.Azul2); LeftText(ico, new Vector2(14f, 0f));
                var t = TxtEsqCfg(b, nome, fontBold, 22, new Vector2(66f, 1f), KxTema.Branco, w - 76f);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.rectTransform.sizeDelta = new Vector2(w - 76f, h - 12f);
                Click(b, a);
            }
            cfgY += Mathf.Ceil(itens.Length / 2f) * (h + 12f);
        }

        void Guia(string[,] linhas)
        {
            int n = linhas.GetLength(0);
            for (int i = 0; i < n; i++)
            {
                var k = TxtEsqCfg(cfgConteudo, linhas[i, 0], fontBold, 20, Vector2.zero, KxTema.Branco, 150f);
                var rk = k.rectTransform; rk.anchorMin = rk.anchorMax = new Vector2(0f, 1f); rk.anchoredPosition = new Vector2(24f, -(cfgY + 17f));
                var d = TxtEsqCfg(cfgConteudo, linhas[i, 1], fontSemi, 20, Vector2.zero, KxTema.Cinza, LarguraLinha - 190f);
                var rd = d.rectTransform; rd.anchorMin = rd.anchorMax = new Vector2(0f, 1f); rd.anchoredPosition = new Vector2(184f, -(cfgY + 17f));
                cfgY += 36f;
            }
        }

        // ---------- controles
        Button BotaoLinha(RectTransform row, string label, Action a, float w = 180f)
        {
            var rt = BotaoCfg(row, label, new Vector2(1f, 0.5f), new Vector2(-12f - w * 0.5f, 0f), new Vector2(w, 46f), false, '\0', a);
            var t = rt.GetComponentInChildren<Text>(); if (t != null) t.fontSize = 20;
            return rt.GetComponent<Button>();
        }

        /// <summary>Switch animado (liga/desliga).</summary>
        void Switch(RectTransform row, Func<bool> ler, Action<bool> escrever)
        {
            var rt = Rect(row, "Switch", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(72f, 38f));
            var trilho = rt.gameObject.AddComponent<Image>(); KxTema.Fatiar(trilho, KxTema.Pilula, 19f);
            trilho.raycastPadding = new Vector4(-24f, -12f, -16f, -12f);
            var bola = Img(rt, KxTema.Circulo, Vector2.zero, new Vector2(30f, 30f), KxTema.Branco);
            var sw = rt.gameObject.AddComponent<KxSwitch>();
            sw.trilho = trilho; sw.bola = bola.rectTransform; sw.ligado = ler(); sw.Instantaneo();
            Click(rt, () => { bool v = !ler(); escrever(v); sw.ligado = ler(); });
            cfgAtualizar.Add(() => sw.ligado = ler());
        }

        /// <summary>Seletor segmentado (2 a 4 opções), opção ativa em azul.</summary>
        void Segmentado(RectTransform row, string[] nomes, Func<int> ler, Action<int> escrever, int fonte = 19)
        {
            float w = Mathf.Min(LarguraLinha * 0.5f - 14f, 120f * nomes.Length), h = 44f;
            var rt = Rect(row, "Segmentos", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(w, h));
            var bg = rt.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 12f); bg.color = KxTema.ComAlfa(KxTema.Preto, 0.6f); bg.raycastTarget = false;
            float cw = (w - 6f) / nomes.Length;
            var fundos = new Image[nomes.Length]; var textos = new Text[nomes.Length];
            for (int i = 0; i < nomes.Length; i++)
            {
                int k = i;
                var c = Rect(rt, "Op" + i, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(3f + cw * (i + 0.5f), 0f), new Vector2(cw - 4f, h - 8f));
                var f = c.gameObject.AddComponent<Image>(); KxTema.Fatiar(f, KxTema.RR, 10f);
                f.raycastPadding = new Vector4(-2f, -12f, -2f, -12f);
                fundos[i] = f;
                var t = Txt(c, nomes[i], fontBold, fonte, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, cw - 6f);
                var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.rectTransform.sizeDelta = new Vector2(cw - 8f, h - 8f);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = fonte;
                textos[i] = t;
                Click(c, () => { escrever(k); Pintar(); });
            }
            void Pintar()
            {
                int sel = ler();
                for (int i = 0; i < fundos.Length; i++)
                {
                    fundos[i].color = i == sel ? KxTema.Azul : new Color(1f, 1f, 1f, 0f);
                    textos[i].color = i == sel ? KxTema.Branco : KxTema.Cinza;
                }
            }
            Pintar();
            cfgAtualizar.Add(Pintar);
        }

        /// <summary>Slider moderno: arrasta ou toca no trilho. Valor à direita.</summary>
        void Slider(RectTransform row, float min, float max, Func<float> ler, Action<float> escrever, Func<float, string> formato, float passo)
        {
            float w = LarguraLinha * 0.5f - 104f;
            var rt = Rect(row, "Slider", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(w, 44f));
            var hit = rt.gameObject.AddComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastPadding = new Vector4(-14f, -12f, -14f, -12f);
            var trilho = Img(rt, KxTema.Pilula, Vector2.zero, new Vector2(w, 8f), KxTema.ComAlfa(KxTema.Branco, 0.12f), Image.Type.Sliced); KxTema.Fatiar(trilho, KxTema.Pilula, 4f);
            var cheio = Img(rt, KxTema.Pilula, Vector2.zero, new Vector2(w, 8f), KxTema.Azul, Image.Type.Sliced); KxTema.Fatiar(cheio, KxTema.Pilula, 4f);
            cheio.rectTransform.anchorMin = cheio.rectTransform.anchorMax = new Vector2(0f, 0.5f); cheio.rectTransform.pivot = new Vector2(0f, 0.5f);
            var bola = Img(rt, KxTema.Circulo, Vector2.zero, new Vector2(30f, 30f), KxTema.Branco);
            bola.rectTransform.anchorMin = bola.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            Img(bola.transform, KxTema.AnelFino, Vector2.zero, new Vector2(30f, 30f), KxTema.ComAlfa(KxTema.Azul, 0.8f));
            var valor = Txt(row, "", fontBold, 21, Vector2.zero, TextAnchor.MiddleRight, KxTema.Branco, 74f);
            var sh = valor.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
            var vr = valor.rectTransform; vr.anchorMin = vr.anchorMax = new Vector2(1f, 0.5f); vr.pivot = new Vector2(1f, 0.5f); vr.anchoredPosition = new Vector2(-14f, 1f);
            var s = rt.gameObject.AddComponent<KxSlider>();
            s.min = min; s.max = max; s.passo = passo; s.largura = w; s.cheio = cheio.rectTransform; s.bola = bola.rectTransform; s.texto = valor;
            s.formato = formato; s.escrever = escrever; s.Definir(ler());
            cfgAtualizar.Add(() => { if (!s.Arrastando) s.Definir(ler()); });
        }

        /// <summary>Lista de valores com &lt; e &gt; (opções com muitos valores).</summary>
        void Ciclo(RectTransform row, Func<string> ler, Action<int> mudar)
        {
            float w = LarguraLinha * 0.5f - 14f;
            var rt = Rect(row, "Ciclo", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(w, 44f));
            var bg = rt.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 12f); bg.color = KxTema.ComAlfa(KxTema.Preto, 0.6f); bg.raycastTarget = false;
            var t = Txt(rt, "", fontBold, 20, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Branco, w - 100f);
            var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 13; t.resizeTextMaxSize = 20; t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.sizeDelta = new Vector2(w - 100f, 40f);
            for (int d = -1; d <= 1; d += 2)
            {
                int dir = d;
                var b = Rect(rt, d < 0 ? "Menos" : "Mais", new Vector2(d < 0 ? 0f : 1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(d < 0 ? 24f : -24f, 0f), new Vector2(44f, 40f));
                var bi = b.gameObject.AddComponent<Image>(); KxTema.Fatiar(bi, KxTema.RR, 10f); bi.color = KxTema.ComAlfa(KxTema.CinzaEscuro, 0.95f);
                bi.raycastPadding = new Vector4(-8f, -12f, -8f, -12f);
                Icon(b, d < 0 ? '\ue5cb' : '\ue5cc', 30, Vector2.zero, KxTema.Branco);
                Click(b, () => { mudar(dir); t.text = ler(); });
            }
            t.text = ler();
            cfgAtualizar.Add(() => { string v = ler(); if (t.text != v) t.text = v; });
        }

        /// <summary>Opção do Gfx: switch (Desligado/Ligado), segmentado (até 4 nomes curtos) ou lista.</summary>
        void OpcaoGfx(RectTransform row, Gfx.Opt o)
        {
            int n = o.names.Length;
            bool liga = n == 2 && (o.names[0].StartsWith("Deslig") || o.names[0] == "Não") ;
            if (liga) { Switch(row, () => o.value == 1, v => Gfx.Set(o, v ? 1 : 0)); return; }
            int maior = 0; foreach (var s in o.names) maior = Mathf.Max(maior, s.Length);
            if (n <= 4 && maior <= 9) { Segmentado(row, o.names, () => o.value, i => Gfx.Set(o, i), 17); return; }
            Ciclo(row, () => o.names[Mathf.Clamp(o.value, 0, n - 1)], d => Gfx.Set(o, (o.value + d + n) % n));
        }

        /// <summary>Paleta de cores da moto (as mesmas da oficina; a de fábrica é uma delas).</summary>
        void PaletaCores(RectTransform row)
        {
            int n = Hud.Cores.Length; float tam = 30f, gap = 6f;
            float w = n * tam + (n - 1) * gap;
            var rt = Rect(row, "Cores", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(w, tam));
            var aneis = new Image[n];
            for (int i = 0; i < n; i++)
            {
                int k = i;
                var c = Rect(rt, "Cor" + i, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(tam * 0.5f + i * (tam + gap), 0f), new Vector2(tam, tam));
                var im = c.gameObject.AddComponent<Image>(); im.sprite = KxTema.Circulo; im.color = Hud.Cores[i].cor;
                im.raycastPadding = new Vector4(-2f, -14f, -2f, -14f);
                aneis[i] = Img(c, KxTema.Anel, Vector2.zero, new Vector2(tam + 8f, tam + 8f), KxTema.Branco);
                Click(c, () => { colorIndex = k; CorPrincipal(k); Pintar(); Toast("Cor: " + Hud.Cores[k].nome); });
            }
            void Pintar() { for (int i = 0; i < n; i++) aneis[i].color = i == colorIndex ? KxTema.Azul2 : KxTema.ComAlfa(KxTema.Branco, 0.18f); }
            Pintar();
        }
    }

    /// <summary>Switch do menu: a bolinha desliza e o trilho fica azul quando ligado (tempo não escalado).</summary>
    public sealed class KxSwitch : MonoBehaviour
    {
        public Image trilho; public RectTransform bola; public bool ligado;
        float t;
        public void Instantaneo() { t = ligado ? 1f : 0f; Aplicar(); }
        void Update()
        {
            float alvo = ligado ? 1f : 0f;
            if (Mathf.Approximately(t, alvo)) return;
            t = Mathf.MoveTowards(t, alvo, KxTema.ReduzirAnimacoes ? 1f : Time.unscaledDeltaTime / Mathf.Max(0.01f, KxTema.DurRapida));
            Aplicar();
        }
        void Aplicar()
        {
            float e = t * t * (3f - 2f * t);
            if (trilho != null) trilho.color = Color.Lerp(KxTema.ComAlfa(KxTema.Branco, 0.18f), KxTema.Azul, e);
            if (bola != null) bola.anchoredPosition = new Vector2(Mathf.Lerp(-17f, 17f, e), 0f);
        }
    }

    /// <summary>
    /// Slider do menu. Toque ou arraste no trilho; arraste mais vertical que horizontal vai para a lista
    /// (rolar o menu não muda o valor sem querer).
    /// </summary>
    public sealed class KxSlider : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerUpHandler
    {
        public float min, max = 1f, passo, largura;
        public RectTransform cheio, bola;
        public Text texto;
        public Func<float, string> formato;
        public Action<float> escrever;
        float valor; bool rolando; ScrollRect lista;
        public bool Arrastando { get; private set; }

        public void Definir(float v)
        {
            valor = Mathf.Clamp(v, min, max);
            float t = max > min ? (valor - min) / (max - min) : 0f;
            if (cheio != null) cheio.sizeDelta = new Vector2(Mathf.Max(8f, largura * t), cheio.sizeDelta.y);
            if (bola != null) bola.anchoredPosition = new Vector2(largura * t, 0f);
            if (texto != null && formato != null) { string s = formato(valor); if (texto.text != s) texto.text = s; }
        }

        void DoPonto(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var l)) return;
            var r = ((RectTransform)transform).rect;
            float t = Mathf.Clamp01((l.x - r.xMin) / Mathf.Max(1f, r.width));
            float v = Mathf.Lerp(min, max, t);
            if (passo > 0f) v = Mathf.Round((v - min) / passo) * passo + min;
            v = Mathf.Clamp(v, min, max);
            if (!Mathf.Approximately(v, valor)) { Definir(v); escrever?.Invoke(v); }
        }

        public void OnPointerDown(PointerEventData e) { Arrastando = true; }
        public void OnPointerUp(PointerEventData e) { if (!rolando && !e.dragging) DoPonto(e); Arrastando = false; }
        public void OnBeginDrag(PointerEventData e)
        {
            rolando = Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x);
            if (rolando) { lista = GetComponentInParent<ScrollRect>(); if (lista != null) lista.OnBeginDrag(e); }
            else DoPonto(e);
        }
        public void OnDrag(PointerEventData e) { if (rolando) { if (lista != null) lista.OnDrag(e); } else DoPonto(e); }
        public void OnEndDrag(PointerEventData e) { if (rolando && lista != null) lista.OnEndDrag(e); rolando = false; Arrastando = false; }
    }

    /// <summary>Preferências de controle e câmera (joystick, direção, sensibilidade, inversão) salvas no aparelho.</summary>
    public static class KxPrefsControles
    {
        public static void Carregar()
        {
            VirtualStick.ZonaMorta = PlayerPrefs.GetFloat("kx_ctl_zona", 0.12f);
            VirtualStick.Sensibilidade = PlayerPrefs.GetFloat("kx_ctl_sens", 1f);
            VirtualStick.Dinamico = PlayerPrefs.GetInt("kx_ctl_dinamico", 0) == 1;
            MotoInput.SensDirecao = PlayerPrefs.GetFloat("kx_ctl_direcao", 1f);
            ChaseCamera.ToqueSensibilidade = PlayerPrefs.GetFloat("kx_cam_toque", 1f);
            ChaseCamera.MouseSensibilidade = PlayerPrefs.GetFloat("kx_cam_mouse", 1f);
            ChaseCamera.InverterY = PlayerPrefs.GetInt("kx_cam_inv", 0) == 1;
        }

        public static void Salvar()
        {
            PlayerPrefs.SetFloat("kx_ctl_zona", VirtualStick.ZonaMorta);
            PlayerPrefs.SetFloat("kx_ctl_sens", VirtualStick.Sensibilidade);
            PlayerPrefs.SetInt("kx_ctl_dinamico", VirtualStick.Dinamico ? 1 : 0);
            PlayerPrefs.SetFloat("kx_ctl_direcao", MotoInput.SensDirecao);
            PlayerPrefs.SetFloat("kx_cam_toque", ChaseCamera.ToqueSensibilidade);
            PlayerPrefs.SetFloat("kx_cam_mouse", ChaseCamera.MouseSensibilidade);
            PlayerPrefs.SetInt("kx_cam_inv", ChaseCamera.InverterY ? 1 : 0);
        }

        public static void RestaurarControles()
        {
            VirtualStick.ZonaMorta = 0.12f; VirtualStick.Sensibilidade = 1f; VirtualStick.Dinamico = false; MotoInput.SensDirecao = 1f;
            ChaseCamera.MouseSensibilidade = 1f;
            Salvar();
        }

        public static void RestaurarCamera()
        {
            ChaseCamera.ToqueSensibilidade = 1f; ChaseCamera.InverterY = false; ChaseCamera.MouseSensibilidade = 1f;
            Salvar();
        }
    }
}
