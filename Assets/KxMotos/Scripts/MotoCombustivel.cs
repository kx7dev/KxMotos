using System;
using UnityEngine;

namespace KxMotos
{
    /// <summary>Litros, vazão em L/h e limites. Parâmetros de simulação; não são telemetria de fábrica.</summary>
    [Serializable]
    public sealed class TanqueMoto
    {
        public float capacidade, litros;
        public float Fracao => capacidade > 0f ? Mathf.Clamp01(litros / capacidade) : 0f;
        public bool Vazio => litros <= 0.00001f;
        public TanqueMoto(float capacidade, float litros)
        {
            this.capacidade = Mathf.Max(0.1f, Finito(capacidade));
            this.litros = Mathf.Clamp(Finito(litros), 0f, this.capacidade);
        }
        static float Finito(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
        public float Consumir(float litrosHora, float segundos)
        {
            float antes = litros;
            litros = Mathf.Max(0f, litros - Mathf.Max(0f, Finito(litrosHora)) * Mathf.Max(0f, Finito(segundos)) / 3600f);
            return antes - litros;
        }
        public float Abastecer(float quantidade)
        {
            float antes = litros;
            litros = Mathf.Min(capacidade, litros + Mathf.Max(0f, Finito(quantidade)));
            return litros - antes;
        }
        public static float Capacidade(int moto)
        {
            float[] valores = { 17.3f, 14f, 8f, 17.7f, 14.1f, 16.5f, 16f, 18.8f, 16f, 14f };
            return valores[Mathf.Clamp(moto, 0, valores.Length - 1)];
        }
        public static float Vazao(float potenciaKw, float rpmNormalizado, float carga, float misturaAfr, float lenta, bool corte)
        {
            if (corte) return 0f;
            // Consumo específico de referência 0,31 kg/kWh, gasolina 0,745 kg/L.
            float trabalho = Mathf.Max(0f, potenciaKw) * Mathf.Clamp01(carga) * 0.31f / 0.745f;
            float atrito = Mathf.Max(0f, lenta) * Mathf.Lerp(1f, 2.2f, Mathf.Clamp01(rpmNormalizado));
            return (trabalho + atrito) * (13.2f / Mathf.Clamp(misturaAfr, 11.5f, 15f));
        }
    }

    public partial class MotoController
    {
        public TanqueMoto Tanque { get; private set; }
        public float ConsumoLitrosHora { get; private set; }
        public bool Abastecendo { get; private set; }
        int combustivelTipo = -1;
        float salvarCombustivelEm, abastecerRestante;
        Locais.Local bombaAtual;
        public string EstadoAbastecimento { get; private set; }
        public float AbastecidoAgora { get; private set; }

        public void ConfigurarCombustivel(int tipo)
        {
            SalvarCombustivel();
            combustivelTipo = tipo;
            float capacidade = TanqueMoto.Capacidade(tipo);
            Tanque = new TanqueMoto(capacidade, remote?capacidade:PlayerPrefs.GetFloat("kx_combustivel_" + tipo, capacidade));
            Abastecendo = false; bombaAtual = null; ConsumoLitrosHora = 0f;
            if (GetComponent<CombustivelPersistencia>() == null) gameObject.AddComponent<CombustivelPersistencia>();
            if (Tanque.Vazio) engineOn = false;
        }
        public void ReceberCombustivel(float litros)
        {
            if(!remote||Tanque==null||float.IsNaN(litros)||float.IsInfinity(litros))return;
            Tanque.litros=Mathf.Clamp(litros,0,Tanque.capacidade);
        }
        public void SalvarCombustivel()
        {
            if (remote || Tanque == null || combustivelTipo < 0) return;
            PlayerPrefs.SetFloat("kx_combustivel_" + combustivelTipo, Tanque.litros);
            PlayerPrefs.Save();
        }
        void PassoCombustivel(float dt)
        {
            if (remote || Tanque == null) return;
            if (Tanque.Vazio || Abastecendo) { engineOn = false; throttle = 0f; }
            ConsumoLitrosHora = 0f;
            if (engineOn && !Guardada && !Abastecendo)
            {
                float fr = rpm / Mathf.Max(1000f, redline);
                float kw = Mathf.Max(0f, Torque(rpm) * rpm / 9549.3f);
                float carga = Mathf.Clamp01(throttle) * ((neutral || clutch > 0.85f) ? 0.18f : 0.8f);
                float lenta = combustivelTipo == 1 || combustivelTipo == 2 ? 0.25f : combustivelTipo == MotoCG160.Tipo ? 0.20f : 0.55f;
                bool corte = limiterCut || (throttle < 0.025f && rpm > idleRpm * 2f && !neutral && clutch < 0.1f);
                ConsumoLitrosHora = TanqueMoto.Vazao(kw, fr, carga, RemapAjuste.Afr(ajusteRemap, fr, throttle), lenta, corte);
                Tanque.Consumir(ConsumoLitrosHora, dt);
                if (Tanque.Vazio) { engineOn = false; throttle = 0f; SalvarCombustivel(); }
            }
            salvarCombustivelEm += dt;
            if (salvarCombustivelEm >= 15f) { salvarCombustivelEm = 0f; SalvarCombustivel(); }
        }
        public void DesligarMotor()
        {
            engineOn = false; throttle = 0f; boost = 0f;
            AtualizarEstadoAudio();
        }
        public bool LigarMotor()
        {
            if (Abastecendo || fallen || Guardada || (Tanque != null && Tanque.Vazio)) return false;
            engineOn = true; rpm = Mathf.Max(250f, rpm);AtualizarEstadoAudio();return true;
        }
        public string PodeAbastecer(Locais.Local bomba)
        {
            if (Tanque == null) return "Tanque indisponível.";
            if (bomba == null || bomba.tipo != Locais.Tipo.Posto) return "Procure uma bomba de combustível.";
            if (remote || Guardada || fallen) return "Traga a sua moto de pé até a bomba.";
            if (Locais.Distancia(bomba, transform.position) > 3.6f || Mathf.Abs(transform.position.y - bomba.centro.y) > 3f)
                return "Aproxime a moto desta bomba.";
            if (SpeedKmh > 1f) return "Pare a moto para abastecer.";
            if (Tanque.litros >= Tanque.capacidade - 0.001f) return "O tanque já está cheio.";
            return null;
        }
        public string ComecarAbastecimento(Locais.Local bomba, float litros)
        {
            string erro = PodeAbastecer(bomba);
            if (erro != null) return erro;
            DesligarMotor(); bombaAtual = bomba;
            abastecerRestante = Mathf.Clamp(litros, 0f, Tanque.capacidade - Tanque.litros);
            if (abastecerRestante <= 0f) return "Escolha a quantidade para abastecer.";
            AbastecidoAgora = 0f; Abastecendo = true; EstadoAbastecimento = "Abastecendo"; return null;
        }
        public void AvancarAbastecimento(float dt)
        {
            if (!Abastecendo) return;
            string erro = PodeAbastecer(bombaAtual);
            if (erro != null && Tanque.litros < Tanque.capacidade - 0.001f)
            { PararAbastecimento(erro); return; }
            if (engineOn) { PararAbastecimento("Motor ligado: abastecimento interrompido."); return; }
            float entrou = Tanque.Abastecer(Mathf.Min(abastecerRestante, Mathf.Max(0f, dt) * 0.7f));
            abastecerRestante -= entrou; AbastecidoAgora += entrou;
            if (abastecerRestante <= 0.0001f || Tanque.litros >= Tanque.capacidade - 0.0001f)
                PararAbastecimento("Abastecimento concluído");
        }
        public void PararAbastecimento(string estado = "Abastecimento interrompido")
        {
            if (!Abastecendo) return;
            Abastecendo = false; bombaAtual = null; EstadoAbastecimento = estado; SalvarCombustivel();
        }
    }

    public sealed class CombustivelPersistencia : MonoBehaviour
    {
        MotoController moto;
        void Awake() { moto = GetComponent<MotoController>(); }
        void OnApplicationPause(bool p) { if (p) moto?.SalvarCombustivel(); }
        void OnApplicationFocus(bool foco) { if (!foco) moto?.SalvarCombustivel(); }
        void OnDestroy() { moto?.SalvarCombustivel(); }
    }
}
