using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// HUD estilo jogo de celular: minimapa redondo, botões de pausa/ajustes/amigos, carteira,
    /// painel de viagem, câmera/foto e velocímetro compacto (PC e iPhone, clicáveis com mouse ou dedo).
    /// Só no toque (iPhone/iPad, ver Plataforma.Toque): joystick, correr, garupa, grau, buzina, freios e acelerador.
    /// No PC esses botões não são criados: teclado, mouse e controle fazem tudo (lista na pausa).
    /// Ícones: Material Icons (Google, Apache 2.0) em Resources/Fonts.
    /// </summary>
    public partial class Hud
    {
        // ícones (Material Icons)
        const char IcPause = '', IcSettings = '', IcGroup = '', IcVideo = '', IcPhoto = '',
            IcRun = '', IcWheelie = '', IcHorn = '', IcDisc = '', IcWallet = '', IcAdd = '',
            IcRoute = '', IcSpeed = '', IcClock = '', IcFuel = '',
            IcUp = '', IcDown = '', IcLeft = '', IcRight = '';
        static readonly Color DarkPanel = new Color(0.03f, 0.045f, 0.07f, 0.42f);   // translúcido (vidro escuro)
        static readonly Color Money = new Color(0.25f, 0.95f, 0.35f);

        Font iconFont;
        Image[] speedSegs;
        Text walletText, toastText;
        CanvasGroup toastGroup;
        float toastTimer;
        RectTransform hintBadge, hintKey;
        Text hintLabel;
        Graphic[] headlightBars;
        Graphic runIcon;
        VirtualStick stick;
        TouchButton hornBtn;
        RectTransform garupaBtn;        // toque: aparece só no online, a pé perto de amigos (ou já de garupa)
        RectTransform voiceBtn;         // toque/clique: liga/desliga o seu microfone (só no online, com Vivox)
        Graphic voiceIcon;
        Text voiceLabel;
        AudioSource horn;
        Canvas rootCanvas;
        RectTransform hudSafeRoot;
        Rect currentSafeArea = new Rect(-1f, -1f, -1f, -1f);
        int currentScreenWidth = -1, currentScreenHeight = -1;
        static Sprite sRing, sTrap, sKnob, sBorder9, sDisc;
        // arte do HUD desenhada em SVG e convertida para PNG (Resources/HUD)
        static Sprite sGlass, sPanel, sGear, sSeg;
        static readonly Dictionary<string, Sprite> hudSprites = new Dictionary<string, Sprite>();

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

        /// <summary>Ícone em SVG (convertido em PNG); se faltar o arquivo, usa a fonte de ícones.</summary>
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
            return t;
        }

        static void MakeNewSprites()
        {
            if (sRing != null) return;
            sGlass = HudSprite("botao_vidro"); sPanel = HudSprite("painel_velocimetro");
            sGear = HudSprite("caixa_marcha"); sSeg = HudSprite("segmento");
            sBorder9 = Gen(256, (x, y) =>
            {
                float qx = Mathf.Abs(x) - (128f - 34f), qy = Mathf.Abs(y) - (128f - 34f);
                float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - 34f;
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 5.5f));
            }, new Vector4(48, 48, 48, 48));
            sRing = Gen(256, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                return new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min(r - 117f, 127f - r) + 0.5f));
            });
            sKnob = Gen(128, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y) / 64f;
                float shade = Mathf.Lerp(1f, 0.72f, Mathf.Clamp01((r + y / 64f * 0.6f)));
                return new Color(shade, shade, shade, Mathf.Clamp01((1f - r) * 64f));
            });
            // freio a disco: disco com furos de ventilação, cubo com parafusos e pinça
            sDisc = Gen(256, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                float ang = Mathf.Atan2(y, x);
                float a = Mathf.Clamp01(Mathf.Min(r - 52f, 112f - r) + 0.5f);          // pista do disco
                for (int i = 0; i < 14; i++)
                {
                    float t = i / 14f * Mathf.PI * 2f;
                    float hx = x - Mathf.Cos(t) * 84f, hy = y - Mathf.Sin(t) * 84f;
                    a *= Mathf.Clamp01(Mathf.Sqrt(hx * hx + hy * hy) - 7f + 0.5f);    // furos
                }
                float hub = Mathf.Clamp01(Mathf.Min(r - 13f, 42f - r) + 0.5f);         // cubo
                for (int i = 0; i < 5; i++)
                {
                    float t = i / 5f * Mathf.PI * 2f + 0.3f;
                    float hx = x - Mathf.Cos(t) * 27f, hy = y - Mathf.Sin(t) * 27f;
                    hub *= Mathf.Clamp01(Mathf.Sqrt(hx * hx + hy * hy) - 6f + 0.5f);   // parafusos
                }
                // pinça (em cima, à direita), por fora do disco
                float deg = Mathf.Repeat(ang * Mathf.Rad2Deg, 360f);
                float cal = (deg > 28f && deg < 78f) ? Mathf.Clamp01(Mathf.Min(r - 92f, 127f - r) + 0.5f) : 0f;
                float gap = (deg > 28f && deg < 78f) ? Mathf.Clamp01(Mathf.Abs(r - 112f) - 3f) : 1f;
                return new Color(1, 1, 1, Mathf.Max(Mathf.Max(a * gap, hub), cal));
            });
        }

        static Sprite GenRect(int w, int h, Func<float, float, Color> f)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = f(x + 0.5f - w / 2f, y + 0.5f);
            t.SetPixels(px); t.Apply(false);
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        }

        // painel do velocímetro: trapézio em 3 partes (farol | velocidade | combustível) com contorno azul fino
        static Sprite MakeTrap()
        {
            const int W = 720, H = 100;
            return GenRect(W, H, (x, y) =>
            {
                float k = y / H;
                float half = Mathf.Lerp(358f, 300f, k);
                float side = half - Mathf.Abs(x);
                if (side < -6f) return Color.clear;
                float bottom = y, top = H - y;
                float edge = Mathf.Min(side, bottom);
                // divisórias inclinadas entre as 3 partes
                float divX = Mathf.Lerp(190f, 150f, k);
                float div = Mathf.Abs(Mathf.Abs(x) - divX);
                bool center = Mathf.Abs(x) < divX;
                var bg = center ? new Color(0.02f, 0.035f, 0.07f, 0.86f) : new Color(0.04f, 0.06f, 0.1f, 0.72f);
                if (side < 0f || top < 0f) bg.a = 0f;
                var blue = new Color(0.18f, 0.55f, 1f, 1f);
                float line = Mathf.Clamp01(2.2f - Mathf.Abs(edge - 1.2f));
                float glow = Mathf.Clamp01(1f - Mathf.Abs(edge) / 7f) * 0.5f;
                float divLine = Mathf.Clamp01(1.6f - div) * 0.6f * (top > 2f ? 1f : 0f);
                var c = bg;
                c = Color.Lerp(c, new Color(blue.r, blue.g, blue.b, Mathf.Max(c.a, glow)), glow);
                c = Color.Lerp(c, blue, Mathf.Max(line, divLine));
                if (side < 0f) c.a = glow * Mathf.Clamp01(1f + side / 6f);
                return c;
            });
        }

        RectTransform CircleButton(Transform parent, Vector2 anchor, Vector2 pos, float d, out Image bg)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(d, d));
            bg = rt.gameObject.AddComponent<Image>();
            if (sGlass != null) { bg.sprite = sGlass; bg.color = Color.white; return rt; }   // vidro translúcido com borda clara
            bg.sprite = sCircle; bg.color = DarkPanel;
            var ring = Img(rt, sRing, Vector2.zero, new Vector2(d, d), new Color(1f, 1f, 1f, 0.55f));
            ring.raycastTarget = false;
            return rt;
        }

        RectTransform SquareButton(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, out Image bg)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, size);
            bg = rt.gameObject.AddComponent<Image>();
            Sliced(bg, 0.45f); bg.color = DarkPanel;
            var b = Img(rt, sBorder9, Vector2.zero, size, new Color(1f, 1f, 1f, 0.42f), Image.Type.Sliced);
            b.pixelsPerUnitMultiplier = 1f / 0.45f;
            return rt;
        }

        static void Click(RectTransform rt, Action a)
        {
            var b = rt.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color(0.8f, 0.9f, 1f);
            cols.pressedColor = new Color(0.45f, 0.7f, 1f);
            cols.selectedColor = Color.white;
            b.colors = cols;
            b.onClick.AddListener(() => a());
        }

        // Feedback sutil nos botões que precisam ficar pressionados (multitoque).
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
                feedback.pressedColor = surface.color == Color.white ? new Color(0.5f, 0.75f, 1f, 1f)
                    : new Color(0.14f, 0.26f, 0.4f, Mathf.Min(0.95f, surface.color.a + 0.18f));
            }
            return touchButton;
        }

        // 1920x1080 é a referência visual; Screen.safeArea evita notch/Dynamic Island.
        // Dentro da área segura fica a camada "KxHUD" (1920x1080 ou maior), escalada para caber inteira:
        // em iPhone comprido, iPad 4:3 ou PC os botões ficam nos cantos sem se sobrepor.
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
            if (hudGroup != null) hudGroup.alpha = hudAlpha;
        }

        void Toast(string s)
        {
            if (toastText == null) return;
            toastText.text = s;
            toastTimer = 2.6f;
        }

        // ------------------------------------------------------------------ montagem
        void BuildNewHud(Transform canvas)
        {
            if (iconFont == null) iconFont = Resources.Load<Font>("Fonts/MaterialIcons-Regular");
            rootCanvas = canvas.GetComponentInParent<Canvas>();
            MakeNewSprites();
            var input = moto != null ? moto.input : null;

            // ---------- botões do topo (pausa / ajustes / amigos)
            var tl = new Vector2(0f, 1f);
            var pb = SquareButton(canvas, tl, new Vector2(339f, -63f), new Vector2(86f, 64f), out _);
            Ico(pb, "pausa", IcPause, 40, Vector2.zero, Color.white); Click(pb, TogglePause);
            Reg(pb, "Pausa", "Pausa");
            var sb = SquareButton(canvas, tl, new Vector2(339f, -140f), new Vector2(86f, 64f), out _);
            Ico(sb, "ajustes", IcSettings, 40, Vector2.zero, Color.white);
            Click(sb, () => { if (!pausePanel.activeSelf) TogglePause(); OpenGraphics(); });
            Reg(sb, "Ajustes", "Ajustes");
            var gb = SquareButton(canvas, tl, new Vector2(339f, -218f), new Vector2(86f, 64f), out _);
            Ico(gb, "grupo", IcGroup, 42, Vector2.zero, Color.white); Click(gb, ToggleOnlinePanel);   // modo online (HudOnline.cs)
            friendsButton = gb;
            Reg(gb, "Amigos", "Amigos");

            // ---------- carteira
            var tr = new Vector2(1f, 1f);
            var wal = Rect(canvas, "Carteira", tr, new Vector2(1f, 0.5f), new Vector2(-20f, -59f), new Vector2(380f, 62f));
            var wbg = wal.gameObject.AddComponent<Image>(); Sliced(wbg, 0.45f); wbg.color = DarkPanel; wbg.raycastTarget = false;
            var wbd = Img(wal, sBorder9, Vector2.zero, new Vector2(380f, 62f), new Color(Accent.r, Accent.g, Accent.b, 0.9f), Image.Type.Sliced);
            wbd.pixelsPerUnitMultiplier = 1f / 0.45f;
            var wIc = Img(wal, sRound, new Vector2(-142f, 0f), new Vector2(66f, 50f), new Color(1f, 1f, 1f, 0.12f), Image.Type.Sliced);
            wIc.pixelsPerUnitMultiplier = 1f / 0.35f;
            Ico(wIc.transform, "carteira", IcWallet, 34, Vector2.zero, Color.white);
            walletText = Txt(wal, "", fontBold, 32, new Vector2(10f, 1f), TextAnchor.MiddleCenter, Color.white, 220f);
            var plus = Rect(wal, "Mais", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(58f, 54f));
            var pbg = plus.gameObject.AddComponent<Image>(); Sliced(pbg, 0.35f); pbg.color = new Color(0.1f, 0.55f, 1f);
            Ico(plus, "mais", IcAdd, 38, Vector2.zero, Color.white);
            Click(plus, () => Toast("Loja: em breve"));
            RefreshWallet();
            Reg(wal, "Carteira", "Carteira");

            // ---------- câmera / foto
            var vb = CircleButton(canvas, tr, new Vector2(-73f, -354f), 84f, out _);
            Ico(vb, "video", IcVideo, 42, Vector2.zero, Color.white);
            Click(vb, () => { var cc = Camera.main != null ? Camera.main.GetComponent<ChaseCamera>() : null; if (cc != null) cc.CycleView(); });
            ChaseCamera.ViewChanged = n => Toast("Câmera: " + n);   // botão ou tecla V
            Reg(vb, "Camera", "Câmera");
            // código do local (posição + direção) logo abaixo da câmera: HudCodigo.cs
            BuildCodigoButton(canvas, tr, new Vector2(-73f, -448f));
            var fb = CircleButton(canvas, tr, new Vector2(-73f, -542f), 84f, out _);
            Ico(fb, "foto", IcPhoto, 40, Vector2.zero, Color.white);
            Click(fb, () => StartCoroutine(TakePhoto()));
            Reg(fb, "Foto", "Foto");

            // ---------- microfone (chat de voz): aparece só no online, quando a voz está disponível (Vivox)
            // fica à esquerda do botão LOCAL (mais abaixo na coluna bateria no botão de grau do celular)
            voiceBtn = CircleButton(canvas, tr, new Vector2(-167f, -448f), 84f, out _);
            voiceIcon = Ico(voiceBtn, "microfone", '', 42, new Vector2(0f, 7f), Color.white);
            voiceLabel = Txt(voiceBtn, "VOZ", fontBold, 16, new Vector2(0f, -27f), TextAnchor.MiddleCenter, Color.white, 96f);
            Click(voiceBtn, ToggleVoiceMute);
            Reg(voiceBtn, "Microfone", "Microfone");
            voiceBtn.gameObject.SetActive(false);   // UpdateNewHud mostra quando há sala online com voz

            // ---------- botões de toque (só celular/tablet; no PC: teclado, mouse e controle)
            if (touch) BuildTouchControls(canvas, input);

            // ---------- aviso de ação (F) clicável
            BuildActionHint(canvas, input);
            // ---------- aviso da garagem / oficina (T no PC, toque no iPhone): HudLocais.cs
            BuildLocalBadge(canvas, input);

            // ---------- aviso rápido
            var tb = Rect(canvas, "Aviso", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, 56f));
            var tbg = tb.gameObject.AddComponent<Image>(); Sliced(tbg, 0.45f); tbg.color = DarkPanel; tbg.raycastTarget = false;
            toastGroup = tb.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false; toastGroup.alpha = 0f;
            toastText = Txt(tb, "", fontBold, 28, Vector2.zero, TextAnchor.MiddleCenter, Color.white, 500f);

            // ---------- buzina (botão no toque, tecla H no PC)
            if (moto != null)
            {
                horn = moto.gameObject.AddComponent<AudioSource>();
                horn.clip = MakeHornClip();
                horn.loop = true; horn.playOnAwake = false;
                horn.spatialBlend = 0.6f; horn.volume = 0.55f; horn.dopplerLevel = 0f;
            }
        }

        // posições dos botões de toque (referência 1920x1080, a partir dos cantos de baixo)
        // grau um pouco mais para dentro e para baixo: não encosta no botão Foto da coluna da direita
        static readonly Vector2 PosGrau = new Vector2(-198f, 462f), PosBuzina = new Vector2(-344f, 389f),
            PosDisco = new Vector2(-534f, 177f), PosFreio = new Vector2(-344f, 177f), PosAcelerador = new Vector2(-152f, 225f),
            PosCorrer = new Vector2(147f, 518f), PosGarupa = new Vector2(147f, 668f), PosJoystick = new Vector2(247f, 228f),
            PosDerrapar = new Vector2(-524f, 382f);

        /// <summary>Joystick, pedais, grau, buzina, correr e garupa: só no celular/tablet.</summary>
        void BuildTouchControls(Transform canvas, MotoInput input)
        {
            // ---------- controles da direita (de baixo para cima)
            var br = new Vector2(1f, 0f);
            var wh = CircleButton(canvas, br, PosGrau, 140f, out _);
            var whIc = Ico(wh, "grau", IcWheelie, 80, new Vector2(2f, 6f), Color.white);
            whIc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 38f);
            if (input != null) input.weight = Hold(wh);
            Reg(wh, "Grau", "Grau");

            var hb = CircleButton(canvas, br, PosBuzina, 108f, out _);
            var hIc = Ico(hb, "buzina", IcHorn, 54, Vector2.zero, Color.white);
            hIc.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            hornBtn = Hold(hb);
            Reg(hb, "Buzina", "Buzina");

            var db = CircleButton(canvas, br, PosDisco, 122f, out _);
            Img(db, HudSprite("Icones/disco") ?? sDisc, Vector2.zero, new Vector2(80f, 80f), Color.white).preserveAspect = true;
            if (input != null) input.rearBrake = Hold(db);
            Reg(db, "FreioTraseiro", "Freio traseiro");

            // derrapar: segura e a roda de trás escorrega (no PC é a tecla Z, no controle a seta-esquerda)
            var dr = CircleButton(canvas, br, PosDerrapar, 116f, out _);
            Ico(dr, "rota", IcRoute, 46, new Vector2(0f, 10f), Color.white);
            Txt(dr, "DERRAPAR", fontBold, 17, new Vector2(0f, -30f), TextAnchor.MiddleCenter, Color.white, 112f);
            if (input != null) input.drift = Hold(dr);
            Reg(dr, "Derrapar", "Derrapar");

            var bp = CircleButton(canvas, br, PosFreio, 154f, out _);
            Pedal(bp, new Vector2(92f, 72f), 4, 0f);
            if (input != null) input.brake = Hold(bp);
            Reg(bp, "Freio", "Freio");

            var gp = Rect(canvas, "Acelerador", br, new Vector2(0.5f, 0.5f), PosAcelerador, new Vector2(160f, 250f));
            var gbg = gp.gameObject.AddComponent<Image>(); Sliced(gbg, 1f); gbg.color = DarkPanel;
            var gbd = Img(gp, sBorder9, Vector2.zero, new Vector2(160f, 250f), new Color(1f, 1f, 1f, 0.6f), Image.Type.Sliced);
            gbd.pixelsPerUnitMultiplier = 1f;
            Pedal(gp, new Vector2(84f, 186f), 6, -10f);
            if (input != null) input.gas = Hold(gp);
            Reg(gp, "Acelerador", "Acelerador");

            // ---------- esquerda: correr + joystick
            var bl = new Vector2(0f, 0f);
            var rb = CircleButton(canvas, bl, PosCorrer, 115f, out _);
            runIcon = Ico(rb, "correr", IcRun, 64, Vector2.zero, Color.white);
            if (input != null) input.runBtn = Hold(rb);
            // no celular o personagem corre sozinho; o botão alterna para andar devagar
            MotoInput.RunModeChanged = running => Toast(running ? "Correndo" : "Andando");
            Reg(rb, "Correr", "Correr / andar");

            var js = Rect(canvas, "Joystick", bl, new Vector2(0.5f, 0.5f), PosJoystick, new Vector2(333f, 333f));
            var jbg = js.gameObject.AddComponent<Image>(); jbg.sprite = sCircle; jbg.color = new Color(0.03f, 0.045f, 0.07f, 0.22f);
            Img(js, sRing, Vector2.zero, new Vector2(333f, 333f), new Color(1f, 1f, 1f, 0.5f)).raycastTarget = false;
            Ico(js, "seta_cima", IcUp, 54, new Vector2(0f, 122f), new Color(1f, 1f, 1f, 0.85f));
            Ico(js, "seta_baixo", IcDown, 54, new Vector2(0f, -122f), new Color(1f, 1f, 1f, 0.85f));
            Ico(js, "seta_esq", IcLeft, 54, new Vector2(-122f, 0f), new Color(1f, 1f, 1f, 0.85f));
            Ico(js, "seta_dir", IcRight, 54, new Vector2(122f, 0f), new Color(1f, 1f, 1f, 0.85f));
            var knob = Img(js, sKnob, Vector2.zero, new Vector2(124f, 124f), new Color(0.82f, 0.84f, 0.88f, 0.95f));
            stick = js.gameObject.AddComponent<VirtualStick>();
            stick.knob = knob.rectTransform;
            stick.radius = 110f;
            if (input != null) input.stick = stick;
            Reg(js, "Joystick", "Joystick");

            // ---------- garupa (online): acima do correr. No PC é a tecla G (ou seta-baixo do controle)
            garupaBtn = CircleButton(canvas, bl, PosGarupa, 100f, out _);
            Ico(garupaBtn, "grupo", IcGroup, 44, new Vector2(0f, 9f), Color.white);
            Txt(garupaBtn, "GARUPA", fontBold, 17, new Vector2(0f, -27f), TextAnchor.MiddleCenter, Color.white, 96f);
            if (input != null) input.garupa = Hold(garupaBtn);
            Reg(garupaBtn, "Garupa", "Garupa");
            garupaBtn.gameObject.SetActive(false);   // UpdateNewHud mostra quando dá para usar
        }

        /// <summary>Aviso de ação ("descer da moto", "levantar a moto"...). No toque é um botão; no PC mostra a tecla F.</summary>
        void BuildActionHint(Transform canvas, MotoInput input)
        {
            // Centro em Y = 230, alinhado ao exemplo (não sobre o piloto).
            hintBadge = Rect(canvas, "Acao", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), new Vector2(360f, 58f));
            var hbg = hintBadge.gameObject.AddComponent<Image>(); Sliced(hbg, 0.45f); hbg.color = DarkPanel;
            var hbd = Img(hintBadge, sBorder9, Vector2.zero, new Vector2(360f, 58f), new Color(1f, 1f, 1f, 0.18f), Image.Type.Sliced);
            hbd.pixelsPerUnitMultiplier = 1f / 0.45f;
            hbd.rectTransform.anchorMin = Vector2.zero; hbd.rectTransform.anchorMax = Vector2.one; hbd.rectTransform.sizeDelta = Vector2.zero;
            hintKey = Rect(hintBadge, "Tecla", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(46f, 46f));
            var kbg = hintKey.gameObject.AddComponent<Image>(); Sliced(kbg, 0.3f); kbg.color = new Color(0.03f, 0.08f, 0.18f, 0.95f); kbg.raycastTarget = false;
            var kbd = Img(hintKey, sBorder9, Vector2.zero, new Vector2(46f, 46f), new Color(0.2f, 0.55f, 1f), Image.Type.Sliced);
            kbd.pixelsPerUnitMultiplier = 1f / 0.3f;
            if (touch) Ico(hintKey, "toque", '\ue913', 34, Vector2.zero, Color.white);   // ícone de toque (a tecla F também funciona)
            else Txt(hintKey, "F", fontBold, 30, new Vector2(0f, 1f), TextAnchor.MiddleCenter, new Color(1f, 0.8f, 0.2f), 46f);   // PC: mostra a tecla
            hintLabel = Txt(hintBadge, "", fontBold, 30, Vector2.zero, TextAnchor.MiddleCenter, Color.white, 600f);
            if (input != null) input.dismount = Hold(hintBadge);   // clicável também com o mouse
            Reg(hintBadge, "Acao", "Aviso de ação");
            hintBadge.gameObject.SetActive(false);
        }

        // pedal: placa clara com frisos escuros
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
            var p = Img(parent, sRound, Vector2.zero, size, new Color(0.86f, 0.87f, 0.9f), Image.Type.Sliced);
            p.pixelsPerUnitMultiplier = 1f / 0.3f;
            p.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
            p.rectTransform.localScale = new Vector3(1f, 1f, 1f);
            float gap = size.y / (bars + 1);
            for (int i = 0; i < bars; i++)
            {
                var b = Img(p.transform, sRound, new Vector2(0f, -size.y * 0.5f + gap * (i + 1)), new Vector2(size.x * 0.72f, gap * 0.42f), new Color(0.12f, 0.13f, 0.15f), Image.Type.Sliced);
                b.pixelsPerUnitMultiplier = 1f / 0.12f;
            }
        }

        // ---------- velocímetro (embaixo, no centro), no estilo da referência:
        // duas cápsulas inclinadas com contorno azul (farol | combustível), arco de segmentos
        // azul → cinza → vermelho por cima da velocidade e marcha numa caixa azul.
        const float ArcR = 216f, ArcCY = -121f, ArcA0 = 137f, ArcA1 = 43f;
        void BuildSpeedo(Transform canvas)
        {
            var root = Rect(canvas, "Velocimetro", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(780f, 0f));   // altura 0: posições contadas a partir de baixo
            if (sPanel != null)
                Img(root, sPanel, new Vector2(0f, 50f), new Vector2(780f, 124f), Color.white);
            else
            {
                if (sTrap == null) sTrap = MakeTrap();
                var trap = Img(root, sTrap, Vector2.zero, new Vector2(720f, 100f), Color.white);
                trap.rectTransform.pivot = new Vector2(0.5f, 0f);
                trap.rectTransform.anchoredPosition = Vector2.zero;
            }

            // arco de segmentos (giro do motor)
            const int N = 22;
            speedSegs = new Image[N];
            var arc = Rect(root, "Arco", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            for (int i = 0; i < N; i++)
            {
                float t = i / (N - 1f);
                float a = Mathf.Lerp(ArcA0, ArcA1, t) * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(a) * ArcR, ArcCY + Mathf.Sin(a) * ArcR);
                Image seg;
                if (sSeg != null) seg = Img(arc, sSeg, pos, new Vector2(16f, 19f), Color.white);
                else
                {
                    seg = Img(arc, sRound, pos, new Vector2(13f, 17f), Color.white, Image.Type.Sliced);
                    seg.pixelsPerUnitMultiplier = 1f / 0.08f;
                }
                seg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg - 90f);
                speedSegs[i] = seg;
            }

            speedText = Txt(root, "000", fontBold, 62, new Vector2(-17f, 48f), TextAnchor.MiddleCenter, Color.white, 220f);
            Txt(root, "KM/H", fontSemi, 17, new Vector2(-17f, 10f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.85f), 120f);

            // marcha numa caixa com contorno azul
            Transform gearParent;
            if (sGear != null) gearParent = Img(root, sGear, new Vector2(85f, 30f), new Vector2(80f, 80f), Color.white).transform;
            else
            {
                var gearBox = Img(root, sRound, new Vector2(85f, 30f), new Vector2(54f, 54f), new Color(0.03f, 0.08f, 0.18f, 0.95f), Image.Type.Sliced);
                gearBox.pixelsPerUnitMultiplier = 1f / 0.3f;
                Img(root, sBorder9, new Vector2(85f, 30f), new Vector2(54f, 54f), new Color(0.2f, 0.55f, 1f), Image.Type.Sliced).pixelsPerUnitMultiplier = 1f / 0.3f;
                gearParent = gearBox.transform;
            }
            gearText = Txt(gearParent, "N", fontBold, 38, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 60f);

            // status (GRAU, RL, EMB., CAIU) acima do arco
            modeText = Txt(root, "", fontBold, 24, new Vector2(0f, 140f), TextAnchor.MiddleCenter, Color.white, 300f);
            rpmText = null;
            leds = new Image[0];

            // farol (clicável), na cápsula da esquerda
            var hl = Rect(root, "Farol", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-254f, 40f), new Vector2(80f, 60f));
            var hlbg = hl.gameObject.AddComponent<Image>(); hlbg.color = new Color(0f, 0f, 0f, 0.001f);
            headlightBars = new Graphic[] { Ico(hl, "farol", 'D', 48f, Vector2.zero, Color.white) };
            Click(hl, () => { MotoVisual.SetHeadlight(!MotoVisual.HeadlightOn); Toast(MotoVisual.HeadlightOn ? "Farol ligado" : "Farol desligado"); });

            fuelIcon = Ico(root, "combustivel", IcFuel, 42f, new Vector2(234f, 40f), Color.white);
            fuelBars = new Image[5];
            for (int i = 0; i < fuelBars.Length; i++)
            {
                fuelBars[i] = Img(root, sRound, new Vector2(262f + i * 11f, 40f), new Vector2(8f, 22f), Color.white, Image.Type.Sliced);
                fuelBars[i].pixelsPerUnitMultiplier = 1f / 0.06f;
            }
            fuelText = Txt(root, "", fontSemi, 19, new Vector2(278f, 11f), TextAnchor.MiddleCenter, Color.white, 150f);
            Reg(root, "Velocimetro", "Velocímetro");
        }

        // ---------- info de viagem (embaixo da carteira)
        void BuildTripInfo(Transform canvas)
        {
            var box = Rect(canvas, "Info", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -102f), new Vector2(236f, 164f));
            var bg = box.gameObject.AddComponent<Image>(); Sliced(bg, 0.45f); bg.color = DarkPanel; bg.raycastTarget = false;
            var bar = Rect(box, "Barra", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(5f, 150f));
            var barImage = bar.gameObject.AddComponent<Image>();
            barImage.color = Accent;
            barImage.raycastTarget = false;
            // Divisórias suaves como na captura: três linhas informativas separadas.
            for (int i = -1; i <= 1; i += 2)
            {
                var divider = Rect(box, "Divisoria", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(9f, i * 24f), new Vector2(198f, 1.5f));
                var line = divider.gameObject.AddComponent<Image>();
                line.color = new Color(1f, 1f, 1f, 0.13f);
                line.raycastTarget = false;
            }
            Text Row(char ic, string icName, float y)
            {
                Ico(box, icName, ic, 32, new Vector2(-78f, y), Color.white);
                var v = Txt(box, "", fontBold, 28, new Vector2(96f, y), TextAnchor.MiddleRight, Color.white, 170f);
                v.rectTransform.pivot = new Vector2(1f, 0.5f);
                return v;
            }
            distText = Row(IcRoute, "rota", 48f);
            topText = Row(IcSpeed, "velocidade", 0f);
            clockText = Row(IcClock, "relogio", -48f);
            Reg(box, "Info", "Viagem");
        }

        // ---------- minimapa redondo (canto superior esquerdo)
        void BuildRoundMinimap(Transform canvas)
        {
            var frame = Rect(canvas, "Minimapa", new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(157f, -157f), new Vector2(MiniSize, MiniSize));
            Img(frame, sGlow, Vector2.zero, Vector2.one * (MiniSize + 70f), new Color(0f, 0f, 0f, 0.55f));
            var mask = Img(frame, sCircle, Vector2.zero, Vector2.one * MiniSize, CityMap.ForestColor);   // mesma cor da mata do mapa
            mask.raycastTarget = true;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            mask.gameObject.AddComponent<TapHandler>().onTap = ToggleBigMap;

            miniRotator = Rect(mask.transform, "Rotator", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            miniImage = Rect(miniRotator, "Mapa", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * mapSize * (MiniSize / MiniMeters));
            var ri = miniImage.gameObject.AddComponent<RawImage>();
            ri.texture = mapTex; ri.raycastTarget = false; ri.color = Color.white;

            // anel branco + faixa azul
            Img(frame, sRing, Vector2.zero, Vector2.one * (MiniSize + 8f), new Color(1f, 1f, 1f, 0.9f));
            var blue = Img(frame, sRing, Vector2.zero, Vector2.one * (MiniSize + 22f), Accent, Image.Type.Filled);
            blue.fillMethod = Image.FillMethod.Radial360; blue.fillOrigin = (int)Image.Origin360.Left;
            blue.fillClockwise = false; blue.fillAmount = 0.3f;
            Img(frame, sGlow, Vector2.zero, new Vector2(50f, 50f), new Color(Accent.r, Accent.g, Accent.b, 0.35f));
            Img(frame, sArrow, new Vector2(0f, 2f), new Vector2(30f, 34f), Color.white);
            Img(frame, sArrow, new Vector2(0f, 2f), new Vector2(22f, 25f), Accent);

            var nBg = Img(frame, sCircle, Vector2.zero, new Vector2(34f, 34f), new Color(0.05f, 0.06f, 0.08f, 0.95f));
            northMarker = nBg.rectTransform;
            Txt(nBg.transform, "N", fontBold, 22, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 30f);
            BuildMiniExtras(frame);   // rota do GPS, alfinete, nome da rua e aviso de curva (HudMapa.cs)
            Reg(frame, "Minimapa", "Minimapa");
        }

        // ------------------------------------------------------------------ atualização
        void UpdateNewHud()
        {
            // aviso rápido
            if (toastGroup != null)
            {
                toastTimer -= Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Clamp01(toastTimer * 2f);
            }

            // aviso de ação: vira um botão com ícone de toque
            if (hintBadge != null)
            {
                string h = Rider.Instance != null ? Rider.Instance.ActionHint : "";
                if (layoutEditing) h = "Aviso de ação (ex.: descer da moto)";
                bool show = layoutEditing || (!string.IsNullOrEmpty(h) && pausePanel != null && !pausePanel.activeSelf);
                if (hintBadge.gameObject.activeSelf != show) hintBadge.gameObject.SetActive(show);
                if (show)
                {
                    string s = h.Replace("<size=24>", "").Replace("</size>", "");
                    const string key = "<color=#ffcc33>F</color>";
                    bool hasKey = s.StartsWith(key);
                    if (hasKey) s = s.Substring(key.Length).Trim();
                    if (hintLabel.text != s) hintLabel.text = s;
                    hintKey.gameObject.SetActive(hasKey);
                    // só o ícone de toque (descer parado, no celular): botão quadrado, ícone no meio
                    float w = hasKey && s.Length == 0 ? 62f : Mathf.Min(1100f, hintLabel.preferredWidth + (hasKey ? 100f : 50f));
                    hintBadge.sizeDelta = new Vector2(w, 58f);
                    hintLabel.rectTransform.anchoredPosition = new Vector2(hasKey ? 26f : 0f, 1f);
                }
            }

            // buzina (botão ou tecla H), só montado
            if (horn != null)
            {
                var kb = Keyboard.current;
                bool riding = Rider.Instance == null || !Rider.Instance.OnFoot;
                bool on = riding && Time.timeScale > 0f && ((hornBtn != null && hornBtn.Pressed) || (kb != null && kb.hKey.isPressed));
                if (on && !horn.isPlaying) horn.Play();
                else if (!on && horn.isPlaying) horn.Stop();
            }

            // correr/andar (celular): ícone apagado quando está andando
            if (runIcon != null)
            {
                var rc = Plataforma.Toque && MotoInput.WalkMode ? new Color(1f, 1f, 1f, 0.4f) : Color.white;
                if (runIcon.color != rc) runIcon.color = rc;
            }

            // garupa (toque): só no online, a pé com amigo na sala, ou já sentado na garupa para descer
            if (garupaBtn != null)
            {
                var o = KxOnline.Instance;
                var r = Rider.Instance;
                // só quando dá para usar: a pé com a moto de um amigo bem perto, ou já sentado na garupa
                bool g = layoutEditing || (o != null && o.Friends.Count > 0 && r != null &&
                         (r.IsPillion || (r.OnFoot && r.Walker != null && o.GarupaPerto(r.Walker.position, out _) != null)));
                if (garupaBtn.gameObject.activeSelf != g) garupaBtn.gameObject.SetActive(g);
            }

            // microfone (chat de voz): só no online e só com o Vivox ligado; verde = falando, vermelho = mudo
            if (voiceBtn != null)
            {
                var o = KxOnline.Instance;
                bool can = layoutEditing || (KxVoice.Suportado && o != null && o.PlayerCount > 0);
                if (voiceBtn.gameObject.activeSelf != can) voiceBtn.gameObject.SetActive(can);
                if (can && !layoutEditing)
                {
                    bool on = KxVoice.VozLigada;
                    if (voiceIcon != null) voiceIcon.color = on ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.32f, 0.26f);
                    if (voiceLabel != null) voiceLabel.text = on ? "VOZ" : "MUDO";
                }
            }

            // farol
            if (headlightBars != null)
            {
                var c = MotoVisual.HeadlightOn ? new Color(0.35f, 0.72f, 1f) : new Color(1f, 1f, 1f, 0.9f);
                foreach (var b in headlightBars) b.color = c;
            }
        }

        /// <summary>Botão de microfone do HUD: muda entre falar e mudo (o jeito de mutar no celular).</summary>
        void ToggleVoiceMute()
        {
            if (!KxVoice.Suportado) return;
            KxVoice.VozLigada = !KxVoice.VozLigada;
            Toast(KxVoice.VozLigada ? "Microfone ligado" : "Microfone mudo");
        }

        void UpdateSpeedSegments(float rpmFrac)
        {
            if (speedSegs == null) return;
            int n = speedSegs.Length;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                Color on = t < 0.3f ? Color.Lerp(new Color(0.1f, 0.41f, 1f), new Color(0.26f, 0.62f, 1f), t / 0.3f)
                         : t < 0.66f ? new Color(0.6f, 0.61f, 0.64f)
                         : new Color(0.86f, 0.1f, 0.1f);
                bool lit = t <= rpmFrac + 0.001f;
                speedSegs[i].color = lit ? Color.Lerp(on, Color.white, 0.12f) : new Color(on.r, on.g, on.b, 0.45f);
            }
        }

        void RefreshWallet()
        {
            if (walletText == null) return;
            walletText.text = "<color=#40F25A>R$</color> " + Carteira.Formatado;
        }

        IEnumerator TakePhoto()
        {
            string dir = Path.Combine(Application.persistentDataPath, "Fotos");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "KxMotos_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            if (rootCanvas != null) rootCanvas.enabled = false;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(file);
            yield return null;
            yield return null;
            if (rootCanvas != null) rootCanvas.enabled = true;
            Toast("Foto salva");
            Debug.Log("[KxMotos] Foto salva em " + file);
        }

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

    /// <summary>Escurece de forma sutil um botão enquanto o jogador segura o toque.</summary>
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
            amount = Mathf.MoveTowards(amount, desired, Time.unscaledDeltaTime * 9f);
            Color lit = Color.Lerp(idleColor, pressedColor, amount);
            surface.color = lit;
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

    /// <summary>Joystick na tela: arrasta a bolinha (mouse ou dedo). Value: -1..1 em x e y.</summary>
    public class VirtualStick : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IPointerUpHandler
    {
        public RectTransform knob;
        public float radius = 110f;
        public Vector2 Value { get; private set; }
        RectTransform rt;
        Camera uiCam;

        void Awake() { rt = (RectTransform)transform; }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { uiCam = e.pressEventCamera; Move(e.position); }
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) => Move(e.position);
        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) { Value = Vector2.zero; if (knob != null) knob.anchoredPosition = Vector2.zero; }
        void OnDisable() { Value = Vector2.zero; if (knob != null) knob.anchoredPosition = Vector2.zero; }

        void Move(Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, uiCam, out Vector2 local)) return;
            Vector2 v = Vector2.ClampMagnitude(local, radius);
            if (knob != null) knob.anchoredPosition = v;
            Vector2 n = v / radius;
            // zona morta pequena no centro
            Value = n.magnitude < 0.12f ? Vector2.zero : n;
        }
    }
}
