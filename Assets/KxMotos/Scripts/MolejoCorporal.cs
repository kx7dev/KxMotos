using UnityEngine;

namespace KxMotos
{
    /// <summary>Segunda ordem em espaço da moto. Os vetores angulares representam eixo × graus.</summary>
    public sealed class MolejoCorporal
    {
        static readonly Unity.Profiling.ProfilerMarker marcador = new("KxMotos.MolejoCorporal");
        public enum Regiao { Pelve, Lombar, Coluna, Peito, Clavicula, Ombro, Braco, Cotovelo, Pescoco, Cabeca, Coxa, Joelho, Tornozelo }

        public struct Entrada
        {
            public Vector3 acel, giro, acelAngular;
            public float grau, quebrao, zerinho, freio, acelerador, impacto, vibracao, secundario;
        }

        struct Mola
        {
            public Vector3 anterior, atual;
            Vector3 velocidade;

            public void Passo(Vector3 alvo, float w, float zeta, float limite, float dt)
            {
                anterior = atual;
                // Euler implícito para x'' + 2ζωx' + ω²(x - alvo) = 0.
                // O amortecimento numérico torna o passo dissipativo mesmo perto do limite.
                alvo = Vector3.ClampMagnitude(alvo, limite);
                float rigidez = dt * w * w;
                velocidade = (velocidade + rigidez * (alvo - atual)) / (1f + dt * (2f * zeta * w + rigidez));
                atual += dt * velocidade;
                if (atual.sqrMagnitude > limite * limite)
                {
                    atual = Vector3.ClampMagnitude(atual, limite);
                    velocidade -= atual * Mathf.Max(0f, Vector3.Dot(velocidade, atual) / (limite * limite));
                }
            }

            public Vector3 Interpolar(float t) => Vector3.LerpUnclamped(anterior, atual, t);
        }

        readonly Mola[] angulos = new Mola[(int)Regiao.Tornozelo + 1];
        Mola quadril;
        PerfilMolejo perfil;
        bool iniciou;

        public void Reset()
        {
            System.Array.Clear(angulos, 0, angulos.Length);
            quadril = default;
            iniciou = false;
        }

        public Vector3 Quadril(float t) => quadril.Interpolar(t);
        public Vector3 Angulo(Regiao regiao, float t) => angulos[(int)regiao].Interpolar(t);

        public static Quaternion Rotacao(Vector3 graus)
        {
            float angulo = graus.magnitude;
            return angulo > .00001f ? Quaternion.AngleAxis(angulo, graus / angulo) : Quaternion.identity;
        }

        public void Passo(in Entrada e, in PerfilMolejo alvo, float respostaMoto, bool garupa, float dt)
        {
            if (dt <= 0f || dt > .1f || !float.IsFinite(dt + respostaMoto)
                || !float.IsFinite(e.acel.sqrMagnitude + e.giro.sqrMagnitude + e.acelAngular.sqrMagnitude
                    + e.grau + e.quebrao + e.zerinho + e.freio + e.acelerador + e.impacto + e.vibracao + e.secundario)
                || !PerfilFinito(alvo)) return;
            using var medicao = marcador.Auto();
            if (!iniciou) { perfil = alvo; iniciou = true; }
            else TransicaoPerfil(alvo, 1f - Mathf.Exp(-9f * dt));

            float energia = Mathf.Clamp(perfil.Intensidade * perfil.Elasticidade * perfil.Sensibilidade * respostaMoto, 0f, 3.2f);
            float freq = Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.15f, perfil.Rigidez)) * perfil.Recuperacao * (garupa ? .83f : 1f), .45f, 2.4f);
            float amort = Mathf.Clamp(.72f * perfil.Amortecimento * Mathf.Sqrt(Mathf.Max(.2f, perfil.Estabilizacao)), .42f, 1.8f);
            float x = Mathf.Clamp(e.acel.x / 9.81f, -1.6f, 1.6f) * perfil.InerciaLateral;
            float y = Mathf.Clamp(e.acel.y / 9.81f, -2.3f, 2.3f) * perfil.InerciaVertical;
            float z = Mathf.Clamp(e.acel.z / 9.81f, -1.8f, 1.8f) * perfil.InerciaLongitudinal;
            z *= z < 0f ? Mathf.Lerp(1f, perfil.Frenagem, .45f + .55f * e.freio)
                : Mathf.Lerp(1f, perfil.Aceleracao, .45f + .55f * e.acelerador);
            float grau = Mathf.Clamp01(e.grau);
            float manobra = Mathf.Lerp(1f, perfil.Grau * 1.24f, grau)
                * Mathf.Lerp(1f, perfil.Quebrao * 1.12f, Mathf.Abs(e.quebrao))
                * Mathf.Lerp(1f, perfil.Zerinho, e.zerinho);
            float impacto = Mathf.Clamp(e.impacto * perfil.Impactos, 0f, 2.6f);
            Vector3 giro = Vector3.ClampMagnitude(e.giro * .074f + e.acelAngular * .006f, 17f) * perfil.InerciaAngular;
            float secundario = e.secundario * perfil.Secundario * energia;
            float vibracao = e.vibracao * perfil.Vibracao;
            float ganho = Mathf.Clamp(energia * manobra, 0f, 4f);

            quadril.Passo(ganho * perfil.Quadril * new Vector3(-.021f * x + e.quebrao * .012f,
                -.012f * y - .011f * impacto + .0007f * vibracao, -.026f * z), 17f * freq, amort, garupa ? .027f : .042f, dt);
            Vector3 forca = new Vector3(-5.8f * z + 2.9f * y + 4.2f * impacto + .25f * vibracao,
                -1.9f * x + e.quebrao * 3.2f, 4.6f * x + 4.8f * e.quebrao) - giro;
            forca *= ganho;

            Vector3 pelve = Passo(Regiao.Pelve, forca * (.53f * perfil.Quadril), 16f, 6f, freq, amort, dt);
            Vector3 lombar = Passo(Regiao.Lombar, (forca * .69f + pelve * .22f) * perfil.Coluna, 14f, 12f, freq, amort, dt);
            Vector3 coluna = Passo(Regiao.Coluna, (forca * .65f + lombar * .27f) * perfil.Coluna, 12f, 11f, freq, amort, dt);
            Vector3 peito = Passo(Regiao.Peito, (forca * .52f + coluna * .29f + Vector3.right * secundario) * perfil.Peito, 11f, 11f, freq, amort, dt);
            Vector3 clavicula = Passo(Regiao.Clavicula, (forca * .43f + peito * .25f) * perfil.Ombros, 19f, 9f, freq, amort, dt);
            Vector3 ombro = Passo(Regiao.Ombro, (forca * .56f + clavicula * .28f) * perfil.Ombros, 17f, 11f, freq, amort, dt);
            Vector3 braco = Passo(Regiao.Braco, (forca * .60f + ombro * .23f) * perfil.Bracos, 15f, 13f, freq, amort, dt);
            Passo(Regiao.Cotovelo, (forca * .58f + braco * .30f) * perfil.Cotovelos, 20f, 14f, freq, amort, dt);
            Vector3 pescoco = Passo(Regiao.Pescoco, (forca * .29f - peito * .32f) * perfil.Pescoco, 19f, 7f, freq, amort, dt);
            Passo(Regiao.Cabeca, (forca * .43f - coluna * .22f + pescoco * .32f) * perfil.Cabeca, 16f, 8f, freq, amort, dt);
            Vector3 coxa = Passo(Regiao.Coxa, (forca * .52f + pelve * .43f) * perfil.Pernas, 18f, 9f, freq, amort, dt);
            Vector3 joelho = Passo(Regiao.Joelho, (forca * .38f + coxa * .48f) * perfil.Joelhos, 21f, 10f, freq, amort, dt);
            Passo(Regiao.Tornozelo, (forca * .28f - joelho * .35f) * perfil.Pernas, 24f, 4f, freq, amort, dt);
        }

        Vector3 Passo(Regiao regiao, Vector3 alvo, float freqBase, float limite, float freq, float amort, float dt)
        {
            ref Mola mola = ref angulos[(int)regiao];
            mola.Passo(alvo, freqBase * freq, amort, limite, dt);
            return mola.atual;
        }

        static bool PerfilFinito(in PerfilMolejo p) => float.IsFinite(p.Intensidade + p.Rigidez + p.Elasticidade + p.Amortecimento
            + p.InerciaLateral + p.InerciaVertical + p.InerciaLongitudinal + p.InerciaAngular + p.Quadril + p.Coluna + p.Peito
            + p.Ombros + p.Bracos + p.Cotovelos + p.Pernas + p.Joelhos + p.Pescoco + p.Cabeca + p.Grau + p.Quebrao
            + p.Zerinho + p.Frenagem + p.Aceleracao + p.Impactos + p.Recuperacao + p.Estabilizacao + p.Sensibilidade
            + p.Secundario + p.Vibracao);

        void TransicaoPerfil(in PerfilMolejo a, float k)
        {
            perfil.Intensidade = Mathf.LerpUnclamped(perfil.Intensidade, a.Intensidade, k);
            perfil.Rigidez = Mathf.LerpUnclamped(perfil.Rigidez, a.Rigidez, k);
            perfil.Elasticidade = Mathf.LerpUnclamped(perfil.Elasticidade, a.Elasticidade, k);
            perfil.Amortecimento = Mathf.LerpUnclamped(perfil.Amortecimento, a.Amortecimento, k);
            perfil.InerciaLateral = Mathf.LerpUnclamped(perfil.InerciaLateral, a.InerciaLateral, k);
            perfil.InerciaVertical = Mathf.LerpUnclamped(perfil.InerciaVertical, a.InerciaVertical, k);
            perfil.InerciaLongitudinal = Mathf.LerpUnclamped(perfil.InerciaLongitudinal, a.InerciaLongitudinal, k);
            perfil.InerciaAngular = Mathf.LerpUnclamped(perfil.InerciaAngular, a.InerciaAngular, k);
            perfil.Quadril = Mathf.LerpUnclamped(perfil.Quadril, a.Quadril, k);
            perfil.Coluna = Mathf.LerpUnclamped(perfil.Coluna, a.Coluna, k);
            perfil.Peito = Mathf.LerpUnclamped(perfil.Peito, a.Peito, k);
            perfil.Ombros = Mathf.LerpUnclamped(perfil.Ombros, a.Ombros, k);
            perfil.Bracos = Mathf.LerpUnclamped(perfil.Bracos, a.Bracos, k);
            perfil.Cotovelos = Mathf.LerpUnclamped(perfil.Cotovelos, a.Cotovelos, k);
            perfil.Pernas = Mathf.LerpUnclamped(perfil.Pernas, a.Pernas, k);
            perfil.Joelhos = Mathf.LerpUnclamped(perfil.Joelhos, a.Joelhos, k);
            perfil.Pescoco = Mathf.LerpUnclamped(perfil.Pescoco, a.Pescoco, k);
            perfil.Cabeca = Mathf.LerpUnclamped(perfil.Cabeca, a.Cabeca, k);
            perfil.Grau = Mathf.LerpUnclamped(perfil.Grau, a.Grau, k);
            perfil.Quebrao = Mathf.LerpUnclamped(perfil.Quebrao, a.Quebrao, k);
            perfil.Zerinho = Mathf.LerpUnclamped(perfil.Zerinho, a.Zerinho, k);
            perfil.Frenagem = Mathf.LerpUnclamped(perfil.Frenagem, a.Frenagem, k);
            perfil.Aceleracao = Mathf.LerpUnclamped(perfil.Aceleracao, a.Aceleracao, k);
            perfil.Impactos = Mathf.LerpUnclamped(perfil.Impactos, a.Impactos, k);
            perfil.Recuperacao = Mathf.LerpUnclamped(perfil.Recuperacao, a.Recuperacao, k);
            perfil.Estabilizacao = Mathf.LerpUnclamped(perfil.Estabilizacao, a.Estabilizacao, k);
            perfil.Sensibilidade = Mathf.LerpUnclamped(perfil.Sensibilidade, a.Sensibilidade, k);
            perfil.Secundario = Mathf.LerpUnclamped(perfil.Secundario, a.Secundario, k);
            perfil.Vibracao = Mathf.LerpUnclamped(perfil.Vibracao, a.Vibracao, k);
        }
    }
}
