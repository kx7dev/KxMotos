using System;

namespace KxMotos
{
    /// <summary>
    /// Física do grau (moto empinada) feita do zero para o KxMotos. A moto (com o piloto) é um corpo rígido que
    /// gira em volta do ponto onde o pneu traseiro toca a rua. Tudo é medido no plano da rua (subida/descida):
    ///
    ///   θ  = ângulo do grau em relação à rua (0 = as duas rodas no chão)
    ///   a  = distância (ao longo da rua) do contato traseiro até o centro de massa, com a moto reta
    ///   h  = altura do centro de massa acima da rua, com a moto reta
    ///   x  = a·cosθ − h·senθ   (quanto o centro de massa está à frente do pneu de trás)
    ///   y  = a·senθ + h·cosθ   (quanto ele está acima do pneu de trás)
    ///
    /// Momento em volta do contato traseiro, por unidade de massa (m²/s²):
    ///   M = (F/m)·y − g·cosφ·x
    /// onde F é a força longitudinal no pneu de trás (tração − freio traseiro − freio-motor) e φ a inclinação
    /// da rua. A parte da gravidade ao longo da rua se cancela com a aceleração que ela causa, então só a
    /// componente normal (g·cosφ) entra — numa subida a moto precisa de mais força só para manter a velocidade,
    /// e é essa força que levanta a frente mais fácil.
    ///
    /// Inércia em volta do contato (por massa): I = a² + h² + k², com k o raio de giração em arfagem da moto
    /// com piloto (calibrado por moto no jogo; não medido). Ponto de equilíbrio: x = 0 → θeq = atan(a/h).
    ///
    /// Modelo geométrico inicial, sem dependência da Unity (só System.Math). O MotoController usa a geometria
    /// para carga nos pneus e RL; a integração ativa do grau foi substituída pelo perfil GrauPG2.
    /// O integrador abaixo é preservado como referência do modelo inicial, sem comandar o grau no jogo.
    /// </summary>
    public static class GrauFisica
    {
        public const float G = 9.81f;
        const float Deg = 57.29578f;

        /// <summary>Dados de uma moto para o grau (moto + piloto).</summary>
        public struct Chassi
        {
            public float a;          // contato traseiro → centro de massa, ao longo da rua (m)
            public float h;          // altura do centro de massa (m)
            public float k;          // raio de giração em arfagem (m)
            public float amort;      // amortecimento do grau (1/s): braços do piloto, pneu, suspensão traseira
        }

        /// <summary>Ponto de equilíbrio do grau (graus): o centro de massa fica bem em cima do pneu de trás.</summary>
        public static float AnguloEquilibrio(float a, float h) => (float)Math.Atan2(a, h) * Deg;

        /// <summary>Aceleração (m/s², força por massa) mínima que tira a frente do chão com a moto reta.</summary>
        public static float AceleracaoParaEmpinar(float a, float h, float cosRua) => G * cosRua * a / Math.Max(0.05f, h);

        /// <summary>
        /// Carga no pneu traseiro (fração do peso, 0..1). Com a frente no chão: estática (L−a)/L mais a
        /// transferência de carga da aceleração (A·h/L). Com a frente no ar todo o peso está atrás.
        /// </summary>
        public static float CargaTraseira(float L, float a, float h, float acelLong, float cosRua, float grau)
        {
            if (grau > 0.5f) return 1f;
            float gN = G * cosRua;
            float frac = ((L - a) * gN + acelLong * h) / Math.Max(0.5f, L) / Math.Max(1f, gN);
            return Math.Min(1f, Math.Max(0.25f, frac));
        }

        /// <summary>
        /// Um passo do grau. grau em graus, vel em rad/s.
        /// forca = força longitudinal no pneu de trás por massa (m/s²; positiva acelera, negativa freia).
        /// equilibrio = assistente de equilíbrio (0 = física pura): o piloto mexe o corpo para frente/trás perto
        /// do ponto (move o centro de massa uns centímetros) e segura com os braços. Isso é o que um piloto de
        /// verdade faz; não mexe no acelerador.
        /// Devolve true se a frente voltou para o chão neste passo (velChao = velocidade da batida, rad/s).
        /// </summary>
        public static bool Passo(ref float grau, ref float vel, Chassi c, float forca, float cosRua, float equilibrio,
                                 float dt, out float velChao)
        {
            velChao = 0f;
            float th = grau / Deg;
            float a = c.a, h = c.h;
            float eq = (float)Math.Atan2(a, h);
            float amort = c.amort;
            if (equilibrio > 0f && grau > 0f)
            {
                // perto do ponto (±15°) o piloto joga o corpo contra o movimento: passou do ponto vai para frente,
                // está caindo vai para trás. Mexe o centro de massa no máximo ~6 cm (corpo de ~75 kg na moto).
                float erro = th - eq;
                float perto = 1f - Math.Min(1f, Math.Abs(erro) * Deg / 15f);
                float desloc = equilibrio * (0.35f * erro + 0.12f * vel) * perto;
                a += Math.Max(-0.06f, Math.Min(0.06f, desloc));
                amort += equilibrio * 2.5f * perto;
            }
            float cs = (float)Math.Cos(th), sn = (float)Math.Sin(th);
            float x = a * cs - h * sn;
            float y = a * sn + h * cs;
            float momento = forca * y - G * cosRua * x;
            float inercia = a * a + h * h + c.k * c.k;

            // frente no chão e nada levantando: fica no chão
            if (grau <= 0f && momento <= 0f) { grau = 0f; vel = 0f; return false; }

            vel += momento / inercia * dt;
            vel *= (float)Math.Exp(-amort * dt);
            float antes = grau;
            grau += vel * Deg * dt;
            if (antes > 0f && grau <= 0f)
            {
                velChao = -vel;
                grau = 0f;
                vel = 0f;
                return true;
            }
            if (grau < 0f) { grau = 0f; vel = 0f; }
            return false;
        }
    }
}
