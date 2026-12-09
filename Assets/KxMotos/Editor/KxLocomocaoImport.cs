using System;
using System.IO;
using UnityEditor;

namespace KxMotos.EditorTools
{
    // O rig de autoria usa os três segmentos Humanoid em sequência. O Avatar
    // destino é criado pelo Rider e continua responsável pelo retarget do piloto.
    public sealed class KxLocomocaoImport : AssetPostprocessor
    {
        const string Pasta = "Assets/KxMotos/Art/Locomocao/";
        bool Locomocao => assetPath.StartsWith(Pasta, StringComparison.Ordinal);

        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!Locomocao) return;
            var modelo = (ModelImporter)assetImporter;
            modelo.animationType = ModelImporterAnimationType.Human;
            modelo.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelo.importAnimation = true;
            modelo.importCameras = false;
            modelo.importLights = false;
            modelo.importBlendShapes = false;
            modelo.materialImportMode = ModelImporterMaterialImportMode.None;
            modelo.animationCompression = ModelImporterAnimationCompression.Optimal;
            modelo.animationRotationError = 0.25f;
            modelo.animationPositionError = 0.25f;
            modelo.animationScaleError = 0.25f;
        }

        void OnPreprocessAnimation()
        {
            if (!Locomocao) return;
            var modelo = (ModelImporter)assetImporter;
            var clipes = modelo.defaultClipAnimations;
            if (clipes.Length != 1) return;
            var clipe = clipes[0];
            clipe.name = Path.GetFileNameWithoutExtension(assetPath);
            clipe.loopTime = clipe.name == "Sprint" || clipe.name == "IdleVariant" || clipe.name == "Fall";
            clipe.loopPose = clipe.loopTime;
            clipe.lockRootRotation = true;
            clipe.lockRootHeightY = true;
            clipe.lockRootPositionXZ = true;
            clipe.keepOriginalOrientation = true;
            clipe.keepOriginalPositionY = true;
            clipe.keepOriginalPositionXZ = true;
            modelo.clipAnimations = clipes;
        }
    }
}
