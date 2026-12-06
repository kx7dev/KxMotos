using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Matemática de mobilidade recuperada do ArcadeBikeControllerPro do APK fornecido.
    /// Origem, hash do binário e comparação ARM64: docs/FISICA_GRAU.md.
    /// </summary>
    public static class MobilidadePG2
    {
        public const float Equilibrio = 62f;
        public const float Sensibilidade = 32.4f;
        public static readonly AnimationCurve Giro = Curva(new[] { 0f,110f, 10f,110f, 20f,115f, 30f,115f, 40f,112f, 60f,105f, 90f,92f, 150f,65f });
        public static readonly AnimationCurve Deita = Curva(new[] { 0f,0f, 10f,10f, 20f,18f, 30f,25f, 40f,31f, 60f,38f, 90f,44f, 150f,45f });

        // RVA 0x2E07CD0: tangente de cada chave = secante entre os dois vizinhos (inclusive nas pontas).
        static AnimationCurve Curva(float[] xy)
        {
            int n = xy.Length / 2;
            var keys = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                int prev = Mathf.Max(0, i - 1), next = Mathf.Min(n - 1, i + 1);
                float slope = (xy[next * 2 + 1] - xy[prev * 2 + 1]) / Mathf.Max(1e-5f, xy[next * 2] - xy[prev * 2]);
                keys[i] = new Keyframe(xy[i * 2], xy[i * 2 + 1], slope, slope);
            }
            return new AnimationCurve(keys);
        }

        // RVA 0x2DE8254. A tabela guarda guinada (graus/s); converte para esterço pela geometria
        // e limita com o mesmo mínimo suave da referência, sem o corte de aderência do controlador antigo.
        public static float Esterco(float speed, float entreEixos, float sensibilidade = Sensibilidade)
        {
            float escala = sensibilidade / Sensibilidade;
            float teto = Mathf.Clamp(45f * Mathf.Min(escala, 1f), 1f, 80f);
            speed = Mathf.Abs(speed);
            if (speed < 0.05f || entreEixos <= 0.0001f) return teto;
            float geometrico = Mathf.Atan(Mathf.Max(0f, Giro.Evaluate(speed * 3.6f)) * escala * Mathf.Deg2Rad * entreEixos / speed) * Mathf.Rad2Deg;
            return 0.5f * (teto + geometrico - Mathf.Sqrt((geometrico - teto) * (geometrico - teto) + 16f));
        }

        // RVA 0x2DDD170: perde curva suavemente entre 62° e 92°, sem desligar a direção de uma vez.
        public static float Autoridade(float grau) => 1f - Suave(Mathf.InverseLerp(62f, 92f, grau));
        public static float Suave(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        // RVA 0x2DE8944. Velocidade angular que ainda consegue parar após a altura restante,
        // considerando desaceleração + amortecimento; seis passos de Newton como no binário.
        public static float VelocidadeParaSubir(float altura, float segura, float amortecimento)
        {
            segura = Mathf.Max(30f, segura);
            altura = Mathf.Max(0f, altura);
            float v = Mathf.Sqrt(2f * segura * altura);
            if (amortecimento < 0.001f) return v;
            for (int i = 0; i < 6; i++)
            {
                float dv = v / (segura + v * amortecimento);
                if (dv < 1e-6f) break;
                float percurso = v / amortecimento - segura / (amortecimento * amortecimento) * Mathf.Log(1f + v * amortecimento / segura);
                v = Mathf.Max(0f, v - (percurso - altura) / dv);
            }
            return v;
        }

        // RVA 0x2DE8C1C: subpassos <=10 ms e teto de 120 graus/s para a troca de lado no grau.
        public static void MolaRoll(ref float roll, ref float vel, float alvo, float dt)
        {
            if (dt <= 0f) return;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.01f), 1, 64);
            float passo = dt / n;
            for (int i = 0; i < n; i++)
            {
                vel = Mathf.Clamp(vel + ((alvo - roll) * 85f - vel * 17f) * passo, -120f, 120f);
                roll += vel * passo;
            }
        }

        public struct CurvaSuave
        {
            public float rampa, estado1, estado2, estado3, estado4;
            public float Guinada => Mathf.Lerp(estado3, estado4, 0.5f);
            // RVA 0x2DE09F8: rampa 0,8 x turnLerpSpeed (5), filtros tau=0,25 / 5.
            public void Passo(float comando, float dt)
            {
                rampa = Mathf.MoveTowards(rampa, Mathf.Clamp(comando, -1f, 1f), 4f * dt);
                float k = 1f - Mathf.Exp(-dt / 0.05f);
                estado1 = Mathf.Lerp(estado1, rampa, k);
                estado2 = Mathf.Lerp(estado2, estado1, k);
                estado3 = Mathf.Lerp(estado3, estado2, k);
                estado4 = Mathf.Lerp(estado4, estado3, k);
            }
        }

        public sealed class Controle
        {
            public CurvaSuave curva;
            public float Yaw { get; private set; }
            public float Lean { get; private set; }
            public float EstercoVisual { get; private set; }
            public float DesvioEntrada { get; private set; }
            float steerSuave, pesoChao, autoridade = 1f;
            float yaw1, yaw2, yaw3, alvoRoll1, alvoRoll2, roll, rollVel;

            public void Reset()
            {
                curva = default; Yaw = Lean = EstercoVisual = DesvioEntrada = 0f;
                steerSuave = pesoChao = yaw1 = yaw2 = yaw3 = alvoRoll1 = alvoRoll2 = roll = rollVel = 0f;
                autoridade = 1f;
            }

            public void Passo(float comando, float v, float entreEixos, float grau, float dt, float agilidade = 1f)
            {
                comando = Mathf.Clamp(comando, -1f, 1f);
                float speed = Mathf.Abs(v), handoff = Mathf.Clamp01(grau / 15f), altura = Mathf.Clamp01(grau / 62f);
                float pesoVelocidade = Mathf.InverseLerp(2f, 4f, v);
                bool noGrau = grau > 1f;
                steerSuave = Mathf.Lerp(steerSuave, comando, 1f - Mathf.Exp(-(noGrau ? 14f : 5f) * dt));
                curva.Passo(comando, dt * agilidade);
                pesoChao = Mathf.MoveTowards(pesoChao, noGrau ? 0f : pesoVelocidade, 5f * dt);
                float entrada = Mathf.Lerp(comando, steerSuave, altura);
                entrada = Mathf.Lerp(entrada, curva.Guinada, pesoChao);
                float esterco = Esterco(v, entreEixos);
                float geometrico = v * Mathf.Tan(entrada * esterco * Mathf.Deg2Rad) / Mathf.Max(0.5f, entreEixos);
                float maxLateral = Mathf.InverseLerp(2f, 5.5f, speed) * 9.81f * Mathf.Tan(16f * Mathf.Deg2Rad);
                float alta = Mathf.InverseLerp(12f, 24f, speed);
                float limite = maxLateral * 2.9f / Mathf.Max(speed, 0.5f) * Mathf.Lerp(1f, 1.2f, alta);
                autoridade = Mathf.Lerp(autoridade, Autoridade(grau), 1f - Mathf.Exp(-3f * dt));
                float alvo = geometrico;
                float escala = noGrau ? Mathf.Lerp(1f, 1.4f, altura) : 1f;
                if (noGrau)
                {
                    float teto = limite * Mathf.Clamp01(Mathf.Abs(entrada));
                    alvo = Mathf.Clamp(geometrico, -teto, teto);
                    alvo += steerSuave * 70f * Mathf.Deg2Rad * (1f - Mathf.Clamp01(speed / 15f)) * handoff;
                    alvo *= autoridade * Mathf.Lerp(0.6f, 1.4f, altura);
                }
                float rise = handoff * 0.3f;
                if (rise > 0.001f && pesoVelocidade > 0f)
                {
                    float k = 1f - Mathf.Exp(-4.22f * dt / rise);
                    yaw1 = Mathf.Lerp(yaw1, alvo, k);
                    yaw2 = Mathf.Lerp(yaw2, yaw1, k);
                    yaw3 = Mathf.Lerp(yaw3, yaw2, k);
                }
                else yaw1 = yaw2 = yaw3 = alvo;
                Yaw = Mathf.Lerp(alvo, yaw3, pesoVelocidade) * escala;
                float falta = Mathf.Clamp(alvo - Yaw / escala, -Mathf.Max(Mathf.Abs(alvo), Mathf.Abs(Yaw / escala)), Mathf.Max(Mathf.Abs(alvo), Mathf.Abs(Yaw / escala)));
                DesvioEntrada = -falta * escala * 0.75f * handoff * entreEixos * pesoVelocidade * (2f * 0.2f / 3.36f) / (3f * 0.3f / 4.22f);

                // InclinacaoPelaCurvaSuave: tangente da curva parcial, com o teto vindo da tabela.
                float tang = Mathf.Tan(esterco * Mathf.Deg2Rad);
                float fisica = speed * speed * tang / Mathf.Max(0.5f, entreEixos) / 9.81f;
                float parcial = Mathf.Min(fisica, 1f);
                float proporcao = tang > 1e-5f ? Mathf.Abs(Mathf.Tan(curva.estado3 * esterco * Mathf.Deg2Rad) / tang) : 0f;
                float forma = parcial > 1e-4f ? Mathf.Atan(proporcao * parcial) / Mathf.Atan(parcial) : proporcao;
                float leanChao = Mathf.Sign(curva.estado3) * Deita.Evaluate(speed * 3.6f) * forma;

                float yawRoll = alvo * escala;
                float rollFisico = Mathf.Atan2(speed * yawRoll, 9.81f) * Mathf.Rad2Deg;
                float soft = Mathf.Abs(rollFisico) / 20f;
                rollFisico /= Mathf.Pow(1f + soft * soft * soft * soft, 0.25f);
                float rollCurva = Mathf.Sign(rollFisico) * 20f * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(yawRoll) / Mathf.Max(0.01f, limite)), 0.7f);
                float alvoRoll = Mathf.Lerp(rollFisico, rollCurva, alta);
                alvoRoll += steerSuave * (22f * (1f - Mathf.Clamp01(speed / 5f)) + 6f * Mathf.InverseLerp(15f, 62f, grau));
                alvoRoll *= handoff;
                float kr = 1f - Mathf.Exp(-dt / 0.05f);
                alvoRoll1 = Mathf.Lerp(alvoRoll1, alvoRoll, kr);
                alvoRoll2 = Mathf.Lerp(alvoRoll2, alvoRoll1, kr);
                MolaRoll(ref roll, ref rollVel, noGrau ? alvoRoll2 : 0f, dt);
                Lean = Mathf.Lerp(Lean, leanChao * (1f - handoff) + roll, 1f - Mathf.Exp(-30f * dt));
                float frontal = speed > 1f ? Mathf.Atan(Yaw * entreEixos / speed) * Mathf.Rad2Deg : entrada * esterco;
                float contra = Mathf.Clamp(-Lean - steerSuave * 5f, -30f, 30f);
                EstercoVisual = Mathf.Lerp(Mathf.Clamp(frontal, -36f, 36f), contra, Suave(Mathf.InverseLerp(4f, 15f, grau)));
            }
        }
    }
}
