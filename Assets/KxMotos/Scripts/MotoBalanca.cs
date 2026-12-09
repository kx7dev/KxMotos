using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    // Balança traseira (braço oscilante) de verdade: as peças dela foram identificadas no
    // Blender (ArtSources/KxBlender/kx_balanca.py, conferência em azul = roda, vermelho =
    // balança) e vêm por nome na ficha de cada moto. Elas saem do chassi e do eixo que gira
    // e passam a pivotar no pivô real do quadro, de modo que a ponta do braço fica sempre
    // no cubo da roda: pneu, aro, disco e coroa giram no eixo; braço, pinça, suporte,
    // corrente e para-lama colado na balança só acompanham o curso da suspensão.
    public partial class MotoController
    {
        Transform balancaTras, balancaEixo;
        Vector3 balancaPivoLocal;   // pivô do braço no quadro (espaço do leanPivot)
        Vector3 balancaCuboLocal;   // cubo da roda em repouso (espaço do leanPivot)

        /// <summary>Nó que contém as peças da balança (null se a moto não tiver).</summary>
        public Transform BalancaTras => balancaTras;

        /// <summary>Nome confere com um padrão: "nome", "prefixo*" ou "prefixo*sufixo".</summary>
        public static bool NomeConfere(string nome, string padrao)
        {
            if (string.IsNullOrEmpty(padrao) || nome == null) return false;
            int e = padrao.IndexOf('*');
            if (e < 0) return nome == padrao;
            string ini = padrao.Substring(0, e), fim = padrao.Substring(e + 1);
            return nome.Length >= ini.Length + fim.Length && nome.StartsWith(ini, System.StringComparison.Ordinal) &&
                   nome.EndsWith(fim, System.StringComparison.Ordinal);
        }

        /// <param name="pivot">LeanPivot (espaço onde a moto está montada).</param>
        /// <param name="rearAxle">Eixo que gira a roda traseira.</param>
        /// <param name="modelo">Raiz do modelo instanciado.</param>
        /// <param name="pecas">Padrões de nome das peças da balança (medidos no Blender).</param>
        /// <param name="pivoRaios">Pivô do braço relativo ao cubo, em raios do pneu: (0, cima, frente).</param>
        /// <param name="raioPneu">Raio externo do pneu traseiro já em escala (m).</param>
        /// <param name="ossoPivo">Transform cuja posição é o pivô (osso da balança), quando o modelo tem.</param>
        public void MontarBalanca(Transform pivot, Transform rearAxle, Transform modelo, string[] pecas,
                                  Vector3 pivoRaios, float raioPneu, string ossoPivo = null)
        {
            if (balancaTras != null) { Destroy(balancaTras.gameObject); balancaTras = null; }
            balancaEixo = null;
            if (pivot == null || rearAxle == null || modelo == null) return;

            float raio = Mathf.Max(0.18f, raioPneu);
            Vector3 cubo = pivot.InverseTransformPoint(rearAxle.position);
            var mover = new List<Transform>();
            Transform osso = null;

            if (pecas != null && pecas.Length > 0)
                foreach (var t in modelo.GetComponentsInChildren<Transform>(true))
                {
                    if (t == rearAxle || rearAxle.IsChildOf(t)) continue;   // nunca leva o eixo junto
                    if (ossoPivo != null && osso == null && t.name == ossoPivo) osso = t;
                    foreach (var p in pecas)
                        if (NomeConfere(t.name, p)) { mover.Add(t); break; }
                }

            // pinça/suporte que o modelo deixou dentro do grupo da roda: peça fora do centro do cubo
            foreach (var r in rearAxle.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is SkinnedMeshRenderer || r.transform == rearAxle) continue;
                Vector3 c = pivot.InverseTransformPoint(r.bounds.center);
                float dz = c.z - cubo.z, dy = c.y - cubo.y;
                if (Mathf.Sqrt(dz * dz + dy * dy) > 0.40f * raio || c.z > cubo.z + 1.35f * raio) mover.Add(r.transform);
            }
            // só o mais alto de cada ramo (o filho vai junto com o pai)
            mover.RemoveAll(t => mover.Exists(o => o != t && t.IsChildOf(o)));
            if (mover.Count == 0) return;

            Vector3 piv = osso != null ? pivot.InverseTransformPoint(osso.position)
                                       : cubo + new Vector3(0f, pivoRaios.y * raio, pivoRaios.z * raio);
            piv.x = 0f;
            if (piv.z - cubo.z < 0.25f) piv = cubo + new Vector3(0f, 0.3f * raio, 1.8f * raio);   // pivô incoerente: estimativa

            balancaTras = new GameObject("Balanca_tras").transform;
            balancaTras.SetParent(pivot, false);
            balancaTras.localPosition = piv;
            balancaTras.localRotation = Quaternion.identity;
            balancaPivoLocal = piv;
            balancaCuboLocal = cubo;
            balancaEixo = rearAxle;
            foreach (var t in mover) t.SetParent(balancaTras, true);
        }

        // Ângulo do braço para a ponta ficar no cubo atual da roda; a roda é então posta
        // exatamente no arco da balança (o curso vertical puro deslocava o cubo para fora do braço).
        void AtualizarBalanca()
        {
            if (balancaTras == null || balancaEixo == null) return;
            Transform lp = balancaTras.parent;
            Vector3 a = lp.InverseTransformPoint(balancaEixo.position);
            if (!(float.IsFinite(a.x) && float.IsFinite(a.y) && float.IsFinite(a.z))) return;
            float y0 = balancaCuboLocal.y - balancaPivoLocal.y, z0 = balancaCuboLocal.z - balancaPivoLocal.z;
            float y1 = a.y - balancaPivoLocal.y, z1 = a.z - balancaPivoLocal.z;
            // rotação em +X (Unity): (y, z) -> (y cos - z sen, y sen + z cos)
            float ang = Mathf.Atan2(y0 * z1 - z0 * y1, y0 * y1 + z0 * z1) * Mathf.Rad2Deg;
            ang = Mathf.Clamp(ang, -30f, 30f);
            var rot = Quaternion.AngleAxis(ang, Vector3.right);
            balancaTras.localPosition = balancaPivoLocal;
            balancaTras.localRotation = rot;
            Vector3 ponta = balancaPivoLocal + rot * (balancaCuboLocal - balancaPivoLocal);
            balancaEixo.position = lp.TransformPoint(new Vector3(a.x, ponta.y, ponta.z));
        }
    }
}
