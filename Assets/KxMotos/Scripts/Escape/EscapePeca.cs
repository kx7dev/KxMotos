using UnityEngine;

namespace KxMotos
{
    /// <summary>Escapamento modelado para uma moto específica: já está no espaço do LeanPivot, com as bocas medidas na malha.</summary>
    public sealed class EscapePeca : MonoBehaviour
    {
        public int moto; public string variante;
        public Vector3[] bocas = new Vector3[0], eixos = new Vector3[0]; public float[] raios = new float[0];
    }
}
