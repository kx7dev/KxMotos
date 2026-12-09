using UnityEngine;

namespace KxMotos
{
    /// <summary>Amortecedor traseiro articulado: o olhal de cima fica preso ao quadro e o de baixo
    /// acompanha a balança. A peça gira para apontar do olhal superior ao inferior e muda de
    /// comprimento só ao longo do próprio eixo (mola e haste comprimem ou esticam com o curso).
    /// Os pontos e a malha vêm do perfil da moto (MotoOficinaPerfil.amortecedores), autorados
    /// por Tools/Oficina/KxAutoriaFolgaPneus.cs (Amortecedores) a partir da geometria original do modelo.</summary>
    [DefaultExecutionOrder(130)]
    public sealed class AmortecedorArticulado : MonoBehaviour
    {
        MotoController moto;
        Vector3 topo, baseRepouso, eixoRepouso;
        float comprimentoRepouso;
        Quaternion alinhar;

        /// <summary>Comprimento atual dividido pelo de repouso (1 = repouso, menor = comprimido).</summary>
        public float Razao { get; private set; } = 1f;

        public static AmortecedorArticulado Criar(MotoController m, MotoOficinaPerfil.Amortecedor a, int camada)
        {
            if (m == null || a == null || a.malha == null) return null;
            Vector3 eixo = a.baseInferior - a.topo;
            if (eixo.sqrMagnitude < 1e-6f) return null;
            var g = new GameObject("Amortecedor_" + a.malha.name) { layer = camada };
            g.transform.SetParent(m.leanPivot, false);
            var malha = new GameObject("Malha") { layer = camada };
            malha.transform.SetParent(g.transform, false);
            malha.AddComponent<MeshFilter>().sharedMesh = a.malha;
            var r = malha.AddComponent<MeshRenderer>();
            r.sharedMaterials = a.materiais;
            if (!string.IsNullOrEmpty(a.origem)) malha.AddComponent<MaterialOrigemPeca>().caminho = a.origem;
            var c = g.AddComponent<AmortecedorArticulado>();
            c.moto = m; c.topo = a.topo; c.baseRepouso = a.baseInferior; c.eixoRepouso = eixo;
            c.comprimentoRepouso = eixo.magnitude;
            c.alinhar = Quaternion.FromToRotation(Vector3.down, eixo / c.comprimentoRepouso);
            var inv = Quaternion.Inverse(c.alinhar);
            g.transform.localPosition = a.topo;
            g.transform.localRotation = c.alinhar;
            malha.transform.localRotation = inv;
            malha.transform.localPosition = inv * (-a.topo);
            return c;
        }

        /// <summary>Olhal inferior agora, no espaço do LeanPivot: o ponto de repouso levado pela
        /// rotação atual da balança (que fica sem rotação em repouso, ver MotoBalanca).</summary>
        Vector3 BaseAtual()
        {
            var bt = moto.BalancaTras;
            if (bt == null || bt.parent == null) return baseRepouso;
            var lp = moto.leanPivot;
            Vector3 noPai = bt.parent.InverseTransformPoint(lp.TransformPoint(baseRepouso));
            Vector3 agora = bt.localPosition + bt.localRotation * (noPai - bt.localPosition);
            return lp.InverseTransformPoint(bt.parent.TransformPoint(agora));
        }

        void LateUpdate()
        {
            if (moto == null) return;
            Vector3 eixo = BaseAtual() - topo;
            float comprimento = eixo.magnitude;
            if (!(comprimento > 1e-4f) || !float.IsFinite(comprimento)) return;
            Razao = Mathf.Clamp(comprimento / comprimentoRepouso, .5f, 1.5f);
            transform.localPosition = topo;
            transform.localRotation = Quaternion.FromToRotation(eixoRepouso, eixo) * alinhar;
            transform.localScale = new Vector3(1f, Razao, 1f);
        }
    }
}
