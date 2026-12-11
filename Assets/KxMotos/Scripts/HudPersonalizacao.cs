using System;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    public partial class Hud
    {
        int oficinaAba;
        string pecaSelecionada;
        ScrollRect listaPecas;
        float rolagemPecas = 1f;

        void AbasOficina(RectTransform card)
        {
            Opcoes(card, new Vector2(0f, OficinaH * 0.5f - 146f), new Vector2(1340f, 48f),
                new[] { "MECÂNICA", "MONTAGEM E ACESSÓRIOS", "EFEITOS DE ESCAPAMENTO", "PINTURA" }, oficinaAba == 3 ? 2 : oficinaAba == 2 ? 3 : oficinaAba, CorOficina, i =>
                { moto.GetComponent<MotoMontagem>()?.CancelarPrevia();moto.GetComponent<MotoPersonalizacao>()?.CancelarPrevia();FxFechar();oficinaAba = i == 2 ? 3 : i == 3 ? 2 : i; rolagemPecas = 1f; RefreshLocalPanel(); }, 23);
        }
        /// <summary>Cor principal (menu e cartão da oficina). As motos importadas não usam o material "Pintura": a lataria delas é pintada por região.</summary>
        void CorPrincipal(int i)
        {
            MotoVisual.SetPaint(Cores[i].cor); KxGame.SalvarCor(KxGame.MotoAtual, i);
            if (moto != null && (moto.modeloPG2 || KxGame.MotoAtual == 8)) moto.GetComponent<MotoPersonalizacao>()?.PintarCarroceria(Cores[i].cor, 2);
        }

        // paleta pronta: claras, escuras, neutras, saturadas e cores de fábrica conhecidas
        static readonly Color32[] Paleta =
        {
            new Color32(236,237,240,255), new Color32(196,199,204,255), new Color32(128,132,138,255), new Color32(66,70,76,255), new Color32(28,30,33,255), new Color32(8,8,10,255), new Color32(70,46,30,255), new Color32(176,140,92,255),
            new Color32(150,118,52,255), new Color32(232,196,40,255), new Color32(240,122,18,255), new Color32(222,62,14,255), new Color32(196,14,18,255), new Color32(122,8,20,255), new Color32(206,20,86,255), new Color32(238,132,164,255),
            new Color32(110,30,150,255), new Color32(58,28,110,255), new Color32(18,30,96,255), new Color32(10,56,176,255), new Color32(24,116,214,255), new Color32(96,176,226,255), new Color32(16,150,170,255), new Color32(60,208,190,255),
            new Color32(8,72,60,255), new Color32(18,112,52,255), new Color32(80,176,48,255), new Color32(168,220,30,255), new Color32(86,98,52,255), new Color32(150,160,128,255), new Color32(226,214,190,255), new Color32(44,58,74,255),
        };
        string regiaoPintura; bool pinturaDetalhe; float edH, edS, edV; string edDe;
        InputField campoHex; Image amostraCor;
        static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        void BuildPersonalizacaoContent(RectTransform card)
        {
            var custom = moto.GetComponent<MotoPersonalizacao>(); if (custom == null) return; Color muted = new Color(.76f, .81f, .86f);
            Opcoes(card, new Vector2(-494f, 299f), new Vector2(450f, 46f), new[] { "REGIÕES", "PEÇA POR PEÇA" }, pinturaDetalhe ? 1 : 0, CorOficina, i => { pinturaDetalhe = i == 1; rolagemPecas = 1f; pecaSelecionada = null; RefreshLocalPanel(); }, 21);
            // o que pode ser escolhido: regiões inteiras ou cada peça delas
            var nomes = new System.Collections.Generic.List<string>(); var grupos = new System.Collections.Generic.List<System.Collections.Generic.List<MotoPersonalizacao.Peca>>();
            foreach (var r in custom.Regioes)
                if (!pinturaDetalhe) { nomes.Add(r.nome); grupos.Add(r.pecas); }
                else { int n = 0; foreach (var p in r.pecas) { n++; nomes.Add(r.pecas.Count == 1 ? r.nome : r.nome + " · " + n); grupos.Add(new System.Collections.Generic.List<MotoPersonalizacao.Peca> { p }); } }
            int atual = Mathf.Max(0, nomes.IndexOf(pinturaDetalhe ? pecaSelecionada : regiaoPintura));
            TxtEsq(card, (pinturaDetalhe ? nomes.Count + " PEÇAS" : nomes.Count + " REGIÕES") + " PINTÁVEIS", fontBold, 21, new Vector2(-708f, 248f), new Color(0.87f, 0.86f, 0.8f), 460f);
            var viewport = Rect(card, "Lista de regiões", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-494f, -70f), new Vector2(450f, 580f));
            viewport.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.045f, 0.06f); viewport.gameObject.AddComponent<RectMask2D>();
            listaPecas = viewport.gameObject.AddComponent<ScrollRect>(); listaPecas.viewport = viewport; listaPecas.horizontal = false; listaPecas.movementType = ScrollRect.MovementType.Clamped; listaPecas.scrollSensitivity = 45f;
            var conteudo = Rect(viewport, "Regiões", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(450f, Mathf.Max(580f, nomes.Count * 58f))); listaPecas.content = conteudo;
            for (int i = 0; i < nomes.Count; i++)
            {
                int k = i; bool on = i == atual; var st = custom.Estado(grupos[i][0]);
                var b = Botao(conteudo, "", new Vector2(0f, -29f - i * 58f), new Vector2(438f, 54f), on ? CorOficina : new Color(0.09f, 0.105f, 0.125f), Color.white, 22, () => { if (pinturaDetalhe) pecaSelecionada = nomes[k]; else regiaoPintura = nomes[k]; RefreshLocalPanel(); });
                var br = (RectTransform)b.transform; br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
                Caixa(b.transform, new Vector2(-190f, 0f), new Vector2(34f, 34f), new Color(1f, 1f, 1f, .22f), 0.2f); Caixa(b.transform, new Vector2(-190f, 0f), new Vector2(30f, 30f), st.pintada ? st.cor : grupos[i][0].original, 0.2f);
                TxtEsq(b.transform, nomes[i], fontBold, 21, new Vector2(-160f, 8f), on ? Color.black : Color.white, 360f);
                TxtEsq(b.transform, st.pintada ? MotoPersonalizacao.Acabamentos[Mathf.Clamp(st.acabamento, 0, 7)] + "  " + Hex(st.cor) : "DE FÁBRICA", fontSemi, 15, new Vector2(-160f, -13f), on ? new Color(.22f, .14f, .02f) : muted, 360f);
            }
            Canvas.ForceUpdateCanvases(); listaPecas.verticalNormalizedPosition = rolagemPecas;
            var preview = Rect(card, "Prévia ao vivo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(245f, 108f), new Vector2(916f, 372f));
            preview.gameObject.AddComponent<RawImage>(); var pv = preview.gameObject.AddComponent<OficinaPreview>(); pv.Preparar(moto);
            TxtEsq(card, "ARRASTE PARA GIRAR · RODA DO MOUSE APROXIMA", fontSemi, 17, new Vector2(-204f, 305f), muted, 820f);
            if (nomes.Count == 0) { Txt(card, "Este modelo não tem regiões pintáveis.", fontSemi, 25, new Vector2(245f, -136f), TextAnchor.MiddleCenter, Color.white, 900f); Botao(card, "FECHAR", new Vector2(575f, -453f), new Vector2(250f, 50f), Accent, Color.white, 23, CloseLocalPanel); return; }

            var alvo = grupos[atual]; var e = custom.Estado(alvo[0]); Color c = e.pintada ? e.cor : alvo[0].original; int acab = e.pintada ? e.acabamento : 2; string chave = nomes[atual];
            if (edDe != chave || Mathf.Abs(Color.HSVToRGB(edH, edS, edV).r - c.r) + Mathf.Abs(Color.HSVToRGB(edH, edS, edV).g - c.g) + Mathf.Abs(Color.HSVToRGB(edH, edS, edV).b - c.b) > .02f) { Color.RGBToHSV(c, out edH, out edS, out edV); edDe = chave; }
            void Tinta(Color nova, int a) { custom.IniciarPrevia(); foreach (var p in alvo) custom.Pintar(p, nova, a); }
            void Vivo() { var n = Color.HSVToRGB(edH, edS, edV); Tinta(n, custom.Estado(alvo[0]).acabamento); if (amostraCor != null) amostraCor.color = n; if (campoHex != null && !campoHex.isFocused) campoHex.SetTextWithoutNotify(Hex(n)); }
            TxtEsq(card, chave.ToUpperInvariant(), fontBold, 28, new Vector2(-204f, -100f), Color.white, 600f);
            for (int i = 0; i < Paleta.Length; i++)
            {
                Color cor = Paleta[i]; var b = Botao(card, "", new Vector2(-184f + i % 16 * 57f, -134f - i / 16 * 40f), new Vector2(51f, 34f), cor, Color.white, 20, () => { Tinta(cor, acab); Color.RGBToHSV(cor, out edH, out edS, out edV); RefreshLocalPanel(); });
                if (e.pintada && Vector4.Distance(e.cor, cor) < 0.01f) Icon(b.transform, '\ue5ca', 24, Vector2.zero, cor.grayscale > 0.55f ? Color.black : Color.white);
            }
            if (!e.pintada && alvo[0].original.maxColorComponent < .99f) acab = 2;
            ControleSlider(card, new Vector2(108f, -218f), 640f, "MATIZ", edH, 0f, 1f, v => { edH = v; if (edS < .05f) edS = .75f; if (edV < .05f) edV = .6f; Vivo(); });
            ControleSlider(card, new Vector2(108f, -258f), 640f, "SATURAÇÃO", edS, 0f, 1f, v => { edS = v; Vivo(); });
            ControleSlider(card, new Vector2(108f, -298f), 640f, "BRILHO", edV, 0f, 1f, v => { edV = v; Vivo(); });
            amostraCor = Caixa(card, new Vector2(580f, -232f), new Vector2(236f, 46f), c, .25f); Contorno(card, new Vector2(580f, -232f), new Vector2(236f, 46f), new Color(1f, 1f, 1f, .3f), .25f);
            campoHex = MakeInput(card, new Vector2(580f, -288f), new Vector2(236f, 46f), "#RRGGBB ou R,G,B", 24); campoHex.characterLimit = 13; campoHex.text = Hex(c);
            campoHex.onEndEdit.AddListener(t => { if (LerCor(t, out var n)) { Tinta(n, custom.Estado(alvo[0]).acabamento); Color.RGBToHSV(n, out edH, out edS, out edV); } else Toast("Cor inválida: use #RRGGBB ou R,G,B"); RefreshLocalPanel(); });
            Opcoes(card, new Vector2(245f, -344f), new Vector2(916f, 44f), MotoPersonalizacao.Acabamentos, e.pintada ? e.acabamento : -1, CorOficina, i => { Tinta(custom.Estado(alvo[0]).pintada ? custom.Estado(alvo[0]).cor : c, i); RefreshLocalPanel(); }, 18);
            bool pend = custom.EmPrevia;
            Botao(card, "VOLTAR AO DE FÁBRICA", new Vector2(18f, -396f), new Vector2(450f, 44f), CartaoFundo, Color.white, 19, () => { custom.IniciarPrevia(); foreach (var p in alvo) custom.Restaurar(p); edDe = null; RefreshLocalPanel(); });
            var lat = Botao(card, "USAR EM TODA A LATARIA", new Vector2(478f, -396f), new Vector2(450f, 44f), CartaoFundo, Color.white, 19, () => { custom.IniciarPrevia(); custom.PintarCarroceria(custom.Estado(alvo[0]).pintada ? custom.Estado(alvo[0]).cor : c, custom.Estado(alvo[0]).pintada ? custom.Estado(alvo[0]).acabamento : 2); RefreshLocalPanel(); }); lat.interactable = custom.TemLataria;
            TxtEsq(card, pend ? "Prévia · aplique para salvar e mostrar na sala" : "Pintura salva nesta moto", fontSemi, 18, new Vector2(-708f, -385f), pend ? CorOficina : new Color(.3f, .9f, .53f), 440f);
            Botao(card, "TUDO DE FÁBRICA", new Vector2(-494f, -453f), new Vector2(450f, 50f), CartaoFundo, Color.white, 21, () => { custom.IniciarPrevia(); foreach (var r in custom.Regioes) custom.RestaurarRegiao(r); edDe = null; RefreshLocalPanel(); });
            var ap = Botao(card, pend ? "APLICAR PINTURA" : "PINTURA APLICADA", new Vector2(-2f, -453f), new Vector2(410f, 54f), pend ? CorOficina : CartaoFundo, pend ? Color.black : muted, 24, () => { custom.Confirmar(); Toast("Pintura aplicada"); RefreshLocalPanel(); }); ap.interactable = pend;
            var ca = Botao(card, "CANCELAR", new Vector2(328f, -453f), new Vector2(220f, 54f), CartaoFundo, Color.white, 22, () => { custom.CancelarPrevia(); edDe = null; RefreshLocalPanel(); }); ca.interactable = pend;
            Botao(card, "FECHAR", new Vector2(575f, -453f), new Vector2(250f, 54f), Accent, Color.white, 23, CloseLocalPanel);
        }
        /// <summary>"#A01020", "A01020" ou "160,16,32".</summary>
        public static bool LerCor(string t, out Color c)
        {
            c = Color.white; if (string.IsNullOrWhiteSpace(t)) return false; t = t.Trim();
            if (t.IndexOfAny(new[] { ',', ';', ' ' }) > 0) { var p = t.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries); if (p.Length != 3) return false; var v = new float[3]; for (int i = 0; i < 3; i++) { if (!int.TryParse(p[i], out int n) || n < 0 || n > 255) return false; v[i] = n / 255f; } c = new Color(v[0], v[1], v[2]); return true; }
            if (t[0] != '#') t = "#" + t; return t.Length == 7 && ColorUtility.TryParseHtmlString(t, out c);
        }

        void ControleSlider(Transform pai, Vector2 pos, float largura, string titulo, float valor, float minimo, float maximo, Action<float> mudar, string formato = "0.00")
        {
            var row = Rect(pai, titulo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(largura, 48f));
            TxtEsq(row, titulo, fontSemi, 19, new Vector2(-largura * 0.5f, 0f), new Color(0.88f, 0.89f, 0.9f), 210f);
            var n = TxtDir(row, valor.ToString(formato, CultureInfoInvariant), fontBold, 20, new Vector2(largura * 0.5f, 0f), Color.white, 100f);
            float w = largura - 335f;
            var trilho = Caixa(row, new Vector2(70f, 0f), new Vector2(w, 7f), new Color(0.3f, 0.33f, 0.37f), 0.3f);
            var hit = Rect(row, "Controle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(70f, 0f), new Vector2(w, 44f));
            hit.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.001f);
            var area = Rect(hit, "Curso do controle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 28f));
            var thumb = Img(area, sCircle, Vector2.zero, new Vector2(28f, 0f), CorOficina);
            var sl = hit.gameObject.AddComponent<Slider>(); sl.minValue = minimo; sl.maxValue = maximo;
            sl.handleRect = thumb.rectTransform; sl.targetGraphic = thumb; sl.value = valor;
            sl.onValueChanged.AddListener(v => { n.text = v.ToString(formato, CultureInfoInvariant); mudar(v); });
        }
        static readonly System.Globalization.CultureInfo CultureInfoInvariant = System.Globalization.CultureInfo.GetCultureInfo("pt-BR");
    }
}
