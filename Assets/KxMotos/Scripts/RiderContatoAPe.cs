using UnityEngine;

namespace KxMotos
{
    public partial class Rider
    {
        sealed class ContatoAPe
        {
            public bool temAmostra, plantado;
            public float peso;
            public Vector3 amostraRelativa, pontoLocal;
            public Transform piso;

            public void Soltar()
            {
                temAmostra = plantado = false;
                piso = null;
                peso = 0f;
            }
        }

        readonly ContatoAPe contatoAPeL = new ContatoAPe();
        readonly ContatoAPe contatoAPeR = new ContatoAPe();
        readonly RaycastHit[] pisosAPe = new RaycastHit[12];
        float inclinacaoPisoAPe;

        void SoltarContatosAPe()
        {
            contatoAPeL.Soltar();
            contatoAPeR.Soltar();
            inclinacaoPisoAPe = 0f;
        }

        void AtualizarContatosAPe(Vector3 frente)
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f);
            Vector3 movimento = Quaternion.AngleAxis(moveAngle, Vector3.up) * frente;
            float pitch = 0f;
            if (animSpeed > 0.15f && ProcurarPisoAPe(walker.position, out var piso))
                pitch = Mathf.Clamp(Vector3.Dot(piso.normal, frente) * -15f, -8f, 8f);
            inclinacaoPisoAPe = Mathf.MoveTowards(inclinacaoPisoAPe, pitch, dt * 45f);
            Vector3 direita = Vector3.Cross(Vector3.up, frente);
            spine1.rotation = Quaternion.AngleAxis(inclinacaoPisoAPe, direita) * spine1.rotation;
            ApoiarPeAPe(contatoAPeL, calcadoL, thighL, calfL, footL, frente, movimento, dt);
            ApoiarPeAPe(contatoAPeR, calcadoR, thighR, calfR, footR, frente, movimento, dt);
        }

        void ApoiarPeAPe(ContatoAPe contato, Calcado calcado, Transform coxa, Transform canela, Transform pe,
            Vector3 frente, Vector3 movimento, float dt)
        {
            if (calcado == null) return;
            Quaternion rotacaoAnimada = pe.rotation;
            Vector3 sola = pe.position + rotacaoAnimada * calcado.sola;
            Vector3 relativa = sola - walker.position;
            Vector3 velRelativa = contato.temAmostra ? (relativa - contato.amostraRelativa) / dt : Vector3.zero;
            contato.amostraRelativa = relativa;
            contato.temAmostra = true;

            if (!ProcurarPisoAPe(sola, out var piso))
            {
                contato.Soltar();
                return;
            }

            float altura = sola.y - piso.point.y;
            bool girando = footAction >= FootAction.TurnLeft90 || Mathf.Abs(yawRate) > 110f;
            float retrocesso = Vector3.Dot(velRelativa, movimento);
            bool passoApoiado = EmApoioAPe(altura, retrocesso, velRelativa.y, contato.plantado, girando);
            if (contato.plantado)
            {
                Vector3 anterior = contato.piso != null ? contato.piso.TransformPoint(contato.pontoLocal) : piso.point;
                float deslize = Flat(anterior - sola).magnitude;
                if (!passoApoiado || contato.piso != piso.collider.transform || deslize > 0.20f)
                    contato.plantado = false;
            }
            else if (passoApoiado)
            {
                contato.piso = piso.collider.transform;
                contato.pontoLocal = contato.piso.InverseTransformPoint(piso.point);
                contato.plantado = true;
            }

            // O pé em balanço só recebe correção quando cruza o chão. O pé plantado acompanha o piso.
            contato.peso = Mathf.MoveTowards(contato.peso, contato.plantado ? 1f : 0f, dt * 13f);
            float peso = contato.peso;
            if (altura > 0f && peso <= 0.001f) return;

            Vector3 alvoSola = contato.piso != null ? contato.piso.TransformPoint(contato.pontoLocal) : piso.point;
            Vector3 correcao = Vector3.ClampMagnitude(Flat(alvoSola - sola), 0.17f) * peso;
            float subir = Mathf.Clamp(-altura + 0.008f, -0.10f, 0.17f);
            correcao.y = subir * (subir > 0f ? 1f : peso);

            Quaternion basePe = rotacaoAnimada * calcado.baseLocal;
            Vector3 frentePe = Vector3.ProjectOnPlane(basePe * Vector3.forward, piso.normal);
            Quaternion rotacao = rotacaoAnimada;
            if (frentePe.sqrMagnitude > 0.001f)
            {
                Quaternion alinhada = Quaternion.LookRotation(frentePe, piso.normal) * Quaternion.Inverse(calcado.baseLocal);
                rotacao = Quaternion.Slerp(rotacaoAnimada, alinhada, peso * 0.8f);
            }

            Vector3 alvoTornozelo = sola + correcao - rotacao * calcado.sola;
            Vector3 polo = canela.position + frente * 0.15f;
            TwoBone(coxa, canela, pe, alvoTornozelo, polo);
            pe.rotation = rotacao;
        }

        bool EmApoioAPe(float altura, float retrocesso, float velocidadeY, bool plantado, bool girando)
        {
            float limite = plantado ? 0.13f : 0.055f;
            if (girando || altura > limite || velocidadeY > (plantado ? 0.65f : 0.22f)) return false;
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
