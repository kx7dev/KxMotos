using System;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    public partial class Hud
    {
        int oficinaAba, filtroPecas;
        string pecaSelecionada;
        ScrollRect listaPecas;
        float rolagemPecas = 1f;
        static readonly string[] FiltrosPecas = { "CARROCERIA", "RODAS", "BANCO", "ESCAPE", "PLACA", "TODAS" };

        void AbasOficina(RectTransform card)
        {
            Opcoes(card, new Vector2(0f, OficinaH * 0.5f - 146f), new Vector2(1340f, 48f),
                new[] { "MECÂNICA", "MONTAGEM E ACESSÓRIOS", "PINTURA POR PEÇA" }, oficinaAba, CorOficina, i =>
                { moto.GetComponent<MotoMontagem>()?.CancelarPrevia();oficinaAba = i; rolagemPecas = 1f; RefreshLocalPanel(); }, 23);
        }
        bool FiltrarPeca(MotoPersonalizacao.Peca p) => filtroPecas == 5 || filtroPecas == 0 && p.grupo != "Banco" && p.grupo != "Rodas" && !p.escape && !p.placa
            || filtroPecas == 1 && p.grupo == "Rodas" || filtroPecas == 2 && p.grupo == "Banco" || filtroPecas == 3 && p.escape || filtroPecas == 4 && p.placa;

        void BuildPersonalizacaoContent(RectTransform card)
        {
            var custom = moto.GetComponent<MotoPersonalizacao>();
            if (custom == null) return;
            Opcoes(card, new Vector2(0f, 299f), new Vector2(1430f, 46f), FiltrosPecas, filtroPecas, CorOficina,
                i => { filtroPecas = i; rolagemPecas = 1f; pecaSelecionada = null; RefreshLocalPanel(); }, 21);
            var visiveis = custom.Pecas.FindAll(FiltrarPeca);
            var selecionada = visiveis.Find(p => p.id == pecaSelecionada);
            if (selecionada == null && visiveis.Count > 0) selecionada = visiveis[0];
            pecaSelecionada = selecionada?.id;
            TxtEsq(card, visiveis.Count + " PEÇAS DISPONÍVEIS", fontBold, 21, new Vector2(-708f, 248f), new Color(0.87f, 0.86f, 0.8f), 460f);
            var viewport = Rect(card, "Lista de peças", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-494f, -70f), new Vector2(450f, 580f));
            viewport.gameObject.AddComponent<Image>().color = new Color(0.035f, 0.045f, 0.06f);
            viewport.gameObject.AddComponent<RectMask2D>();
            listaPecas = viewport.gameObject.AddComponent<ScrollRect>(); listaPecas.viewport = viewport;
            listaPecas.horizontal = false; listaPecas.movementType = ScrollRect.MovementType.Clamped; listaPecas.scrollSensitivity = 45f;
            var conteudo = Rect(viewport, "Peças", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(450f, Mathf.Max(580f, visiveis.Count * 58f)));
            listaPecas.content = conteudo;
            for (int i = 0; i < visiveis.Count; i++)
            {
                var p = visiveis[i]; bool on = p == selecionada;
                var b = Botao(conteudo, p.nome, new Vector2(0f, -29f - i * 58f), new Vector2(438f, 54f),
                    on ? CorOficina : new Color(0.09f, 0.105f, 0.125f), on ? Color.black : Color.white, 22,
                    () => { pecaSelecionada = p.id; RefreshLocalPanel(); });
                var br = (RectTransform)b.transform; br.anchorMin = br.anchorMax = new Vector2(0.5f, 1f);
                var estado = custom.Estado(p);
                Caixa(b.transform, new Vector2(-194f, 0f), new Vector2(12f, 24f), estado.pintada ? estado.cor : p.original, 0.1f);
            }
            Canvas.ForceUpdateCanvases(); listaPecas.verticalNormalizedPosition = rolagemPecas;

            var preview = Rect(card, "Prévia ao vivo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(245f, 84f), new Vector2(916f, 330f));
            preview.gameObject.AddComponent<RawImage>(); preview.gameObject.AddComponent<OficinaPreview>().Preparar(moto);
            TxtEsq(card, "ARRASTE PARA GIRAR A MOTO", fontSemi, 18, new Vector2(-184f, 226f), new Color(0.78f, 0.84f, 0.89f), 820f);
            if (selecionada == null)
            {
                Txt(card, "Este modelo não tem peças separadas nesta categoria.", fontSemi, 25, new Vector2(245f, -136f), TextAnchor.MiddleCenter, Color.white, 900f);
            }
            else
            {
                var p = selecionada; var e = custom.Estado(p);
                TxtEsq(card, p.nome.ToUpperInvariant(), fontBold, 30, new Vector2(-184f, -110f), Color.white, 840f);
                for (int i = 0; i < Cores.Length; i++)
                {
                    int j = i; float x = -154f + i * Mathf.Min(65f, 825f / Mathf.Max(1, Cores.Length));
                    var b = Botao(card, "", new Vector2(x, -162f), new Vector2(50f, 44f), Cores[i].cor, Color.white, 20,
                        () => { custom.Pintar(p, Cores[j].cor, custom.Estado(p).acabamento); RefreshLocalPanel(); });
                    if (e.pintada && Vector4.Distance(e.cor, Cores[i].cor) < 0.01f) Icon(b.transform, '\ue5ca', 26, Vector2.zero, Cores[i].cor.grayscale > 0.6f ? Color.black : Color.white);
                }
                Color c = e.pintada ? e.cor : p.original;
                ControleSlider(card, new Vector2(244f, -220f), 870f, "VERMELHO", c.r, 0f, 1f,
                    v => { var st = custom.Estado(p); Color k = st.pintada ? st.cor : p.original; k.r = v; custom.Pintar(p, k, st.acabamento); });
                ControleSlider(card, new Vector2(244f, -272f), 870f, "VERDE", c.g, 0f, 1f,
                    v => { var st = custom.Estado(p); Color k = st.pintada ? st.cor : p.original; k.g = v; custom.Pintar(p, k, st.acabamento); });
                ControleSlider(card, new Vector2(244f, -324f), 870f, "AZUL", c.b, 0f, 1f,
                    v => { var st = custom.Estado(p); Color k = st.pintada ? st.cor : p.original; k.b = v; custom.Pintar(p, k, st.acabamento); });
                Opcoes(card, new Vector2(114f, -384f), new Vector2(610f, 48f), new[] { "FOSCO", "ACETINADO", "BRILHANTE" }, e.acabamento, CorOficina,
                    i => { var st = custom.Estado(p); custom.Pintar(p, st.pintada ? st.cor : p.original, i); RefreshLocalPanel(); }, 20);
                Botao(card, "PEÇA ORIGINAL", new Vector2(575f, -384f), new Vector2(250f, 48f), CartaoFundo, Color.white, 20,
                    () => { custom.Restaurar(p); RefreshLocalPanel(); });
            }
            // Montagem muda somente renderers independentes, nunca o osso/pivô da roda ou do guidão.
            bool esc = custom.GrupoMontado(true), pl = custom.GrupoMontado(false);
            var escape = Botao(card, custom.Escapes == 0 ? "ESCAPE INTEGRADO" : esc ? "RETIRAR ESCAPE" : "INSTALAR ESCAPE", new Vector2(-494f, -394f), new Vector2(450f, 50f), CartaoFundo, Color.white, 22,
                () => { custom.MontarGrupo(true, !esc); RefreshLocalPanel(); }); escape.interactable = custom.Escapes > 0;
            var placa = Botao(card, custom.SuportesPlaca == 0 ? "SEM SUPORTE SEPARADO" : pl ? "RETIRAR SUPORTE DE PLACA" : "INSTALAR SUPORTE DE PLACA", new Vector2(-494f, -454f), new Vector2(450f, 50f), CartaoFundo, Color.white, 21,
                () => { custom.MontarGrupo(false, !pl); RefreshLocalPanel(); }); placa.interactable = custom.SuportesPlaca > 0;
            Botao(card, "RESTAURAR TODAS AS PEÇAS", new Vector2(147f, -453f), new Vector2(560f, 50f), CartaoFundo, Color.white, 21, () => { custom.RestaurarTudo(); RefreshLocalPanel(); });
            Botao(card, "FECHAR", new Vector2(575f, -453f), new Vector2(250f, 50f), Accent, Color.white, 23, CloseLocalPanel);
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
