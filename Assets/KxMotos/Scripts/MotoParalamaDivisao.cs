using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// O perfil da oficina recorta o paralama dianteiro de fábrica ("Original_Paralama") das malhas do modelo
    /// e o pendura na direção, acompanhando também o curso do garfo (PecaArticulada 1). O recorte automático
    /// levou junto ilhas de malha que NÃO são paralama: bico/tomadas de ar da carenagem (S1000 RR), peças do
    /// farol e da mesa (Twister). Elas viravam com o guidão e subiam/desciam com a suspensão, abrindo buracos
    /// na carenagem. Aqui cada ilha (triângulos conectados) é reavaliada pela geometria real da roda:
    /// paralama envolve o pneu (raio do pneu + folga, acima do eixo, no plano da roda); o resto volta para onde
    /// a peça de origem está presa — no quadro (fixa) ou na mesa (vira, mas sem o curso do garfo).
    /// Resultado calculado uma vez por malha e guardado (as malhas do perfil são assets compartilhados).
    /// </summary>
    public static class MotoParalamaDivisao
    {
        public sealed class Divisao { public Mesh paralama, resto; public int trisParalama, trisResto; }
        static readonly Dictionary<Mesh, Divisao> cache = new Dictionary<Mesh, Divisao>();

        /// <summary>Folga radial além do pneu para ainda contar como paralama (m). Medido nas 6 motos: os
        /// paralamas reais vão até raio + 0,08 m (Twister); o bico da S1000 RR começa em raio + 0,095 m.</summary>
        const float Folga = 0.09f;
        /// <summary>Suportes do paralama nas bengalas: até esta distância da linha da bengala (m).</summary>
        const float Bengala = 0.06f;
        /// <summary>Fração mínima de vértices da ilha dentro do envelope do paralama.</summary>
        const float Fracao = 0.6f;

        /// <summary>Raio do pneu dianteiro (o mesmo critério do bake do perfil: materiais de borracha).</summary>
        public static float RaioDianteiro(MotoController m)
        {
            float raio = m.wheelRadius;
            if (m.wheelVisuals == null || m.wheelVisuals.Length == 0 || m.wheelVisuals[0] == null) return raio;
            foreach (var r in m.wheelVisuals[0].GetComponentsInChildren<Renderer>())
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    string n = mat.name.ToLowerInvariant();
                    if (n.Contains("pneu") || n.Contains("tire") || n.Contains("tyre") || n.Contains("borracha") || n.Contains("rubber"))
                    {
                        // diâmetro do pneu no espaço do leanPivot (independe de onde a moto está no mundo)
                        var mf = r.GetComponent<MeshFilter>(); var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : mf != null ? mf.sharedMesh : null;
                        if (mesh == null) continue;
                        var b = mesh.bounds; Matrix4x4 M = m.leanPivot.worldToLocalMatrix * r.transform.localToWorldMatrix;
                        float d = Mathf.Max(M.MultiplyVector(new Vector3(b.extents.x, 0, 0)).magnitude,
                                  Mathf.Max(M.MultiplyVector(new Vector3(0, b.extents.y, 0)).magnitude, M.MultiplyVector(new Vector3(0, 0, b.extents.z)).magnitude));
                        raio = Mathf.Max(raio, d);
                    }
                }
            return raio;
        }

        /// <summary>A malha de origem (t) está presa na direção? Renderer comum: pelo pai. Com esqueleto: pelos ossos.</summary>
        public static bool OrigemVira(Transform t, MotoController m)
        {
            if (m.steerPivot == null || t == null) return false;
            if (t.IsChildOf(m.steerPivot)) return true;
            var sk = t.GetComponent<SkinnedMeshRenderer>();
            if (sk == null || sk.sharedMesh == null) return false;
            var bones = sk.bones; var vira = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++) vira[i] = bones[i] != null && bones[i].IsChildOf(m.steerPivot);
            var bpv = sk.sharedMesh.GetBonesPerVertex(); var bw = sk.sharedMesh.GetAllBoneWeights();
            if (bpv.Length == 0) return false;
            float soma = 0f; int k = 0;
            for (int v = 0; v < bpv.Length; v++)
                for (int j = 0; j < bpv[v]; j++, k++) if (bw[k].boneIndex < vira.Length && vira[bw[k].boneIndex]) soma += bw[k].weight;
            return soma > bpv.Length * .5f;
        }

        /// <summary>Divide o fragmento. Devolve null quando tudo é paralama (nada a mudar).
        /// <paramref name="espaco"/>: transform em cujo espaço local estão os vértices da malha.</summary>
        public static Divisao Dividir(Mesh malha, Transform espaco, MotoController m)
        {
            if (malha == null || !malha.isReadable || m.wheelVisuals == null || m.wheelVisuals.Length == 0 || m.wheelVisuals[0] == null) return null;
            if (cache.TryGetValue(malha, out var pronta)) return pronta;

            var v = malha.vertices; int nv = v.Length;
            Matrix4x4 M = m.leanPivot.worldToLocalMatrix * espaco.localToWorldMatrix;
            Vector3 eixo = m.leanPivot.InverseTransformPoint(m.wheelVisuals[0].position);
            // raio do pneu apoiado = altura do eixo (a moto é montada com os pneus no chão, y = 0 do leanPivot);
            // a caixa da malha do pneu sai maior (banda/flancos) e deixava passar o bico da carenagem
            float raio = eixo.y > .15f && eixo.y < .45f ? eixo.y : RaioDianteiro(m);
            Vector3 coluna = m.steerAxis.sqrMagnitude > 1e-6f ? m.steerAxis.normalized : new Vector3(0f, .9f, -.42f).normalized;
            var dentro = new bool[nv];
            for (int i = 0; i < nv; i++)
            {
                var q = M.MultiplyPoint3x4(v[i]) - eixo;
                // envolve o pneu (no plano da roda, acima do eixo)...
                bool envelope = Mathf.Abs(q.x) < .2f && q.y > -.05f && new Vector2(q.y, q.z).magnitude < raio + Folga;
                // ...ou está nas bengalas (suportes do paralama/pinça): perto da linha que sobe do eixo
                // paralela à coluna, do lado de fora do pneu
                float s = q.y * coluna.y + q.z * coluna.z;
                var lateral = new Vector2(q.y - s * coluna.y, q.z - s * coluna.z);
                bool bengala = Mathf.Abs(q.x) > .03f && Mathf.Abs(q.x) < .17f && s > -.05f && s < .45f && lateral.magnitude < Bengala;
                dentro[i] = envelope || bengala;
            }

            // ilhas: triângulos ligados por vértice (união-busca sobre os índices)
            var pai = new int[nv]; for (int i = 0; i < nv; i++) pai[i] = i;
            int Raiz(int a) { while (pai[a] != a) { pai[a] = pai[pai[a]]; a = pai[a]; } return a; }
            var subs = new int[malha.subMeshCount][];
            for (int s = 0; s < subs.Length; s++)
            {
                subs[s] = malha.GetTriangles(s);
                var t = subs[s];
                for (int i = 0; i < t.Length; i += 3) { int a = Raiz(t[i]); pai[Raiz(t[i + 1])] = a; pai[Raiz(t[i + 2])] = a; }
            }
            var total = new Dictionary<int, int>(); var dent = new Dictionary<int, int>();
            var visto = new bool[nv];
            for (int s = 0; s < subs.Length; s++)
                foreach (int i in subs[s])
                {
                    if (visto[i]) continue; visto[i] = true;
                    int r = Raiz(i);
                    total[r] = total.TryGetValue(r, out int a) ? a + 1 : 1;
                    if (dentro[i]) dent[r] = dent.TryGetValue(r, out int b) ? b + 1 : 1;
                }
            bool IlhaParalama(int vert) { int r = Raiz(vert); dent.TryGetValue(r, out int d); return d >= Fracao * total[r]; }

            var pSubs = new List<int>[subs.Length]; var rSubs = new List<int>[subs.Length];
            int np = 0, nr = 0;
            for (int s = 0; s < subs.Length; s++)
            {
                pSubs[s] = new List<int>(); rSubs[s] = new List<int>();
                var t = subs[s];
                for (int i = 0; i < t.Length; i += 3)
                {
                    var alvo = IlhaParalama(t[i]) ? pSubs[s] : rSubs[s];
                    alvo.Add(t[i]); alvo.Add(t[i + 1]); alvo.Add(t[i + 2]);
                    if (alvo == pSubs[s]) np++; else nr++;
                }
            }
            Divisao d0 = null;
            if (nr > 0)
            {
                d0 = new Divisao { trisParalama = np, trisResto = nr };
                d0.paralama = np > 0 ? Copia(malha, pSubs, malha.name + "_paralama") : null;
                d0.resto = Copia(malha, rSubs, malha.name + "_carenagem");
            }
            cache[malha] = d0;
            if (Debug.isDebugBuild || Application.isEditor)
                Debug.Log("[KxMotos] Paralama " + malha.name + ": raio do pneu " + raio.ToString("F3") + " m, " + np + " triângulos ficam no paralama, " + nr + " voltam para a carenagem/mesa.");
            return d0;
        }

        static Mesh Copia(Mesh src, List<int>[] subs, string nome)
        {
            var mesh = Object.Instantiate(src);   // mesmos vértices/UV/normais; só os triângulos mudam
            mesh.name = nome;
            mesh.subMeshCount = subs.Length;
            for (int s = 0; s < subs.Length; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
