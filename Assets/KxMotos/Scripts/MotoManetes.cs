using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KxMotos
{
    // O Blender separa as ilhas e grava os pivôs. Os índices são resolvidos na malha nativa
    // para conservar UV, materiais e pesos das peças que permanecem fixas.
    internal sealed class MotoManetes
    {
        [Serializable] sealed class Catalogo { public Ficha[] motos; }
        [Serializable] sealed class Ficha { public int moto; public Manete[] manetes; public Manete acelerador, manoplaEsquerda; }
        [Serializable] sealed class CatalogoPunhosPG2 { public PunhoPG2[] motos; }
        [Serializable] sealed class PunhoPG2
        {
            public int moto;
            public string objeto, malha;
            public int vertices, topologia;
            public int[] intervalos;
        }
        [Serializable] sealed class Manete
        {
            public bool direita;
            public string nome;
            public Vector3 pivo;
            public Vector3[] amostras;
            public Vector3[] linha;
            public Vector3 eixo;
            public float raio;
            public int faces;
        }

        sealed class Malha
        {
            public Mesh instancia;
            public Renderer original;
            public SkinnedMeshRenderer visual;
            public MaterialPropertyBlock bloco;
        }

        const int Acelerador = 2;
        internal const float InicioCurso = .15f;
        readonly Transform[] pivos = new Transform[3];
        readonly Vector3[] eixos = new Vector3[3];
        readonly Vector3[][] linhas = new Vector3[2][];
        readonly Manete[] manoplas = new Manete[2];
        Transform direcao;
        readonly List<Malha> malhas = new List<Malha>();
        static Catalogo catalogo;
        static bool carregado;
        static CatalogoPunhosPG2 punhosPG2;
        static bool punhosPG2Carregados;

        public void Vincular(MotoController moto, int tipo)
        {
            Liberar();
            Array.Clear(pivos, 0, pivos.Length);
            Array.Clear(linhas, 0, linhas.Length);
            Array.Clear(manoplas, 0, manoplas.Length);
            direcao = moto.steerPivot;
            if (direcao == null) return;
            if (moto.modeloPG2)
            {
                VincularManetesPG2(moto);
                VincularAceleradorPG2(moto, tipo);
                return;
            }
            if (!carregado)
            {
                var arquivo = Resources.Load<TextAsset>("Pecas/manetes");
                catalogo = arquivo != null ? JsonUtility.FromJson<Catalogo>(arquivo.text) : null;
                carregado = true;
            }
            var ficha = Array.Find(catalogo?.motos ?? Array.Empty<Ficha>(), f => f.moto == tipo);
            if (ficha == null) return;
            manoplas[0] = ficha.manoplaEsquerda;
            manoplas[1] = ficha.acelerador;
            var comandos = new List<Manete>(ficha.manetes);
            if (ficha.acelerador != null && !string.IsNullOrEmpty(ficha.acelerador.nome)) comandos.Add(ficha.acelerador);
            foreach (var r in moto.leanPivot.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff) continue;
                var skin = r as SkinnedMeshRenderer;
                var filtro = r.GetComponent<MeshFilter>();
                Mesh fonte = skin != null ? skin.sharedMesh : filtro != null ? filtro.sharedMesh : null;
                if (fonte == null || !fonte.isReadable) continue;
                var lados = comandos.FindAll(m => r.name == m.nome
                    || r.name.StartsWith(m.nome + ".", StringComparison.Ordinal));
                if (lados.Count > 0) VincularMalha(moto, r, skin, fonte, lados);
            }
        }

        void VincularAceleradorPG2(MotoController moto, int tipo)
        {
            if (!punhosPG2Carregados)
            {
                var arquivo = Resources.Load<TextAsset>("Pecas/aceleradores_pg2");
                punhosPG2 = arquivo != null ? JsonUtility.FromJson<CatalogoPunhosPG2>(arquivo.text) : null;
                punhosPG2Carregados = true;
            }
            var ficha = Array.Find(punhosPG2?.motos ?? Array.Empty<PunhoPG2>(), f => f.moto == tipo);
            if (ficha?.intervalos == null || ficha.intervalos.Length == 0 || ficha.intervalos.Length % 2 != 0) return;
            foreach (var r in direcao.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name != ficha.objeto || !r.enabled || r.forceRenderingOff) continue;
                var fonte = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (fonte == null || !fonte.isReadable || fonte.name != ficha.malha || fonte.vertexCount != ficha.vertices)
                    continue;

                // Os índices vêm da costura da borracha autorada no Blender.
                int assinatura = unchecked((int)2166136261u);
                foreach (int indice in fonte.triangles)
                    assinatura = unchecked((assinatura ^ indice) * 16777619);
                if (assinatura != ficha.topologia) continue;

                var pesos = new BoneWeight[fonte.vertexCount];
                var fixo = new BoneWeight { weight0 = 1f };
                var gira = new BoneWeight { boneIndex0 = 1, weight0 = 1f };
                Array.Fill(pesos, fixo);
                for (int i = 0; i < ficha.intervalos.Length; i += 2)
                    Array.Fill(pesos, gira, ficha.intervalos[i], ficha.intervalos[i + 1]);

                var pivo = new GameObject("Pivô acelerador PG2").transform;
                pivo.SetParent(direcao, false);
                pivo.position = moto.leanPivot.TransformPoint(moto.riderGrip);
                eixos[Acelerador] = pivo.InverseTransformDirection(moto.leanPivot.TransformDirection(moto.gripAxis)).normalized;
                pivos[Acelerador] = pivo;

                var nova = Object.Instantiate(fonte);
                nova.name = fonte.name + " (punho do acelerador)";
                nova.bindposes = new[] { Matrix4x4.identity, pivo.worldToLocalMatrix * r.transform.localToWorldMatrix };
                nova.boneWeights = pesos;
                CriarVisualArticulado(r, nova, new[] { r.transform, pivo }, r.name);
                return;
            }
        }

        void VincularManetesPG2(MotoController moto)
        {
            foreach (var r in direcao.GetComponentsInChildren<MeshRenderer>())
            {
                string nome = r.name.ToLowerInvariant();
                if (nome != "manetefreio" && nome != "maneteembreagem" &&
                    nome != "freio 1" && nome != "freio 2") continue;
                var volume = MotoMontagem.VolumeLocal(r, direcao);
                if (volume.size.x < .045f || volume.size.x > .25f) continue;
                bool direita = volume.center.x > 0f;
                int lado = direita ? 1 : 0;
                Vector3 mao = direcao.InverseTransformPoint(moto.leanPivot.TransformPoint(
                    direita ? moto.riderGrip : moto.riderGripLeft));
                if (pivos[lado] != null || volume.SqrDistance(mao) > .13f * .13f) continue;
                var vertices = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (vertices == null || !vertices.isReadable) continue;
                var matriz = direcao.worldToLocalMatrix * r.transform.localToWorldMatrix;
                var pontos = vertices.vertices;
                for (int i = 0; i < pontos.Length; i++) pontos[i] = matriz.MultiplyPoint3x4(pontos[i]);
                float interno = direita ? volume.min.x : volume.max.x;
                float externo = direita ? volume.max.x : volume.min.x;

                Vector3 Secao(float trecho)
                {
                    float x = Mathf.Lerp(interno, externo, trecho);
                    var soma = Vector3.zero;
                    int n = 0;
                    foreach (var ponto in pontos)
                        if (Mathf.Abs(ponto.x - x) < .016f) { soma += ponto; n++; }
                    return n > 0 ? soma / n : new Vector3(x, volume.center.y, volume.center.z);
                }

                var pivo = new GameObject(direita ? "Pivô freio PG2" : "Pivô embreagem PG2").transform;
                pivo.SetParent(direcao, false);
                pivo.localPosition = Secao(.12f);
                pivos[lado] = pivo;
                eixos[lado] = Vector3.up;
                linhas[lado] = new[] { Secao(.36f) - pivo.localPosition, Secao(.60f) - pivo.localPosition,
                    Secao(.83f) - pivo.localPosition };
                r.transform.SetParent(pivo, true);
            }
        }

        void VincularMalha(MotoController moto, Renderer renderer, SkinnedMeshRenderer skin, Mesh fonte, List<Manete> lados)
        {
            Vector3[] pontos;
            if (skin != null)
            {
                var pose = new Mesh();
                skin.BakeMesh(pose, false);
                pontos = pose.vertices;
                Object.Destroy(pose);
            }
            else pontos = fonte.vertices;
            var matriz = moto.leanPivot.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < pontos.Length; i++) pontos[i] = matriz.MultiplyPoint3x4(pontos[i]);
            var grupos = new Ilhas(pontos, fonte.triangles);
            var ossos = new List<Transform>(skin != null ? skin.bones : new[] { renderer.transform });
            var bindposes = new List<Matrix4x4>(skin != null ? fonte.bindposes : new[] { Matrix4x4.identity });
            var pesos = skin != null ? fonte.boneWeights : new BoneWeight[pontos.Length];
            if (skin == null) for (int i = 0; i < pesos.Length; i++) pesos[i].weight0 = 1f;
            if (pesos.Length != pontos.Length || ossos.Count != bindposes.Count) return;
            int inicial = ossos.Count;

            foreach (var m in lados)
            {
                bool acelerador = m.eixo.sqrMagnitude > .1f;
                int lado = acelerador ? Acelerador : m.direita ? 1 : 0;
                if (pivos[lado] != null) continue;
                int ilha = grupos.Achar(m.amostras, m.faces);
                if (ilha < 0) continue;
                string nome = acelerador ? "Pivô acelerador" : m.direita ? "Pivô manete direito" : "Pivô manete esquerdo";
                var pivo = new GameObject(nome).transform;
                pivo.SetParent(moto.steerPivot, false);
                pivo.position = moto.leanPivot.TransformPoint(m.pivo);
                pivos[lado] = pivo;
                Vector3 eixo = acelerador ? moto.leanPivot.TransformDirection(m.eixo).normalized : moto.leanPivot.up;
                eixos[lado] = pivo.InverseTransformDirection(eixo);
                if (m.linha?.Length == 3)
                {
                    linhas[lado] = new Vector3[3];
                    for (int i = 0; i < 3; i++)
                        linhas[lado][i] = pivo.InverseTransformPoint(moto.leanPivot.TransformPoint(m.linha[i]));
                }
                for (int i = 0; i < pesos.Length; i++)
                    if (grupos.Raiz(i) == ilha) pesos[i] = new BoneWeight { boneIndex0 = ossos.Count, weight0 = 1f };
                ossos.Add(pivo);
                bindposes.Add(pivo.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            }
            if (ossos.Count == inicial) return;
            var nova = Object.Instantiate(fonte);
            nova.name = fonte.name + " (manetes articulados)";
            nova.bindposes = bindposes.ToArray();
            nova.boneWeights = pesos;
            if (skin != null)
            {
                skin.bones = ossos.ToArray();
                skin.sharedMesh = nova;
                malhas.Add(new Malha { instancia = nova });
                return;
            }
            CriarVisualArticulado(renderer, nova, ossos.ToArray());
        }

        void CriarVisualArticulado(Renderer renderer, Mesh nova, Transform[] ossos, string nome = "Malha com manetes articulados")
        {
            var go = new GameObject(nome);
            go.layer = renderer.gameObject.layer;
            go.transform.SetParent(renderer.transform, false);
            var visual = go.AddComponent<SkinnedMeshRenderer>();
            visual.sharedMesh = nova;
            visual.bones = ossos;
            visual.rootBone = renderer.transform;
            visual.sharedMaterials = renderer.sharedMaterials;
            visual.localBounds = nova.bounds;
            visual.shadowCastingMode = renderer.shadowCastingMode;
            visual.receiveShadows = renderer.receiveShadows;
            renderer.forceRenderingOff = true;
            malhas.Add(new Malha { instancia = nova, original = renderer, visual = visual, bloco = new MaterialPropertyBlock() });
        }

        public void Pose(float esquerda, float direita, float acelerador)
        {
            for (int i = 0; i < pivos.Length; i++)
            {
                if (pivos[i] == null) continue;
                float angulo = i == Acelerador ? -acelerador * 24f
                    : (i == 0 ? -1f : 1f) * Mathf.InverseLerp(InicioCurso, 1f, i == 0 ? esquerda : direita) * 13f;
                pivos[i].localRotation = Quaternion.AngleAxis(angulo, eixos[i]);
            }
            foreach (var malha in malhas)
            {
                if (malha.original == null) continue;
                malha.visual.enabled = malha.original.enabled;
                malha.original.GetPropertyBlock(malha.bloco);
                malha.visual.SetPropertyBlock(malha.bloco);
            }
        }

        public Vector3 Aplicar(bool direita, int indice, Vector3 ponto)
        {
            int lado = direita ? 1 : 0;
            var pivo = pivos[lado];
            if (pivo == null) return ponto;
            if (linhas[lado] != null) return pivo.TransformPoint(linhas[lado][indice]);
            return pivo.position + pivo.parent.rotation * (pivo.localRotation
                * (Quaternion.Inverse(pivo.parent.rotation) * (ponto - pivo.position)));
        }

        public bool Vinculado(bool direita) => pivos[direita ? 1 : 0] != null;
        public bool AceleradorVinculado => pivos[Acelerador] != null;

        public bool Manopla(bool direita, Vector3 original, out Vector3 centro, out Vector3 eixo, out float raio)
        {
            var medida = manoplas[direita ? 1 : 0];
            centro = original;
            eixo = Vector3.zero;
            raio = 0f;
            if (medida == null || medida.raio <= 0f || direcao == null) return false;
            eixo = direcao.TransformDirection(medida.eixo).normalized;
            centro = direcao.TransformPoint(medida.pivo - direcao.localPosition);
            // Proteção: medida antiga (moto reposicionada depois da medição no Blender) chegou a ficar 2–7 cm fora da
            // borracha e a mão ia para o ar. Longe mais de 2 cm do ponto da ficha (perpendicular ao eixo), usa a ficha.
            if (Vector3.ProjectOnPlane(original - centro, eixo).magnitude > .02f)
            {
                centro = original;
                eixo = Vector3.zero;
                raio = 0f;
                return false;
            }
            centro += eixo * Mathf.Clamp(Vector3.Dot(original - centro, eixo), -.021f, .021f);
            raio = medida.raio;
            return true;
        }

        public void Liberar()
        {
            foreach (var malha in malhas)
            {
                if (malha.original != null) malha.original.forceRenderingOff = false;
                if (malha.visual != null)
                {
                    malha.visual.enabled = false;
                    Object.Destroy(malha.visual.gameObject);
                }
                if (malha.instancia != null) Object.Destroy(malha.instancia);
            }
            malhas.Clear();
        }

        sealed class Ilhas
        {
            readonly int[] pai;
            readonly Vector3[] vertices;
            readonly Dictionary<int, int> faces = new Dictionary<int, int>();

            public Ilhas(Vector3[] pontos, int[] tris)
            {
                vertices = pontos;
                pai = new int[pontos.Length];
                var costura = new Dictionary<Vector3Int, int>();
                for (int i = 0; i < pontos.Length; i++)
                {
                    pai[i] = i;
                    var chave = Vector3Int.RoundToInt(pontos[i] * 100000f);
                    if (costura.TryGetValue(chave, out int duplicado)) pai[i] = duplicado;
                    else costura[chave] = i;
                }
                for (int i = 0; i < tris.Length; i += 3)
                {
                    pai[Raiz(tris[i + 1])] = Raiz(tris[i]);
                    pai[Raiz(tris[i + 2])] = Raiz(tris[i]);
                }
                for (int i = 0; i < tris.Length; i += 3)
                {
                    int grupo = Raiz(tris[i]);
                    faces.TryGetValue(grupo, out int n);
                    faces[grupo] = n + 1;
                }
            }

            public int Raiz(int i)
            {
                while (i != pai[i]) { pai[i] = pai[pai[i]]; i = pai[i]; }
                return i;
            }

            public int Achar(Vector3[] amostras, int contagemFaces)
            {
                int grupo = -1;
                foreach (var ponto in amostras)
                {
                    float melhor = .003f * .003f;
                    int escolhido = -1;
                    for (int i = 0; i < vertices.Length; i++)
                    {
                        float d = (vertices[i] - ponto).sqrMagnitude;
                        if (d < melhor) { melhor = d; escolhido = Raiz(i); }
                    }
                    if (escolhido < 0 || grupo >= 0 && escolhido != grupo) return -1;
                    grupo = escolhido;
                }
                return faces.TryGetValue(grupo, out int n) && n == contagemFaces ? grupo : -1;
            }
        }
    }
}
