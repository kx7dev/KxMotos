using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Computador de bordo com os botões SEL e SET da CG 160 Fan 2025, como no manual do proprietário (D2203-MAN-1332, p. 29 a 36):
    ///  • SEL troca o mostrador 1: relógio (12 horas) → consumo atual → consumo médio [AVG];
    ///  • SET troca o mostrador 2: hodômetro TOTAL → TRIP A → TRIP B; segurado numa TRIP, zera a TRIP e o consumo médio dela;
    ///  • SEL + SET segurados abrem o ajuste: hora → minuto → brilho (5 níveis); 30 s sem apertar nada cancela;
    ///  • consumo atual só acima de 6 km/h; acima de 99,9 km/L mostra 99,9; AVG é o da TRIP mostrada (com TOTAL, o da A).
    /// Os litros são os que o tanque da moto realmente perdeu (MotoController.ConsumoLitrosHora). Tudo fica salvo no aparelho.
    /// PC: I = SEL, O = SET. Celular: os dois botões aparecem no velocímetro no lugar do MODO (a CG não tem modos de pilotagem).
    /// </summary>
    [DefaultExecutionOrder(905)]
    public sealed class KxComputadorBordo : MonoBehaviour
    {
        [Serializable] sealed class Arquivo { public int versao = 1, m1, m2, brilho = 5; public float ajusteRelogio; public double a, b, litrosA, litrosB; }
        public static bool Tem(int tipo) => tipo == MotoCG160.Tipo;

        MotoController moto; Arquivo d = new Arquivo(); int tipo = -1; float salvarEm;
        /// <summary>0 relógio · 1 consumo atual · 2 consumo médio.</summary>
        public int Mostrador1 => d.m1;
        /// <summary>0 total · 1 TRIP A · 2 TRIP B.</summary>
        public int Mostrador2 => d.m2;
        public double TripA => d.a;
        public double TripB => d.b;
        /// <summary>km/L; -1 = sem dado (o painel mostra "--.-").</summary>
        public float Instantaneo { get; private set; } = -1f;
        public float Medio { get { double km = d.m2 == 2 ? d.b : d.a, l = d.m2 == 2 ? d.litrosB : d.litrosA; return km < .1 || l < 1e-4 ? -1f : Mathf.Min(99.9f, (float)(km / l)); } }
        /// <summary>0 normal · 1 ajustando a hora · 2 o minuto · 3 o brilho.</summary>
        public int Ajuste { get; private set; }
        public int Brilho => Ajuste == 3 ? brilhoNovo : d.brilho;
        /// <summary>Segundos desde que uma TRIP foi zerada (o painel mostra a confirmação por um instante).</summary>
        public float DesdeZerar { get; private set; } = 99f;
        public float RelogioMinutos => Mathf.Repeat(KxCicloDia.Hora * 60f + (Ajuste == 1 || Ajuste == 2 ? relogioNovo : d.ajusteRelogio), 1440f);

        float relogioNovo, semApertar, kmInst, litInst, atualizaInst; int brilhoNovo = 5;
        float tSel, tSet, tAmbos, repete; bool selAntes, setAntes, usado, foiSegurado;
        /// <summary>Botões da tela do celular, enquanto segurados.</summary>
        public static bool SelTela, SetTela;

        static string Chave(int t) => "kx_bordo_" + t;
        public static KxComputadorBordo Garantir(MotoController m)
        {
            var c = m.GetComponent<KxComputadorBordo>();
            if (!Tem(m.tipoModelo)) { if (c != null) { c.Salvar(); Destroy(c); } return null; }
            return c != null ? c : m.gameObject.AddComponent<KxComputadorBordo>();
        }
        void Awake() { moto = GetComponent<MotoController>(); Carregar(); }
        bool Local => moto != null && !moto.remote && KxGame.Instance != null && KxGame.Instance.LocalMoto == moto;
        void Carregar()
        {
            tipo = moto.tipoModelo; d = new Arquivo(); if (moto.remote) return;
            try { var x = JsonUtility.FromJson<Arquivo>(PlayerPrefs.GetString(Chave(tipo), "")); if (x != null && x.versao == 1) d = x; } catch (ArgumentException) { }
            d.m1 = Mathf.Clamp(d.m1, 0, 2); d.m2 = Mathf.Clamp(d.m2, 0, 2); d.brilho = Mathf.Clamp(d.brilho, 1, 5);
            if (!(d.a >= 0)) d.a = 0; if (!(d.b >= 0)) d.b = 0; if (!(d.litrosA >= 0)) d.litrosA = 0; if (!(d.litrosB >= 0)) d.litrosB = 0;
        }
        public void Salvar() { salvarEm = 0f; if (moto == null || moto.remote || tipo < 0) return; PlayerPrefs.SetString(Chave(tipo), JsonUtility.ToJson(d)); }
        void OnDisable() => Salvar();
        void OnApplicationPause(bool p) { if (p) Salvar(); }
        void OnApplicationQuit() => Salvar();

        void Update()
        {
            float dt = Time.deltaTime; bool ligado = moto.EngineOn; DesdeZerar = Mathf.Min(99f, DesdeZerar + dt);
            double km = moto.Grounded && !moto.Crashed ? moto.SpeedKmh * dt / 3600.0 : 0, litros = ligado ? moto.ConsumoLitrosHora * dt / 3600.0 : 0;
            Rodar(km, litros);
            // consumo atual: média do último meio segundo, atualizada duas vezes por segundo
            kmInst += (float)km; litInst += (float)litros; atualizaInst += dt;
            if (atualizaInst >= .5f)
            {
                float v = moto.SpeedKmh, agora = v < 6f || !ligado ? -1f : litInst < 1e-7f ? 99.9f : Mathf.Min(99.9f, kmInst / litInst);
                Instantaneo = agora < 0f || Instantaneo < 0f ? agora : Mathf.Lerp(Instantaneo, agora, .45f);
                kmInst = litInst = atualizaInst = 0f;
            }
            if ((salvarEm += dt) > 10f) Salvar();
            if (Local) Botoes(dt, ligado);
        }
        /// <summary>Soma distância e combustível às duas TRIPs (volta a zero em 10.000 km, como no mostrador de cinco casas).</summary>
        public void Rodar(double km, double litros) { d.a = (d.a + km) % 10000.0; d.b = (d.b + km) % 10000.0; d.litrosA += litros; d.litrosB += litros; }

        void Botoes(float dt, bool ligado)
        {
            var kb = Keyboard.current; bool livre = !Hud.UiBloqueia && ligado;
            bool sel = livre && (SelTela || kb != null && kb.iKey.isPressed), set = livre && (SetTela || kb != null && kb.oKey.isPressed);
            Passo(sel, set, dt);
            if (!ligado && Ajuste != 0) Ajuste = 0;
        }

        /// <summary>Estado dos dois botões neste quadro. Público para as ferramentas de teste.</summary>
        public void Passo(bool sel, bool set, float dt)
        {
            if (sel || set) semApertar = 0f; else semApertar += dt;
            if (Ajuste != 0 && semApertar > 30f) { Ajuste = 0; return; }
            if (sel && set) { tAmbos += dt; if (tAmbos > 1.5f && !usado && Ajuste == 0) { usado = true; Ajuste = 1; relogioNovo = d.ajusteRelogio; brilhoNovo = d.brilho; } }
            else tAmbos = 0f;
            if (sel) tSel += dt; if (set) tSet += dt;
            if (Ajuste != 0)
            {
                // hora e minuto: cada aperto de SEL avança um; segurado, avança rápido. SET confirma e passa adiante
                if (sel && !set && !usado && tSel > .6f && (repete -= dt) <= 0f) { Avancar(); repete = .11f; foiSegurado = true; }
                if (!sel && selAntes) { if (!usado && !foiSegurado) Avancar(); foiSegurado = false; }
                if (!set && setAntes && !usado)
                {
                    if (Ajuste == 2) d.ajusteRelogio = relogioNovo;
                    if (Ajuste == 3) d.brilho = brilhoNovo;
                    Ajuste = Ajuste == 3 ? 0 : Ajuste + 1; if (Ajuste == 0) Salvar();
                }
            }
            else
            {
                if (!sel && selAntes && !usado && !set) d.m1 = (d.m1 + 1) % 3;
                if (set && !sel && !usado && d.m2 > 0 && tSet > 1.2f)
                {
                    usado = true; DesdeZerar = 0f;
                    if (d.m2 == 1) { d.a = 0; d.litrosA = 0; } else { d.b = 0; d.litrosB = 0; }
                    Salvar();
                }
                if (!set && setAntes && !usado && !sel) d.m2 = (d.m2 + 1) % 3;
            }
            if (!sel) tSel = 0f; if (!set) tSet = 0f; if (!sel && !set) usado = false;
            selAntes = sel; setAntes = set;
        }
        void Avancar()
        {
            if (Ajuste == 1) relogioNovo = Mathf.Repeat(relogioNovo + 60f, 1440f);
            else if (Ajuste == 2) relogioNovo = Mathf.Repeat(relogioNovo + 1f, 1440f);
            else if (Ajuste == 3) brilhoNovo = brilhoNovo <= 1 ? 5 : brilhoNovo - 1;   // do claro para o escuro e volta
        }

        // ------------------------------------------------------------------ para o painel (KxPainelOLED)
        public Vector4 Pacote1() => new Vector4(d.m1, d.m2, Instantaneo, Medio);
        public Vector4 Pacote2() => new Vector4((float)d.a, (float)d.b, Ajuste * 10 + Brilho, DesdeZerar);
        public Vector2 Relogio12() { float m = RelogioMinutos; int h = (int)(m / 60f) % 12; return new Vector2(h == 0 ? 12 : h, Mathf.Floor(m % 60f)); }
    }
}
