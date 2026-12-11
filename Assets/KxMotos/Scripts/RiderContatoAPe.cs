using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Contato dos pés com o chão a pé. O clipe é a referência: cada pé é levado para a altura e a inclinação do piso
    /// embaixo dele (em todo o passo, com a normal limitada e suavizada), o pé de apoio fica parado no lugar, e o joelho
    /// continua dobrando para onde o clipe dobra. No piso plano a perna sai praticamente igual à animação.
    /// </summary>
    public partial class Rider
    {
        sealed class ContatoAPe
        {
            public bool temAmostra, plantado;
            public float peso;
            public Vector3 amostraRelativa, pontoLocal;
            public Transform piso;
            // piso suavizado embaixo do pé: diferença de altura para a cápsula e normal
            public float desnivel;
            public Vector3 normal = Vector3.up;
            // alvo do quadro
            public bool resolver;
            public Vector3 tornozelo;
            public Quaternion rotacao;

            public void Soltar()
            {
                temAmostra = plantado = resolver = false;
                piso = null;
                peso = 0f;
                desnivel = 0f;
                normal = Vector3.up;
            }
        }

        /// <summary>O tornozelo não vira mais que isso para acompanhar o piso (calombo, quina de meio-fio, borda de malha).</summary>
        const float InclinacaoMaximaPeAPe = 27f;
        /// <summary>Quanto o quadril pode descer para o pé de baixo alcançar o chão numa rampa ou degrau.</summary>
        const float QuadrilDesceMaximo = 0.14f;
        /// <summary>Amostras da sola (extremos do calçado medidos na malha).</summary>
        const int ExtremosCalcado = 26;

        readonly ContatoAPe contatoAPeL = new ContatoAPe();
        readonly ContatoAPe contatoAPeR = new ContatoAPe();
        readonly RaycastHit[] pisosAPe = new RaycastHit[12];
        float inclinacaoPisoAPe, quadrilDesceAPe, entradaContatoAPe;

        void SoltarContatosAPe()
        {
            contatoAPeL.Soltar();
            contatoAPeR.Soltar();
            inclinacaoPisoAPe = quadrilDesceAPe = entradaContatoAPe = 0f;
        }

        /// <param name="limite">0..1: força máxima do contato (o levantar vai apoiando os pés aos poucos).</param>
        void AtualizarContatosAPe(Vector3 frente, float limite = 1f)
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            Vector3 movimento = Quaternion.AngleAxis(moveAngle, Vector3.up) * frente;
            float pitch = 0f;
            if (animSpeed > 0.15f && ProcurarPisoAPe(walker.position, out var piso))
                pitch = Mathf.Clamp(Vector3.Dot(piso.normal, frente) * -15f, -8f, 8f);
            inclinacaoPisoAPe = Mathf.MoveTowards(inclinacaoPisoAPe, pitch, dt * 45f);
            Vector3 direita = Vector3.Cross(Vector3.up, frente);
            spine1.rotation = Quaternion.AngleAxis(inclinacaoPisoAPe, direita) * spine1.rotation;

            // chegando do ar ou do chão o contato entra em ~0,1 s, sem estalar o tornozelo
            entradaContatoAPe = Mathf.MoveTowards(entradaContatoAPe, 1f, dt * 10f);
            float forca = Mathf.Min(limite, Mathf.SmoothStep(0f, 1f, entradaContatoAPe));
            CalcularPeAPe(contatoAPeL, calcadoL, footL, movimento, forca, dt);
            CalcularPeAPe(contatoAPeR, calcadoR, footR, movimento, forca, dt);

            // rampa ou degrau: se o pé de apoio não alcança o chão, o quadril desce (em vez de esticar a perna e flutuar)
            float falta = Mathf.Max(FaltaPernaAPe(contatoAPeL, thighL, calfL, footL), FaltaPernaAPe(contatoAPeR, thighR, calfR, footR));
            quadrilDesceAPe = Mathf.MoveTowards(quadrilDesceAPe, Mathf.Min(falta, QuadrilDesceMaximo), dt * (falta > quadrilDesceAPe ? 0.9f : 0.45f));
            if (quadrilDesceAPe > 0.0005f)
            {
                Vector3 pl = footL.position, pr = footR.position;
                Quaternion rl = footL.rotation, rr = footR.rotation;
                pelvis.position += Vector3.down * quadrilDesceAPe;
                if (!contatoAPeL.resolver) { contatoAPeL.resolver = true; contatoAPeL.tornozelo = pl; contatoAPeL.rotacao = rl; }
                if (!contatoAPeR.resolver) { contatoAPeR.resolver = true; contatoAPeR.tornozelo = pr; contatoAPeR.rotacao = rr; }
            }
            ResolverPernaAPe(contatoAPeL, thighL, calfL, footL);
            ResolverPernaAPe(contatoAPeR, thighR, calfR, footR);
        }

        static float FaltaPernaAPe(ContatoAPe c, Transform coxa, Transform canela, Transform pe)
        {
            if (!c.resolver || c.peso <= 0f) return 0f;
            float alcance = (canela.position - coxa.position).magnitude + (pe.position - canela.position).magnitude;
            return Mathf.Max(0f, (c.tornozelo - coxa.position).magnitude - alcance * 0.996f) * c.peso;
        }

        void CalcularPeAPe(ContatoAPe contato, Calcado calcado, Transform pe, Vector3 movimento, float forca, float dt)
        {
            contato.resolver = false;
            if (calcado == null) return;
            Quaternion rotacaoAnimada = pe.rotation;
            Vector3 sola = pe.position + rotacaoAnimada * calcado.sola;
            Vector3 relativa = sola - walker.position;
            bool primeira = !contato.temAmostra;
            Vector3 velRelativa = primeira ? Vector3.zero : (relativa - contato.amostraRelativa) / dt;
            contato.amostraRelativa = relativa;
            contato.temAmostra = true;

            bool temPiso = ProcurarPisoAPe(sola, out var piso);
            // altura da sola no clipe: em relação ao nível da cápsula, não ao calombo que passa embaixo do pé
            float altura = relativa.y;
            bool girando = footAction >= FootAction.TurnLeft90 || Mathf.Abs(yawRate) > 110f;
            bool apoiado = temPiso && EmApoioAPe(altura, Vector3.Dot(velRelativa, movimento), velRelativa.y, contato.plantado, girando);
            if (contato.plantado)
            {
                Vector3 anterior = contato.piso != null ? contato.piso.TransformPoint(contato.pontoLocal) : sola;
                if (!apoiado || contato.piso != piso.collider.transform || Flat(anterior - sola).magnitude > 0.20f)
                    contato.plantado = false;
            }
            else if (apoiado)
            {
                contato.piso = piso.collider.transform;
                contato.pontoLocal = contato.piso.InverseTransformPoint(piso.point);
                contato.plantado = true;
            }
            // O pé em balanço só segue o piso; o pé plantado fica no lugar.
            contato.peso = Mathf.MoveTowards(contato.peso, contato.plantado ? 1f : 0f, dt * 13f);
            // no pouso o pé firma no instante do toque (o corpo ainda vem freando por cima)
            if (contato.plantado && PousoComPesPlantados) contato.peso = 1f;
            float peso = contato.peso * forca;

            // piso embaixo do pé, suavizado: a grama e os calombos mudam a normal a cada palmo
            float desnivel = temPiso ? Mathf.Clamp(piso.point.y - walker.position.y, -0.25f, 0.27f) : 0f;
            Vector3 normal = temPiso ? Vector3.RotateTowards(Vector3.up, piso.normal, InclinacaoMaximaPeAPe * Mathf.Deg2Rad, 0f) : Vector3.up;
            float kAltura = primeira ? 1f : 1f - Mathf.Exp(-dt * (contato.plantado ? 30f : 16f));
            float kNormal = primeira ? 1f : 1f - Mathf.Exp(-dt * (contato.plantado ? 16f : 9f));
            contato.desnivel = Mathf.Lerp(contato.desnivel, desnivel, kAltura);
            contato.normal = Vector3.Slerp(contato.normal, normal, kNormal).normalized;

            // o pé do clipe, com o chão inclinado: mantém o rolar do calcanhar à ponta e o rumo do bico
            Quaternion rotacao = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, contato.normal), forca) * rotacaoAnimada;
            if (peso > 0f)
            {
                // sola quase chata no apoio: assenta de vez (a diferença é folga do clipe); calcanhar ou ponta no ar, não mexe
                Vector3 cimaPe = rotacao * calcado.baseLocal * Vector3.up;
                float folga = Vector3.Angle(cimaPe, contato.normal);
                float assenta = peso * (1f - Mathf.InverseLerp(6f, 20f, folga));
                rotacao = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(cimaPe, contato.normal), assenta) * rotacao;
            }

            Vector3 alvoSola = sola + Vector3.up * (contato.desnivel * forca);
            if (peso > 0f && contato.piso != null)
                alvoSola += Vector3.ClampMagnitude(Flat(contato.piso.TransformPoint(contato.pontoLocal) - sola), 0.17f) * peso;
            Vector3 tornozelo = alvoSola - rotacao * calcado.sola;

            // ponto mais baixo do calçado (bico, calcanhar ou borda) contra o plano do piso: nunca entra; plantado, encosta
            if (temPiso)
            {
                float baixo = PontoBaixoCalcado(calcado, tornozelo, rotacao, piso.point, piso.normal);
                float corrige = baixo < 0.002f ? 0.002f - baixo : (0.002f - baixo) * peso;
                tornozelo.y += Mathf.Clamp(corrige / Mathf.Max(0.6f, piso.normal.y), -0.10f, 0.22f);
            }

            if ((tornozelo - pe.position).sqrMagnitude < 1e-8f && Quaternion.Angle(rotacao, rotacaoAnimada) < 0.05f) return;
            contato.resolver = true;
            contato.tornozelo = tornozelo;
            contato.rotacao = rotacao;
        }

        static float PontoBaixoCalcado(Calcado calcado, Vector3 tornozelo, Quaternion rotacao, Vector3 ponto, Vector3 normal)
        {
            Vector3 n = Quaternion.Inverse(rotacao) * normal;
            float baixo = Vector3.Dot(calcado.sola, n);
            if (calcado.amostras != null)
                for (int i = 0; i < ExtremosCalcado && i < calcado.amostras.Length; i++)
                    baixo = Mathf.Min(baixo, Vector3.Dot(calcado.amostras[i], n));
            return baixo + Vector3.Dot(tornozelo - ponto, normal);
        }

        void ResolverPernaAPe(ContatoAPe c, Transform coxa, Transform canela, Transform pe)
        {
            if (!c.resolver) return;
            // O joelho dobra para onde o clipe dobra: o desvio dele da linha quadril–tornozelo. Com a perna quase reta esse
            // desvio some e vale a frente da canela. (Um polo fixo na frente do corpo entortava a perna de lado e nos giros.)
            Vector3 linha = (pe.position - coxa.position).normalized;
            Vector3 dobra = Vector3.ProjectOnPlane(canela.position - coxa.position, linha);
            Vector3 frenteCanela = Vector3.ProjectOnPlane(canela.rotation * (canela == calfL ? frenteCanelaL : frenteCanelaR), linha);
            Vector3 rumo = dobra + frenteCanela * 0.03f;
            TwoBone(coxa, canela, pe, c.tornozelo, coxa.position + Quaternion.FromToRotation(linha, (c.tornozelo - coxa.position).normalized) * rumo);
            pe.rotation = c.rotacao;
        }

        bool EmApoioAPe(float altura, float retrocesso, float velocidadeY, bool plantado, bool girando)
        {
            float limite = plantado ? 0.13f : 0.055f;
            if (girando || altura > limite || velocidadeY > (plantado ? 0.65f : 0.22f)) return false;
            // pousando: o pé que tocou o chão fica, mesmo com o corpo ainda freando por cima dele
            if (PousoComPesPlantados) return true;
            return animSpeed < 0.18f || retrocesso < -animSpeed * (plantado ? 0.1f : 0.32f);
        }

        bool ProcurarPisoAPe(Vector3 sola, out RaycastHit melhor)
        {
            float baseY = walker.position.y;
            var origem = new Vector3(sola.x, Mathf.Max(sola.y, baseY) + 0.24f, sola.z);
            int total = Physics.RaycastNonAlloc(origem, Vector3.down, pisosAPe, origem.y - baseY + 0.30f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            melhor = default;
            float menorDistancia = float.PositiveInfinity;
            for (int i = 0; i < total; i++)
            {
                RaycastHit hit = pisosAPe[i];
                if (hit.normal.y < 0.65f || hit.point.y > baseY + 0.27f || hit.distance >= menorDistancia) continue;
                if (hit.collider.transform.IsChildOf(transform) || hit.collider == cc) continue;
                if (moto != null && hit.collider.transform.IsChildOf(moto.transform)) continue;
                melhor = hit;
                menorDistancia = hit.distance;
            }
            return melhor.collider != null;
        }
    }
}
