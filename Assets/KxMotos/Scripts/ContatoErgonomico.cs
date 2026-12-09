using UnityEngine;

namespace KxMotos
{
    public enum TipoContatoErgonomico
    {
        QuadrilPiloto, QuadrilGarupa, ManoplaEsquerda, ManoplaDireita,
        PePilotoEsquerdo, PePilotoDireito, PeGarupaEsquerdo, PeGarupaDireito,
        MaoGarupaEsquerda, MaoGarupaDireita
    }

    [DisallowMultipleComponent]
    [AddComponentMenu("KxMotos/Contato ergonômico")]
    public sealed class ContatoErgonomico : MonoBehaviour
    {
        public TipoContatoErgonomico tipo;
        [Tooltip("Manoplas: X local voltado para a ponta e raio em metros. Pés: Y para cima, Z para a ponta.")]
        [Min(.001f)] public float raio = .016f;

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, raio);
            Gizmos.DrawLine(transform.position, transform.position + transform.right * .08f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * .08f);
        }
    }
}
