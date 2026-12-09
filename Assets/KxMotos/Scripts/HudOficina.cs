using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Painel da oficina de moto (aberto pelo aviso na porta, HudLocais.cs):
    ///  - à esquerda a ficha da moto: potência, torque, corte e aderência, com a parte de fábrica em cinza
    ///    e o ganho das peças em laranja (mesmas contas da física: RemapAjuste em MotoMods.cs);
    ///  - à direita os cartões das peças: turbo, módulo Athlon, pneus, pintura, remap e funilaria;
    ///  - embaixo: voltar tudo ao original e fechar.
    /// Também os ajudantes de interface usados pelo software de remap (HudRemap.cs) e o aviso "em breve"
    /// dos pontos de carro. Tudo grátis por enquanto. Funciona com mouse (PC) e toque (iPhone).
    /// </summary>
    public partial class Hud
    {
        const float OficinaW = 1500f, OficinaH = 1000f;

        // ícones da fonte Material Icons (Resources/Fonts/MaterialIcons-Regular)
        const char IcFerramenta = '', IcTurbo = '', IcChip = '', IcPneu = '',
                   IcPintura = '', IcRemap = '', IcFunilaria = '', IcMoto = '',
                   IcFechar = '', IcAviso = '', IcCarro = '', IcGravar = '';

        static readonly Color CartaoFundo = new Color(0.085f, 0.1f, 0.135f, 1f);
        static readonly Color Verde = new Color(0.25f, 0.9f, 0.45f);

        // ================================================================== ajudantes de interface
        /// <summary>Retângulo arredondado colorido (fundo de cartão).</summary>
        Image Caixa(Transform parent, Vector2 pos, Vector2 size, Color c, float canto = 0.3f)
        {
            var im = Img(parent, sRound, pos, size, c, Image.Type.Sliced);
            im.pixelsPerUnitMultiplier = 1f / Mathf.Max(canto, 0.05f);
            return im;
        }

        /// <summary>Contorno arredondado (borda fina).</summary>
        Image Contorno(Transform parent, Vector2 pos, Vector2 size, Color c, float canto = 0.3f)
        {
            var im = Img(parent, sBorder9, pos, size, c, Image.Type.Sliced);
            im.pixelsPerUnitMultiplier = 1f / Mathf.Max(canto, 0.05f);
            return im;
        }

        /// <summary>Texto alinhado à esquerda a partir de x (pos.x é a borda esquerda).</summary>
        Text TxtEsq(Transform parent, string s, Font f, int size, Vector2 pos, Color c, float width = 400f)
        {
            var t = Txt(parent, s, f, size, pos, TextAnchor.MiddleLeft, c, width);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            return t;
        }

        /// <summary>Texto alinhado à direita até x (pos.x é a borda direita).</summary>
        Text TxtDir(Transform parent, string s, Font f, int size, Vector2 pos, Color c, float width = 400f)
        {
            var t = Txt(parent, s, f, size, pos, TextAnchor.MiddleRight, c, width);
            t.rectTransform.pivot = new Vector2(1f, 0.5f);
            return t;
        }

        /// <summary>Botão de cor sólida (o clique escurece/clareia a cor; desativado fica apagado).</summary>
        Button Botao(Transform parent, string label, Vector2 pos, Vector2 size, Color fundo, Color texto, int fontSize, Action a, char icone = '\0')
        {
            var im = Caixa(parent, pos, size, fundo, 0.32f);
            im.raycastTarget = true;
            var b = im.gameObject.AddComponent<Button>();
            b.targetGraphic = im;
            var cols = b.colors;
            cols.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            cols.highlightedColor = Color.white;
            cols.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            cols.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
            cols.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.55f);
            cols.fadeDuration = 0.07f;
            b.colors = cols;
            if (icone != '\0')
            {
                var t = Txt(im.transform, label, fontBold, fontSize, new Vector2(18f, 1f), TextAnchor.MiddleCenter, texto, size.x);
                Icon(im.transform, icone, Mathf.RoundToInt(fontSize * 1.15f), new Vector2(18f - t.preferredWidth * 0.5f - fontSize * 0.8f, 0f), texto);
            }
            else Txt(im.transform, label, fontBold, fontSize, new Vector2(0f, 1f), TextAnchor.MiddleCenter, texto, size.x);
            if (a != null) b.onClick.AddListener(() => a());
            return b;
        }

        /// <summary>
        /// Botões lado a lado (só um escolhido, como num software): o escolhido fica na cor do cartão.
        /// pos = centro do grupo; size = tamanho do grupo inteiro.
        /// </summary>
        void Opcoes(Transform parent, Vector2 pos, Vector2 size, string[] nomes, int escolhido, Color cor, Action<int> escolher, int fontSize = 22)
        {
            int n = nomes.Length;
            const float gap = 6f;
            float w = (size.x - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
            {
                int k = i;
                bool on = i == escolhido;
                float x = pos.x - size.x * 0.5f + w * 0.5f + i * (w + gap);
                Color fundo = on ? cor : new Color(1f, 1f, 1f, 0.07f);
                Color texto = on ? (cor.r + cor.g + cor.b > 1.9f ? new Color(0.05f, 0.05f, 0.06f) : Color.white) : new Color(1f, 1f, 1f, 0.75f);
                var b = Botao(parent, nomes[i], new Vector2(x, pos.y), new Vector2(w, size.y), fundo, texto, fontSize, () => escolher(k));
                if (!on) Contorno(b.transform, Vector2.zero, new Vector2(w, size.y), new Color(1f, 1f, 1f, 0.12f), 0.32f);
            }
        }

        /// <summary>Selo arredondado (ex.: "INSTALADO", "GRÁTIS").</summary>
        void Selo(Transform parent, string s, Vector2 centro, Color cor, int fontSize = 18)
        {
            var probe = Txt(parent, s, fontBold, fontSize, centro, TextAnchor.MiddleCenter, cor, 400f);
            float w = probe.preferredWidth + 28f;
            var bg = Caixa(parent, centro, new Vector2(w, fontSize + 14f), new Color(cor.r, cor.g, cor.b, 0.16f), 0.5f);
            Contorno(parent, centro, new Vector2(w, fontSize + 14f), new Color(cor.r, cor.g, cor.b, 0.6f), 0.5f);
            probe.transform.SetAsLastSibling();
            bg.transform.SetSiblingIndex(probe.transform.GetSiblingIndex() - 1);
        }

        /// <summary>Círculo com ícone (cabeçalho dos cartões).</summary>
        void IconeRedondo(Transform parent, char ic, Vector2 pos, float d, Color cor)
        {
            Img(parent, sCircle, pos, new Vector2(d, d), new Color(cor.r, cor.g, cor.b, 0.22f));
            Img(parent, sRingFino(), pos, new Vector2(d, d), new Color(cor.r, cor.g, cor.b, 0.85f));
            Icon(parent, ic, Mathf.RoundToInt(d * 0.56f), pos, Color.Lerp(cor, Color.white, 0.35f));
        }

        static Sprite sAnelFino;
        static Sprite sRingFino()
        {
            if (sAnelFino == null)
                sAnelFino = Gen(128, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    return new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min(r - 59f, 64f - r) + 0.5f));
                });
            return sAnelFino;
        }

        /// <summary>Barra de valor: parte de fábrica (cinza) + ganho (cor). Tudo em fração de "cheio".</summary>
        void BarraGanho(Transform parent, Vector2 esq, float w, float fabrica, float atual, Color cor)
        {
            const float h = 12f;
            var trilho = Caixa(parent, new Vector2(esq.x + w * 0.5f, esq.y), new Vector2(w, h), new Color(1f, 1f, 1f, 0.07f), 0.15f);
            float f0 = Mathf.Clamp01(fabrica), f1 = Mathf.Clamp01(atual);
            if (f1 > f0 + 0.002f)
                Caixa(trilho.transform, new Vector2(-w * 0.5f + w * f1 * 0.5f, 0f), new Vector2(Mathf.Max(h, w * f1), h), cor, 0.15f);
            Caixa(trilho.transform, new Vector2(-w * 0.5f + w * Mathf.Min(f0, f1) * 0.5f, 0f), new Vector2(Mathf.Max(h, w * Mathf.Min(f0, f1)), h), new Color(0.78f, 0.8f, 0.84f), 0.15f);
        }

        /// <summary>Número com vírgula (padrão brasileiro) e separador de milhar com ponto.</summary>
        static string Num(float v, int casas = 1)
        {
            var nf = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            nf.NumberDecimalSeparator = ","; nf.NumberGroupSeparator = ".";
            return v.ToString("N" + casas, nf);
        }

        // ================================================================== contas da ficha (mesmas da física)
        /// <summary>Potência máxima (cv) e torque máximo (Nm) com estas peças. turbo: conta o turbo cheio.</summary>
        static void PicoDinamometro(MotoFisica f, MotoMods m, RemapAjuste a, bool turbo, out float cv, out float nm, out float rpmCv, out float rpmNm)
        {
            cv = nm = rpmCv = rpmNm = 0f;
            if (f == null) return;
            float corte = RemapAjuste.Corte(f.Corte, m, a);
            float tb = turbo ? RemapAjuste.FatorTurboCheio(m, a) : 1f;
            const int N = 90;
            for (int i = 0; i <= N; i++)
            {
                float r = Mathf.Lerp(f.Idle, corte, i / (float)N);
                float t = f.TorqueEm(r) * RemapAjuste.FatorTorque(m, a, r / Mathf.Max(1000f, f.Corte)) * tb;
                float p = t * r / 7023.5f;   // cv = Nm × rpm / 7023,5
                if (t > nm) { nm = t; rpmNm = r; }
                if (p > cv) { cv = p; rpmCv = r; }
            }
        }

        // ================================================================== oficina de moto
        void BuildOficinaContent(RectTransform card)
        {
            var game = KxGame.Instance;
            float W = OficinaW, H = OficinaH;
            Color cor = CorOficina;

            // ---------- cabeçalho
            float yTopo = H * 0.5f - 58f;
            IconeRedondo(card, IcFerramenta, new Vector2(-W * 0.5f + 70f, yTopo), 76f, cor);
            TxtEsq(card, "OFICINA DE MOTOS", fontBold, 46, new Vector2(-W * 0.5f + 124f, yTopo + 14f), Color.white, 700f);
            TxtEsq(card, localAberto.nome + "  ·  mecânica, performance e funilaria", fontSemi, 22, new Vector2(-W * 0.5f + 126f, yTopo - 24f), new Color(1f, 1f, 1f, 0.55f), 900f);
            Selo(card, "SERVIÇOS GRÁTIS", new Vector2(W * 0.5f - 250f, yTopo), Verde, 20);
            Botao(card, "", new Vector2(W * 0.5f - 62f, yTopo), new Vector2(64f, 64f), new Color(1f, 1f, 1f, 0.08f), Color.white, 20, CloseLocalPanel);
            Icon(card, IcFechar, 34, new Vector2(W * 0.5f - 62f, yTopo), Color.white);
            Caixa(card, new Vector2(0f, H * 0.5f - 112f), new Vector2(W - 60f, 2f), new Color(1f, 1f, 1f, 0.07f), 0.05f);

            AbasOficina(card);
            string motivo = game != null ? game.PodeMexer(localAberto) : "Sem moto.";
            if (motivo != null)
            {
                IconeRedondo(card, IcAviso, new Vector2(0f, 110f), 110f, new Color(1f, 0.75f, 0.2f));
                Txt(card, motivo, fontBold, 34, new Vector2(0f, 10f), TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f), 1200f);
                Txt(card, "Venha pilotando (ou estacione a moto aqui na frente) para o mecânico preparar a moto.", fontSemi, 24, new Vector2(0f, -40f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f), 1200f);
                Botao(card, "FECHAR", new Vector2(0f, -H * 0.5f + 60f), new Vector2(300f, 68f), Accent, Color.white, 28, CloseLocalPanel);
                return;
            }

            if (oficinaAba == 1) { BuildMontagemContent(card); return; }
            if (oficinaAba == 2) { BuildPersonalizacaoContent(card); return; }
            var m = moto.mods;
            var aj = moto.ajusteRemap;
            var ficha = MotoFisica.Para(KxGame.MotoAtual);

            // ---------- ficha da moto (esquerda)
            float fx = -W * 0.5f + 30f + 215f, fy = -8f;   // centro do cartão da ficha (430 x 660)
            var fic = Caixa(card, new Vector2(fx, fy), new Vector2(430f, 660f), CartaoFundo, 0.3f).rectTransform;
            Contorno(card, new Vector2(fx, fy), new Vector2(430f, 660f), new Color(1f, 1f, 1f, 0.07f), 0.3f);
            TxtEsq(fic, "SUA MOTO", fontBold, 20, new Vector2(-185f, 305f), new Color(1f, 1f, 1f, 0.45f), 380f);
            TxtEsq(fic, KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant(), fontBold, 36, new Vector2(-185f, 270f), Color.white, 390f);
            Img(fic, sGlow, new Vector2(0f, 160f), new Vector2(260f, 200f), new Color(cor.r, cor.g, cor.b, 0.35f));
            Icon(fic, IcMoto, 130, new Vector2(0f, 160f), Color.white);
            TxtEsq(fic, "Cor: " + Cores[colorIndex].nome, fontSemi, 20, new Vector2(-185f, 78f), new Color(1f, 1f, 1f, 0.55f), 380f);

            PicoDinamometro(ficha, default, default, false, out float cv0, out float nm0, out _, out _);
            PicoDinamometro(ficha, m, aj, true, out float cv1, out float nm1, out _, out _);
            float corte0 = ficha != null ? ficha.Corte : MotoController.Redline;
            float corte1 = RemapAjuste.Corte(corte0, m, aj);
            float grip0 = ficha != null ? ficha.GripMu : 1.1f, grip1 = grip0 * (m.pneus ? 1.08f : 1f);
            float y = 30f;
            Estat(fic, ref y, "POTÊNCIA", Num(cv1) + " cv", cv0, cv1, cv0 * 1.75f, cor);
            Estat(fic, ref y, "TORQUE", Num(nm1) + " Nm", nm0, nm1, nm0 * 1.75f, cor);
            Estat(fic, ref y, "CORTE DE GIRO", Num(corte1, 0) + " rpm", corte0, corte1, corte0 * 1.2f, cor);
            Estat(fic, ref y, "ADERÊNCIA", Mathf.RoundToInt(grip1 / grip0 * 100f) + "%", grip0, grip1, grip0 * 1.25f, cor);

            string inst = "Instalado:  " + MotoMods.RemapNomes[m.remap] + (m.turbo > 0 ? "  ·  turbo " + (m.turbo == 2 ? "1,0" : "0,5") + " bar" : "")
                        + (m.athlon ? "  ·  Athlon" : "") + (m.pneus ? "  ·  pneus esportivos" : "") + (RemapAjuste.PopsEfetivo(m, aj) > 0 ? "  ·  pops" : "");
            var ti = TxtEsq(fic, inst, fontSemi, 19, new Vector2(-185f, -272f), new Color(1f, 1f, 1f, 0.6f), 380f);
            ti.horizontalOverflow = HorizontalWrapMode.Wrap;
            ti.rectTransform.sizeDelta = new Vector2(380f, 60f);
            if (m.turbo > 0) TxtEsq(fic, "Potência e torque com o turbo cheio", fontSemi, 16, new Vector2(-185f, -308f), new Color(1f, 1f, 1f, 0.35f), 380f);

            // ---------- peças (direita, 2 colunas x 3 linhas)
            const float cw = 485f, ch = 196f, gap = 16f;
            float gx0 = fx + 215f + 24f + cw * 0.5f;   // centro da 1ª coluna
            float gy0 = fy + 330f - ch * 0.5f;         // centro da 1ª linha (alinhada com o topo da ficha)

            Vector2 P(int col, int lin) => new Vector2(gx0 + col * (cw + gap), gy0 - lin * (ch + gap));

            // turbo
            var c1 = CartaoPeca(card, P(0, 0), cw, ch, IcTurbo, "TURBO", "Enche com giro (tem lag) · \"tssss\" ao aliviar", m.turbo > 0, m.turbo > 0 ? (m.turbo == 2 ? "1,0 BAR" : "0,5 BAR") : "ORIGINAL", cor);
            Opcoes(c1, new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new[] { "SEM TURBO", "0,5 BAR", "1,0 BAR" }, m.turbo, cor, i =>
            { var k = moto.mods; k.turbo = (byte)i; Instalar(k, i == 0 ? "Turbo removido" : "Turbo " + (i == 2 ? "1,0" : "0,5") + " bar instalado"); });

            // Athlon
            var c2 = CartaoPeca(card, P(1, 0), cw, ch, IcChip, "MÓDULO ATHLON", "Pipoco no corte de giro + 2-step de largada", m.athlon, m.athlon ? "INSTALADO" : "ORIGINAL", cor);
            Opcoes(c2, new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new[] { "SEM MÓDULO", "INSTALADO" }, m.athlon ? 1 : 0, cor, i =>
            { var k = moto.mods; k.athlon = i == 1; Instalar(k, "Módulo Athlon " + (k.athlon ? "instalado" : "removido")); });

            // pneus
            var c3 = CartaoPeca(card, P(0, 1), cw, ch, IcPneu, "PNEUS", "Esportivos: +8% de aderência na curva e na freada", m.pneus, m.pneus ? "ESPORTIVOS" : "ORIGINAL", cor);
            Opcoes(c3, new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new[] { "ORIGINAIS", "ESPORTIVOS" }, m.pneus ? 1 : 0, cor, i =>
            { var k = moto.mods; k.pneus = i == 1; Instalar(k, "Pneus " + (k.pneus ? "esportivos" : "originais")); });

            // pintura: amostras de cor
            var c4 = CartaoPeca(card, P(1, 1), cw, ch, IcPintura, "PINTURA", "Cor da moto (o amigo vê no online)", false, Cores[colorIndex].nome.ToUpperInvariant(), cor);
            int nc = Cores.Length;
            float passo = Mathf.Min(50f, (cw - 40f) / nc);
            for (int i = 0; i < nc; i++)
            {
                int k = i;
                var pos = new Vector2(-passo * (nc - 1) * 0.5f + i * passo, -50f);
                if (i == colorIndex) Img(c4, sCircle, pos, new Vector2(48f, 48f), Color.white);
                var sw = Img(c4, sCircle, pos, new Vector2(40f, 40f), Cores[i].cor);
                sw.raycastTarget = true;
                var b = sw.gameObject.AddComponent<Button>();
                b.targetGraphic = sw;
                b.onClick.AddListener(() =>
                {
                    colorIndex = k;
                    MotoVisual.SetPaint(Cores[colorIndex].cor);
                    KxGame.SalvarCor(KxGame.MotoAtual, colorIndex);
                    RefreshPauseTexts();
                    Toast("Pintura: " + Cores[colorIndex].nome);
                    RefreshLocalPanel();
                });
            }

            // remap (feito no local de remap; na cidade, que não tem, abre o software aqui mesmo)
            int pops = RemapAjuste.PopsEfetivo(m, aj);
            var c5 = CartaoPeca(card, P(0, 2), cw, ch, IcRemap, "REMAP DA INJEÇÃO", "Estágio, ignição, mistura, limitador e pops", m.remap > 0 || pops > 0,
                MotoMods.RemapNomes[m.remap] + (pops > 0 ? " · POPS" : ""), cor);
            if (Locais.Existe(Locais.Tipo.Remap))
            {
                Caixa(c5, new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new Color(CorRemap.r, CorRemap.g, CorRemap.b, 0.14f), 0.32f);
                Contorno(c5, new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new Color(CorRemap.r, CorRemap.g, CorRemap.b, 0.6f), 0.32f);
                Txt(c5, "FEITO NO KX TUNE  ·  SIGA A SETA ROXA", fontBold, 21, new Vector2(0f, -49f), TextAnchor.MiddleCenter, Color.Lerp(CorRemap, Color.white, 0.45f), cw - 50f);
            }
            else
            {
                Botao(c5, "ABRIR SOFTWARE DE REMAP", new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), CorRemap, Color.white, 22, () =>
                {
                    IniciarRemap();
                    remapPelaOficina = true;
                    RefreshLocalPanel();
                }, IcRemap);
            }

            // funilaria
            var c6 = CartaoPeca(card, P(1, 2), cw, ch, IcFunilaria, "FUNILARIA", "Rabeta e banco amassados de tanto grau", false, "", cor);
            Botao(c6, "REPARAR RABETA E BANCO", new Vector2(0f, -50f), new Vector2(cw - 40f, 62f), new Color(1f, 1f, 1f, 0.1f), Color.white, 22, () =>
            {
                if (KxGame.Instance == null) return;
                string erro = KxGame.Instance.PodeMexer(localAberto);
                if (erro != null) { Toast(erro); return; }
                if (moto.Rabeta != null) moto.Rabeta.Restaurar();
                Toast("Rabeta e banco restaurados");
            }, IcFerramenta);

            // ---------- rodapé
            float yb = -H * 0.5f + 52f;
            Botao(card, "RESTAURAR PREPARAÇÃO", new Vector2(-W * 0.5f + 30f + 215f, yb), new Vector2(430f, 64f), new Color(0.75f, 0.16f, 0.12f, 0.85f), Color.white, 22, () =>
            {
                KxGame.Instance?.InstalarRemap(default, default);
                Toast("Preparação e remap restaurados");
                RefreshLocalPanel();
            });
            Txt(card, "Tudo de graça por enquanto  ·  as peças ficam salvas para esta moto", fontSemi, 20, new Vector2(140f, yb), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 700f);
            Botao(card, "FECHAR", new Vector2(W * 0.5f - 30f - 140f, yb), new Vector2(280f, 64f), Accent, Color.white, 26, CloseLocalPanel);
        }

        /// <summary>Linha da ficha: nome, valor e barra (fábrica em cinza + ganho na cor).</summary>
        void Estat(RectTransform fic, ref float y, string nome, string valor, float fabrica, float atual, float cheio, Color cor)
        {
            TxtEsq(fic, nome, fontBold, 20, new Vector2(-185f, y), new Color(1f, 1f, 1f, 0.6f), 200f);
            TxtDir(fic, valor, fontBold, 26, new Vector2(185f, y), Color.white, 220f);
            float ganho = fabrica > 0.01f ? (atual / fabrica - 1f) * 100f : 0f;
            if (ganho > 0.5f) TxtDir(fic, "+" + Num(ganho) + "%", fontBold, 18, new Vector2(185f, y - 24f), cor, 120f);
            BarraGanho(fic, new Vector2(-185f, y - 26f), ganho > 0.5f ? 250f : 370f, fabrica / cheio, atual / cheio, cor);
            y -= 76f;
        }

        /// <summary>Cartão de uma peça: ícone, nome, descrição e o estado (INSTALADO em verde). Devolve o cartão.</summary>
        RectTransform CartaoPeca(RectTransform card, Vector2 pos, float w, float h, char ic, string titulo, string desc, bool instalado, string estado, Color cor)
        {
            var c = Caixa(card, pos, new Vector2(w, h), CartaoFundo, 0.3f).rectTransform;
            Contorno(card, pos, new Vector2(w, h), instalado ? new Color(cor.r, cor.g, cor.b, 0.55f) : new Color(1f, 1f, 1f, 0.07f), 0.3f);
            if (instalado) Caixa(c, new Vector2(-w * 0.5f + 5f, 0f), new Vector2(4f, h - 40f), cor, 0.05f);
            IconeRedondo(c, ic, new Vector2(-w * 0.5f + 52f, h * 0.5f - 52f), 64f, cor);
            TxtEsq(c, titulo, fontBold, 27, new Vector2(-w * 0.5f + 96f, h * 0.5f - 38f), Color.white, 300f);
            TxtEsq(c, desc, fontSemi, 17, new Vector2(-w * 0.5f + 97f, h * 0.5f - 68f), new Color(1f, 1f, 1f, 0.5f), w - 110f);
            if (!string.IsNullOrEmpty(estado))
                Selo(c, estado, new Vector2(w * 0.5f - 22f - (estado.Length * 9f + 28f) * 0.5f, h * 0.5f - 38f), instalado ? Verde : new Color(0.75f, 0.78f, 0.82f), 16);
            return c;
        }

        void Instalar(MotoMods m, string aviso)
        {
            KxGame.Instance?.InstalarMods(m);
            Toast(aviso);
            RefreshLocalPanel();
        }

        // ================================================================== carros (em breve)
        void BuildEmBreveContent(RectTransform card)
        {
            bool remap = localAberto.tipo == Locais.Tipo.RemapCarro;
            IconeRedondo(card, IcCarro, new Vector2(0f, 168f), 120f, CorCarro);
            Txt(card, remap ? "REMAP DE CARROS" : "OFICINA DE CARROS", fontBold, 48, new Vector2(0f, 72f), TextAnchor.MiddleCenter, Color.white, 860f);
            Selo(card, "EM BREVE", new Vector2(0f, 18f), CorCarro, 22);
            var t = Txt(card, "Os carros ainda estão chegando ao Bairro KX. Este lugar já está reservado: quando eles chegarem, é aqui que você vai "
                              + (remap ? "fazer o remap do seu carro." : "preparar o seu carro."),
                fontSemi, 24, new Vector2(0f, -70f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.65f), 760f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.rectTransform.sizeDelta = new Vector2(760f, 100f);
            Botao(card, "FECHAR", new Vector2(0f, -205f), new Vector2(300f, 66f), Accent, Color.white, 26, CloseLocalPanel);
        }
    }
}
