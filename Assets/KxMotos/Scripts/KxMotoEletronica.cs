using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Eletrônica da moto que o painel OLED mostra — tudo ligado ao estado real do jogo, nada fixo:
    ///  • setas (tecla vírgula / ponto) piscando a 1,5 Hz, com o cancelamento de cada moto real (KxPerfilLuz);
    ///  • pisca-alerta (botão do triângulo, tecla configurável ou vírgula + ponto). Prioridade: parada de emergência >
    ///    alerta > seta. Com o alerta ligado os comandos de seta não fazem nada; ao desligar, volta a seta que estava;
    ///  • farol alto (tecla J) e lampejador (tecla K, enquanto segurada); as luzes de verdade são da KxIluminacaoMoto;
    ///  • luz de freio (qualquer um dos freios) e sinal de parada de emergência das motos que têm;
    ///  • modo de pilotagem (tecla B, com o acelerador fechado) que muda de verdade a resposta do acelerador, o torque
    ///    liberado e o nível do controle de tração (MotoController.ModoPotencia/ModoResposta/TcFator);
    ///  • temperatura do motor (aquece com carga, ventila com velocidade, ventoinha a 100 °C, esfria desligado);
    ///  • hodômetro (salvo por moto) e trip, consumo médio km/L e autonomia pelo combustível consumido de verdade;
    ///  • tensão da bateria (alternador carregando com o motor ligado), shift light e inclinações máximas.
    /// Teclas e botões só valem para a moto do jogador local.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class KxMotoEletronica : MonoBehaviour
    {
        // ------------------------------------------------------------------ modos por moto
        public sealed class Modo
        {
            public string Nome; public float Potencia = 1f, Resposta = 1f; public int NivelTc; public float TcFator = 1f;
        }
        /// <summary>Modos de cada moto (o índice é o que o painel desenha). O padrão mantém o comportamento original.</summary>
        public static Modo[] ModosDe(int tipo, out int padrao)
        {
            switch (tipo)
            {
                case 5:   // BMW S1000 RR: DTC −7…+7 (0 = de fábrica; nível positivo corta antes)
                    padrao = 2;
                    return new[]
                    {
                        new Modo { Nome = "RAIN", Potencia = .72f, Resposta = .6f, NivelTc = 3, TcFator = .91f },
                        new Modo { Nome = "ROAD", Potencia = 1f, Resposta = .85f, NivelTc = 1, TcFator = .97f },
                        new Modo { Nome = "DYNAMIC", NivelTc = 0 },
                        new Modo { Nome = "RACE", Resposta = 1.15f, NivelTc = -2 },
                    };
                case 6:   // MV Agusta Brutale: TC 1–8
                    padrao = 1;
                    return new[]
                    {
                        new Modo { Nome = "RACE", Resposta = 1.15f, NivelTc = 2 },
                        new Modo { Nome = "SPORT", NivelTc = 4 },
                        new Modo { Nome = "RAIN", Potencia = .7f, Resposta = .6f, NivelTc = 7, TcFator = .91f },
                        new Modo { Nome = "CUSTOM", Resposta = 1.05f, NivelTc = 3 },
                    };
                case 7:   // Honda Africa Twin: HSTC 1–7
                    padrao = 0;
                    return new[]
                    {
                        new Modo { Nome = "TOUR", NivelTc = 3 },
                        new Modo { Nome = "URBAN", Potencia = .9f, Resposta = .85f, NivelTc = 4, TcFator = .97f },
                        new Modo { Nome = "GRAVEL", Potencia = .8f, Resposta = .75f, NivelTc = 5, TcFator = .94f },
                        new Modo { Nome = "OFF-ROAD", Potencia = .85f, Resposta = .8f, NivelTc = 2 },
                        new Modo { Nome = "USER", Resposta = 1.1f, NivelTc = 3 },
                    };
                case 8:   // Ducati Streetfighter V4 S: DTC 1–8
                    padrao = 1;
                    return new[]
                    {
                        new Modo { Nome = "RACE", Resposta = 1.15f, NivelTc = 2 },
                        new Modo { Nome = "SPORT", NivelTc = 3 },
                        new Modo { Nome = "STREET", Potencia = .9f, Resposta = .85f, NivelTc = 4, TcFator = .97f },
                        new Modo { Nome = "WET", Potencia = .65f, Resposta = .6f, NivelTc = 6, TcFator = .91f },
                    };
                default:  // XJ6F, CB500X e Twister não têm modos de pilotagem
                    padrao = 0;
                    return new Modo[0];
            }
        }

        /// <summary>Farol alto da moto local.</summary>
        public static bool FarolAltoLocal { get; private set; }
        /// <summary>Pedidos vindos dos botões da tela (iPhone) para a moto local: -1 esq, 1 dir, 2 alerta, 3 farol alto, 4 modo.</summary>
        public static void Pedir(int comando) { pedido = comando; }
        static int pedido;

        MotoController moto;
        Modo[] modos = new Modo[0];
        int tipoMontado = int.MinValue;

        public int ModoAtual { get; private set; }
        public Modo ModoInfo => modos.Length > 0 ? modos[ModoAtual] : null;
        /// <summary>O que os piscas mostram: -1 esquerda, 1 direita, 2 alerta, 0 desligados.</summary>
        public int Seta => Alerta ? 2 : seta;
        public bool Alerta { get; private set; }
        int seta;                                          // seta escolhida no punho (o alerta não mexe nela)
        KxPerfilLuz perfil;
        // a seta precisa da ignição; o alerta funciona com a moto desligada
        public bool SetaAtivaEsq => Alerta || Emergencia || seta == -1 && moto.EngineOn;
        public bool SetaAtivaDir => Alerta || Emergencia || seta == 1 && moto.EngineOn;
        public bool PiscaEsq => SetaAtivaEsq && FaseSeta;
        public bool PiscaDir => SetaAtivaDir && FaseSeta;
        bool SetasRapidas => Emergencia && perfil.FrenagemEmergencia == KxPerfilLuz.Emergencia.SetasRapidas;
        float FrequenciaAgora => SetasRapidas ? perfil.FrequenciaEmergencia : perfil.FrequenciaSeta;
        /// <summary>Posição no ciclo do pisca (0..1). Painel, HUD, lentes e luzes usam a mesma.</summary>
        public float CicloSeta => Mathf.Repeat((Time.time - tSeta) * FrequenciaAgora, 1f);
        bool FaseSeta => CicloSeta < perfil.FracaoAcesa;
        /// <summary>Segmentos já acesos neste ciclo (0..1), para os conjuntos sequenciais. Depende só do tempo, não dos quadros.</summary>
        public float SequenciaSeta
        {
            get
            {
                if (SetasRapidas) return 1f;               // na parada de emergência acende tudo de uma vez
                float t = CicloSeta / FrequenciaAgora;
                return Mathf.Clamp01(perfil.CurvaSequencia.Evaluate(Mathf.Clamp01(t / Mathf.Max(.01f, perfil.DuracaoSequencia))));
            }
        }
        public bool FarolAlto { get; private set; }
        /// <summary>Farol ligado no botão do painel (na moto do amigo, o que veio pela rede).</summary>
        public bool FarolLigado => Local ? MotoVisual.HeadlightOn : farolRede;
        /// <summary>Lampejador do farol alto (tecla K ou o botão da tela, só enquanto segurado).</summary>
        public bool Lampejo { get; private set; }
        public static bool LampejoTela;
        /// <summary>Parada de emergência: todas as setas piscando por causa da freada (CB500X, Africa Twin, S1000 RR).</summary>
        public bool Emergencia { get; private set; }
        /// <summary>Luz de freio acesa agora (freio dianteiro ou traseiro; na S1000 RR pisca na freada forte acima de 50 km/h).</summary>
        public bool LuzFreio => freando && !(freioPisca && (Time.time * 5f) % 1f > .5f);
        public float TempMotor { get; private set; } = 28f;
        public double Odometro { get; private set; }
        public float Trip { get; private set; }
        public float KmPorLitro { get; private set; } = -1f;    // -1 = ainda sem dado
        public float Autonomia { get; private set; } = -1f;
        public float Bateria { get; private set; } = 12.6f;
        public float InclMaxE { get; private set; }
        public float InclMaxD { get; private set; }
        public float TempoLigado { get; private set; } = -99f; // s desde a ignição (painel: autoteste)
        /// <summary>Segundos desde que a moto foi ligada / desligada DE VERDADE: montar a moto, trocar peça ou entrar na sala não conta.</summary>
        public float TempoPartida { get; private set; } = 99f;
        public float TempoDesligado { get; private set; } = 99f;
        public float Energia { get; private set; }              // painel aceso 0..1 (desliga suave)

        float tSeta, tInicioSeta, giroSeta, retoSeta, litrosTrip, salvarEm, distSeta;
        bool ligadoAntes, montadaAgora, farolRede = true, freando, freioPisca, redeParada; int faseRede = -1;
        float velAntes, decel;
        Vector3 rumoAnterior;

        public static KxMotoEletronica Garantir(MotoController m)
        {
            if (m == null) return null;
            var e = m.GetComponent<KxMotoEletronica>();
            return e != null ? e : m.gameObject.AddComponent<KxMotoEletronica>();
        }

        void Awake() { moto = GetComponent<MotoController>(); perfil = KxPerfilLuz.Para(moto.tipoModelo); }

        bool Local => moto != null && !moto.remote && KxGame.Instance != null && KxGame.Instance.LocalMoto == moto;
        string ChaveOdo => "kx_odo_" + moto.tipoModelo;
        string ChaveModo => "kx_modo_" + moto.tipoModelo;

        void Montar()
        {
            tipoMontado = moto.tipoModelo; perfil = KxPerfilLuz.Para(tipoMontado);
            modos = ModosDe(tipoMontado, out int padrao); KxComputadorBordo.Garantir(moto);
            ModoAtual = Mathf.Clamp(PlayerPrefs.GetInt(ChaveModo, padrao), 0, Mathf.Max(0, modos.Length - 1));
            Odometro = PlayerPrefs.GetFloat(ChaveOdo, 0f);
            Trip = 0f; litrosTrip = 0f; KmPorLitro = -1f; InclMaxE = InclMaxD = 0f;
            TempMotor = Ambiente(); seta = 0; Alerta = false; FarolAlto = false; montadaAgora = true; TempoPartida = TempoDesligado = 99f; ligadoAntes = false; TempoLigado = -99f; Energia = 0f;
            AplicarModo();
        }

        void AplicarModo()
        {
            var m = ModoInfo;
            moto.ModoPotencia = m != null ? m.Potencia : 1f;
            moto.ModoResposta = m != null ? m.Resposta : 1f;
            moto.TcFator = m != null ? m.TcFator : 1f;
        }

        internal static float Ambiente()
        {
            // temperatura do ar pela hora do dia do jogo (madrugada ~19 °C, começo da tarde ~30 °C)
            float h = KxCicloDia.Hora;
            return 24.5f + 5.5f * Mathf.Cos((h - 14.5f) / 24f * 2f * Mathf.PI);
        }

        void Update()
        {
            if (moto == null) return;
            if (moto.tipoModelo != tipoMontado) { Salvar(); Montar(); }
            float dt = Time.deltaTime;
            if (Local) Comandos();
            Freio(dt);

            // ---------- ignição (autoteste ao ligar, painel apaga suave ao desligar)
            bool ligado = moto.EngineOn;
            if (ligado && !ligadoAntes) { TempoLigado = 0f; if (!montadaAgora) TempoPartida = 0f; }
            if (!ligado && ligadoAntes) TempoDesligado = 0f;
            ligadoAntes = ligado; montadaAgora = false;
            if (ligado) TempoLigado += dt;
            TempoPartida = Mathf.Min(99f, TempoPartida + dt); TempoDesligado = Mathf.Min(99f, TempoDesligado + dt);
            if (Local && !ligado && TempoDesligado > 1.5f) seta = 0;   // sem ignição a seta do punho desliga; o alerta fica
            Energia = Mathf.MoveTowards(Energia, ligado ? 1f : 0f, dt / (ligado ? .25f : .9f));

            // ---------- temperatura do motor
            float corte = Mathf.Max(moto.RedlineRpm, 1000f);
            float carga = Mathf.Clamp01(moto.Rpm / corte) * (.35f + .65f * moto.Throttle);
            float vento = Mathf.Clamp01(moto.SpeedKmh / 70f);
            float amb = Ambiente();
            float alvo = ligado ? 88f + 22f * carga * (1f - .7f * vento) : amb;
            if (ligado && TempMotor > 100f) alvo = Mathf.Min(alvo, 97f);   // ventoinha
            float tau = ligado ? Mathf.Lerp(140f, 55f, carga) : 420f;
            TempMotor += (alvo - TempMotor) * (1f - Mathf.Exp(-dt / tau));

            // ---------- hodômetro, trip, consumo e autonomia
            float km = moto.Grounded && !moto.Crashed ? moto.SpeedKmh * dt / 3600f : 0f;
            Odometro += km; Trip += km;
            if (ligado) litrosTrip += moto.ConsumoLitrosHora * dt / 3600f;
            if (Trip > .2f && litrosTrip > .005f) KmPorLitro = Trip / litrosTrip;
            Autonomia = KmPorLitro > 0f && moto.Tanque != null ? moto.Tanque.litros * KmPorLitro : -1f;
            salvarEm += dt;
            if (salvarEm > 10f) Salvar();

            // ---------- bateria (alternador)
            float vAlvo = ligado ? 13.5f + .5f * Mathf.Clamp01((moto.Rpm - moto.IdleRpmValue) / 3000f) : 12.6f;
            Bateria = Mathf.MoveTowards(Bateria, vAlvo, dt * 1.5f);

            // ---------- inclinações máximas (desde a ignição)
            if (ligado && TempoLigado < .1f) InclMaxE = InclMaxD = 0f;
            float incl = moto.InclinacaoCurva;
            if (moto.SpeedKmh > 8f) { if (incl < 0f) InclMaxE = Mathf.Max(InclMaxE, -incl); else InclMaxD = Mathf.Max(InclMaxD, incl); }

            if (seta != 0 && Local) CancelarSeta(dt, km, incl);
        }

        /// <summary>
        /// Cancelamento das setas como no modelo real (ArtSources/Iluminacao/referencias.md):
        /// XJ6F, CB500X e Twister não cancelam sozinhas; S1000 RR = "conforto" (abaixo de 30 km/h 50 m, até 100 km/h por
        /// distância, acima disso 5 piscadas); Africa Twin = fim da curva pelas rodas; Ducati = fim da curva acima de
        /// 20 km/h ou a distância; MV Agusta (não confirmado) = igual à Ducati.
        /// </summary>
        void CancelarSeta(float dt, float km, float incl)
        {
            var rumo = Vector3.ProjectOnPlane(moto.transform.forward, Vector3.up);
            if (rumoAnterior != Vector3.zero) giroSeta += Vector3.SignedAngle(rumoAnterior, rumo, Vector3.up);
            rumoAnterior = rumo;
            distSeta += km * 1000f;
            bool virou = Mathf.Abs(giroSeta) > 35f;
            retoSeta = Mathf.Abs(moto.Steering) < .08f && Mathf.Abs(incl) < 4f ? retoSeta + dt : 0f;
            float v = moto.SpeedKmh; bool fim = virou && retoSeta > .8f;
            switch (perfil.Cancelar)
            {
                case KxPerfilLuz.Cancelamento.ConfortoBMW:
                    if (v < 30f) { if (distSeta > 50f) seta = 0; }
                    else if (v < 100f) { if (distSeta > Mathf.Lerp(50f, 200f, (v - 30f) / 70f)) seta = 0; }
                    else if (Time.time - tInicioSeta > 5f / perfil.FrequenciaSeta) seta = 0;
                    if (fim) seta = 0;
                    break;
                case KxPerfilLuz.Cancelamento.FimDaCurva: if (fim && v > 5f) seta = 0; break;
                case KxPerfilLuz.Cancelamento.FimDaCurvaOuDistancia: if (fim && v > 20f || distSeta > 200f + v * 9f) seta = 0; break;
            }
        }

        /// <summary>Luz de freio e parada de emergência, para todas as motos (os freios do amigo vêm pela rede).</summary>
        void Freio(float dt)
        {
            float v = moto.SpeedKmh;
            if (dt > 1e-4f) decel = Mathf.Lerp(decel, (velAntes - v) / 3.6f / dt, 1f - Mathf.Exp(-dt / .12f));
            velAntes = v;
            freando = !redeParada && moto.EngineOn && (moto.FrontBrake > .03f || moto.RearBrakeLever > .03f);
            bool forte = freando && (decel > perfil.EmergenciaDesaceleracao || moto.AbsAtuando), antes = Emergencia;
            switch (perfil.FrenagemEmergencia)
            {
                case KxPerfilLuz.Emergencia.SetasRapidas:   // Honda: freada forte a 50 km/h ou mais → setas rápidas até aliviar o freio
                    if (forte && v >= perfil.EmergenciaKmh) Emergencia = true;
                    else if (!freando || v < 3f || decel < 2f) Emergencia = false;
                    break;
                case KxPerfilLuz.Emergencia.FreioPiscaEAlerta:   // BMW: luz de freio pisca acima de 50 km/h; abaixo de 15 → alerta até andar de novo
                    if (forte && v > perfil.EmergenciaKmh) freioPisca = true;
                    else if (!freando || v < 15f) { if (freioPisca && freando) Emergencia = true; freioPisca = false; }
                    if (Emergencia && (v > 20f || !moto.EngineOn)) Emergencia = false;
                    break;
                default: Emergencia = false; freioPisca = false; break;
            }
            if (Emergencia && !antes) tSeta = Time.time;
        }

        // ------------------------------------------------------------------ rede (KxOnline)
        /// <summary>Luzes num byte: seta ou alerta (2 bits), farol alto, lampejo, farol e a fase do pisca em oitavos (3 bits; versões
        /// anteriores mandam 0). Freio e emergência saem da física do amigo; o conjunto óptico vai na ConfiguracaoMoto.</summary>
        public byte EmpacotarLuzes() => (byte)((Alerta ? 3 : seta == -1 ? 1 : seta == 1 ? 2 : 0) | (FarolAlto ? 4 : 0) | (Lampejo ? 8 : 0) | (FarolLigado ? 16 : 0)
            | (Seta != 0 ? Mathf.Min(7, (int)(CicloSeta * 8f)) << 5 : 0));
        /// <param name="chegando">false = a conexão do amigo parou: piscas, lampejo e freio apagam até voltar pacote.</param>
        public void ReceberLuzes(byte b, bool chegando = true)
        {
            redeParada = !chegando;
            if (!chegando) { seta = 0; Alerta = false; Lampejo = false; faseRede = -1; return; }
            int c = b & 3, antes = Seta, fase = b >> 5;
            Alerta = c == 3; seta = c == 1 ? -1 : c == 2 ? 1 : 0;
            if (Seta != 0 && !SetasRapidas && (Seta != antes || fase != faseRede))
            {
                // acerta o relógio do pisca na virada de oitavo; diferença pequena (oscilação da internet) é ignorada
                float alvo = (fase + .35f) / 8f, erro = Mathf.Abs(Mathf.DeltaAngle(CicloSeta * 360f, alvo * 360f)) / 360f;
                if (Seta != antes || erro > .12f && faseRede >= 0) tSeta = Time.time - alvo / perfil.FrequenciaSeta;
            }
            faseRede = fase;
            FarolAlto = (b & 4) != 0; Lampejo = (b & 8) != 0; farolRede = (b & 16) != 0;
        }

        // ------------------------------------------------------------------ tecla do pisca-alerta
        /// <summary>Teclas que o jogo já usa: não podem virar a do alerta.</summary>
        static readonly Key[] teclasDoJogo =
        {
            Key.W, Key.A, Key.S, Key.D, Key.Q, Key.E, Key.R, Key.F, Key.G, Key.T, Key.Z, Key.X, Key.C, Key.V, Key.B, Key.M, Key.H, Key.J, Key.K, Key.L, Key.P,
            Key.I, Key.O, Key.Space, Key.LeftShift, Key.RightShift, Key.LeftCtrl, Key.LeftAlt, Key.RightAlt, Key.Tab, Key.Escape, Key.Comma, Key.Period, Key.F8,
            Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.None
        };
        public static bool TeclaLivre(Key k) => Array.IndexOf(teclasDoJogo, k) < 0 && (!KxVoice.Suportado || k != KxVoice.TeclaFalar);
        public static Key TeclaAlerta
        {
            get { var k = (Key)PlayerPrefs.GetInt("kxTeclaAlerta", (int)Key.Y); return Enum.IsDefined(typeof(Key), k) && TeclaLivre(k) ? k : Key.Y; }
            set { if (TeclaLivre(value)) { PlayerPrefs.SetInt("kxTeclaAlerta", (int)value); teclaAlerta = value; } }
        }
        static Key teclaAlerta = Key.None;

        /// <summary>Apaga setas e alerta (ferramentas de teste).</summary>
        public void ApagarSetas() { seta = 0; Alerta = false; }

        void Comandos()
        {
            var kb = Keyboard.current;
            int c = pedido; pedido = 0;
            if (kb != null)
            {
                bool esq = kb.commaKey.wasPressedThisFrame, dir = kb.periodKey.wasPressedThisFrame;
                if (esq && (dir || kb.periodKey.isPressed)) c = 2;
                else if (dir && kb.commaKey.isPressed) c = 2;
                else if (esq) c = -1;
                else if (dir) c = 1;
                if (teclaAlerta == Key.None) teclaAlerta = TeclaAlerta;
                if (!Hud.UiBloqueia && kb[teclaAlerta].wasPressedThisFrame) c = 2;
                if (kb.jKey.wasPressedThisFrame) c = 3;   // L é do painel de código da sala
                if (kb.bKey.wasPressedThisFrame) c = 4;
            }
            Lampejo = LampejoTela || kb != null && kb.kKey.isPressed;
            switch (c)
            {
                case 2:
                    Alerta = !Alerta;           // apertar de novo desliga e volta a seta que estava escolhida
                    if (Seta != 0) tSeta = Time.time;
                    break;
                case -1: case 1:
                    if (Alerta || !moto.EngineOn) break;   // o alerta manda; e sem ignição não há seta
                    seta = seta == c ? 0 : c;   // apertar de novo desliga
                    tSeta = tInicioSeta = Time.time; giroSeta = 0f; retoSeta = 0f; distSeta = 0f; rumoAnterior = Vector3.zero;
                    break;
                case 3: FarolAlto = !FarolAlto; break;
                case 4:
                    // como nas motos de verdade, o modo só troca com o acelerador fechado
                    if (modos.Length > 1 && moto.Throttle < .1f)
                    {
                        ModoAtual = (ModoAtual + 1) % modos.Length;
                        PlayerPrefs.SetInt(ChaveModo, ModoAtual);
                        AplicarModo();
                    }
                    break;
            }
            FarolAltoLocal = FarolAlto && MotoVisual.HeadlightOn;
        }

        void Salvar()
        {
            salvarEm = 0f;
            if (moto == null || tipoMontado < 0 || moto.remote) return;
            PlayerPrefs.SetFloat(ChaveOdo, (float)Odometro);
        }

        void OnDisable() => Salvar();
        void OnApplicationQuit() => Salvar();
    }
}
