using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Molejo do BikerAnimationController da referência fornecida. Amostragem: RVA 0x2E0EB20;
    /// mola e limites: 0x2E09F4C. Valores e ensaios ARM64 em docs/MOLEJO_PILOTO.md.
    /// Eixos locais: X direita, Y cima, Z frente. A amostragem usa o chassi, sem o roll visual.
    /// </summary>
    public sealed class MolejoPG2
    {
        public Vector3 Entrada { get; private set; }
        public Vector3 X { get; private set; }
        public Vector3 V { get; private set; }
        public Vector3 Quadril { get; private set; }
        public float Arfagem { get; private set; }
        public float Rolagem { get; private set; }
        public float Aceno { get; private set; }
        Vector3 anterior, filtrada, noAr;
        float lateralLento, verticalLento, tempoAr, desdePouso = 1f, peso;
        bool temAmostra, antesNoChao;

        public void Reset()
        {
            Entrada = X = V = Quadril = anterior = filtrada = noAr = Vector3.zero;
            Arfagem = Rolagem = Aceno = lateralLento = verticalLento = tempoAr = peso = 0f;
            desdePouso = 1f; temAmostra = antesNoChao = false;
        }

        public void Amostrar(Vector3 velocidade, Quaternion chassi, bool noChao, Vector3 normal, float dt)
        {
            if (dt <= 0f || !Finito(velocidade)) return;
            if (!temAmostra)
            {
                anterior = noAr = velocidade; antesNoChao = noChao;
                temAmostra = true; tempoAr = 0f; desdePouso = 1f; return;
            }
            Vector3 dv = velocidade - anterior;
            anterior = velocidade;
            if (dv.sqrMagnitude > 225f) { tempoAr = 0f; antesNoChao = noChao; return; }
            if (!noChao) { noAr = velocidade; tempoAr += dt; }
            else
            {
                if (!antesNoChao && tempoAr >= 0.12f)
                {
                    float golpe = Mathf.Clamp((-0.8f - Vector3.Dot(noAr, normal)) * 0.28f, 0f, 2f);
                    V -= Vector3.up * golpe;
                    desdePouso = 0f;
                }
                tempoAr = 0f;
            }
            antesNoChao = noChao;
            Vector3 acel = dv / dt;
            if (acel.x * acel.x + acel.z * acel.z > 3600f) { desdePouso += dt; return; }
            if (!noChao) acel.y += 9.81f; // queda livre não é uma pancada contínua no corpo
            acel = Quaternion.Inverse(chassi) * acel;
            acel.y = Mathf.Clamp(acel.y, -40f, 40f);
            filtrada = Vector3.Lerp(filtrada, acel, 1f - Mathf.Exp(-dt / 0.05f));
            lateralLento = Mathf.Lerp(lateralLento, filtrada.x, 1f - Mathf.Exp(-dt / 0.6f));
            float vertical = 0f;
            if (!noChao || desdePouso < 0.15f) verticalLento = filtrada.y;
            else
            {
                verticalLento = Mathf.Lerp(verticalLento, filtrada.y, 1f - Mathf.Exp(-dt / 0.35f));
                vertical = filtrada.y - verticalLento;
            }
            Entrada = new Vector3(filtrada.x - lateralLento, vertical, filtrada.z);
            desdePouso += dt;
        }

        /// <summary>Entrada já filtrada, em m/s². Mola analítica subamortecida, independente do FPS.</summary>
        public void Avancar(Vector3 entrada, float dt, float grauBlend = 0f, bool primeiraPessoa = false)
        {
            if (dt <= 0f || !Finito(entrada)) return;
            peso = Mathf.MoveTowards(peso, 1f, dt / 0.2f);
            Vector3 alvo = Vector3.Scale(entrada, new Vector3(-0.025f, -0.03f, -0.04f)) / 9.81f;
            const float omega = 2.2f * 2f * Mathf.PI, damping = omega * 0.45f;
            float wd = omega * Mathf.Sqrt(1f - 0.45f * 0.45f);
            float exp = Mathf.Exp(-damping * dt), sin = Mathf.Sin(wd * dt), cos = Mathf.Cos(wd * dt);
            Vector3 erro = X - alvo, vel = V;
            X = alvo + exp * (erro * cos + (vel + damping * erro) / wd * sin);
            V = Vector3.ClampMagnitude(exp * (vel * cos - (omega * omega * erro + damping * vel) / wd * sin), 5f);
            X = new Vector3(Mathf.Clamp(X.x, -0.18f, 0.18f), Mathf.Clamp(X.y, -0.18f, 0.18f), Mathf.Clamp(X.z, -0.18f, 0.18f));
            if (!Finito(X) || !Finito(V)) { Reset(); return; }
            Vector3 soft = new Vector3(Tanh(X.x / 0.06f), Tanh(X.y / 0.06f), Tanh(X.z / 0.06f)) * 0.06f;
            float w = peso * Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(grauBlend)) * (primeiraPessoa ? 0.4f : 1f);
            Quadril = new Vector3(Mathf.Clamp(soft.x * 0.35f * w, -0.06f, 0.06f),
                                  Mathf.Clamp(soft.y * 0.35f * w, -0.06f, 0.06f),
                                  Mathf.Clamp(soft.z * 0.35f * w, -0.06f, 0.06f));
            Arfagem = Mathf.Clamp(w * (Mathf.Max(0f, -soft.y) / 0.03f * 4f + soft.z / 0.04f * 6f), -12f, 12f);
            Rolagem = Mathf.Clamp(w * soft.x / -0.025f * 4f, -10f, 10f);
            Aceno = Mathf.Clamp(w * soft.y / 0.03f * 5f * 0.6f, -8f, 8f);
        }

        static float Tanh(float x)
        {
            if (x > 9f) return 1f;
            if (x < -9f) return -1f;
            float e = Mathf.Exp(2f * x); return (e - 1f) / (e + 1f);
        }
        static bool Finito(Vector3 v) => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z);
    }

    /// <summary>Contrapeso no grau: RVA 0x2E0C9D8. Retorna rotação em Z (positivo: tronco à esquerda).</summary>
    public struct ContrapesoPilotoPG2
    {
        float lado, subida, corpo;
        public float Passo(float roll, float rollVel, float riseVel, float steer, float blend, float dt)
        {
            if (blend <= 0.001f) return 0f;
            float projetado = Mathf.Clamp((roll + rollVel * 0.1f) / 16f, -1f, 1f);
            float direcao = Mathf.Abs(steer * 16f) >= 0.5f ? steer * 16f : roll;
            float sinal = Mathf.Abs(projetado) > 0.2f ? projetado : direcao;
            if (Mathf.Abs(sinal) > 0.3f) lado = Mathf.Sign(sinal);
            else if (lado == 0f) lado = 1f;
            subida = Mathf.Lerp(subida, Mathf.Clamp01(riseVel / 15f), dt * 5f);
            float amplitude = Mathf.Lerp(16f, 30f, Mathf.Clamp01(Mathf.Abs(roll) / 16f)) * Mathf.Lerp(1f, 1.6f, subida);
            float minimo = lado * Mathf.Min(16f, amplitude) * (1f - Mathf.Clamp01(Mathf.Abs(rollVel) / 40f));
            float alvo = projetado * amplitude;
            if (Mathf.Abs(alvo) <= Mathf.Abs(minimo)) alvo = minimo;
            corpo = Mathf.Lerp(corpo, blend * alvo, dt * 12f);
            return corpo;
        }
    }
}
