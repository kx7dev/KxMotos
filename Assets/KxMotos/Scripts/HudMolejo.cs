using System;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    public partial class Hud
    {
        const float MolejoW = 1440f, MolejoH = 886f;
        static readonly Vector2 MolejoCentro = new Vector2(.5f, .5f);
        static readonly Color MolejoTextoSecundario = new Color(.76f, .81f, .86f);
        static readonly Color MolejoControle = new Color(.11f, .135f, .17f);
        static readonly string[] MolejoPerfis =
            { "Original", "Realista", "Solto", "Ultra Solto", "Grau Brasileiro", "Esportivo", "Personalizado" };
        static readonly string[] MolejoDescricoes =
        {
            "Resposta moderada, com retorno firme à postura.",
            "Mais amortecimento e absorção em lombadas e pousos.",
            "Mais liberdade no quadril e nos braços. Perfil padrão.",
            "Maior amplitude corporal e retorno mais lento.",
            "Realça o peso do corpo no grau, quebrão e zerinho.",
            "Apoio mais firme e recuperação mais rápida nas curvas.",
            "Multiplicadores definidos para este ocupante e escopo."
        };

        RectTransform molejoPanel, molejoCard;
        HudMolejoPrevia molejoPrevia;
        Text molejoMotoNome, molejoDescricao, molejoEstado, molejoPreviaVazia;
        Button molejoSalvar, molejoDesfazer, molejoGlobal;
        Button[] molejoBotoesPerfis, molejoBotoesAbas, molejoBotoesOcupante, molejoBotoesEscopo, molejoBotoesCenarios;
        RectTransform[] molejoAbas;
        readonly Slider[] molejoSliders = new Slider[PerfilMolejo.QuantidadeControles];
        readonly Text[] molejoValores = new Text[PerfilMolejo.QuantidadeControles];
        bool molejoGarupa, molejoPorMoto;
        int molejoAba, molejoCenario, molejoModelo;
        Vector2 molejoMedidaAnterior;
        bool MolejoOpen => molejoPanel != null && molejoPanel.gameObject.activeSelf;

        void BuildMolejo(Transform canvas)
        {
            molejoPanel = Rect(canvas, "Central MOLEJO", Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            molejoPanel.anchorMin = Vector2.zero;
            molejoPanel.anchorMax = Vector2.one;
            molejoPanel.offsetMin = molejoPanel.offsetMax = Vector2.zero;
            molejoPanel.gameObject.AddComponent<Image>().color = new Color(.01f, .015f, .025f, .95f);
            molejoCard = Rect(molejoPanel, "Conteúdo", MolejoCentro, MolejoCentro, Vector2.zero, new Vector2(MolejoW, MolejoH));
            Caixa(molejoCard, Vector2.zero, molejoCard.sizeDelta, new Color(.06f, .08f, .11f), .8f).transform.SetAsFirstSibling();

            TxtEsq(molejoCard, "MOLEJO", fontBold, 54, new Vector2(-670f, 383f), Color.white, 390f);
            molejoMotoNome = TxtEsq(molejoCard, "", fontSemi, 23, new Vector2(-669f, 339f), MolejoTextoSecundario, 500f);
            Botao(molejoCard, "Voltar à pausa", new Vector2(568f, 373f), new Vector2(200f, 51f),
                MolejoControle, Color.white, 23, CloseMolejo);
            molejoBotoesOcupante = GrupoMolejo(molejoCard, new Vector2(40f, 373f), 266f, 51f,
                new[] { "Piloto", "Garupa" }, i => { molejoGarupa = i == 1; AtualizarCentralMolejo(); });
            molejoBotoesEscopo = GrupoMolejo(molejoCard, new Vector2(317f, 373f), 278f, 51f,
                new[] { "Global", "Esta moto" }, i => { molejoPorMoto = i == 1; AtualizarCentralMolejo(); });

            molejoBotoesPerfis = GrupoMolejo(molejoCard, new Vector2(0f, 278f), 1340f, 55f,
                MolejoPerfis, SelecionarPerfilMolejo);
            molejoDescricao = TxtEsq(molejoCard, "", fontSemi, 22, new Vector2(-669f, 232f), MolejoTextoSecundario, 1080f);

            var visual = Rect(molejoCard, "Vitrine", MolejoCentro, MolejoCentro, new Vector2(-380f, -3f), new Vector2(580f, 422f));
            visual.gameObject.AddComponent<RawImage>().color = Color.white;
            molejoPrevia = visual.gameObject.AddComponent<HudMolejoPrevia>();
            molejoPreviaVazia = Txt(visual, "Prévia indisponível", fontSemi, 26, Vector2.zero, TextAnchor.MiddleCenter,
                Color.white, 540f);
            molejoBotoesCenarios = GrupoMolejo(molejoCard, new Vector2(-380f, -248f), 580f, 52f,
                new[] { "Rua", "Grau e quebrão", "Lombada", "Zerinho" }, i => { molejoCenario = i; AtualizarCentralMolejo(); }, 20);
            TxtEsq(molejoCard, "Arraste a prévia para ver os apoios de outro ângulo.", fontSemi, 20,
                new Vector2(-669f, -292f), MolejoTextoSecundario, 580f);

            molejoBotoesAbas = GrupoMolejo(molejoCard, new Vector2(308f, 173f), 722f, 54f,
                new[] { "Geral", "Inércia", "Corpo", "Manobras", "Reações" }, i => { molejoAba = i; AtualizarCentralMolejo(); });
            molejoAbas = new RectTransform[molejoBotoesAbas.Length];
            for (int i = 0; i < molejoAbas.Length; i++)
                molejoAbas[i] = Rect(molejoCard, "Controles " + (AbaMolejo)i, MolejoCentro, MolejoCentro, Vector2.zero, new Vector2(722f, 1f));

            var linhas = new int[molejoAbas.Length];
            for (int i = 0; i < PerfilMolejo.QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                var faixa = PerfilMolejo.Faixa(item);
                int aba = (int)faixa.Aba;
                CriarControleMolejo(molejoAbas[aba], item, faixa, new Vector2(308f, 116f - 42f * linhas[aba]++));
            }

            var divisor = Caixa(molejoCard, new Vector2(0f, -329f), new Vector2(1340f, 1.5f), new Color(.24f, .28f, .34f), .1f);
            divisor.raycastTarget = false;
            molejoEstado = TxtEsq(molejoCard, "", fontSemi, 22, new Vector2(-668f, -381f), MolejoTextoSecundario, 510f);
            molejoGlobal = Botao(molejoCard, "Usar global", new Vector2(-72f, -381f), new Vector2(160f, 53f),
                MolejoControle, Color.white, 22, () =>
                {
                    MolejoConfiguracoes.UsarAjusteGlobal(molejoModelo, molejoGarupa);
                    AtualizarCentralMolejo();
                });
            Botao(molejoCard, "Restaurar padrão", new Vector2(115f, -381f), new Vector2(200f, 53f),
                MolejoControle, Color.white, 22, () => SelecionarPerfilMolejo((int)PerfilMolejo.Padrao));
            molejoDesfazer = Botao(molejoCard, "Desfazer", new Vector2(300f, -381f), new Vector2(150f, 53f),
                MolejoControle, Color.white, 22, () =>
                {
                    MolejoConfiguracoes.Descartar(molejoModelo, molejoGarupa, molejoPorMoto);
                    AtualizarCentralMolejo();
                });
            molejoSalvar = Botao(molejoCard, "Salvar perfil", new Vector2(528f, -381f), new Vector2(282f, 59f),
                CorOficina, new Color(.09f, .055f, .02f), 25, () =>
                {
                    MolejoConfiguracoes.Salvar(molejoModelo, molejoGarupa, molejoPorMoto);
                    AtualizarCentralMolejo();
                });
            foreach (var sombra in molejoCard.GetComponentsInChildren<Shadow>(true)) sombra.enabled = false;
            molejoPanel.gameObject.SetActive(false);
        }

        Button[] GrupoMolejo(Transform pai, Vector2 pos, float largura, float altura, string[] nomes, Action<int> acao, int fonte = 22)
        {
            const float espaco = 6f;
            float w = (largura - espaco * (nomes.Length - 1)) / nomes.Length;
            var grupo = new Button[nomes.Length];
            for (int i = 0; i < grupo.Length; i++)
            {
                int item = i;
                var pt = new Vector2(pos.x - largura * .5f + w * .5f + i * (w + espaco), pos.y);
                grupo[i] = Botao(pai, nomes[i], pt, new Vector2(w, altura), MolejoControle, Color.white, fonte, () => acao(item));
            }
            return grupo;
        }

        static void MarcarGrupoMolejo(Button[] grupo, int selecionado)
        {
            for (int i = 0; i < grupo.Length; i++)
            {
                bool sel = i == selecionado;
                grupo[i].targetGraphic.color = sel ? CorOficina : MolejoControle;
                grupo[i].GetComponentInChildren<Text>().color = sel ? new Color(.09f, .055f, .02f) : Color.white;
            }
        }

        void CriarControleMolejo(Transform pai, ItemMolejo item, FaixaMolejo faixa, Vector2 pos)
        {
            const float w = 722f, curso = 323f;
            var row = Rect(pai, faixa.Rotulo, MolejoCentro, MolejoCentro, pos, new Vector2(w, 41f));
            TxtEsq(row, faixa.Rotulo, fontSemi, 21, new Vector2(-w * .5f, 0f), Color.white, 298f);
            molejoValores[(int)item] = TxtDir(row, "", fontBold, 22, new Vector2(w * .5f, 0f), Color.white, 78f);
            var trilho = Caixa(row, new Vector2(105f, 0f), new Vector2(curso, 6f), new Color(.31f, .35f, .41f));
            trilho.raycastTarget = false;

            var hit = Rect(row, "Ajuste " + faixa.Rotulo, MolejoCentro, MolejoCentro, new Vector2(105f, 0f), new Vector2(curso + 24f, 40f));
            hit.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, .001f);
            var cursoRect = Rect(hit, "Curso", MolejoCentro, MolejoCentro, Vector2.zero, new Vector2(curso, 30f));
            var thumb = Img(cursoRect, sCircle, Vector2.zero, new Vector2(25f, 0f), CorOficina);
            thumb.raycastTarget = false;
            var slider = hit.gameObject.AddComponent<Slider>();
            slider.minValue = faixa.Minimo;
            slider.maxValue = faixa.Maximo;
            slider.handleRect = thumb.rectTransform;
            slider.targetGraphic = thumb;
            var cores = slider.colors;
            cores.selectedColor = new Color(1f, 1f, .76f);
            cores.pressedColor = new Color(.8f, .8f, .8f);
            slider.colors = cores;
            slider.onValueChanged.AddListener(v =>
            {
                var perfil = MolejoConfiguracoes.Editado(molejoModelo, molejoGarupa, molejoPorMoto);
                perfil.Set(item, Mathf.Round(v * 100f) * .01f);
                MolejoConfiguracoes.Alterar(molejoModelo, molejoGarupa, molejoPorMoto, perfil);
                ExibirValorMolejo(item, perfil.Get(item));
                AtualizarEstadoMolejo(perfil);
            });
            molejoSliders[(int)item] = slider;
        }

        void ExibirValorMolejo(ItemMolejo item, float valor) =>
            molejoValores[(int)item].text = Mathf.RoundToInt(valor * 100f) + "%";

        void SelecionarPerfilMolejo(int opcao)
        {
            var tipo = (PredefinicaoMolejo)opcao;
            var perfil = tipo == PredefinicaoMolejo.Personalizado
                ? MolejoConfiguracoes.Editado(molejoModelo, molejoGarupa, molejoPorMoto)
                : PerfilMolejo.ObterPredefinido(tipo);
            if (tipo == PredefinicaoMolejo.Personalizado) perfil.Personalizar();
            MolejoConfiguracoes.Alterar(molejoModelo, molejoGarupa, molejoPorMoto, perfil);
            AtualizarCentralMolejo();
        }

        void OpenMolejo()
        {
            if (molejoPanel == null || MolejoOpen) return;
            molejoModelo = KxGame.MotoAtual;
            molejoPorMoto = MolejoConfiguracoes.TemPerfilDaMoto(molejoModelo, molejoGarupa);
            molejoMotoNome.text = KxGame.MotoNomes[molejoModelo];
            molejoPanel.gameObject.SetActive(true);
            bool pronta = molejoPrevia.Montar(molejoModelo, moto);
            molejoPreviaVazia.gameObject.SetActive(!pronta);
            molejoPrevia.GetComponent<RawImage>().color = pronta ? Color.white : new Color(.075f, .09f, .11f);
            AtualizarCentralMolejo();
            AjustarCentralMolejo();
        }

        void CloseMolejo()
        {
            if (MolejoOpen) molejoPanel.gameObject.SetActive(false);
        }

        void AjustarCentralMolejo()
        {
            if (!MolejoOpen) return;
            var medida = hudSafeRoot != null ? hudSafeRoot.rect.size : molejoPanel.rect.size;
            if (medida == molejoMedidaAnterior || medida.x < 10f || medida.y < 10f) return;
            molejoMedidaAnterior = medida;
            float s = Mathf.Min(1f, (medida.x - 50f) / MolejoW, (medida.y - 42f) / MolejoH);
            molejoCard.localScale = new Vector3(s, s, 1f);
            molejoCard.anchoredPosition = hudSafeRoot != null ? (Vector2)hudSafeRoot.localPosition : Vector2.zero;
        }

        void AtualizarCentralMolejo()
        {
            var perfil = MolejoConfiguracoes.Editado(molejoModelo, molejoGarupa, molejoPorMoto);
            for (int i = 0; i < molejoSliders.Length; i++)
            {
                var item = (ItemMolejo)i;
                float valor = perfil.Get(item);
                molejoSliders[i].SetValueWithoutNotify(valor);
                ExibirValorMolejo(item, valor);
            }
            for (int i = 0; i < molejoAbas.Length; i++)
                molejoAbas[i].gameObject.SetActive(i == molejoAba);
            MarcarGrupoMolejo(molejoBotoesAbas, molejoAba);
            MarcarGrupoMolejo(molejoBotoesOcupante, molejoGarupa ? 1 : 0);
            MarcarGrupoMolejo(molejoBotoesEscopo, molejoPorMoto ? 1 : 0);
            MarcarGrupoMolejo(molejoBotoesCenarios, molejoCenario);
            molejoPrevia.Selecionar(molejoGarupa, molejoPorMoto, molejoCenario);
            AtualizarEstadoMolejo(perfil);
        }

        void AtualizarEstadoMolejo(PerfilMolejo perfil)
        {
            int id = (int)perfil.Predefinicao;
            bool pendente = MolejoConfiguracoes.TemAlteracoes(molejoModelo, molejoGarupa, molejoPorMoto);
            bool proprio = MolejoConfiguracoes.TemPerfilDaMoto(molejoModelo, molejoGarupa);
            MarcarGrupoMolejo(molejoBotoesPerfis, id);
            molejoDescricao.text = MolejoDescricoes[id];
            molejoSalvar.interactable = pendente;
            molejoDesfazer.interactable = pendente;
            molejoGlobal.interactable = molejoPorMoto && proprio;
            molejoEstado.color = pendente ? new Color(1f, .68f, .35f) : MolejoTextoSecundario;
            if (pendente && proprio && !molejoPorMoto) molejoEstado.text = "Prévia global · esta moto mantém seu perfil";
            else if (pendente) molejoEstado.text = "Ajuste ativo nesta sessão · salve para manter";
            else if (proprio && !molejoPorMoto) molejoEstado.text = "Na rua, esta moto usa seu perfil próprio";
            else if (!proprio && molejoPorMoto) molejoEstado.text = "Esta moto usa o perfil global";
            else molejoEstado.text = molejoPorMoto ? "Perfil desta moto salvo" : "Perfil global em uso";
        }
    }
}
