using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Pose T de referência do esqueleto do Mixamo (65 ossos), igual para todos os clipes de Art/Locomocao.
    ///
    /// Os FBX baixados "sem malha" não trazem pose de descanso: o Unity usava o PRIMEIRO QUADRO da animação como se fosse
    /// a pose T (canela a 35° no Run, pé virado 47°), cada clipe com uma referência torta diferente. Como o retarget Humanoid
    /// transporta a diferença entre a pose e a referência, perna e pé chegavam tortos no MotocaLoko. Aqui a pose sai da
    /// malha (bindposes de um FBX com malha), esticada em T com a mesma receita do Rider.BuildAvatar, e o
    /// KxLocomocaoImport grava essa pose no Avatar de origem de todos os clipes.
    /// </summary>
    public static class KxPoseReferenciaMixamo
    {
        public const string Arquivo = "Assets/KxMotos/Editor/KxPoseReferenciaMixamo.json";
        const string ComMalha = "Assets/KxMotos/Art/Locomocao/IdleVariant.fbx";
        const string P = "mixamorig:";

        [Serializable] public sealed class Osso { public string nome; public Vector3 posicao; public Quaternion rotacao; }
        [Serializable] public sealed class Ligacao { public string humano, osso; }
        [Serializable] public sealed class Pose { public Osso[] ossos; public Ligacao[] humano; }

        public static Pose Ler() => File.Exists(Arquivo) ? JsonUtility.FromJson<Pose>(File.ReadAllText(Arquivo)) : null;

        /// <summary>Descrição humana com a pose T de referência. raiz = nome do objeto raiz que o Unity dá ao modelo.</summary>
        public static HumanDescription Aplicar(HumanDescription d, string raiz, Pose pose)
        {
            var esqueleto = new List<SkeletonBone>();
            SkeletonBone topo = d.skeleton != null && d.skeleton.Length > 0 && !d.skeleton[0].name.StartsWith(P, StringComparison.Ordinal)
                ? d.skeleton[0] : new SkeletonBone { name = raiz };
            topo.position = Vector3.zero; topo.rotation = Quaternion.identity; topo.scale = Vector3.one;
            esqueleto.Add(topo);
            foreach (var o in pose.ossos)
                esqueleto.Add(new SkeletonBone { name = o.nome, position = o.posicao, rotation = o.rotacao, scale = Vector3.one });
            d.skeleton = esqueleto.ToArray();
            d.human = pose.humano.Select(l => new HumanBone { humanName = l.humano, boneName = l.osso, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            d.upperArmTwist = d.lowerArmTwist = d.upperLegTwist = d.lowerLegTwist = .5f;
            d.armStretch = d.legStretch = .05f;
            d.feetSpacing = 0f;
            d.hasTranslationDoF = false;
            return d;
        }

        [MenuItem("KxMotos/Locomoção/Gerar pose T de referência do Mixamo")]
        public static void Gerar()
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ComMalha);
            var pele = modelo != null ? modelo.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (pele == null) throw new InvalidOperationException(ComMalha + " precisa ser um FBX do Mixamo com malha (With Skin).");
            var go = UnityEngine.Object.Instantiate(modelo);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                pele = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                // pose em que a malha foi presa aos ossos (do pai para o filho)
                var presa = new Dictionary<Transform, Matrix4x4>();
                for (int i = 0; i < pele.bones.Length; i++)
                    presa[pele.bones[i]] = pele.transform.localToWorldMatrix * pele.sharedMesh.bindposes[i].inverse;
                var todos = go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(P, StringComparison.Ordinal)).ToArray();
                foreach (var t in todos)
                    if (presa.TryGetValue(t, out var m)) t.SetPositionAndRotation(m.GetColumn(3), m.rotation);
                    else t.localRotation = Quaternion.identity;   // pontas dos dedos e da cabeça, sem pele

                Transform B(string n) => todos.First(t => t.name == P + n);
                void Mirar(string a, string b, Vector3 dir)
                {
                    Transform ta = B(a), tb = B(b);
                    ta.rotation = Quaternion.FromToRotation(tb.position - ta.position, dir) * ta.rotation;
                }
                foreach (var (lado, x) in new[] { ("Left", Vector3.left), ("Right", Vector3.right) })
                {
                    Mirar(lado + "Arm", lado + "ForeArm", x);
                    Mirar(lado + "ForeArm", lado + "Hand", x);
                    Mirar(lado + "Hand", lado + "HandMiddle1", x);
                    Mirar(lado + "UpLeg", lado + "Leg", Vector3.down);
                    Mirar(lado + "Leg", lado + "Foot", Vector3.down);
                    Vector3 bico = Vector3.ProjectOnPlane(B(lado + "ToeBase").position - B(lado + "Foot").position, Vector3.up);
                    B(lado + "Foot").rotation = Quaternion.FromToRotation(bico.normalized, Vector3.forward) * B(lado + "Foot").rotation;
                }

                var humano = ((ModelImporter)AssetImporter.GetAtPath(ComMalha)).humanDescription.human;
                if (humano.Length < 15) throw new InvalidOperationException("Ligações Humanoid ausentes em " + ComMalha);
                var pose = new Pose
                {
                    ossos = todos.Select(t => new Osso { nome = t.name, posicao = t.localPosition, rotacao = t.localRotation }).ToArray(),
                    humano = humano.Select(h => new Ligacao { humano = h.humanName, osso = h.boneName }).ToArray(),
                };
                File.WriteAllText(Arquivo, JsonUtility.ToJson(pose, true));
                AssetDatabase.ImportAsset(Arquivo);
                Debug.Log($"[KxMotos] Pose T de referência do Mixamo: {pose.ossos.Length} ossos, {pose.humano.Length} ligações. {Arquivo}");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        public static void GerarLote() { Gerar(); EditorApplication.Exit(0); }
    }
}
