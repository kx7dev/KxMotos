using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Estouro na ponteira, sintetizado: a frente de pressão (onda N), o estalo do jato, a ressonância do tubo e o corpo do
    /// silencioso. O tom vem do comprimento do escapamento e do gás quente, não de uma gravação. PCM determinístico.
    /// </summary>
    public static class SomPonteira
    {
        static readonly float[] Duracao = { .10f, .16f, .24f, .34f };
        public static float[] Gerar(int sampleRate, uint seed, MotoSomPerfis.Motor motor = null, MotoSomPerfis.Escape escape = null) => Gerar(sampleRate, seed, motor, escape, 1, 1.2f, 0f);

        /// <param name="nivel">0 estalinho · 1 estalo seco · 2 estouro · 3 estouro forte (TipoEstouro).</param>
        /// <param name="comprimento">Comprimento do escapamento até a boca (m).</param>
        /// <param name="timbre">-1 mais grave · +1 mais agudo (perfil personalizado).</param>
        public static float[] Gerar(int sampleRate, uint seed, MotoSomPerfis.Motor motor, MotoSomPerfis.Escape escape, int nivel, float comprimento, float timbre)
        {
            motor = motor ?? MotoSomPerfis.Para(0); escape = escape ?? MotoSomPerfis.Original; nivel = Mathf.Clamp(nivel, 0, 3); float n01 = nivel / 3f, ab = escape.abertura, cil = motor.cilindrada / motor.cilindros;
            seed ^= (uint)(nivel * 7919 + 17); if (seed == 0) seed = 1729u; float Sorte() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xFFFFFF) / 16777216f; }
            float dur = Duracao[nivel] * (1f + .25f * escape.ressonancia); var d = new float[Mathf.RoundToInt(sampleRate * dur)]; float inv = 1f / sampleRate, tb = Mathf.Pow(2f, timbre * .45f);
            // tubo aberto-fechado: f = c / 4L, com c ~ 20,05·raiz(T) e gás a ~650 K; evento maior é mais quente e mais grave no corpo
            float fTubo = Mathf.Clamp(20.05f * Mathf.Sqrt(650f + 250f * n01) / (4f * Mathf.Max(.35f, comprimento)), 70f, 420f) * (.96f + .08f * Sorte()) * tb, fCorpo = Mathf.Clamp(118f * Mathf.Sqrt(250f / Mathf.Max(80f, cil)), 62f, 170f) * (.95f + .1f * Sorte()) * Mathf.Lerp(1.15f, .85f, n01) * Mathf.Sqrt(tb);
            float corte = (1500f + 5200f * ab) * Mathf.Lerp(.85f, 1.2f, n01) * tb, a = 1f - Mathf.Exp(-2f * Mathf.PI * corte * inv), subida = Mathf.Lerp(.0007f, .0004f, ab), tN = Mathf.Lerp(.0011f, .0032f, n01) * motor.pulso;
            float lp = 0f, hp = 0f, f1 = 0f, b1 = 0f, f2 = 0f, b2 = 0f, media = 0f, kT = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(fTubo, sampleRate * .16f) * inv), kT2 = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(fTubo * 2.97f, sampleRate * .16f) * inv), q1 = Mathf.Lerp(.35f, .12f, escape.ressonancia), q2 = Mathf.Lerp(.5f, .22f, escape.ressonancia);
            float atras = .005f + .007f * Sorte(), forca2 = nivel >= 1 ? .25f + .35f * Sorte() : 0f, fase = 0f, dCrack = Mathf.Lerp(.0026f, .0065f, n01), dCorpo = Mathf.Lerp(.010f, .034f, n01) * (1f + .4f * escape.ressonancia), dGrave = Mathf.Lerp(.014f, .060f, n01);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i * inv, n = Sorte() * 2f - 1f; lp += (n - lp) * a; float alto = lp - hp; hp += (lp - hp) * .35f;
                // onda N: compressão brusca seguida de rarefação; é o que faz o "tac" e não um chiado
                float Onda(float u) => u < 0f || u > tN * 2f ? 0f : Mathf.Min(1f, u / subida) * (1f - u / tN);
                float onda = Onda(t) + forca2 * Onda(t - atras), crack = alto * (Mathf.Exp(-t / dCrack) + (t > atras ? forca2 * Mathf.Exp(-(t - atras) / dCrack) : 0f)), exc = onda * 1.2f + crack * .8f;
                f1 += kT * b1; b1 += kT * (exc - f1 - q1 * b1); f2 += kT2 * b2; b2 += kT2 * (exc - f2 - q2 * b2);
                fase += fCorpo * (1f - .25f * Mathf.Clamp01(t / .1f)) * inv; float grave = Mathf.Sin(fase * 6.2831853f) * Mathf.Exp(-t / dGrave) * Mathf.Min(1f, t / .0012f), sopro = lp * Mathf.Exp(-t / (dCorpo * 1.6f)) * Mathf.Min(1f, t / .002f);
                float v = onda * (.55f + .35f * ab) + crack * (.50f + 1.1f * ab) * escape.agudo + b1 * .30f * escape.medio * Mathf.Exp(-t / (dCorpo * 2.4f)) + b2 * .16f * escape.medio * escape.agudo * Mathf.Exp(-t / dCorpo) + grave * Mathf.Lerp(.16f, .52f, n01) * escape.grave + sopro * Mathf.Lerp(.10f, .42f, n01) * escape.medio;
                d[i] = v * escape.ganho; media += d[i];
            }
            media /= d.Length; float pico = 1e-6f; int fim = Mathf.Max(48, d.Length / 12);
            for (int i = 0; i < d.Length; i++) { d[i] = (d[i] - media) * Mathf.Min(1f, Mathf.Min(i / 12f, (d.Length - 1 - i) / (float)fim)); pico = Mathf.Max(pico, Mathf.Abs(d[i])); }
            float alvo = Mathf.Lerp(.40f, .72f, n01); for (int i = 0; i < d.Length; i++) d[i] *= alvo / pico; return d;
        }
    }
}
