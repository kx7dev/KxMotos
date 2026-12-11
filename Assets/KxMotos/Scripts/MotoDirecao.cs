using System.Collections.Generic;
using UnityEngine;

namespace KxMotos
{
    /// <summary>
    /// Direção por moto, medida na geometria montada pelo próprio jogo (Tools/Oficina/KxExportarDirecao.cs +
    /// ArtSources/KxBlender/kx_direcao_unity.py, varredura de batente a batente com BVH):
    ///  - Batente: até onde o guidão vira antes de alguma peça rígida da direção atravessar, à vista, uma peça
    ///    presa no quadro (tanque, carenagem, radiador). É o batente mecânico que a moto real tem.
    ///  - Cabos: chicotes e cabos que o modelo traz rígidos (presos no guidão ou no quadro) e que no
    ///    esterço atravessavam carenagem/motor. Passam a flexionar: a ponta de cima acompanha o guidão, a de
    ///    baixo fica no quadro (skinning de dois ossos na GPU, sem custo de CPU por quadro).
    /// Aplicado depois do perfil da oficina (MotoMontagem), para não mudar caminhos nem grupos de peças.
    /// </summary>
    public static class MotoDirecao
    {
        public sealed class Cabo
        {
            public string Nome;          // nome do nó/renderer no modelo (ex.: "Object_98")
            public string Pai;           // parte do nome de um ancestral (os .glb do Sketchfab repetem "Object_N")
            public float Fixo, Vira;     // altura ao longo da coluna (m, a partir do steerPivot): abaixo de Fixo
                                         // fica no quadro; acima de Vira acompanha o guidão; entre os dois, curva
        }
        public sealed class Ficha
        {
            public float Batente = 45f;
            public Cabo[] Cabos = new Cabo[0];
        }

        /// <summary>Índice = tipo da moto (KxGame.MotoNomes): XJ6F, CG, PCX, CB500X, Twister, S1000 RR.</summary>
        public static readonly Ficha[] Fichas =
        {
            new Ficha { Batente = 30f },                                        // XJ6F
            new Ficha { Batente = 40f },                                        // CG 125
            new Ficha { Batente = 38f },                                        // PCX
            new Ficha { Batente = 34f, Cabos = new[] { new Cabo { Nome = "Object_98", Pai = "BASE_CB500X_Handlebar", Fixo = -0.16f, Vira = 0.08f } } }, // CB500X
            new Ficha { Batente = 34f, Cabos = new[] { new Cabo { Nome = "Object_10", Pai = "cabos_fixos", Fixo = -0.10f, Vira = 0.08f } } }, // Twister
            new Ficha { Batente = 28f },                                        // S1000 RR
            new Ficha { Batente = 32f },                                        // Brutale: calibração de autoria, validar folgas
            new Ficha { Batente = 38f },                                        // Africa Twin
            new Ficha { Batente = 30f },                                        // Streetfighter V4 S
            new Ficha { Batente = 38f, Cabos = new[] { new Cabo { Nome = "Cabos_direcao", Pai = "", Fixo = -.03f, Vira = .10f } } }, // CG 160: raio mínimo de giro de 2,10 m (manual)
        };

        public static Ficha Para(int kind) => kind >= 0 && kind < Fichas.Length ? Fichas[kind] : null;

        public static void Aplicar(MotoController m, int kind)
        {
            if(MotoCursoVisual.ModoAutoria)return;
            var f = Para(kind);
            if (m == null || f == null) return;
            m.batenteDirecao = f.Batente;
            if (m.steerPivot == null) return;
            foreach (var c in f.Cabos)
            {
                foreach (var r in m.leanPivot.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == c.Nome && TemAncestral(r.transform, c.Pai, m.leanPivot) && r.GetComponent<CaboFlexivel.Marca>() == null) Flexionar(m, r, c);
            }
            if (kind == MotoCG160.Tipo) MotoCG160.PecasVivas(m); else m.GetComponent<MotoCG160Pecas>()?.Limpar();
        }

        static bool TemAncestral(Transform t, string parte, Transform raiz)
        {
            if (string.IsNullOrEmpty(parte)) return true;
            for (var p = t.parent; p != null && p != raiz; p = p.parent) if (p.name.Contains(parte)) return true;
            return false;
        }

        static void Flexionar(MotoController m, MeshRenderer r, Cabo c)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            var src = mf.sharedMesh;
            var lean = m.leanPivot; var steer = m.steerPivot;
            Vector3 eixo = m.steerAxis.normalized, ponto = lean.InverseTransformPoint(steer.position);

            // ossos: um no quadro (leanPivot) e um no guidão (steerPivot), ambos na pose atual
            var ossoFixo = new GameObject(r.name + "_ossoQuadro").transform; ossoFixo.SetParent(lean, false);
            var ossoVira = new GameObject(r.name + "_ossoGuidao").transform; ossoVira.SetParent(steer, false);
            ossoVira.position = ossoFixo.position; ossoVira.rotation = ossoFixo.rotation;

            var mesh = Object.Instantiate(src); mesh.name = src.name + "_flex";
            var v = src.vertices; Matrix4x4 M = lean.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var pesos = new BoneWeight[v.Length]; int vira = 0, fixo = 0;
            for (int i = 0; i < v.Length; i++)
            {
                float s = Vector3.Dot(M.MultiplyPoint3x4(v[i]) - ponto, eixo);
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c.Fixo, c.Vira, s));
                pesos[i] = new BoneWeight { boneIndex0 = 1, weight0 = w, boneIndex1 = 0, weight1 = 1f - w };
                if (w > .99f) vira++; else if (w < .01f) fixo++;
            }
            mesh.boneWeights = pesos;
            mesh.bindposes = new[] { ossoFixo.worldToLocalMatrix * r.transform.localToWorldMatrix, ossoVira.worldToLocalMatrix * r.transform.localToWorldMatrix };

            var g = new GameObject(r.name + "_flex"); g.layer = r.gameObject.layer;
            g.transform.SetParent(r.transform, false);
            var sk = g.AddComponent<SkinnedMeshRenderer>();
            sk.sharedMesh = mesh; sk.bones = new[] { ossoFixo, ossoVira }; sk.rootBone = ossoFixo;
            sk.quality = SkinQuality.Bone2; sk.updateWhenOffscreen = true;
            sk.sharedMaterials = r.sharedMaterials; sk.shadowCastingMode = r.shadowCastingMode; sk.receiveShadows = r.receiveShadows;
            r.forceRenderingOff = true;    // o original continua existindo (oficina/pintura o referenciam), só não desenha
            g.AddComponent<CaboFlexivel>().Configurar(r, sk, mesh);
            r.gameObject.AddComponent<CaboFlexivel.Marca>();
            Debug.Log("[KxMotos] Direção: " + r.name + " flexível (" + vira + " vértices no guidão, " + fixo + " no quadro, " + (v.Length - vira - fixo) + " curvando).");
        }
    }

    /// <summary>Cópia com esqueleto de um cabo: segue a visibilidade e os materiais do renderer original.</summary>
    public sealed class CaboFlexivel : MonoBehaviour
    {
        public sealed class Marca : MonoBehaviour { }
        MeshRenderer original; SkinnedMeshRenderer pele; Mesh malha;
        readonly List<Material> materiais=new List<Material>();
        readonly List<Material> anteriores=new List<Material>();
        MaterialPropertyBlock bloco;
        public void Configurar(MeshRenderer o, SkinnedMeshRenderer s, Mesh m)
        {
            original=o;pele=s;malha=m;bloco=new MaterialPropertyBlock();o.GetSharedMaterials(anteriores);
        }
        void LateUpdate()
        {
            if (original == null) { Destroy(gameObject); return; }
            bool ver = original.enabled;
            if (pele.enabled != ver) pele.enabled = ver;
            // A oficina pinta por MaterialPropertyBlock, sem trocar sharedMaterial.
            // Copiar todos os submateriais preserva pintura/acabamento nos cabos e comandos.
            materiais.Clear();original.GetSharedMaterials(materiais);
            bool mudou=materiais.Count!=anteriores.Count;
            for(int i=0;!mudou&&i<materiais.Count;i++)mudou=materiais[i]!=anteriores[i];
            if(mudou){pele.SetSharedMaterials(materiais);anteriores.Clear();anteriores.AddRange(materiais);}
            original.GetPropertyBlock(bloco);pele.SetPropertyBlock(bloco);
            for(int i=0;i<materiais.Count;i++){original.GetPropertyBlock(bloco,i);pele.SetPropertyBlock(bloco,i);}
        }
        void OnDestroy() { if (malha != null) Destroy(malha); }
    }
}
