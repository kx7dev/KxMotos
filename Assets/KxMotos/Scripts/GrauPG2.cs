using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Núcleo de grau do perfil PG2 (RVA 0x2DE4F5C). Ângulo em graus, velocidade pública em rad/s.
    /// O motor mantém sua potência na velocidade longitudinal; a puxada tem autoridade própria e rampa.
    /// </summary>
    public struct GrauPG2
    {
        public float aceleracaoSuave, puxadaSuave;
        public float Equilibrio(float senRua) => Mathf.Clamp(62f - Mathf.Asin(Mathf.Clamp(senRua, -1f, 1f)) * Mathf.Rad2Deg, 15f, 88f);

        public bool Passo(ref float angulo, ref float velocidade, float speed, float aceleracao,
                          float acelerador, float puxar, float freio, float senRua, float dt,
                          out float impacto, float salto = 0f, float assistencia = 3f,
                          float massa = 200f, float escalaPuxada = 1f)
        {
            impacto = 0f;
            if (dt <= 0f) return false;
            float antes = angulo, vel = velocidade * Mathf.Rad2Deg;
            aceleracaoSuave = Mathf.Lerp(aceleracaoSuave, aceleracao, 1f - Mathf.Exp(-8f * dt));
            float eq = Equilibrio(senRua);
            float s = Mathf.Sin((eq - angulo) * Mathf.Deg2Rad), c = Mathf.Cos((eq - angulo) * Mathf.Deg2Rad);
            float sustentacao = Mathf.InverseLerp(1.5f, 4.5f, speed);
            float ease = 1f - Mathf.InverseLerp(eq - 20f, eq, angulo);
            bool pode = speed > 0.5f && Mathf.Abs(Mathf.Asin(senRua) * Mathf.Rad2Deg) <= (angulo > 1f ? 35f : 25f);
            acelerador = Mathf.Clamp01(acelerador);

            // A embreagem pode pedir um pulinho limitado, sem somar um impulso ilimitado a cada quadro.
            if (salto > 0f && angulo < 8f && pode)
            {
                float altura = Mathf.Min(salto, 7f) - angulo;
                if (altura > 0.05f)
                {
                    float segura = Mathf.Sin((eq - angulo - altura * 0.5f) * Mathf.Deg2Rad) * 272f + (1f - sustentacao) * 200f;
                    vel = Mathf.Max(vel, MobilidadePG2.VelocidadeParaSubir(altura, segura, 2.2f));
                }
            }

            float esforco = pode ? Mathf.Clamp01(puxar) * ease : 0f;
            if (pode && angulo >= 8f)
                esforco = Mathf.Max(ease, 0.35f) * acelerador * escalaPuxada;
            puxadaSuave = angulo >= 8f && esforco > puxadaSuave ? Mathf.MoveTowards(puxadaSuave, esforco, dt / 0.15f) : esforco;
            float fora = Mathf.InverseLerp(92f, 114f, angulo);
            // referenceMass / massa é a mesma normalização do controlador original.
            float massaK = Mathf.Sqrt(200f / Mathf.Max(1f, massa));
            float torque = 600f * massaK * puxadaSuave * (0.5f + 0.5f * sustentacao) * (1f - fora);
            if (pode && acelerador <= 0f && angulo >= 8f && s >= 0f) torque -= 110f;
            float urgencia = MobilidadePG2.Suave(Mathf.InverseLerp(eq, eq + 18f, angulo)) * Mathf.Clamp01(vel / 35f);
            freio = Mathf.Clamp01(freio);
            float pressao = Mathf.Lerp(freio * freio, freio, 0.35f + 0.65f * urgencia);
            torque -= 400f * massaK * pressao * Mathf.Clamp01(speed / 4f) * (1f + 0.35f * urgencia)
                      * Mathf.Lerp(1f, Mathf.Clamp01(speed / 15f), fora);
            torque -= 272f * s;
            float empurrao = c * aceleracaoSuave * (272f / 9.81f);
            torque += empurrao > 0f ? empurrao * 0.35f : empurrao;
            torque += angulo >= eq ? (1f - sustentacao) * 60f : -(1f - sustentacao) * 200f;
            float damping = 2.2f + assistencia * sustentacao * (1f - Mathf.Clamp01(Mathf.Abs(angulo - eq) / 12f));
            vel += (torque - damping * vel) * dt;
            angulo = Mathf.Max(0f, angulo + vel * dt);
            if (angulo == 0f && vel < 0f)
            {
                impacto = -vel * Mathf.Deg2Rad;
                vel = 0f;
            }
            velocidade = vel * Mathf.Deg2Rad;
            return antes > 0f && angulo == 0f;
        }
    }
}
