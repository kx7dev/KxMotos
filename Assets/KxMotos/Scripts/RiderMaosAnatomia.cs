using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        readonly struct PerfilDedo
        {
            public readonly Vector3 raios, limite, pegada, manete;

            public PerfilDedo(Vector3 raios, Vector3 limite, Vector3 pegada, Vector3 manete)
            {
                this.raios = raios;
                this.limite = limite;
                this.pegada = pegada;
                this.manete = manete;
            }
        }

        // Raios da pele do Motoca Loko na pose bind, em metros para sua estatura no jogo.
        // Os limites deixam uma margem para a flexão que já existe na pose de referência.
        static readonly PerfilDedo[] perfisDedosMotoca =
        {
            new(new Vector3(.012f, .0105f, .0085f), new Vector3(64, 70, 48), new Vector3(28, 54, 33), new Vector3(9, 35, 23)),
            new(new Vector3(.014f, .0115f, .009f), new Vector3(69, 73, 51), new Vector3(34, 58, 35), new Vector3(13, 38, 25)),
            new(new Vector3(.013f, .011f, .0085f), new Vector3(72, 69, 48), new Vector3(39, 57, 34), new Vector3(17, 40, 26)),
            new(new Vector3(.012f, .0095f, .008f), new Vector3(62, 53, 37), new Vector3(42, 45, 25), new Vector3(20, 34, 19)),
            // polegar: fecha por baixo da manopla (com 42°/47° ele ficava esticado para dentro, "chato")
            new(new Vector3(.0155f, .0125f, 0), new Vector3(60, 70, 0), new Vector3(40, 45, 0), Vector3.zero)
        };

        readonly struct CadeiaDedo
        {
            public readonly Vector3 baseDedo, a, b, c, eixoA, eixoB, eixoC;

            public CadeiaDedo(Transform[] ossos, int inicio, bool polegar, float ponta, float raioPonta, Vector3 palma)
            {
                baseDedo = ossos[inicio].position;
                a = ossos[inicio + 1].position - baseDedo;
                b = polegar ? Vector3.zero : ossos[inicio + 2].position - ossos[inicio + 1].position;
                Vector3 distal = polegar ? a : b;
                Vector3 polpa = distal.normalized * Mathf.Max(.001f, distal.magnitude * ponta - raioPonta * .72f);
                if (polegar) b = polpa;
                c = polegar ? Vector3.zero : polpa;
                eixoA = Vector3.Cross(a, palma).normalized;
                eixoB = Vector3.Cross(b, palma).normalized;
                eixoC = polegar ? eixoB : Vector3.Cross(c, palma).normalized;
            }

            public PoseDedo Avaliar(Vector3 graus)
            {
                Quaternion qA = Quaternion.AngleAxis(graus.x, eixoA);
                Quaternion qAB = qA * Quaternion.AngleAxis(graus.y, eixoB);
                Vector3 primeira = baseDedo + qA * a;
                Vector3 segunda = primeira + qAB * b;
                Vector3 ponta = segunda + (qAB * Quaternion.AngleAxis(graus.z, eixoC)) * c;
                return new PoseDedo(baseDedo, primeira, segunda, ponta);
            }

            public void Aplicar(Transform[] ossos, int inicio, bool polegar, Vector3 graus)
            {
                Quaternion qA = Quaternion.AngleAxis(graus.x, eixoA);
                Quaternion qAB = qA * Quaternion.AngleAxis(graus.y, eixoB);
                Rot(ossos[inicio], graus.x, eixoA);
                Rot(ossos[inicio + 1], graus.y, qA * eixoB);
                if (!polegar) Rot(ossos[inicio + 2], graus.z, qAB * eixoC);
            }
        }

        readonly struct PoseDedo
        {
            public readonly Vector3 a, b, c, d;

            public PoseDedo(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                this.a = a;
                this.b = b;
                this.c = c;
                this.d = d;
            }
        }

        readonly Vector3[] flexaoDedosAnterior = new Vector3[10];
        readonly int[] quadroDedosAnterior = new int[10];
        readonly PoseDedo[] vizinhosDedos = new PoseDedo[4];
        int numeroVizinhos;

        void AjustarDedosMotoca(bool direita, List<Transform[]> dedos, Transform[] polegar, int dedosManete,
            Vector3 palma, Vector3 frente, float alcance, float curso, float peso)
        {
            int lado = direita ? 5 : 0;
            bool longe = ReduzirDetalheDosDedos();
            numeroVizinhos = 0;
            // Na pose do pulso existe margem para a luva. A colisão dos dedos usa o
            // raio físico do cilindro e já conta a espessura de cada falange.
            ob.R = Mathf.Max(.001f, ob.R - .006f);
            for (int i = 0; i < dedos.Count && i < 4; i++)
            {
                Transform[] cadeia = dedos[i];
                if (cadeia[0] == null || cadeia[1] == null || cadeia[2] == null) continue;
                PerfilDedo perfil = perfisDedosMotoca[i];
                var dedo = new CadeiaDedo(cadeia, 0, false, ComprimentoPonta(direita, i + 1), perfil.raios.z, palma);
                float contato = i < dedosManete ? alcance : 0f;
                Vector3 graus = ResolverDedoMotoca(dedo, perfil, lado + i, frente, contato, curso, peso, false, longe);
                dedo.Aplicar(cadeia, 0, false, graus);
                vizinhosDedos[numeroVizinhos++] = dedo.Avaliar(graus);
            }

            if (polegar[0] == null || polegar[1] == null || polegar[2] == null) return;
            FecharBasePolegar(polegar, ob.gc, ob.bar, peso);
            PerfilDedo perfilPolegar = perfisDedosMotoca[4];
            var dedoPolegar = new CadeiaDedo(polegar, 1, true, ComprimentoPonta(direita, 0), perfilPolegar.raios.y, palma);
            Vector3 polegarGraus = ResolverDedoMotoca(dedoPolegar, perfilPolegar, lado + 4, frente, 0f, 0f, peso, true, longe);
            dedoPolegar.Aplicar(polegar, 1, true, polegarGraus);
        }

        Vector3 ResolverDedoMotoca(CadeiaDedo dedo, PerfilDedo perfil, int indice, Vector3 frente,
            float alcance, float curso, float peso, bool polegar, bool longe)
        {
            Vector3 preferida = Vector3.Lerp(perfil.pegada, perfil.manete, alcance);
            if (!polegar) preferida.y += alcance * curso * 10f;
            bool temAnterior = quadroDedosAnterior[indice] > 0 && Time.frameCount - quadroDedosAnterior[indice] <= 2;
            Vector3 anterior = temAnterior ? flexaoDedosAnterior[indice] : preferida;
            Vector3 melhor = LimitarDedoMotoca(anterior, perfil, polegar);
            float melhorCusto = CustoDedoMotoca(dedo.Avaliar(melhor * peso), perfil, melhor,
                preferida, anterior, frente, alcance, polegar);
            Tentar(preferida);
            if (!longe) Tentar(new Vector3(preferida.x * .6f, preferida.y * 1.18f, preferida.z));
            // Refino de três articulações independentes com acoplamento DIP–PIP.
            // A mesma função de custo vale do repouso até o curso total do manete.
            int passos = longe ? 2 : 4;
            for (int i = 0; i < passos; i++)
            {
                float passo = 13f / (1 << i);
                Vector3 baseBusca = melhor;
                for (int junta = 0; junta < (polegar ? 2 : 3); junta++)
                {
                    Vector3 menor = baseBusca, maior = baseBusca;
                    menor[junta] -= passo;
                    maior[junta] += passo;
                    Tentar(menor);
                    Tentar(maior);
                }
            }
            flexaoDedosAnterior[indice] = melhor;
            quadroDedosAnterior[indice] = Time.frameCount;
            return melhor * peso;

            void Tentar(Vector3 candidato)
            {
                candidato = LimitarDedoMotoca(candidato, perfil, polegar);
                float custo = CustoDedoMotoca(dedo.Avaliar(candidato * peso), perfil, candidato,
                    preferida, anterior, frente, alcance, polegar);
                if (custo >= melhorCusto) return;
                melhor = candidato;
                melhorCusto = custo;
            }
        }

        static Vector3 LimitarDedoMotoca(Vector3 graus, PerfilDedo perfil, bool polegar)
        {
            graus.x = Mathf.Clamp(graus.x, polegar ? 0f : -8f, perfil.limite.x);
            graus.y = Mathf.Clamp(graus.y, 0f, perfil.limite.y);
            graus.z = polegar ? 0f : Mathf.Clamp(graus.z, 0f, Mathf.Min(perfil.limite.z, .70f * graus.y + 8f));
            return graus;
        }

        float CustoDedoMotoca(PoseDedo pose, PerfilDedo perfil, Vector3 graus, Vector3 preferida,
            Vector3 anterior, Vector3 frente, float alcance, bool polegar)
        {
            float penetracao = 0f, apoioBorracha = float.MaxValue, apoioManete = float.MaxValue;
            float livre = alcance > .001f ? 0f : .002f;
            Vector3 p = pose.a, q = pose.b;
            for (int junta = 0; junta < (polegar ? 2 : 3); junta++)
            {
                for (int amostra = 1; amostra <= 3; amostra++)
                {
                    Vector3 ponto = Vector3.Lerp(p, q, amostra / 3f);
                    DistObst(ponto, perfil.raios[junta], livre, out float borracha, out float manete);
                    penetracao += QuadradoSeNegativo(borracha) + QuadradoSeNegativo(manete);
                    if (junta != 0 || amostra == 3)
                        apoioBorracha = Mathf.Min(apoioBorracha, Mathf.Max(0f, borracha));
                    if (junta != 0)
                        apoioManete = Mathf.Min(apoioManete, Mathf.Max(0f, manete));
                }
                p = q;
                q = junta == 0 ? pose.c : pose.d;
            }

            float sobreposicao = 0f;
            for (int i = 0; i < numeroVizinhos; i++)
            {
                PoseDedo outro = vizinhosDedos[i];
                Vector3 media = (pose.b + pose.c) * .5f;
                Vector3 distal = polegar ? pose.c : (pose.c + pose.d) * .5f;
                float folga = polegar ? .014f : .0155f;
                sobreposicao += QuadradoSeNegativo(DistanciaSegmentoMotoca(media, outro.b, outro.c) - folga);
                sobreposicao += QuadradoSeNegativo(DistanciaSegmentoMotoca(distal, outro.c, outro.d) - folga);
            }

            float contatoManete = 0f;
            if (alcance > .001f && ob.nLev >= 2)
            {
                Vector3 pad = (pose.c * .32f + pose.d * .68f);
                Vector3 centro = MaisProximoManeteMotoca(pad);
                float lado = Vector3.Dot(pad - centro, frente);
                contatoManete = apoioManete * apoioManete + 2f * QuadradoSeNegativo(lado + .005f);
            }
            return penetracao * 360f + sobreposicao * 125f +
                Mathf.Lerp(apoioBorracha * apoioBorracha * 5f, contatoManete * 9f, alcance)
                + (graus - preferida).sqrMagnitude * .00000036f
                + (graus - anterior).sqrMagnitude * .00000012f;
        }

        Vector3 MaisProximoManeteMotoca(Vector3 p)
        {
            Vector3 candidato = obLev[0];
            float menor = float.MaxValue;
            for (int i = 0; i + 1 < ob.nLev; i++)
            {
                Vector3 q = ProjetarSegmentoMotoca(p, obLev[i], obLev[i + 1]);
                float d = (q - p).sqrMagnitude;
                if (d >= menor) continue;
                menor = d;
                candidato = q;
            }
            return candidato;
        }

        static Vector3 ProjetarSegmentoMotoca(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 linha = b - a;
            return a + linha * Mathf.Clamp01(Vector3.Dot(p - a, linha) / Mathf.Max(1e-10f, linha.sqrMagnitude));
        }

        static float DistanciaSegmentoMotoca(Vector3 p, Vector3 a, Vector3 b)
            => (p - ProjetarSegmentoMotoca(p, a, b)).magnitude;

        static float QuadradoSeNegativo(float valor) => valor < 0f ? valor * valor : 0f;
    }
}
