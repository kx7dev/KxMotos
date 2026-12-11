using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Oficina · EFEITOS DE ESCAPAMENTO: perfil de pops, cor da chama (natural ou cosmética), brilho e som, com prévia ao vivo da
    /// moto real. Nada é gravado até SALVAR; sair da aba devolve o que estava salvo. A prévia não liga o motor, não esquenta a
    /// moto e não vai para a sala.
    /// </summary>
    public partial class Hud
    {
        bool fxAberto, fxComparando, fxCorLivre, fxFocoBoca = true; int fxCanal; EfeitoEscape fxEdicao; MotoController fxMoto; OficinaPreview fxPreview; Text fxEstado;
        readonly List<(float em, EventoEscape ev, int boca)> fxFila = new List<(float, EventoEscape, int)>(); readonly EscapeCombustao fxCombustao = new EscapeCombustao(); int fxSemente = 1;
        static readonly string[] FxPerfis = { "ORIGINAL", "ESPORTIVO", "POPS & BANGS", "PERSONALIZADO" };
        static readonly string[] FxTextos =
        {
            "Mapa de fábrica: quase silencioso. Estala só em situações extremas.", "Mistura um pouco mais rica ao fechar a mão e nas reduções.",
            "Mapa de pops: estouros na desaceleração, com o escape quente.", "Você escolhe a quantidade, o timbre e o volume dos estouros."
        };

        void FxAbrir()
        {
            var sis = EscapeSistema.Garantir(moto); if (sis == null) return; sis.Atualizar(); if (fxAberto && fxMoto == moto) return;
            fxAberto = true; fxMoto = moto; fxComparando = false; fxEdicao = sis.EfeitoSalvo; fxCorLivre = fxEdicao.colorida && FxIndiceCor() < 0; fxCombustao.Semear((uint)(Time.frameCount * 7919 + 13));
        }
        /// <summary>Sai da aba sem gravar: volta ao efeito salvo e para a prévia.</summary>
        void FxFechar()
        {
            if (!fxAberto) return; fxAberto = false; fxFila.Clear(); fxPreview = null; fxEstado = null; if (fxMoto == null) return; var sis = fxMoto.GetComponent<EscapeSistema>(); if (sis != null) { sis.Chamas?.Parar(); sis.DefinirEfeito(sis.EfeitoSalvo, false); } fxMoto = null;
        }
        int FxIndiceCor() { if (!fxEdicao.colorida) return 0; for (int i = 1; i < EfeitoEscape.Cores.Length; i++) { var c = EfeitoEscape.Cores[i]; if (FxIgual(c.a, fxEdicao.corA) && FxIgual(c.b, fxEdicao.corB)) return i; } return -1; }
        static bool FxIgual(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;
        void FxMudar(bool redesenhar, bool testar = false)
        {
            fxComparando = false; EscapeSistema.Garantir(moto).DefinirEfeito(fxEdicao, false); if (testar) FxTestar(-1); if (redesenhar) RefreshLocalPanel(); else FxTextoEstado();
        }
        bool FxPendente => fxAberto && moto != null && !EscapeSistema.Garantir(moto).EfeitoSalvo.Equals(fxEdicao.Limitado());
        void FxTextoEstado() { if (fxEstado == null) return; bool p = FxPendente; fxEstado.text = fxComparando ? "Comparando: mostrando o padrão de fábrica" : p ? "Prévia · salve para usar na rua e mostrar na sala" : "Salvo nesta moto · visível na sala"; fxEstado.color = fxComparando ? new Color(.5f, .8f, 1f) : p ? CorOficina : Verde; }

        /// <summary>Estouro de teste com o caráter do escapamento instalado; a chama aparece no maior tamanho que ele deixa passar.</summary>
        void FxTestar(int boca)
        {
            var sis = EscapeSistema.Garantir(moto); if (sis.Ficha == null || moto.exhaust == null) return; var ev = fxCombustao.Testar(.92f, sis.Ficha.combustao, sis.Efeito.PerfilMotor); ev.chama = Mathf.Max(ev.chama, .42f); ev.semente = (ushort)(fxSemente++ * 977 & 4095); moto.exhaust.Disparar(ev, boca, true);
        }
        void FxSequencia()
        {
            fxFila.Clear(); var sis = EscapeSistema.Garantir(moto); if (sis.Ficha == null) return; int perfil = sis.Efeito.PerfilMotor; float q = sis.Efeito.Quantidade; var rng = new System.Random(fxSemente++ * 7717); int n = perfil == 2 ? 5 + Mathf.RoundToInt(4f * q) : perfil == 1 ? 4 : 2; float t = Time.unscaledTime + .05f;
            for (int i = 0; i < n; i++) { float queda = 1f - .55f * i / n, e = Mathf.Clamp01((perfil == 2 ? .78f : perfil == 1 ? .42f : .16f) * queda * (.55f + .75f * (float)rng.NextDouble())); var ev = fxCombustao.Testar(e, sis.Ficha.combustao, perfil); ev.semente = (ushort)rng.Next(4096); fxFila.Add((t, ev, -1)); t += .07f + .30f * (float)rng.NextDouble() * (float)rng.NextDouble() + .05f * i / n; }
        }
        void FxQuadro()
        {
            if (!fxAberto) return; if (localPanel == null || !localPanel.activeSelf || moto == null || fxMoto != moto) { FxFechar(); return; }
            for (int i = 0; i < fxFila.Count; i++) if (Time.unscaledTime >= fxFila[i].em) { moto.exhaust?.Disparar(fxFila[i].ev, fxFila[i].boca, true); fxFila.RemoveAt(i--); }
        }

        void BuildEscapeContent(RectTransform card)
        {
            FxAbrir(); var sis = EscapeSistema.Garantir(moto); Color fundo = new Color(.085f, .105f, .13f), muted = new Color(.76f, .81f, .86f); var slot = moto.GetComponent<MotoMontagem>()?.Encontrar(MotoSlot.Escape); string peca = slot?.variantes.Find(v => v.id == slot.exibida)?.nome ?? "Original"; int saidas = moto.exhaust != null ? moto.exhaust.Bocas.Count : 0; bool sem = slot != null && slot.exibida == "nenhuma";

            // ---------- prévia
            TxtEsq(card, "EFEITOS DE ESCAPAMENTO", fontBold, 27, new Vector2(-712f, 300f), Color.white, 500f);
            TxtDir(card, peca.ToUpperInvariant() + "  ·  " + (saidas == 1 ? "1 SAÍDA" : saidas + " SAÍDAS"), fontSemi, 20, new Vector2(70f, 300f), muted, 420f);
            var rt = Rect(card, "Prévia do escapamento", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-321f, 22f), new Vector2(782f, 508f)); rt.gameObject.AddComponent<RawImage>(); fxPreview = rt.gameObject.AddComponent<OficinaPreview>(); fxPreview.Preparar(moto); if (fxFocoBoca) fxPreview.FocarBoca();
            TxtEsq(card, "ARRASTE PARA GIRAR · USE +/− PARA ZOOM", fontSemi, 16, new Vector2(-700f, 254f), muted, 500f);
            float y = -262f; var pv = fxPreview;
            Botao(card, fxFocoBoca ? "VER MOTO INTEIRA" : "FOCAR SAÍDA", new Vector2(-572f, y), new Vector2(280f, 44f), fundo, Color.white, 20, () => { fxFocoBoca = !fxFocoBoca; RefreshLocalPanel(); });
            Botao(card, "−", new Vector2(-400f, y), new Vector2(50f, 44f), fundo, Color.white, 25, () => pv.Zoom(.2f)); Botao(card, "+", new Vector2(-342f, y), new Vector2(50f, 44f), fundo, Color.white, 25, () => pv.Zoom(-.2f));
            var comp = Botao(card, fxComparando ? "VOLTAR À MINHA COR" : "COMPARAR COM ORIGINAL", new Vector2(-120f, y), new Vector2(380f, 44f), fxComparando ? new Color(.2f, .45f, .7f) : fundo, Color.white, 20, () => { fxComparando = !fxComparando; sis.DefinirEfeito(fxComparando ? EfeitoEscape.Padrao : fxEdicao, false); FxTestar(-1); RefreshLocalPanel(); });
            y = -322f; TxtEsq(card, "TESTAR", fontBold, 19, new Vector2(-712f, y), muted, 90f); int nb = saidas > 1 ? saidas + 1 : 1; float w = 680f / nb;
            for (int i = 0; i < nb; i++) { int b = saidas > 1 ? i - 1 : -1; var t = Botao(card, saidas > 1 && i > 0 ? "SAÍDA " + i : saidas > 1 ? "TODAS" : "ESTOURO", new Vector2(-610f + w * (i + .5f), y), new Vector2(w - 8f, 48f), i == 0 ? new Color(.45f, .22f, .06f) : fundo, Color.white, 20, () => FxTestar(b)); t.interactable = saidas > 0; }
            y = -382f; var seq = Botao(card, "OUVIR SEQUÊNCIA DE POPS", new Vector2(-321f, y), new Vector2(782f, 50f), fundo, Color.white, 22, FxSequencia); seq.interactable = saidas > 0;
            float abre = sis.Ficha != null ? sis.Ficha.combustao.abertura : 1f;
            TxtEsq(card, sem ? (sis.Ficha != null && sis.Ficha.TemCatalisador ? "Só o cano, mas com o catalisador no coletor: estala mais do que cospe fogo." : "Só o cano: nada segura a chama. Aparece com o conjunto quente.") : abre < .4f ? "Este escapamento segura a chama: na rua quase só se ouve o estouro." : abre < .75f ? "Escapamento com miolo: chama só nos estouros fortes, com o conjunto quente." : "Escapamento aberto: a chama aparece com o conjunto quente.", fontSemi, 18, new Vector2(-712f, -424f), muted, 790f);
            Botao(card, "FECHAR", new Vector2(-601f, -463f), new Vector2(222f, 46f), Accent, Color.white, 21, CloseLocalPanel); fxEstado = TxtEsq(card, "", fontSemi, 19, new Vector2(-470f, -463f), muted, 560f); FxTextoEstado();

            // ---------- perfil
            const float X = 412f, L = 610f; float e = X - L * .5f; TxtEsq(card, "PERFIL", fontBold, 20, new Vector2(e, 300f), muted, 300f);
            Opcoes(card, new Vector2(X, 262f), new Vector2(L, 46f), FxPerfis, fxEdicao.perfil, CorOficina, i => { fxEdicao.perfil = i; FxMudar(true); FxSequencia(); }, 17);
            TxtEsq(card, FxTextos[fxEdicao.perfil], fontSemi, 17, new Vector2(e, 222f), muted, L);

            // ---------- cor
            int cor = fxCorLivre ? -1 : FxIndiceCor(); TxtEsq(card, "COR DA CHAMA", fontBold, 20, new Vector2(e, 182f), muted, 260f); TxtDir(card, cor >= 0 ? EfeitoEscape.Cores[cor].nome : "PERSONALIZADA", fontBold, 20, new Vector2(e + L, 182f), Color.white, 300f);
            int n = EfeitoEscape.Cores.Length + 1; const float G = 8f; float lw = (L - 5f * G) / 6f;
            for (int i = 0; i < n; i++)
            {
                int k = i; bool livre = i == n - 1, on = livre ? cor < 0 : cor == i; Color c = livre ? new Color(.16f, .18f, .21f) : i == 0 ? new Color(1f, .58f, .16f) : (Color)EfeitoEscape.Cores[i].a;
                var b = Botao(card, livre ? "OUTRA" : i == 0 ? "NATURAL" : "", new Vector2(e + lw * .5f + i % 6 * (lw + G), 138f - i / 6 * 52f), new Vector2(lw, 44f), c, livre ? Color.white : new Color(.12f, .06f, .02f), 17, () => { if (livre) { fxCorLivre = true; fxEdicao.colorida = true; } else { fxCorLivre = false; fxEdicao.colorida = k > 0; if (k > 0) { fxEdicao.corA = EfeitoEscape.Cores[k].a; fxEdicao.corB = EfeitoEscape.Cores[k].b; } } FxMudar(true, true); });
                if (on) Contorno(b.transform, Vector2.zero, new Vector2(lw + 6f, 50f), Color.white, .34f); if (!livre && i > 0) Caixa(b.transform, new Vector2(0f, -15f), new Vector2(lw - 14f, 7f), EfeitoEscape.Cores[i].b, .1f).raycastTarget = false;
            }
            y = 34f;
            if (cor < 0)
            {
                Opcoes(card, new Vector2(X, y), new Vector2(L, 40f), new[] { "COR DO MIOLO", "COR DAS PONTAS" }, fxCanal, new Color(.2f, .45f, .7f), i => { fxCanal = i; RefreshLocalPanel(); }, 18); Color a = fxCanal == 0 ? fxEdicao.corA : fxEdicao.corB; y -= 46f;
                var am = Caixa(card, new Vector2(X, y + 18f), new Vector2(L, 6f), a, .1f); void Cor(int canal, float v) { Color z = fxCanal == 0 ? fxEdicao.corA : fxEdicao.corB; z[canal] = v; if (fxCanal == 0) fxEdicao.corA = z; else fxEdicao.corB = z; am.color = z; FxMudar(false); }
                ControleSlider(card, new Vector2(X, y - 8f), L, "VERMELHO", a.r, 0f, 1f, v => Cor(0, v)); ControleSlider(card, new Vector2(X, y - 50f), L, "VERDE", a.g, 0f, 1f, v => Cor(1, v)); ControleSlider(card, new Vector2(X, y - 92f), L, "AZUL", a.b, 0f, 1f, v => Cor(2, v)); y -= 138f;
            }
            else { TxtEsq(card, cor == 0 ? "A cor sai da mistura: rica fica amarela e laranja, pobre fica azul." : "Cor só de aparência: não muda potência, calor nem som.", fontSemi, 17, new Vector2(e, y), muted, L); y -= 46f; }
            ControleSlider(card, new Vector2(X, y), L, "BRILHO DA CHAMA", fxEdicao.intensidade, .5f, 1.25f, v => { fxEdicao.intensidade = v; FxMudar(false); }); y -= 44f;
            if (fxEdicao.perfil == EfeitoEscape.Personalizado)
            {
                ControleSlider(card, new Vector2(X, y), L, "QUANTIDADE", fxEdicao.frequencia, 0f, 1.5f, v => { fxEdicao.frequencia = v; FxMudar(false); }); y -= 44f;
                var timbre = fxEdicao.timbre; ControleSlider(card, new Vector2(X, y), L, "GRAVE / AGUDO", timbre, -1f, 1f, v => { fxEdicao.timbre = Mathf.Round(v * 5f) / 5f; FxMudar(false); }); y -= 44f;   // degraus: cada timbre refaz os sons
                ControleSlider(card, new Vector2(X, y), L, "VOLUME DOS POPS", fxEdicao.volume, .4f, 1.1f, v => { fxEdicao.volume = v; FxMudar(false); });
            }
            bool pend = FxPendente; Botao(card, "SALVAR", new Vector2(X + 155f, -398f), new Vector2(300f, 60f), pend ? CorOficina : new Color(.42f, .33f, .18f), Color.black, 26, FxSalvar);
            Botao(card, "RESTAURAR ORIGINAL", new Vector2(X - 155f, -398f), new Vector2(300f, 60f), fundo, Color.white, 20, () => { fxEdicao = EfeitoEscape.Padrao; fxCorLivre = false; FxMudar(true, true); });
            Botao(card, "LIMPAR FULIGEM E MANCHAS DE CALOR", new Vector2(X, -463f), new Vector2(L, 46f), fundo, Color.white, 18, () => { sis.LimparMetal(); Toast("Escapamento limpo"); });
        }
        void FxSalvar()
        {
            var sis = EscapeSistema.Garantir(moto); fxComparando = false; fxEdicao = fxEdicao.Limitado(); sis.DefinirEfeito(fxEdicao, true);
            // o mapa de pops da ECU (remap) e o perfil são o mesmo ajuste: gravar aqui atualiza lá
            if (moto.mods.propsBangs != fxEdicao.UsaMapaPops) { var m = moto.mods; m.propsBangs = fxEdicao.UsaMapaPops; KxGame.Instance.InstalarMods(m); }
            Toast("Efeito de escapamento salvo na " + KxGame.MotoNomes[KxGame.MotoAtual]); RefreshLocalPanel();
        }
    }
}
