using UnityEngine;
using UnityEngine.InputSystem;
#if KXMOTOS_VIVOX
using System;
using System.Linq;
using System.Threading.Tasks;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Vivox;
#endif

namespace KxMotos
{
    /// <summary>
    /// Chat de voz por PROXIMIDADE (Vivox). Entra num canal posicional 3D da sala: quanto mais longe o amigo
    /// está no mundo, mais baixo ele soa; muito longe, some. A voz acompanha a posição do personagem (pilotando
    /// ou de garupa). Tem microfone aberto e push-to-talk, escolha de microfone, volume e mudo geral.
    ///
    /// IMPORTANTE: este arquivo fica INERTE (não faz nada, mas compila) até o pacote Vivox estar instalado e o
    /// símbolo de compilação KXMOTOS_VIVOX definido em Project Settings > Player > Scripting Define Symbols.
    /// Assim o jogo compila sem o pacote; a voz só "acende" quando tudo estiver pronto (sem travar o build).
    ///
    /// O KxOnline liga (Iniciar) ao criar/entrar na sala, chama Atualizar a cada quadro com a posição do
    /// jogador e da câmera, e desliga (Parar) ao sair. As opções ficam salvas no aparelho (PlayerPrefs).
    /// </summary>
    public class KxVoice : MonoBehaviour
    {
        public static KxVoice Instance { get; private set; }

        // ---- opções (salvas no aparelho) ----
        public static bool VozLigada
        {
            get => PlayerPrefs.GetInt("kxVozOn", 1) == 1;
            set { PlayerPrefs.SetInt("kxVozOn", value ? 1 : 0); Instance?.AplicarTransmissao(true); }
        }
        public static bool PushToTalk
        {
            get => PlayerPrefs.GetInt("kxVozPtt", 0) == 1;
            set { PlayerPrefs.SetInt("kxVozPtt", value ? 1 : 0); Instance?.AplicarTransmissao(true); }
        }
        /// <summary>Volume do microfone (-50 a 50; 0 = normal).</summary>
        public static int VolumeEntrada
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("kxVozVolIn", 0), -50, 50);
            set { PlayerPrefs.SetInt("kxVozVolIn", Mathf.Clamp(value, -50, 50)); Instance?.AplicarVolume(); }
        }
        /// <summary>Silenciar todos os outros jogadores.</summary>
        public static bool SilenciarOutros
        {
            get => PlayerPrefs.GetInt("kxVozMuteOut", 0) == 1;
            set { PlayerPrefs.SetInt("kxVozMuteOut", value ? 1 : 0); Instance?.AplicarVolume(); }
        }
        /// <summary>Tecla de falar no PC (push-to-talk). Padrão B (não conflita com os controles atuais).</summary>
        public static Key TeclaFalar
        {
            get => (Key)PlayerPrefs.GetInt("kxVozTecla", (int)Key.B);
            set => PlayerPrefs.SetInt("kxVozTecla", (int)value);
        }

        /// <summary>Verdadeiro só quando o pacote Vivox está compilado (símbolo KXMOTOS_VIVOX ligado).</summary>
        public static bool Suportado =>
#if KXMOTOS_VIVOX
            true;
#else
            false;
#endif

        public static void Criar()
        {
            if (Instance != null) return;
            var go = new GameObject("KxVoice");
            go.AddComponent<KxVoice>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ================================================================= Vivox real
#if KXMOTOS_VIVOX
        string canal;               // canal posicional atual (código da sala)
        bool conectado, entrando;
        bool transmitindo = true;   // estado atual da transmissão (evita chamadas repetidas)
        float proxPos;              // relógio: a posição 3D atualiza ~3x/s (recomendado 2-4x/s)

        public async void Iniciar(string sala, string nome)
        {
            if (entrando || conectado || string.IsNullOrEmpty(sala)) return;
            entrando = true;
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();

                await VivoxService.Instance.InitializeAsync();
                await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = string.IsNullOrEmpty(nome) ? "Piloto" : nome });

                canal = "kxvoz_" + sala;
                // audível até 32 m, voz cheia até 1 m, queda inversa pela distância (atenuação por proximidade)
                var props = new Channel3DProperties(32, 1, 1.0f, AudioFadeModel.InverseByDistance);
                await VivoxService.Instance.JoinPositionalChannelAsync(canal, ChatCapability.AudioOnly, props);

                conectado = true;
                AplicarVolume();
                AplicarTransmissao(true);
            }
            catch (Exception e)
            {
                // Vivox não habilitado no dashboard, sem internet, sem permissão de microfone... o jogo segue sem voz.
                Debug.LogWarning("[KxMotos] Voz indisponível: " + e.Message);
                conectado = false;
            }
            finally { entrando = false; }
        }

        public async void Parar()
        {
            canal = null;
            if (!conectado && !entrando) return;
            conectado = false;
            try
            {
                await VivoxService.Instance.LeaveAllChannelsAsync();
                if (VivoxService.Instance.IsLoggedIn) await VivoxService.Instance.LogoutAsync();
            }
            catch (Exception) { }
        }

        /// <summary>Chamada a cada quadro pelo KxOnline: posição da boca (falante) e dos ouvidos (câmera).</summary>
        public void Atualizar(Vector3 falantePos, Vector3 ouvintePos, Vector3 ouvinteFwd, Vector3 ouvinteUp)
        {
            if (!conectado || canal == null) return;

            // push-to-talk no PC: só transmite com a tecla pressionada; microfone aberto: sempre.
            if (VozLigada)
            {
                bool querTransmitir = !PushToTalk;
                if (PushToTalk)
                {
                    var kb = Keyboard.current;
                    querTransmitir = kb != null && kb[TeclaFalar].isPressed;
                }
                SetTransmissao(querTransmitir);
            }
            else SetTransmissao(false);

            // posição 3D: 2-4x por segundo é o recomendado pela Vivox
            proxPos -= Time.unscaledDeltaTime;
            if (proxPos <= 0f)
            {
                proxPos = 0.3f;
                try { VivoxService.Instance.Set3DPosition(falantePos, ouvintePos, ouvinteFwd, ouvinteUp, canal); }
                catch (Exception) { }
            }
        }

        void SetTransmissao(bool on)
        {
            if (on == transmitindo) return;
            transmitindo = on;
            _ = AplicarTransmissaoAsync(on);
        }

        public void AplicarTransmissao(bool forcar)
        {
            if (!conectado) return;
            if (forcar) transmitindo = !transmitindo;   // força o próximo SetTransmissao a reenviar
        }

        async Task AplicarTransmissaoAsync(bool on)
        {
            if (canal == null) return;
            try { await VivoxService.Instance.SetChannelTransmissionModeAsync(on ? TransmissionMode.All : TransmissionMode.None, canal); }
            catch (Exception) { }
        }

        public void AplicarVolume()
        {
            if (!conectado) return;
            try
            {
                VivoxService.Instance.SetInputDeviceVolume(VolumeEntrada);
                float v = KxSomMix.Volume(KxSomMix.Canal.Voz);   // volume do chat de voz (menu SOM)
                VivoxService.Instance.SetOutputDeviceVolume(SilenciarOutros || v <= 0f ? -50 : Mathf.Clamp(Mathf.RoundToInt(20f * Mathf.Log10(v)), -50, 0));   // -50 = mudo geral
            }
            catch (Exception) { }
        }

        /// <summary>Nomes dos microfones disponíveis (para o menu de opções do PC).</summary>
        public string[] Microfones()
        {
            try { return VivoxService.Instance.AvailableInputDevices.Select(d => d.DeviceName).ToArray(); }
            catch (Exception) { return new string[0]; }
        }

        public async void EscolherMicrofone(int i)
        {
            try
            {
                var devs = VivoxService.Instance.AvailableInputDevices;
                if (i >= 0 && i < devs.Count) await VivoxService.Instance.SetActiveInputDeviceAsync(devs[i]);
            }
            catch (Exception) { }
        }
#else
        // ---- stub: sem o pacote Vivox, tudo é no-op e o jogo compila/roda normalmente ----
        public void Iniciar(string sala, string nome) { }
        public void Parar() { }
        public void Atualizar(Vector3 falantePos, Vector3 ouvintePos, Vector3 ouvinteFwd, Vector3 ouvinteUp) { }
        public void AplicarTransmissao(bool forcar) { }
        public void AplicarVolume() { }
        public string[] Microfones() => new string[0];
        public void EscolherMicrofone(int i) { }
#endif
    }
}
