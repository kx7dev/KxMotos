using UnityEngine;

namespace KxMotos
{
    /// <summary>Contatos compartilhados pelos ocupantes. Uma peça instalada pode fornecer seus próprios pontos.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(135)]
    public sealed class MotoErgonomia : MonoBehaviour
    {
        readonly ContatoErgonomico[] contatos = new ContatoErgonomico[10];
        readonly Vector3[] deslocamentos = new Vector3[10];
        readonly MotoManetes manetes = new MotoManetes();
        Transform freioTrasPG2, cambioPG2;
        float cursoFreioTras, cursoCambio;
        MotoController moto;
        MotoMontagem montagem;
        public int Revisao { get; private set; }
        internal MotoOficinaPerfil Perfil => montagem != null ? montagem.Perfil : null;
        internal MotoMontagem.Slot Escape { get; private set; }
        internal float PressaoEsquerda { get; private set; }
        internal float PressaoDireita { get; private set; }
        internal float GiroAcelerador { get; private set; }
        /// <summary>Ficha ergonômica da moto (categoria, tronco, recuo dos glúteos). Null em modelos sem ficha.</summary>
        internal FichaErgonomica Ficha { get; private set; }
        /// <summary>
        /// Seat Anchor: onde fica o centro do contato dos glúteos do piloto (bolso do banco, à frente da rampa do
        /// garupa), filho do chassi. Recalculado em AtualizarPecas; uma peça pode trazer o seu próprio ponto com
        /// um ContatoErgonomico do tipo QuadrilPiloto, que tem prioridade (ver Rider.AlvoAssento).
        /// </summary>
        public Transform AncoraAssento { get; private set; }

        internal void Vincular(MotoController controlador, MotoMontagem oficina)
        {
            moto = controlador;
            montagem = oficina;
            Escape = montagem.Encontrar(MotoSlot.Escape);
            manetes.Vincular(moto, montagem.Tipo);
            freioTrasPG2 = cambioPG2 = null;
            cursoFreioTras = cursoCambio = 0f;
            if (moto.modeloPG2)
            {
                foreach (var r in moto.leanPivot.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.name == "PedalFreio") freioTrasPG2 = PivoDoPedal(r);
                    else if (r.name == "PedalMarcha") cambioPG2 = PivoDoPedal(r);
                }
            }
            AtualizarPecas();
        }

        Transform PivoDoPedal(MeshRenderer renderer)
        {
            var chassi = moto.leanPivot;
            var volume = MotoMontagem.VolumeLocal(renderer, chassi);
            var pivo = new GameObject(renderer.name + " articulado").transform;
            pivo.gameObject.layer = renderer.gameObject.layer;
            pivo.SetParent(chassi, false);
            pivo.SetPositionAndRotation(chassi.TransformPoint(
                new Vector3(volume.center.x, volume.center.y, volume.min.z)), chassi.rotation);
            renderer.transform.SetParent(pivo, true);
            return pivo;
        }

        internal void AtualizarPecas()
        {
            System.Array.Clear(contatos, 0, contatos.Length);
            System.Array.Clear(deslocamentos, 0, deslocamentos.Length);
            if (Perfil?.ajustesErgonomia != null)
                foreach (var ajuste in Perfil.ajustesErgonomia)
                {
                    int indice = (int)ajuste.contato;
                    if (indice >= 0 && indice < deslocamentos.Length) deslocamentos[indice] = ajuste.deslocamento;
                }
            foreach (var contato in moto.leanPivot.GetComponentsInChildren<ContatoErgonomico>())
            {
                int indice = (int)contato.tipo;
                if (indice < 0 || indice >= contatos.Length || !contato.isActiveAndEnabled) continue;
                if (contatos[indice] == null || contato.GetComponentInParent<PecaInstalada>() != null)
                    contatos[indice] = contato;
            }
            AtualizarFicha();
            Revisao++;
        }

        void AtualizarFicha()
        {
            Ficha = montagem != null ? ErgonomiaFichas.De(montagem.Tipo) : null;
            var banco = Ficha != null ? ErgonomiaFichas.Banco(montagem.Tipo) : default;
            if (Ficha == null || !banco.valido || !ErgonomiaFichas.AlvoGluteos(montagem.Tipo, out float z))
            {
                if (AncoraAssento != null) Destroy(AncoraAssento.gameObject);
                AncoraAssento = null;
                return;
            }
            if (AncoraAssento == null)
            {
                AncoraAssento = new GameObject("Ficha · assento do piloto").transform;
                AncoraAssento.SetParent(moto.leanPivot, false);
            }
            // Peça instalada com contato próprio de quadril (banco trocado) define o assento.
            var proprio = contatos[(int)TipoContatoErgonomico.QuadrilPiloto];
            if (proprio != null && proprio.GetComponentInParent<PecaInstalada>() != null)
                z = moto.leanPivot.InverseTransformPoint(proprio.transform.position).z;
            AncoraAssento.localPosition = new Vector3(0f, banco.alturaBolso, z);
            AncoraAssento.localRotation = Quaternion.identity;
        }

        public ContatoErgonomico Marcador(TipoContatoErgonomico tipo)
        {
            int indice = (int)tipo;
            return indice >= 0 && indice < contatos.Length ? contatos[indice] : null;
        }

        public Vector3 Ponto(TipoContatoErgonomico tipo)
        {
            if (moto == null) moto = GetComponent<MotoController>();
            var marcador = Marcador(tipo);
            if (marcador != null) return marcador.transform.position;
            Vector3 local;
            Vector3 deslocamento = Deslocamento(tipo);
            switch (tipo)
            {
                case TipoContatoErgonomico.QuadrilPiloto: local = moto.riderHip; break;
                case TipoContatoErgonomico.QuadrilGarupa: local = moto.GarupaHip; break;
                case TipoContatoErgonomico.ManoplaEsquerda:
                case TipoContatoErgonomico.ManoplaDireita:
                    local = ManoplaBase(tipo == TipoContatoErgonomico.ManoplaDireita);
                    Vector3 original = moto.steerPivot != null
                        ? moto.steerPivot.TransformPoint(local - moto.steerPivot.localPosition)
                        : moto.leanPivot.TransformPoint(local);
                    manetes.Manopla(tipo == TipoContatoErgonomico.ManoplaDireita, original, out var centro, out _, out _);
                    return centro + (moto.steerPivot != null ? moto.steerPivot : moto.leanPivot).TransformVector(deslocamento);
                case TipoContatoErgonomico.MaoGarupaEsquerda:
                case TipoContatoErgonomico.MaoGarupaDireita:
                    local = moto.GarupaGrab;
                    if (tipo == TipoContatoErgonomico.MaoGarupaEsquerda) local.x = -local.x;
                    break;
                default: local = SolaBase(tipo); break;
            }
            return moto.leanPivot.TransformPoint(local + deslocamento);
        }

        internal Vector3 Deslocamento(TipoContatoErgonomico tipo) => deslocamentos[(int)tipo];

        void LateUpdate()
        {
            if (moto == null) return;
            float esquerda = moto.Automatica ? moto.RearBrakeLever : Mathf.Max(moto.Clutch, moto.TrocandoMarcha ? 1f : 0f);
            PressaoEsquerda = AnimarPressaoDoManete(PressaoEsquerda, esquerda, 14f, Time.deltaTime);
            PressaoDireita = AnimarPressaoDoManete(PressaoDireita, moto.FrontBrake, 9f, Time.deltaTime);
            GiroAcelerador = Mathf.MoveTowards(GiroAcelerador, Mathf.Clamp01(moto.Throttle), Time.deltaTime * 8f);
            manetes.Pose(PressaoEsquerda, PressaoDireita, GiroAcelerador);
            if (freioTrasPG2 != null)
            {
                cursoFreioTras = Mathf.MoveTowards(cursoFreioTras, Mathf.Clamp01(moto.RearBrakeLever), Time.deltaTime * 12f);
                freioTrasPG2.rotation = moto.leanPivot.rotation * Quaternion.AngleAxis(cursoFreioTras * 9f, Vector3.right);
            }
            if (cambioPG2 != null)
            {
                cursoCambio = Mathf.MoveTowards(cursoCambio, moto.SentidoCambioVisual, Time.deltaTime * 16f);
                cambioPG2.rotation = moto.leanPivot.rotation * Quaternion.AngleAxis(-cursoCambio * 7f, Vector3.right);
            }
        }

        static float AnimarPressaoDoManete(float atual, float alvo, float velocidadeCurso, float dt)
        {
            // A mão alcança o manete antes de puxá-lo. Trabalhar em segundos
            // conserva essa janela ao cruzar o início do curso em um quadro.
            const float duracaoAproximacao = .045f;
            const float inicio = MotoManetes.InicioCurso;
            const float velocidadeAproximacao = inicio / duracaoAproximacao;
            float Tempo(float pressao) => pressao <= inicio ? pressao / velocidadeAproximacao
                : duracaoAproximacao + (pressao - inicio) / velocidadeCurso;
            float t = Mathf.MoveTowards(Tempo(atual), Tempo(Mathf.Clamp01(alvo)), dt);
            return t <= duracaoAproximacao ? t * velocidadeAproximacao
                : inicio + (t - duracaoAproximacao) * velocidadeCurso;
        }

        internal Vector3 MoverManete(bool direita, int indice, Vector3 ponto) => manetes.Aplicar(direita, indice, ponto);
        internal bool ManoplaMedida(bool direita, Vector3 original, out Vector3 centro, out Vector3 eixo, out float raio)
            => manetes.Manopla(direita, original, out centro, out eixo, out raio);

        void OnDestroy() => manetes.Liberar();

#if UNITY_EDITOR
        public MotoOficinaPerfil PerfilEditor => Perfil;
        public bool ManeteVinculadoEditor(bool direita) => manetes.Vinculado(direita);
        public bool AceleradorVinculadoEditor => manetes.AceleradorVinculado;
        public void SincronizarEditor() { if (moto != null) AtualizarPecas(); }
#endif

        Vector3 ManoplaBase(bool direita)
        {
            Vector3 original = moto.riderGrip;
            if (direita) return original;
            return moto.riderGripLeft.sqrMagnitude > .01f ? moto.riderGripLeft : new Vector3(-original.x, original.y, original.z);
        }

        internal Vector3 SolaBase(TipoContatoErgonomico tipo)
        {
            int indice = (int)tipo - (int)TipoContatoErgonomico.PePilotoEsquerdo;
            var perfil = Perfil;
            if (perfil?.contatosIndividuais?.Length == 4) return perfil.contatosIndividuais[indice];
            bool garupa = indice >= 2;
            Vector3 ponto = garupa ? perfil?.contatoGarupa ?? Vector3.zero : perfil?.contatoPiloto ?? Vector3.zero;
            if (ponto == Vector3.zero)
                ponto = garupa ? moto.GarupaPeg : new Vector3(moto.riderPeg.x, moto.pegPoint.y + .008f, moto.pegPoint.z);
            if ((indice & 1) == 0) ponto.x = -ponto.x;
            return ponto;
        }

        void OnDrawGizmosSelected()
        {
            if (moto == null || moto.leanPivot == null) return;
            for (int i = 0; i < contatos.Length; i++)
            {
                Gizmos.color = i == 1 || i >= 6 ? new Color(.9f, .6f, .15f) : Color.green;
                Gizmos.DrawWireSphere(Ponto((TipoContatoErgonomico)i), .024f);
            }
        }
    }
}
