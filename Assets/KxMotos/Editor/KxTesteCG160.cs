using System.Collections;
using System.Linq;
using UnityEngine;

namespace KxMotos
{
    public static partial class KxTesteReforma
    {
        /// <summary>-kxModo cg160: computador de bordo (SEL/SET), reserva, lenta fria, pane seca, amortecedores, cavalete e dados do painel da CG 160 Fan.</summary>
        static IEnumerator FuncoesCG160(MotoController m, int k)
        {
            if (k != MotoCG160.Tipo) { Conferir("modo cg160 é só da moto 9", false); yield break; }
            var f = MotoFisica.Para(k); var el = m.GetComponent<KxMotoEletronica>(); var b = m.GetComponent<KxComputadorBordo>();
            Conferir("ficha: 5 marchas, CBS, sem ABS, 14 L", f.Marchas.Length == 5 && f.Cbs > 0f && !f.Abs && Mathf.Approximately(TanqueMoto.Capacidade(k), 14f));
            Conferir("um computador de bordo", m.GetComponents<KxComputadorBordo>().Length == 1); if (b == null) yield break;
            Conferir("outras motos não têm", new[] { 0, 3, 4, 5, 6, 7, 8 }.All(x => !KxComputadorBordo.Tem(x)));
            b.enabled = false;   // os botões vêm do teste
            void Aperta(bool sel, bool set, float seg) { for (float t = 0; t < seg; t += .05f) b.Passo(sel, set, .05f); b.Passo(false, false, .05f); }
            while (b.Mostrador1 != 0) Aperta(true, false, .1f); while (b.Mostrador2 != 0) Aperta(false, true, .1f);
            Aperta(true, false, .1f); Conferir("SEL: consumo atual", b.Mostrador1 == 1); Aperta(true, false, .1f); Conferir("SEL: AVG", b.Mostrador1 == 2); Aperta(true, false, .1f); Conferir("SEL: volta ao relógio", b.Mostrador1 == 0);
            Aperta(false, true, .1f); Conferir("SET: TRIP A", b.Mostrador2 == 1);
            double a0 = b.TripA, b0 = b.TripB; b.Rodar(12.0, .3); Conferir("TRIPs somam", System.Math.Abs(b.TripA - a0 - 12) < 1e-6 && System.Math.Abs(b.TripB - b0 - 12) < 1e-6);
            Aperta(false, true, 1.5f); Conferir("SET segurado zera só a A", b.TripA == 0 && b.TripB > 11.9 && b.Mostrador2 == 1 && b.Medio < 0f);
            b.Rodar(10.0, .25); Conferir($"AVG da A ({b.Medio:F1})", Mathf.Abs(b.Medio - 40f) < .1f); Aperta(false, true, .1f); Conferir("SET: TRIP B", b.Mostrador2 == 2); Aperta(false, true, 1.5f); Conferir("zera a B", b.TripB == 0 && b.TripA == 10); Aperta(false, true, .1f); Conferir("SET: volta ao TOTAL", b.Mostrador2 == 0);
            Aperta(false, true, 1.5f); Conferir("TOTAL não zera", b.TripA == 10);
            while (b.Mostrador2 != 0) Aperta(false, true, .1f);
            Aperta(true, true, 1.8f); Conferir("SEL+SET abre a hora", b.Ajuste == 1); float r0 = b.RelogioMinutos; Aperta(true, false, .1f); Conferir("SEL avança uma hora", Mathf.Abs(Mathf.DeltaAngle((b.RelogioMinutos - r0) / 4f, 15f)) < .2f);
            Aperta(false, true, .1f); Conferir("SET vai ao minuto", b.Ajuste == 2); Aperta(true, false, .1f); Aperta(false, true, .1f); Conferir("SET vai ao brilho", b.Ajuste == 3); int br = b.Brilho; Aperta(true, false, .1f); Conferir("SEL muda o brilho", b.Brilho != br); int bn = b.Brilho; Aperta(false, true, .1f); Conferir("SET grava e sai", b.Ajuste == 0 && b.Brilho == bn);
            Aperta(true, true, 1.8f); for (int i = 0; i < 620; i++) b.Passo(false, false, .05f); Conferir("30 s sem apertar cancela", b.Ajuste == 0);
            // persistência: troca de moto e volta
            double ta = b.TripA; double odo = el.Odometro; b.enabled = true; b.Salvar(); yield return Trocar(0); Conferir("a XJ6F não herda o computador", KxGame.Instance.LocalMoto.GetComponent<KxComputadorBordo>() == null); yield return Trocar(k);
            m = KxGame.Instance.LocalMoto; b = m.GetComponent<KxComputadorBordo>(); el = m.GetComponent<KxMotoEletronica>(); yield return Espera(10);
            Conferir($"TRIP A e brilho voltam ({b.TripA:F2} / {b.Brilho})", System.Math.Abs(b.TripA - ta) < .02 && b.Brilho == bn); Conferir("hodômetro volta", System.Math.Abs(el.Odometro - odo) < .05f);
            while (b.Brilho != 5) { Aperta(true, true, 1.8f); Aperta(false, true, .1f); Aperta(false, true, .1f); Aperta(true, false, .1f); Aperta(false, true, .1f); }
            // lenta fria → quente
            var rb = m.GetComponent<Rigidbody>(); rb.isKinematic = false; m.enabled = true; Priv(m, "fallen", false); Priv(m, "parked", false); Priv(m, "engineOn", true); Priv(m, "neutral", true); Priv(m, "manual", true); Pista("asfalto", m); m.ResetTo(base_ + Vector3.up * .05f, Quaternion.identity); Priv(m, "neutral", true); Priv(m, "manual", true);
            void Temp(float t) => typeof(KxMotoEletronica).GetProperty("TempMotor").SetValue(el, t);
            Temp(25f); yield return Espera(90); float fria = m.Rpm; Temp(88f); yield return Espera(120); float quente = m.Rpm; rel.AppendLine($"  lenta fria {fria:F0} rpm, quente {quente:F0} rpm"); Conferir("motor frio acelera a lenta e assenta em 1.400", fria > 1650f && fria < 1850f && quente > 1350f && quente < 1450f);
            // amortecedores: queda de 60 cm
            var pc = m.GetComponent<MotoCG160Pecas>(); Conferir("dois amortecedores vivos", pc != null && pc.Amortecedores == 2); float rep = pc.CompressaoAmortecedor, pico = 0f, minimo = 9f; m.ResetTo(base_ + Vector3.up * .6f, Quaternion.identity);
            for (int i = 0; i < 150; i++) { yield return null; float c = pc.CompressaoAmortecedor; if (c > pico) pico = c; minimo = Mathf.Min(minimo, c); } rel.AppendLine($"  amortecedor: repouso {rep * 1000f:F0} mm, no ar {minimo * 1000f:F0} mm, pico na queda {pico * 1000f:F0} mm"); Conferir("amortecedor comprime na queda e não passa do curso", pico > rep + .015f && pico < .110f);
            // cavalete: com o piloto fora
            Conferir("cavalete recolhido rodando", !pc.CavaleteAberto);
            // reserva e pane seca
            float cheio = m.Tanque.litros; m.Tanque.litros = 2.4f; yield return Espera(5); Conferir("reserva a 2,5 L", m.Tanque.Fracao * 14f <= 2.5f); m.Tanque.litros = 0f; yield return Espera(90); Conferir($"pane seca apaga o motor ({m.Rpm:F0} rpm)", !m.EngineOn && m.Rpm < 50f); m.Tanque.litros = cheio; m.ResetTo(base_ + Vector3.up * .05f, Quaternion.identity); yield return Espera(40); Conferir("reabastecida volta a pegar", m.EngineOn);
            // CBS: só o pedal também segura a dianteira
            var fe = typeof(MotoController).GetField("cbs", BF); Conferir("CBS ligado na ficha da moto", fe != null && (float)fe.GetValue(m) > 0f);
            // painel sem ABS e com uma tela só
            var pn = m.GetComponent<KxPainelOLED>(); Conferir("uma tela viva", pn != null && pn.Estado().Contains("KXO_CG160") && !pn.Estado().Contains(" | ")); var si = m.GetComponentsInChildren<Renderer>(true).Count(r => r.name == "cg_tela" && r.enabled && !r.forceRenderingOff); rel.AppendLine($"  telas estáticas visíveis {si}; {pn.Estado()}");
        }
    }
}
