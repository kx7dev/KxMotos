using System;
using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public enum PredefinicaoMolejo : byte { Original, Realista, Solto, UltraSolto, GrauBrasileiro, Esportivo, Personalizado }
    public enum AbaMolejo : byte { Geral, Inercia, Corpo, Manobras, Vida }

    // A ordem dos campos é usada na serialização compacta. Novos controles entram ao final.
    public enum ItemMolejo : byte
    {
        Intensidade, Rigidez, Elasticidade, Amortecimento,
        InerciaLongitudinal, InerciaLateral, InerciaVertical, InerciaAngular,
        Quadril, Coluna, Peito, Ombros,
        Bracos, Cotovelos, Pernas, Joelhos,
        Pescoco, Cabeca, Grau, Quebrao,
        Zerinho, Frenagem, Aceleracao, Impactos,
        Recuperacao, Estabilizacao, Sensibilidade, Secundario,
        Vibracao,
        Total
    }

    public readonly struct FaixaMolejo
    {
        public readonly AbaMolejo Aba;
        public readonly string Rotulo;
        public readonly float Minimo, Maximo;

        public FaixaMolejo(AbaMolejo aba, string rotulo, float minimo, float maximo)
        {
            Aba = aba;
            Rotulo = rotulo;
            Minimo = minimo;
            Maximo = maximo;
        }

        public float Limitar(float valor) => float.IsFinite(valor) ? Mathf.Clamp(valor, Minimo, Maximo) : 1f;
    }

    /// <summary>Parâmetros em multiplicadores da calibração do jogo. 1 = 100%.</summary>
    [Serializable]
    public struct PerfilMolejo
    {
        public const PredefinicaoMolejo Padrao = PredefinicaoMolejo.Solto;
        public const int QuantidadeControles = (int)ItemMolejo.Total;
        public const int BytesRede = QuantidadeControles + 3;
        const byte FormatoRede = 1;

        [SerializeField] PredefinicaoMolejo predefinicao;
        public PredefinicaoMolejo Predefinicao => predefinicao;
        public float Intensidade, Rigidez, Elasticidade, Amortecimento;
        public float InerciaLongitudinal, InerciaLateral, InerciaVertical, InerciaAngular;
        public float Quadril, Coluna, Peito, Ombros;
        public float Bracos, Cotovelos, Pernas, Joelhos;
        public float Pescoco, Cabeca, Grau, Quebrao;
        public float Zerinho, Frenagem, Aceleracao, Impactos;
        public float Recuperacao, Estabilizacao, Sensibilidade, Secundario;
        public float Vibracao;

        static readonly FaixaMolejo[] Faixas =
        {
            new(AbaMolejo.Geral, "Intensidade geral", 0f, 2f),
            new(AbaMolejo.Geral, "Rigidez corporal", 0.4f, 2.2f),
            new(AbaMolejo.Geral, "Elasticidade", 0f, 2f),
            new(AbaMolejo.Geral, "Amortecimento", 0.5f, 2.5f),
            new(AbaMolejo.Inercia, "Inércia frente e trás", 0f, 2f),
            new(AbaMolejo.Inercia, "Inércia lateral", 0f, 2f),
            new(AbaMolejo.Inercia, "Inércia vertical", 0f, 2f),
            new(AbaMolejo.Inercia, "Inércia de giro", 0f, 2f),
            new(AbaMolejo.Corpo, "Quadril", 0f, 2f),
            new(AbaMolejo.Corpo, "Coluna", 0f, 2f),
            new(AbaMolejo.Corpo, "Peito", 0f, 2f),
            new(AbaMolejo.Corpo, "Ombros", 0f, 2f),
            new(AbaMolejo.Corpo, "Braços", 0f, 2f),
            new(AbaMolejo.Corpo, "Cotovelos", 0f, 2f),
            new(AbaMolejo.Corpo, "Pernas", 0f, 2f),
            new(AbaMolejo.Corpo, "Joelhos", 0f, 2f),
            new(AbaMolejo.Corpo, "Pescoço", 0f, 2f),
            new(AbaMolejo.Corpo, "Cabeça", 0f, 2f),
            new(AbaMolejo.Manobras, "Grau", 0f, 2f),
            new(AbaMolejo.Manobras, "Quebrão", 0f, 2f),
            new(AbaMolejo.Manobras, "Zerinho", 0f, 2f),
            new(AbaMolejo.Manobras, "Nas freadas", 0f, 2f),
            new(AbaMolejo.Manobras, "Nas arrancadas", 0f, 2f),
            new(AbaMolejo.Vida, "Absorção de impacto", 0f, 2f),
            new(AbaMolejo.Vida, "Recuperação", 0.4f, 2.5f),
            new(AbaMolejo.Vida, "Estabilização", 0f, 2.5f),
            new(AbaMolejo.Vida, "Sensibilidade", 0.3f, 2f),
            new(AbaMolejo.Vida, "Movimento secundário", 0f, 2f),
            new(AbaMolejo.Vida, "Vibração do motor", 0f, 2f),
        };

        public static FaixaMolejo Faixa(ItemMolejo item) => Faixas[(int)item];

        public float Get(ItemMolejo item) => item switch
        {
            ItemMolejo.Intensidade => Intensidade,
            ItemMolejo.Rigidez => Rigidez,
            ItemMolejo.Elasticidade => Elasticidade,
            ItemMolejo.Amortecimento => Amortecimento,
            ItemMolejo.InerciaLongitudinal => InerciaLongitudinal,
            ItemMolejo.InerciaLateral => InerciaLateral,
            ItemMolejo.InerciaVertical => InerciaVertical,
            ItemMolejo.InerciaAngular => InerciaAngular,
            ItemMolejo.Quadril => Quadril,
            ItemMolejo.Coluna => Coluna,
            ItemMolejo.Peito => Peito,
            ItemMolejo.Ombros => Ombros,
            ItemMolejo.Bracos => Bracos,
            ItemMolejo.Cotovelos => Cotovelos,
            ItemMolejo.Pernas => Pernas,
            ItemMolejo.Joelhos => Joelhos,
            ItemMolejo.Pescoco => Pescoco,
            ItemMolejo.Cabeca => Cabeca,
            ItemMolejo.Grau => Grau,
            ItemMolejo.Quebrao => Quebrao,
            ItemMolejo.Zerinho => Zerinho,
            ItemMolejo.Frenagem => Frenagem,
            ItemMolejo.Aceleracao => Aceleracao,
            ItemMolejo.Impactos => Impactos,
            ItemMolejo.Recuperacao => Recuperacao,
            ItemMolejo.Estabilizacao => Estabilizacao,
            ItemMolejo.Sensibilidade => Sensibilidade,
            ItemMolejo.Secundario => Secundario,
            ItemMolejo.Vibracao => Vibracao,
            _ => throw new ArgumentOutOfRangeException(nameof(item))
        };

        void Definir(ItemMolejo item, float valor)
        {
            switch (item)
            {
                case ItemMolejo.Intensidade: Intensidade = valor; break;
                case ItemMolejo.Rigidez: Rigidez = valor; break;
                case ItemMolejo.Elasticidade: Elasticidade = valor; break;
                case ItemMolejo.Amortecimento: Amortecimento = valor; break;
                case ItemMolejo.InerciaLongitudinal: InerciaLongitudinal = valor; break;
                case ItemMolejo.InerciaLateral: InerciaLateral = valor; break;
                case ItemMolejo.InerciaVertical: InerciaVertical = valor; break;
                case ItemMolejo.InerciaAngular: InerciaAngular = valor; break;
                case ItemMolejo.Quadril: Quadril = valor; break;
                case ItemMolejo.Coluna: Coluna = valor; break;
                case ItemMolejo.Peito: Peito = valor; break;
                case ItemMolejo.Ombros: Ombros = valor; break;
                case ItemMolejo.Bracos: Bracos = valor; break;
                case ItemMolejo.Cotovelos: Cotovelos = valor; break;
                case ItemMolejo.Pernas: Pernas = valor; break;
                case ItemMolejo.Joelhos: Joelhos = valor; break;
                case ItemMolejo.Pescoco: Pescoco = valor; break;
                case ItemMolejo.Cabeca: Cabeca = valor; break;
                case ItemMolejo.Grau: Grau = valor; break;
                case ItemMolejo.Quebrao: Quebrao = valor; break;
                case ItemMolejo.Zerinho: Zerinho = valor; break;
                case ItemMolejo.Frenagem: Frenagem = valor; break;
                case ItemMolejo.Aceleracao: Aceleracao = valor; break;
                case ItemMolejo.Impactos: Impactos = valor; break;
                case ItemMolejo.Recuperacao: Recuperacao = valor; break;
                case ItemMolejo.Estabilizacao: Estabilizacao = valor; break;
                case ItemMolejo.Sensibilidade: Sensibilidade = valor; break;
                case ItemMolejo.Secundario: Secundario = valor; break;
                case ItemMolejo.Vibracao: Vibracao = valor; break;
                default: throw new ArgumentOutOfRangeException(nameof(item));
            }
        }

        public void Set(ItemMolejo item, float valor)
        {
            Definir(item, Faixa(item).Limitar(valor));
            predefinicao = PredefinicaoMolejo.Personalizado;
        }

        public void Personalizar() => predefinicao = PredefinicaoMolejo.Personalizado;

        public static PerfilMolejo ObterPredefinido(PredefinicaoMolejo nome)
        {
            var p = new PerfilMolejo { predefinicao = nome };
            for (int i = 0; i < QuantidadeControles; i++) p.Definir((ItemMolejo)i, 1f);
            switch (nome)
            {
                case PredefinicaoMolejo.Original:
                    p.Intensidade = 0.62f;
                    p.Rigidez = 1.18f;
                    p.Elasticidade = 0.75f;
                    p.Amortecimento = 1.15f;
                    p.Grau = 0.85f;
                    p.Secundario = 0.8f;
                    break;
                case PredefinicaoMolejo.Realista:
                    p.Intensidade = 0.8f;
                    p.Rigidez = 1.08f;
                    p.Elasticidade = 0.7f;
                    p.Amortecimento = 1.25f;
                    p.Impactos = 1.15f;
                    p.Cabeca = 0.85f;
                    p.Estabilizacao = 1.2f;
                    break;
                case PredefinicaoMolejo.UltraSolto:
                    p.Intensidade = 1.4f;
                    p.Rigidez = 0.78f;
                    p.Elasticidade = 1.3f;
                    p.Amortecimento = 0.85f;
                    p.Coluna = 1.2f;
                    p.Ombros = 1.3f;
                    p.Bracos = 1.3f;
                    p.Cotovelos = 1.4f;
                    p.Joelhos = 1.4f;
                    p.Quadril = 1.2f;
                    p.Secundario = 1.3f;
                    p.Estabilizacao = 0.7f;
                    break;
                case PredefinicaoMolejo.GrauBrasileiro:
                    p.Intensidade = 1.15f;
                    p.Rigidez = 0.88f;
                    p.Elasticidade = 1.15f;
                    p.Grau = 1.5f;
                    p.Quebrao = 1.5f;
                    p.Zerinho = 1.5f;
                    p.Quadril = 1.35f;
                    p.Coluna = 1.15f;
                    p.Bracos = 1.3f;
                    p.Cotovelos = 1.3f;
                    p.Joelhos = 1.3f;
                    p.Secundario = 1.3f;
                    break;
                case PredefinicaoMolejo.Esportivo:
                    p.Intensidade = 0.72f;
                    p.Rigidez = 1.5f;
                    p.Elasticidade = 0.6f;
                    p.Amortecimento = 1.3f;
                    p.Recuperacao = 1.4f;
                    p.InerciaLateral = 1.2f;
                    p.Quadril = 1.25f;
                    p.Cabeca = 0.75f;
                    p.Secundario = 0.7f;
                    break;
            }
            return p;
        }

        internal PerfilMolejo Validar()
        {
            if ((byte)predefinicao > (byte)PredefinicaoMolejo.Personalizado)
                predefinicao = PredefinicaoMolejo.Personalizado;
            for (int i = 0; i < QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                Definir(item, Faixa(item).Limitar(Get(item)));
            }
            return this;
        }

        internal bool Igual(in PerfilMolejo outro)
        {
            if (predefinicao != outro.predefinicao) return false;
            for (int i = 0; i < QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                if (Get(item) != outro.Get(item)) return false;
            }
            return true;
        }

        public void Escrever(byte[] pacote, int offset)
        {
            pacote[offset] = FormatoRede;
            pacote[offset + 1] = QuantidadeControles;
            pacote[offset + 2] = (byte)predefinicao;
            for (int i = 0; i < QuantidadeControles; i++)
            {
                var item = (ItemMolejo)i;
                var faixa = Faixa(item);
                pacote[offset + 3 + i] = (byte)Mathf.RoundToInt(255f * Mathf.InverseLerp(faixa.Minimo, faixa.Maximo, Get(item)));
            }
        }

        public static bool Ler(byte[] pacote, int offset, int tamanho, out PerfilMolejo perfil, out int lidos)
        {
            perfil = ObterPredefinido(Padrao);
            lidos = 0;
            if (pacote == null || offset < 0 || tamanho < 3 || tamanho > pacote.Length - offset || pacote[offset] != FormatoRede)
                return false;
            int quantidade = pacote[offset + 1];
            if (tamanho < 3 + quantidade || pacote[offset + 2] > (byte)PredefinicaoMolejo.Personalizado)
                return false;
            perfil = ObterPredefinido((PredefinicaoMolejo)pacote[offset + 2]);
            for (int i = 0; i < Mathf.Min(QuantidadeControles, quantidade); i++)
            {
                var item = (ItemMolejo)i;
                var faixa = Faixa(item);
                perfil.Definir(item, Mathf.Lerp(faixa.Minimo, faixa.Maximo, pacote[offset + 3 + i] / 255f));
            }
            lidos = 3 + quantidade;
            return true;
        }
    }

    /// <summary>Ajustes ativos e persistidos de cada ocupante. O acesso da simulação não lê o disco após a primeira consulta.</summary>
    public static class MolejoConfiguracoes
    {
        sealed class Registro
        {
            public readonly string Chave;
            public PerfilMolejo? Ativo, Salvo;

            public Registro(string chave)
            {
                Chave = chave;
                string json = PlayerPrefs.GetString(chave, "");
                if (json.Length == 0) return;
                try
                {
                    var arquivo = JsonUtility.FromJson<Arquivo>(json);
                    if (arquivo != null && arquivo.versao == Versao) Ativo = Salvo = arquivo.perfil.Validar();
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("[KxMotos] Perfil MOLEJO inválido. Aplicando configuração padrão.");
                }
            }
        }

        [Serializable]
        sealed class Arquivo
        {
            public int versao;
            public PerfilMolejo perfil;
        }

        const int Versao = 1;
        static readonly PerfilMolejo Padrao = PerfilMolejo.ObterPredefinido(PerfilMolejo.Padrao);
        static readonly Dictionary<(int moto, bool garupa), Registro> registros = new();
        static int modeloPrevia = -1, cenarioPrevia;
        static bool garupaPrevia, porMotoPrevia;
        static float tempoPrevia;
        public static int Revisao { get; private set; }
        public const float DuracaoPrevia = 6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reiniciar()
        {
            registros.Clear();
            Revisao = 0;
            EncerrarPrevia();
        }

        static Registro ObterRegistro(int moto, bool garupa)
        {
            var id = (moto, garupa);
            if (registros.TryGetValue(id, out var registro)) return registro;
            string escopo = moto < 0 ? "global" : moto.ToString(System.Globalization.CultureInfo.InvariantCulture);
            registro = new Registro("kx.molejo.v1." + escopo + (garupa ? ".garupa" : ".piloto"));
            registros.Add(id, registro);
            return registro;
        }

        public static PerfilMolejo Obter(int tipoModelo, bool garupa) =>
            ObterRegistro(tipoModelo, garupa).Ativo ?? ObterRegistro(-1, garupa).Ativo ?? Padrao;

        internal static PerfilMolejo Editado(int tipoModelo, bool garupa, bool porMoto) =>
            Obter(porMoto ? tipoModelo : -1, garupa);

        internal static bool TemPerfilDaMoto(int tipoModelo, bool garupa) =>
            tipoModelo >= 0 && ObterRegistro(tipoModelo, garupa).Ativo.HasValue;

        internal static void Alterar(int tipoModelo, bool garupa, bool porMoto, PerfilMolejo perfil)
        {
            var registro = ObterRegistro(porMoto ? tipoModelo : -1, garupa);
            registro.Ativo = perfil.Validar();
            Revisao++;
        }

        internal static void UsarAjusteGlobal(int tipoModelo, bool garupa)
        {
            if (tipoModelo < 0) return;
            ObterRegistro(tipoModelo, garupa).Ativo = null;
            Revisao++;
        }

        internal static bool TemAlteracoes(int tipoModelo, bool garupa, bool porMoto)
        {
            var r = ObterRegistro(porMoto ? tipoModelo : -1, garupa);
            if (r.Ativo is PerfilMolejo ativo && r.Salvo is PerfilMolejo salvo) return !ativo.Igual(salvo);
            return r.Ativo.HasValue != r.Salvo.HasValue;
        }

        internal static void Salvar(int tipoModelo, bool garupa, bool porMoto)
        {
            var registro = ObterRegistro(porMoto ? tipoModelo : -1, garupa);
            if (registro.Ativo is PerfilMolejo perfil)
                PlayerPrefs.SetString(registro.Chave, JsonUtility.ToJson(new Arquivo { versao = Versao, perfil = perfil }));
            else PlayerPrefs.DeleteKey(registro.Chave);
            PlayerPrefs.Save();
            registro.Salvo = registro.Ativo;
        }

        internal static void Descartar(int tipoModelo, bool garupa, bool porMoto)
        {
            var registro = ObterRegistro(porMoto ? tipoModelo : -1, garupa);
            registro.Ativo = registro.Salvo;
            Revisao++;
        }

        internal static void AtualizarPrevia(int tipoModelo, bool garupa, bool porMoto, int cenario, float tempo)
        {
            modeloPrevia = tipoModelo;
            garupaPrevia = garupa;
            porMotoPrevia = porMoto;
            cenarioPrevia = cenario;
            tempoPrevia = Mathf.Repeat(tempo, DuracaoPrevia);
        }

        internal static void EncerrarPrevia() => modeloPrevia = -1;

        public static bool TryPrevia(int tipoModelo, bool garupa, out float tempo, out int cenario)
        {
            tempo = tempoPrevia;
            cenario = cenarioPrevia;
            return tipoModelo >= 0 && modeloPrevia == tipoModelo;
        }

        public static PerfilMolejo ObterPrevia(int tipoModelo, bool garupa) =>
            modeloPrevia == tipoModelo && garupaPrevia == garupa ? Editado(tipoModelo, garupa, porMotoPrevia) : Obter(tipoModelo, garupa);
    }
}
