using System;
using UnityEngine;

namespace KxMotos
{
    public partial struct RemapAjuste
    {
        public const int Colunas = 8, Linhas = 6, Celulas = Colunas * Linhas;
        public int[] mapaTorque, mapaAvanco;
        public float afrDelta, respostaGas, pressaoTurbo, largadaRpm;
        public float RespostaGas => respostaGas <= 0f ? 1f : Mathf.Clamp(respostaGas, 0.6f, 1.4f);
        public float PressaoTurbo => pressaoTurbo <= 0f ? 1f : Mathf.Clamp(pressaoTurbo, 0.3f, 1f);
        public float LargadaRpm => largadaRpm <= 0f ? 0.55f : Mathf.Clamp(largadaRpm, 0.35f, 0.75f);

        [Serializable]
        sealed class Arquivo
        {
            public int versao = 2, basico;
            public int[] torque, avanco;
            public float afr, gas, turbo, largada;
        }
        public RemapAjuste Copia()
        {
            var a = this;
            a.mapaTorque = Copiar(mapaTorque, 20);
            a.mapaAvanco = Copiar(mapaAvanco, 6);
            a.afrDelta = Mathf.Clamp(Finito(afrDelta), -1.2f, 0.8f);
            a.respostaGas = respostaGas <= 0f ? 1f : Mathf.Clamp(Finito(respostaGas), 0.6f, 1.4f);
            a.pressaoTurbo = pressaoTurbo <= 0f ? 1f : Mathf.Clamp(Finito(pressaoTurbo), 0.3f, 1f);
            a.largadaRpm = largadaRpm <= 0f ? 0.55f : Mathf.Clamp(Finito(largadaRpm), 0.35f, 0.75f);
            return a;
        }
        static float Finito(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        static int[] Copiar(int[] v, int limite)
        {
            var r = new int[Celulas];
            if (v != null) for (int i = 0; i < Mathf.Min(v.Length, Celulas); i++) r[i] = Mathf.Clamp(v[i], -limite, limite);
            return r;
        }
        public static RemapAjuste CarregarCompleto(int moto, int padrao)
        {
            var a = Unpack(PlayerPrefs.GetInt("kx_remapaj_" + moto, padrao));
            string s = PlayerPrefs.GetString("kx_remapmapa_" + moto, "");
            if (!string.IsNullOrEmpty(s))
            {
                try
                {
                    var f = JsonUtility.FromJson<Arquivo>(s);
                    if (f != null && f.versao == 2)
                    {
                        a = Unpack(f.basico); a.mapaTorque = f.torque; a.mapaAvanco = f.avanco;
                        a.afrDelta = f.afr; a.respostaGas = f.gas; a.pressaoTurbo = f.turbo; a.largadaRpm = f.largada;
                    }
                }
                catch (ArgumentException) { /* Mantém a calibração legada válida. */ }
            }
            return a.Copia();
        }
        public static void SalvarCompleto(int moto, RemapAjuste ajuste)
        {
            var a = ajuste.Copia();
            PlayerPrefs.SetInt("kx_remapaj_" + moto, a.Pack());
            PlayerPrefs.SetString("kx_remapmapa_" + moto, JsonUtility.ToJson(new Arquivo
            { basico = a.Pack(), torque = a.mapaTorque, avanco = a.mapaAvanco, afr = a.afrDelta, gas = a.RespostaGas, turbo = a.PressaoTurbo, largada = a.LargadaRpm }));
            PlayerPrefs.Save();
        }
        public bool Igual(RemapAjuste outro)
        {
            if (Pack() != outro.Pack() || Mathf.Abs(afrDelta - outro.afrDelta) > 0.001f || Mathf.Abs(RespostaGas - outro.RespostaGas) > 0.001f
                || Mathf.Abs(PressaoTurbo - outro.PressaoTurbo) > 0.001f || Mathf.Abs(LargadaRpm - outro.LargadaRpm) > 0.001f) return false;
            for (int i = 0; i < Celulas; i++)
                if (Celula(mapaTorque, i) != Celula(outro.mapaTorque, i) || Celula(mapaAvanco, i) != Celula(outro.mapaAvanco, i)) return false;
            return true;
        }
        public static int Celula(int[] mapa, int i) => mapa != null && i >= 0 && i < mapa.Length ? mapa[i] : 0;
        public static float Amostrar(int[] mapa, float giro, float carga)
        {
            float x = Mathf.Clamp(giro * Colunas - 1f, 0f, Colunas - 1f);
            float y = Mathf.Clamp((1f - carga) / 0.75f * (Linhas - 1), 0f, Linhas - 1f);
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), x1 = Mathf.Min(xi + 1, Colunas - 1), y1 = Mathf.Min(yi + 1, Linhas - 1);
            return Mathf.Lerp(Mathf.Lerp(Celula(mapa, yi * Colunas + xi), Celula(mapa, yi * Colunas + x1), x - xi),
                Mathf.Lerp(Celula(mapa, y1 * Colunas + xi), Celula(mapa, y1 * Colunas + x1), x - xi), y - yi);
        }
        public static float Afr(RemapAjuste a, float giro, float carga) =>
            Mathf.Clamp(MisturaAfr[Mathf.Clamp(a.mistura + 1, 0, 2)] + a.afrDelta, 11.5f, 14.7f);
        public static float Avanco(RemapAjuste a, int stage, float giro, float carga) =>
            Mathf.Clamp(8f + 28f * Mathf.Clamp01(giro) * (1f - 0.5f * Mathf.Clamp01(carga)) + stage * 0.8f
                + a.ignicao * (2f + 0.5f * stage) + Amostrar(a.mapaAvanco, giro, carga), 4f, 44f);
    }
}
