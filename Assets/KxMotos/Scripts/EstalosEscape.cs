using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Entrada simplificada da combustão no escape para as bancadas de áudio e ferramentas (sem moto montada): escapamento já
    /// quente e caráter da moto escolhida. O jogo usa EscapeCombustao direto, com a temperatura simulada (MotoController).
    /// </summary>
    public sealed class EstalosEscape
    {
        readonly EscapeCombustao c = new EscapeCombustao(); readonly CaraterCombustao carater; int troca;
        public EstalosEscape(int moto = 0, string escape = "original") { carater = EscapeFichas.Para(moto, escape).combustao; }
        public bool UltimoAthlon { get; private set; } public EventoEscape Ultimo { get; private set; }
        public void Semear(uint s) => c.Semear(s);
        public void Reset() { c.Reset(); troca = 0; UltimoAthlon = false; }
        public void Reducao(bool props, float giro) => troca = -1;
        public float Passo(float dt, bool motor, bool caida, bool guardada, float acelerador, float giro, bool props, bool athlon, bool cortando, float original, bool doisPassos)
        {
            var e = new EntradaCombustao { valido = motor && !caida && !guardada, cortando = cortando, athlon = athlon, original = original, doisPassos = doisPassos, rpm = giro * 10000f, corte = 10000f, acelerador = acelerador, carga = 1f, troca = troca, perfil = props ? EfeitoEscape.PopsBangs : EfeitoEscape.Fabrica, pops = 1f, tColetor = 430f, tMiolo = 340f, tCatalisador = 480f };
            troca = 0; UltimoAthlon = false; if (!c.Passo(dt, e, carater, out var ev)) return 0f; Ultimo = ev; UltimoAthlon = ev.athlon; return ev.energia;
        }
    }
}
