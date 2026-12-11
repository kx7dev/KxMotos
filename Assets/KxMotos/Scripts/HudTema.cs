using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Design system do HUD 2026 (HUDTheme): paleta, durações das animações, preferências visuais de
    /// acessibilidade e as superfícies desenhadas por código (cantos arredondados, vidro escuro, anéis).
    /// Tudo o que é cor ou estilo do HUD, do menu de configurações e do editor de HUD sai daqui.
    /// </summary>
    public static class KxTema
    {
        // ------------------------------------------------------------------ paleta
        public static readonly Color Preto = Hex(0x0B0E13);          // fundo profundo
        public static readonly Color Grafite = Hex(0x141922);        // superfícies
        public static readonly Color CinzaEscuro = Hex(0x202733);    // controles, linhas de lista
        public static readonly Color Azul = Hex(0x398BFF);           // ação principal / seleção
        public static readonly Color Azul2 = Hex(0x65B0FF);          // destaque secundário / ativo
        public static readonly Color Branco = Hex(0xF5F7FA);         // texto principal
        public static readonly Color Cinza = Hex(0x9CA8B8);          // texto secundário
        public static readonly Color Verde = Hex(0x3DDC84);          // dinheiro, confirmação, seta piscando
        public static readonly Color Vermelho = Hex(0xFF4D4D);       // alerta crítico, corte de giro
        public static readonly Color Ambar = Hex(0xFFB020);          // advertência (reserva, farol alto)

        /// <summary>Vidro escuro dos botões e cartões do HUD (sem blur: barato no iPhone).</summary>
        public static Color Vidro => new Color(Preto.r, Preto.g, Preto.b, AltoContraste ? 0.78f : 0.52f);
        public static Color VidroForte => new Color(Grafite.r, Grafite.g, Grafite.b, 0.86f);
        public static Color Borda => new Color(1f, 1f, 1f, AltoContraste ? 0.42f : 0.2f);
        public static Color IconeApagado => new Color(Branco.r, Branco.g, Branco.b, 0.88f);
        public static Color ComAlfa(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ------------------------------------------------------------------ movimento
        /// <summary>Durações (s). Entre 120 e 250 ms; "Reduzir animações" zera todas.</summary>
        public static float DurRapida => ReduzirAnimacoes ? 0f : 0.12f;
        public static float DurMedia => ReduzirAnimacoes ? 0f : 0.18f;
        public static float DurLenta => ReduzirAnimacoes ? 0f : 0.25f;

        /// <summary>Acessibilidade: sem animações de interface (troca instantânea).</summary>
        public static bool ReduzirAnimacoes
        {
            get => PlayerPrefs.GetInt("kx_ui_reduzir_anim", 0) == 1;
            set { PlayerPrefs.SetInt("kx_ui_reduzir_anim", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Acessibilidade: botões com fundo mais escuro e borda mais visível sobre cenário claro.</summary>
        public static bool AltoContraste
        {
            get { if (altoContraste < 0) altoContraste = PlayerPrefs.GetInt("kx_ui_contraste", 0); return altoContraste == 1; }
            set { altoContraste = value ? 1 : 0; PlayerPrefs.SetInt("kx_ui_contraste", altoContraste); PlayerPrefs.Save(); Mudou?.Invoke(); }
        }
        static int altoContraste = -1;
        /// <summary>Avisa quem pinta superfícies que as cores do tema mudaram (alto contraste).</summary>
        public static event Action Mudou;

        /// <summary>Velocidade em mph em vez de km/h (só a exibição; a física continua em m/s).</summary>
        public static bool Milhas
        {
            get => PlayerPrefs.GetInt("kx_ui_mph", 0) == 1;
            set { PlayerPrefs.SetInt("kx_ui_mph", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        // ------------------------------------------------------------------ superfícies geradas (antisserrilhadas)
        static Sprite rr, rrBorda, rrPilula, rrPilulaBorda, circulo, anel, anelFino, sombra, brilho;

        /// <summary>Retângulo de cantos arredondados (fatiado). Raio visual = 32 px × multiplicador.</summary>
        public static Sprite RR => rr ??= Gerar(128, 128, (x, y) => Cobertura(DistRR(x, y, 64f, 64f, 32f)), new Vector4(40, 40, 40, 40));
        /// <summary>Contorno de 2,5 px do mesmo retângulo.</summary>
        public static Sprite RRBorda => rrBorda ??= Gerar(128, 128, (x, y) => { float d = DistRR(x, y, 64f, 64f, 32f); return Cobertura(d) * Cobertura(-d - 2.5f); }, new Vector4(40, 40, 40, 40));
        /// <summary>Cápsula (cantos = metade da altura).</summary>
        public static Sprite Pilula => rrPilula ??= Gerar(128, 128, (x, y) => Cobertura(DistRR(x, y, 64f, 64f, 63f)), new Vector4(63, 63, 63, 63));
        public static Sprite PilulaBorda => rrPilulaBorda ??= Gerar(128, 128, (x, y) => { float d = DistRR(x, y, 64f, 64f, 63f); return Cobertura(d) * Cobertura(-d - 2.5f); }, new Vector4(63, 63, 63, 63));
        /// <summary>Círculo cheio com leve degradê vertical (mais claro em cima): vidro.</summary>
        public static Sprite Circulo => circulo ??= Gerar(256, 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return Cobertura(r - 127f);
        });
        /// <summary>Anel de 4 px num círculo de 256 (≈1,6 px num botão de 100).</summary>
        public static Sprite Anel => anel ??= Gerar(256, 256, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Cobertura(r - 127f) * Cobertura(123f - r); });
        public static Sprite AnelFino => anelFino ??= Gerar(256, 256, (x, y) => { float r = Mathf.Sqrt(x * x + y * y); return Cobertura(r - 127f) * Cobertura(124.5f - r); });
        /// <summary>Sombra suave (para baixo do minimapa e do painel).</summary>
        public static Sprite Sombra => sombra ??= Gerar(128, 128, (x, y) =>
        {
            float d = DistRR(x, y, 64f, 64f, 40f);
            float t = Mathf.Clamp01(1f - (d + 24f) / 24f);
            return t * t * 0.9f;
        }, new Vector4(56, 56, 56, 56));
        /// <summary>Brilho radial (indicador do jogador, foco).</summary>
        public static Sprite Brilho => brilho ??= Gerar(128, 128, (x, y) => { float d = Mathf.Sqrt(x * x + y * y) / 64f; float a = Mathf.Clamp01(1f - d); return a * a; });

        /// <summary>Distância com sinal até a borda de um retângulo arredondado centrado (negativa dentro).</summary>
        static float DistRR(float x, float y, float hx, float hy, float raio)
        {
            float qx = Mathf.Abs(x) - (hx - raio), qy = Mathf.Abs(y) - (hy - raio);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - raio;
        }

        static float Cobertura(float d) => Mathf.Clamp01(0.5f - d);

        static Sprite Gerar(int w, int h, Func<float, float, float> alfa, Vector4 borda = default)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "KxTema" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alfa(x + 0.5f - w / 2f, y + 0.5f - h / 2f)) * 255f));
            t.SetPixels32(px); t.Apply(true, true);   // sem cópia na CPU: economiza memória no iPhone
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, borda);
        }

        /// <summary>Aplica uma superfície fatiada com raio visual em unidades do canvas.</summary>
        public static void Fatiar(Image im, Sprite s, float raio)
        {
            im.sprite = s; im.type = Image.Type.Sliced;
            float baseRaio = s == Pilula || s == PilulaBorda ? 63f : 32f;
            im.pixelsPerUnitMultiplier = baseRaio / Mathf.Max(1f, raio);
        }
    }

    /// <summary>
    /// Feedback de toque: o elemento encolhe um pouco enquanto pressionado e volta suave.
    /// Usa tempo não escalado (funciona com o jogo pausado) e nunca atrasa o comando: o evento já foi entregue.
    /// </summary>
    public sealed class HudToque : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public float escala = 0.93f;
        int dedos; float atual = 1f;
        Vector3 baseEscala = Vector3.one; bool temBase;
        public void OnPointerDown(PointerEventData e) { dedos++; GuardarBase(); }
        public void OnPointerUp(PointerEventData e) { dedos = Mathf.Max(0, dedos - 1); }
        void GuardarBase() { if (!temBase || Mathf.Approximately(atual, 1f)) { baseEscala = transform.localScale; temBase = true; } }
        void OnDisable() { dedos = 0; if (temBase) transform.localScale = baseEscala; atual = 1f; }
        void Update()
        {
            float alvo = dedos > 0 ? escala : 1f;
            if (Mathf.Approximately(atual, alvo)) return;
            float dur = Mathf.Max(0.001f, KxTema.DurRapida);
            atual = KxTema.ReduzirAnimacoes ? alvo : Mathf.MoveTowards(atual, alvo, Time.unscaledDeltaTime / dur * (1f - escala));
            if (!temBase) { baseEscala = transform.localScale; temBase = true; }
            transform.localScale = baseEscala * atual;
        }
        /// <summary>O editor de HUD mudou o tamanho do item: a nova escala vira a base.</summary>
        public void NovaBase() { baseEscala = transform.localScale; atual = 1f; temBase = true; }
    }

    /// <summary>Esmaece um CanvasGroup até um alvo com tempo não escalado (menu, estados do HUD, avisos).</summary>
    public sealed class HudFade : MonoBehaviour
    {
        public CanvasGroup grupo;
        public float alvo = 1f, duracao = 0.18f;
        /// <summary>Desliga o objeto ao chegar em 0 (economiza desenho e raycast).</summary>
        public bool desligarNoZero = true;
        public Action aoTerminar;

        public static HudFade De(GameObject go)
        {
            if (!go.TryGetComponent(out HudFade f))
            {
                f = go.AddComponent<HudFade>();
                if (!go.TryGetComponent(out f.grupo)) f.grupo = go.AddComponent<CanvasGroup>();
            }
            return f;
        }

        public void Mostrar(float dur = -1f)
        {
            duracao = dur >= 0f ? dur : KxTema.DurMedia; alvo = 1f;
            if (!gameObject.activeSelf) { grupo.alpha = duracao <= 0f ? 1f : 0f; gameObject.SetActive(true); }
            grupo.interactable = grupo.blocksRaycasts = true;
            enabled = true;
        }

        public void Esconder(float dur = -1f)
        {
            duracao = dur >= 0f ? dur : KxTema.DurMedia; alvo = 0f;
            grupo.interactable = grupo.blocksRaycasts = false;
            if (!gameObject.activeSelf) return;
            if (duracao <= 0f) { grupo.alpha = 0f; if (desligarNoZero) gameObject.SetActive(false); aoTerminar?.Invoke(); return; }
            enabled = true;
        }

        void Update()
        {
            if (grupo == null) { enabled = false; return; }
            grupo.alpha = duracao <= 0f ? alvo : Mathf.MoveTowards(grupo.alpha, alvo, Time.unscaledDeltaTime / duracao);
            if (!Mathf.Approximately(grupo.alpha, alvo)) return;
            enabled = false;
            if (alvo <= 0f && desligarNoZero) gameObject.SetActive(false);
            aoTerminar?.Invoke();
        }
    }
}
