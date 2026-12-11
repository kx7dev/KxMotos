using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Sinais da física que o painel OLED mostra (KxPainelOLED) e os ganchos dos modos de pilotagem (KxMotoEletronica).
    /// Nada aqui inventa valor: é o estado que a própria física da moto já calcula.
    /// </summary>
    public partial class MotoController
    {
        // ---------------- modos de pilotagem (KxMotoEletronica): 1 = comportamento original da moto
        /// <summary>Fração do torque liberada pelo mapa do modo (RAIN ~0,7).</summary>
        [System.NonSerialized] public float ModoPotencia = 1f;
        /// <summary>Velocidade de abertura do acelerador (mapa de resposta do modo).</summary>
        [System.NonSerialized] public float ModoResposta = 1f;
        /// <summary>Controle de tração: fração da aderência do pneu traseiro que a eletrônica deixa usar (nível alto = corta antes).</summary>
        [System.NonSerialized] public float TcFator = 1f;

        float razaoTracao;

        /// <summary>A injeção está cortando no limitador de giro agora.</summary>
        public bool CorteInjecao => limiterCut;

        /// <summary>
        /// Força pedida ao pneu traseiro ÷ o que ele aguenta (com o limite do controle de tração). Acima de ~0,95 o
        /// controle de tração está segurando a moto (a força é cortada no limite em DriveForce).
        /// </summary>
        public float RazaoTracao => engineOn && grounded && !fallen ? razaoTracao : 0f;

        /// <summary>
        /// ABS / anti-levantamento atuando: o piloto pede mais freio dianteiro do que o pneu (ou a transferência de carga)
        /// permite e a eletrônica alivia — mesmo cálculo de FreioEfetivo.
        /// </summary>
        public bool AbsAtuando => (fisica == null || fisica.Abs) && grounded && !fallen && wheelie < 2f && SpeedKmh > 5f && brake > .08f &&
                                  freioFrenteEfetivo < brake * frontBrakeG * G * .97f;

        void RegistrarTracao(float pedida, float limite) => razaoTracao = limite > 1f ? pedida / limite : 0f;
    }
}
