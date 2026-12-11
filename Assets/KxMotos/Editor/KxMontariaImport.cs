using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace KxMotos.EditorTools
{
    /// <summary>
    /// Animações de subir e descer da moto do pacote "Motorcycle Interaction Animset FREE" (SpectraMotions), na pasta original dele
    /// (Assets/MotoInteractionAnimsFREE). Importa só o que o jogo usa com a mesma receita dos clipes do Mixamo:
    /// - pose T de referência tirada do manequim do pacote (SKM_Mannequin), esticada como no Rider.BuildAvatar;
    /// - raiz assada na posição gravada: o clipe foi feito no referencial da moto (origem no chão, embaixo do meio dela), e o
    ///   RiderMontar usa essas posições para encaixar em cada moto.
    /// </summary>
    public sealed class KxMontariaImport : AssetPostprocessor
    {
        public const string Pasta = "Assets/MotoInteractionAnimsFREE/Animations/Mounted/";
        public const string Subir = Pasta + "Mount/AS_Mount_Left.fbx", Descer = Pasta + "Dismount/AS_Dismount_Left.fbx";
        public const string Manequim = "Assets/MotoInteractionAnimsFREE/Models/Characters/SM_Mannequin/SKM_Mannequin.fbx";
        public const string ArquivoPose = "Assets/KxMotos/Editor/KxPoseReferenciaPacote.json";
        bool Usado => assetPath == Subir || assetPath == Descer;

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Usado) return;
            var modelo = (ModelImporter)assetImporter;
            modelo.animationType = ModelImporterAnimationType.Human;
            modelo.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelo.importCameras = modelo.importLights = modelo.importBlendShapes = modelo.importVisibility = false;
            modelo.materialImportMode = ModelImporterMaterialImportMode.None;
            modelo.animationCompression = ModelImporterAnimationCompression.Optimal;
            modelo.animationRotationError = modelo.animationPositionError = modelo.animationScaleError = .25f;
            context.DependsOnSourceAsset(ArquivoPose);
            if (!File.Exists(ArquivoPose))
            {
                Debug.LogError($"[KxMotos] Falta {ArquivoPose}: menu KxMotos > Locomoção > Gerar pose T do pacote de moto.");
                return;
            }
            var pose = JsonUtility.FromJson<KxPoseReferenciaMixamo.Pose>(File.ReadAllText(ArquivoPose));
            var d = modelo.humanDescription;
            var esqueleto = new List<SkeletonBone> { new SkeletonBone { name = Path.GetFileNameWithoutExtension(assetPath) + "(Clone)", rotation = Quaternion.identity, scale = Vector3.one } };
            esqueleto.AddRange(pose.ossos.Select(o => new SkeletonBone { name = o.nome, position = o.posicao, rotation = o.rotacao, scale = Vector3.one }));
            d.skeleton = esqueleto.ToArray();
            d.human = pose.humano.Select(l => new HumanBone { humanName = l.humano, boneName = l.osso, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            d.upperArmTwist = d.lowerArmTwist = d.upperLegTwist = d.lowerLegTwist = .5f;
            d.armStretch = d.legStretch = .05f; d.feetSpacing = 0f; d.hasTranslationDoF = false;
            modelo.humanDescription = d;
        }

        void OnPreprocessAnimation()
        {
            if (!Usado) return;
            var modelo = (ModelImporter)assetImporter;
            var origem = modelo.defaultClipAnimations;
            if (origem.Length < 1) return;
            modelo.clipAnimations = new[]
            {
                new ModelImporterClipAnimation
                {
                    takeName = origem[0].takeName, name = assetPath == Subir ? "MotoSubir" : "MotoDescer",
                    firstFrame = origem[0].firstFrame, lastFrame = origem[0].lastFrame, loopTime = false, loopPose = false, wrapMode = WrapMode.ClampForever,
                    lockRootRotation = true, keepOriginalOrientation = true, lockRootHeightY = true, keepOriginalPositionY = true, heightFromFeet = false,
                    lockRootPositionXZ = true, keepOriginalPositionXZ = true, mirror = false,
                },
            };
        }

        [MenuItem("KxMotos/Locomoção/Gerar pose T do pacote de moto")]
        public static void GerarPose()
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Manequim);
            if (modelo == null) throw new InvalidOperationException("Falta " + Manequim);
            var go = UnityEngine.Object.Instantiate(modelo);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // já vem em T; acerta os poucos graus que faltam com a mesma receita do Rider
                var todos = go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && !t.IsChildOf(go.transform.Find("Geometry"))).ToArray();
                Transform B(string n) => todos.First(t => t.name == n);
                void Mirar(string a, string b, Vector3 dir) { Transform ta = B(a); ta.rotation = Quaternion.FromToRotation(B(b).position - ta.position, dir) * ta.rotation; }
                foreach (var (l, x) in new[] { ("_L", Vector3.left), ("_R", Vector3.right) })
                {
                    Mirar("Shoulder" + l, "Elbow" + l, x); Mirar("Elbow" + l, "Wrist" + l, x); Mirar("Wrist" + l, "MiddleFinger1" + l, x);
                    Mirar("Hip" + l, "Knee" + l, Vector3.down); Mirar("Knee" + l, "Ankle" + l, Vector3.down);
                    Vector3 bico = Vector3.ProjectOnPlane(B("Toes" + l).position - B("Ankle" + l).position, Vector3.up);
                    B("Ankle" + l).rotation = Quaternion.FromToRotation(bico.normalized, Vector3.forward) * B("Ankle" + l).rotation;
                }
                var humano = ((ModelImporter)AssetImporter.GetAtPath(Manequim)).humanDescription.human;
                if (humano.Length < 15) throw new InvalidOperationException("Ligações Humanoid ausentes em " + Manequim);
                var pose = new KxPoseReferenciaMixamo.Pose
                {
                    ossos = todos.Select(t => new KxPoseReferenciaMixamo.Osso { nome = t.name, posicao = t.localPosition, rotacao = t.localRotation }).ToArray(),
                    humano = humano.Select(h => new KxPoseReferenciaMixamo.Ligacao { humano = h.humanName, osso = h.boneName }).ToArray(),
                };
                File.WriteAllText(ArquivoPose, JsonUtility.ToJson(pose, true));
                AssetDatabase.ImportAsset(ArquivoPose);
                Debug.Log($"[KxMotos] Pose T do pacote de moto: {pose.ossos.Length} ossos, {pose.humano.Length} ligações.");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>QA: pose, importação e Animator de uma vez.</summary>
        public static void PrepararLote()
        {
            GerarPose();
            foreach (string p in new[] { Subir, Descer }) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            foreach (string p in new[] { Subir, Descer })
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                    if (o is Avatar a) Debug.Log($"[KxMotos] {Path.GetFileName(p)}: humanoide {a.isHuman} válido {a.isValid}");
                    else if (o is AnimationClip c && !c.name.StartsWith("__", StringComparison.Ordinal)) Debug.Log($"[KxMotos] clipe {c.name} {c.length:F3} s humano {c.humanMotion}");
            KxMontarAnimatorAPe.Gerar();
            EditorApplication.Exit(0);
        }
    }
}
