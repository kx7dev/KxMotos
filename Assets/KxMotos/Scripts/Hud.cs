using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// HUD estilo jogo de corrida:
    ///  - canto inferior direito: conta-giros em arco com preenchimento em degradê, escala 0-11,
    ///    faixa vermelha, velocidade digital com zeros apagados, marcha e luzes de troca;
    ///  - canto inferior esquerdo: minimapa com bordas arredondadas, girando com a moto, com indicador de Norte;
    ///  - canto superior direito: distância, velocidade máxima e hora;
    ///  - mapa grande (Tab / toque no minimapa) e menu de pausa (Esc) com controles e créditos.
    /// No celular o painel vai para cima, porque os botões de toque ocupam a parte de baixo.
    /// PC × celular: Plataforma.Toque (MotoInput.cs). No PC não há botões de toque, a pausa mostra as teclas
    /// e o HUD começa um pouco menor (tela 16:9 vista de mais longe, mouse no lugar do dedo).
    /// </summary>
    public partial class Hud : MonoBehaviour
    {
        static readonly Color Accent = new Color(0.16f, 0.62f, 1f);
        static readonly Color Panel = new Color(0.03f, 0.04f, 0.06f, 0.62f);
        static readonly Color Dim = new Color(1f, 1f, 1f, 0.35f);

        MotoController moto;
        Font fontBold, fontSemi;
        bool touch;

        // painel
        Image rpmFill;
        Image[] leds;
        Text speedText, gearText, modeText, rpmText;
        const float SweepFrac = 0.75f;      // arco de 270°
        const float StartFrac = 0.125f;     // começa 45° depois da posição 6h

        // info
        Text distText, topText, clockText;

        // mapa
        Texture2D mapTex;
        Vector2 mapCenter; float mapSize;
        RectTransform miniRotator, miniImage, northMarker, bigPanel;   // mapa grande: HudMapa.cs
        /// <summary>Tem menu/mapa/pausa aberto agora? (atualizado no Update). A câmera do PC usa para o cursor.</summary>
        public static bool UiBloqueia;
        const float MiniSize = 224f, MiniMeters = 260f;

        // pausa / dica
        GameObject pausePanel;
        Text colorBtnText, soundBtnText, motoBtnText;
        CanvasGroup hintGroup;
        int colorIndex;
        bool soundOn = true;
        float odometer, topSpeed, hintTimer = 9f;

        /// <summary>Cores do menu. A cor de fábrica de cada moto é uma delas (KxGame.IndiceCorDeFabrica).</summary>
        public static readonly (string nome, Color cor)[] Cores =
        {
            ("Azul Yamaha", new Color(0.02f, 0.13f, 0.62f)), ("Preto", new Color(0.02f, 0.02f, 0.025f)),
            ("Branco", new Color(0.9f, 0.9f, 0.92f)), ("Vermelho", new Color(0.6f, 0.02f, 0.02f)),
            ("Amarelo", new Color(0.9f, 0.65f, 0.02f)), ("Verde", new Color(0.05f, 0.4f, 0.12f)),
            ("Cinza Grafite", new Color(0.12f, 0.13f, 0.14f)),
            ("Azul Honda", new Color(0.01f, 0.07f, 0.5f)), ("Azul Marinho", new Color(0.07f, 0.1f, 0.24f)),
        };

        static Sprite sCircle, sRound, sRoundBorder, sArcBg, sArcFill, sTicks, sArrow, sGlow;

        public void Init(Transform canvas, Font fallback, MotoController m, Texture2D map, Vector2 mapCenterWorld, float mapSizeWorld, bool isTouch)
        {
            moto = m; touch = isTouch;
            colorIndex = KxGame.IndiceCor(KxGame.MotoAtual);   // cor salva da moto montada (ou a de fábrica)
            fontBold = Resources.Load<Font>("Fonts/Rajdhani-Bold") ?? fallback;
            fontSemi = Resources.Load<Font>("Fonts/Rajdhani-SemiBold") ?? fallback;
            mapTex = map; mapCenter = mapCenterWorld; mapSize = mapSizeWorld;
            MakeSprites();
            MakeNewSprites();
            iconFont = Resources.Load<Font>("Fonts/MaterialIcons-Regular");   // antes de montar qualquer ícone
            // HUD da referência: camada única, ancorada na área segura do iPhone.
            // Menus de mapa/pausa continuam no canvas inteiro, acima dos controles.
            Transform hudArea = CreateHudSafeArea(canvas);
            if (mapTex != null) BuildRoundMinimap(hudArea);
            BuildTripInfo(hudArea);
            BuildSpeedo(hudArea);
            BuildNewHud(hudArea);
            // A faixa de ajuda inicial não aparece no design solicitado.
            // Para reativá-la no futuro, descomente a próxima linha.
            // BuildHint(canvas);
            if (mapTex != null) BuildBigMap(canvas);
            BuildPause(canvas);
            BuildGraphics(canvas);
            BuildLayoutEditor(canvas);
            BuildOnlinePanel(canvas);
            BuildLocalPanel(canvas);   // garagem / oficina (HudLocais.cs)
            BuildVoz(canvas);          // opções do chat de voz (HudVoz.cs)
            BuildCodigoPanel(canvas);  // código do local no meio da tela (HudCodigo.cs)
        }

        Text actionText;

        // ============================================================ texturas geradas (com antisserrilhado)
        static Sprite Gen(int n, Func<float, float, Color> f, Vector4 border = default)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = f(x + 0.5f - n / 2f, y + 0.5f - n / 2f);
            t.SetPixels(px); t.Apply(true);
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }

        // ângulo do arco: 0 no início (7h30), 1 no fim (4h30), sentido horário
        static float ArcT(float x, float y)
        {
            float a = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            float d = Mathf.Repeat(225f - a, 360f);
            return d / 270f;
        }

        static void MakeSprites()
        {
            if (sCircle != null) return;
            const int N = 512; const float R = 256f;
            sCircle = Gen(128, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(64f - Mathf.Sqrt(x * x + y * y))));
            sGlow = Gen(128, (x, y) => { float d = Mathf.Sqrt(x * x + y * y) / 64f; return new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)); });

            float RoundRect(float x, float y, float half, float rad)
            {
                float qx = Mathf.Abs(x) - (half - rad), qy = Mathf.Abs(y) - (half - rad);
                float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - rad;
                return outside; // <0 dentro
            }
            sRound = Gen(256, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(0.5f - RoundRect(x, y, 128f, 34f))), new Vector4(48, 48, 48, 48));
            sRoundBorder = Gen(256, (x, y) =>
            {
                float d = RoundRect(x, y, 128f, 34f);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 5.5f));
            });

            // trilho do arco (fundo)
            sArcBg = Gen(N, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y), t = ArcT(x, y);
                if (t > 1f) return Color.clear;
                float band = Mathf.Clamp01(Mathf.Min(r - (R - 46f), (R - 14f) - r) + 0.5f);
                float red = t > 10000f / MotoController.Redline ? 1f : 0f;
                var c = Color.Lerp(new Color(1, 1, 1, 0.12f), new Color(1f, 0.15f, 0.1f, 0.45f), red);
                c.a *= band;
                return c;
            });
            // preenchimento do giro: degradê azul -> branco -> laranja -> vermelho
            sArcFill = Gen(N, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y), t = ArcT(x, y);
                if (t > 1f) return Color.clear;
                float band = Mathf.Clamp01(Mathf.Min(r - (R - 44f), (R - 16f) - r) + 0.5f);
                Color c = t < 0.55f ? Color.Lerp(Accent, Color.white, t / 0.55f)
                        : t < 0.78f ? Color.Lerp(Color.white, new Color(1f, 0.62f, 0.1f), (t - 0.55f) / 0.23f)
                        : Color.Lerp(new Color(1f, 0.62f, 0.1f), new Color(1f, 0.12f, 0.08f), (t - 0.78f) / 0.1f);
                c.a = band;
                return c;
            });
            // marcas: grandes a cada 1000 rpm, pequenas a cada 500
            sTicks = Gen(N, (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y), t = ArcT(x, y);
                if (t > 1.01f) return Color.clear;
                float rpm = t * MotoController.Redline;
                float nearest = Mathf.Round(rpm / 500f) * 500f;
                if (nearest > MotoController.Redline + 1f) return Color.clear;
                bool major = Mathf.RoundToInt(nearest / 500f) % 2 == 0;
                float pxPerRpm = r * (270f * Mathf.Deg2Rad) / MotoController.Redline;
                float dist = Mathf.Abs(rpm - nearest) * pxPerRpm;
                float on = Mathf.Clamp01((major ? 2.4f : 1.4f) - dist + 0.5f);
                float r0 = major ? R - 66f : R - 58f;
                float radial = Mathf.Clamp01(Mathf.Min(r - r0, (R - 50f) - r) + 0.5f);
                var c = nearest >= 10000f ? new Color(1f, 0.3f, 0.25f) : Color.white;
                c.a = on * radial * (major ? 1f : 0.55f);
                return c;
            });
            sArrow = Gen(64, (x, y) =>
            {
                float v = (y + 32f) / 64f, u = x / 32f;
                float edge = (1f - v) * 0.85f - Mathf.Abs(u);
                float notch = v < 0.25f ? Mathf.Abs(u) - (0.25f - v) * 1.2f : 1f;
                return new Color(1, 1, 1, Mathf.Clamp01(edge * 32f) * Mathf.Clamp01(notch * 32f) * Mathf.Clamp01((v - 0.04f) * 64f));
            });
        }

        // ============================================================ helpers de UI
        RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).transform as RectTransform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        Image Img(Transform parent, Sprite s, Vector2 pos, Vector2 size, Color c, Image.Type type = Image.Type.Simple)
        {
            var rt = Rect(parent, "Img", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
            var im = rt.gameObject.AddComponent<Image>();
            im.sprite = s; im.color = c; im.type = type; im.raycastTarget = false;
            return im;
        }

        static void Sliced(Image im, float cornerScale = 1f)
        {
            im.sprite = sRound;
            im.type = Image.Type.Sliced;
            im.pixelsPerUnitMultiplier = 1f / Mathf.Max(cornerScale, 0.05f);
        }

        Text Txt(Transform parent, string s, Font f, int size, Vector2 pos, TextAnchor align, Color c, float width = 400f)
        {
            var rt = Rect(parent, "Txt", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, size * 1.25f));
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f; t.text = s; t.fontSize = size; t.alignment = align; t.color = c;
            t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.55f); sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        // mapa grande (tela cheia, zoom, nomes das ruas e GPS): HudMapa.cs

        // ============================================================ dica inicial
        void BuildHint(Transform canvas)
        {
            var box = Rect(canvas, "Dica", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(560f, 56f));
            var bg = box.gameObject.AddComponent<Image>();
            Sliced(bg, 0.5f); bg.color = Panel; bg.raycastTarget = false;
            hintGroup = box.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            Txt(box, "Toque em <b>II</b> para ver os controles e opções",
                fontSemi, 24, Vector2.zero, TextAnchor.MiddleCenter, Color.white, 540f);
        }

        // ============================================================ pausa
        // Layout (1920x1080 de referência, o canvas usa Expand): um bloco central de 1440x820 com
        //  - título PAUSADO no topo;
        //  - coluna da esquerda: os botões do menu, todos do mesmo tamanho e com o texto alinhado à esquerda;
        //  - coluna da direita: cartão de CONTROLES (o espaçamento das linhas se ajusta à quantidade);
        //  - rodapé: link pequeno "Créditos e licenças" (as licenças CC BY dos modelos pedem atribuição).
        // O bloco é escalado para caber na área segura (iPhone com notch, telas pequenas) em FitPause().
        const float PauseW = 1440f, PauseH = 820f;
        RectTransform pauseContent;
        Vector2 pauseFitFor = new Vector2(-1f, -1f);

        void BuildPause(Transform canvas)
        {
            var p = Rect(canvas, "Pausa", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one; p.offsetMin = p.offsetMax = Vector2.zero;
            pausePanel = p.gameObject;
            pausePanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.9f);

            var root = Rect(p, "Conteudo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PauseW, PauseH));
            pauseContent = root;
            float left = -PauseW * 0.5f, top = PauseH * 0.5f;

            // título
            Txt(root, "PAUSADO", fontBold, 76, new Vector2(left, top - 40f), TextAnchor.MiddleLeft, Color.white, 600f).rectTransform.pivot = new Vector2(0f, 0.5f);
            var line = Rect(root, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left + 2f, top - 92f), new Vector2(110f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;

            // coluna da esquerda: botões
            const float colW = 520f, btnH = 70f, gap = 14f;
            float colX = left + colW * 0.5f, y = top - 160f;
            var size = new Vector2(colW, btnH);
            Button Next(string label) { var b = PauseButton(root, label, new Vector2(colX, y), size); y -= btnH + gap; return b; }

            var cont = Next("CONTINUAR");
            cont.onClick.AddListener(TogglePause);
            var cc = cont.colors;   // botão principal em destaque
            cc.normalColor = new Color(Accent.r, Accent.g, Accent.b, 0.55f);
            cc.selectedColor = cc.normalColor;
            cont.colors = cc;
            Next("VOLTAR PARA A RUA").onClick.AddListener(() => { TogglePause(); KxGame.Instance.ResetBikeToTrack(); });
            var mb = Next("");
            motoBtnText = mb.GetComponentInChildren<Text>();
            mb.onClick.AddListener(NextMoto);
            var cb = Next("");
            colorBtnText = cb.GetComponentInChildren<Text>();
            cb.onClick.AddListener(NextColor);
            var sb = Next("");
            soundBtnText = sb.GetComponentInChildren<Text>();
            sb.onClick.AddListener(() => { soundOn = !soundOn; AudioListener.volume = soundOn ? 1f : 0f; RefreshPauseTexts(); });
            Next("GRÁFICOS").onClick.AddListener(OpenGraphics);
            Next("PERSONALIZAR HUD").onClick.AddListener(() => BeginLayoutEdit(false));
            float colBottom = y + gap + btnH * 0.5f;   // borda de baixo do último botão

            // coluna da direita: controles (mesma altura da coluna de botões)
            float ctlX = left + colW + 60f, ctlW = PauseW - colW - 60f, ctlTop = top - 160f + btnH * 0.5f;
            float ctlH = ctlTop - colBottom;
            var ctl = Rect(root, "Controles", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(ctlX, ctlTop), new Vector2(ctlW, ctlH));
            var cbg = ctl.gameObject.AddComponent<Image>(); Sliced(cbg, 0.6f); cbg.color = new Color(1f, 1f, 1f, 0.06f);
            var ctlTitle = Txt(ctl, "CONTROLES", fontBold, 30, new Vector2(32f, -36f), TextAnchor.MiddleLeft, Accent, 400f);
            var ctr = ctlTitle.rectTransform; ctr.anchorMin = ctr.anchorMax = new Vector2(0f, 1f); ctr.pivot = new Vector2(0f, 0.5f);
            // celular: lista dos botões da tela · PC: lista das teclas (lá não existem botões de toque)
            string[,] touchRows = new[,] { { "Pedal", "Acelerar" }, { "Freio", "Freio dianteiro / ré" }, { "Disco", "Freio traseiro (desce o grau)" }, { "Grau", "Jogar o corpo (grau / RL)" }, { "Joystick", "Virar · cima/baixo: corpo · a pé: andar" }, { "Aviso", "Tocar: descer / subir / levantar a moto" }, { "Correr", "A pé: alterna correr / andar" }, { "Garupa", "Online: subir / descer da garupa" }, { "Derrapar", "Segurar: a roda de trás escorrega (use virando)" }, { "Garagem", "Garagem / oficina / remap: tocar no aviso" }, { "Buzina", "Segurar para buzinar" }, { "Câmera", "Trocar câmera (1ª pessoa)" }, { "Foto", "Salvar foto da tela" }, { "Mapa", "Tocar no minimapa" }, { "Tela", "Arrastar: girar a câmera" } };
            string[,] keyRows = new[,] { { "W", "Acelerar" }, { "S", "Freio dianteiro / ré" }, { "Seta cima", "Empinar (puxão + corpo para trás)" }, { "Seta baixo", "Corpo para frente (desce / RL)" }, { "Espaço", "Freio traseiro (desce o grau)" }, { "Shift", "Embreagem" }, { "A / D", "Virar" }, { "Q / E", "Marcha (Q na 1ª = ponto morto)" }, { "X", "Pé no chão (faísca no grau)" }, { "F", "Descer / subir · levantar a moto caída" }, { "G", "Online: subir / descer da garupa" }, { "Z", "Derrapar (roda de trás)" }, { "T", "Garagem / oficina / remap (na porta)" }, { "A pé", "WASD anda · Shift corre · Ctrl de lado/de costas" }, { "H", "Buzina" }, { "M", "Câmbio automático / manual" }, { "R", "Voltar para a rua" }, { "Tab", "Mapa" }, { "V", "Trocar câmera (1ª pessoa)" }, { "Mouse", "Arrastar: câmera · roda: zoom" } };
            // a lista ocupa o cartão abaixo do título, com margem
            var listArea = new Vector2(ctlW - 48f, ctlH - 96f);
            var touchList = Rect(ctl, "BotoesDaTela", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), listArea);
            var keyList = Rect(ctl, "Teclado", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), listArea);
            FillControls(touchList, touchRows);
            FillControls(keyList, keyRows);
            keyList.gameObject.SetActive(!touch);
            touchList.gameObject.SetActive(touch);


            RefreshPauseTexts();
            pausePanel.SetActive(false);
        }

        /// <summary>Botão do menu de pausa: igual ao MakeButton, com o texto alinhado à esquerda (depois da marca azul).</summary>
        Button PauseButton(Transform parent, string label, Vector2 pos, Vector2 size)
        {
            var b = MakeButton(parent, label, new Vector2(0.5f, 0.5f), pos, size, 28);
            var t = b.GetComponentInChildren<Text>();
            t.alignment = TextAnchor.MiddleLeft;
            t.rectTransform.sizeDelta = new Vector2(size.x - 64f, t.rectTransform.sizeDelta.y);
            t.rectTransform.anchoredPosition = new Vector2(16f, 0f);   // começa logo depois da marca azul
            return b;
        }

        /// <summary>Escala o bloco da pausa para caber na área segura (notch do iPhone, telas pequenas). Só faz algo quando o tamanho muda.</summary>
        void FitPause()
        {
            if (pauseContent == null) return;
            var area = hudSafeRoot != null ? hudSafeRoot.rect.size : ((RectTransform)pausePanel.transform).rect.size;
            if (area.x < 10f || area.y < 10f || area == pauseFitFor) return;
            pauseFitFor = area;
            float s = Mathf.Min(1f, (area.x - 80f) / PauseW, (area.y - 60f) / PauseH);
            pauseContent.localScale = new Vector3(s, s, 1f);
            // centraliza na área segura (o notch pode deslocá-la); o pivô dela é o centro, então localPosition = centro
            pauseContent.anchoredPosition = hudSafeRoot != null ? (Vector2)hudSafeRoot.localPosition : Vector2.zero;
        }

        // ============================================================ créditos (link no rodapé da pausa)
        GameObject creditosPanel;
        bool CreditosOpen => creditosPanel != null && creditosPanel.activeSelf;

        void BuildCreditos(Transform pause)
        {
            var c = Rect(pause, "Creditos", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            c.anchorMin = Vector2.zero; c.anchorMax = Vector2.one; c.offsetMin = c.offsetMax = Vector2.zero;
            creditosPanel = c.gameObject;
            creditosPanel.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.025f, 0.97f);   // cobre a pausa e bloqueia os toques nela

            var box = Rect(c, "Conteudo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 820f));
            Txt(box, "CRÉDITOS", fontBold, 64, new Vector2(-650f, 370f), TextAnchor.MiddleLeft, Color.white, 600f).rectTransform.pivot = new Vector2(0f, 0.5f);
            var line = Rect(box, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-648f, 325f), new Vector2(110f, 5f));
            line.gameObject.AddComponent<Image>().color = Accent;
            MakeButton(box, "VOLTAR", new Vector2(0.5f, 0.5f), new Vector2(550f, 370f), new Vector2(200f, 64f), 26).onClick.AddListener(CloseCreditos);

            // mesmo conteúdo do CREDITOS.txt (manter os dois iguais ao trocar ou incluir modelos)
            string[,] rows = new[,]
            {
                { "Yamaha XJ6F 2011", "VTX (Sketchfab) · CC BY-NC-SA 4.0" },
                { "BMW S1000 RR", "VTX (Sketchfab) · CC BY-NC-SA 4.0" },
                { "MV Agusta Brutale 1000", "VTX (Sketchfab) · CC BY-NC-SA 4.0" },
                { "Honda Africa Twin", "VTX (Sketchfab) · CC BY-NC-SA 4.0" },
                { "Ducati Streetfighter V4", "VTX (Sketchfab) · CC BY-NC-SA 4.0" },
                { "Honda CG 125", "LazyAstronaut3D (Sketchfab) · Sketchfab Standard" },
                { "Honda PCX", "DevanirGrau (Sketchfab) · CC BY 4.0" },
                { "Honda CB500X", "DevanirGrau (Sketchfab) · CC BY 4.0" },
                { "Honda Twister 300", "DevanirGrau (Sketchfab) · Sketchfab Standard" },
                { "Piloto \"Mozo\"", "richie_kirui (Sketchfab) · CC BY 4.0" },
                { "Texturas", "Poly Haven · CC0" },
                { "Fonte Rajdhani", "Indian Type Foundry · SIL Open Font License" },
                { "Ícones", "Material Icons, Google · Apache 2.0" },
            };
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                float y = 240f - i * Mathf.Min(56f, 600f / Mathf.Max(1, rows.GetLength(0) - 1)); // cabe na caixa de 820 px com mais motos
                var k = Txt(box, rows[i, 0], fontBold, 28, new Vector2(-60f, y), TextAnchor.MiddleRight, Color.white, 560f);
                k.rectTransform.pivot = new Vector2(1f, 0.5f);
                var d = Txt(box, rows[i, 1], fontSemi, 26, new Vector2(-20f, y), TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.8f), 660f);
                d.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            creditosBox = box;
            creditosPanel.SetActive(false);
        }

        RectTransform creditosBox;

        void OpenCreditos()
        {
            if (creditosPanel == null) return;
            if (creditosBox != null && pauseContent != null) { creditosBox.localScale = pauseContent.localScale; creditosBox.anchoredPosition = pauseContent.anchoredPosition; }
            creditosPanel.SetActive(true);
        }
        void CloseCreditos() { if (creditosPanel != null) creditosPanel.SetActive(false); }

        /// <summary>Preenche uma lista de controles (tecla/botão → ação) na área do RectTransform; o espaçamento se ajusta à quantidade de linhas.</summary>
        void FillControls(RectTransform list, string[,] rows)
        {
            int n = rows.GetLength(0);
            float h = list.sizeDelta.y, w = list.sizeDelta.x;
            float rowGap = Mathf.Min(44f, h / n);
            int font = Mathf.Clamp(Mathf.RoundToInt(rowGap * 0.82f), 18, 26);
            const float keyW = 170f;
            for (int i = 0; i < n; i++)
            {
                float y = h * 0.5f - rowGap * (i + 0.5f);
                var k = Txt(list, rows[i, 0], fontBold, font + 1, new Vector2(-w * 0.5f + keyW, y), TextAnchor.MiddleRight, Color.white, keyW);
                k.rectTransform.pivot = new Vector2(1f, 0.5f);
                var d = Txt(list, rows[i, 1], fontSemi, font, new Vector2(-w * 0.5f + keyW + 22f, y), TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.8f), w - keyW - 22f);
                d.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
        }

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
        {
            var rt = Rect(parent, "Botao", anchor, new Vector2(0.5f, 0.5f), pos, size);
            var im = rt.gameObject.AddComponent<Image>();
            Sliced(im, 0.4f); im.color = Color.white;
            var b = rt.gameObject.AddComponent<Button>();
            var cols = b.colors;
            cols.normalColor = new Color(1f, 1f, 1f, 0.08f);
            cols.highlightedColor = new Color(Accent.r, Accent.g, Accent.b, 0.85f);
            cols.selectedColor = new Color(1f, 1f, 1f, 0.08f);
            cols.pressedColor = new Color(Accent.r * 0.7f, Accent.g * 0.7f, Accent.b * 0.7f, 1f);
            cols.fadeDuration = 0.08f;
            b.colors = cols;
            var accent = Rect(rt, "Marca", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(4f, size.y * 0.5f));
            accent.gameObject.AddComponent<Image>().color = Accent;
            var t = Txt(rt, label, fontBold, fontSize, Vector2.zero, TextAnchor.MiddleCenter, Color.white, size.x);
            return b;
        }

        void TogglePause()
        {
            bool p = !pausePanel.activeSelf;
            if (p && LocalOpen) CloseLocalPanel();
            pausePanel.SetActive(p);
            if (!p) { CloseGraphics(); CloseCreditos(); }
            Time.timeScale = p ? 0f : 1f;
            AudioListener.pause = p;
            if (p) hintTimer = 0f;
            if (p) RefreshPauseTexts();
        }

        void NextColor()
        {
            colorIndex = (colorIndex + 1) % Cores.Length;
            MotoVisual.SetPaint(Cores[colorIndex].cor);
            KxGame.SalvarCor(KxGame.MotoAtual, colorIndex);   // cada moto guarda a sua cor
            RefreshPauseTexts();
        }

        /// <summary>Passa para a próxima moto do jogo (XJ6F, CG 125, PCX, CB500X, Twister 300, S1000 RR) sem sair da pausa.</summary>
        void NextMoto()
        {
            var game = KxGame.Instance;
            if (game == null || game.TrocandoMoto) return;
            if (game.MotoGuardada) { Toast("Sua moto está guardada: puxe a moto numa garagem"); return; }
            // a partir da escolhida (não da montada): se uma moto faltar no projeto, o botão segue para a próxima
            int next = KxGame.ProximaDisponivel(KxGame.MotoEscolhida);   // pula as motos retiradas (KxGame.MotosDesativadas)
            if (motoBtnText != null) motoBtnText.text = "CARREGANDO...";
            game.TrocarMoto(next, () =>
            {
                colorIndex = KxGame.IndiceCor(KxGame.MotoAtual);   // cada moto volta com a cor dela
                RefreshPauseTexts();
                if (KxGame.MotoAtual != next)
                    Toast("A " + KxGame.MotoNomes[next] + " não está no projeto (Resources/" + KxGame.PastaDaMoto(next) + ")");
                else Toast(KxGame.MotoNomes[next]);
            });
        }

        void RefreshPauseTexts()
        {
            if (motoBtnText != null) motoBtnText.text = "MOTO:  " + KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant();
            if (colorBtnText != null) colorBtnText.text = "COR DA MOTO:  " + Cores[colorIndex].nome.ToUpperInvariant();
            if (soundBtnText != null) soundBtnText.text = soundOn ? "SOM:  LIGADO" : "SOM:  DESLIGADO";
        }

        /// <summary>
        /// Menu aberto (pausa, gráficos, garagem/oficina, mapa grande): o HUD de jogo some (com um esmaecer rápido) e
        /// deixa de receber toques, para não aparecer por baixo nem roubar cliques; nos Gráficos a pausa também some.
        /// Personalizar HUD continua mostrando o HUD.
        /// </summary>
        void MenusPorCima()
        {
            bool pausa = pausePanel != null && pausePanel.activeSelf;
            bool cobre = !layoutEditing && (pausa || LocalOpen || BigMapOpen || GraphicsOpen);
            if (hudGroup != null)
            {
                float alvo = cobre ? 0f : hudAlpha;
                if (!Mathf.Approximately(hudGroup.alpha, alvo)) hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, alvo, Time.unscaledDeltaTime * 8f);
                hudGroup.blocksRaycasts = !cobre;
                hudGroup.interactable = !cobre;
            }
            if (pauseContent != null)
            {
                bool mostrar = !GraphicsOpen;
                if (pauseContent.gameObject.activeSelf != mostrar) pauseContent.gameObject.SetActive(mostrar);
            }
        }

        // ============================================================ atualização
        void Update()
        {
            if (actionText != null)
            {
                string h = Rider.Instance != null ? Rider.Instance.ActionHint : "";
                if (actionText.text != h) actionText.text = h;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && CodigoOpen) CloseCodigo();   // Esc fecha o código do local
                else if (kb.escapeKey.wasPressedThisFrame && LocalOpen) CloseLocalPanel();   // Esc fecha a garagem/oficina
                else if (kb.escapeKey.wasPressedThisFrame && OnlineOpen) CloseOnlinePanel();   // Esc fecha o painel de amigos
                else if (kb.escapeKey.wasPressedThisFrame && BigMapOpen) CloseBigMap();   // Esc fecha o mapa grande
                else if (kb.escapeKey.wasPressedThisFrame && layoutEditing) EndLayoutEdit();   // Esc salva o HUD e volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && GraphicsOpen) CloseGraphics();   // Esc no menu de gráficos volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && CreditosOpen) CloseCreditos();   // Esc nos créditos volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && VozOpen) CloseVoz();   // Esc fecha o menu de voz (volta para os amigos)
                else if (!layoutEditing && !OnlineOpen && !VozOpen && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) TogglePause();
                if (kb.tabKey.wasPressedThisFrame && !OnlineOpen && !layoutEditing) ToggleBigMap();
                // L: mesmo que o botão LOCAL (no PC o mouse fica travado durante o jogo)
                if (kb.lKey.wasPressedThisFrame && !layoutEditing) { if (CodigoOpen) CloseCodigo(); else OpenCodigo(); }
            }
            // Algum menu/mapa/pausa aberto? A câmera usa isso no PC para liberar ou travar o cursor do mouse.
            // Segurar Alt no PC também solta o mouse para clicar nos botões do HUD.
            UiBloqueia = CodigoOpen || LocalOpen || OnlineOpen || BigMapOpen || GraphicsOpen || VozOpen || layoutEditing || Time.timeScale == 0f
                || (kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed));
            UpdateVoz();   // regravar a tecla de falar (HudVoz.cs)
            UpdateFps();
            UpdateHudSafeArea();
            if (pausePanel != null && pausePanel.activeSelf) FitPause();   // pausa cabe na área segura (gira a tela, muda a janela)
            MenusPorCima();
            UpdateNewHud();
            UpdateOnlineHud();
            UpdateLocais();   // garagem / oficina (HudLocais.cs)
            if (moto == null) return;

            if (hintGroup != null)
            {
                hintTimer -= Time.unscaledDeltaTime;
                hintGroup.alpha = Mathf.Clamp01(hintTimer);
                if (hintTimer < -1f) { Destroy(hintGroup.gameObject); hintGroup = null; }
            }

            float spd = moto.SpeedKmh;
            if (Time.timeScale > 0f)
            {
                odometer += Mathf.Abs(moto.ForwardSpeed) * Time.deltaTime;
                topSpeed = Mathf.Max(topSpeed, spd);
            }

            // velocidade com zeros à esquerda apagados (estilo painel digital)
            int v = Mathf.Clamp(Mathf.RoundToInt(spd), 0, 999);
            string s3 = v.ToString("000");
            int lead = v >= 100 ? 0 : v >= 10 ? 1 : 2;
            speedText.text = "<color=#FFFFFFB0>" + s3.Substring(0, lead) + "</color>" + s3.Substring(lead);

            // escala do conta-giros pelo corte real de cada moto (o ponteiro enche no redline certo)
            float redline = moto.RedlineRpm;
            float rpmFrac = Mathf.Clamp01(moto.Rpm / redline);
            UpdateSpeedSegments(rpmFrac);
            if (rpmText != null) rpmText.text = "";

            bool flash = moto.Rpm > redline * 0.96f;         // luz de corte perto do redline da moto
            bool blink = Time.unscaledTime % 0.16f < 0.08f;
            for (int i = 0; i < leds.Length; i++)
            {
                // luzes de troca espalhadas de ~80% a ~97% do corte real
                float at = Mathf.Lerp(redline * 0.80f, redline * 0.97f, i / (leds.Length - 1f));
                Color on = i < 3 ? new Color(0.2f, 1f, 0.35f) : i < 5 ? new Color(1f, 0.8f, 0.1f) : new Color(1f, 0.15f, 0.1f);
                if (flash) leds[i].color = blink ? new Color(0.3f, 0.6f, 1f) : new Color(1f, 1f, 1f, 0.12f);
                else leds[i].color = moto.Rpm >= at ? on : new Color(1f, 1f, 1f, 0.12f);
            }

            gearText.text = moto.GearLabel;
            gearText.color = flash && blink ? new Color(1f, 0.3f, 0.25f) : Color.white;
            modeText.text = "";   // sem GRAU/RL, EMB. e CAIU! na tela (pedido do jogador)

            distText.text = (odometer / 1000f).ToString("0.0") + " <size=18>km</size>";
            topText.text = Mathf.RoundToInt(topSpeed) + " <size=18>km/h</size>";
            clockText.text = DateTime.Now.ToString("HH:mm");

            if (mapTex != null)
            {
                // a pé o mapa acompanha o piloto, montado acompanha a moto
                Transform who = Rider.Instance != null && Rider.Instance.OnFoot && Rider.Instance.Walker != null ? Rider.Instance.Walker : moto.transform;
                Vector3 p = who.position;
                Vector2 rel = (new Vector2(p.x, p.z) - mapCenter) / mapSize;
                float ppm = MiniSize / MiniMeters;
                float yaw = who.eulerAngles.y;
                miniImage.anchoredPosition = -rel * mapSize * ppm;
                miniRotator.localRotation = Quaternion.Euler(0f, 0f, yaw);
                // "N" anda na borda do minimapa
                float a = (90f + yaw) * Mathf.Deg2Rad;
                northMarker.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (MiniSize / 2f + 2f);   // "N" anda no anel
                UpdateMapa(who);   // GPS, nome da rua e mapa grande (HudMapa.cs)
            }
        }
    }

    /// <summary>Recebe um toque/clique em um elemento da interface.</summary>
    public class TapHandler : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action onTap;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => onTap?.Invoke();
    }
}
