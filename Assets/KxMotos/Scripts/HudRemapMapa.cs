using UnityEngine;

namespace KxMotos
{
    public partial class Hud
    {
        bool mapaAvancoSelecionado, remapFino;
        int celulaRemap;
        MotoController remapMotoAlvo;
        int remapMotoTipo;

        void MapaEditavel(RectTransform p, RemapAjuste antes, RemapAjuste depois)
        {
            Opcoes(p, new Vector2(0f, 191f), new Vector2(374f, 43f), new[] { "TORQUE (%)", "IGNIÇÃO (°)" }, mapaAvancoSelecionado ? 1 : 0,
                CorRemap, i => MudarRemap(() => mapaAvancoSelecionado = i == 1), 20);
            const float cw = 40f, gap = 2f, x0 = -134f, y0 = 126f;
            var mapa = mapaAvancoSelecionado ? depois.mapaAvanco : depois.mapaTorque;
            var mapaAntes = mapaAvancoSelecionado ? antes.mapaAvanco : antes.mapaTorque;
            for (int l = 0; l < RemapAjuste.Linhas; l++)
            {
                float carga = 1f - l / 5f * 0.75f;
                Txt(p, Mathf.RoundToInt(carga * 100f).ToString(), fontSemi, 16, new Vector2(-177f, y0 - l * 41f), TextAnchor.MiddleCenter, Color.white, 35f);
                for (int c = 0; c < RemapAjuste.Colunas; c++)
                {
                    int indice = l * RemapAjuste.Colunas + c;
                    float x = (c + 1f) / RemapAjuste.Colunas;
                    int delta = RemapAjuste.Celula(mapa, indice);
                    float v = mapaAvancoSelecionado ? RemapAjuste.Avanco(depois, remapStage, x, carga) : delta;
                    string valor = mapaAvancoSelecionado ? Mathf.RoundToInt(v).ToString() : delta > 0 ? "+" + delta : delta.ToString();
                    Color cor = celulaRemap == indice ? CorRemap : delta == 0 ? new Color(0.14f, 0.18f, 0.23f) : delta > 0 ? new Color(0.14f, 0.4f, 0.34f) : new Color(0.45f, 0.24f, 0.17f);
                    Vector2 pos = new Vector2(x0 + c * (cw + gap), y0 - l * 41f);
                    Botao(p, valor, pos, new Vector2(cw, 38f), cor, Color.white, 18, () => MudarRemap(() => celulaRemap = indice));
                    if (RemapAjuste.Celula(mapaAntes, indice) != delta) Contorno(p, pos, new Vector2(cw, 38f), new Color(1f, 1f, 1f, 0.7f), 0.2f);
                }
            }
            var f = MotoFisica.Para(KxGame.MotoAtual);
            for (int c = 0; c < RemapAjuste.Colunas; c++)
                Txt(p, Num((f != null ? f.Corte : 10000f) * (c + 1f) / 8000f, 1), fontSemi, 14,
                    new Vector2(x0 + c * (cw + gap), -108f), TextAnchor.MiddleCenter, Color.white, 40f);
            Txt(p, "Carga % / rpm × 1000 · toque numa célula", fontSemi, 17, new Vector2(0f, -139f), TextAnchor.MiddleCenter, new Color(0.85f, 0.81f, 0.92f), 380f);
            Botao(p, "−1", new Vector2(-138f, -185f), new Vector2(80f, 44f), CartaoFundo, Color.white, 25, () => AlterarCelula(-1, false));
            Botao(p, "+1", new Vector2(-48f, -185f), new Vector2(80f, 44f), CartaoFundo, Color.white, 25, () => AlterarCelula(1, false));
            Botao(p, "LINHA +1", new Vector2(88f, -185f), new Vector2(160f, 44f), CartaoFundo, Color.white, 20, () => AlterarCelula(1, true));
        }
        void AlterarCelula(int passo, bool linha)
        {
            MudarRemap(() =>
            {
                remapAj = remapAj.Copia();
                var mapa = mapaAvancoSelecionado ? remapAj.mapaAvanco : remapAj.mapaTorque;
                int limite = mapaAvancoSelecionado ? 6 : 20;
                int inicio = linha ? celulaRemap / RemapAjuste.Colunas * RemapAjuste.Colunas : celulaRemap;
                int fim = linha ? inicio + RemapAjuste.Colunas : inicio + 1;
                for (int i = inicio; i < fim; i++) mapa[i] = Mathf.Clamp(mapa[i] + passo, -limite, limite);
            });
        }
        void AjustesFinosRemap(RectTransform p)
        {
            AjustePasso(p, new Vector2(0f, 205f), "RESPOSTA DO ACELERADOR", Num(remapAj.RespostaGas) + "×", () => remapAj.respostaGas = Mathf.Max(0.6f, remapAj.RespostaGas - 0.1f), () => remapAj.respostaGas = Mathf.Min(1.4f, remapAj.RespostaGas + 0.1f));
            AjustePasso(p, new Vector2(0f, 65f), "MISTURA ALVO (AFR)", Num(RemapAjuste.Afr(remapAj, 1f, 1f)), () => remapAj.afrDelta = Mathf.Max(-1.2f, remapAj.afrDelta - 0.1f), () => remapAj.afrDelta = Mathf.Min(0.8f, remapAj.afrDelta + 0.1f));
            AjustePasso(p, new Vector2(0f, -75f), "PRESSÃO DO TURBO", moto.mods.turbo == 0 ? "SEM TURBO" : Num(RemapAjuste.TurboBar(RemapModsPendentes()) * remapAj.PressaoTurbo) + " bar", () => remapAj.pressaoTurbo = Mathf.Max(0.3f, remapAj.PressaoTurbo - 0.1f), () => remapAj.pressaoTurbo = Mathf.Min(1f, remapAj.PressaoTurbo + 0.1f), moto.mods.turbo > 0);
            float corte = MotoFisica.Para(KxGame.MotoAtual)?.Corte ?? 10000f;
            AjustePasso(p, new Vector2(0f, -215f), "2-STEP · MÓDULO ATHLON", KxGame.MotoAtual == 2 ? "INDISP. NA CVT" : !moto.mods.athlon ? "REQUER ATHLON" : Num(corte * remapAj.LargadaRpm, 0) + " rpm", () => remapAj.largadaRpm = Mathf.Max(0.35f, remapAj.LargadaRpm - 0.025f), () => remapAj.largadaRpm = Mathf.Min(0.75f, remapAj.LargadaRpm + 0.025f), moto.mods.athlon && KxGame.MotoAtual != 2);
        }
        void AjustePasso(RectTransform p, Vector2 pos, string titulo, string valor, System.Action menos, System.Action mais, bool disponivel = true)
        {
            var r = Rect(p, titulo, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(380f, 100f));
            TxtEsq(r, titulo, fontSemi, 18, new Vector2(-186f, 20f), new Color(0.85f, 0.84f, 0.9f), 375f);
            Txt(r, valor, fontBold, 27, new Vector2(0f, -24f), TextAnchor.MiddleCenter, Color.white, 220f);
            Botao(r, "−", new Vector2(-154f, -24f), new Vector2(48f, 48f), CartaoFundo, Color.white, 28, () => MudarRemap(menos)).interactable = disponivel;
            Botao(r, "+", new Vector2(154f, -24f), new Vector2(48f, 48f), CartaoFundo, Color.white, 28, () => MudarRemap(mais)).interactable = disponivel;
        }
    }
}
