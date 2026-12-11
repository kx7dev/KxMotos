using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KxMotos
{
    public partial class ChaseCamera
    {
        struct RecorteFP
        {
            public SkinnedMeshRenderer renderer;
            public Mesh original, bracos;
            public bool ocultoAntes;
        }

        readonly List<RecorteFP> recortesFP = new();
        Transform modeloRecortado;
        bool bracosDisponiveis, recorteAplicado, visaoMontada;

        bool PrepararMalhaPrimeiraPessoa(Rider piloto)
        {
            var modelo = piloto != null ? piloto.ModeloDaVisao : null;
            if (modelo == modeloRecortado) return bracosDisponiveis;
            LiberarMalhasPrimeiraPessoa();
            modeloRecortado = modelo;
            if (modelo == null) return false;

            var indices = new List<int>();
            var selecionados = new List<int>();
            foreach (var renderer in modelo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh original = renderer.sharedMesh;
                if (original == null || !original.isReadable) continue;
                var ossos = renderer.bones;
                var pesos = original.boneWeights;
                if (ossos.Length == 0 || pesos.Length != original.vertexCount) continue;
                var braco = new bool[ossos.Length];
                var mangas = new int[ossos.Length];
                for (int i = 0; i < ossos.Length; i++)
                {
                    braco[i] = piloto.OssoVisivelPrimeiraPessoa(ossos[i]);
                    mangas[i] = piloto.LadoDaMangaPrimeiraPessoa(ossos[i]);
                }
                var vertices = original.vertices;
                var bindPoses = original.bindposes;
                var eixoE = EixoDaManga(ossos, bindPoses, piloto.OmbroEsquerdoDaVisao, piloto.CotoveloEsquerdoDaVisao);
                var eixoD = EixoDaManga(ossos, bindPoses, piloto.OmbroDireitoDaVisao, piloto.CotoveloDireitoDaVisao);

                var visivel = new bool[pesos.Length];
                for (int i = 0; i < pesos.Length; i++)
                {
                    var p = pesos[i];
                    Vector3 vertice = vertices[i];
                    // A manga distal conduz o antebraço para fora do quadro. A região do ombro fica fora do recorte.
                    bool mangaE = eixoE.eixo != Vector3.zero && Vector3.Dot(vertice - eixoE.origem, eixoE.eixo) > .32f;
                    bool mangaD = eixoD.eixo != Vector3.zero && Vector3.Dot(vertice - eixoD.origem, eixoD.eixo) > .32f;
                    visivel[i] = PesoVisivel(braco, mangas, mangaE, mangaD, p.boneIndex0, p.weight0)
                        + PesoVisivel(braco, mangas, mangaE, mangaD, p.boneIndex1, p.weight1)
                        + PesoVisivel(braco, mangas, mangaE, mangaD, p.boneIndex2, p.weight2)
                        + PesoVisivel(braco, mangas, mangaE, mangaD, p.boneIndex3, p.weight3) >= .5f;
                }

                Mesh malha = null;
                for (int s = 0; s < original.subMeshCount; s++)
                {
                    if (original.GetTopology(s) != MeshTopology.Triangles) continue;
                    original.GetTriangles(indices, s);
                    selecionados.Clear();
                    for (int i = 0; i + 2 < indices.Count; i += 3)
                    {
                        int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                        if (!visivel[a] || !visivel[b] || !visivel[c]) continue;
                        selecionados.Add(a);
                        selecionados.Add(b);
                        selecionados.Add(c);
                    }
                    if (malha == null && selecionados.Count != 0)
                    {
                        malha = Instantiate(original);
                        malha.name = original.name + " · antebraços em primeira pessoa";
                        for (int anterior = 0; anterior < s; anterior++) malha.SetTriangles(System.Array.Empty<int>(), anterior, false);
                    }
                    if (malha != null) malha.SetTriangles(selecionados, s, false);
                }
                recortesFP.Add(new RecorteFP { renderer = renderer, original = original, bracos = malha });
                bracosDisponiveis |= malha != null;
            }
            return bracosDisponiveis;
        }

        static (Vector3 origem, Vector3 eixo) EixoDaManga(Transform[] ossos, Matrix4x4[] poses, Transform ombro, Transform cotovelo)
        {
            if (ombro == null || cotovelo == null) return default;
            int a = System.Array.IndexOf(ossos, ombro), b = System.Array.IndexOf(ossos, cotovelo);
            if (a < 0 || b < 0 || a >= poses.Length || b >= poses.Length) return default;
            Vector3 origem = poses[a].inverse.MultiplyPoint3x4(Vector3.zero);
            Vector3 eixo = poses[b].inverse.MultiplyPoint3x4(Vector3.zero) - origem;
            return eixo.sqrMagnitude > 1e-8f ? (origem, eixo / eixo.sqrMagnitude) : default;
        }

        static float PesoVisivel(bool[] braco, int[] mangas, bool mangaE, bool mangaD, int osso, float peso)
        {
            if ((uint)osso >= (uint)braco.Length) return 0f;
            return braco[osso] || mangas[osso] < 0 && mangaE || mangas[osso] > 0 && mangaD ? peso : 0f;
        }

        void UsarMalhaPrimeiraPessoa(bool usar)
        {
            if (usar == recorteAplicado || !bracosDisponiveis) return;
            for (int i = 0; i < recortesFP.Count; i++)
            {
                var recorte = recortesFP[i];
                if (recorte.renderer == null) continue;
                if (usar)
                {
                    recorte.ocultoAntes = recorte.renderer.forceRenderingOff;
                    if (recorte.bracos != null) recorte.renderer.sharedMesh = recorte.bracos;
                    else recorte.renderer.forceRenderingOff = true;
                    recortesFP[i] = recorte;
                }
                else
                {
                    if (recorte.bracos != null) recorte.renderer.sharedMesh = recorte.original;
                    recorte.renderer.forceRenderingOff = recorte.ocultoAntes;
                }
            }
            recorteAplicado = usar;
        }

        void AntesDaCameraFP(ScriptableRenderContext _, Camera camera)
        {
            if (camera == cam && visaoMontada) UsarMalhaPrimeiraPessoa(true);
        }

        void DepoisDaCameraFP(ScriptableRenderContext _, Camera camera)
        {
            if (camera == cam) UsarMalhaPrimeiraPessoa(false);
        }

        void LiberarMalhasPrimeiraPessoa()
        {
            UsarMalhaPrimeiraPessoa(false);
            foreach (var recorte in recortesFP)
                if (recorte.bracos != null) Destroy(recorte.bracos);
            recortesFP.Clear();
            modeloRecortado = null;
            bracosDisponiveis = false;
        }

#if UNITY_EDITOR
        public void UsarMalhaPrimeiraPessoaEditor(bool usar) => UsarMalhaPrimeiraPessoa(usar && visaoMontada);
#endif
    }

    public partial class Rider
    {
        internal Transform ModeloDaVisao => model;
        internal Transform OmbroEsquerdoDaVisao => upL;
        internal Transform OmbroDireitoDaVisao => upR;
        internal Transform CotoveloEsquerdoDaVisao => loL;
        internal Transform CotoveloDireitoDaVisao => loR;

        internal bool OssoVisivelPrimeiraPessoa(Transform osso) => osso != null &&
            ((loL != null && (osso == loL || osso.IsChildOf(loL))) ||
             (loR != null && (osso == loR || osso.IsChildOf(loR))));

        internal int LadoDaMangaPrimeiraPessoa(Transform osso)
        {
            if (osso == null) return 0;
            if (upL != null && (osso == upL || osso.IsChildOf(upL))) return -1;
            if (upR != null && (osso == upR || osso.IsChildOf(upR))) return 1;
            return 0;
        }
    }
}
