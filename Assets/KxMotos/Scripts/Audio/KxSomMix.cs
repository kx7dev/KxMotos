using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Hierarquia de mixagem do jogo e configurações de som do jogador (salvas no aparelho).
    ///
    /// Geral → AudioListener.volume.
    ///   Motor próprio / motos dos outros → EngineAudio.master (via MotoController).
    ///   Escapamento (pipocos e estalos) → ExhaustFx e fila de estalos do EngineAudio.
    ///   Pneus, mecânica, colisões → MotoSomVeiculo (uma voz procedural por moto).
    ///   Ambiente → reservado para ambiência do mapa (o projeto ainda não tem camada ambiente).
    ///   Voz → KxVoice (Vivox), quando compilado.
    ///
    /// Os volumes são lineares 0..1 (passos de 10%). O teto de cada categoria já deixa headroom: várias
    /// motos acelerando juntas passam pela saturação suave do EngineAudio e por <see cref="Abafamento"/>.
    /// </summary>
    public static class KxSomMix
    {
        public enum Canal { Geral, MotorProprio, Escape, OutrasMotos, Pneus, Mecanica, Ambiente, Colisoes, Voz }
        public enum Qualidade { Baixa, Media, Alta, Ultra }

        static readonly string[] chaves = { "kxSomGeral", "kxSomMotor", "kxSomEscape", "kxSomOutras", "kxSomPneus", "kxSomMec", "kxSomAmb", "kxSomColisao", "kxSomVoz" };
        static readonly float[] padrao = { 1f, 1f, 1f, .8f, .9f, .8f, .8f, 1f, 1f };
        public static readonly string[] Nomes = { "Volume geral", "Motor próprio", "Escapamento", "Motos dos outros", "Pneus", "Efeitos mecânicos", "Ambiente", "Colisões", "Chat de voz" };
        static readonly float[] cache = new float[9];
        static bool carregado;
        static int versao;
        /// <summary>Muda sempre que um volume é alterado (componentes leem o cache sem PlayerPrefs por quadro).</summary>
        public static int Versao => versao;

        static void Carregar()
        {
            if (carregado) return;
            for (int i = 0; i < cache.Length; i++) cache[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(chaves[i], padrao[i]));
            carregado = true;
        }

        public static float Volume(Canal c) { Carregar(); return cache[(int)c]; }
        public static void Definir(Canal c, float v)
        {
            Carregar();
            v = Mathf.Clamp01(Mathf.Round(v * 10f) / 10f);
            cache[(int)c] = v;
            PlayerPrefs.SetFloat(chaves[(int)c], v);
            versao++;
            if (c == Canal.Geral) Aplicar();
        }

        public static Qualidade NivelQualidade
        {
            get => (Qualidade)Mathf.Clamp(PlayerPrefs.GetInt("kxSomQualidade", Plataforma.Toque ? 1 : 2), 0, 3);
            set { PlayerPrefs.SetInt("kxSomQualidade", (int)value); versao++; }
        }

        /// <summary>Som espacial das motos dos outros (Doppler, oclusão e reverberação local).</summary>
        public static bool Espacial
        {
            get => PlayerPrefs.GetInt("kxSomEspacial", 1) == 1;
            set { PlayerPrefs.SetInt("kxSomEspacial", value ? 1 : 0); versao++; }
        }

        /// <summary>Liga/desliga tudo (botão SOM da pausa). Não apaga os volumes individuais.</summary>
        public static bool Mudo
        {
            get => PlayerPrefs.GetInt("kxSomMudo", 0) == 1;
            set { PlayerPrefs.SetInt("kxSomMudo", value ? 1 : 0); Aplicar(); }
        }

        /// <summary>Aplica o volume geral no ouvinte. Chamado na inicialização do jogo e a cada mudança.</summary>
        public static void Aplicar() => AudioListener.volume = Mudo ? 0f : Volume(Canal.Geral);

        /// <summary>Ganho do motor: próprio ou de outro jogador.</summary>
        public static float Motor(bool remota) => remota ? Volume(Canal.OutrasMotos) : Volume(Canal.MotorProprio);

        /// <summary>
        /// Quantas motos remotas soam ao mesmo tempo antes de virar representação simplificada, por qualidade.
        /// A moto do jogador sempre fica em qualidade cheia.
        /// </summary>
        public static int VozesRemotasCheias => NivelQualidade switch { Qualidade.Baixa => 2, Qualidade.Media => 4, Qualidade.Alta => 8, _ => 14 };

        /// <summary>Distância (m) a partir da qual a camada de pneus/mecânica de uma moto remota é desligada.</summary>
        public static float DistanciaCamadas => NivelQualidade switch { Qualidade.Baixa => 25f, Qualidade.Media => 45f, Qualidade.Alta => 70f, _ => 110f };

        /// <summary>
        /// Abafamento automático das motos remotas para o chat de voz continuar inteligível: com muitas
        /// motos perto, cada uma cede um pouco (soma de potência ~ constante).
        /// </summary>
        public static float Abafamento(int motosProximas) => motosProximas <= 2 ? 1f : Mathf.Clamp(1.6f / Mathf.Sqrt(motosProximas), .45f, 1f);

        public static string Rotulo(Qualidade q) => q switch { Qualidade.Baixa => "Baixa", Qualidade.Media => "Média", Qualidade.Alta => "Alta", _ => "Ultra" };
    }
}
