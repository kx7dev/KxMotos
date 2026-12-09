using UnityEngine;

namespace KxMotos
{
    /// <summary>Geometria normalizada e pontos de conexão de uma peça do catálogo.</summary>
    public sealed class MotoPecaModelo : MonoBehaviour
    {
        public string id, categoria, origem;
        public Bounds volume;
        public Vector3 entrada, saida;
        public float raioSaida = .014f;
    }
}
