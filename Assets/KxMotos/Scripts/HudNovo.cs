using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// HUD de jogo 2026 (MotorcycleHUD + PedestrianHUD + PassengerHUD), desenhado com o tema KxTema:
    ///  - topo esquerdo: minimapa quadrado (HudMinimapa.cs) e os botões pausa/configurações/jogadores;
    ///  - topo direito: carteira (R$) e a coluna câmera / foto / local / buzina;
    ///  - pilotando: joystick + central de iluminação (esquerda), painel digital (centro), acelerador, freios,
    ///    grau e derrapar (direita);
    ///  - a pé: joystick, correr, pular e o aviso de interação; na garupa: só descer, câmera e comunicação.
    /// Cada elemento é registrado em HudEstados.cs com os estados em que aparece.
    /// Só no toque (iPhone/iPad, ver Plataforma.Toque) existem joystick, pedais e botões de manobra;
    /// no PC teclado, mouse e controle fazem tudo e o painel/minimapa/carteira continuam iguais.
    /// Ícones: Material Icons (Google, Apache 2.0) e PNGs próprios em Resources/HUD/Icones.
    /// </summary>
    public partial class Hud
    {
        // ícones (Material Icons, conferidos na fonte do projeto)
        const char IcPause = '\ue034', IcSettings = '\ue8b8', IcGroup = '\ue7ef', IcVideo = '\ue04b', IcPhoto = '\ue412',
            IcRun = '\ue566', IcWheelie = '\ue9f9', IcHorn = '\uef49', IcWallet = '\ue850', IcMic = '\ue029', IcMicOff = '\ue02b',
             IcToque = '\ue913', IcGaragem = '\uf011', IcOficina = '\ue869', IcRoute = '\ue55c',
            IcUp = '\ue5ce', IcDown = '\ue5cf', IcLeft = '\ue5cb', IcRight = '\ue5cc', IcFuel = '\ue546';
        /// <summary>Área mínima de toque (unidades da referência 1920x1080 ≈ 40 pt num iPhone deitado).</summary>
        const float AlvoMinimo = 110f;
        static Color DarkPanel => KxTema.Vidro;
        static readonly Color Money = new Color(0.24f, 0.86f, 0.52f);

        Font iconFont;
        Image[] speedSegs;
        Text walletText, toastText, unidadeText;
        RectTransform walletRt, toastRt;
        CanvasGroup toastGroup;
        float toastTimer;
        RectTransform hintBadge, hintKey;
        Text hintLabel; Graphic hintIcon; Text hintKeyText;
        CanvasGroup hintGroup2; float hintAlpha; TouchButton hintBtn;
        Graphic[] headlightBars;
        Graphic setaEsqIcon, setaDirIcon, farolInd, altoInd, alertaInd;
        Text modoText;
        readonly GameObject[] botoesBordo = new GameObject[2];
        Graphic runIcon;
        VirtualStick stick;
        TouchButton hornBtn;
        RectTransform garupaBtn;        // toque: a pé perto da moto de um amigo (online)
        RectTransform voiceBtn;         // liga/desliga o seu microfone (só no online, com Vivox)
        Text voiceIcon;
        Text voiceLabel;
        Image voiceRing;
        AudioSource horn;
        Canvas rootCanvas;
        RectTransform hudSafeRoot;
        Rect currentSafeArea = new Rect(-1f, -1f, -1f, -1f);
        int currentScreenWidth = -1, currentScreenHeight = -1;
        static Sprite sRing, sKnob, sBorder9;
        static readonly Dictionary<string, Sprite> hudSprites = new Dictionary<string, Sprite>();
        // central de iluminação
        Image[] luzFundo; Graphic[] luzIcone;
        RectTransform painelRt;

        static Sprite HudSprite(string path)
        {
            if (hudSprites.TryGetValue(path, out var cached) && cached != null) return cached;
            var sp = Resources.Load<Sprite>("HUD/" + path);
            if (sp == null)
            {
                var tex = Resources.Load<Texture2D>("HUD/" + path);
                if (tex != null) sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            }
            hudSprites[path] = sp;
            return sp;
        }

        /// <summary>Ícone em PNG (Resources/HUD/Icones); se faltar o arquivo, usa a fonte de ícones.</summary>
        Graphic Ico(Transform parent, string name, char fallback, float size, Vector2 pos, Color c)
        {
            var sp = HudSprite("Icones/" + name);
            if (sp == null) return Icon(parent, fallback, Mathf.RoundToInt(size), pos, c);
            var im = Img(parent, sp, pos, new Vector2(size, size), c);
            im.preserveAspect = true;
            return im;
        }

        // ------------------------------------------------------------------ helpers
        Text Icon(Transform parent, char code, int size, Vector2 pos, Color c)
        {
            var t = Txt(parent, code.ToString(), iconFont != null ? iconFont : fontBold, size, pos, TextAnchor.MiddleCenter, c, size * 1.4f);
            t.rectTransform.sizeDelta = new Vector2(size * 1.4f, size * 1.4f);
            var sh = t.GetComponent<Shadow>(); if (sh != null) Destroy(sh);   // ícone limpo (o vidro já dá contraste)
            return t;
        }

        static void MakeNewSprites()
        {
            if (sRing != null) return;
            sBorder9 = KxTema.RRBorda;
            sRing = KxTema.Anel;
            sKnob = Gen(128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y) / 64f;
                float shade = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(r * 0.6f + 0.4f + y / 64f * 0.35f));
                return new Color(shade, shade, shade, Mathf.Clamp01((1f - r) * 64f));
            });
        }

        /// <summary>Botão redondo de vidro escuro com anel fino (tema), área de toque de pelo menos AlvoMinimo.</summary>
        RectTransform CircleButton(Transform parent, Vector2 anchor, Vector2 pos, float d, out Image bg)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(d, d));
            bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = KxTema.Circulo; bg.color = KxTema.Vidro;
            float pad = Mathf.Max(0f, (AlvoMinimo - d) * 0.5f);
            bg.raycastPadding = new Vector4(-pad, -pad, -pad, -pad);
            var ring = Img(rt, KxTema.Anel, Vector2.zero, new Vector2(d, d), KxTema.Borda);
            ring.raycastTarget = false; ring.name = "Anel";
            rt.gameObject.AddComponent<HudToque>();
            RegistrarVidro(bg, ring);
            return rt;
        }

        /// <summary>Botão quadrado de cantos arredondados (tema).</summary>
        RectTransform SquareButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, out Image bg)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, size);
            bg = rt.gameObject.AddComponent<Image>();
            KxTema.Fatiar(bg, KxTema.RR, 18f); bg.color = KxTema.Vidro;
            float px = Mathf.Max(0f, (AlvoMinimo - size.x) * 0.5f), py = Mathf.Max(0f, (AlvoMinimo - size.y) * 0.5f);
            bg.raycastPadding = new Vector4(-px, -py, -px, -py);
            var b = Img(rt, KxTema.RRBorda, Vector2.zero, size, KxTema.Borda, Image.Type.Sliced);
            KxTema.Fatiar(b, KxTema.RRBorda, 18f);
            b.rectTransform.anchorMin = Vector2.zero; b.rectTransform.anchorMax = Vector2.one; b.rectTransform.sizeDelta = Vector2.zero;
            rt.gameObject.AddComponent<HudToque>();
            RegistrarVidro(bg, b);
            return rt;
        }

        // superfícies que mudam de cor com o "alto contraste" (Configurações > Acessibilidade)
        readonly List<(Image fundo, Image borda)> vidros = new List<(Image, Image)>();
        void RegistrarVidro(Image fundo, Image borda) { vidros.Add((fundo, borda)); }
        void RepintarVidros()
        {
            foreach (var (f, b) in vidros)
            {
                if (f != null) { f.color = KxTema.Vidro; var hf = f.GetComponent<HudHoldFeedback>(); if (hf != null) hf.idleColor = KxTema.Vidro; }
                if (b != null) b.color = KxTema.Borda;
            }
        }

        static void Click(RectTransform rt, Action a)
        {
            var b = rt.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(0.9f, 0.95f, 1f);
            cols.pressedColor = new Color(0.55f, 0.75f, 1f);
            cols.selectedColor = Color.white;
            cols.fadeDuration = 0.08f;
            b.colors = cols;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(() => a());
            if (rt.GetComponent<HudToque>() == null) rt.gameObject.AddComponent<HudToque>();
        }

        // Botões que valem enquanto pressionados (multitoque): fundo acende em azul.
        static TouchButton Hold(RectTransform rt)
        {
            var touchButton = rt.gameObject.AddComponent<TouchButton>();
            var surface = rt.GetComponent<Image>();
            if (surface != null)
            {
                var feedback = rt.gameObject.AddComponent<HudHoldFeedback>();
                feedback.target = touchButton;
                feedback.surface = surface;
                feedback.idleColor = surface.color;
                feedback.pressedColor = KxTema.ComAlfa(KxTema.Azul, 0.62f);
            }
            return touchButton;
        }

        // 1920x1080 é a referência visual; Screen.safeArea evita notch/Dynamic Island/indicador de início.
        // Dentro da área segura fica a camada "KxHUD" (1920x1080 ou maior), escalada para caber inteira:
        // em iPhone comprido, iPad 4:3 ou PC os botões ficam presos aos cantos sem se sobrepor.
        RectTransform hudRoot;
        Vector2 lastSafeUnits;
        float lastHudScale = -1f;

#if UNITY_EDITOR
        /// <summary>Só no editor: tamanho da tela e área segura simulados (KxFotoHud). x = 0 usa a tela real.</summary>
        public static Vector2Int TesteTela;
        public static Rect TesteAreaSegura;
#endif

        RectTransform CreateHudSafeArea(Transform canvas)
        {
            hudSafeRoot = Rect(canvas, "KxHUD_AreaSegura", Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            hudSafeRoot.anchorMin = Vector2.zero;
            hudSafeRoot.anchorMax = Vector2.one;
            hudSafeRoot.offsetMin = Vector2.zero;
            hudSafeRoot.offsetMax = Vector2.zero;
            hudRoot = Rect(hudSafeRoot, "KxHUD", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
            hudGroup = hudRoot.gameObject.AddComponent<CanvasGroup>();
            LoadHudPrefs();
            hudGroup.alpha = hudAlpha;
            UpdateHudSafeArea(true);
            return hudRoot;
        }

        void UpdateHudSafeArea(bool force = false)
        {
            if (hudSafeRoot == null) return;
            int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
            Rect safe = Screen.safeArea;
#if UNITY_EDITOR
            // ferramentas de teste: simula a tela e a área segura de um aparelho (iPhone com notch, iPad...)
            if (TesteTela.x > 0) { width = TesteTela.x; height = TesteTela.y; safe = TesteAreaSegura; }
#endif
            if (safe.width <= 0f || safe.height <= 0f)
                safe = new Rect(0f, 0f, width, height);
            if (force || currentScreenWidth != width || currentScreenHeight != height || !safe.Equals(currentSafeArea))
            {
                currentScreenWidth = width;
                currentScreenHeight = height;
                currentSafeArea = safe;
                hudSafeRoot.anchorMin = new Vector2(safe.xMin / width, safe.yMin / height);
                hudSafeRoot.anchorMax = new Vector2(safe.xMax / width, safe.yMax / height);
                hudSafeRoot.offsetMin = Vector2.zero;
                hudSafeRoot.offsetMax = Vector2.zero;
                force = true;
            }

            // escala: o desenho de 1920x1080 cabe inteiro na área segura (vezes o tamanho escolhido pelo jogador)
            if (hudRoot == null) return;
            Vector2 size = hudSafeRoot.rect.size;
            if (size.x < 10f || size.y < 10f) return;
            float s = Mathf.Min(size.x / 1920f, size.y / 1080f) * hudUserScale;
            if (!force && size == lastSafeUnits && Mathf.Approximately(s, lastHudScale)) return;
            lastSafeUnits = size;
            lastHudScale = s;
            hudRoot.localScale = new Vector3(s, s, 1f);
            hudRoot.sizeDelta = size / s;   // continua cobrindo a área segura: os itens ficam presos nos cantos
            if (hudGroup != null && !layoutEditing) hudGroup.alpha = hudAlpha;
            PrenderItensNaTela();           // layout salvo nunca fica fora da tela depois de girar/trocar de aparelho
            AjustarMenuAreaSegura();        // menu de configurações (HudConfig.cs)
        }

        void Toast(string s)
        {
            if (toastText == null) return;
            toastText.text = s;
            toastRt.sizeDelta = new Vector2(Mathf.Clamp(toastText.preferredWidth + 64f, 220f, 900f), 56f);
            toastTimer = 2.6f;
            toastRt.SetAsLastSibling();   // por cima do menu e dos painéis
        }

        // ------------------------------------------------------------------ montagem
        void BuildNewHud(Transform canvas)
        {
            if (iconFont == null) iconFont = Resources.Load<Font>("Fonts/MaterialIcons-Regular");
            rootCanvas = canvas.GetComponentInParent<Canvas>();
            MakeNewSprites();
            var input = moto != null ? moto.input : null;
            var tl = new Vector2(0f, 1f);
            var tr = new Vector2(1f, 1f);

            // ---------- botões ao lado do minimapa (pausa / configurações / jogadores)
            float bx = MiniX + MiniSize * 0.5f + 52f;
            var pb = SquareButton(canvas, tl, new Vector2(bx, -58f), new Vector2(76f, 76f), out var pbBg);
            Ico(pb, "pausa", IcPause, 38, Vector2.zero, KxTema.Branco); Click(pb, TogglePause);
            Reg(pb, "Pausa", "Pausa"); PorEstado(pb, VisHud.Todos);
            var sb = SquareButton(canvas, tl, new Vector2(bx, -140f), new Vector2(76f, 76f), out var sbBg);
            Ico(sb, "ajustes", IcSettings, 38, Vector2.zero, KxTema.Branco);
            Click(sb, () => AbrirConfig(CatGraficos));
            Reg(sb, "Ajustes", "Configurações"); PorEstado(sb, VisHud.Todos);
            var gb = SquareButton(canvas, tl, new Vector2(bx, -222f), new Vector2(76f, 76f), out var gbBg);
            Ico(gb, "grupo", IcGroup, 40, Vector2.zero, KxTema.Branco); Click(gb, ToggleOnlinePanel);   // jogadores / sala (HudOnline.cs)
            friendsButton = gb;
            // coluna junta ao minimapa: área de toque alta só até o vizinho (sem disputar o mesmo ponto)
            foreach (var im in new[] { pbBg, sbBg, gbBg }) im.raycastPadding = new Vector4(-17f, -3f, -17f, -3f);
            Reg(gb, "Amigos", "Jogadores"); PorEstado(gb, VisHud.Todos);

            // ---------- carteira (sem o painel de viagem embaixo: distância/velocidade máxima/hora saíram da tela)
            walletRt = Rect(canvas, "Carteira", tr, new Vector2(1f, 0.5f), new Vector2(-24f, -58f), new Vector2(300f, 64f));
            var wbg = walletRt.gameObject.AddComponent<Image>(); KxTema.Fatiar(wbg, KxTema.RR, 18f); wbg.color = KxTema.Vidro; wbg.raycastTarget = false;
            var wbd = Img(walletRt, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.Borda, Image.Type.Sliced);
            KxTema.Fatiar(wbd, KxTema.RRBorda, 18f); Esticar(wbd.rectTransform);
            RegistrarVidro(wbg, wbd);
            var wIc = Img(walletRt, KxTema.RR, Vector2.zero, new Vector2(48f, 48f), KxTema.ComAlfa(KxTema.CinzaEscuro, 0.95f), Image.Type.Sliced);
            KxTema.Fatiar(wIc, KxTema.RR, 12f);
            wIc.rectTransform.anchorMin = wIc.rectTransform.anchorMax = new Vector2(0f, 0.5f); wIc.rectTransform.anchoredPosition = new Vector2(32f, 0f);
            Ico(wIc.transform, "carteira", IcWallet, 30, Vector2.zero, KxTema.Branco);
            walletText = Txt(walletRt, "", fontBold, 32, Vector2.zero, TextAnchor.MiddleLeft, KxTema.Branco, 300f);
            var wtr = walletText.rectTransform; wtr.anchorMin = wtr.anchorMax = new Vector2(0f, 0.5f); wtr.pivot = new Vector2(0f, 0.5f); wtr.anchoredPosition = new Vector2(70f, 1f);
            RefreshWallet();
            Reg(walletRt, "Carteira", "Carteira"); PorEstado(walletRt, VisHud.Todos);

            // ---------- coluna da direita: câmera / foto / local (+ buzina pilotando)
            const float colX = -64f;
            var vb = CircleButton(canvas, tr, new Vector2(colX, -160f), 84f, out _);
            Ico(vb, "video", IcVideo, 40, Vector2.zero, KxTema.Branco);
            Click(vb, () => { var cc = Camera.main != null ? Camera.main.GetComponent<ChaseCamera>() : null; if (cc != null) cc.CycleView(); });
            ChaseCamera.ViewChanged = n => Toast("Câmera: " + n);   // botão, tecla V ou menu
            Reg(vb, "Camera", "Câmera"); PorEstado(vb, VisHud.Todos);
            var fb = CircleButton(canvas, tr, new Vector2(colX, -276f), 84f, out _);
            Ico(fb, "foto", IcPhoto, 38, Vector2.zero, KxTema.Branco);
            Click(fb, () => StartCoroutine(TakePhoto()));
            Reg(fb, "Foto", "Foto"); PorEstado(fb, VisHud.Todos);
            // código do local (posição + direção): HudCodigo.cs
            BuildCodigoButton(canvas, tr, new Vector2(colX, -392f));

            // ---------- microfone (chat de voz): só no online com Vivox; à esquerda da câmera
            voiceBtn = CircleButton(canvas, tr, new Vector2(colX - 116f, -160f), 84f, out _);
            var anel = voiceBtn.Find("Anel"); if (anel != null) anel.TryGetComponent(out voiceRing);
            voiceIcon = Icon(voiceBtn, IcMic, 38, new Vector2(0f, 6f), KxTema.Branco);
            voiceLabel = Txt(voiceBtn, "VOZ", fontBold, 15, new Vector2(0f, -26f), TextAnchor.MiddleCenter, KxTema.Cinza, 96f);
            Click(voiceBtn, ToggleVoiceMute);
            Reg(voiceBtn, "Microfone", "Microfone"); PorEstado(voiceBtn, VisHud.Pilotando | VisHud.APe | VisHud.Garupa, true);
            voiceBtn.gameObject.SetActive(false);   // UpdateNewHud mostra quando há sala online com voz

            // ---------- botões de toque (só celular/tablet; no PC: teclado, mouse e controle)
            if (touch) BuildTouchControls(canvas, input);

            // ---------- aviso de interação (subir, levantar, garupa...) e aviso da garagem/oficina (HudLocais.cs)
            BuildActionHint(canvas, input);
            BuildLocalBadge(canvas, input);

            // ---------- aviso rápido
            toastRt = Rect(rootCanvas != null ? rootCanvas.transform : canvas, "Aviso", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -112f), new Vector2(520f, 56f));
            var tbg = toastRt.gameObject.AddComponent<Image>(); KxTema.Fatiar(tbg, KxTema.Pilula, 28f); tbg.color = KxTema.VidroForte; tbg.raycastTarget = false;
            toastGroup = toastRt.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.alpha = 0f;
            toastText = Txt(toastRt, "", fontBold, 26, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Branco, 880f);

            // ---------- buzina (botão no toque, tecla H no PC)
            if (moto != null)
            {
                horn = moto.gameObject.AddComponent<AudioSource>();
                horn.clip = MakeHornClip();
                horn.loop = true; horn.playOnAwake = false;
                horn.spatialBlend = 0.6f; horn.volume = 0.55f; horn.dopplerLevel = 0f;
            }
            KxTema.Mudou += RepintarVidros;
        }

        void OnDestroy() { KxTema.Mudou -= RepintarVidros; }

        /// <summary>Canvas aninhado: o que muda todo quadro não obriga o canvas inteiro do HUD a ser refeito.</summary>
        static void CamadaPropria(RectTransform rt)
        {
            if (rt.GetComponent<Canvas>() != null) return;
            rt.gameObject.AddComponent<Canvas>();
            rt.gameObject.AddComponent<GraphicRaycaster>();
        }

        static void Esticar(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        // posições (referência 1920x1080 dentro da área segura, a partir dos cantos de baixo).
        // Freio traseiro entre o acelerador e o freio dianteiro: o polegar alcança acelerador + disco + grau sem cruzar.
        static readonly Vector2 PosGrau = new Vector2(-212f, 482f), PosBuzina = new Vector2(-64f, -508f),
            PosDisco = new Vector2(-344f, 170f), PosFreio = new Vector2(-516f, 156f), PosAcelerador = new Vector2(-150f, 236f),
            PosCorrer = new Vector2(150f, 478f), PosGarupa = new Vector2(150f, 614f), PosJoystick = new Vector2(252f, 226f),
            PosDerrapar = new Vector2(-440f, 362f), PosPular = new Vector2(-214f, 236f), PosLuzes = new Vector2(252f, 474f);

        /// <summary>Joystick, pedais, grau, derrapar, buzina, luzes, correr, pular e garupa: só no celular/tablet.</summary>
        void BuildTouchControls(Transform canvas, MotoInput input)
        {
            var br = new Vector2(1f, 0f);
            var bl = new Vector2(0f, 0f);

            // ================= pilotando (direita)
            var gp = Rect(canvas, "Acelerador", br, new Vector2(0.5f, 0.5f), PosAcelerador, new Vector2(150f, 250f));
            var gbg = gp.gameObject.AddComponent<Image>(); KxTema.Fatiar(gbg, KxTema.RR, 30f); gbg.color = KxTema.Vidro;
            var gbd = Img(gp, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.Borda, Image.Type.Sliced);
            KxTema.Fatiar(gbd, KxTema.RRBorda, 30f); Esticar(gbd.rectTransform);
            RegistrarVidro(gbg, gbd);
            Pedal(gp, new Vector2(92f, 196f), 6, -8f);
            gp.gameObject.AddComponent<HudToque>().escala = 0.96f;
            if (input != null) input.gas = Hold(gp);
            Reg(gp, "Acelerador", "Acelerador"); PorEstado(gp, VisHud.Pilotando);

            var db = CircleButton(canvas, br, PosDisco, 136f, out _);
            Img(db, HudSprite("Icones/disco"), Vector2.zero, new Vector2(78f, 78f), KxTema.Branco).preserveAspect = true;
            Txt(db, "TRASEIRO", fontBold, 14, new Vector2(0f, -50f), TextAnchor.MiddleCenter, KxTema.Cinza, 120f);
            if (input != null) input.rearBrake = Hold(db);
            Reg(db, "FreioTraseiro", "Freio traseiro"); PorEstado(db, VisHud.Pilotando);

            var bp = CircleButton(canvas, br, PosFreio, 128f, out _);
            Pedal(bp, new Vector2(66f, 66f), 4, 0f);
            Txt(bp, "DIANTEIRO", fontBold, 14, new Vector2(0f, -48f), TextAnchor.MiddleCenter, KxTema.Cinza, 120f);
            if (input != null) input.brake = Hold(bp);
            Reg(bp, "Freio", "Freio dianteiro / ré"); PorEstado(bp, VisHud.Pilotando);

            var wh = CircleButton(canvas, br, PosGrau, 144f, out _);
            var whIc = Ico(wh, "grau", IcWheelie, 82, new Vector2(2f, 6f), KxTema.Branco);
            whIc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            if (input != null) input.weight = Hold(wh);
            Reg(wh, "Grau", "Grau / corpo"); PorEstado(wh, VisHud.Pilotando);

            // derrapar: segura e a roda de trás escorrega (no PC é a tecla Z, no controle a seta-esquerda)
            var dr = CircleButton(canvas, br, PosDerrapar, 104f, out _);
            Ico(dr, "rota", IcRoute, 40, new Vector2(0f, 9f), KxTema.Branco);
            Txt(dr, "DERRAPAR", fontBold, 14, new Vector2(0f, -27f), TextAnchor.MiddleCenter, KxTema.Cinza, 104f);
            if (input != null) input.drift = Hold(dr);
            Reg(dr, "Derrapar", "Derrapar"); PorEstado(dr, VisHud.Pilotando);

            // buzina na coluna da direita (abaixo do LOCAL)
            var hb = CircleButton(canvas, new Vector2(1f, 1f), PosBuzina, 84f, out _);
            var hIc = Ico(hb, "buzina", IcHorn, 42, Vector2.zero, KxTema.Branco);
            hIc.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            hornBtn = Hold(hb);
            Reg(hb, "Buzina", "Buzina"); PorEstado(hb, VisHud.Pilotando);

            // ================= esquerda: joystick (pilotando e a pé) e central de iluminação (pilotando)
            var js = Rect(canvas, "Joystick", bl, new Vector2(0.5f, 0.5f), PosJoystick, new Vector2(340f, 340f));
            var hit = js.gameObject.AddComponent<Image>(); hit.color = new Color(0f, 0f, 0f, 0f);   // área de toque (invisível)
            var baseJ = Rect(js, "Base", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));
            var jbg = Img(baseJ, KxTema.Circulo, Vector2.zero, new Vector2(300f, 300f), KxTema.ComAlfa(KxTema.Preto, 0.30f));
            var jring = Img(baseJ, KxTema.AnelFino, Vector2.zero, new Vector2(300f, 300f), KxTema.ComAlfa(KxTema.Branco, 0.32f));
            var jguia = Img(baseJ, KxTema.AnelFino, Vector2.zero, new Vector2(196f, 196f), KxTema.ComAlfa(KxTema.Branco, 0.10f));
            jbg.raycastTarget = jring.raycastTarget = jguia.raycastTarget = false;
            var dirGlow = Img(baseJ, KxTema.Brilho, Vector2.zero, new Vector2(170f, 170f), KxTema.ComAlfa(KxTema.Azul, 0f));
            foreach (var (c, p) in new[] { (IcUp, new Vector2(0f, 118f)), (IcDown, new Vector2(0f, -118f)), (IcLeft, new Vector2(-118f, 0f)), (IcRight, new Vector2(118f, 0f)) })
                Icon(baseJ, c, 40, p, KxTema.ComAlfa(KxTema.Branco, 0.55f));
            var knob = Img(baseJ, sKnob, Vector2.zero, new Vector2(118f, 118f), new Color(0.86f, 0.88f, 0.92f, 0.95f));
            Img(knob.transform, KxTema.AnelFino, Vector2.zero, new Vector2(118f, 118f), KxTema.ComAlfa(KxTema.Branco, 0.6f));
            stick = js.gameObject.AddComponent<VirtualStick>();
            stick.knob = knob.rectTransform;
            stick.baseVisual = baseJ;
            stick.brilho = dirGlow;
            stick.radius = 112f;
            if (input != null) input.stick = stick;
            CamadaPropria(js);     // a bolinha anda com o dedo
            Reg(js, "Joystick", "Joystick"); PorEstado(js, VisHud.Pilotando | VisHud.APe);

            BuildCentralLuzes(canvas);

            // ================= a pé
            var rb = CircleButton(canvas, bl, PosCorrer, 104f, out _);
            runIcon = Ico(rb, "correr", IcRun, 54, Vector2.zero, KxTema.Branco);
            if (input != null) input.runBtn = Hold(rb);
            // no celular o personagem corre sozinho; o botão alterna para andar devagar
            MotoInput.RunModeChanged = running => Toast(running ? "Correndo" : "Andando");
            Reg(rb, "Correr", "Correr / andar"); PorEstado(rb, VisHud.APe);

            var jp = CircleButton(canvas, br, PosPular, 140f, out _);
            Ico(jp, "pular", '\ue5ce', 64, new Vector2(0f, 6f), KxTema.Branco);
            Txt(jp, "PULAR", fontBold, 15, new Vector2(0f, -48f), TextAnchor.MiddleCenter, KxTema.Cinza, 120f);
            if (input != null) input.jumpBtn = Hold(jp);
            Reg(jp, "Pular", "Pular"); PorEstado(jp, VisHud.APe);

            // garupa (online): a pé perto da moto de um amigo. No PC é a tecla G (ou seta-baixo do controle)
            garupaBtn = CircleButton(canvas, bl, PosGarupa, 100f, out _);
            Ico(garupaBtn, "grupo", IcGroup, 40, new Vector2(0f, 9f), KxTema.Branco);
            Txt(garupaBtn, "GARUPA", fontBold, 15, new Vector2(0f, -27f), TextAnchor.MiddleCenter, KxTema.Cinza, 96f);
            if (input != null) input.garupa = Hold(garupaBtn);
            Reg(garupaBtn, "Garupa", "Garupa"); PorEstado(garupaBtn, VisHud.APe, true);
            garupaBtn.gameObject.SetActive(false);   // UpdateNewHud mostra quando dá para usar
        }

        /// <summary>
        /// Central de iluminação (pilotando): seta esquerda, farol, farol alto (segurar = lampejador), pisca-alerta
        /// e seta direita. Ligada ao KxMotoEletronica/MotoVisual: cada ícone mostra o estado real e as setas piscam
        /// no mesmo ciclo das lâmpadas. No PC: vírgula/ponto, J, K, Y (configurável).
        /// </summary>
        void BuildCentralLuzes(Transform canvas)
        {
            const float cel = 84f, gap = 4f, pad = 6f;
            int n = 5;
            var root = Rect(canvas, "Luzes", new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), PosLuzes, new Vector2(n * cel + (n - 1) * gap + pad * 2f, cel + pad * 2f));
            var bg = root.gameObject.AddComponent<Image>(); KxTema.Fatiar(bg, KxTema.RR, 26f); bg.color = KxTema.Vidro; bg.raycastTarget = false;
            var bd = Img(root, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.Borda, Image.Type.Sliced); KxTema.Fatiar(bd, KxTema.RRBorda, 26f); Esticar(bd.rectTransform);
            RegistrarVidro(bg, bd);
            luzFundo = new Image[n]; luzIcone = new Graphic[n];
            string[] png = { "pisca_esq", "farol_baixo", "farol_alto", null, "pisca_dir" };
            string[] nome = { "SetaEsq", "Farol", "FarolAlto", "PiscaAlerta", "SetaDir" };
            for (int i = 0; i < n; i++)
            {
                int k = i;
                float x = -root.sizeDelta.x * 0.5f + pad + cel * 0.5f + i * (cel + gap);
                var c = Rect(root, nome[i], new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(cel, cel));
                var f = c.gameObject.AddComponent<Image>(); KxTema.Fatiar(f, KxTema.RR, 20f); f.color = new Color(1f, 1f, 1f, 0f);
                f.raycastPadding = new Vector4(-gap * 0.5f, -18f, -gap * 0.5f, -18f);   // célula alta: ≥ 40 pt de toque
                luzFundo[i] = f;
                luzIcone[i] = png[i] != null ? Ico(c, png[i], '\ue0f0', 44, Vector2.zero, KxTema.IconeApagado)
                                              : Img(c, TrianguloAlerta(), Vector2.zero, new Vector2(46f, 46f), KxTema.IconeApagado);
                c.gameObject.AddComponent<HudToque>();
                switch (k)
                {
                    case 0: Click(c, () => KxMotoEletronica.Pedir(-1)); break;
                    case 1: Click(c, () => { MotoVisual.SetHeadlight(!MotoVisual.HeadlightOn); Toast(MotoVisual.HeadlightOn ? "Farol ligado" : "Farol desligado"); }); break;
                    case 2:
                        var ts = c.gameObject.AddComponent<BotaoToqueOuSegurar>();   // toque: alto/baixo · segurar: lampejador
                        ts.Toque = () => KxMotoEletronica.Pedir(3);
                        ts.Segurando = v => KxMotoEletronica.LampejoTela = v;
                        break;
                    case 3: Click(c, () => KxMotoEletronica.Pedir(2)); break;
                    case 4: Click(c, () => KxMotoEletronica.Pedir(1)); break;
                }
            }
            CamadaPropria(root);   // setas piscando
            Reg(root, "Luzes", "Central de iluminação"); PorEstado(root, VisHud.Pilotando);
        }

        /// <summary>Aviso de interação contextual. No toque é o próprio botão (ícone + texto); no PC mostra a tecla F.</summary>
        void BuildActionHint(Transform canvas, MotoInput input)
        {
            hintBadge = Rect(canvas, "Acao", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 214f), new Vector2(420f, 64f));
            var hbg = hintBadge.gameObject.AddComponent<Image>(); KxTema.Fatiar(hbg, KxTema.Pilula, 32f); hbg.color = KxTema.VidroForte;
            hbg.raycastPadding = new Vector4(0f, -24f, 0f, -24f);
            var hbd = Img(hintBadge, KxTema.PilulaBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Azul, 0.75f), Image.Type.Sliced);
            KxTema.Fatiar(hbd, KxTema.PilulaBorda, 32f); Esticar(hbd.rectTransform);
            hintKey = Rect(hintBadge, "Tecla", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(48f, 48f));
            var kbg = hintKey.gameObject.AddComponent<Image>(); kbg.sprite = KxTema.Circulo; kbg.color = KxTema.Azul; kbg.raycastTarget = false;
            hintIcon = Icon(hintKey, IcToque, 30, Vector2.zero, KxTema.Branco);
            hintKeyText = Txt(hintKey, "F", fontBold, 28, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 46f);
            hintKeyText.gameObject.SetActive(!touch);
            hintIcon.gameObject.SetActive(touch);
            hintLabel = Txt(hintBadge, "", fontBold, 26, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Branco, 900f);
            hintGroup2 = hintBadge.gameObject.AddComponent<CanvasGroup>();
            if (input != null) hintBtn = input.dismount = Hold(hintBadge);   // clicável também com o mouse
            Reg(hintBadge, "Acao", "Aviso de interação"); PorEstado(hintBadge, VisHud.Todos, true);
            hintBadge.gameObject.SetActive(false);
        }

        // pedal: arte própria (PNG) ou placa clara com frisos escuros
        void Pedal(Transform parent, Vector2 size, int bars, float angle)
        {
            var art = HudSprite(bars <= 4 ? "Icones/pedal_freio" : "Icones/pedal_acelerador");
            if (art != null)
            {
                var pi = Img(parent, art, Vector2.zero, size, Color.white);
                pi.preserveAspect = true;
                pi.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                return;
            }
            var p = Img(parent, KxTema.RR, Vector2.zero, size, new Color(0.86f, 0.87f, 0.9f), Image.Type.Sliced);
            KxTema.Fatiar(p, KxTema.RR, 10f);
            p.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            float gap = size.y / (bars + 1);
            for (int i = 0; i < bars; i++)
            {
                var b = Img(p.transform, KxTema.RR, new Vector2(0f, -size.y * 0.5f + gap * (i + 1)), new Vector2(size.x * 0.72f, gap * 0.42f), new Color(0.12f, 0.13f, 0.15f), Image.Type.Sliced);
                KxTema.Fatiar(b, KxTema.RR, 3f);
            }
        }

        // ---------- painel de pilotagem (embaixo, no centro). Universal: não mexe nos painéis 3D das motos.
        //  [ seta ◀ | farol | alerta ]  [ arco de giro · velocidade · unidade ]  [ marcha | combustível | seta ▶ ]
        const float ArcR = 150f, ArcCY = -36f, ArcA0 = 158f, ArcA1 = 22f;
        const int Segs = 26;
        void BuildSpeedo(Transform canvas)
        {
            var root = Rect(canvas, "Velocimetro", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(744f, 132f));
            painelRt = root;
            // placa central e as duas asas
            Image Placa(Vector2 c, Vector2 s, float raio, Color cor)
            {
                var im = Img(root, KxTema.RR, c, s, cor, Image.Type.Sliced); KxTema.Fatiar(im, KxTema.RR, raio);
                var b = Img(im.transform, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.ComAlfa(KxTema.Azul, 0.45f), Image.Type.Sliced);
                KxTema.Fatiar(b, KxTema.RRBorda, raio); Esticar(b.rectTransform);
                im.rectTransform.anchorMin = im.rectTransform.anchorMax = new Vector2(0.5f, 0f);
                im.rectTransform.anchoredPosition = c;
                return im;
            }
            Placa(new Vector2(0f, 66f), new Vector2(316f, 132f), 28f, KxTema.ComAlfa(KxTema.Preto, 0.78f));
            Placa(new Vector2(-268f, 42f), new Vector2(204f, 72f), 22f, KxTema.ComAlfa(KxTema.Preto, 0.62f));
            Placa(new Vector2(268f, 42f), new Vector2(204f, 72f), 22f, KxTema.ComAlfa(KxTema.Preto, 0.62f));

            // arco de segmentos (giro real do motor, escala até o corte da moto)
            speedSegs = new Image[Segs];
            var arc = Rect(root, "Arco", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < Segs; i++)
            {
                float t = i / (Segs - 1f);
                float a = Mathf.Lerp(ArcA0, ArcA1, t) * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(a) * ArcR, ArcCY + Mathf.Sin(a) * ArcR);
                var seg = Img(arc, KxTema.RR, pos, new Vector2(10f, 18f), Color.white, Image.Type.Sliced);
                KxTema.Fatiar(seg, KxTema.RR, 3f);
                seg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                speedSegs[i] = seg;
            }

            speedText = Txt(root, "0", fontBold, 60, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Branco, 220f);
            Ancorar(speedText.rectTransform, new Vector2(0f, 56f));
            unidadeText = Txt(root, "KM/H", fontSemi, 16, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Cinza, 120f);
            Ancorar(unidadeText.rectTransform, new Vector2(0f, 18f));

            // asa esquerda: seta esquerda, farol (baixo/alto) e pisca-alerta (só indicadores; os botões ficam na central)
            setaEsqIcon = Ico(root, "pisca_esq", IcLeft, 34f, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.25f)); Ancorar(setaEsqIcon.rectTransform, new Vector2(-338f, 42f));
            farolInd = Ico(root, "farol_baixo", '\ue0f0', 40f, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.25f)); Ancorar(farolInd.rectTransform, new Vector2(-276f, 42f));
            altoInd = Ico(root, "farol_alto", '\ue0f0', 40f, Vector2.zero, KxTema.Azul2); Ancorar(altoInd.rectTransform, new Vector2(-276f, 42f));
            alertaInd = Img(root, TrianguloAlerta(), Vector2.zero, new Vector2(38f, 38f), KxTema.ComAlfa(KxTema.Branco, 0.25f)); Ancorar(alertaInd.rectTransform, new Vector2(-210f, 42f));
            headlightBars = new[] { farolInd };

            // asa direita: marcha, combustível e seta direita
            var gearBox = Img(root, KxTema.RR, Vector2.zero, new Vector2(52f, 52f), KxTema.ComAlfa(KxTema.Azul, 0.16f), Image.Type.Sliced);
            KxTema.Fatiar(gearBox, KxTema.RR, 12f); Ancorar(gearBox.rectTransform, new Vector2(204f, 42f));
            var gb = Img(gearBox.transform, KxTema.RRBorda, Vector2.zero, Vector2.zero, KxTema.Azul, Image.Type.Sliced); KxTema.Fatiar(gb, KxTema.RRBorda, 12f); Esticar(gb.rectTransform);
            gearText = Txt(gearBox.transform, "N", fontBold, 36, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 60f);
            fuelIcon = Ico(root, "combustivel", IcFuel, 32f, Vector2.zero, KxTema.Branco); Ancorar(fuelIcon.rectTransform, new Vector2(256f, 42f));
            fuelBars = new Image[5];
            for (int i = 0; i < fuelBars.Length; i++)
            {
                fuelBars[i] = Img(root, KxTema.RR, Vector2.zero, new Vector2(7f, 24f), Color.white, Image.Type.Sliced);
                KxTema.Fatiar(fuelBars[i], KxTema.RR, 2f); Ancorar(fuelBars[i].rectTransform, new Vector2(280f + i * 10f, 42f));
            }
            fuelText = null;   // litros no posto (HudPosto); no painel só as barras
            setaDirIcon = Ico(root, "pisca_dir", IcRight, 34f, Vector2.zero, KxTema.ComAlfa(KxTema.Branco, 0.25f)); Ancorar(setaDirIcon.rectTransform, new Vector2(338f, 42f));

            // status (sem GRAU/RL/CAIU: pedido do jogador) — continua existindo para avisos do painel
            modeText = Txt(root, "", fontBold, 20, Vector2.zero, TextAnchor.MiddleCenter, KxTema.Ambar, 300f); Ancorar(modeText.rectTransform, new Vector2(0f, 150f));
            rpmText = null;
            leds = new Image[0];

            // modo de pilotagem (motos com eletrônica) e SEL/SET do computador de bordo da CG 160 (PC: B, I e O)
            RectTransform Pilula(string nome, Vector2 pos, float w, Action a)
            {
                var rt = Rect(root, nome, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, 36f));
                var im = rt.gameObject.AddComponent<Image>(); KxTema.Fatiar(im, KxTema.Pilula, 18f); im.color = KxTema.Vidro;
                im.raycastPadding = new Vector4(-4f, -30f, -4f, -16f);
                Click(rt, a);
                return rt;
            }
            var modo = Pilula("ModoPilotagem", new Vector2(-268f, 102f), 120f, () => KxMotoEletronica.Pedir(4));
            modoText = Txt(modo, "MODO", fontBold, 17, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 120f);
            for (int i = 0; i < 2; i++)
            {
                int k = i; var b = Pilula(k == 0 ? "PainelSel" : "PainelSet", new Vector2(236f + 66f * k, 102f), 58f, () => { });
                b.gameObject.AddComponent<BotaoSegurar>().Mudou = v => { if (k == 0) KxComputadorBordo.SelTela = v; else KxComputadorBordo.SetTela = v; };
                Txt(b, k == 0 ? "SEL" : "SET", fontBold, 17, new Vector2(0f, 1f), TextAnchor.MiddleCenter, KxTema.Branco, 58f); botoesBordo[k] = b.gameObject;
            }
            CamadaPropria(root);   // giro/velocidade mudam todo quadro: só esta camada é refeita
            Reg(root, "Velocimetro", "Painel de pilotagem"); PorEstado(root, VisHud.Pilotando);
        }

        static void Ancorar(RectTransform rt, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
        }

        // ------------------------------------------------------------------ atualização
        string ultimoAviso = null;
        void UpdateNewHud()
        {
            // aviso rápido
            if (toastGroup != null)
            {
                toastTimer -= Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Clamp01(toastTimer * 4f);
            }

            var r = Rider.Instance;
            var o = KxOnline.Instance;

            // aviso de interação: ícone conforme a ação, entra e sai com fade + leve escala
            if (hintBadge != null)
            {
                string h = r != null ? r.ActionHint : "";
                if (layoutEditing) h = "<color=#ffcc33>F</color>  TOQUE PARA SUBIR NA MOTO";
                bool show = layoutEditing || (!string.IsNullOrEmpty(h) && !MenuAberto);
                if (show && !hintBadge.gameObject.activeSelf) { hintBadge.gameObject.SetActive(true); hintAlpha = 0f; }
                hintAlpha = Mathf.MoveTowards(hintAlpha, show ? 1f : 0f, KxTema.ReduzirAnimacoes ? 1f : Time.unscaledDeltaTime / KxTema.DurMedia);
                if (hintGroup2 != null) { hintGroup2.alpha = Mathf.Min(hintAlpha, VisivelNoEstado(hintBadge)); hintGroup2.blocksRaycasts = show; }
                if (!show && hintAlpha <= 0f && hintBadge.gameObject.activeSelf) hintBadge.gameObject.SetActive(false);
                if (show && h != ultimoAviso)
                {
                    ultimoAviso = h;
                    string s = h.Replace("<size=24>", "").Replace("</size>", "");
                    const string key = "<color=#ffcc33>F</color>";
                    bool hasKey = s.StartsWith(key);
                    if (hasKey) s = s.Substring(key.Length).Trim();
                    s = s.Replace("TOQUE PARA ", "");   // o ícone de toque já diz "toque"; texto curto e claro
                    hintLabel.text = s;
                    hintKey.gameObject.SetActive(hasKey);
                    if (hintIcon is Text ti && touch)
                        ti.text = (s.Contains("GARUPA") ? IcGroup : s.Contains("MOTO") ? IcMoto : IcToque).ToString();
                    // só o ícone (descer parado, no celular): botão redondo
                    float w = hasKey && s.Length == 0 ? 64f : Mathf.Min(1100f, hintLabel.preferredWidth + (hasKey ? 104f : 56f));
                    hintBadge.sizeDelta = new Vector2(w, 64f);
                    hintLabel.rectTransform.anchoredPosition = new Vector2(hasKey ? 28f : 0f, 1f);
                }
                // pilotando fica acima do painel; a pé desce para baixo dos pés do personagem (não cobre o corpo)
                float yAlvo = Estado == EstadoHud.Pilotando ? 214f : 92f;
                var ap = hintBadge.anchoredPosition;
                if (!layoutEditing && !TemPosicaoSalva("Acao") && Mathf.Abs(ap.y - yAlvo) > 0.5f)
                    hintBadge.anchoredPosition = new Vector2(ap.x, Mathf.MoveTowards(ap.y, yAlvo, Time.unscaledDeltaTime * 900f));
                float sc = Mathf.Lerp(0.94f, 1f, hintAlpha) * (hintBtn != null && hintBtn.Pressed ? 0.96f : 1f);
                if (!layoutEditing) hintBadge.localScale = new Vector3(sc, sc, 1f) * EscalaSalva("Acao");
            }

            // buzina (botão ou tecla H), só montado
            if (horn != null)
            {
                var kb = Keyboard.current;
                bool riding = r == null || (!r.OnFoot && !r.IsPillion);
                bool on = riding && Time.timeScale > 0f && !ComandosBloqueados && ((hornBtn != null && hornBtn.Pressed) || (kb != null && kb.hKey.isPressed));
                if (on && !horn.isPlaying) horn.Play();
                else if (!on && horn.isPlaying) horn.Stop();
            }

            // correr/andar (celular): ícone apagado quando está andando
            if (runIcon != null)
            {
                var rc = Plataforma.Toque && MotoInput.WalkMode ? KxTema.ComAlfa(KxTema.Branco, 0.4f) : KxTema.Branco;
                if (runIcon.color != rc) runIcon.color = rc;
            }

            // garupa (toque): a pé perto da moto de um amigo, quando o aviso central NÃO está oferecendo a garupa
            if (garupaBtn != null)
            {
                bool avisoGarupa = r != null && r.ActionHint.Contains("GARUPA");
                bool g = layoutEditing || (o != null && o.Friends.Count > 0 && r != null && !r.IsPillion && !avisoGarupa &&
                         r.OnFoot && r.Walker != null && o.GarupaPerto(r.Walker.position, out _) != null);
                if (garupaBtn.gameObject.activeSelf != g) garupaBtn.gameObject.SetActive(g);
            }

            // microfone: só no online com voz. Azul = transmitindo (aberto), vermelho = mudo
            if (voiceBtn != null)
            {
                bool can = layoutEditing || (KxVoice.Suportado && o != null && o.PlayerCount > 0);
                if (voiceBtn.gameObject.activeSelf != can) voiceBtn.gameObject.SetActive(can);
                if (can && !layoutEditing)
                {
                    bool on = KxVoice.VozLigada;
                    bool ptt = KxVoice.PushToTalk && !Plataforma.Toque;
                    bool falando = on && (!ptt || (Keyboard.current != null && Keyboard.current[KxVoice.TeclaFalar].isPressed));
                    char ic = on ? IcMic : IcMicOff;
                    if (voiceIcon.text.Length != 1 || voiceIcon.text[0] != ic) voiceIcon.text = ic.ToString();
                    var cor = on ? (falando ? KxTema.Azul2 : KxTema.Branco) : KxTema.Vermelho;
                    if (voiceIcon.color != cor) voiceIcon.color = cor;
                    if (voiceRing != null) voiceRing.color = falando ? KxTema.ComAlfa(KxTema.Azul, 0.5f + 0.4f * Mathf.PingPong(Time.unscaledTime * 2f, 1f)) : KxTema.Borda;
                    string rot = !on ? "MUDO" : falando ? "NO AR" : "PTT";
                    if (voiceLabel.text != rot) voiceLabel.text = rot;
                }
            }

            AtualizarLuzes();
        }

        float VisivelNoEstado(RectTransform rt)
        {
            foreach (var it in itensEstado) if (it.rt == rt) return it.cg.alpha;
            return 1f;
        }

        /// <summary>Indicadores do painel e estado de cada botão da central de iluminação (dados reais da moto).</summary>
        void AtualizarLuzes()
        {
            var me = KxGame.Instance != null && KxGame.Instance.LocalMoto != null ? KxGame.Instance.LocalMoto.GetComponent<KxMotoEletronica>() : null;
            bool farol = MotoVisual.HeadlightOn, alto = me != null && (me.FarolAlto || me.Lampejo);
            bool pe = me != null && me.PiscaEsq, pd = me != null && me.PiscaDir, alerta = me != null && me.Alerta;
            int seta = me != null ? me.Seta : 0;
            Color apag = KxTema.ComAlfa(KxTema.Branco, 0.22f);
            if (setaEsqIcon != null)
            {
                setaEsqIcon.color = pe ? KxTema.Verde : apag;
                setaDirIcon.color = pd ? KxTema.Verde : apag;
                farolInd.gameObject.SetActive(!alto);
                altoInd.gameObject.SetActive(alto);
                farolInd.color = farol ? KxTema.Verde : apag;
                alertaInd.color = alerta ? (pe ? KxTema.Vermelho : KxTema.ComAlfa(KxTema.Vermelho, 0.35f)) : apag;
                bool temModo = me != null && me.ModoInfo != null;
                if (modoText.transform.parent.gameObject.activeSelf != temModo) modoText.transform.parent.gameObject.SetActive(temModo);
                if (temModo && modoText.text != me.ModoInfo.Nome) modoText.text = me.ModoInfo.Nome;
                bool temBordo = moto != null && KxComputadorBordo.Tem(moto.tipoModelo);
                foreach (var b in botoesBordo) if (b != null && b.activeSelf != temBordo) b.SetActive(temBordo);
            }
            if (luzIcone != null)
            {
                bool[] ativo = { seta == -1, farol, me != null && me.FarolAlto, alerta, seta == 1 };
                bool[] aceso = { pe && !alerta, farol, alto, alerta && pe, pd && !alerta };
                Color[] cor = { KxTema.Verde, KxTema.Verde, KxTema.Azul2, KxTema.Vermelho, KxTema.Verde };
                for (int i = 0; i < luzIcone.Length; i++)
                {
                    var ic = ativo[i] ? (aceso[i] ? cor[i] : KxTema.ComAlfa(cor[i], 0.45f)) : KxTema.IconeApagado;
                    if (luzIcone[i].color != ic) luzIcone[i].color = ic;
                    var f = ativo[i] ? KxTema.ComAlfa(cor[i], 0.16f) : new Color(1f, 1f, 1f, 0f);
                    if (luzFundo[i].color != f) luzFundo[i].color = f;
                }
            }
        }

        /// <summary>Botão de microfone do HUD: muda entre falar e mudo (o jeito de mutar no celular).</summary>
        void ToggleVoiceMute()
        {
            if (!KxVoice.Suportado) return;
            KxVoice.VozLigada = !KxVoice.VozLigada;
            Toast(KxVoice.VozLigada ? "Microfone ligado" : "Microfone mudo");
        }

        // ---------- pisca-alerta: dois triângulos, o símbolo universal (ISO 7000-0085)
        static Sprite sAlerta;
        static Sprite TrianguloAlerta()
        {
            if (sAlerta != null) return sAlerta;
            // distância até a borda de um triângulo equilátero; o vértice aponta para cima
            return sAlerta = Gen(96, (px, py) =>
            {
                float x = Mathf.Abs(px) / 96f, y = py / 96f + .10f, d = Mathf.Max(x * .866f + y * .5f, -y);   // 0 no centro, cresce para fora
                float Anel(float meio, float meia) => Mathf.Clamp01((meia - Mathf.Abs(d - meio)) * 60f);
                return new Color(1f, 1f, 1f, Mathf.Max(Anel(.265f, .030f), Anel(.130f, .026f)));
            });
        }

        /// <summary>Velocidade, giro e marcha do painel (chamado pelo Update do Hud).</summary>
        int ultimaVel = -1; string ultimaMarcha; bool ultimaMilha;
        void AtualizarPainel()
        {
            if (moto == null || speedText == null) return;
            bool mph = KxTema.Milhas;
            float spd = moto.SpeedKmh * (mph ? 0.621371f : 1f);
            int v = Mathf.Clamp(Mathf.RoundToInt(spd), 0, 999);
            if (v != ultimaVel) { ultimaVel = v; speedText.text = v.ToString(); }   // texto só muda quando o número muda
            if (mph != ultimaMilha || unidadeText.text.Length == 0) { ultimaMilha = mph; unidadeText.text = mph ? "MPH" : "KM/H"; }

            // giro real da moto, escala pelo corte de cada modelo
            float redline = Mathf.Max(1000f, moto.RedlineRpm);
            float rpmFrac = Mathf.Clamp01(moto.Rpm / redline);
            bool corte = moto.Rpm > redline * 0.96f;
            bool pisca = Time.unscaledTime % 0.16f < 0.08f;
            UpdateSpeedSegments(rpmFrac, corte && pisca);

            string g = moto.GearLabel;
            if (g != ultimaMarcha) { ultimaMarcha = g; gearText.text = g; }
            gearText.color = corte && pisca ? KxTema.Vermelho : g == "N" ? KxTema.Verde : KxTema.Branco;
            if (modeText.text.Length > 0) modeText.text = "";   // sem GRAU/RL, EMB. e CAIU! na tela (pedido do jogador)
        }

        void UpdateSpeedSegments(float rpmFrac, bool corte)
        {
            if (speedSegs == null) return;
            int n = speedSegs.Length;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                Color on = t < 0.62f ? Color.Lerp(KxTema.Azul, KxTema.Azul2, t / 0.62f)
                         : t < 0.82f ? KxTema.Branco
                         : KxTema.Vermelho;
                bool lit = t <= rpmFrac + 0.001f;
                Color c = corte ? (t >= 0.82f ? KxTema.Vermelho : KxTema.ComAlfa(on, 0.25f))
                        : lit ? on : KxTema.ComAlfa(t >= 0.82f ? KxTema.Vermelho : KxTema.Branco, 0.14f);
                if (speedSegs[i].color != c) speedSegs[i].color = c;
            }
        }

        void RefreshWallet()
        {
            if (walletText == null) return;
            walletText.text = "<color=#3DDC84>R$</color> " + Carteira.Formatado;
            if (walletRt != null) walletRt.sizeDelta = new Vector2(Mathf.Max(220f, walletText.preferredWidth + 96f), 64f);
        }

        IEnumerator TakePhoto()
        {
            string dir = Path.Combine(Application.persistentDataPath, "Fotos");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "KxMotos_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            fotografando = true;   // estado "modo fotografia": HUD escondido só durante a captura
            if (rootCanvas != null) rootCanvas.enabled = false;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(file);
            yield return null;
            yield return null;
            if (rootCanvas != null) rootCanvas.enabled = true;
            fotografando = false;
            Toast("Foto salva");
            Debug.Log("[KxMotos] Foto salva em " + file);
        }
        bool fotografando;

        // buzina de moto: dois tons (≈415 e 500 Hz) com saturação, em ciclo sem estalo
        static AudioClip MakeHornClip()
        {
            const int rate = 44100;
            int n = rate / 5;   // 0,2 s: 83 ciclos de 415 Hz e 100 de 500 Hz
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float s = Mathf.Sin(2f * Mathf.PI * 415f * t) + 0.8f * Mathf.Sin(2f * Mathf.PI * 500f * t)
                        + 0.25f * Mathf.Sin(2f * Mathf.PI * 830f * t);
                data[i] = (float)Math.Tanh(s * 2.2f) * 0.32f;
            }
            var clip = AudioClip.Create("Buzina", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }

    /// <summary>Acende o fundo de um botão enquanto o jogador segura o toque.</summary>
    public sealed class HudHoldFeedback : MonoBehaviour
    {
        public TouchButton target;
        public Image surface;
        public Color idleColor, pressedColor;
        float amount;

        void Update()
        {
            if (target == null || surface == null) return;
            float desired = target.Pressed ? 1f : 0f;
            if (Mathf.Approximately(amount, desired)) return;
            amount = Mathf.MoveTowards(amount, desired, Time.unscaledDeltaTime * 12f);
            surface.color = Color.Lerp(idleColor, pressedColor, amount);
        }

        void OnDisable()
        {
            if (surface != null) surface.color = idleColor;
            amount = 0f;
        }
    }

    /// <summary>Dinheiro do jogador (salvo).</summary>
    public static class Carteira
    {
        const string Key = "kx_carteira";
        public static double Saldo
        {
            get => PlayerPrefs.HasKey(Key) ? double.Parse(PlayerPrefs.GetString(Key), System.Globalization.CultureInfo.InvariantCulture) : 12450.0;
            set { PlayerPrefs.SetString(Key, value.ToString(System.Globalization.CultureInfo.InvariantCulture)); PlayerPrefs.Save(); }
        }

        /// <summary>Ex.: 12.450,00 (formato brasileiro).</summary>
        public static string Formatado
        {
            get
            {
                string s = Saldo.ToString("N2", System.Globalization.CultureInfo.InvariantCulture);   // 12,450.00
                return s.Replace(",", "#").Replace(".", ",").Replace("#", ".");
            }
        }
    }

    /// <summary>Botão que vale enquanto está apertado (lampejador, SEL/SET do painel).</summary>
    public class BotaoSegurar : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<bool> Mudou;
        bool apertado;
        public void OnPointerDown(PointerEventData e) { apertado = true; Mudou?.Invoke(true); }
        public void OnPointerUp(PointerEventData e) { apertado = false; Mudou?.Invoke(false); }
        public void Soltar() { if (apertado) { apertado = false; Mudou?.Invoke(false); } }
        void OnDisable() => Soltar();
    }

    /// <summary>Toque curto chama Toque; segurado por mais de 0,3 s vira Segurando(true) até soltar (farol alto/lampejador).</summary>
    public class BotaoToqueOuSegurar : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action Toque;
        public Action<bool> Segurando;
        const float Limite = 0.3f;
        float inicio = -1f; bool segurando;
        public void OnPointerDown(PointerEventData e) { inicio = Time.unscaledTime; }
        public void OnPointerUp(PointerEventData e)
        {
            if (inicio < 0f) return;
            if (segurando) { segurando = false; Segurando?.Invoke(false); }
            else Toque?.Invoke();
            inicio = -1f;
        }
        void Update()
        {
            if (inicio >= 0f && !segurando && Time.unscaledTime - inicio > Limite) { segurando = true; Segurando?.Invoke(true); }
        }
        void OnDisable() { if (segurando) Segurando?.Invoke(false); segurando = false; inicio = -1f; }
    }

    /// <summary>
    /// Joystick na tela (mouse ou dedo). Value: -1..1 em x e y. Segue só o primeiro dedo que tocou nele
    /// (outros dedos podem acelerar/frear ao mesmo tempo). Zona morta, sensibilidade e modo dinâmico
    /// (a base aparece onde o dedo encostou) vêm das Configurações > Controles.
    /// </summary>
    public class VirtualStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform knob, baseVisual;
        public Image brilho;
        public float radius = 110f;
        public static float ZonaMorta = 0.12f, Sensibilidade = 1f;
        public static bool Dinamico;
        public Vector2 Value { get; private set; }
        RectTransform rt;
        Camera uiCam;
        int dedo = int.MinValue;
        Vector2 origem;

        void Awake() { rt = (RectTransform)transform; }

        public void OnPointerDown(PointerEventData e)
        {
            if (dedo != int.MinValue) return;
            dedo = e.pointerId; uiCam = e.pressEventCamera;
            origem = Vector2.zero;
            if (Dinamico && RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, uiCam, out var l))
            {
                var meia = rt.rect.size * 0.5f - Vector2.one * radius * 0.55f;
                origem = new Vector2(Mathf.Clamp(l.x, -meia.x, meia.x), Mathf.Clamp(l.y, -meia.y, meia.y));
                if (baseVisual != null) baseVisual.anchoredPosition = origem;
            }
            Move(e.position);
        }
        public void OnDrag(PointerEventData e) { if (e.pointerId == dedo) Move(e.position); }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == dedo) Soltar(); }
        /// <summary>Volta ao centro e esquece o dedo (troca de estado do HUD, menu, app em segundo plano).</summary>
        public void Soltar() { dedo = int.MinValue; Value = Vector2.zero; }
        void OnDisable() { Soltar(); if (knob != null) knob.anchoredPosition = Vector2.zero; if (baseVisual != null) baseVisual.anchoredPosition = Vector2.zero; }

        void Update()
        {
            if (dedo != int.MinValue) return;
            // retorno suave ao centro (só visual: o valor já é zero ao soltar)
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f);
            if (knob != null && knob.anchoredPosition.sqrMagnitude > 0.01f) knob.anchoredPosition = Vector2.Lerp(knob.anchoredPosition, Vector2.zero, k);
            if (baseVisual != null && baseVisual.anchoredPosition.sqrMagnitude > 0.01f) baseVisual.anchoredPosition = Vector2.Lerp(baseVisual.anchoredPosition, Vector2.zero, k);
            if (brilho != null && brilho.color.a > 0.001f) brilho.color = new Color(brilho.color.r, brilho.color.g, brilho.color.b, Mathf.Lerp(brilho.color.a, 0f, k));
        }

        void Move(Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, uiCam, out Vector2 local)) return;
            Vector2 v = Vector2.ClampMagnitude(local - origem, radius);
            if (knob != null) knob.anchoredPosition = v;
            Vector2 n = v / radius;
            float m = n.magnitude;
            float dz = Mathf.Clamp(ZonaMorta, 0f, 0.5f);
            if (m < dz) { Value = Vector2.zero; }
            else
            {
                float k = Mathf.Pow(Mathf.Clamp01((m - dz) / (1f - dz)), 1f / Mathf.Clamp(Sensibilidade, 0.4f, 2.5f));
                Value = n / m * k;
            }
            if (brilho != null)
            {
                brilho.rectTransform.anchoredPosition = v * 0.6f;
                brilho.color = new Color(brilho.color.r, brilho.color.g, brilho.color.b, 0.35f * Value.magnitude);
            }
        }
    }
}
