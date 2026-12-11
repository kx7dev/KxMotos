using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

namespace KxMotos
{
    /// <summary>
    /// Modo online para até 15 jogadores pela internet.
    ///  - Sala: Unity Multiplayer Services (Sessions) com Relay. Quem cria a sala recebe um código;
    ///    o amigo digita o código e entra. Não precisa de servidor nem de IP: o Relay da Unity liga os dois.
    ///  - Rede: Netcode for GameObjects só como "cano" de mensagens. Cada aparelho calcula a física da
    ///    própria moto e manda o estado dela 20 vezes por segundo; quem criou a sala repassa para os outros.
    ///  - Moto do amigo: montada igual à do jogador (KxGame.BuildRemoteBike), sem física, andando
    ///    suave entre os estados recebidos (interpolação com 0,12 s de folga).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public partial class KxOnline : MonoBehaviour
    {
        public enum Status { Offline, Connecting, Host, Client }

        public static KxOnline Instance { get; private set; }

        public Status State { get; private set; }
        /// <summary>Código da sala (para passar para o amigo).</summary>
        public string Code { get; private set; } = "";
        /// <summary>Texto de situação para o painel (conectando, erro, esperando amigo...).</summary>
        public string Info { get; private set; } = "";
        public bool Busy { get; private set; }
        public event Action<string> Notice;   // avisos rápidos na tela

        public struct Friend { public ulong id; public string name; public Vector3 pos; public float yaw; }
        /// <summary>Amigos na sala, atualizado a cada quadro (minimapa).</summary>
        public readonly List<Friend> Friends = new List<Friend>();

        const byte Version = 5;               // 5: catálogo brasileiro, remap completo e carga de áudio individual
        const string MsgState = "kx_estado", MsgLeft = "kx_saiu";
        const int MaxPlayers = 15;            // total na sala (1 local + até 14 amigos); o Unity Sessions impõe o teto
        const float SendHz = 20f;
        const float InterpDelay = 0.12f;      // folga para a internet oscilar sem a moto do amigo travar
        const float MaxExtrap = 0.3f;         // sem pacote novo: continua andando no máximo 0,3 s
        const float TimeoutSec = 8f;
        const int NameMax = 14;
        const int CapacidadePacoteEstado = 288;
        const ulong NoPillion = ulong.MaxValue;   // "não estou de garupa em ninguém"
        const float PillionRange = 3.2f;          // distância máx. (a pé) para subir na garupa de um amigo

        const byte MarcadorMolejo = 0x4D, FormatoMolejo = 1;
        const int BytesEntradaMolejo = 13;
        const int BytesMolejoPredefinido = BytesEntradaMolejo + 1;
        const int BytesMolejoPersonalizado = BytesMolejoPredefinido + PerfilMolejo.BytesRede;
        const float AcelMaxRede = 44f, GiroMaxRede = 540f, AcelAngularMaxRede = 1200f, ImpactoMaxRede = 1.6f;
        [ThreadStatic] static byte[] perfilMolejoBuffer;

        MotoController localMoto;
        ISession session;
        NetworkManager nm;
        bool handlers, leaving, versionWarned;
        float sendTimer;
        ulong localPillionOf = NoPillion;     // moto de amigo em que o jogador local está de garupa
        ChaseCamera chaseCam;
        readonly Dictionary<ulong, Remote> remotes = new Dictionary<ulong, Remote>();
        readonly List<ulong> toRemove = new List<ulong>();
        Canvas labelCanvas;
        Font labelFont;

        // ------------------------------------------------------------------ nome do jogador
        public static string PlayerName
        {
            get
            {
                string n = CleanName(PlayerPrefs.GetString("kx_nome", ""));
                if (n.Length == 0)
                {
                    n = "Piloto" + UnityEngine.Random.Range(100, 1000);
                    PlayerPrefs.SetString("kx_nome", n);
                    PlayerPrefs.Save();
                }
                return n;
            }
            set
            {
                string c = CleanName(value);
                if (c.Length == 0) return;
                PlayerPrefs.SetString("kx_nome", c);
                PlayerPrefs.Save();
            }
        }

        static string CleanName(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(NameMax);
            foreach (char c in s)
            {
                if (sb.Length >= NameMax) break;
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.') sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        /// <summary>Quem está na sala, para mostrar no painel.</summary>
        public string PlayersText
        {
            get
            {
                if (State != Status.Host && State != Status.Client) return "";
                var sb = new System.Text.StringBuilder("Na sala (").Append(PlayerCountText).Append("): <b>Você</b>");
                foreach (var r in remotes.Values) sb.Append(", ").Append(r.name);
                if (remotes.Count == 0) sb.Append(State == Status.Host ? "  ·  esperando o amigo entrar..." : "  ·  carregando...");
                return sb.ToString();
            }
        }

        public int PlayerCount => State == Status.Host || State == Status.Client ? 1 + remotes.Count : 0;
        /// <summary>Teto de jogadores da sala (para a HUD mostrar "N/15").</summary>
        public int SalaMax => MaxPlayers;
        /// <summary>Contagem no formato "N/15" (0/15 quando fora de sala). Use na HUD.</summary>
        public string PlayerCountText => PlayerCount + "/" + MaxPlayers;

        // ------------------------------------------------------------------ criação
        public static void Create(MotoController local)
        {
            if (Instance != null) { Instance.localMoto = local; return; }
            var go = new GameObject("KxOnline");
            var o = go.AddComponent<KxOnline>();
            o.localMoto = local;
        }

        void Awake()
        {
            Instance = this;
            BuildLabelCanvas();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            KxVoice.Instance?.Parar();
            var s = session;
            session = null;
            if (s != null) { try { _ = s.LeaveAsync(); } catch (Exception) { } }
        }

        void SetStatus(Status s, string info)
        {
            State = s;
            Info = info ?? "";
        }

        // ------------------------------------------------------------------ salas
        /// <summary>Cria uma sala e mostra o código para passar ao amigo.</summary>
        public void CreateRoom() { _ = CreateAsync(); }

        /// <summary>Entra na sala do amigo pelo código.</summary>
        public void JoinRoom(string code) { _ = JoinAsync(code); }

        /// <summary>Sai da sala (e fecha a sala, se foi você que criou).</summary>
        public void Leave() { _ = LeaveAsync("Você saiu da sala.", false); }

        async Task CreateAsync()
        {
            if (Busy || State != Status.Offline) return;
            Busy = true;
            SetStatus(Status.Connecting, "Criando a sala...");
            try
            {
                await EnsureServices();
                EnsureNetworkManager();
                var options = new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = true, SessionProperties = KxMapas.PropriedadesDaSala() }.WithRelayNetwork();
                session = await MultiplayerService.Instance.CreateSessionAsync(options);
                Code = session.Code ?? "";
                RegisterHandlers();
                SetStatus(Status.Host, "Passe o código para o seu amigo.");
                Notice?.Invoke("Sala criada! Código: " + Code);
                KxVoice.Criar();
                KxVoice.Instance.Iniciar(Code, PlayerName);   // voz por proximidade (inerte se o Vivox não estiver ligado)
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await Cleanup();
                SetStatus(Status.Offline, ErrorText(e, false));
            }
            finally { Busy = false; }
        }

        async Task JoinAsync(string code)
        {
            code = (code ?? "").Trim().Replace(" ", "").ToUpperInvariant();
            if (Busy || State != Status.Offline) return;
            if (code.Length < 4) { Info = "Digite o código da sala do seu amigo."; return; }
            Busy = true;
            SetStatus(Status.Connecting, "Entrando na sala " + code + "...");
            try
            {
                await EnsureServices();
                EnsureNetworkManager();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                // a sala é de outro mapa: sai, troca de mapa e entra de novo sozinho (KxMapas.cs)
                string mapaDaSala = KxMapas.MapaDaSala(session);
                if (mapaDaSala != KxMapas.Atual)
                {
                    await Cleanup();
                    if (!KxMapas.Disponivel(mapaDaSala))
                    {
                        SetStatus(Status.Offline, "Essa sala está no mapa " + KxMapas.NomeDe(mapaDaSala) + ", que este jogo não tem. Atualize o jogo.");
                        return;
                    }
                    SetStatus(Status.Offline, "Essa sala está no mapa " + KxMapas.NomeDe(mapaDaSala) + ". Trocando de mapa...");
                    KxMapas.TrocarEEntrar(mapaDaSala, code);
                    return;
                }
                Code = session.Code ?? code;
                RegisterHandlers();
                SetStatus(Status.Client, "");
                Notice?.Invoke("Você entrou na sala!");
                KxVoice.Criar();
                KxVoice.Instance.Iniciar(Code, PlayerName);   // voz por proximidade (inerte se o Vivox não estiver ligado)
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                await Cleanup();
                SetStatus(Status.Offline, ErrorText(e, true));
            }
            finally { Busy = false; }
        }

        async Task LeaveAsync(string why, bool notice = true)
        {
            if (leaving || State == Status.Offline) return;
            leaving = true;
            KxVoice.Instance?.Parar();   // sai do canal de voz junto com a sala
            try
            {
                await Cleanup();
                SetStatus(Status.Offline, why);
                if (notice) Notice?.Invoke(why);
            }
            finally { leaving = false; }
        }

        async Task Cleanup()
        {
            UnregisterHandlers();
            var s = session;
            session = null;
            if (s != null)
            {
                try { await s.LeaveAsync(); }
                catch (Exception e) { Debug.LogWarning("[KxMotos] Sair da sala: " + e.Message); }
            }
            if (nm != null && nm.IsListening) nm.Shutdown();
            ClearRemotes();
            Code = "";
        }

        static async Task EnsureServices()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
                await UnityServices.InitializeAsync();
            while (UnityServices.State == ServicesInitializationState.Initializing)
                await Task.Yield();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();   // conta anônima por aparelho
        }

        static string ErrorText(Exception e, bool joining)
        {
            string all = "";
            for (var x = e; x != null; x = x.InnerException) all += " " + x.Message;
            string m = all.ToLowerInvariant();
            if (joining && (m.Contains("not found") || m.Contains("notfound") || m.Contains("invalid") || m.Contains("404")))
                return "Sala não encontrada. Confira o código (letras e números).";
            if (m.Contains("full")) return "A sala está cheia.";
            if (m.Contains("project") && (m.Contains("id") || m.Contains("link")))
                return "O jogo não está ligado à Unity Cloud (Project Settings > Services).";
            if (m.Contains("network") || m.Contains("connect") || m.Contains("timeout") || m.Contains("timed out") ||
                m.Contains("dns") || m.Contains("internet") || m.Contains("offline"))
                return "Sem conexão com a internet? Tente de novo.";
            string msg = e.Message ?? "";
            if (msg.Length > 90) msg = msg.Substring(0, 90) + "...";
            return (joining ? "Não deu para entrar: " : "Não deu para criar a sala: ") + msg;
        }

        // ------------------------------------------------------------------ Netcode (só para as mensagens)
        void EnsureNetworkManager()
        {
            if (nm != null) return;
            nm = NetworkManager.Singleton;
            if (nm == null)
            {
                var go = new GameObject("NetworkManager");
                go.SetActive(false);   // configura antes do Awake do NetworkManager
                nm = go.AddComponent<NetworkManager>();
                var transport = go.AddComponent<UnityTransport>();
                nm.NetworkConfig = new NetworkConfig
                {
                    NetworkTransport = transport,
                    EnableSceneManagement = false,   // o mundo é montado por código em cada aparelho: nada de trocar de cena
                    ConnectionApproval = false,
                };
                go.SetActive(true);
                DontDestroyOnLoad(go);
            }
            nm.OnServerStarted += RegisterHandlers;
            nm.OnClientStarted += RegisterHandlers;
            nm.OnServerStopped += OnNetStopped;
            nm.OnClientStopped += OnNetStopped;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
            nm.OnClientConnectedCallback += ClienteEntrouOficina;
            nm.OnTransportFailure += OnTransportFailure;
        }

        void OnNetStopped(bool wasHost) { handlers = false; }

        void RegisterHandlers()
        {
            if (handlers || nm == null || nm.CustomMessagingManager == null) return;
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgState, OnStateMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgLeft, OnLeftMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgOficina, ReceberConfiguracao);
            handlers = true;
        }

        void UnregisterHandlers()
        {
            if (!handlers) return;
            handlers = false;
            try
            {
                if (nm != null && nm.CustomMessagingManager != null)
                {
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgState);
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgLeft);
                    nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgOficina);
                }
            }
            catch (Exception) { }
        }

        void OnClientDisconnected(ulong id)
        {
            if (nm == null || leaving) return;
            if (State == Status.Host)
            {
                if (id == NetworkManager.ServerClientId) return;
                string who = RemoveRemote(id);
                SendLeft(id);
                Notice?.Invoke((who ?? "Seu amigo") + " saiu da sala");
            }
            else if (State == Status.Client && (id == nm.LocalClientId || id == NetworkManager.ServerClientId))
            {
                _ = LeaveAsync("A sala fechou (quem criou saiu ou a internet caiu).");
            }
        }

        void OnTransportFailure()
        {
            if (State == Status.Host || State == Status.Client) _ = LeaveAsync("A conexão caiu.");
        }

        // ------------------------------------------------------------------ mensagem de estado
        struct Packet
        {
            public ulong owner;
            public float time;
            public string name;
            public byte r, g, b;
            public bool headlight, hasRider;
            public byte bike;   // índice em KxGame.MotoNomes: 0 = XJ6F, 1 = CG 125, 2+ = MotoModelos.Fichas
            public MotoNet moto;
            public int pops;
            public float popK;
            public bool popAthlon;
            public RiderNet rider;
            public ulong pillionOf;   // moto de amigo em que este jogador está de garupa (NoPillion = nenhuma)
            public byte mods;         // peças da oficina (MotoMods.Pack): remap, turbo, props and bangs, Athlon...
            public float combustivel;
            public byte luzes;        // setas, farol alto, lampejo e farol (KxMotoEletronica.EmpacotarLuzes)
            public bool temLuzes;
            public uint popPacote, calor;  // último evento do escapamento e quatro temperaturas (EscapeSistema)
            public bool temEscape;
        }

        static void Write(ref FastBufferWriter w, in Packet p)
        {
            w.WriteValueSafe(Version);
            w.WriteValueSafe(p.owner);
            w.WriteValueSafe(p.time);
            w.WriteValueSafe(p.name ?? "");
            w.WriteValueSafe(p.r);
            w.WriteValueSafe(p.g);
            w.WriteValueSafe(p.b);
            // Quatro bits para o catálogo. Os índices antigos conservam a representação anterior.
            byte extra = (byte)((p.headlight ? 1 : 0) | (p.hasRider ? 2 : 0) | ((p.bike & 15) << 2));
            w.WriteValueSafe(extra);

            w.WriteValueSafe(p.moto.pos);
            w.WriteValueSafe(p.moto.rot);
            w.WriteValueSafe(p.moto.vel);
            w.WriteValueSafe(p.moto.lean);
            w.WriteValueSafe(p.moto.wheelie);
            w.WriteValueSafe(p.moto.speed);
            w.WriteValueSafe(p.moto.steer);
            w.WriteValueSafe(p.moto.rpm);
            w.WriteValueSafe(p.moto.throttle);
            w.WriteValueSafe(p.moto.fallLean);
            w.WriteValueSafe(p.moto.flags);
            w.WriteValueSafe(p.pops);
            w.WriteValueSafe(p.popK);
            w.WriteValueSafe(p.pillionOf);
            w.WriteValueSafe(p.mods);

            if (p.hasRider)
            {
                w.WriteValueSafe(p.rider.state);
                w.WriteValueSafe(p.rider.phase);
                w.WriteValueSafe(p.rider.walkPos);
                w.WriteValueSafe(p.rider.walkYaw);
                w.WriteValueSafe(p.rider.animSpeed);
                w.WriteValueSafe(p.rider.moveAngle);
                w.WriteValueSafe(p.rider.footDrag);
                w.WriteValueSafe(p.rider.flags);
            }
            // Extensão opcional da v3: leitores antigos ignoram os bytes finais.
            w.WriteValueSafe(p.moto.gastoRabeta);
            w.WriteValueSafe(p.moto.suspensao);
            w.WriteValueSafe(p.moto.arfagem);
            w.WriteValueSafe(p.popAthlon);
            w.WriteValueSafe(p.combustivel);
            w.WriteValueSafe(p.moto.cargaAudio);
            if (p.moto.temErgonomia)
            {
                w.WriteValueSafe(QuantizarComando(p.moto.frente));
                w.WriteValueSafe(QuantizarComando(p.moto.traseiro));
                w.WriteValueSafe(QuantizarComando(p.moto.embreagem));
                w.WriteValueSafe(QuantizarComando(p.moto.apoioCorpo * .5f + .5f));
                w.WriteValueSafe((short)Mathf.RoundToInt(Mathf.Clamp(p.moto.estercoVisual, -90f, 90f) * 100f));
                w.WriteValueSafe((short)Mathf.RoundToInt(Mathf.Clamp(p.moto.velocidadeArfagem, -1000f, 1000f) * 10f));
                w.WriteValueSafe(p.moto.pedalCambio);
                w.WriteValueSafe(p.luzes);   // versões anteriores ignoram o que vem depois do que conhecem
                w.WriteValueSafe(p.popPacote);
                w.WriteValueSafe(p.calor);
                if (p.hasRider && p.rider.temMolejo) EscreverMolejo(ref w, p.rider);
            }
        }

        static byte QuantizarComando(float valor) => (byte)Mathf.RoundToInt(Mathf.Clamp01(valor) * 255f);

        /// <returns>0 = ok, 1 = outra versão do jogo.</returns>
        static int Read(ref FastBufferReader rd, out Packet p)
        {
            p = default;
            rd.ReadValueSafe(out byte ver);
            if (ver != Version) return 1;
            rd.ReadValueSafe(out p.owner);
            rd.ReadValueSafe(out p.time);
            rd.ReadValueSafe(out p.name);
            rd.ReadValueSafe(out p.r);
            rd.ReadValueSafe(out p.g);
            rd.ReadValueSafe(out p.b);
            rd.ReadValueSafe(out byte extra);
            p.headlight = (extra & 1) != 0;
            p.hasRider = (extra & 2) != 0;
            p.bike = (byte)((extra >> 2) & 15);

            rd.ReadValueSafe(out p.moto.pos);
            rd.ReadValueSafe(out p.moto.rot);
            rd.ReadValueSafe(out p.moto.vel);
            rd.ReadValueSafe(out p.moto.lean);
            rd.ReadValueSafe(out p.moto.wheelie);
            rd.ReadValueSafe(out p.moto.speed);
            rd.ReadValueSafe(out p.moto.steer);
            rd.ReadValueSafe(out p.moto.rpm);
            rd.ReadValueSafe(out p.moto.throttle);
            rd.ReadValueSafe(out p.moto.fallLean);
            rd.ReadValueSafe(out p.moto.flags);
            rd.ReadValueSafe(out p.pops);
            rd.ReadValueSafe(out p.popK);
            rd.ReadValueSafe(out p.pillionOf);
            rd.ReadValueSafe(out p.mods);

            if (p.hasRider)
            {
                rd.ReadValueSafe(out p.rider.state);
                rd.ReadValueSafe(out p.rider.phase);
                rd.ReadValueSafe(out p.rider.walkPos);
                rd.ReadValueSafe(out p.rider.walkYaw);
                rd.ReadValueSafe(out p.rider.animSpeed);
                rd.ReadValueSafe(out p.rider.moveAngle);
                rd.ReadValueSafe(out p.rider.footDrag);
                rd.ReadValueSafe(out p.rider.flags);
            }
            if(rd.Length-rd.Position>=sizeof(float))rd.ReadValueSafe(out p.moto.gastoRabeta);
            if(rd.Length-rd.Position>=sizeof(float)*2)
            {rd.ReadValueSafe(out p.moto.suspensao);rd.ReadValueSafe(out p.moto.arfagem);}
            if(rd.Length-rd.Position>=1)rd.ReadValueSafe(out p.popAthlon);
            else p.popAthlon=(p.mods&32)!=0;
            p.combustivel=-1f;if(rd.Length-rd.Position>=sizeof(float))rd.ReadValueSafe(out p.combustivel);
            p.moto.cargaAudio=.5f;if(rd.Length-rd.Position>=sizeof(float))rd.ReadValueSafe(out p.moto.cargaAudio);
            if (rd.Length - rd.Position >= 9)
            {
                rd.ReadValueSafe(out byte frente);
                rd.ReadValueSafe(out byte traseiro);
                rd.ReadValueSafe(out byte embreagem);
                rd.ReadValueSafe(out byte corpo);
                rd.ReadValueSafe(out short esterco);
                rd.ReadValueSafe(out short arfagem);
                rd.ReadValueSafe(out p.moto.pedalCambio);
                p.moto.frente = frente / 255f;
                p.moto.traseiro = traseiro / 255f;
                p.moto.embreagem = embreagem / 255f;
                p.moto.apoioCorpo = corpo == 128 ? 0f : corpo / 255f * 2f - 1f;
                p.moto.estercoVisual = esterco * .01f;
                p.moto.velocidadeArfagem = arfagem * .1f;
                p.moto.temErgonomia = true;
                if (rd.Length - rd.Position >= 1) { rd.ReadValueSafe(out p.luzes); p.temLuzes = true; }
                if (rd.Length - rd.Position >= 8)
                {
                    rd.ReadValueSafe(out p.popPacote);
                    rd.ReadValueSafe(out p.calor);
                    p.temEscape = true;
                    if (p.hasRider) LerMolejo(ref rd, ref p.rider);
                }
            }
            if (p.moto.rot.x == 0f && p.moto.rot.y == 0f && p.moto.rot.z == 0f && p.moto.rot.w == 0f) p.moto.rot = Quaternion.identity;
            return 0;
        }

        static void EscreverMolejo(ref FastBufferWriter w, in RiderNet rider)
        {
            var perfil = rider.perfilMolejo;
            bool personalizado = perfil.Predefinicao == PredefinicaoMolejo.Personalizado;
            int tamanho = personalizado ? BytesMolejoPersonalizado : BytesMolejoPredefinido;
            // A extensão é autossuficiente para perda de pacotes, troca de perfil e entrada tardia na sala.
            w.WriteValueSafe(MarcadorMolejo);
            w.WriteValueSafe(FormatoMolejo);
            w.WriteValueSafe((byte)tamanho);

            var entrada = rider.entradaMolejo;
            EscreverVetorMolejo(ref w, entrada.acel, AcelMaxRede);
            EscreverVetorMolejo(ref w, entrada.giro, GiroMaxRede);
            EscreverVetorMolejo(ref w, entrada.acelAngular, AcelAngularMaxRede);
            w.WriteValueSafe(QuantizarMolejo(entrada.grau, 1f));
            w.WriteValueSafe(QuantizarAssinadoMolejo(entrada.quebrao, 1f));
            w.WriteValueSafe(QuantizarMolejo(entrada.zerinho, 1f));
            w.WriteValueSafe(QuantizarMolejo(entrada.impacto, ImpactoMaxRede));
            w.WriteValueSafe((byte)perfil.Predefinicao);
            if (personalizado)
            {
                var dados = perfilMolejoBuffer ??= new byte[PerfilMolejo.BytesRede];
                perfil.Escrever(dados, 0);
                w.WriteBytesSafe(dados);
            }
        }

        static void LerMolejo(ref FastBufferReader rd, ref RiderNet rider)
        {
            if (rd.Length - rd.Position < 3) return;
            rd.ReadValueSafe(out byte marcador);
            rd.ReadValueSafe(out byte formato);
            rd.ReadValueSafe(out byte tamanho);
            if (marcador != MarcadorMolejo || formato != FormatoMolejo || rd.Length - rd.Position < tamanho ||
                (tamanho != BytesMolejoPredefinido && tamanho != BytesMolejoPersonalizado)) return;

            var entrada = new MolejoCorporal.Entrada
            {
                acel = LerVetorMolejo(ref rd, AcelMaxRede),
                giro = LerVetorMolejo(ref rd, GiroMaxRede),
                acelAngular = LerVetorMolejo(ref rd, AcelAngularMaxRede)
            };
            rd.ReadValueSafe(out byte grau);
            rd.ReadValueSafe(out sbyte quebrao);
            rd.ReadValueSafe(out byte zerinho);
            rd.ReadValueSafe(out byte impacto);
            rd.ReadValueSafe(out byte id);
            if (id > (byte)PredefinicaoMolejo.Personalizado) return;

            bool personalizado = id == (byte)PredefinicaoMolejo.Personalizado;
            if (personalizado != (tamanho == BytesMolejoPersonalizado)) return;
            PerfilMolejo perfil;
            if (personalizado)
            {
                var dados = perfilMolejoBuffer ??= new byte[PerfilMolejo.BytesRede];
                rd.ReadBytesSafe(ref dados, PerfilMolejo.BytesRede);
                if (!PerfilMolejo.Ler(dados, 0, PerfilMolejo.BytesRede, out perfil, out int lidos) ||
                    lidos != PerfilMolejo.BytesRede || perfil.Predefinicao != PredefinicaoMolejo.Personalizado) return;
            }
            else perfil = PerfilMolejo.ObterPredefinido((PredefinicaoMolejo)id);

            entrada.grau = grau / 255f;
            entrada.quebrao = DesquantizarAssinadoMolejo(quebrao, 1f);
            entrada.zerinho = zerinho / 255f;
            entrada.impacto = impacto * (ImpactoMaxRede / 255f);
            rider.entradaMolejo = entrada;
            rider.perfilMolejo = perfil;
            rider.temMolejo = true;
        }

        static byte QuantizarMolejo(float valor, float limite) =>
            float.IsFinite(valor) ? (byte)Mathf.RoundToInt(Mathf.Clamp01(valor / limite) * 255f) : (byte)0;

        static sbyte QuantizarAssinadoMolejo(float valor, float limite) =>
            float.IsFinite(valor) ? (sbyte)Mathf.RoundToInt(Mathf.Clamp(valor / limite, -1f, 1f) * 127f) : (sbyte)0;

        static float DesquantizarAssinadoMolejo(sbyte valor, float limite) => Mathf.Max(valor, -127) * (limite / 127f);

        static void EscreverVetorMolejo(ref FastBufferWriter w, Vector3 v, float limite)
        {
            w.WriteValueSafe(QuantizarAssinadoMolejo(v.x, limite));
            w.WriteValueSafe(QuantizarAssinadoMolejo(v.y, limite));
            w.WriteValueSafe(QuantizarAssinadoMolejo(v.z, limite));
        }

        static Vector3 LerVetorMolejo(ref FastBufferReader rd, float limite)
        {
            rd.ReadValueSafe(out sbyte x);
            rd.ReadValueSafe(out sbyte y);
            rd.ReadValueSafe(out sbyte z);
            var v = new Vector3(DesquantizarAssinadoMolejo(x, limite), DesquantizarAssinadoMolejo(y, limite),
                DesquantizarAssinadoMolejo(z, limite));
            return Vector3.ClampMagnitude(v, limite);
        }

        bool Connected => nm != null && handlers && (nm.IsServer || nm.IsConnectedClient) &&
                          (State == Status.Host || State == Status.Client);

        void CaptureLocal(out Packet p)
        {
            p = default;
            p.owner = nm.LocalClientId;
            p.pillionOf = localPillionOf;
            p.time = Time.realtimeSinceStartup;
            p.name = PlayerName;
            Color32 c = MotoVisual.CorPintura;
            p.r = c.r; p.g = c.g; p.b = c.b;
            p.headlight = MotoVisual.HeadlightOn;
            p.bike = (byte)KxGame.MotoAtual;
            p.mods = localMoto.mods.Pack();
            p.combustivel=localMoto.Tanque!=null?localMoto.Tanque.litros:-1f;
            localMoto.WriteNet(ref p.moto);
            p.luzes = KxMotoEletronica.Garantir(localMoto).EmpacotarLuzes();
            if (localMoto.exhaust != null) { p.pops = localMoto.exhaust.popCount; p.popK = localMoto.exhaust.lastPop;p.popAthlon=localMoto.exhaust.lastAthlon; p.popPacote = localMoto.exhaust.lastPacote; }
            p.calor = EscapeSistema.Garantir(localMoto).EmpacotarCalor(); p.temEscape = true;
            var rider = Rider.Instance;
            if (rider != null) { p.hasRider = true; rider.WriteNet(ref p.rider); }
        }

        /// <summary>Manda um estado: o cliente manda para quem criou a sala; quem criou manda para todos os outros.</summary>
        void SendState(in Packet p, ulong except)
        {
            var cmm = nm.CustomMessagingManager;
            if (cmm == null) return;
            var w = new FastBufferWriter(CapacidadePacoteEstado, Allocator.Temp, 1024);
            try
            {
                Write(ref w, p);
                if (nm.IsServer)
                {
                    var ids = nm.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        ulong id = ids[i];
                        if (id == NetworkManager.ServerClientId || id == except) continue;
                        cmm.SendNamedMessage(MsgState, id, w, NetworkDelivery.UnreliableSequenced);
                    }
                }
                else cmm.SendNamedMessage(MsgState, NetworkManager.ServerClientId, w, NetworkDelivery.UnreliableSequenced);
            }
            catch (Exception e) { Debug.LogWarning("[KxMotos] Online: falha ao enviar: " + e.Message); }
            finally { w.Dispose(); }
        }

        void SendLeft(ulong gone)
        {
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;
            var w = new FastBufferWriter(16, Allocator.Temp);
            try
            {
                w.WriteValueSafe(gone);
                var ids = nm.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    ulong id = ids[i];
                    if (id == NetworkManager.ServerClientId || id == gone) continue;
                    nm.CustomMessagingManager.SendNamedMessage(MsgLeft, id, w, NetworkDelivery.Reliable);
                }
            }
            catch (Exception) { }
            finally { w.Dispose(); }
        }

        void OnStateMessage(ulong sender, FastBufferReader reader)
        {
            if (nm == null || State == Status.Offline) return;
            Packet p;
            try
            {
                if (Read(ref reader, out p) != 0)
                {
                    if (!versionWarned) { versionWarned = true; Notice?.Invoke("Seu amigo está com outra versão do jogo. Instalem a mesma."); }
                    return;
                }
            }
            catch (Exception) { return; }   // mensagem cortada ou estranha: ignora
            if (!float.IsFinite(p.time)) return;

            if (nm.IsServer)
            {
                p.owner = sender;           // quem manda é quem diz que é
                SendState(p, sender);       // repassa para os outros da sala
            }
            if (p.owner == nm.LocalClientId) return;
            OnPacket(p);
        }

        void OnLeftMessage(ulong sender, FastBufferReader reader)
        {
            if (nm == null || nm.IsServer || sender != NetworkManager.ServerClientId) return;
            try
            {
                reader.ReadValueSafe(out ulong gone);
                string who = RemoveRemote(gone);
                if (who != null) Notice?.Invoke(who + " saiu da sala");
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------ amigos
        class Remote
        {
            public ulong id;
            public string name = "Amigo";
            public MotoController moto;
            public Rider rider;
            public Material paint, headlight;
            public readonly List<Packet> buf = new List<Packet>(48);
            public double offset;
            public bool hasOffset, colorSet, headlightOn = true;
            public bool shown = true;   // visual da moto ligado (fica desligado quando ele está de garupa em outro)
            public int bike;   // moto que o amigo escolheu (a montada aqui)
            public float lastRecv;
            public int lastPops;
            public bool popsSet;
            public byte r, g, b;
            public RectTransform label;
            public Text labelText;
        }

        void OnPacket(in Packet p)
        {
            if (!remotes.TryGetValue(p.owner, out var r))
            {
                if (remotes.Count >= MaxPlayers - 1) return;   // 1 local + até MaxPlayers-1 amigos = MaxPlayers
                r = Spawn(p);
                if (r == null) return;
            }
            else if (p.bike != r.bike) RebuildBike(r, p.bike);   // o amigo trocou de moto
            if (r.moto == null) return;
            float now = Time.realtimeSinceStartup;
            r.lastRecv = now;
            double off = now - p.time;
            if (!r.hasOffset || Math.Abs(off - r.offset) > 1.0)
            {
                // primeiro pacote (ou o celular do amigo ficou em segundo plano): recomeça o relógio
                r.offset = off;
                r.hasOffset = true;
                r.buf.Clear();
            }
            else r.offset += (off - r.offset) * 0.05;   // média: absorve a oscilação da internet

            int n = r.buf.Count;
            if (n > 0 && p.time <= r.buf[n - 1].time) return;   // chegou fora de ordem
            r.buf.Add(p);
            if (r.buf.Count > 40) r.buf.RemoveAt(0);

            string nm2 = CleanName(p.name);
            if (nm2.Length > 0 && nm2 != r.name) r.name = nm2;
        }

        Remote Spawn(in Packet p)
        {
            var game = KxGame.Instance;
            if (game == null) return null;
            var r = new Remote { id = p.owner, bike = p.bike };
            string n = CleanName(p.name);
            r.name = n.Length > 0 ? n : "Amigo";
            try
            {
                r.moto = game.BuildRemoteBike(p.bike, out r.rider, out r.paint, out r.headlight);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return null;
            }
            r.moto.gameObject.name = "MotoAmigo_" + p.owner;
            r.moto.transform.SetPositionAndRotation(p.moto.pos, p.moto.rot);
            CreateLabel(r);
            remotes[p.owner] = r;
            AplicarConfiguracao(p.owner);
            Notice?.Invoke(r.name + " entrou na sala!");
            return r;
        }

        /// <summary>O amigo trocou de moto: monta a nova no lugar da antiga (nome e conexão continuam).</summary>
        void RebuildBike(Remote r, int bike)
        {
            var game = KxGame.Instance;
            if (game == null) return;
            r.bike = bike;
            Vector3 pos = r.moto != null ? r.moto.transform.position : Vector3.zero;
            Quaternion rot = r.moto != null ? r.moto.transform.rotation : Quaternion.identity;
            if (r.rider != null) Destroy(r.rider.gameObject);
            if (r.moto != null) { KxAcabamentoMoto.Liberar(new[] { r.moto.gameObject }); Destroy(r.moto.gameObject); }
            if (r.paint != null) Destroy(r.paint);
            if (r.headlight != null) Destroy(r.headlight);
            r.rider = null; r.moto = null; r.paint = null; r.headlight = null;
            try
            {
                r.moto = game.BuildRemoteBike(bike, out r.rider, out r.paint, out r.headlight);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return;   // sem moto: o amigo sai da lista no próximo quadro
            }
            r.moto.gameObject.name = "MotoAmigo_" + r.id;
            r.moto.transform.SetPositionAndRotation(pos, rot);
            r.colorSet = false;
            r.headlightOn = true;
            r.shown = true;   // moto nova aparece; o ResolvePillion esconde de novo se precisar
            r.popsSet = false;
            aplicadas.Remove(r.id);AplicarConfiguracao(r.id);
            Notice?.Invoke(r.name + " trocou para a " + KxGame.MotoNomes[Mathf.Clamp(bike, 0, KxGame.MotoNomes.Length - 1)]);
        }

        /// <returns>O nome de quem saiu (null se não estava na sala).</returns>
        string RemoveRemote(ulong id)
        {
            if (!remotes.TryGetValue(id, out var r)) return null;
            remotes.Remove(id);
            configuracoes.Remove(id);aplicadas.Remove(id);
            DestroyRemote(r);
            return r.name;
        }

        void DestroyRemote(Remote r)
        {
            if (r.rider != null) Destroy(r.rider.gameObject);   // caído, o corpo fica fora da moto
            if (r.moto != null) { KxAcabamentoMoto.Liberar(new[] { r.moto.gameObject }); Destroy(r.moto.gameObject); }
            if (r.label != null) Destroy(r.label.gameObject);
            if (r.paint != null) Destroy(r.paint);
            if (r.headlight != null) Destroy(r.headlight);
        }

        void ClearRemotes()
        {
            foreach (var r in remotes.Values) DestroyRemote(r);
            remotes.Clear();
            Friends.Clear();
            LimparConfiguracoes();
        }

        // ------------------------------------------------------------------ a cada quadro
        void Update()
        {
            AtualizarConfiguracao();
            if (Connected && localMoto != null)
            {
                sendTimer -= Time.unscaledDeltaTime;
                if (sendTimer <= 0f)
                {
                    sendTimer = Mathf.Max(0f, sendTimer + 1f / SendHz);
                    CaptureLocal(out Packet p);
                    SendState(p, ulong.MaxValue);
                }
            }
            UpdateRemotes();
            UpdatePillion();
            VozAtualizar();
        }

        /// <summary>Alimenta o chat de voz 3D (Vivox) com a posição do jogador (boca) e da câmera (ouvidos).</summary>
        void VozAtualizar()
        {
            var v = KxVoice.Instance;
            if (v == null || !Connected) return;
            if (chaseCam == null) chaseCam = FindAnyObjectByType<ChaseCamera>();
            Vector3 falante = chaseCam != null && chaseCam.moto != null ? chaseCam.moto.transform.position
                            : (localMoto != null ? localMoto.transform.position : Vector3.zero);
            Transform cam = chaseCam != null ? chaseCam.transform : null;
            Vector3 ouvinte = cam != null ? cam.position : falante;
            Vector3 fwd = cam != null ? cam.forward : Vector3.forward;
            Vector3 up = cam != null ? cam.up : Vector3.up;
            v.Atualizar(falante, ouvinte, fwd, up);
        }

        void UpdateRemotes()
        {
            Friends.Clear();
            if (remotes.Count == 0) return;
            float now = Time.realtimeSinceStartup;
            toRemove.Clear();
            foreach (var kv in remotes)
            {
                var r = kv.Value;
                if (r.moto == null) { toRemove.Add(kv.Key); continue; }
                if (now - r.lastRecv > TimeoutSec) { toRemove.Add(kv.Key); continue; }
                if (r.buf.Count == 0) continue;
                Sample(r.buf, (float)(now - r.offset - InterpDelay), out Packet s);
                ApplyRemote(r, s);
                ResolvePillion(r, s.pillionOf);

                bool pillion = r.rider != null && r.rider.IsPillion && r.rider.pillionHost != null;
                bool onFoot = r.rider != null && r.rider.OnFoot && r.rider.Walker != null;
                Transform who = pillion ? r.rider.pillionHost.transform
                              : onFoot ? r.rider.Walker : r.moto.transform;
                Friends.Add(new Friend { id = r.id, name = r.name, pos = who.position, yaw = who.eulerAngles.y });
            }
            foreach (var id in toRemove)
            {
                string who = RemoveRemote(id);
                if (who != null) Notice?.Invoke(who + " desconectou");
            }
        }

        // ------------------------------------------------------------------ garupa (passageiro)
        /// <summary>A cada quadro: senta o amigo r na garupa de quem o pacote dele indicar, e esconde a moto dele.</summary>
        void ResolvePillion(Remote r, ulong pillionOf)
        {
            if (r.rider == null) return;
            MotoController host = null;
            if (pillionOf != NoPillion)
            {
                if (nm != null && pillionOf == nm.LocalClientId) host = localMoto;
                else if (remotes.TryGetValue(pillionOf, out var hr)) host = hr.moto;
            }
            if (host != null) r.rider.SetPillion(host);
            else if (r.rider.IsPillion) r.rider.SetPillion(null);   // desceu, ou o host ainda não existe aqui

            // sem host = moto dele aparece normalmente (some quando ele está de garupa ou guardou a moto na garagem)
            bool want = host == null && (r.moto == null || !r.moto.Guardada);
            if (r.shown != want) { SetBikeShown(r.moto, want); r.shown = want; }
        }

        /// <summary>Jogador local: sobe/desce da garupa (tecla G) e segue o host enquanto estiver de garupa.</summary>
        void UpdatePillion()
        {
            var rider = Rider.Instance;
            if (rider == null || localMoto == null) return;
            if (chaseCam == null) chaseCam = FindAnyObjectByType<ChaseCamera>();
            bool toggle = localMoto.input != null && localMoto.input.ConsumeGarupa();

            if (localPillionOf != NoPillion)
            {
                if (toggle) { HopOffLocal(rider); return; }
                if (remotes.TryGetValue(localPillionOf, out var host) && host.moto != null && !host.moto.Guardada)
                {
                    if (host.moto.Fallen) { HopOffLocal(rider); return; }   // a moto do amigo caiu: a garupa desce (não fica colada na moto tombada)
                    rider.SetPillion(host.moto);
                    if (chaseCam != null) { chaseCam.moto = host.moto; chaseCam.walker = null; }
                }
                else HopOffLocal(rider);   // o host saiu da sala
                return;
            }

            if (!toggle) return;
            if (!rider.OnFoot || rider.Walker == null)
            {
                if (rider.IsPillion) return;
                Notice?.Invoke("Desça da sua moto (F) e vá a pé até a moto de um amigo para subir na garupa.");
                return;
            }
            if (!rider.PodeInteragirAPe) return;
            var target = NearestRemoteBike(rider.Walker.position);
            if (target == null) { Notice?.Invoke("Chegue perto da moto de um amigo para subir na garupa."); return; }
            localPillionOf = target.id;
            rider.SetPillion(target.moto);
            localMoto.SetParked(true);
            SetBikeShown(localMoto, false);
            if (chaseCam != null) { chaseCam.moto = target.moto; chaseCam.walker = null; }
            Notice?.Invoke("Você subiu na garupa de " + target.name + ".");
        }

        void HopOffLocal(Rider rider)
        {
            localPillionOf = NoPillion;
            rider.SetPillion(null);                // desce ao lado da moto do amigo e fica a pé ali
            // a própria moto continua estacionada no descanso, onde ficou (não pode soltar o descanso:
            // sem piloto, o W de andar a pé acelerava a moto vazia)
            SetBikeShown(localMoto, true);
            if (chaseCam != null) chaseCam.moto = localMoto;   // volta a câmera para a moto do jogador
            Notice?.Invoke("Você desceu da garupa.");
        }

        /// <summary>Online: o jogador local está sentado na garupa de um amigo.</summary>
        public bool LocalDeGarupa => localPillionOf != NoPillion;

        /// <summary>Nome do amigo cuja moto está bem perto (dá para subir na garupa), ou null. dist: em metros.</summary>
        public string GarupaPerto(Vector3 from, out float dist)
        {
            dist = float.MaxValue;
            var r = NearestRemoteBike(from);
            if (r == null) return null;
            dist = Flat(r.moto.transform.position - from).magnitude;
            return r.name;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Moto de amigo mais próxima (até PillionRange) para subir atrás.</summary>
        Remote NearestRemoteBike(Vector3 from)
        {
            Remote best = null;
            float bestSq = PillionRange * PillionRange;
            foreach (var kv in remotes)
            {
                var r = kv.Value;
                if (r.moto == null || !r.shown || r.moto.Guardada || r.moto.Fallen || r.moto.SpeedKmh > 12f) continue;
                float sq = Flat(r.moto.transform.position - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = r; }
            }
            return best;
        }

        /// <summary>Liga/desliga só o visual da moto (o som e a posição na rede continuam).</summary>
        static void SetBikeShown(MotoController m, bool shown)
        {
            if (m == null) return;
            m.EsconderVisual(true, !shown);   // só o que estava aparecendo some, e só isso volta depois
        }

        /// <summary>Estado do amigo no instante rt (no relógio dele): entre dois pacotes, ou um pouco além do último.</summary>
        static void Sample(List<Packet> buf, float rt, out Packet s)
        {
            int n = buf.Count;
            if (n == 1 || rt <= buf[0].time)
            {
                s = buf[0];
                if (n == 1) Extrapolate(ref s, rt - s.time);
                return;
            }
            if (rt >= buf[n - 1].time)
            {
                s = buf[n - 1];
                Extrapolate(ref s, rt - s.time);
                if (n > 2) buf.RemoveRange(0, n - 2);
                return;
            }
            int i = 0;
            while (i < n - 2 && buf[i + 1].time <= rt) i++;
            Packet a = buf[i], b = buf[i + 1];
            float t = Mathf.Clamp01((rt - a.time) / Mathf.Max(1e-4f, b.time - a.time));
            s = Lerp(a, b, t);
            if (i > 0) buf.RemoveRange(0, i);
        }

        static void Extrapolate(ref Packet s, float dt)
        {
            if (s.rider.temMolejo && dt > 1f / SendHz)
            {
                float peso = Mathf.Exp(-(dt - 1f / SendHz) / .10f);
                s.rider.entradaMolejo.acel *= peso;
                s.rider.entradaMolejo.giro *= peso;
                s.rider.entradaMolejo.acelAngular *= peso;
                s.rider.entradaMolejo.impacto *= peso;
            }
            dt = Mathf.Clamp(dt, 0f, MaxExtrap);
            if (dt <= 0f) return;
            s.moto.pos += s.moto.vel * dt;
        }

        static Packet Lerp(in Packet a, in Packet b, float t)
        {
            var s = a;   // o que não dá para misturar (estado, botões...) vem do pacote mais antigo
            float d = b.time - a.time;
            if ((b.moto.pos - a.moto.pos).sqrMagnitude > 400f || d > 1f)
            {
                // voltou para a rua / teleportou: não atravessa a cidade
                return t < 0.5f ? a : b;
            }
            // posição: curva suave usando a velocidade dos dois pacotes (Hermite)
            float t2 = t * t, t3 = t2 * t;
            Vector3 m0 = a.moto.vel * d, m1 = b.moto.vel * d;
            s.moto.pos = (2f * t3 - 3f * t2 + 1f) * a.moto.pos + (t3 - 2f * t2 + t) * m0 +
                         (-2f * t3 + 3f * t2) * b.moto.pos + (t3 - t2) * m1;
            s.moto.rot = Quaternion.Slerp(a.moto.rot, b.moto.rot, t);
            s.moto.vel = Vector3.Lerp(a.moto.vel, b.moto.vel, t);
            s.moto.lean = Mathf.Lerp(a.moto.lean, b.moto.lean, t);
            s.moto.wheelie = Mathf.Lerp(a.moto.wheelie, b.moto.wheelie, t);
            s.moto.speed = Mathf.Lerp(a.moto.speed, b.moto.speed, t);
            s.moto.steer = Mathf.Lerp(a.moto.steer, b.moto.steer, t);
            s.moto.rpm = Mathf.Lerp(a.moto.rpm, b.moto.rpm, t);
            s.moto.throttle = Mathf.Lerp(a.moto.throttle, b.moto.throttle, t);
            s.moto.fallLean = Mathf.Lerp(a.moto.fallLean, b.moto.fallLean, t);
            s.moto.gastoRabeta = Mathf.Lerp(a.moto.gastoRabeta,b.moto.gastoRabeta,t);
            s.moto.suspensao = Mathf.Lerp(a.moto.suspensao,b.moto.suspensao,t);
            s.moto.arfagem = Mathf.Lerp(a.moto.arfagem,b.moto.arfagem,t);
            if (a.moto.temErgonomia && b.moto.temErgonomia)
            {
                s.moto.frente = Mathf.Lerp(a.moto.frente, b.moto.frente, t);
                s.moto.traseiro = Mathf.Lerp(a.moto.traseiro, b.moto.traseiro, t);
                s.moto.embreagem = Mathf.Lerp(a.moto.embreagem, b.moto.embreagem, t);
                s.moto.apoioCorpo = Mathf.Lerp(a.moto.apoioCorpo, b.moto.apoioCorpo, t);
                s.moto.estercoVisual = Mathf.Lerp(a.moto.estercoVisual, b.moto.estercoVisual, t);
                s.moto.velocidadeArfagem = Mathf.Lerp(a.moto.velocidadeArfagem, b.moto.velocidadeArfagem, t);
            }
            if (a.hasRider && b.hasRider)
            {
                s.rider.walkPos = Vector3.Lerp(a.rider.walkPos, b.rider.walkPos, t);
                s.rider.walkYaw = Mathf.LerpAngle(a.rider.walkYaw, b.rider.walkYaw, t);
                s.rider.animSpeed = Mathf.Lerp(a.rider.animSpeed, b.rider.animSpeed, t);
                s.rider.moveAngle = Mathf.LerpAngle(a.rider.moveAngle, b.rider.moveAngle, t);
                s.rider.footDrag = Mathf.Lerp(a.rider.footDrag, b.rider.footDrag, t);
                if (a.rider.temMolejo && b.rider.temMolejo && a.rider.state == b.rider.state && a.pillionOf == b.pillionOf)
                    s.rider.entradaMolejo = InterpolarMolejo(a.rider.entradaMolejo, b.rider.entradaMolejo, t);
                if (a.rider.state == b.rider.state && a.rider.FootCode == b.rider.FootCode)
                {
                    bool re = (a.rider.flags & b.rider.flags & 8) != 0;
                    bool ciclo = a.rider.FootCode == RiderNet.GroundGaitCode || (a.rider.FootCode == 0 && re);
                    s.rider.phase = ciclo
                        ? Mathf.Repeat(a.rider.phase + Mathf.DeltaAngle(a.rider.phase * 360f, b.rider.phase * 360f) * (t / 360f), 1f)
                        : Mathf.Lerp(a.rider.phase, b.rider.phase, t);
                }
            }
            return s;
        }

        static MolejoCorporal.Entrada InterpolarMolejo(in MolejoCorporal.Entrada a, in MolejoCorporal.Entrada b, float t) => new()
        {
            acel = Vector3.Lerp(a.acel, b.acel, t),
            giro = Vector3.Lerp(a.giro, b.giro, t),
            acelAngular = Vector3.Lerp(a.acelAngular, b.acelAngular, t),
            grau = Mathf.Lerp(a.grau, b.grau, t),
            quebrao = Mathf.Lerp(a.quebrao, b.quebrao, t),
            zerinho = Mathf.Lerp(a.zerinho, b.zerinho, t),
            impacto = Mathf.Lerp(a.impacto, b.impacto, t)
        };

        void ApplyRemote(Remote r, in Packet s)
        {
            r.moto.transform.SetPositionAndRotation(s.moto.pos, s.moto.rot);
            r.moto.ReadNet(s.moto);
            if(s.combustivel>=0f)r.moto.ReceberCombustivel(s.combustivel);
            if (r.rider != null && s.hasRider) r.rider.ReadNet(s.rider);
            // peças da oficina do amigo: remap/turbo (som), props and bangs e Athlon (pipocos)
            if (r.moto.mods.Pack() != s.mods) r.moto.AplicarMods(MotoMods.Unpack(s.mods));

            // estalos do escapamento do amigo (com o som)
            if (!r.popsSet) { r.lastPops = s.pops; r.popsSet = true; }
            else if (s.pops != r.lastPops)
            {
                int k = Mathf.Clamp(s.pops - r.lastPops, 0, 3);
                // um evento por quadro de rede: a contagem perdida não vira rajada atrasada
                if (s.temEscape && k > 0) r.moto.exhaust?.Disparar(EventoEscape.Ler(s.popPacote, s.popK));
                else for (int i = 0; i < k; i++) r.moto.exhaust?.Pop(s.popK,s.popAthlon);
                r.lastPops = s.pops;
            }

            if (s.temEscape) EscapeSistema.Garantir(r.moto).ReceberCalor(s.calor);

            // cor da moto e farol do amigo
            if (r.paint != null && (!r.colorSet || r.r != s.r || r.g != s.g || r.b != s.b))
            {
                r.r = s.r; r.g = s.g; r.b = s.b; r.colorSet = true;
                r.paint.SetColor("_BaseColor", new Color32(s.r, s.g, s.b, 255));
            }
            KxMotoEletronica.Garantir(r.moto)?.ReceberLuzes(s.temLuzes ? s.luzes : (byte)(s.headlight ? 16 : 0), Time.realtimeSinceStartup - r.lastRecv < 2f);
            if (r.headlight != null && r.headlightOn != s.headlight)
            {
                r.headlightOn = s.headlight;
                MotoVisual.SetHeadlight(r.headlight, s.headlight);
            }
        }

        // ------------------------------------------------------------------ nome em cima do amigo
        void BuildLabelCanvas()
        {
            var go = new GameObject("NomesDosAmigos");
            go.transform.SetParent(transform, false);
            labelCanvas = go.AddComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            labelCanvas.sortingOrder = -10;   // por baixo do HUD e dos menus
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            labelFont = Resources.Load<Font>("Fonts/Rajdhani-Bold");
            if (labelFont == null) labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.AddComponent<KxOnlineLabels>().online = this;
        }

        void CreateLabel(Remote r)
        {
            var go = new GameObject("Nome_" + r.name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(labelCanvas.transform, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(420f, 70f);
            var t = go.AddComponent<Text>();
            t.font = labelFont;
            t.fontSize = 34;
            t.alignment = TextAnchor.LowerCenter;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.75f);
            ol.effectDistance = new Vector2(2f, -2f);
            r.label = rt;
            r.labelText = t;
        }

        /// <summary>Chamado depois da câmera se mover (ordem de execução alta), para o nome não tremer.</summary>
        internal void UpdateLabels()
        {
            if (remotes.Count == 0) return;
            var cam = Camera.main;
            float scale = labelCanvas != null ? Mathf.Max(0.01f, labelCanvas.scaleFactor) : 1f;
            foreach (var r in remotes.Values)
            {
                if (r.label == null || r.moto == null) continue;
                Vector3 top = r.rider != null && r.rider.Head != null
                    ? r.rider.Head.position + Vector3.up * 0.42f
                    : r.moto.transform.position + Vector3.up * 2f;
                bool show = cam != null;
                Vector3 sp = Vector3.zero;
                float dist = 0f;
                if (show)
                {
                    sp = cam.WorldToScreenPoint(top);
                    dist = Vector3.Distance(cam.transform.position, top);
                    show = sp.z > 0.3f && dist < 800f;
                }
                if (r.label.gameObject.activeSelf != show) r.label.gameObject.SetActive(show);
                if (!show) continue;
                r.label.anchoredPosition = new Vector2(sp.x, sp.y) / scale;
                float k = Mathf.Clamp(1.15f - dist / 160f, 0.6f, 1.1f);
                r.label.localScale = new Vector3(k, k, 1f);
                string txt = dist > 25f ? r.name + "\n<size=24><color=#ffffffaa>" + Mathf.RoundToInt(dist) + " m</color></size>" : r.name;
                if (r.labelText.text != txt) r.labelText.text = txt;
            }
        }
    }

    /// <summary>Atualiza os nomes dos amigos depois da câmera (ela anda no LateUpdate).</summary>
    [DefaultExecutionOrder(1000)]
    public class KxOnlineLabels : MonoBehaviour
    {
        public KxOnline online;
        void LateUpdate() { if (online != null) online.UpdateLabels(); }
    }
}
