using UnityEngine;

namespace KxMotos
{
    /// <summary>Categoria ergonômica da moto: define a faixa do tronco, o recuo dos glúteos e o estilo dos braços.</summary>
    public enum CategoriaErgonomica { Esportiva, Naked, Urbana, Trail, Scooter }

    /// <summary>
    /// Ficha ergonômica de uma moto. Os números vêm das referências de postura de cada categoria
    /// (esportiva 38–45° de tronco, naked 15–25°, urbana 8–14°, trail 3–10°, scooter 0–5°) e do mapa
    /// medido do banco (BancosMedidos). Os pontos físicos (manoplas, pedaleiras, manetes e pedais)
    /// continuam vindo das peças montadas; a ficha diz ONDE o corpo se apoia neles.
    /// </summary>
    public sealed class FichaErgonomica
    {
        public int tipo;
        public string nome;
        public CategoriaErgonomica categoria;
        /// <summary>Ângulo do tronco (quadril → base do pescoço) a partir da vertical, em graus, na pilotagem normal.</summary>
        public float troncoAlvo, troncoMin, troncoMax;
        /// <summary>Tronco abaixado em alta velocidade (tuck).</summary>
        public float troncoVelocidade;
        /// <summary>Distância (m) do contato dos glúteos atrás da borda dianteira do banco (junção com o tanque).</summary>
        public float recuoGluteos;
        /// <summary>Inclinação da pelve (graus, + = topo da bacia para a frente) aplicada ao osso do quadril.</summary>
        public float inclinacaoPelve;
        /// <summary>Faixa de flexão dos cotovelos (graus) esperada na pilotagem normal.</summary>
        public float cotoveloMin, cotoveloMax;
        /// <summary>Faixa da coxa abaixo da horizontal (graus) na pilotagem normal.</summary>
        public float coxaMin = 10f, coxaMax = 40f;
        /// <summary>Dedos no manete da embreagem (2 = indicador e médio; 4 = mão inteira).</summary>
        public int dedosEmbreagem = 2;
        /// <summary>Pés na plataforma (scooter) em vez de pedaleiras com pedal de câmbio/freio.</summary>
        public bool plataforma;
        /// <summary>
        /// Knee hint: distância lateral (m) do centro do joelho ao plano central da moto com o joelho encostado no
        /// tanque/carenagem (0 = sem contato no tanque, ex. scooter). Calibrada com o KxPosturaFinal para deixar
        /// 0–2 cm entre a calça e a moto com o quadril no Seat Anchor.
        /// </summary>
        public float joelhoLateral;
        /// <summary>Correção (m) só do joelho esquerdo: o polo esquerdo gira mais à frente e ficava 2–3 cm mais longe.</summary>
        public float joelhoAjusteEsquerdo;
    }

    /// <summary>Medidas do banco do piloto tiradas do mapa medido (espaço do chassi, metros, frente = +Z).</summary>
    public struct GeometriaBanco
    {
        public bool valido;
        /// <summary>Borda dianteira do banco: última linha com superfície medida no eixo central (junção com o tanque).</summary>
        public float zFrente;
        /// <summary>Centro do bolso do piloto (trecho mais baixo do banco, até 3 mm acima do mínimo).</summary>
        public float zBolso, alturaBolso;
        /// <summary>Início da subida para o banco do garupa (inclinação > 25%, procurando para trás a partir do bolso).</summary>
        public float zRampa;
    }

    public static class ErgonomiaFichas
    {
        static readonly FichaErgonomica[] fichas =
        {
            Nova(0, "XJ6F", CategoriaErgonomica.Naked, 25f, 22f, 30f, 34f, .170f, -2f, 15f, 30f, 2, false, .213f),
            Nova(1, "CG 125", CategoriaErgonomica.Urbana, 14f, 12f, 20f, 22f, .180f, -8f, 15f, 32f, 4, false, .177f),
            Nova(2, "PCX", CategoriaErgonomica.Scooter, 4f, 0f, 8f, 10f, .130f, -10f, 15f, 35f, 0, true, .193f),
            Nova(3, "CB500X", CategoriaErgonomica.Trail, 11f, 8f, 16f, 20f, .200f, -14f, 15f, 32f, 2, false, .188f),
            Nova(4, "Twister", CategoriaErgonomica.Urbana, 15f, 12f, 20f, 24f, .180f, -8f, 15f, 32f, 2, false, .140f),
            Nova(5, "S1000 RR", CategoriaErgonomica.Esportiva, 44f, 40f, 48f, 52f, .195f, -2f, 15f, 25f, 2, false, .194f),
            Nova(6, "Brutale", CategoriaErgonomica.Naked, 28f, 25f, 33f, 36f, .120f, -12f, 15f, 30f, 2, false, .195f),
            Nova(7, "Africa Twin", CategoriaErgonomica.Trail, 11f, 8f, 16f, 20f, .210f, -16f, 15f, 32f, 2, false, .172f),
            Nova(8, "Streetfighter", CategoriaErgonomica.Naked, 28f, 25f, 33f, 36f, .140f, -12f, 15f, 30f, 2, false, .210f),
            Nova(9, "CG 160", CategoriaErgonomica.Urbana, 13f, 10f, 18f, 22f, .207f, -8f, 15f, 32f, 3, false, .190f),
        };

        static FichaErgonomica Nova(int tipo, string nome, CategoriaErgonomica categoria, float tronco, float min,
            float max, float velocidade, float recuo, float pelve, float cotoveloMin, float cotoveloMax,
            int dedosEmbreagem, bool plataforma, float joelhoLateral) => new FichaErgonomica
        {
            joelhoLateral = joelhoLateral,
            tipo = tipo, nome = nome, categoria = categoria, troncoAlvo = tronco, troncoMin = min, troncoMax = max,
            troncoVelocidade = velocidade, recuoGluteos = recuo, inclinacaoPelve = pelve,
            cotoveloMin = cotoveloMin, cotoveloMax = cotoveloMax, dedosEmbreagem = dedosEmbreagem, plataforma = plataforma
        };

        /// <summary>Ficha da moto (null para modelos sem ficha, que mantêm o comportamento antigo).</summary>
        static ErgonomiaFichas()
        {
            // medido no KxPosturaFinal (rodada 2): joelho E 25–33 mm mais longe da moto que o D
            float[] esquerdo = { -.026f, 0f, 0f, -.027f, -.033f, -.022f, 0f, -.018f, 0f, -.020f };
            for (int i = 0; i < fichas.Length; i++) fichas[i].joelhoAjusteEsquerdo = esquerdo[i];
        }

        public static FichaErgonomica De(int tipo) => tipo >= 0 && tipo < fichas.Length ? fichas[tipo] : null;

        static readonly GeometriaBanco?[] bancos = new GeometriaBanco?[16];

        /// <summary>Borda, bolso e rampa do banco do piloto, lidos do mapa medido do banco desta moto.</summary>
        public static GeometriaBanco Banco(int tipo)
        {
            if (tipo < 0 || tipo >= bancos.Length) return default;
            if (bancos[tipo] is GeometriaBanco pronto) return pronto;
            var medido = Medir(BancosMedidos.De(tipo));
            bancos[tipo] = medido;
            return medido;
        }

        /// <summary>Altura média do eixo central (|x| ≤ 6 cm) em uma linha do mapa; NaN sem superfície.</summary>
        static float Centro(BancosMedidos.Mapa m, int iz)
        {
            float soma = 0f; int n = 0;
            for (int ix = 0; ix < BancosMedidos.NX; ix++)
            {
                float x = BancosMedidos.X0 + ix * BancosMedidos.Passo;
                short h = m.mm[iz * BancosMedidos.NX + ix];
                if (Mathf.Abs(x) > .061f || h == BancosMedidos.Vazio) continue;
                soma += h; n++;
            }
            return n >= 3 ? soma / n * .001f : float.NaN;
        }

        static GeometriaBanco Medir(BancosMedidos.Mapa m)
        {
            var g = new GeometriaBanco();
            if (m == null) return g;
            float[] h = new float[m.nz];
            int frente = -1;
            for (int iz = 0; iz < m.nz; iz++)
            {
                h[iz] = Centro(m, iz);
                if (!float.IsNaN(h[iz])) frente = iz;
            }
            if (frente < 4) return g;
            float passo = BancosMedidos.Passo;
            // Bolso: o ponto mais baixo nos 30 cm atrás da borda dianteira.
            int inicio = Mathf.Max(0, frente - Mathf.RoundToInt(.30f / passo));
            float menor = float.PositiveInfinity;
            for (int iz = inicio; iz <= frente; iz++)
                if (!float.IsNaN(h[iz]) && h[iz] < menor) menor = h[iz];
            float somaZ = 0f; int nz = 0;
            for (int iz = inicio; iz <= frente; iz++)
                if (!float.IsNaN(h[iz]) && h[iz] <= menor + .003f) { somaZ += m.z0 + iz * passo; nz++; }
            g.zFrente = m.z0 + frente * passo;
            g.zBolso = somaZ / Mathf.Max(1, nz);
            g.alturaBolso = menor;
            // Rampa do garupa: andando para trás a partir do bolso, primeira inclinação acima de 25%
            // medida em 2 passos (2,4 cm), já acima de 8 mm do fundo do bolso.
            int bolso = Mathf.RoundToInt((g.zBolso - m.z0) / passo);
            g.zRampa = m.z0;
            for (int iz = bolso; iz >= 2; iz--)
            {
                if (float.IsNaN(h[iz]) || float.IsNaN(h[iz - 2])) { g.zRampa = m.z0 + iz * passo; break; }
                float inclinacao = (h[iz - 2] - h[iz]) / (2f * passo);
                if (inclinacao > .25f && h[iz] > menor + .008f) { g.zRampa = m.z0 + iz * passo; break; }
            }
            g.valido = true;
            return g;
        }

        /// <summary>
        /// Z (chassi) onde o centro do contato dos glúteos deve ficar: recuo da categoria a partir da borda do
        /// banco, sempre pelo menos 3 cm à frente do início da rampa do garupa.
        /// </summary>
        public static bool AlvoGluteos(int tipo, out float z)
        {
            z = 0f;
            var ficha = De(tipo);
            var banco = Banco(tipo);
            if (ficha == null || !banco.valido) return false;
            z = Mathf.Max(banco.zFrente - ficha.recuoGluteos, banco.zRampa + .03f);
            z = Mathf.Min(z, banco.zFrente - .10f);
            return true;
        }
    }
}
