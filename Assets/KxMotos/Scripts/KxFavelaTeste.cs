using UnityEngine;
using UnityEngine.InputSystem;

namespace KxMotos
{
    /// <summary>
    /// Ponto de teste da favela Mineradora (temporário): F8 no PC leva a moto (com o piloto montado) para a rua de entrada
    /// da favela, virada para dentro dela. No iPhone use a "Garagem Favela (teste)" na porta da favela.
    /// Fica no objeto KxFavela_Mineradora da cena do mapa (KxFavelaFerramentas).
    /// </summary>
    public class KxFavelaTeste : MonoBehaviour
    {
        [Tooltip("Onde a moto aparece (mundo).")] public Vector3 entrada;
        [Tooltip("Rumo da moto ao aparecer (graus).")] public float rumo = 90f;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.f8Key.wasPressedThisFrame || Time.timeScale == 0f) return;
            var jogo = KxGame.Instance; var moto = jogo != null ? jogo.LocalMoto : null;
            if (moto == null || moto.Guardada) return;
            Rider.Instance?.ForceRide();
            moto.ResetTo(entrada + Vector3.up * .15f, Quaternion.Euler(0f, rumo, 0f));
            var cam = Camera.main != null ? Camera.main.GetComponent<ChaseCamera>() : null;
            if (cam != null) cam.Snap();
        }
    }
}
