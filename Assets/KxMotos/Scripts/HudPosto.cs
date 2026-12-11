using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    public partial class Hud
    {
        Image[] fuelBars;
        Graphic fuelIcon;
        Text fuelText, postoLitros, postoEstado;
        Image postoNivel;
        bool postoEstavaAbastecendo, avisouReserva, avisouVazio;
        readonly List<Locais.Local> marcasServicos = new List<Locais.Local>();

        List<Locais.Local> PontosMapa()
        {
            marcasServicos.Clear();
            foreach (var l in Locais.Todos) if (l.noMapa) marcasServicos.Add(l);
            return marcasServicos;
        }
        void BuildServiceMapMarkers()
        {
            foreach (var l in PontosMapa())
            {
                var rt = Rect(mapLabelLayer, "Serviço · " + l.nome, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
                var bg = rt.gameObject.AddComponent<Image>(); bg.sprite = sCircle; bg.color = CorDoTipo(l.tipo);
                Icon(rt, SetaLocal.Icone(l.tipo), 30, Vector2.zero, Color.white);
                string nome = l.tipo == Locais.Tipo.Posto ? "POSTO DE COMBUSTÍVEL" : l.tipo == Locais.Tipo.Oficina ? "OFICINA" : "GARAGEM";
                var texto = MapText(rt, nome, fontBold, 19, Color.white); texto.rectTransform.anchoredPosition = new Vector2(0f, -37f);
                Vector3 ponto = l.PontoMapa;
                mapLabels.Add(new MapLabel { rt = rt, world = new Vector2(ponto.x, ponto.z), minZoom = 0f, maxZoom = 99f });
                Click(rt, () => { SetWaypoint(new Vector2(ponto.x, ponto.z)); });
            }
        }
        void BuildPostoContent(RectTransform card)
        {
            IconeRedondo(card, IcFuel, new Vector2(-420f, 290f), 78f, LocaisMapa.CorDe(Locais.Tipo.Posto));
            TxtEsq(card, "POSTO DE COMBUSTÍVEL", fontBold, 43, new Vector2(-356f, 307f), Color.white, 800f);
            TxtEsq(card, localAberto.nome + " · gasolina · 0,7 litro por segundo", fontSemi, 23, new Vector2(-356f, 262f), new Color(0.73f, 0.91f, 0.84f), 800f);
            Botao(card, "", new Vector2(453f, 300f), new Vector2(56f, 56f), CartaoFundo, Color.white, 24, CloseLocalPanel);
            Icon(card, IcFechar, 30, new Vector2(453f, 300f), Color.white);
            if (moto == null || moto.Tanque == null) return;
            var t = moto.Tanque;
            TxtEsq(card, KxGame.MotoNomes[KxGame.MotoAtual], fontBold, 31, new Vector2(-450f, 172f), Color.white, 850f);
            postoLitros = TxtEsq(card, "", fontBold, 56, new Vector2(-450f, 98f), Color.white, 900f);
            var trilho = Caixa(card, new Vector2(0f, 18f), new Vector2(900f, 20f), CartaoFundo, 0.2f);
            postoNivel = Caixa(trilho.transform, Vector2.zero, new Vector2(900f * t.Fracao, 20f), Verde, 0.2f);
            postoNivel.rectTransform.pivot = new Vector2(0f, 0.5f); postoNivel.rectTransform.anchoredPosition = new Vector2(-450f, 0f);
            postoEstado = TxtEsq(card, "Pare junto à bomba. O motor é desligado ao iniciar o abastecimento.", fontSemi, 25,
                new Vector2(-450f, -45f), new Color(0.77f, 0.89f, 0.84f), 920f);
            Botao(card, "+1 LITRO", new Vector2(-306f, -142f), new Vector2(280f, 74f), Verde, Color.black, 29, () => Abastecer(1f));
            Botao(card, "+5 LITROS", new Vector2(0f, -142f), new Vector2(280f, 74f), Verde, Color.black, 29, () => Abastecer(5f));
            Botao(card, "COMPLETAR", new Vector2(306f, -142f), new Vector2(280f, 74f), Verde, Color.black, 29, () => Abastecer(t.capacidade));
            Botao(card, "INTERROMPER", new Vector2(-306f, -246f), new Vector2(280f, 68f), CartaoFundo, Color.white, 24, () => moto.PararAbastecimento());
            Botao(card, "LIGAR MOTOR", new Vector2(0f, -246f), new Vector2(280f, 68f), CartaoFundo, Color.white, 24,
                () => Toast(moto.LigarMotor() ? "Motor ligado" : "Finalize o abastecimento e confira o tanque."));
            Botao(card, "FECHAR", new Vector2(306f, -246f), new Vector2(280f, 68f), Accent, Color.white, 26, CloseLocalPanel);
            Txt(card, "Abastecimento gratuito · o volume já colocado é mantido ao interromper", fontSemi, 21,
                new Vector2(0f, -321f), TextAnchor.MiddleCenter, new Color(0.73f, 0.87f, 0.81f), 950f);
            UpdatePosto();
        }
        void Abastecer(float litros)
        {
            if (moto == null) return;
            if (moto.Abastecendo) { Toast("Abastecimento em andamento."); return; }
            string erro = moto.ComecarAbastecimento(localAberto, litros);
            if (erro != null) Toast(erro);
        }
        void UpdatePosto()
        {
            if (moto == null || moto.Tanque == null) return;
            var t = moto.Tanque;
            bool reserva = t.Fracao <= 0.15f;
            Color cor = reserva ? KxTema.Ambar : KxTema.Branco;
            if (fuelIcon != null && fuelIcon.color != cor) fuelIcon.color = cor;
            if (fuelBars != null) for (int i = 0; i < fuelBars.Length; i++) { var cb = t.Fracao > i / 5f ? cor : KxTema.ComAlfa(KxTema.Branco, 0.16f); if (fuelBars[i].color != cb) fuelBars[i].color = cb; }
            if (fuelText != null) fuelText.text = Num(t.litros, 1) + " L";
            if (!reserva) { avisouReserva = false; avisouVazio = false; }
            if (reserva && !avisouReserva) { avisouReserva = true; Toast("Combustível na reserva. Procure o posto."); }
            if (t.Vazio && !avisouVazio) { avisouVazio = true; Toast("Sem combustível. O motor desligou."); }
            if (moto.Abastecendo)
            {
                if (!LocalOpen || localAberto == null || localAberto.tipo != Locais.Tipo.Posto) moto.PararAbastecimento();
                else moto.AvancarAbastecimento(Time.deltaTime);
            }
            if (postoEstavaAbastecendo && !moto.Abastecendo) Toast(moto.EstadoAbastecimento);
            postoEstavaAbastecendo = moto.Abastecendo;
            if (!LocalOpen || localAberto == null || localAberto.tipo != Locais.Tipo.Posto) return;
            if (postoLitros != null) postoLitros.text = Num(t.litros, 2) + " / " + Num(t.capacidade, 1) + " L   ·   " + Mathf.RoundToInt(t.Fracao * 100f) + "%";
            if (postoNivel != null) postoNivel.rectTransform.sizeDelta = new Vector2(900f * t.Fracao, 20f);
            if (postoEstado != null) postoEstado.text = moto.Abastecendo ? "Abastecendo " + Num(moto.AbastecidoAgora, 2) + " L · motor desligado"
                : moto.EngineOn ? "Motor ligado · desligamos ao iniciar o próximo abastecimento." : "Motor desligado · escolha a quantidade ou ligue para sair.";
        }
    }
}
