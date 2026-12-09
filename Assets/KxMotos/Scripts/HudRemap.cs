using System;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Software de remap "KX TUNE" (abre no local de remap; na cidade, pelo cartão de remap da oficina):
    ///  - à esquerda a calibração: estágio (original / stage 1 / 2 / 3), mapa de ignição, mistura (AFR),
    ///    limitador, tipo de corte e pops and bangs;
    ///  - no meio o dinamômetro: potência e torque ANTES (o que está gravado na moto, apagado) e DEPOIS
    ///    (o que você escolheu, aceso), com o corte de giro marcado;
    ///  - à direita o mapa de ignição (avanço em graus por carga x giro), destacando as células alteradas;
    ///  - embaixo os números (potência, torque, corte, mistura) e o "GRAVAR NA ECU" com barra de progresso.
    /// Só vale depois de gravar. Grátis por enquanto. As contas são as mesmas da física (RemapAjuste, MotoMods.cs).
    /// </summary>
    public partial class Hud
    {
        const float RemapW = 1680f, RemapH = 940f;
        const float DuracaoGravar = 5.2f;   // segundos da gravação (ler, verificar, gravar, conferir)

        static readonly Color CorPot = new Color(1f, 0.45f, 0.1f);      // potência (cv)
        static readonly Color CorTorque = new Color(0.2f, 0.82f, 1f);   // torque (Nm)

        // calibração escolhida na tela (só vai para a moto ao gravar)
        byte remapStage;
        RemapAjuste remapAj;
        bool remapPelaOficina;   // aberto pelo cartão da oficina (mapa sem local de remap)
        bool remapGravando, remapGravouAgora;
        float remapT;

        // peças que mudam enquanto grava
        Image remapLed;
        RectTransform remapBarra;
        float remapBarraW;
        Text remapStatus, remapPct;

        void LimparRefsRemap()
        {
            remapLed = null; remapBarra = null; remapStatus = null; remapPct = null;
        }

        /// <summary>Começa mostrando o que já está gravado na moto.</summary>
        void IniciarRemap()
        {
            remapGravando = false;
            remapGravouAgora = false;
            if (moto == null) return;
            remapStage = (byte)Mathf.Clamp(moto.mods.remap, 0, 3);
            remapAj = moto.ajusteRemap.Copia();
            remapAj.pops = (byte)RemapAjuste.PopsEfetivo(moto.mods, moto.ajusteRemap);
        }

        /// <summary>As peças da moto com o estágio e os pops escolhidos na tela.</summary>
        MotoMods RemapModsPendentes()
        {
            var k = moto != null ? moto.mods : default;
            k.remap = remapStage;
            k.propsBangs = remapAj.pops > 0;
            return k;
        }

        RemapAjuste RemapAjInstalado()
        {
            var a = moto.ajusteRemap.Copia();
            a.pops = (byte)RemapAjuste.PopsEfetivo(moto.mods, moto.ajusteRemap);
            return a;
        }

        bool RemapAlterado => moto != null && (remapStage != moto.mods.remap || !remapAj.Igual(RemapAjInstalado()));

        /// <summary>Troca uma opção da calibração (bloqueado enquanto grava).</summary>
        void MudarRemap(Action a)
        {
            if (remapGravando) { Toast("Aguarde: gravando a ECU..."); return; }
            a();
            remapGravouAgora = false;
            RefreshLocalPanel();
        }

        // ================================================================== tela
        void BuildRemapContent(RectTransform card)
        {
            float W = RemapW, H = RemapH;
            var game = KxGame.Instance;

            // ---------- barra de título (estilo programa de computador)
            float yT = H * 0.5f - 38f;
            Caixa(card, new Vector2(0f, yT), new Vector2(W, 76f), new Color(0.1f, 0.11f, 0.14f, 1f), 0.3f);
            TxtEsq(card, "KX<color=#B852FF>TUNE</color>", fontBold, 44, new Vector2(-W * 0.5f + 30f, yT + 1f), Color.white, 200f);
            TxtEsq(card, "CALIBRAÇÃO DO MOTOR", fontSemi, 20, new Vector2(-W * 0.5f + 178f, yT - 2f), new Color(1f, 1f, 1f, 0.45f), 300f);
            TxtEsq(card, "SIMULAÇÃO · MAPAS EDITÁVEIS · DINAMÔMETRO", fontSemi, 20, new Vector2(-W * 0.5f + 420f, yT - 2f), new Color(1f, 1f, 1f, 0.35f), 700f);
            remapLed = Img(card, sCircle, new Vector2(W * 0.5f - 330f, yT), new Vector2(16f, 16f), Verde);
            TxtEsq(card, "ECU CONECTADA", fontBold, 20, new Vector2(W * 0.5f - 312f, yT), Verde, 200f);
            var fechar = Botao(card, "", new Vector2(W * 0.5f - 46f, yT), new Vector2(58f, 58f), new Color(1f, 1f, 1f, 0.08f), Color.white, 20, CloseLocalPanel);
            Icon(fechar.transform, IcFechar, 32, Vector2.zero, Color.white);

            string motivo = moto == null ? "Sem moto." : game != null ? game.PodeMexer(localAberto) : "Sem moto.";
            if (motivo != null)
            {
                IconeRedondo(card, IcAviso, new Vector2(0f, 110f), 110f, new Color(1f, 0.75f, 0.2f));
                Txt(card, "MOTO NÃO CONECTADA", fontBold, 40, new Vector2(0f, 10f), TextAnchor.MiddleCenter, Color.white, 1200f);
                Txt(card, motivo + "  O cabo da ECU só alcança a moto parada aqui na frente.", fontSemi, 24, new Vector2(0f, -40f), TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.4f), 1400f);
                Botao(card, "FECHAR", new Vector2(0f, -H * 0.5f + 60f), new Vector2(300f, 68f), Accent, Color.white, 28, CloseLocalPanel);
                return;
            }

            var ficha = MotoFisica.Para(KxGame.MotoAtual);
            var mAntes = moto.mods; var aAntes = RemapAjInstalado();
            var mDepois = RemapModsPendentes(); var aDepois = remapAj;
            float corte0 = ficha != null ? ficha.Corte : MotoController.Redline;
            float corteAntes = RemapAjuste.Corte(corte0, mAntes, aAntes);
            float corteDepois = RemapAjuste.Corte(corte0, mDepois, aDepois);

            // ---------- faixa de informações
            float yI = H * 0.5f - 98f;
            TxtEsq(card, "VEÍCULO  <color=#ffffff>" + KxGame.MotoNomes[KxGame.MotoAtual].ToUpperInvariant() + "</color>     ·     ECU  <color=#ffffff>KX-EFI 32 bit</color>     ·     CONEXÃO  <color=#ffffff>OBD / K-LINE</color>     ·     ARQUIVO  <color=#ffffff>"
                   + (mAntes.remap == 0 ? "original.bin" : "kxtune_stage" + mAntes.remap + ".bin") + "</color>",
                fontSemi, 19, new Vector2(-W * 0.5f + 30f, yI), new Color(1f, 1f, 1f, 0.45f), 1200f);
            TxtDir(card, "GRAVADO NA MOTO:  <color=#D59BFF>" + MotoMods.RemapNomes[mAntes.remap] + "</color>", fontBold, 20, new Vector2(W * 0.5f - 30f, yI), new Color(1f, 1f, 1f, 0.6f), 400f);

            // ---------- calibração (esquerda)
            var lado = Caixa(card, new Vector2(-610f, -2f), new Vector2(420f, 695f), CartaoFundo, 0.25f).rectTransform;
            TxtEsq(lado, "CALIBRAÇÃO", fontBold, 24, new Vector2(-190f, 318f), Color.white, 250f);
            TxtDir(lado, RemapAlterado ? "<color=#FFB347>ALTERADA</color>" : "<color=#40F25A>IGUAL À MOTO</color>", fontBold, 16, new Vector2(190f, 318f), Color.white, 200f);

            Opcoes(lado, new Vector2(0f, 275f), new Vector2(380f, 40f), new[] { "PRESETS", "AJUSTE FINO" }, remapFino ? 1 : 0, CorRemap, i => MudarRemap(() => remapFino = i == 1), 20);
            if (remapFino) AjustesFinosRemap(lado);
            else {
            float y0 = 226f;
            string[] ganhoStage = { "mapa de fábrica", "+4% torque · corte +2%", "+8% torque · corte +4%", "+12% torque · corte +6%" };
            Secao(lado, ref y0, "ESTÁGIO", ganhoStage[remapStage], MotoMods.RemapNomes, remapStage,
                i => MudarRemap(() => remapStage = (byte)i));
            string[] ignHint = { "avanço -2° (mais seguro)", "avanço do mapa", "avanço +" + Num(2f + 0.5f * remapStage, 1) + "°" };
            Secao(lado, ref y0, "MAPA DE IGNIÇÃO", ignHint[remapAj.ignicao + 1], RemapAjuste.IgnicaoNomes, remapAj.ignicao + 1,
                i => MudarRemap(() => remapAj.ignicao = (sbyte)(i - 1)));
            Secao(lado, ref y0, "MISTURA (AFR)", "alvo " + Num(RemapAjuste.MisturaAfr[remapAj.mistura + 1]) + " : 1", RemapAjuste.MisturaNomes, remapAj.mistura + 1,
                i => MudarRemap(() => remapAj.mistura = (sbyte)(i - 1)));
            Secao(lado, ref y0, "LIMITADOR (RPM)", "corta em " + Num(corteDepois, 0), RemapAjuste.LimitadorNomes, remapAj.limitador,
                i => MudarRemap(() => remapAj.limitador = (byte)i));
            Secao(lado, ref y0, "TIPO DE CORTE", remapAj.corteIgnicao ? "seco e estalado" : "suave, sobe e desce", RemapAjuste.CorteNomes, remapAj.corteIgnicao ? 1 : 0,
                i => MudarRemap(() => remapAj.corteIgnicao = i == 1));
            Secao(lado, ref y0, "POPS & BANGS", remapAj.pops == 0 ? "sem estouros" : remapAj.pops == 1 ? "pipoca ao soltar" : "estoura alto ao soltar", RemapAjuste.PopsNomes, remapAj.pops,
                i => MudarRemap(() => remapAj.pops = (byte)i));

            }
            // ---------- dinamômetro (meio)
            PicoDinamometro(ficha, mAntes, aAntes, true, out float cv0, out float nm0, out _, out _);
            PicoDinamometro(ficha, mDepois, aDepois, true, out float cv1, out float nm1, out float rpmCv1, out _);
            var dyn = Caixa(card, new Vector2(10f, 125f), new Vector2(780f, 440f), CartaoFundo, 0.25f).rectTransform;
            Dinamometro(dyn, ficha, mAntes, aAntes, mDepois, aDepois, corteAntes, corteDepois, cv0, cv1, nm0, nm1, rpmCv1);

            // ---------- mapa de ignição (direita)
            var ign = Caixa(card, new Vector2(620f, 125f), new Vector2(400f, 440f), CartaoFundo, 0.25f).rectTransform;
            MapaEditavel(ign, aAntes, aDepois);

            // ---------- números
            float yN = -167.5f;
            Bloco(card, new Vector2(-236f, yN), "POTÊNCIA MÁXIMA", Num(cv1) + " <size=24>cv</size>", "antes " + Num(cv0) + " cv", cv0, cv1, CorPot);
            Bloco(card, new Vector2(68f, yN), "TORQUE MÁXIMO", Num(nm1) + " <size=24>Nm</size>", "antes " + Num(nm0) + " Nm", nm0, nm1, CorTorque);
            Bloco(card, new Vector2(372f, yN), "CORTE DE GIRO", Num(corteDepois, 0) + " <size=24>rpm</size>", "antes " + Num(corteAntes, 0) + " rpm", corteAntes, corteDepois, new Color(1f, 0.3f, 0.3f));
            string[] afrTxt = { "mais segura, motor mais frio", "equilíbrio força x segurança", "ajuste de mistura e consumo" };
            var bm = Caixa(card, new Vector2(676f, yN), new Vector2(288f, 115f), CartaoFundo, 0.25f).rectTransform;
            TxtEsq(bm, "MISTURA ALVO", fontSemi, 17, new Vector2(-126f, 36f), new Color(1f, 1f, 1f, 0.5f), 260f);
            TxtEsq(bm, Num(RemapAjuste.MisturaAfr[remapAj.mistura + 1]) + " <size=24>: 1</size>", fontBold, 38, new Vector2(-126f, -2f), Color.white, 260f);
            TxtEsq(bm, afrTxt[remapAj.mistura + 1], fontSemi, 17, new Vector2(-126f, -38f), remapAj.mistura > 0 ? new Color(1f, 0.65f, 0.25f) : new Color(1f, 1f, 1f, 0.55f), 270f);

            // ---------- progresso da gravação
            var prog = Caixa(card, new Vector2(220f, -295f), new Vector2(1200f, 100f), CartaoFundo, 0.25f).rectTransform;
            remapStatus = TxtEsq(prog, "", fontBold, 22, new Vector2(-575f, 20f), Color.white, 900f);
            remapPct = TxtDir(prog, "", fontBold, 22, new Vector2(575f, 20f), Color.white, 160f);
            remapBarraW = 1150f;
            Caixa(prog, new Vector2(0f, -20f), new Vector2(remapBarraW, 18f), new Color(1f, 1f, 1f, 0.07f), 0.12f);
            remapBarra = Rect(prog, "Barra", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-remapBarraW * 0.5f, -20f), new Vector2(0f, 18f));
            var bi = remapBarra.gameObject.AddComponent<Image>();
            bi.sprite = sRound; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 1f / 0.12f; bi.color = CorRemap; bi.raycastTarget = false;
            AtualizarProgresso();

            // ---------- rodapé
            float yB = -H * 0.5f + 52f;
            Botao(card, "MAPA ORIGINAL", new Vector2(-610f, yB), new Vector2(420f, 68f), new Color(1f, 1f, 1f, 0.09f), Color.white, 24,
                () => MudarRemap(() => { remapStage = 0; remapAj = default; }));
            if (RemapAlterado)
                Botao(card, "DESCARTAR", new Vector2(-260f, yB), new Vector2(240f, 68f), new Color(1f, 1f, 1f, 0.09f), Color.white, 22,
                    () => MudarRemap(IniciarRemap));
            Txt(card, "Grátis por enquanto  ·  pare a moto para gravar", fontSemi, 20, new Vector2(120f, yB), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 520f);
            var gravar = Botao(card, remapGravando ? "GRAVANDO..." : RemapAlterado ? "GRAVAR NA ECU" : "SEM ALTERAÇÕES", new Vector2(W * 0.5f - 30f - 210f, yB), new Vector2(420f, 76f),
                CorRemap, Color.white, 28, GravarRemap, IcGravar);
            gravar.interactable = RemapAlterado && !remapGravando;

            // enquanto grava, só o X (que cancela) continua clicável
            if (remapGravando)
                foreach (var b in card.GetComponentsInChildren<Button>(true))
                    if (b != fechar) b.interactable = false;
        }

        /// <summary>Uma opção da calibração: nome, explicação curta (na cor do remap) e os botões.</summary>
        void Secao(RectTransform lado, ref float y, string nome, string dica, string[] opcoes, int escolhido, Action<int> escolher)
        {
            TxtEsq(lado, nome, fontBold, 20, new Vector2(-190f, y), new Color(1f, 1f, 1f, 0.8f), 200f);
            TxtDir(lado, dica, fontSemi, 17, new Vector2(190f, y), Color.Lerp(CorRemap, Color.white, 0.4f), 220f);
            Opcoes(lado, new Vector2(0f, y - 42f), new Vector2(380f, 54f), opcoes, escolhido, CorRemap, escolher, 18);
            y -= 102f;
        }

        /// <summary>Bloco de número: valor grande e "antes" com a diferença em %.</summary>
        void Bloco(RectTransform card, Vector2 pos, string nome, string valor, string antes, float v0, float v1, Color cor)
        {
            var b = Caixa(card, pos, new Vector2(288f, 115f), CartaoFundo, 0.25f).rectTransform;
            Caixa(b, new Vector2(-140f, 0f), new Vector2(4f, 80f), cor, 0.05f);
            TxtEsq(b, nome, fontSemi, 17, new Vector2(-126f, 36f), new Color(1f, 1f, 1f, 0.5f), 260f);
            TxtEsq(b, valor, fontBold, 38, new Vector2(-126f, -2f), Color.white, 260f);
            float d = v0 > 0.01f ? (v1 / v0 - 1f) * 100f : 0f;
            string dif = Mathf.Abs(d) < 0.05f ? "<color=#9aa3ad>=</color>"
                       : d > 0f ? "<color=#40F25A>+" + Num(d) + "%</color>" : "<color=#ff5a4a>" + Num(d) + "%</color>";
            TxtEsq(b, antes + "   " + dif, fontSemi, 17, new Vector2(-126f, -38f), new Color(1f, 1f, 1f, 0.55f), 270f);
        }

        // ================================================================== dinamômetro
        void Dinamometro(RectTransform p, MotoFisica f, MotoMods m0, RemapAjuste a0, MotoMods m1, RemapAjuste a1,
                         float corte0, float corte1, float cv0, float cv1, float nm0, float nm1, float rpmCv1)
        {
            TxtEsq(p, "DINAMÔMETRO", fontBold, 22, new Vector2(-370f, 196f), Color.white, 200f);
            TxtEsq(p, "potência e torque" + (m1.turbo > 0 ? " · turbo cheio" : ""), fontSemi, 16, new Vector2(-232f, 195f), new Color(1f, 1f, 1f, 0.4f), 260f);
            // legenda
            Caixa(p, new Vector2(38f, 196f), new Vector2(22f, 5f), CorPot, 0.05f);
            TxtEsq(p, "POTÊNCIA", fontBold, 15, new Vector2(54f, 196f), CorPot, 100f);
            Caixa(p, new Vector2(150f, 196f), new Vector2(22f, 5f), CorTorque, 0.05f);
            TxtEsq(p, "TORQUE", fontBold, 15, new Vector2(166f, 196f), CorTorque, 100f);
            Caixa(p, new Vector2(250f, 196f), new Vector2(22f, 3f), new Color(1f, 1f, 1f, 0.35f), 0.05f);
            TxtEsq(p, "ANTES (apagado)", fontBold, 15, new Vector2(266f, 196f), new Color(1f, 1f, 1f, 0.45f), 130f);
            if (f == null) return;

            const float L = -318f, R = 318f, B = -158f, T = 165f;
            float rLo = Mathf.Floor(f.Idle / 1000f) * 1000f;
            float rHi = Mathf.Ceil((Mathf.Max(corte0, corte1) + 300f) / 1000f) * 1000f;
            float cvMax = Redondo(Mathf.Max(cv0, cv1) * 1.15f), nmMax = Redondo(Mathf.Max(nm0, nm1) * 1.15f);
            float X(float r) => L + (R - L) * Mathf.InverseLerp(rLo, rHi, r);
            float Ycv(float v) => B + (T - B) * Mathf.Clamp01(v / cvMax);
            float Ynm(float v) => B + (T - B) * Mathf.Clamp01(v / nmMax);

            // grade e escalas (cv à esquerda, Nm à direita, rpm embaixo)
            var grade = new Color(1f, 1f, 1f, 0.06f);
            for (int i = 0; i <= 4; i++)
            {
                float y = Mathf.Lerp(B, T, i / 4f);
                Traco(p, new Vector2(L, y), new Vector2(R, y), 1.5f, grade);
                TxtDir(p, Mathf.RoundToInt(cvMax * i / 4f).ToString(), fontSemi, 15, new Vector2(L - 8f, y), new Color(CorPot.r, CorPot.g, CorPot.b, 0.75f), 50f);
                TxtEsq(p, Mathf.RoundToInt(nmMax * i / 4f).ToString(), fontSemi, 15, new Vector2(R + 8f, y), new Color(CorTorque.r, CorTorque.g, CorTorque.b, 0.75f), 50f);
            }
            float passo = rHi - rLo > 8000f ? 2000f : 1000f;
            for (float r = rLo; r <= rHi + 1f; r += passo)
            {
                Traco(p, new Vector2(X(r), B), new Vector2(X(r), T), 1.5f, grade);
                Txt(p, Mathf.RoundToInt(r / 1000f) + "k", fontSemi, 15, new Vector2(X(r), B - 16f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 60f);
            }
            TxtEsq(p, "cv", fontBold, 15, new Vector2(L - 2f, T + 18f), CorPot, 40f);
            TxtDir(p, "Nm", fontBold, 15, new Vector2(R + 2f, T + 18f), CorTorque, 40f);
            Txt(p, "rpm", fontSemi, 15, new Vector2(R - 10f, B - 34f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.4f), 60f);

            // corte de giro (linha vermelha) antes e depois
            if (Mathf.Abs(corte1 - corte0) > 1f)
                Traco(p, new Vector2(X(corte0), B), new Vector2(X(corte0), T), 1.5f, new Color(1f, 0.3f, 0.25f, 0.3f));
            Traco(p, new Vector2(X(corte1), B), new Vector2(X(corte1), T), 2f, new Color(1f, 0.3f, 0.25f, 0.85f));
            Txt(p, "CORTE", fontBold, 14, new Vector2(X(corte1) - 26f, T - 10f), TextAnchor.MiddleCenter, new Color(1f, 0.4f, 0.35f), 60f);

            // curvas: antes (apagadas, finas) e depois (acesas)
            Curva(p, f, m0, a0, corte0, X, Ycv, Ynm, 2f, 0.32f);
            Curva(p, f, m1, a1, corte1, X, Ycv, Ynm, 3.5f, 1f);

            // pico de potência
            Vector2 pk = new Vector2(X(rpmCv1), Ycv(cv1));
            Img(p, sCircle, pk, new Vector2(14f, 14f), Color.white);
            Img(p, sCircle, pk, new Vector2(9f, 9f), CorPot);
            float lx = Mathf.Clamp(pk.x - 70f, L + 70f, R - 70f);
            Txt(p, Num(cv1) + " cv @ " + Num(rpmCv1, 0), fontBold, 16, new Vector2(lx, Mathf.Min(pk.y + 20f, T + 2f)), TextAnchor.MiddleCenter, Color.white, 200f);
        }

        void Curva(RectTransform p, MotoFisica f, MotoMods m, RemapAjuste a, float corte,
                   Func<float, float> X, Func<float, float> Ycv, Func<float, float> Ynm, float w, float alfa)
        {
            const int N = 44;
            float tb = RemapAjuste.FatorTurboCheio(m, a);
            Vector2 pc = default, pn = default;
            for (int i = 0; i <= N; i++)
            {
                float r = Mathf.Lerp(f.Idle, corte, i / (float)N);
                float t = f.TorqueEm(r) * RemapAjuste.FatorTorque(m, a, r / Mathf.Max(1000f, f.Corte)) * tb;
                var c = new Vector2(X(r), Ycv(t * r / 7023.5f));
                var n = new Vector2(X(r), Ynm(t));
                if (i > 0)
                {
                    Traco(p, pc, c, w, new Color(CorPot.r, CorPot.g, CorPot.b, alfa));
                    Traco(p, pn, n, w, new Color(CorTorque.r, CorTorque.g, CorTorque.b, alfa));
                }
                pc = c; pn = n;
            }
        }

        /// <summary>Linha reta de a até b (uma imagem fina girada).</summary>
        void Traco(RectTransform p, Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            var rt = Rect(p, "Linha", new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), a, new Vector2(len + w * 0.5f, w));
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            var im = rt.gameObject.AddComponent<Image>();
            im.color = c;
            im.raycastTarget = false;
        }

        /// <summary>Arredonda para cima num valor "bonito" de escala (múltiplo de 4 para as 4 divisões).</summary>
        static float Redondo(float v)
        {
            float passo = v > 200f ? 40f : v > 100f ? 20f : v > 40f ? 8f : 4f;
            return Mathf.Max(passo, Mathf.Ceil(v / passo) * passo);
        }

        // ================================================================== mapa de ignição
        /// <summary>Avanço de ignição (graus antes do PMS) numa célula: x = giro/corte, carga 0..1.</summary>
        static int Avanco(RemapAjuste a, int stage, float x, float carga)
        {
            float adv = RemapAjuste.Avanco(a, stage, x, carga);
            return Mathf.Clamp(Mathf.RoundToInt(adv), 4, 44);
        }

        void MapaIgnicao(RectTransform p, RemapAjuste a0, int st0, RemapAjuste a1, int st1)
        {
            TxtEsq(p, "MAPA DE IGNIÇÃO", fontBold, 22, new Vector2(-182f, 196f), Color.white, 300f);
            TxtEsq(p, "avanço (°) · carga x giro", fontSemi, 16, new Vector2(-182f, 172f), new Color(1f, 1f, 1f, 0.4f), 300f);
            const int C = 8, Lns = 6;
            const float cw = 40f, chh = 42f;
            float x0 = -182f + 46f + cw * 0.5f, yTop = 128f;
            Txt(p, "%", fontBold, 15, new Vector2(-182f + 22f, yTop + 30f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), 40f);
            for (int li = 0; li < Lns; li++)
            {
                float carga = 1f - li / (float)(Lns - 1) * 0.75f;   // 100% .. 25%
                float y = yTop - li * (chh + 2f);
                Txt(p, Mathf.RoundToInt(carga * 100f).ToString(), fontBold, 15, new Vector2(-182f + 22f, y), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.5f), 40f);
                for (int ci = 0; ci < C; ci++)
                {
                    float x = (ci + 1f) / C;
                    int v1 = Avanco(a1, st1, x, carga), v0 = Avanco(a0, st0, x, carga);
                    float h = Mathf.Lerp(0.62f, 0f, Mathf.InverseLerp(6f, 40f, v1));   // azul (pouco) .. vermelho (muito)
                    var pos = new Vector2(x0 + ci * (cw + 2f), y);
                    Caixa(p, pos, new Vector2(cw, chh), Color.HSVToRGB(h, 0.7f, 0.72f), 0.12f);
                    if (v1 != v0) Contorno(p, pos, new Vector2(cw, chh), Color.white, 0.25f);
                    Txt(p, v1.ToString(), fontBold, 17, pos + new Vector2(0f, 1f), TextAnchor.MiddleCenter, Color.white, cw);
                }
            }
            float yR = yTop - Lns * (chh + 2f) + 14f;
            float corte = 0f;
            var f = MotoFisica.Para(KxGame.MotoAtual);
            if (f != null) corte = f.Corte;
            for (int ci = 0; ci < C; ci++)
                Txt(p, corte > 0f ? Num(corte * (ci + 1f) / C / 1000f, 1) : "", fontSemi, 14, new Vector2(x0 + ci * (cw + 2f), yR), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.45f), cw + 4f);
            Txt(p, "rpm x 1000   ·   <color=#ffffff>borda branca</color> = célula alterada", fontSemi, 15, new Vector2(0f, yR - 26f), TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.4f), 380f);
        }

        // ================================================================== gravar
        void GravarRemap()
        {
            if (remapGravando || moto == null) return;
            if (!RemapAlterado) { Toast("Nada para gravar: a calibração é igual à da moto"); return; }
            var game = KxGame.Instance;
            string erro = game != null ? game.PodeMexer(localAberto) : "Sem moto.";
            if (erro != null) { Toast(erro); return; }
            if (moto.SpeedKmh > 3f) { Toast("Pare a moto para gravar a ECU"); return; }
            remapMotoAlvo = moto; remapMotoTipo = KxGame.MotoAtual;
            remapGravando = true;
            remapGravouAgora = false;
            remapT = 0f;
            RefreshLocalPanel();
        }

        /// <summary>Chamado todo quadro (UpdateLocais): luz da ECU piscando e a barra de gravação.</summary>
        void UpdateRemap()
        {
            if (remapLed != null)
            {
                float pisca = remapGravando ? 0.18f : 1.2f;
                bool aceso = Time.unscaledTime % pisca < pisca * 0.6f;
                remapLed.color = aceso ? (remapGravando ? new Color(1f, 0.75f, 0.2f) : Verde) : new Color(0.1f, 0.3f, 0.15f);
            }
            if (!remapGravando) return;
            if (!LocalOpen || localAberto == null) { remapGravando = false; return; }
            if (moto != remapMotoAlvo || KxGame.MotoAtual != remapMotoTipo || KxGame.Instance == null || KxGame.Instance.PodeMexer(localAberto) != null)
            {
                remapGravando = false; Toast("Gravação interrompida: mantenha a mesma moto parada no serviço."); RefreshLocalPanel(); return;
            }
            remapT += Time.deltaTime / DuracaoGravar;
            if (remapT < 1f) { AtualizarProgresso(); return; }

            // terminou: agora sim a moto muda
            remapGravando = false;
            remapGravouAgora = true;
            var k = RemapModsPendentes();
            KxGame.Instance?.InstalarRemap(k, remapAj);
            Toast("Remap gravado: " + MotoMods.RemapNomes[k.remap]);
            RefreshLocalPanel();
        }

        void AtualizarProgresso()
        {
            if (remapStatus == null || remapBarra == null) return;
            float t = remapGravando ? Mathf.Clamp01(remapT) : remapGravouAgora ? 1f : 0f;
            remapBarra.sizeDelta = new Vector2(remapBarraW * t, 18f);
            var img = remapBarra.GetComponent<Image>();
            if (img != null) img.color = remapGravouAgora && !remapGravando ? Verde : CorRemap;
            if (remapGravando)
            {
                string fase = t < 0.12f ? "Preparando a calibração..."
                            : t < 0.30f ? "Guardando a calibração anterior..."
                            : t < 0.42f ? "Validando os valores do mapa..."
                            : t < 0.90f ? "Gravando " + MotoMods.RemapNomes[remapStage] + "  ·  setor " + (1 + Mathf.FloorToInt((t - 0.42f) / 0.48f * 32f)) + " de 32"
                            : "Aplicando os ajustes na moto...";
                remapStatus.text = "<color=#FFB347>NÃO DESLIGUE A MOTO</color>   " + fase;
                remapPct.text = Mathf.FloorToInt(t * 100f) + "%";
            }
            else if (remapGravouAgora)
            {
                remapStatus.text = "<color=#40F25A>GRAVAÇÃO CONCLUÍDA</color>   " + MotoMods.RemapNomes[moto != null ? moto.mods.remap : 0] + " ativo na moto. Bora testar!";
                remapPct.text = "100%";
            }
            else if (RemapAlterado)
            {
                remapStatus.text = "Calibração alterada  ·  confira o dinamômetro e toque em GRAVAR NA ECU";
                remapPct.text = "";
            }
            else
            {
                remapStatus.text = "ECU sincronizada  ·  escolha um estágio ou ajuste a calibração ao lado";
                remapPct.text = "";
            }
        }
    }
}
