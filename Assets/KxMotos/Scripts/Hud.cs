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


        // mapa
        Texture2D mapTex;
        Vector2 mapCenter; float mapSize;
        RectTransform miniRotator, miniImage, northMarker, bigPanel;   // mapa grande: HudMapa.cs
        /// <summary>Tem menu/mapa/pausa aberto agora? (atualizado no Update). A câmera do PC usa para o cursor.</summary>
        public static bool UiBloqueia;
        const float MiniMeters = 260f;   // lado do minimapa em metros com zoom 1 (HudMinimapa.cs)

        // pausa / dica
        GameObject pausePanel;
        Text colorBtnText, soundBtnText, motoBtnText;
        CanvasGroup hintGroup;
        int colorIndex;
        float odometer, topSpeed, hintTimer = 9f;

        /// <summary>Cores do menu. A cor de fábrica de cada moto é uma delas (KxGame.IndiceCorDeFabrica).</summary>
        public static readonly (string nome, Color cor)[] Cores =
        {
            ("Azul Yamaha", new Color(0.02f, 0.13f, 0.62f)), ("Preto", new Color(0.02f, 0.02f, 0.025f)),
            ("Branco", new Color(0.9f, 0.9f, 0.92f)), ("Vermelho", new Color(0.6f, 0.02f, 0.02f)),
            ("Amarelo", new Color(0.9f, 0.65f, 0.02f)), ("Verde", new Color(0.05f, 0.4f, 0.12f)),
            ("Cinza Grafite", new Color(0.12f, 0.13f, 0.14f)),
            ("Azul Honda", new Color(0.01f, 0.07f, 0.5f)), ("Azul Marinho", new Color(0.07f, 0.1f, 0.24f)),
            ("Azul Perolizado", new Color(0.012f, 0.030f, 0.30f)), ("Vermelho Perolizado", new Color(0.46f, 0.008f, 0.012f)), ("Preto Metálico", new Color(0.018f, 0.019f, 0.022f)),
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
            KxPrefsControles.Carregar();
            KxSomMix.Aplicar();                  // volume geral/mudo salvos (antes era feito ao montar o menu de som)         // joystick, direção, câmera (Configurações > Controles/Câmera)
            Transform hudArea = CreateHudSafeArea(canvas);
            if (mapTex != null) BuildMinimapa(hudArea);   // minimapa quadrado (HudMinimapa.cs)
            // o painel de viagem (distância, velocidade máxima e hora) embaixo da carteira foi removido
            BuildSpeedo(hudArea);
            BuildNewHud(hudArea);
            // A faixa de ajuda inicial não aparece no design solicitado.
            // Para reativá-la no futuro, descomente a próxima linha.
            // BuildHint(canvas);
            if (mapTex != null) BuildBigMap(canvas);
            BuildPause(canvas);        // menu de configurações em tela cheia (HudConfig.cs)
            EmbutirMapaNoMenu();       // o mapa grande vira a coluna da direita do menu
            BuildGraphics(canvas);
            BuildLayoutEditor(canvas);
            BuildOnlinePanel(canvas);
            BuildLocalPanel(canvas);   // garagem / oficina (HudLocais.cs)
            BuildMolejo(canvas);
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

        Button alertaTeclaBtn; bool alertaRebind;
        void RefreshTeclaAlerta()
        {
            if (alertaTeclaBtn != null) alertaTeclaBtn.GetComponentInChildren<Text>().text = alertaRebind ? "APERTE A NOVA TECLA (ESC CANCELA)" : "PISCA-ALERTA:  " + KxMotoEletronica.TeclaAlerta.ToString().ToUpperInvariant() + "   ·   TROCAR TECLA";
        }
        /// <summary>Captura a nova tecla do pisca-alerta. Tecla que o jogo já usa é recusada.</summary>
        void UpdateTeclaAlerta(Keyboard kb)
        {
            if (!alertaRebind) return;
            if (kb == null || pausePanel == null || !pausePanel.activeSelf) { alertaRebind = false; RefreshTeclaAlerta(); return; }
            foreach (var k in kb.allKeys)
            {
                if (k == null || !k.wasPressedThisFrame) continue;
                if (k != kb.escapeKey)
                {
                    if (!KxMotoEletronica.TeclaLivre(k.keyCode)) { Toast("Essa tecla já é usada no jogo"); return; }
                    KxMotoEletronica.TeclaAlerta = k.keyCode;
                }
                alertaRebind = false; RefreshTeclaAlerta(); return;
            }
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
                { "Honda CG 160 Fan 2025", "As Mods · autorização de uso a confirmar" },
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
            if (creditosBox != null && hudSafeRoot != null)
            {
                var a = hudSafeRoot.rect.size; float k = Mathf.Min(1f, (a.x - 60f) / 1300f, (a.y - 40f) / 820f);
                creditosBox.localScale = new Vector3(k, k, 1f); creditosBox.anchoredPosition = hudSafeRoot.localPosition;
            }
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

        void NextColor()
        {
            colorIndex = (colorIndex + 1) % Cores.Length;
            CorPrincipal(colorIndex);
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
            if (soundBtnText != null) soundBtnText.text = KxSomMix.Mudo ? "SOM:  DESLIGADO" : "SOM";
        }

        /// <summary>
        /// Menu aberto (pausa, gráficos, garagem/oficina, mapa grande): o HUD de jogo some (com um esmaecer rápido) e
        /// deixa de receber toques, para não aparecer por baixo nem roubar cliques; nos Gráficos a pausa também some.
        /// Personalizar HUD continua mostrando o HUD.
        /// </summary>
        void MenusPorCima()
        {
            bool cobre = !layoutEditing && (MenuAberto || LocalOpen);
            if (hudGroup != null)
            {
                float alvo = cobre ? 0f : hudAlpha;
                if (!Mathf.Approximately(hudGroup.alpha, alvo)) hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, alvo, Time.unscaledDeltaTime * 8f);
                hudGroup.blocksRaycasts = !cobre;
                hudGroup.interactable = !cobre;
            }
            AtualizarMenuConfig();   // HudConfig.cs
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
            bool gravandoTecla = alertaRebind; UpdateTeclaAlerta(kb);
            if (kb != null && !gravandoTecla)
            {
                if (kb.escapeKey.wasPressedThisFrame && CodigoOpen) CloseCodigo();   // Esc fecha o código do local
                else if (kb.escapeKey.wasPressedThisFrame && LocalOpen) CloseLocalPanel();   // Esc fecha a garagem/oficina
                else if (kb.escapeKey.wasPressedThisFrame && OnlineOpen) CloseOnlinePanel();   // Esc fecha o painel de amigos
                else if (kb.escapeKey.wasPressedThisFrame && BigMapOpen) CloseBigMap();   // Esc fecha o mapa grande
                else if (kb.escapeKey.wasPressedThisFrame && layoutEditing) EndLayoutEdit();   // Esc salva o HUD e volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && GraphicsOpen) CloseGraphics();   // Esc no menu de gráficos volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && CreditosOpen) CloseCreditos();   // Esc nos créditos volta para a pausa
                else if (kb.escapeKey.wasPressedThisFrame && SomOpen) CloseSom();
                else if (kb.escapeKey.wasPressedThisFrame && MolejoOpen) CloseMolejo();
                else if (kb.escapeKey.wasPressedThisFrame && VozOpen) CloseVoz();   // Esc fecha o menu de voz (volta para os amigos)
                else if (!layoutEditing && !OnlineOpen && !VozOpen && !SomOpen && !MolejoOpen && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) TogglePause();
                if (kb.tabKey.wasPressedThisFrame && !OnlineOpen && !MolejoOpen && !layoutEditing) ToggleBigMap();
                // L: mesmo que o botão LOCAL (no PC o mouse fica travado durante o jogo)
                if (kb.lKey.wasPressedThisFrame && !MolejoOpen && !layoutEditing) { if (CodigoOpen) CloseCodigo(); else OpenCodigo(); }
            }
            // Algum menu/mapa/pausa aberto? A câmera usa isso no PC para liberar ou travar o cursor do mouse.
            // Segurar Alt no PC também solta o mouse para clicar nos botões do HUD.
            UiBloqueia = MenuAberto || CodigoOpen || LocalOpen || OnlineOpen || BigMapOpen || GraphicsOpen || VozOpen || SomOpen || MolejoOpen || layoutEditing || Time.timeScale == 0f
                || (kb != null && (kb.leftAltKey.isPressed || kb.rightAltKey.isPressed));
            UpdateVoz();   // regravar a tecla de falar (HudVoz.cs)
            UpdateFps();
            UpdateHudSafeArea();
            AjustarCentralMolejo();
            MenusPorCima();
            UpdateEstados();   // a pé / pilotando / garupa / menus (HudEstados.cs)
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

            if (Time.timeScale > 0f)
            {
                // continuam medidos (podem servir a outros sistemas), mas não aparecem mais no HUD
                odometer += Mathf.Abs(moto.ForwardSpeed) * Time.deltaTime;
                topSpeed = Mathf.Max(topSpeed, moto.SpeedKmh);
            }
            AtualizarPainel();      // velocidade, giro, marcha (HudNovo.cs)
            AtualizarMinimapa();    // HudMinimapa.cs
        }
    }

    /// <summary>Recebe um toque/clique em um elemento da interface.</summary>
    public class TapHandler : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public Action onTap;
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData e) => onTap?.Invoke();
    }
}
