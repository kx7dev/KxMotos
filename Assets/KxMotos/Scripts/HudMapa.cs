using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Mapa grande estilo aplicativo de mapas (Tab ou toque no minimapa):
    ///  - tela cheia, arrasta com o dedo/mouse, zoom com dois dedos, roda do mouse ou botões + e −;
    ///  - nomes das ruas, praças e bairros (aparecem conforme o zoom), escala em metros e legenda;
    ///  - você (seta azul) e os amigos do modo online (bolinhas laranja com o nome);
    ///  - toque no mapa marca um destino: a rota pelas ruas (GPS) aparece no mapa e no minimapa,
    ///    e embaixo do minimapa aparecem o nome da rua e o próximo aviso ("Vire à direita na ...").
    /// </summary>
    public partial class Hud
    {
        // ------------------------------------------------------------------ estado do mapa grande
        RectTransform mapView, mapContent, mapLabelLayer, mapRouteLayer, mapFriendLayer, mapSafe, mapPlayer, mapPinRt, mapCard, mapDestRt;
        RectTransform mapScaleBar; Text mapScaleText;
        Text mapStreetText, mapCenterIcon;
        GameObject mapHint, mapDestCard;
        Text mapDestTitle, mapDestInfo;
        float mapZoom = 2.6f, mapZoomTarget = 2.6f, mapZoomMin = 1f, mapZoomMax = 5f, mapLaidZoom = -1f;
        Vector2 mapFocus;
        bool mapFollow = true, mapOpenedOnce;
        bool mapPinching; float pinchDist0, pinchZoom0, mapNoTapUntil; Vector2 pinchWorld;
        const float MapDefaultZoom = 2.6f;

        struct MapLabel { public RectTransform rt; public Vector2 world; public float minZoom, maxZoom; }
        readonly List<MapLabel> mapLabels = new List<MapLabel>();
        readonly List<RectTransform> mapFriendDots = new List<RectTransform>();
        readonly List<Text> mapFriendNames = new List<Text>();

        // ------------------------------------------------------------------ destino / GPS
        bool hasWaypoint, routeDirty;
        Vector3 waypoint;
        readonly List<Vector2> routePts = new List<Vector2>();
        float routeLen, routeTimer;
        string waypointName = "";

        class RoutePass
        {
            public Transform layer; public float width; public Color color;
            public readonly List<RectTransform> segs = new List<RectTransform>();
            public readonly List<RectTransform> dots = new List<RectTransform>();
        }
        RoutePass bigGlow, bigUnder, bigOver, miniUnder, miniOver;
        RectTransform mapPulse; Image mapPulseImg;

        // embaixo do minimapa
        RectTransform miniPin, streetPill, navCard;
        Text streetPillText, navDist, navText, navIcon;
        string lastStreet = null;

        static Sprite sPin;
        static readonly Color RouteDark = new Color(0.1f, 0.4f, 0.82f);
        static readonly Color RouteLight = new Color(0.27f, 0.58f, 1f);
        static readonly Color MapLabelColor = new Color(1f, 1f, 1f, 0.97f);
        static readonly Color ParkLabelColor = new Color(0.82f, 1f, 0.66f);
        static readonly Color DistrictColor = new Color(1f, 1f, 1f, 0.88f);
        static readonly Color MapHalo = new Color(0.02f, 0.04f, 0.05f, 0.85f);
        static readonly Color GlassColor = new Color(0.04f, 0.06f, 0.09f, 0.86f);
        static Sprite sVignette;
        static readonly Color NavBlue = new Color(0.07f, 0.36f, 0.8f, 0.94f);

        // ícones (fonte Material Icons)
        const char NavLeft = '', NavRight = '', NavAhead = '', NavUturn = '', NavFlag = '';
        const char MapIcAdd = '', MapIcRemove = '', MapIcMyLocation = '', MapIcClose = '', MapIcPlace = '';

        bool BigMapOpen => bigPanel != null && bigPanel.gameObject.activeSelf;

        // ================================================================== sprites
        static void MakeMapSprites()
        {
            if (sPin != null) return;
            // alfinete vermelho com borda branca e bolinha branca no meio; a ponta fica embaixo (pivô em y = 3/96)
            sPin = Gen(96, (x, y) =>
            {
                const float cy = 14f, r = 28f, tipY = -45f;
                float D = cy - tipY;
                float sa = r / D, ca = Mathf.Sqrt(1f - sa * sa);
                float dc = Mathf.Sqrt(x * x + (y - cy) * (y - cy));
                float dCircle = dc - r;
                float dCone = Mathf.Abs(x) * ca - (y - tipY) * sa;
                float yt = tipY + D * ca * ca;                      // altura em que a borda encosta no círculo
                float d = Mathf.Min(dCircle, Mathf.Max(dCone, Mathf.Max(y - yt, tipY - y)));
                float outer = Mathf.Clamp01(0.5f - d);
                float inner = Mathf.Clamp01(0.5f - (d + 4.5f));
                float dot = Mathf.Clamp01(0.5f - (dc - 10f));
                var c = Color.Lerp(Color.white, new Color(0.87f, 0.2f, 0.16f), inner);
                c = Color.Lerp(c, Color.white, dot);
                c.a = outer;
                return c;
            });
        }

        // ================================================================== montagem do mapa grande
        void BuildBigMap(Transform canvas)
        {
            MakeMapSprites();
            bigPanel = Rect(canvas, "MapaGrande", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(bigPanel);
            // camada própria: arrastar o mapa não obriga o resto do HUD a ser redesenhado
            bigPanel.gameObject.AddComponent<Canvas>();
            bigPanel.gameObject.AddComponent<GraphicRaycaster>();
            var bg = bigPanel.gameObject.AddComponent<Image>();
            bg.color = CityMap.ForestColor;

            // área que recebe os toques (arrastar, pinça, roda do mouse, marcar destino)
            mapView = Rect(bigPanel, "Visao", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(mapView);
            var hit = mapView.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            mapView.gameObject.AddComponent<RectMask2D>();
            mapView.gameObject.AddComponent<MapaInput>().hud = this;

            mapContent = Rect(mapView, "Conteudo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * mapSize);
            var raw = mapContent.gameObject.AddComponent<RawImage>();
            raw.texture = mapTex; raw.raycastTarget = false;

            mapRouteLayer = Layer(mapContent, "Rota");
            var routeGlow = Layer(mapRouteLayer, "Brilho");
            var routeUnder = Layer(mapRouteLayer, "Borda");
            var routeOver = Layer(mapRouteLayer, "Linha");
            bigGlow = new RoutePass { layer = routeGlow, width = 30f, color = new Color(RouteLight.r, RouteLight.g, RouteLight.b, 0.28f) };
            bigUnder = new RoutePass { layer = routeUnder, width = 14f, color = RouteDark };
            bigOver = new RoutePass { layer = routeOver, width = 8.5f, color = RouteLight };
            mapLabelLayer = Layer(mapContent, "Nomes");
            var markers = Layer(mapContent, "Marcadores");
            mapFriendLayer = Layer(markers, "Amigos");

            BuildMapLabels();
            BuildServiceMapMarkers();

            // alfinete do destino
            mapPinRt = Layer(markers, "Destino");
            var pinShadow = Img(mapPinRt, sGlow, new Vector2(0f, 0f), new Vector2(30f, 12f), new Color(0f, 0f, 0f, 0.45f));
            pinShadow.raycastTarget = false;
            var pin = Img(mapPinRt, sPin, Vector2.zero, new Vector2(60f, 60f), Color.white);
            pin.rectTransform.pivot = new Vector2(0.5f, 3f / 96f);
            pin.rectTransform.anchoredPosition = Vector2.zero;
            mapPinRt.gameObject.SetActive(false);

            // você
            mapPlayer = Layer(markers, "Voce");
            mapPulseImg = Img(mapPlayer, sRing, Vector2.zero, new Vector2(60f, 60f), Accent);
            mapPulse = mapPulseImg.rectTransform;
            Img(mapPlayer, sGlow, Vector2.zero, new Vector2(84f, 84f), new Color(Accent.r, Accent.g, Accent.b, 0.45f));
            Img(mapPlayer, sCircle, Vector2.zero, new Vector2(44f, 44f), Color.white);
            Img(mapPlayer, sArrow, new Vector2(0f, 1f), new Vector2(30f, 34f), Accent);

            // vinheta: bordas um pouco mais escuras, deixa o centro em destaque
            if (sVignette == null)
                sVignette = Gen(128, (x, y) =>
                {
                    float d = Mathf.Sqrt(x * x + y * y) / 90.5f;
                    float a = Mathf.Clamp01((d - 0.45f) / 0.55f);
                    return new Color(0f, 0.02f, 0.03f, a * a * 0.6f);
                });
            var vig = Rect(bigPanel, "Vinheta", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(vig);
            var vimg = vig.gameObject.AddComponent<Image>();
            vimg.sprite = sVignette; vimg.raycastTarget = false;

            // ---------- interface por cima do mapa (dentro da área segura do iPhone)
            mapSafe = Rect(bigPanel, "AreaSegura", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(mapSafe);

            // cartão do título: MAPA + rua onde você está
            mapCard = Rect(mapSafe, "Titulo", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -46f), new Vector2(460f, 96f));
            var cbg = mapCard.gameObject.AddComponent<Image>();
            Glass(cbg);   // bloqueia o toque: não marca destino embaixo do cartão
            LeftText(Icon(mapCard, MapIcPlace, 44, Vector2.zero, Accent), new Vector2(18f, 0f));
            LeftText(Txt(mapCard, "MAPA DA CIDADE", fontBold, 30, Vector2.zero, TextAnchor.MiddleLeft, Color.white, 400f), new Vector2(82f, 17f));
            mapStreetText = LeftText(Txt(mapCard, "", fontSemi, 23, Vector2.zero, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.75f), 600f), new Vector2(82f, -19f));

            // botões da direita
            mapCloseBtn = MapButton(new Vector2(1f, 1f), new Vector2(-68f, -60f), MapIcClose, CloseBigMap).transform.parent.gameObject;
            MapButton(new Vector2(1f, 0.5f), new Vector2(-68f, 128f), MapIcAdd, () => ZoomButton(1.6f));
            MapButton(new Vector2(1f, 0.5f), new Vector2(-68f, 40f), MapIcRemove, () => ZoomButton(1f / 1.6f));
            mapCenterIcon = MapButton(new Vector2(1f, 0.5f), new Vector2(-68f, -62f), MapIcMyLocation, CenterOnPlayer);

            // dica (sem destino)
            var hint = Rect(mapSafe, "Dica", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(560f, 58f));
            var hbg = hint.gameObject.AddComponent<Image>();
            Glass(hbg);
            Txt(hint, "Toque no mapa para marcar um destino", fontSemi, 25, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 540f);
            mapHint = hint.gameObject;

            // cartão do destino: nome, distância, tempo, IR e limpar
            var dc = Rect(mapSafe, "Destino", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(660f, 108f));
            var dbg = dc.gameObject.AddComponent<Image>();
            Glass(dbg);
            var dpin = Img(dc, sPin, Vector2.zero, new Vector2(52f, 52f), Color.white);
            dpin.rectTransform.anchorMin = dpin.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            dpin.rectTransform.anchoredPosition = new Vector2(44f, 2f);
            mapDestTitle = LeftText(Txt(dc, "", fontBold, 29, Vector2.zero, TextAnchor.MiddleLeft, Color.white, 380f), new Vector2(84f, 18f));
            mapDestInfo = LeftText(Txt(dc, "", fontSemi, 24, Vector2.zero, TextAnchor.MiddleLeft, new Color(0.62f, 0.8f, 1f), 380f), new Vector2(84f, -20f));
            var go = Rect(dc, "Ir", new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-82f, 0f), new Vector2(128f, 70f));
            var gbg = go.gameObject.AddComponent<Image>(); Sliced(gbg, 0.45f); gbg.color = Accent;
            Txt(go, "IR", fontBold, 32, new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, 120f);
            Click(go, CloseBigMap);
            var clr = Rect(dc, "Limpar", new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-196f, 0f), new Vector2(70f, 70f));
            var lbg = clr.gameObject.AddComponent<Image>(); Sliced(lbg, 0.45f); lbg.color = new Color(1f, 1f, 1f, 0.12f);
            Icon(clr, MapIcClose, 38, Vector2.zero, Color.white);
            Click(clr, ClearWaypoint);
            mapDestCard = dc.gameObject; mapDestRt = dc;
            mapDestCard.SetActive(false);

            // legenda
            var legend = CityMap.Legend;
            // legenda logo abaixo do título (embaixo ficam o cartão do destino e a escala)
            var leg = Rect(mapSafe, "Legenda", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -156f), new Vector2(196f, legend.Length * 34f + 22f));
            var lgb = leg.gameObject.AddComponent<Image>();
            Glass(lgb);
            for (int i = 0; i < legend.Length; i++)
            {
                float y = (legend.Length - 1) * 17f - i * 34f;
                var sw = Img(leg, sRound, new Vector2(-66f, y), new Vector2(24f, 24f), legend[i].cor);
                Img(sw.transform, sRoundBorder, Vector2.zero, new Vector2(24f, 24f), new Color(0f, 0f, 0f, 0.35f));
                LeftText(Txt(leg, legend[i].nome, fontSemi, 23, Vector2.zero, TextAnchor.MiddleLeft, Color.white, 160f), new Vector2(54f, y));
            }

            // escala (ex.: 100 m)
            var sc = Rect(mapSafe, "Escala", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(240f, 50f));
            mapScaleBar = Rect(sc, "Barra", new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(100f, 7f));
            var bar = mapScaleBar.gameObject.AddComponent<Image>();
            bar.color = new Color(0.22f, 0.24f, 0.28f); bar.raycastTarget = false;
            mapScaleBar.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.9f);
            foreach (float ax in new[] { 0f, 1f })
            {
                var tick = Rect(mapScaleBar, "Marca", new Vector2(ax, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(4f, 18f));
                var ti = tick.gameObject.AddComponent<Image>();
                ti.color = bar.color; ti.raycastTarget = false;
            }
            mapScaleText = MapText(sc, "100 m", fontBold, 22, MapLabelColor);
            var st = mapScaleText.rectTransform;
            st.anchorMin = st.anchorMax = new Vector2(1f, 0f); st.pivot = new Vector2(1f, 0f);
            st.anchoredPosition = new Vector2(0f, 20f);
            mapScaleText.alignment = TextAnchor.LowerRight;

            bigPanel.gameObject.SetActive(false);
        }

        /// <summary>Cartão de vidro escuro com borda clara fina (mesmo estilo dos botões).</summary>
        void Glass(Image bg)
        {
            Sliced(bg, 0.45f); bg.color = GlassColor;
            var rt = Rect(bg.transform, "Borda", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Stretch(rt);
            var b = rt.gameObject.AddComponent<Image>();
            b.sprite = sBorder9; b.type = Image.Type.Sliced; b.pixelsPerUnitMultiplier = 1f / 0.45f;
            b.color = new Color(1f, 1f, 1f, 0.18f); b.raycastTarget = false;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        RectTransform Layer(Transform parent, string name) =>
            Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        /// <summary>Texto preso pela esquerda do pai, a partir de "pos".</summary>
        static T LeftText<T>(T g, Vector2 pos) where T : Graphic
        {
            var rt = g.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            return g;
        }

        Text MapButton(Vector2 anchor, Vector2 pos, char icon, System.Action a)
        {
            var b = SquareButton(mapSafe, anchor, pos, new Vector2(84f, 76f), out var bg);
            bg.color = GlassColor;
            var t = Icon(b, icon, 44, Vector2.zero, Color.white);
            Click(b, a);
            return t;
        }

        /// <summary>Nome no mapa: texto escuro com contorno branco (como nos aplicativos de mapa).</summary>
        Text MapText(Transform parent, string s, Font f, int size, Color c)
        {
            var rt = Rect(parent, "Nome", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10f, size * 1.3f));
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f; t.text = s; t.fontSize = size; t.color = c; t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false; t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = MapHalo; o.effectDistance = new Vector2(1.6f, -1.6f);
            rt.sizeDelta = new Vector2(t.preferredWidth + 8f, size * 1.3f);   // para o recorte da tela saber o tamanho real
            return t;
        }

        void AddMapLabel(string s, Vector2 world, Font f, int size, Color c, float minZoom, float maxZoom, bool vertical = false)
        {
            var t = MapText(mapLabelLayer, s, f, size, c);
            if (vertical) t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // rua norte-sul: lê de baixo para cima
            mapLabels.Add(new MapLabel { rt = t.rectTransform, world = world, minZoom = minZoom, maxZoom = maxZoom });
        }

        void BuildMapLabels()
        {
            if (!CityMap.HasGrid) return;
            int lines = CityMap.Lines;
            float pitch = lines > 1 ? CityMap.LinePos(1) - CityMap.LinePos(0) : 0f;
            // ruas: um nome no meio de cada quarteirão; de longe só metade deles (em xadrez, para não amontoar)
            for (int k = 0; k < lines; k++)
                for (int j = 0; j < lines - 1; j++)
                {
                    float a = CityMap.LinePos(k), b = CityMap.LinePos(j) + pitch * 0.5f;
                    string nx = CityMap.NameX(k), nz = CityMap.NameZ(k);
                    bool avX = nx.StartsWith("Av."), avZ = nz.StartsWith("Av.");
                    float mx = (j + k) % 2 == 1 ? 1.75f : 2.6f, mz = (j + k) % 2 == 0 ? 1.75f : 2.6f;
                    // avenidas: duas placas por avenida aparecem até com o mapa todo na tela
                    bool keyBlock = j == 1 || j == lines - 3;
                    if (avX && keyBlock) mx = 0f;
                    if (avZ && keyBlock) mz = 0f;
                    AddMapLabel(nx, new Vector2(a, b), avX ? fontBold : fontSemi, avX ? 21 : 19, MapLabelColor, mx, 99f, true);
                    AddMapLabel(nz, new Vector2(b, a), avZ ? fontBold : fontSemi, avZ ? 21 : 19, MapLabelColor, mz, 99f);
                }
            // praças e lugares
            foreach (var p in CityMap.Places)
            {
                if (p.big) AddMapLabel(p.name, p.pos + new Vector2(0f, -pitch * 0.5f), fontBold, 32, DistrictColor, 0f, 1.75f);
                else AddMapLabel(p.name, p.pos + new Vector2(0f, -11f), fontBold, 21, ParkLabelColor, 1.3f, 99f);
            }
            // bairros (só de longe, nas esquinas, onde não há outros nomes)
            if (lines >= 9)
            {
                AddMapLabel("VILA NOVA", new Vector2(CityMap.LinePos(2), CityMap.LinePos(6)), fontBold, 29, DistrictColor, 0f, 1.75f);
                AddMapLabel("JARDIM AMÉRICA", new Vector2(CityMap.LinePos(6), CityMap.LinePos(6)), fontBold, 29, DistrictColor, 0f, 1.75f);
                AddMapLabel("VILA RICA", new Vector2(CityMap.LinePos(2), CityMap.LinePos(2)), fontBold, 29, DistrictColor, 0f, 1.75f);
                AddMapLabel("JARDIM EUROPA", new Vector2(CityMap.LinePos(6), CityMap.LinePos(2)), fontBold, 29, DistrictColor, 0f, 1.75f);
            }
        }

        // ---------- partes do GPS que ficam no minimapa (chamado no fim do BuildRoundMinimap)
        void BuildMiniExtras(RectTransform frame)
        {
            MakeMapSprites();
            if (miniImage != null)
            {
                var under = Layer(miniImage, "RotaBorda");
                var over = Layer(miniImage, "RotaLinha");
                miniUnder = new RoutePass { layer = under, width = 8f, color = RouteDark };
                miniOver = new RoutePass { layer = over, width = 5f, color = RouteLight };
            }
            if (miniRotator != null)
            {
                var pin = Img(miniRotator.parent, sPin, Vector2.zero, new Vector2(34f, 34f), Color.white);
                pin.rectTransform.pivot = new Vector2(0.5f, 3f / 96f);
                miniPin = pin.rectTransform;
                miniPin.gameObject.SetActive(false);
            }

            // nome da rua embaixo do minimapa
            streetPill = Rect(frame, "Rua", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(-MiniSize / 2f + 4f, -MiniSize / 2f - 20f), new Vector2(200f, 44f));
            var sbg = streetPill.gameObject.AddComponent<Image>();
            Sliced(sbg, 0.5f); sbg.color = DarkPanel; sbg.raycastTarget = false;
            streetPillText = LeftText(Txt(streetPill, "", fontBold, 24, Vector2.zero, TextAnchor.MiddleLeft, Color.white, 600f), new Vector2(18f, 1f));
            streetPill.gameObject.SetActive(false);

            // próximo aviso do GPS
            navCard = Rect(frame, "GPS", new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(-MiniSize / 2f + 4f, -MiniSize / 2f - 72f), new Vector2(360f, 84f));
            var nbg = navCard.gameObject.AddComponent<Image>();
            Sliced(nbg, 0.5f); nbg.color = NavBlue; nbg.raycastTarget = false;
            navIcon = LeftText(Icon(navCard, NavAhead, 50, Vector2.zero, Color.white), new Vector2(10f, 0f));
            navDist = LeftText(Txt(navCard, "", fontBold, 34, Vector2.zero, TextAnchor.MiddleLeft, Color.white, 500f), new Vector2(84f, 15f));
            navText = LeftText(Txt(navCard, "", fontSemi, 22, Vector2.zero, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.9f), 600f), new Vector2(84f, -20f));
            navCard.gameObject.SetActive(false);
        }

        // ================================================================== abrir / fechar
        // O mapa grande mora dentro do menu de configurações (HudConfig.cs): abrir = menu com o mapa expandido.
        void ToggleBigMap() { if (BigMapOpen && cfgMapaExpandido) CloseBigMap(); else OpenBigMap(); }
        void OpenBigMap() => AbrirMapaGrande();
        /// <summary>Fecha o mapa (e o menu em que ele está): botão IR do destino, Esc, Tab.</summary>
        void CloseBigMap() { if (MenuAberto) FecharMenu(); else EsconderMapaInterno(); }
        GameObject mapCloseBtn;

        void MostrarMapaInterno()
        {
            if (bigPanel == null) return;
            bigPanel.gameObject.SetActive(true);
            Vector2 view = mapView.rect.size;
            float sf = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
            mapZoomMin = Mathf.Max(0.3f, Mathf.Min(view.x, view.y) / mapSize);       // a cidade inteira cabe na tela
            float texelsPerMeter = mapTex != null ? mapTex.width / mapSize : 2f;
            mapZoomMax = Mathf.Clamp(texelsPerMeter * 2.2f / Mathf.Max(sf, 0.1f), 3f, 6f);   // sem ampliar demais a imagem
            if (!mapOpenedOnce) { mapOpenedOnce = true; mapZoom = mapZoomTarget = MapDefaultZoom; }
            mapZoom = mapZoomTarget = Mathf.Clamp(mapZoom, mapZoomMin, mapZoomMax);
            mapFollow = true;
            mapLaidZoom = -1f;
            mapPinching = false;
            mapNoTapUntil = Time.unscaledTime + 0.2f;   // o toque que abriu o mapa não marca destino
            if (hasWaypoint) routeDirty = true;
        }

        void EsconderMapaInterno() { if (bigPanel != null) bigPanel.gameObject.SetActive(false); }

        // ================================================================== entrada (chamada pelo MapaInput)
        Vector2 ViewLocal(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(mapView, screen, null, out var l);
            return l;
        }

        Vector2 ScreenToMap(Vector2 screen) => mapFocus + ViewLocal(screen) / mapZoom;

        static int PressedTouches()
        {
            var ts = Touchscreen.current;
            if (ts == null) return 0;
            int n = 0;
            for (int i = 0; i < ts.touches.Count; i++) if (ts.touches[i].press.isPressed) n++;
            return n;
        }

        internal void MapDrag(PointerEventData e)
        {
            if (!BigMapOpen || mapPinching || PressedTouches() >= 2) return;
            Vector2 d = ViewLocal(e.position) - ViewLocal(e.position - e.delta);
            mapFocus -= d / mapZoom;
            mapFollow = false;
        }

        internal void MapScroll(PointerEventData e)
        {
            float s = e.scrollDelta.y;
            if (!BigMapOpen || Mathf.Abs(s) < 0.001f) return;
            ZoomAt(e.position, s > 0f ? 1.25f : 0.8f);
        }

        void ZoomAt(Vector2 screen, float f)
        {
            Vector2 w = ScreenToMap(screen);
            mapZoom = mapZoomTarget = Mathf.Clamp(mapZoom * f, mapZoomMin, mapZoomMax);
            if (!mapFollow) mapFocus = w - ViewLocal(screen) / mapZoom;   // o ponto embaixo do mouse fica parado
        }

        void ZoomButton(float f) => mapZoomTarget = Mathf.Clamp(mapZoomTarget * f, mapZoomMin, mapZoomMax);

        void CenterOnPlayer()
        {
            mapFollow = true;
            if (mapZoomTarget < 2f) mapZoomTarget = Mathf.Clamp(MapDefaultZoom, mapZoomMin, mapZoomMax);
        }

        internal void MapTap(PointerEventData e)
        {
            if (!BigMapOpen || e.dragging || mapPinching || Time.unscaledTime < mapNoTapUntil) return;
            if ((e.position - e.pressPosition).sqrMagnitude > 24f * 24f) return;
            Vector2 tap = ViewLocal(e.position);
            if (hasWaypoint)
            {
                // tocar no alfinete tira o destino
                Vector2 pin = (new Vector2(waypoint.x, waypoint.z) - mapFocus) * mapZoom + new Vector2(0f, 26f);
                if ((tap - pin).magnitude < 42f) { ClearWaypoint(); return; }
            }
            SetWaypoint(mapFocus + tap / mapZoom);
        }

        void MapPinch()
        {
            var ts = Touchscreen.current;
            int n = 0; Vector2 a = default, b = default;
            if (ts != null)
                for (int i = 0; i < ts.touches.Count; i++)
                {
                    var t = ts.touches[i];
                    if (!t.press.isPressed) continue;
                    if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
                    n++;
                }
            if (n < 2) { mapPinching = false; return; }
            Vector2 mid = (a + b) * 0.5f;
            float d = Mathf.Max(10f, (a - b).magnitude);
            if (!mapPinching)
            {
                mapPinching = true; pinchDist0 = d; pinchZoom0 = mapZoom;
                pinchWorld = ScreenToMap(mid); mapFollow = false;
            }
            mapZoom = mapZoomTarget = Mathf.Clamp(pinchZoom0 * d / pinchDist0, mapZoomMin, mapZoomMax);
            mapFocus = pinchWorld - ViewLocal(mid) / mapZoom;   // o ponto entre os dedos acompanha os dedos
            mapNoTapUntil = Time.unscaledTime + 0.35f;
        }

        // ================================================================== destino
        void SetWaypoint(Vector2 w)
        {
            if (!CityMap.HasGrid) return;
            float L = CityMap.GridHalf + CityMap.StreetWidth * 0.5f;
            if (Mathf.Abs(w.x) > L + 45f || Mathf.Abs(w.y) > L + 45f) { Toast("Marque um ponto dentro da cidade"); return; }
            w.x = Mathf.Clamp(w.x, -L, L); w.y = Mathf.Clamp(w.y, -L, L);
            waypoint = new Vector3(w.x, 0f, w.y);
            hasWaypoint = true; routeDirty = true; routeTimer = 0f;
            Vector2 street = CityMap.SnapToStreet(waypoint);
            waypointName = CityMap.PlaceNear(w, 46f) ?? CityMap.StreetAt(new Vector3(street.x, 0f, street.y));
            if (mapDestTitle != null)
            {
                mapDestTitle.text = waypointName;
                float tw = Mathf.Max(mapDestTitle.preferredWidth, 230f);
                mapDestRt.sizeDelta = new Vector2(Mathf.Clamp(tw + 84f + 260f, 600f, 1060f), 108f);
            }
        }

        void ClearWaypoint()
        {
            hasWaypoint = false;
            routePts.Clear();
            routeLen = 0f;
            DrawPass(bigGlow, routePts, 1f); DrawPass(bigUnder, routePts, 1f); DrawPass(bigOver, routePts, 1f);
            DrawPass(miniUnder, routePts, 1f); DrawPass(miniOver, routePts, 1f);
            if (mapPinRt != null) mapPinRt.gameObject.SetActive(false);
            if (miniPin != null) miniPin.gameObject.SetActive(false);
            if (navCard != null) navCard.gameObject.SetActive(false);
            if (mapDestCard != null) mapDestCard.SetActive(false);
            if (mapHint != null) mapHint.SetActive(true);
        }

        /// <summary>Desenha a rota com retângulos (trechos) e bolinhas (esquinas), reaproveitando os objetos.</summary>
        void DrawPass(RoutePass rp, List<Vector2> pts, float scale)
        {
            if (rp == null) return;
            int ns = pts.Count >= 2 ? pts.Count - 1 : 0, nd = pts.Count >= 2 ? pts.Count : 0;
            while (rp.segs.Count < ns) rp.segs.Add(Img(rp.layer, null, Vector2.zero, Vector2.one, rp.color).rectTransform);
            while (rp.dots.Count < nd) rp.dots.Add(Img(rp.layer, sCircle, Vector2.zero, Vector2.one, rp.color).rectTransform);
            for (int i = 0; i < rp.segs.Count; i++)
            {
                var rt = rp.segs[i];
                bool on = i < ns;
                if (rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
                if (!on) continue;
                Vector2 a = (pts[i] - mapCenter) * scale, b = (pts[i + 1] - mapCenter) * scale, d = b - a;
                rt.anchoredPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(d.magnitude, rp.width);
                rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < rp.dots.Count; i++)
            {
                var rt = rp.dots[i];
                bool on = i < nd;
                if (rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
                if (!on) continue;
                rt.anchoredPosition = (pts[i] - mapCenter) * scale;
                rt.sizeDelta = new Vector2(rp.width, rp.width);
            }
        }

        static string FormatDist(float m)
        {
            if (m < 1000f) return Mathf.Max(10, Mathf.RoundToInt(m / 10f) * 10) + " m";
            return (m / 1000f).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " km";
        }

        static string FormatEta(float m)
        {
            float min = m / (40f / 3.6f) / 60f;   // média de 40 km/h na cidade
            return Mathf.Max(1, Mathf.CeilToInt(min)) + " min";
        }

        // ================================================================== atualização (todo quadro, chamado pelo Hud.Update)
        void UpdateMapa(Transform who)
        {
            Vector3 p = who.position;
            float yaw = who.eulerAngles.y;

            // GPS: refaz a rota algumas vezes por segundo
            if (hasWaypoint)
            {
                routeTimer -= Time.unscaledDeltaTime;
                if (routeTimer <= 0f || routeDirty)
                {
                    routeTimer = 0.35f; routeDirty = false;
                    routeLen = CityMap.Route(p, waypoint, routePts);
                    Vector2 me = new Vector2(p.x, p.z);
                    Vector2 end = CityMap.SnapToStreet(waypoint);
                    if ((me - end).magnitude < 16f || (me - new Vector2(waypoint.x, waypoint.z)).magnitude < 14f)
                    {
                        ClearWaypoint();
                        Toast("Você chegou ao destino!");
                    }
                    else
                    {
                        DrawPass(miniUnder, routePts, MiniSize / MiniMeters);
                        DrawPass(miniOver, routePts, MiniSize / MiniMeters);
                        if (BigMapOpen) { DrawPass(bigGlow, routePts, mapZoom); DrawPass(bigUnder, routePts, mapZoom); DrawPass(bigOver, routePts, mapZoom); }
                        UpdateNav(who);
                        if (mapDestInfo != null) mapDestInfo.text = FormatDist(routeLen) + "   ·   " + FormatEta(routeLen);
                    }
                }
            }

            // alfinete no minimapa (na borda, se estiver longe)
            if (miniPin != null)
            {
                if (miniPin.gameObject.activeSelf != hasWaypoint) miniPin.gameObject.SetActive(hasWaypoint);
                if (hasWaypoint)
                {
                    miniPin.anchoredPosition = MiniPos(waypoint.x - p.x, waypoint.z - p.z, 30f, out _);
                }
            }

            // nome da rua embaixo do minimapa
            if (streetPill != null)
            {
                string s = CityMap.StreetAt(p);
                if (s != lastStreet)
                {
                    lastStreet = s;
                    streetPill.gameObject.SetActive(!string.IsNullOrEmpty(s));
                    streetPillText.text = s;
                    streetPill.sizeDelta = new Vector2(Mathf.Clamp(streetPillText.preferredWidth + 36f, 120f, 640f), 44f);
                    if (mapStreetText != null)
                    {
                        mapStreetText.text = s;
                        if (mapCard != null) mapCard.sizeDelta = new Vector2(Mathf.Max(400f, Mathf.Max(mapStreetText.preferredWidth, 300f) + 110f), 96f);
                    }
                }
            }
            if (!hasWaypoint && navCard != null && navCard.gameObject.activeSelf) navCard.gameObject.SetActive(false);

            if (BigMapOpen) UpdateBigMap(p, yaw);
        }

        /// <summary>Próximo aviso do GPS: vire à direita/esquerda, faça o retorno, destino à direita...</summary>
        void UpdateNav(Transform who)
        {
            if (navCard == null) return;
            int n = routePts.Count;
            if (!hasWaypoint || n < 2) { navCard.gameObject.SetActive(false); return; }

            // o primeiro trecho curto é só sair da calçada/lado da pista para o meio da rua
            int s = n > 2 && (routePts[1] - routePts[0]).magnitude < 12f ? 1 : 0;
            char icon = NavFlag; string big, small;
            Vector2 dir0 = routePts[s + 1] - routePts[s];
            Vector2 fwd = new Vector2(who.forward.x, who.forward.z);
            bool onBike = moto != null && who == moto.transform;
            if (onBike && dir0.sqrMagnitude > 4f && fwd.sqrMagnitude > 0.01f && Vector2.Dot(dir0.normalized, fwd.normalized) < -0.55f)
            {
                icon = NavUturn; big = "Retorno"; small = "Faça o retorno quando puder";
            }
            else
            {
                big = FormatDist(routeLen); small = "Siga até o destino"; icon = NavAhead;
                float acc = 0f;
                for (int i = s + 1; i < n - 1; i++)
                {
                    Vector2 d0 = routePts[i] - routePts[i - 1], d1 = routePts[i + 1] - routePts[i];
                    acc += d0.magnitude;
                    if (d0.sqrMagnitude < 0.25f || d1.sqrMagnitude < 0.25f) continue;
                    float cross = d0.x * d1.y - d0.y * d1.x;
                    big = FormatDist(acc);
                    if (Mathf.Abs(cross) < 0.02f * d0.magnitude * d1.magnitude)
                    {
                        if (Vector2.Dot(d0, d1) > 0f) { big = FormatDist(routeLen); continue; }   // segue reto
                        icon = NavUturn; small = "Faça o retorno"; break;
                    }
                    bool left = cross > 0f;
                    if (i == n - 2 && d1.magnitude < 60f)
                    {
                        icon = NavFlag; small = left ? "Destino à esquerda" : "Destino à direita";
                    }
                    else
                    {
                        icon = left ? NavLeft : NavRight;
                        small = (left ? "Vire à esquerda na " : "Vire à direita na ") + CityMap.StreetOfSegment(routePts[i], routePts[i + 1]);
                    }
                    break;
                }
            }
            if (!navCard.gameObject.activeSelf) navCard.gameObject.SetActive(true);
            navIcon.text = icon.ToString();
            navDist.text = big;
            navText.text = small;
            navCard.sizeDelta = new Vector2(Mathf.Max(navDist.preferredWidth, navText.preferredWidth) + 106f, 84f);
        }

        void UpdateBigMap(Vector3 p, float yaw)
        {
            float dt = Time.unscaledDeltaTime;
            Vector2 me = new Vector2(p.x, p.z);

            MapPinch();
            if (!mapPinching && Mathf.Abs(mapZoomTarget - mapZoom) > 0.0005f)
            {
                float k = 1f - Mathf.Exp(-dt * 14f);
                mapZoom = Mathf.Exp(Mathf.Lerp(Mathf.Log(mapZoom), Mathf.Log(mapZoomTarget), k));
                if (Mathf.Abs(mapZoomTarget - mapZoom) < 0.002f) mapZoom = mapZoomTarget;
            }
            if (mapFollow) mapFocus = me;

            // não deixa arrastar para fora da imagem
            Vector2 halfView = mapView.rect.size * 0.5f / mapZoom;
            float hx = Mathf.Max(0f, mapSize * 0.5f - halfView.x), hz = Mathf.Max(0f, mapSize * 0.5f - halfView.y);
            mapFocus.x = Mathf.Clamp(mapFocus.x, mapCenter.x - hx, mapCenter.x + hx);
            mapFocus.y = Mathf.Clamp(mapFocus.y, mapCenter.y - hz, mapCenter.y + hz);

            if (!Mathf.Approximately(mapZoom, mapLaidZoom)) LayoutBigMap();
            mapContent.anchoredPosition = (mapCenter - mapFocus) * mapZoom;
            mapPlayer.anchoredPosition = (me - mapCenter) * mapZoom;
            mapPlayer.localRotation = Quaternion.Euler(0f, 0f, -yaw);
            float wave = Mathf.Repeat(Time.unscaledTime / 1.6f, 1f);   // onda saindo da seta
            mapPulse.localScale = Vector3.one * (0.8f + wave * 1.6f);
            mapPulseImg.color = new Color(Accent.r, Accent.g, Accent.b, 0.7f * (1f - wave));

            if (mapPinRt.gameObject.activeSelf != hasWaypoint) mapPinRt.gameObject.SetActive(hasWaypoint);
            if (hasWaypoint) mapPinRt.anchoredPosition = (new Vector2(waypoint.x, waypoint.z) - mapCenter) * mapZoom;
            if (mapDestCard.activeSelf != hasWaypoint) mapDestCard.SetActive(hasWaypoint);
            if (mapHint.activeSelf == hasWaypoint) mapHint.SetActive(!hasWaypoint);
            mapCenterIcon.color = mapFollow ? Accent : Color.white;

            UpdateBigFriends();
        }

        /// <summary>Quando o zoom muda: tamanho da imagem, posição dos nomes, rota e escala.</summary>
        void LayoutBigMap()
        {
            mapLaidZoom = mapZoom;
            mapContent.sizeDelta = Vector2.one * mapSize * mapZoom;
            for (int i = 0; i < mapLabels.Count; i++)
            {
                var l = mapLabels[i];
                bool on = mapZoom >= l.minZoom && mapZoom < l.maxZoom;
                if (l.rt.gameObject.activeSelf != on) l.rt.gameObject.SetActive(on);
                if (on) l.rt.anchoredPosition = (l.world - mapCenter) * mapZoom;
            }
            if (hasWaypoint) { DrawPass(bigGlow, routePts, mapZoom); DrawPass(bigUnder, routePts, mapZoom); DrawPass(bigOver, routePts, mapZoom); }

            // escala: o menor valor "redondo" que dá pelo menos ~90 pontos na tela
            int[] steps = { 10, 20, 50, 100, 200, 500, 1000 };
            int m = steps[steps.Length - 1];
            foreach (int st in steps) if (st * mapZoom >= 90f) { m = st; break; }
            mapScaleBar.sizeDelta = new Vector2(m * mapZoom, 7f);
            mapScaleText.text = m >= 1000 ? (m / 1000) + " km" : m + " m";
        }

        void UpdateBigFriends()
        {
            var o = KxOnline.Instance;
            int n = o != null ? o.Friends.Count : 0;
            while (mapFriendDots.Count < n)
            {
                var dot = FriendDot(mapFriendLayer, 30f);
                var name = MapText(dot, "", fontBold, 21, new Color(1f, 0.78f, 0.35f));
                name.rectTransform.anchoredPosition = new Vector2(0f, 30f);
                mapFriendDots.Add(dot); mapFriendNames.Add(name);
            }
            for (int i = 0; i < mapFriendDots.Count; i++)
            {
                bool on = i < n;
                if (mapFriendDots[i].gameObject.activeSelf != on) mapFriendDots[i].gameObject.SetActive(on);
                if (!on) continue;
                var f = o.Friends[i];
                mapFriendDots[i].anchoredPosition = (new Vector2(f.pos.x, f.pos.z) - mapCenter) * mapZoom;
                var t = mapFriendNames[i];
                if (t.text != f.name)
                {
                    t.text = f.name;
                    t.rectTransform.sizeDelta = new Vector2(t.preferredWidth + 8f, 28f);
                }
            }
        }
    }

    /// <summary>Recebe arrastar, roda do mouse e toque no mapa grande.</summary>
    public class MapaInput : MonoBehaviour, IDragHandler, IScrollHandler, IPointerClickHandler
    {
        [System.NonSerialized] public Hud hud;
        public void OnDrag(PointerEventData e) { if (hud != null) hud.MapDrag(e); }
        public void OnScroll(PointerEventData e) { if (hud != null) hud.MapScroll(e); }
        public void OnPointerClick(PointerEventData e) { if (hud != null) hud.MapTap(e); }
    }
}
